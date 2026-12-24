using Content.Shared._White.Footsteps.Components;
using Content.Shared.Gravity;
using Robust.Shared.Audio;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._White.Footsteps.Systems;

public sealed class FootstepSoundSurfaceSystem : EntitySystem
{
    [Dependency] private readonly FootstepSoundSystem _footstepSound = default!;
    [Dependency] private readonly SharedGravitySystem _gravity = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;

    private EntityQuery<FootstepSoundSurfaceComponent> _surfaceQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;

    private readonly HashSet<EntityUid> _update = new();

    public override void Initialize()
    {
        base.Initialize();

        _surfaceQuery = GetEntityQuery<FootstepSoundSurfaceComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();

        SubscribeLocalEvent<FootstepSoundSurfaceComponent, EndCollideEvent>(OnEndCollide);
        SubscribeLocalEvent<FootstepSoundSurfaceComponent, StartCollideEvent>(OnStartCollide);
        SubscribeLocalEvent<FootstepSoundSurfaceComponent, ComponentShutdown>(OnShutdown);

        SubscribeLocalEvent<FootstepSoundBySurfaceComponent, UpdateFootstepSoundEvent>(OnUpdateFootstepSound);
    }

    #region Event Handling

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        foreach (var uid in _update)
        {
            _footstepSound.RefreshSound(uid);
        }

        _update.Clear();
    }

    private void OnEndCollide(Entity<FootstepSoundSurfaceComponent> ent, ref EndCollideEvent args)
    {
        _update.Add(args.OtherEntity);
    }

    private void OnStartCollide(Entity<FootstepSoundSurfaceComponent> ent, ref StartCollideEvent args)
    {
        EnsureComp<FootstepSoundBySurfaceComponent>(args.OtherEntity);
        _update.Add(args.OtherEntity);
    }

    private void OnShutdown(Entity<FootstepSoundSurfaceComponent> ent, ref ComponentShutdown args)
    {
        if (!_physicsQuery.TryComp(ent, out var physics))
            return;

        _update.UnionWith(_physics.GetContactingEntities(ent, physics));
    }

    private void OnUpdateFootstepSound(Entity<FootstepSoundBySurfaceComponent> ent, ref UpdateFootstepSoundEvent args)
    {
        if (!_physicsQuery.TryComp(ent, out var physics))
            return;

        if (physics.BodyStatus == BodyStatus.InAir || _gravity.IsWeightless(ent, physics))
            return;

        var anyContact = false;
        foreach (var contacting in _physics.GetContactingEntities(ent, physics))
        {
            if (!_surfaceQuery.TryComp(contacting, out var surface))
                continue;

            anyContact = true;
            args.SetSound(surface.Sound, surface.Priority);
        }

        if (anyContact)
            return;

        RemComp<FootstepSoundBySurfaceComponent>(ent);
    }

    #endregion

    #region Public API

    /// <summary>
    /// Picks the surface footstep sound of the entity.
    /// </summary>
    public void RefreshSound(Entity<FootstepSoundSurfaceComponent?> ent)
    {
        if (!_surfaceQuery.Resolve(ent, ref ent.Comp, false))
            return;

        var ev = new UpdateFootstepSoundSurfaceEvent(null, 0);
        RaiseLocalEvent(ent, ref ev);

        ent.Comp.Sound = ev.Sound;
    }

    #endregion
}

/// <summary>
/// Raised on an entity to determinate <see cref="FootstepSoundSurfaceComponent.Sound"/>.
/// </summary>
[ByRefEvent]
public record struct UpdateFootstepSoundSurfaceEvent(SoundSpecifier? Sound, int Priority)
{
    public void SetSound(SoundSpecifier? sound, int priority)
    {
        if (Sound != null && Priority < priority)
            return;

        Sound = sound;
        Priority = priority;
    }
}
