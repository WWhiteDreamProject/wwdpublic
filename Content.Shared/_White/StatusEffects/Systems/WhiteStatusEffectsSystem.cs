using System.Diagnostics.CodeAnalysis;
using Content.Shared._White.StatusEffects.Components;
using Content.Shared.Alert;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._White.StatusEffects.Systems;

/// <summary>
/// This system controls status effects, their lifetime, and provides an API for adding them to entities,
/// removing them from entities, or getting information about current effects on entities.
/// </summary>
public sealed partial class WhiteStatusEffectsSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;

    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly EntityWhitelistSystem _whitelist = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;

    private EntityQuery<StatusEffectComponent> _effectQuery;
    private EntityQuery<StatusEffectContainerComponent> _containerQuery;

    /// <summary>
    /// Container ID for status effects.
    /// </summary>
    public const string ContainerId = "status-effects";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StatusEffectContainerComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<StatusEffectContainerComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<StatusEffectContainerComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<StatusEffectContainerComponent, EntRemovedFromContainerMessage>(OnRemoved);

        InitializeAlert();
        InitializeRelay();

        _effectQuery = GetEntityQuery<StatusEffectComponent>();
        _containerQuery = GetEntityQuery<StatusEffectContainerComponent>();
    }

    #region Event Handling

    private void OnInit(Entity<StatusEffectContainerComponent> ent, ref ComponentInit args)
    {
        ent.Comp.ActiveEffects = _container.EnsureContainer<Container>(ent, ContainerId);

        ent.Comp.ActiveEffects.ShowContents = true;
        ent.Comp.ActiveEffects.OccludesLight = false;
    }

    private void OnShutdown(Entity<StatusEffectContainerComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.ActiveEffects is not { } container)
            return;

        _container.ShutdownContainer(container);
    }

    private void OnInserted(Entity<StatusEffectContainerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (_timing.ApplyingState)
            return;

        if (args.Container.ID != ContainerId)
            return;

        if (!_effectQuery.TryComp(args.Entity, out var comp))
            return;

        // Make sure AppliedTo is set correctly so events can rely on it
        if (comp.Target == ent)
            return;

        comp.Target = ent;
        DirtyField(args.Entity, comp, nameof(StatusEffectComponent.Target));
    }

    private void OnRemoved(Entity<StatusEffectContainerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ContainerId)
            return;

        if (!_effectQuery.TryComp(args.Entity, out var statusComp))
            return;

        var ev = new StatusEffectRemovedEvent(ent);
        RaiseLocalEvent(args.Entity, ref ev);

        // Clear AppliedTo after events are handled so event handlers can use it.
        if (statusComp.Target == null)
            return;

        // Why not just delete it? Well, that might end up being best, but this
        // could theoretically allow for moving status effects from one entity
        // to another. That might be good to have for polymorphs or something.
        statusComp.Target = null;
        Dirty(args.Entity, statusComp);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<StatusEffectComponent>();
        while (query.MoveNext(out var ent, out var effect))
        {
            TryApplyStatusEffect((ent, effect));

            if (effect.EndEffectTime is null)
                continue;

            if (_timing.CurTime < effect.EndEffectTime)
                continue;

            if (effect.Target is null)
                continue;

            PredictedQueueDel(ent);
        }
    }

    #endregion

    #region Public API

    /// <summary>
    /// Checks whether the specified status effect can be added to given entity.
    /// Checks the effect's whitelist and blacklist and raises <see cref="BeforeStatusEffectAddedEvent"/> on the target.
    /// </summary>
    /// <param name="target">The entity to which the effect should be added.</param>
    /// <param name="effectId">The prototype ID of the status effect. Must have <see cref="StatusEffectComponent"/>.</param>
    /// <returns>True if the effect can be added, false otherwise.</returns>
    public bool CanAddStatusEffect(EntityUid target, EntProtoId effectId)
    {
        if (!_prototype.Resolve(effectId, out var prototype))
            return false;

        if (!prototype.TryGetComponent<StatusEffectComponent>(out var comp, Factory))
            return false;

        if (!_whitelist.CheckBoth(target, comp.Blacklist, comp.Whitelist))
            return false;

        var ev = new BeforeStatusEffectAddedEvent(effectId);
        RaiseLocalEvent(target, ref ev);

        return !ev.Cancelled;
    }

    /// <summary>
    /// Checks whether given entity is under the specified status effect.
    /// </summary>
    /// <param name="ent">The entity to search within.</param>
    /// <param name="effectId">The prototype ID of the status effect to search for.</param>
    /// <returns>True if the status effect is present on the entity, false otherwise.</returns>
    public bool HasStatusEffect(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId)
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is null || meta.EntityPrototype != effectId)
                continue;

            return true;
        }

        return false;
    }

    /// <summary>
    /// Checks whether any of the status effects on given entity has the specified component.
    /// </summary>
    /// <typeparam name="T">The component to search for on the status effects.</typeparam>
    /// <param name="ent">The entity to search within.</param>
    /// <returns>True if a status effect with the component was found, false otherwise.</returns>
    public bool HasStatusEffect<T>(Entity<StatusEffectContainerComponent?> ent) where T : IComponent
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            if (!HasComp<T>(effect))
                continue;

            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to increase the duration of a status effect on given entity by <paramref name="duration"/>.
    /// If the effect is not yet present on the entity, attempts to add it with the given duration.
    /// </summary>
    /// <param name="ent">The entity to which the effect should be added.</param>
    /// <param name="effectId">The prototype ID of the status effect. Must have <see cref="StatusEffectComponent"/>.</param>
    /// <param name="effect">The found or created status effect entity. Will be null if the effect could not be added.</param>
    /// <param name="duration">
    /// Duration to add to the status effect (will attempt to add this to duration of existing status effect).
    /// Leave null and the effect will be permanent until it is removed using <c>TryRemoveStatusEffect</c>.
    /// Method will do nothing and return false if a value of zero is given.
    /// </param>
    /// <param name="delay">The delay before the effect starts. If a start time already exists, the closest time takes precedence. If null, the effect starts immediately.</param>
    /// <returns>True if the effect exists and its duration was updated, false otherwise.</returns>
    public bool TryAddStatusEffectDuration(
        Entity<StatusEffectContainerComponent?> ent,
        EntProtoId effectId,
        [NotNullWhen(true)] out EntityUid? effect,
        TimeSpan? duration = null,
        TimeSpan? delay = null
    )
    {
        if (duration == TimeSpan.Zero)
        {
            effect = null;
            return false;
        }

        if (!TryGetStatusEffect(ent, effectId, out effect))
            return TryAddStatusEffect(ent, effectId, out effect, duration, delay);

        AddStatusEffectTime(effect.Value, duration);
        UpdateStatusEffectDelay(effect.Value, delay);

        return true;
    }

    /// <inheritdoc cref="TryAddStatusEffectDuration(Entity{StatusEffectContainerComponent?},EntProtoId,out EntityUid?,TimeSpan?,TimeSpan?)"/>
    public bool TryAddStatusEffectDuration(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId, TimeSpan? duration, TimeSpan? delay = null)
    {
        return TryAddStatusEffectDuration(ent, effectId, out _, duration, delay);
    }

    /// <summary>
    /// Attempts to change the remaining time of a status effect on given entity.
    /// Does nothing to effects with infinite duration.
    /// </summary>
    /// <param name="ent">The entity on which the effect is applied.</param>
    /// <param name="effectId">The prototype ID of the status effect to modify.</param>
    /// <param name="time">The time to add. Positive values extend the duration, negative values reduce it. Null makes it permanent.</param>
    /// <returns>True if the effect was found, false otherwise.</returns>
    public bool TryAddTime(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId, TimeSpan? time)
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is null || meta.EntityPrototype != effectId)
                continue;

            AddStatusEffectTime(effect, time);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to find the status effect with the most time left among the effects with the specified component.
    /// </summary>
    /// <typeparam name="T">The component to search for on the status effects.</typeparam>
    /// <param name="ent">The entity to search within.</param>
    /// <param name="time">
    /// The status effect entity with the most time left and its end time.
    /// The end time is null if the effect is infinite.
    /// </param>
    /// <returns>True if a status effect with the component was found, false otherwise.</returns>
    public bool TryGetMaxTime<T>(Entity<StatusEffectContainerComponent?> ent, out (EntityUid Effect, TimeSpan? EndEffectTime) time) where T : IComponent
    {
        time = default;
        if (!TryGetStatusEffects<T>(ent, out var effects))
            return false;

        time.EndEffectTime = TimeSpan.Zero;

        foreach (var effect in effects)
        {
            if (effect.Comp2.EndEffectTime == null)
            {
                time = (effect.Owner, null);
                return true;
            }

            if (effect.Comp2.EndEffectTime <= time.EndEffectTime)
                continue;

            time = (effect.Owner, effect.Comp2.EndEffectTime);
        }

        return true;
    }

    /// <summary>
    /// Attempts to get the status effect entity of the specified prototype from given entity.
    /// </summary>
    /// <param name="ent">The entity to search within.</param>
    /// <param name="effectId">The prototype ID of the status effect to search for.</param>
    /// <param name="effect">The found status effect entity. Will be null if no effect is found.</param>
    /// <returns>True if the status effect was found, false otherwise.</returns>
    public bool TryGetStatusEffect(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId, [NotNullWhen(true)] out EntityUid? effect)
    {
        effect = null;
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var possibleEffect in container.ContainedEntities)
        {
            var meta = MetaData(possibleEffect);
            if (meta.EntityPrototype is null || meta.EntityPrototype != effectId)
                continue;

            effect = possibleEffect;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to get all status effects on given entity.
    /// </summary>
    /// <param name="ent">The entity to search within.</param>
    /// <param name="effects">A set of found status effects. Will be null if no effects are found.</param>
    /// <returns>True if any status effect was found, false otherwise.</returns>
    public bool TryGetStatusEffects(Entity<StatusEffectContainerComponent?> ent, [NotNullWhen(true)] out HashSet<Entity<StatusEffectComponent>>? effects)
    {
        effects = null;
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            if (!_effectQuery.TryComp(effect, out var effectComp))
                continue;

            effects ??= [];
            effects.Add((effect, effectComp));
        }

        return effects is not null;
    }

    /// <summary>
    /// Attempts to get all status effects on given entity that have the specified component.
    /// </summary>
    /// <typeparam name="T">The component to search for on the status effects.</typeparam>
    /// <param name="ent">The entity to search within.</param>
    /// <param name="effects">A set of found status effects. Will be null if no effects are found.</param>
    /// <returns>True if any status effect with the component was found, false otherwise.</returns>
    public bool TryGetStatusEffects<T>(Entity<StatusEffectContainerComponent?> ent, [NotNullWhen(true)] out HashSet<Entity<T, StatusEffectComponent>>? effects) where T : IComponent
    {
        effects = null;
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            if (!_effectQuery.TryComp(effect, out var effectComp))
                continue;

            if (!TryComp<T>(effect, out var comp))
                continue;

            effects ??= [];
            effects.Add((effect, comp, effectComp));
        }

        return effects is not null;
    }

    /// <summary>
    /// Attempts to calculate when all status effects with the specified component will end. Useful for overlays.
    /// </summary>
    /// <typeparam name="T">The component to search for on the status effects.</typeparam>
    /// <param name="ent">The entity to search within.</param>
    /// <param name="endTime">The farthest end time among the found effects. Will be null if any of the effects is infinite.</param>
    /// <returns>True if status effects with the component were found, false otherwise.</returns>
    public bool TryGetStatusEffectsEndTime<T>(Entity<StatusEffectContainerComponent?> ent, out TimeSpan? endTime) where T : IComponent
    {
        endTime = null;
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            if (!HasComp<T>(effect))
                continue;

            if (!_effectQuery.TryComp(effect, out var statusComp))
                continue;

            if (statusComp.EndEffectTime is null)
            {
                endTime = null;
                return true; //This effect never ends, so we return null at endTime, but return true that there is time.
            }

            if (statusComp.EndEffectTime <= endTime)
                continue;

            endTime = statusComp.EndEffectTime;
        }

        return endTime is not null;
    }

    /// <summary>
    /// Attempts to get the start and end time of a status effect on given entity.
    /// </summary>
    /// <param name="ent">The entity on which the effect is applied.</param>
    /// <param name="effectId">The prototype ID of the status effect to search for.</param>
    /// <param name="time">
    /// The found status effect entity, its end time and its start time.
    /// The end time is null if the effect is infinite.
    /// </param>
    /// <returns>True if the status effect was found, false otherwise.</returns>
    public bool TryGetTime(
        Entity<StatusEffectContainerComponent?> ent,
        EntProtoId effectId,
        out (EntityUid EffectEnt, TimeSpan? EndEffectTime, TimeSpan? StartEffectTime) time
    )
    {
        time = default;
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is null || meta.EntityPrototype != effectId)
                continue;

            if (!_effectQuery.TryComp(effect, out var effectComp))
                return false;

            time = (effect, effectComp.EndEffectTime, effectComp.StartEffectTime);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to remove a status effect from given entity.
    /// </summary>
    /// <param name="ent">The entity from which the effect should be removed.</param>
    /// <param name="effectId">The prototype ID of the status effect to remove.</param>
    /// <returns>True if the status effect was found and queued for deletion, false otherwise.</returns>
    public bool TryRemoveStatusEffect(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId)
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is null || meta.EntityPrototype != effectId)
                continue;

            if (!_effectQuery.HasComp(effect))
                return false;

            QueueDel(effect);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to reduce the remaining time of a status effect on given entity.
    /// If <paramref name="time"/> is null, removes the status effect entirely.
    /// </summary>
    /// <param name="ent">The entity on which the effect is applied.</param>
    /// <param name="effectId">The prototype ID of the status effect to modify.</param>
    /// <param name="time">
    /// The time to remove. Positive values reduce the duration,
    /// while negative values extend it. Null removes the status effect.
    /// </param>
    /// <returns>True if the effect was found and modified or removed, false otherwise.</returns>
    public bool TryRemoveTime(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId, TimeSpan? time)
    {
        return time == null ? TryRemoveStatusEffect(ent, effectId) : TryAddTime(ent, effectId, - time.Value);
    }

    /// <summary>
    /// Attempts to set a new duration for an existing status effect on an entity.
    /// Does nothing if this effect is not present on the entity.
    /// </summary>
    /// <param name="ent">The entity on which the effect is applied.</param>
    /// <param name="effectId">The prototype ID of the status effect.</param>
    /// <param name="duration">The new duration for the status effect. Null makes the effect last indefinitely.</param>
    /// <returns> True if end time was set successfully, false otherwise.</returns>
    public bool TrySetDuration(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId, TimeSpan? duration)
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is null || meta.EntityPrototype != effectId)
                continue;

            if (duration is null)
            {
                SetStatusEffectEndTime(effect, null);
                return true;
            }

            if (!_effectQuery.TryComp(effect, out var comp))
                continue;

            SetStatusEffectEndTime(effect, comp.StartEffectTime + duration.Value);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to set the duration of a status effect on given entity to <paramref name="duration"/>.
    /// If the effect is not yet present on the entity, attempts to add it with the given duration.
    /// </summary>
    /// <param name="ent">The entity to which the effect should be added.</param>
    /// <param name="effectId">The prototype ID of the status effect. Must have <see cref="StatusEffectComponent"/>.</param>
    /// <param name="effect">The found or created status effect entity. Will be null if the effect could not be added.</param>
    /// <param name="duration">The new duration of the effect. If null, the effect is permanent until removed with <see cref="TryRemoveStatusEffect"/>.</param>
    /// <param name="delay">The delay before the effect starts. If a start time already exists, the closest time takes precedence. If null, the effect starts immediately.</param>
    /// <returns>True if the effect exists and its duration was set, false otherwise.</returns>
    public bool TrySetStatusEffectDuration(
        Entity<StatusEffectContainerComponent?> ent,
        EntProtoId effectId,
        [NotNullWhen(true)] out EntityUid? effect,
        TimeSpan? duration = null,
        TimeSpan? delay = null
    )
    {
        effect = null;

        if (duration <= TimeSpan.Zero)
            return false;

        if (!TryGetStatusEffect(ent, effectId, out effect))
            return TryAddStatusEffect(ent, effectId, out effect, duration, delay);

        if (!_effectQuery.TryComp(effect, out var comp))
            return false;

        var endTime = delay == null || comp.Applied ? _timing.CurTime + duration : _timing.CurTime + delay + duration;
        SetStatusEffectEndTime(effect.Value, endTime);
        UpdateStatusEffectDelay(effect.Value, delay);

        return true;
    }

    /// <inheritdoc cref="TrySetStatusEffectDuration(Entity{StatusEffectContainerComponent?},EntProtoId,out EntityUid?,TimeSpan?,TimeSpan?)"/>
    public bool TrySetStatusEffectDuration(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId, TimeSpan? duration = null, TimeSpan? delay = null)
    {
        return TrySetStatusEffectDuration(ent, effectId, out _, duration, delay);
    }

    /// <summary>
    /// Attempts to set the end time of a status effect on given entity.
    /// </summary>
    /// <param name="ent">The entity on which the effect is applied.</param>
    /// <param name="effectId">The prototype ID of the status effect to modify.</param>
    /// <param name="time">The new end time for the status effect. Null makes the effect last indefinitely.</param>
    /// <returns> True if end time was set successfully, false otherwise.</returns>
    public bool TrySetTime(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId, TimeSpan? time)
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            return false;

        if (ent.Comp.ActiveEffects is not { } container)
            return false;

        foreach (var effect in container.ContainedEntities)
        {
            var meta = MetaData(effect);
            if (meta.EntityPrototype is null || meta.EntityPrototype != effectId)
                continue;

            SetStatusEffectEndTime(effect, time);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to update the duration of a status effect on given entity to the larger of <paramref name="duration"/>
    /// and its remaining duration. If the effect is not yet present on the entity, attempts to add it with the given duration.
    /// </summary>
    /// <param name="ent">The entity to which the effect should be added.</param>
    /// <param name="effectId">The prototype ID of the status effect. Must have <see cref="StatusEffectComponent"/>.</param>
    /// <param name="effect">The found or created status effect entity. Will be null if the effect could not be added.</param>
    /// <param name="duration">The duration of the effect. If null, the effect is permanent until removed with <see cref="TryRemoveStatusEffect"/>.</param>
    /// <param name="delay">The delay before the effect starts. If a start time already exists, the closest time takes precedence. If null, the effect starts immediately.</param>
    /// <returns>True if the effect exists and its duration was updated, false otherwise.</returns>
    public bool TryUpdateStatusEffectDuration(
        Entity<StatusEffectContainerComponent?> ent,
        EntProtoId effectId,
        [NotNullWhen(true)] out EntityUid? effect,
        TimeSpan? duration = null,
        TimeSpan? delay = null
    )
    {
        effect = null;
        if (duration <= TimeSpan.Zero)
            return false;

        if (!TryGetStatusEffect(ent, effectId, out effect))
            return TryAddStatusEffect(ent, effectId, out effect, duration, delay);

        if (!_effectQuery.TryComp(effect, out var comp))
            return false;

        var endTime = delay == null || comp.Applied ? duration : delay + duration;
        UpdateStatusEffectTime(effect.Value, endTime);
        UpdateStatusEffectDelay(effect.Value, delay);

        return true;
    }

    /// <summary>
    /// Attempts to update the duration of a status effect on given entity to the larger of <paramref name="duration"/>
    /// and its remaining duration. If the effect is not yet present on the entity, attempts to add it with the given duration.
    /// </summary>
    /// <param name="ent">The entity to which the effect should be added.</param>
    /// <param name="effectId">The prototype ID of the status effect. Must have <see cref="StatusEffectComponent"/>.</param>
    /// <param name="duration">The duration of the effect. If null, the effect is permanent until removed with <see cref="TryRemoveStatusEffect"/>.</param>
    /// <param name="delay">The delay before the effect starts. If a start time already exists, the closest time takes precedence. If null, the effect starts immediately.</param>
    /// <returns>True if the effect exists and its duration was updated, false otherwise.</returns>
    public bool TryUpdateStatusEffectDuration(Entity<StatusEffectContainerComponent?> ent, EntProtoId effectId, TimeSpan? duration = null, TimeSpan? delay = null)
    {
        return TryUpdateStatusEffectDuration(ent, effectId, out _, duration, delay);
    }

    /// <summary>
    /// Enumerates all status effects on given entity.
    /// </summary>
    /// <param name="ent">The entity to search within.</param>
    /// <returns>An enumeration of found status effects.</returns>
    public IEnumerable<Entity<StatusEffectComponent>> EnumerateStatusEffects(Entity<StatusEffectContainerComponent?> ent)
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            yield break;

        if (ent.Comp.ActiveEffects is not { } container)
            yield break;

        foreach (var effect in container.ContainedEntities)
        {
            if (!_effectQuery.TryComp(effect, out var effectComp))
                continue;

            yield return (effect, effectComp);
        }
    }

    /// <summary>
    /// Enumerates all status effects on given entity that have the specified component.
    /// </summary>
    /// <typeparam name="T">The component to search for on the status effects.</typeparam>
    /// <param name="ent">The entity to search within.</param>
    /// <returns>An enumeration of found status effects.</returns>
    public IEnumerable<Entity<StatusEffectComponent, T>> EnumerateStatusEffects<T>(Entity<StatusEffectContainerComponent?> ent) where T : Component
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            yield break;

        if (ent.Comp.ActiveEffects is not { } container)
            yield break;

        foreach (var effect in container.ContainedEntities)
        {
            if (!_effectQuery.TryComp(effect, out var effectComp))
                continue;

            if (!TryComp<T>(effect, out var comp))
                continue;

            yield return (effect, effectComp, comp);
        }
    }

    /// <summary>
    /// Enumerates all status effects on given entity that have the specified component, using the given query.
    /// </summary>
    /// <typeparam name="T">The component to search for on the status effects.</typeparam>
    /// <param name="ent">The entity to search within.</param>
    /// <param name="query">The entity query used to look up the component.</param>
    /// <returns>An enumeration of found status effects.</returns>
    public IEnumerable<Entity<StatusEffectComponent, T>> EnumerateStatusEffects<T>(Entity<StatusEffectContainerComponent?> ent, EntityQuery<T> query) where T : Component
    {
        if (!_containerQuery.Resolve(ent, ref ent.Comp, false))
            yield break;

        if (ent.Comp.ActiveEffects is not { } container)
            yield break;

        foreach (var effect in container.ContainedEntities)
        {
            if (!_effectQuery.TryComp(effect, out var effectComp))
                continue;

            if (!query.TryComp(effect, out var comp))
                continue;

            yield return (effect, effectComp, comp);
        }
    }

    /// <summary>
    /// Changes the end time of given status effect by <paramref name="delta"/>.
    /// Does nothing if the effect is infinite.
    /// </summary>
    /// <param name="ent">The status effect entity.</param>
    /// <param name="delta">Amount of time to add to the duration of the status effect. If null, effect will last indefinitely. No impact if effect is already indefinite.</param>
    public void AddStatusEffectTime(Entity<StatusEffectComponent?> ent, TimeSpan? delta)
    {
        if (!_effectQuery.Resolve(ent, ref ent.Comp))
            return;

        // It's already infinitely long can't add or subtract from infinity...
        if (ent.Comp.EndEffectTime is not { } endTime)
            return;

        SetStatusEffectEndTime(ent, delta is null ? null : endTime + delta.Value);
    }

    /// <summary>
    /// Sets the end time of given status effect.
    /// Raises <see cref="StatusEffectEndTimeUpdatedEvent"/> on the effect if it is applied to an entity.
    /// </summary>
    /// <param name="ent">The status effect entity.</param>
    /// <param name="endTime">The new end time, as an absolute game time. If null, the effect becomes infinite.</param>
    public void SetStatusEffectEndTime(Entity<StatusEffectComponent?> ent, TimeSpan? endTime)
    {
        if (!_effectQuery.Resolve(ent, ref ent.Comp))
            return;

        if (ent.Comp.EndEffectTime == endTime)
            return;

        ent.Comp.EndEffectTime = endTime;
        DirtyField(ent, ent.Comp, nameof(StatusEffectComponent.EndEffectTime));

        if (ent.Comp.Target is not { } target)
            return;

        var ev = new StatusEffectEndTimeUpdatedEvent(target, endTime);
        RaiseLocalEvent(ent, ref ev);
    }

    /// <summary>
    /// Sets the start time of given status effect.
    /// Raises <see cref="StatusEffectStartTimeUpdatedEvent"/> on the effect if it is applied to an entity.
    /// </summary>
    /// <param name="ent">The status effect entity.</param>
    /// <param name="startTime">The new start time, as an absolute game time.</param>
    public void SetStatusEffectStartTime(Entity<StatusEffectComponent?> ent, TimeSpan startTime)
    {
        if (!_effectQuery.Resolve(ent, ref ent.Comp))
            return;

        if (ent.Comp.StartEffectTime == startTime)
            return;

        ent.Comp.StartEffectTime = startTime;
        DirtyField(ent, ent.Comp, nameof(StatusEffectComponent.StartEffectTime));

        if (ent.Comp.Target is not { } target)
            return;

        var ev = new StatusEffectStartTimeUpdatedEvent(target, startTime);
        RaiseLocalEvent(ent, ref ev);
    }

    /// <summary>
    /// Updates the start time of given status effect, if it has not started yet.
    /// The closest start time takes precedence.
    /// </summary>
    /// <param name="ent">The status effect entity.</param>
    /// <param name="delay">The delay from now before the effect starts. If null, the effect starts immediately.</param>
    public void UpdateStatusEffectDelay(Entity<StatusEffectComponent?> ent, TimeSpan? delay)
    {
        if (!_effectQuery.Resolve(ent, ref ent.Comp))
            return;

        // It's already started!
        if (_timing.CurTime >= ent.Comp.StartEffectTime)
            return;

        var startTime = delay == null ? TimeSpan.Zero : _timing.CurTime + delay.Value;
        if (delay is not null && ent.Comp.StartEffectTime < startTime)
            return;

        SetStatusEffectStartTime(ent, startTime);
    }

    /// <summary>
    /// Updates the end time of given status effect, if the new end time is later than the current one.
    /// Does nothing if the effect is already infinite.
    /// </summary>
    /// <param name="ent">The status effect entity.</param>
    /// <param name="duration">The duration from now. If null, the effect becomes infinite.</param>
    public void UpdateStatusEffectTime(Entity<StatusEffectComponent?> ent, TimeSpan? duration)
    {
        if (!_effectQuery.Resolve(ent, ref ent.Comp))
            return;

        // It's already infinitely long
        if (ent.Comp.EndEffectTime is null)
            return;

        TimeSpan? endTime = duration == null ? null : _timing.CurTime + duration.Value;
        if (duration is not null && ent.Comp.EndEffectTime >= endTime)
            return;

        SetStatusEffectEndTime(ent, endTime);
    }

    #endregion

    #region Private API

    /// <summary>
    /// Attempts to add a status effect to the specified entity. Returns True if the effect is added, does not check if one
    /// already exists as it's intended to be called after a check for an existing effect has already failed.
    /// </summary>
    /// <param name="target">The target entity to which the effect should be added.</param>
    /// <param name="effectId">ProtoId of the status effect entity. Make sure it has StatusEffectComponent on it.</param>
    /// <param name="effect">The EntityUid of the status effect we have just created or null if we couldn't create one.</param>
    /// <param name="duration">Duration of status effect. Leave null and the effect will be permanent until it is removed using <c>TryRemoveStatusEffect</c>.</param>
    /// <param name="delay">The delay of the effect. Leave null and the effect will be immediate.</param>
    private bool TryAddStatusEffect(
        EntityUid target,
        EntProtoId effectId,
        [NotNullWhen(true)] out EntityUid? effect,
        TimeSpan? duration = null,
        TimeSpan? delay = null
    )
    {
        effect = null;

        if (duration <= TimeSpan.Zero)
            return false;

        if (!CanAddStatusEffect(target, effectId))
            return false;

        EnsureComp<StatusEffectContainerComponent>(target);

        // And only if all checks passed we spawn the effect
        if (!PredictedTrySpawnInContainer(effectId, target, ContainerId, out var possibleEffect))
            return false;

        if (!_effectQuery.TryComp(possibleEffect, out var effectComp))
            return false;

        effect = possibleEffect;

        var endTime = delay == null ? _timing.CurTime + duration : _timing.CurTime + delay + duration;
        SetStatusEffectEndTime((effect.Value, effectComp), endTime);

        var startTime = delay == null ? _timing.CurTime : _timing.CurTime + delay.Value;
        SetStatusEffectStartTime(effect.Value, startTime);

        TryApplyStatusEffect((effect.Value, effectComp));

        return true;
    }

    /// <summary>
    /// Applies the status effect, i.e. starts it after it has been added. Ensures delayed start times trigger when they should.
    /// </summary>
    /// <param name="ent">The status effect entity.</param>
    /// <returns>Returns true if the effect is applied.</returns>
    private bool TryApplyStatusEffect(Entity<StatusEffectComponent> ent)
    {
        if (ent.Comp.Applied || ent.Comp.Target == null || _timing.CurTime < ent.Comp.StartEffectTime)
            return false;

        var ev = new StatusEffectAppliedEvent(ent.Comp.Target.Value);
        RaiseLocalEvent(ent, ref ev);

        ent.Comp.Applied = true;

        return true;
    }
    #endregion
}

