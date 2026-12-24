using System.Linq;
using System.Numerics;
using Content.Shared._White.Physics.Systems;
using Content.Shared._White.Storages.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Destructible;
using Content.Shared.Explosion;
using Content.Shared.Foldable;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction;
using Content.Shared.Lock;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Storage;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Content.Shared.Wall;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._White.Storages.Systems;

/// <summary>
/// Handles entity storages: lockers, crates, boxes and anything else that swallows entities when closed
/// and spits them out when opened.
/// </summary>
public abstract partial class SharedEntityStorageSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _gameTiming = default!;

    [Dependency] private readonly ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly EntityLookupSystem _entityLookup = default!;
    [Dependency] private readonly EntityWhitelistSystem _entityWhitelist = default!;
    [Dependency] private readonly PhysicsModifierSystem _physicsModifier = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedJointSystem _joints = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly WeldableSystem _weldable = default!;

    protected EntityQuery<EntityStorageComponent> StorageQuery;
    private EntityQuery<TransformComponent> _transformQuery;

    private const LookupFlags InsertingFlags = LookupFlags.Approximate | LookupFlags.Dynamic | LookupFlags.Sundries;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EntityStorageComponent, ActivateInWorldEvent>(OnActivateInWorld, after: new[] { typeof(LockSystem) });
        SubscribeLocalEvent<EntityStorageComponent, BeforeExplodeEvent>(OnBeforeExploded);
        SubscribeLocalEvent<EntityStorageComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<EntityStorageComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<EntityStorageComponent, DestructionEventArgs>(OnDestruction);
        SubscribeLocalEvent<EntityStorageComponent, FoldAttemptEvent>(OnFoldAttempt);
        SubscribeLocalEvent<EntityStorageComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<EntityStorageComponent, ContentsRelayedToStorageEvent<MoveInputEvent>>(OnMoveInput);
        SubscribeLocalEvent<EntityStorageComponent, LockToggleAttemptEvent>(OnLockToggleAttempt);
        SubscribeLocalEvent<EntityStorageComponent, UpdateCollisionEvent>(OnUpdateCollision);
        SubscribeLocalEvent<EntityStorageComponent, WeldableAttemptEvent>(OnWeldableAttempt);

        SubscribeLocalEvent<InsideEntityStorageComponent, EntGotRemovedFromContainerMessage>(OnGotRemoved);

        InitializeRelay();

        StorageQuery = GetEntityQuery<EntityStorageComponent>();
        _transformQuery = GetEntityQuery<TransformComponent>();
    }

    #region Event Handling

    private void OnActivateInWorld(Entity<EntityStorageComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        ToggleOpen(ent.AsNullable(), args.User);
    }

    private void OnBeforeExploded(Entity<EntityStorageComponent> ent, ref BeforeExplodeEvent args)
    {
        args.Contents.AddRange(ent.Comp.Contents.ContainedEntities);
    }

    protected virtual void OnInit(Entity<EntityStorageComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Contents = _container.EnsureContainer<Container>(ent, EntityStorageComponent.ContainerId);
        ent.Comp.Contents.OccludesLight = ent.Comp.OccludesLight;
        ent.Comp.Contents.ShowContents = ent.Comp.ShowContents;
    }

    private void OnStartup(Entity<EntityStorageComponent> ent, ref ComponentStartup args)
    {
        _appearance.SetData(ent, StorageVisuals.Open, ent.Comp.Open);
        _physicsModifier.RefreshCollision(ent.Owner);
    }

    private void OnDestruction(Entity<EntityStorageComponent> ent, ref DestructionEventArgs args)
    {
        ent.Comp.Open = true;
        DirtyField(ent, ent.Comp, nameof(EntityStorageComponent.Open));

        if (!ent.Comp.DeleteContentsOnDestruction)
        {
            EmptyContents(ent.AsNullable());
            return;
        }

        var entities = ent.Comp.Contents.ContainedEntities.ToArray();
        foreach (var entity in entities)
        {
            Del(entity);
        }
    }

    private void OnFoldAttempt(Entity<EntityStorageComponent> ent, ref FoldAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        args.Cancelled = ent.Comp.Open || ent.Comp.Contents.ContainedEntities.Count != 0;
    }

    private void OnGetVerbs(Entity<EntityStorageComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        if (ent.Comp.Open ? !CanClose(ent, args.User, true) : !CanOpen(ent.AsNullable(), args.User, true))
            return;

        InteractionVerb verb = new();
        if (ent.Comp.Open)
        {
            verb.Text = Loc.GetString("verb-common-close");
            verb.Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/close.svg.192dpi.png"));
        }
        else
        {
            verb.Text = Loc.GetString("verb-common-open");
            verb.Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/open.svg.192dpi.png"));
        }

        var user = args.User;
        verb.Act = () => ToggleOpen(ent.AsNullable(), user);
        args.Verbs.Add(verb);
    }

    private void OnLockToggleAttempt(Entity<EntityStorageComponent> ent, ref LockToggleAttemptEvent args)
    {
        if (!ent.Comp.Open && !ent.Comp.Contents.Contains(args.User))
            return;

        args.Cancelled = true;
    }

    private void OnMoveInput(Entity<EntityStorageComponent> ent, ref ContentsRelayedToStorageEvent<MoveInputEvent> args)
    {
        if (!ent.Comp.Contents.Contains(args.Args.Entity) && !HasComp<HandsComponent>(args.Args.Entity))
            return;

        if (!_actionBlocker.CanMove(args.Args.Entity))
            return;

        var curTime = _gameTiming.CurTime;
        if (curTime < ent.Comp.NextInternalOpenAttempt)
            return;

        ent.Comp.NextInternalOpenAttempt = curTime + ent.Comp.InternalOpenAttemptDelay;
        DirtyField(ent, ent.Comp, nameof(EntityStorageComponent.NextInternalOpenAttempt));

        if (!ent.Comp.OpenOnMove)
            return;

        TryOpen(ent.AsNullable(), args.Args.Entity);
    }

    private void OnUpdateCollision(Entity<EntityStorageComponent> ent, ref UpdateCollisionEvent args)
    {
        if (!ent.Comp.Open || ent.Comp.IsCollidableWhenOpen)
            return;

        args.Layer &= ~ent.Comp.MasksToRemove;
    }

    private void OnWeldableAttempt(Entity<EntityStorageComponent> ent, ref WeldableAttemptEvent args)
    {
        if (ent.Comp.Open)
        {
            args.Cancel();
            return;
        }

        if (!ent.Comp.Contents.Contains(args.User))
            return;

        _popup.PopupClient(Loc.GetString("entity-storage-component-already-contains-user-message"), args.User, args.User);

        args.Cancel();
    }

    private void OnGotRemoved(Entity<InsideEntityStorageComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (_gameTiming.ApplyingState)
            return;

        if (args.Container.Owner != ent.Comp.Storage)
            return;

        RemComp(ent, ent.Comp);
    }

    #endregion

    #region Public API

    /// <summary>
    /// Inserts an entity into the storage without any checks.
    /// If the storage is open, the entity is dropped next to it instead.
    /// </summary>
    /// <param name="ent">The storage to insert into.</param>
    /// <param name="entity">The entity to insert.</param>
    /// <returns>True if the entity was inserted or dropped next to the open storage.</returns>
    public bool Insert(Entity<EntityStorageComponent?> ent, EntityUid entity)
    {
        if (!StorageQuery.Resolve(ent, ref ent.Comp))
            return false;

        if (ent.Comp.Open)
        {
            _transform.DropNextTo(entity, ent.Owner);
            return true;
        }

        _joints.RecursiveClearJoints(entity);
        if (!_container.Insert(entity, ent.Comp.Contents))
            return false;

        var insideComp = EnsureComp<InsideEntityStorageComponent>(entity);
        insideComp.Storage = ent;
        Dirty(entity, insideComp);

        return true;
    }

    /// <summary>
    /// Removes an entity from the storage and places it at the storage's entering offset.
    /// If the storage is itself inside a container, the entity is put into that container,
    /// unless <see cref="AttemptInsertedIntoContainerFromStorageEvent"/> is cancelled.
    /// </summary>
    /// <param name="ent">The storage to remove from.</param>
    /// <param name="entity">The entity to remove.</param>
    /// <returns>True if the entity was removed.</returns>
    public bool Remove(Entity<EntityStorageComponent?, TransformComponent?> ent, EntityUid entity)
    {
        if (!StorageQuery.Resolve(ent, ref ent.Comp1))
            return false;

        if (!_transformQuery.Resolve(ent, ref ent.Comp2))
            return false;

        if ((ent.Comp2.GridUid ?? ent.Comp2.MapUid) is not {} parent)
            return false;

        if (!_transformQuery.TryComp(parent, out var parentTransform))
            return false;

        var (pos, rot) = _transform.GetWorldPositionRotation(ent.Comp2);
        pos += rot.RotateVec(ent.Comp1.EnteringOffset);
        pos = Vector2.Transform(pos, _transform.GetInvWorldMatrix(parentTransform));

        if (!_container.Remove(entity, ent.Comp1.Contents, destination: new(parent, pos)))
            return false;

        if (!_container.TryGetOuterContainer(ent, ent.Comp2, out var container))
            return true;

        var ev = new AttemptInsertedIntoContainerFromStorageEvent();
        RaiseLocalEvent(container.Owner, ref ev);
        if (ev.Cancelled)
            return true;

        _container.Insert(entity, container);
        return true;
    }

    /// <summary>
    /// Tries to close the storage if it is open, or to open it if it is closed.
    /// </summary>
    /// <param name="ent">The storage to toggle.</param>
    /// <param name="user">The entity toggling the storage.</param>
    public void ToggleOpen(Entity<EntityStorageComponent?> ent, EntityUid user)
    {
        if (!StorageQuery.Resolve(ent, ref ent.Comp))
            return;

        if (ent.Comp.Open)
        {
            TryClose(ent, user);
            return;
        }

        TryOpen(ent, user);
    }

    /// <summary>
    /// Tries to close the storage, pulling in every suitable entity near its entering offset.
    /// </summary>
    /// <param name="ent">The storage to close.</param>
    /// <param name="user">The entity closing the storage, if any.</param>
    /// <param name="force">If true, <see cref="AttemptCloseStorageEvent"/> is not raised and cannot prevent closing.</param>
    /// <returns>True if the storage is closed after the call.</returns>
    public bool TryClose(Entity<EntityStorageComponent?> ent, EntityUid? user = null, bool force = false)
    {
        if (!StorageQuery.Resolve(ent, ref ent.Comp))
            return false;

        if (!ent.Comp.Open)
            return true;

        if (EntityManager.IsQueuedForDeletion(ent))
            return false;

        if (!force && !CanClose(ent, user))
            return false;

        ent.Comp.Open = false;
        DirtyField(ent, ent.Comp, nameof(EntityStorageComponent.Open));

        var entities = _entityLookup.GetEntitiesInRange(new EntityCoordinates(ent, ent.Comp.EnteringOffset), ent.Comp.EnteringRange, InsertingFlags);
        entities.Remove(ent);

        var beforeEv = new BeforeStorageClosedEvent(user, entities, []);
        RaiseLocalEvent(ent, ref beforeEv);

        foreach (var entity in beforeEv.Contents)
        {
            if (entity == ent.Owner)
                continue;

            if (!beforeEv.BypassChecks.Contains(entity) && !CanInsert(ent, entity))
                continue;

            if (!FitsInside((ent, ent.Comp), entity))
                continue;

            if (!Insert(ent, entity))
                continue;

            if (ent.Comp.Contents.ContainedEntities.Count < ent.Comp.Capacity)
                continue;

            break;
        }

        if (LifeStage(ent) >= EntityLifeStage.MapInitialized)
            TakeGas((ent, ent.Comp));

        _appearance.SetData(ent, StorageVisuals.Open, ent.Comp.Open);
        _appearance.SetData(ent, StorageVisuals.HasContents, ent.Comp.Contents.ContainedEntities.Count > 0);

        _audio.PlayPredicted(ent.Comp.CloseSound, ent, user);

        _physicsModifier.RefreshCollision(ent.Owner);

        var ev = new StorageClosedEvent(user);
        RaiseLocalEvent(ent, ref ev);

        return true;
    }

    /// <summary>
    /// Tries to open the storage, emptying its contents at its entering offset and releasing its gas.
    /// </summary>
    /// <param name="ent">The storage to open.</param>
    /// <param name="user">The entity opening the storage, if any.</param>
    /// <param name="force">If true, <see cref="CanOpen"/> is not checked.</param>
    /// <returns>True if the storage is open after the call.</returns>
    public bool TryOpen(Entity<EntityStorageComponent?> ent, EntityUid? user = null, bool force = false)
    {
        if (!StorageQuery.Resolve(ent, ref ent.Comp))
            return false;

        if (ent.Comp.Open)
            return true;

        if (!force && !CanOpen(ent, user))
            return false;

        var beforeEv = new BeforeStorageOpenedEvent(user);
        RaiseLocalEvent(ent, ref beforeEv);

        ent.Comp.Open = true;
        DirtyField(ent, ent.Comp, nameof(EntityStorageComponent.Open));

        EmptyContents(ent);
        ReleaseGas((ent, ent.Comp));

        _appearance.SetData(ent, StorageVisuals.Open, ent.Comp.Open);
        _appearance.SetData(ent, StorageVisuals.HasContents, ent.Comp.Contents.ContainedEntities.Count > 0);

        _audio.PlayPredicted(ent.Comp.OpenSound, ent, user);

        _physicsModifier.RefreshCollision(ent.Owner);

        var ev = new StorageOpenedEvent(user);
        RaiseLocalEvent(ent, ref ev);

        return true;
    }

    /// <summary>
    /// Removes every entity from the storage. See <see cref="Remove"/>.
    /// </summary>
    /// <param name="ent">The storage to empty.</param>
    public void EmptyContents(Entity<EntityStorageComponent?, TransformComponent?> ent)
    {
        if (!StorageQuery.Resolve(ent, ref ent.Comp1))
            return;

        if (!_transformQuery.Resolve(ent, ref ent.Comp2))
            return;

        var entities = ent.Comp1.Contents.ContainedEntities.ToArray();
        foreach (var entity in entities)
        {
            Remove(ent, entity);
        }
    }

    /// <summary>
    /// Checks whether the storage can be closed. Raises <see cref="AttemptCloseStorageEvent"/>.
    /// </summary>
    /// <param name="target">The storage to check.</param>
    /// <param name="user">The entity trying to close the storage, if any.</param>
    /// <param name="silent">Whether handlers should avoid showing popups.</param>
    /// <returns>True if the storage can be closed.</returns>
    public bool CanClose(EntityUid target, EntityUid? user = null, bool silent = false)
    {
        var ev = new AttemptCloseStorageEvent(user, silent);
        RaiseLocalEvent(target, ref ev);

        return !ev.Cancelled;
    }

    /// <summary>
    /// Checks whether an entity can be put into the closed storage: capacity, whitelist, blacklist and the
    /// mob rules, and raises <see cref="AttemptGotInsertedIntoStorageEvent"/> and <see cref="AttemptInsertedIntoStorageEvent"/>.
    /// Always true for an open storage, since inserting into it just drops the entity next to it.
    /// Does not check the entity size, see <see cref="EntityStorageComponent.MaxSize"/>.
    /// </summary>
    /// <param name="ent">The storage to insert into.</param>
    /// <param name="entity">The entity to insert.</param>
    /// <returns>True if the entity can be inserted.</returns>
    public bool CanInsert(Entity<EntityStorageComponent?> ent, EntityUid entity)
    {
        if (!StorageQuery.Resolve(ent, ref ent.Comp))
            return false;

        if (ent.Comp.Open)
            return true;

        if (ent.Comp.Contents.ContainedEntities.Count >= ent.Comp.Capacity)
            return false;

        var entityEv = new AttemptGotInsertedIntoStorageEvent(ent.Comp.Contents);
        RaiseLocalEvent(entity, ref entityEv);

        if (entityEv.Cancelled)
            return false;

        var storageEv = new AttemptInsertedIntoStorageEvent(entity);
        RaiseLocalEvent(ent, ref storageEv);

        if (storageEv.Cancelled)
            return false;

        return _entityWhitelist.CheckBoth(entity, ent.Comp.Blacklist, ent.Comp.Whitelist);
    }

    /// <summary>
    /// Checks whether the storage can be opened: it must not be welded, stored inside something other than a hand,
    /// or blocked at its entering offset, and <see cref="AttemptOpenStorageEvent"/> must not be cancelled.
    /// A user must either be inside the storage or have hands.
    /// </summary>
    /// <param name="ent">The storage to check.</param>
    /// <param name="user">The entity trying to open the storage, if any.</param>
    /// <param name="silent">Whether to avoid showing popups.</param>
    /// <returns>True if the storage can be opened.</returns>
    public bool CanOpen(Entity<EntityStorageComponent?> ent, EntityUid? user = null, bool silent = false)
    {
        if (!StorageQuery.Resolve(ent, ref ent.Comp))
            return false;

        if (user.HasValue && !ent.Comp.Contents.Contains(user.Value) && !HasComp<HandsComponent>(user))
            return false;

        if (_weldable.IsWelded(ent))
        {
            if (!silent && user.HasValue && !ent.Comp.Contents.Contains(user.Value))
                _popup.PopupClient(Loc.GetString("entity-storage-component-welded-shut-message"), ent, user.Value);

            return false;
        }

        if (_container.TryGetOuterContainer(ent, Transform(ent), out var container) && !HasComp<HandsComponent>(container.Owner))
        {
            if (!silent && user.HasValue)
                _popup.PopupClient(Loc.GetString("entity-storage-component-already-contains-user-message"), user.Value, user.Value);

            return false;
        }

        if (ent.Comp.EnteringOffset != Vector2.Zero && !HasComp<WallMountComponent>(ent))
        {
            var coordinates = new EntityCoordinates(ent, ent.Comp.EnteringOffset);
            if (!_interaction.InRangeUnobstructed(ent, coordinates, 0, collisionMask: ent.Comp.EnteringOffsetCollisionFlags))
            {
                if (!silent && user.HasValue)
                    _popup.PopupClient(Loc.GetString("entity-storage-component-cannot-open-no-space"), ent, user.Value);

                return false;
            }
        }

        var ev = new AttemptOpenStorageEvent(user, silent);
        RaiseLocalEvent(ent, ref ev);

        return !ev.Cancelled;
    }

    /// <summary>
    /// Checks whether the storage is open.
    /// </summary>
    /// <param name="ent">The storage to check.</param>
    /// <returns>True if the entity is an entity storage and it is open.</returns>
    public bool IsOpen(Entity<EntityStorageComponent?> ent)
    {
        return StorageQuery.Resolve(ent, ref ent.Comp, false) && ent.Comp.Open;
    }

    /// <summary>
    /// Releases the gas stored inside an airtight storage into the environment. Called when the storage gets opened.
    /// Does nothing on the client.
    /// </summary>
    /// <param name="ent">The storage to release the gas of.</param>
    public virtual void ReleaseGas(Entity<EntityStorageComponent> ent) { }

    /// <summary>
    /// Takes gas from the environment into an airtight storage. Called when the storage gets closed.
    /// Does nothing on the client.
    /// </summary>
    /// <param name="ent">The storage to fill with gas.</param>
    public virtual void TakeGas(Entity<EntityStorageComponent> ent) { }

    #endregion

    #region Private API

    private bool FitsInside(Entity<EntityStorageComponent> ent, EntityUid entity)
    {
        var aabb = _entityLookup.GetAABBNoContainer(entity, Vector2.Zero, 0);
        return ent.Comp.MaxSize >= aabb.Size.X && ent.Comp.MaxSize >= aabb.Size.Y;
    }

    #endregion
}

/// <summary>
/// Raised on an entity storage when something tries to close it. Cancel it to keep the storage open.
/// </summary>
/// <param name="User">The entity trying to close the storage, if any.</param>
/// <param name="Silent">Whether handlers should avoid showing popups, e.g. when only checking for a verb.</param>
/// <param name="Cancelled">Whether closing is prevented.</param>
[ByRefEvent]
public record struct AttemptCloseStorageEvent(EntityUid? User, bool Silent = false, bool Cancelled = false);

/// <summary>
/// Raised on an entity when an entity storage tries to pull it inside. Cancel it to keep the entity out.
/// </summary>
/// <param name="Container">The container of the storage the entity would be inserted into.</param>
/// <param name="Cancelled">Whether insertion is prevented.</param>
[ByRefEvent]
public record struct AttemptGotInsertedIntoStorageEvent(BaseContainer Container, bool Cancelled = false);

/// <summary>
/// Raised on an entity storage when it tries to pull an entity inside. Cancel it to keep the entity out.
/// </summary>
/// <param name="Entity">The entity that would be inserted.</param>
/// <param name="Cancelled">Whether insertion is prevented.</param>
[ByRefEvent]
public record struct AttemptInsertedIntoStorageEvent(EntityUid Entity, bool Cancelled = false);