/// <summary>
/// Event raised on status effect, when it is applied to an entity.
/// </summary>
/// <param name="Target">The entity the effect is applied to.</param>
[ByRefEvent]
public readonly record struct StatusEffectAppliedEvent(EntityUid Target);

/// <summary>
/// Event raised on status effect, when it is removed from an entity.
/// </summary>
/// <param name="Target">The entity the effect was removed from.</param>
[ByRefEvent]
public readonly record struct StatusEffectRemovedEvent(EntityUid Target);

/// <summary>
/// Event raised on entity, before a status effect is added to it, to determine if adding it should be cancelled.
/// </summary>
/// <param name="EffectId">The prototype ID of the status effect being added.</param>
/// <param name="Cancelled">Set to true to prevent the effect from being added.</param>
[ByRefEvent]
public record struct BeforeStatusEffectAddedEvent(EntProtoId EffectId, bool Cancelled = false);

/// <summary>
/// Event raised on status effect, when its <see cref="StatusEffectComponent.EndEffectTime"/> is updated in any way.
/// </summary>
/// <param name="Target">The entity the effect is attached to.</param>
/// <param name="EndTime">The new end time of the status effect, included for convenience.</param>
[ByRefEvent]
public record struct StatusEffectEndTimeUpdatedEvent(EntityUid Target, TimeSpan? EndTime);

/// <summary>
/// Event raised on status effect, when its <see cref="StatusEffectComponent.StartEffectTime"/> is updated in any way.
/// </summary>
/// <param name="Target">The entity the effect is attached to.</param>
/// <param name="StartTime">The new start time of the status effect, included for convenience.</param>
[ByRefEvent]
public record struct StatusEffectStartTimeUpdatedEvent(EntityUid Target, TimeSpan? StartTime);