/// <summary>
/// Raised on the owner of the container an entity storage is in, when an entity is removed from that storage.
/// Unless cancelled, the removed entity is put into that container instead of being dropped.
/// </summary>
/// <param name="Cancelled">Whether the removed entity should be dropped instead.</param>
[ByRefEvent]
public record struct AttemptInsertedIntoContainerFromStorageEvent(bool Cancelled = false);

/// <summary>
/// Raised on an entity storage when something tries to open it. Cancel it to keep the storage closed.
/// </summary>
/// <param name="User">The entity trying to open the storage, if any.</param>
/// <param name="Silent">Whether handlers should avoid showing popups, e.g. when only checking for a verb.</param>
/// <param name="Cancelled">Whether opening is prevented.</param>
[ByRefEvent]
public record struct AttemptOpenStorageEvent(EntityUid? User, bool Silent = false, bool Cancelled = false);

/// <summary>
/// Raised on an entity storage right before it closes, after it has found the entities to pull inside.
/// </summary>
/// <param name="User">The entity closing the storage, if any.</param>
/// <param name="Contents">The entities that will be pulled inside. Handlers may add or remove entities.</param>
/// <param name="BypassChecks">Entities that are inserted without <see cref="SharedEntityStorageSystem.CanInsert"/> checks.</param>
[ByRefEvent]
public record struct BeforeStorageClosedEvent(EntityUid? User, HashSet<EntityUid> Contents, HashSet<EntityUid> BypassChecks);

/// <summary>
/// Raised on an entity storage right before it opens and empties its contents.
/// </summary>
/// <param name="User">The entity opening the storage, if any.</param>
[ByRefEvent]
public record struct BeforeStorageOpenedEvent(EntityUid? User);

/// <summary>
/// Raised on an entity storage after it has closed.
/// </summary>
/// <param name="User">The entity that closed the storage, if any.</param>
[ByRefEvent]
public record struct StorageClosedEvent(EntityUid? User);

/// <summary>
/// Raised on an entity storage after it has opened.
/// </summary>
/// <param name="User">The entity that opened the storage, if any.</param>
[ByRefEvent]
public record struct StorageOpenedEvent(EntityUid? User);
