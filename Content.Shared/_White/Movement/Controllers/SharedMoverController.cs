using System.Numerics;
using Content.Shared._White.CCVar;
using Content.Shared._White.Movement.Components;
using Content.Shared.CCVar;
using Content.Shared.Friction;
using Content.Shared.Gravity;
using Content.Shared.Mind.Components;
using Content.Shared.Movement.Events;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Controllers;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._White.Movement.Controllers;

/// <summary>
/// Handles player and NPC mob movement.
/// </summary>
public abstract partial class SharedMoverController : VirtualController
{
    [Dependency] private readonly IConfigurationManager _configManager = default!;
    [Dependency] private readonly IGameTiming _gameTiming = default!;
    [Dependency] private readonly INetConfigurationManager _netConfiguration = default!;

    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly MetaDataSystem _metaData = default!;
    [Dependency] private readonly SharedGravitySystem _gravity = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    protected EntityQuery<InputMoverComponent> MoverQuery;

    private EntityQuery<InputMoverRelayComponent> _relayQuery;
    private EntityQuery<InputMoverRelayTargetComponent> _relayTargetQuery;
    private EntityQuery<MapComponent> _mapQuery;
    private EntityQuery<MapGridComponent> _gridQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;
    private EntityQuery<TransformComponent> _transformQuery;

    /// <summary>
    /// Mask of the four direction buttons. Their values are 1, 2, 4 and 8, so it doubles as a lookup index.
    /// </summary>
    private const int DirectionMask = (int) MoveButtons.AnyDirection;

    /// <summary>
    /// Only static bodies can be pushed off of, so there is no reason to query the dynamic tree.
    /// </summary>
    private const LookupFlags TouchingFlags = LookupFlags.Approximate | LookupFlags.Static;

    /// <summary>
    /// How fast <see cref="InputMoverComponent.RelativeRotation"/> approaches its target, in fractions of the remaining angle per second.
    /// </summary>
    private const float RotationLerpSpeed = 5f;

    /// <summary>
    /// The minimum speed <see cref="InputMoverComponent.RelativeRotation"/> approaches its target with, in radians per second.
    /// </summary>
    private const double MinRotationLerpSpeed = 0.01;

    /// <summary>
    /// Normalized direction vectors for every combination of direction buttons, with diagonals forbidden.
    /// Horizontal input takes priority over vertical.
    /// </summary>
    private static readonly Vector2[] CardinalDirectionVectors = BuildDirectionVectors(false);

    /// <summary>
    /// Normalized direction vectors for every combination of direction buttons, with diagonals allowed.
    /// </summary>
    private static readonly Vector2[] DiagonalDirectionVectors = BuildDirectionVectors(true);

    /// <summary>
    /// If true then the camera will match the grid / map and is unchangeable.
    /// </summary>
    private bool _cameraRotationLocked;

    /// <summary>
    /// Determines whether diagonal movement is available.
    /// </summary>
    private bool _diagonalMovement;

    /// <summary>
    /// When a mob is walking should its X / Y movement be relative to its parent (true) or the map (false).
    /// </summary>
    private bool _relativeMovement;

    /// <summary>
    /// Multiplier of the weightless friction while touching something.
    /// </summary>
    private float _airFriction;

    /// <summary>
    /// Multiplier of the ground friction.
    /// </summary>
    private float _frictionModifier;

    /// <summary>
    /// The lowest friction that can be applied.
    /// </summary>
    private float _minFriction;

    /// <summary>
    /// Multiplier of the weightless friction while touching nothing.
    /// </summary>
    private float _offGridDamping;

    /// <summary>
    /// Friction is applied as if an entity slower than this was moving at this speed.
    /// Makes slow entities stop in finite time.
    /// </summary>
    private float _stopSpeed;

    private readonly HashSet<EntityUid> _aroundColliderSet = new();

    /// <summary>
    /// Physics bodies moved by this controller during the current physics step.
    /// <see cref="TileFrictionController"/> skips them, since the controller applies its own friction.
    /// </summary>
    private readonly HashSet<EntityUid> _movingEntities = new();

    public override void Initialize()
    {
        UpdatesBefore.Add(typeof(TileFrictionController));
        base.Initialize();

        MoverQuery = GetEntityQuery<InputMoverComponent>();
        _relayQuery = GetEntityQuery<InputMoverRelayComponent>();
        _relayTargetQuery = GetEntityQuery<InputMoverRelayTargetComponent>();
        _mapQuery = GetEntityQuery<MapComponent>();
        _gridQuery = GetEntityQuery<MapGridComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();
        _transformQuery = GetEntityQuery<TransformComponent>();

        Subs.CVar(_configManager, CCVars.AirFriction, value => _airFriction = value, true);
        Subs.CVar(_configManager, CCVars.CameraRotationLocked, value => _cameraRotationLocked = value, true);
        Subs.CVar(_configManager, CCVars.GameDiagonalMovement, value => _diagonalMovement = value, true);
        Subs.CVar(_configManager, CCVars.MinFriction, value => _minFriction = value, true);
        Subs.CVar(_configManager, CCVars.OffgridFriction, value => _offGridDamping = value, true);
        Subs.CVar(_configManager, CCVars.RelativeMovement, value => _relativeMovement = value, true);
        Subs.CVar(_configManager, CCVars.StopSpeed, value => _stopSpeed = value, true);
        Subs.CVar(_configManager, CCVars.TileFrictionModifier, value => _frictionModifier = value, true);

        SubscribeLocalEvent<InputMoverComponent, AfterAutoHandleStateEvent>(OnAfterHandleState);
        SubscribeLocalEvent<InputMoverComponent, AnchorStateChangedEvent>(OnAnchorStateChanged);
        SubscribeLocalEvent<InputMoverComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<InputMoverComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<InputMoverComponent, GridUidChangedEvent>(OnGridUidChanged);
        SubscribeLocalEvent<InputMoverComponent, MapUidChangedEvent>(OnMapUidChanged);
        SubscribeLocalEvent<InputMoverComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<InputMoverComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<InputMoverComponent, PhysicsBodyTypeChangedEvent>(OnPhysicsBodyTypeChanged);
        SubscribeLocalEvent<InputMoverComponent, TileFrictionEvent>(OnTileFriction);

        SubscribeLocalEvent<PhysicsComponent, UpdateCanMoveEvent>(OnUpdateCanMove);

        SubscribeAllEvent<ToggleSprintingRequestEvent>(OnToggleSprintingRequest);

        InitializeRelay();

        CommandBinds.Builder
            .Bind(EngineKeyFunctions.CameraReset, new CameraResetInputCmdHandler(this))
            .Bind(EngineKeyFunctions.CameraRotateLeft, new CameraRotateInputCmdHandler(this, new(Math.PI / 2)))
            .Bind(EngineKeyFunctions.CameraRotateRight, new CameraRotateInputCmdHandler(this, new(Math.PI * 1.5)))
            .Bind(EngineKeyFunctions.MoveUp, new MoveInputCmdHandler(this, MoveButtons.Up))
            .Bind(EngineKeyFunctions.MoveLeft, new MoveInputCmdHandler(this, MoveButtons.Left))
            .Bind(EngineKeyFunctions.MoveRight, new MoveInputCmdHandler(this, MoveButtons.Right))
            .Bind(EngineKeyFunctions.MoveDown, new MoveInputCmdHandler(this, MoveButtons.Down))
            .Bind(EngineKeyFunctions.Walk, new MoveInputCmdHandler(this, MoveButtons.Walk))
            .Register<SharedMoverController>();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        CommandBinds.Unregister<SharedMoverController>();
    }

    public override void UpdateAfterSolve(bool prediction, float frameTime)
    {
        base.UpdateAfterSolve(prediction, frameTime);

        _movingEntities.Clear();
    }

    #region Event Handling

    private void OnAfterHandleState(Entity<InputMoverComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        ent.Comp.LastInputTick = GameTick.Zero;
        ent.Comp.LastInputSubTick = 0;

        if (ent.Comp.HeldMoveButtons == ent.Comp.LastHandledMoveButtons)
            return;

        RaiseMoveInputEvent(ent);
    }

    private void OnAnchorStateChanged(Entity<InputMoverComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (args.Anchored)
            return;

        PhysicsSystem.SetBodyType(ent, BodyType.KinematicController);
    }

    protected virtual void OnInit(Entity<InputMoverComponent> ent, ref ComponentInit args)
    {
        _metaData.AddFlag(ent, MetaDataFlags.ExtraTransformEvents);

        if (!_transformQuery.TryComp(ent, out var transform))
            return;

        if (!transform.ParentUid.IsValid())
            return;

        ent.Comp.Relative = transform.GridUid ?? transform.MapUid;
        ent.Comp.TargetRelativeRotation = Angle.Zero;
    }

    private void OnStartup(Entity<InputMoverComponent> ent, ref ComponentStartup args)
    {
        RefreshCanMove(ent.AsNullable());
        RefreshCanMoveWeightless(ent.AsNullable());
    }

    private void OnGridUidChanged(Entity<InputMoverComponent> ent, ref GridUidChangedEvent args)
    {
        if (ent.Comp.LifeStage < ComponentLifeStage.Running)
        {
            ent.Comp.Relative = args.Transform.GridUid ?? args.Transform.MapUid;
            DirtyField(ent, ent.Comp, nameof(InputMoverComponent.Relative));
            return;
        }

        ent.Comp.LerpTarget = TimeSpan.FromSeconds(InputMoverComponent.LerpTime) + _gameTiming.CurTime;
        DirtyField(ent, ent.Comp, nameof(InputMoverComponent.LerpTarget));
    }

    private void OnMapUidChanged(Entity<InputMoverComponent> ent, ref MapUidChangedEvent args)
    {
        ent.Comp.Relative = args.Transform.GridUid ?? args.Transform.MapUid;
        DirtyField(ent, ent.Comp, nameof(InputMoverComponent.Relative));

        if (ent.Comp.LifeStage < ComponentLifeStage.Running)
            return;

        ent.Comp.LerpTarget = TimeSpan.Zero;
        ent.Comp.RelativeRotation = Angle.Zero;
        ent.Comp.TargetRelativeRotation = Angle.Zero;
        DirtyFields(
            ent, ent.Comp, null,
            nameof(InputMoverComponent.LerpTarget),
            nameof(InputMoverComponent.RelativeRotation),
            nameof(InputMoverComponent.TargetRelativeRotation));
    }

    private void OnMindAdded(Entity<InputMoverComponent> ent, ref MindAddedMessage args)
    {
        if (args.Mind.Comp.Session?.Channel is not { } channel)
            return;

        var defaultSprinting = _netConfiguration.GetClientCVar(channel, WhiteCVars.DefaultSprinting);
        SetDefaultSprinting(ent.AsNullable(), defaultSprinting);
    }

    private void OnMindRemoved(Entity<InputMoverComponent> ent, ref MindRemovedMessage args)
    {
        SetDefaultSprinting(ent.AsNullable(), true);
    }

    private void OnPhysicsBodyTypeChanged(Entity<InputMoverComponent> ent, ref PhysicsBodyTypeChangedEvent args)
    {
        RefreshCanMove(ent.AsNullable());
    }

    private void OnTileFriction(Entity<InputMoverComponent> ent, ref TileFrictionEvent args)
    {
        if (!_physicsQuery.TryComp(ent, out var physics))
            return;

        if (physics.BodyStatus != BodyStatus.OnGround || _gravity.IsWeightless(ent, physics))
        {
            args.Modifier *= ent.Comp.WeightlessFriction;
            return;
        }

        args.Modifier *= ent.Comp.Friction;
    }

    private void OnUpdateCanMove(Entity<PhysicsComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.BodyType != BodyType.Static)
            return;

        args.CanMove = false;
    }

    private void OnToggleSprintingRequest(ToggleSprintingRequestEvent ev, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { Valid: true, } attached || !MoverQuery.TryComp(attached, out var mover))
        {
            Log.Warning($"User {args.SenderSession.Name} sent an invalid {nameof(ToggleSprintingRequestEvent)}");
            return;
        }

        SetDefaultSprinting((attached, mover), ev.Sprinting);
        HandleSubtick(mover, ev.SubTick);
    }

    #endregion

    #region Command Handling

    private sealed class CameraResetInputCmdHandler(SharedMoverController controller) : InputCmdHandler
    {
        public override bool HandleCmdMessage(IEntityManager entManager, ICommonSession? session, IFullInputCmdMessage message)
        {
            if (message.State != BoundKeyState.Up)
                return false;

            if (session?.AttachedEntity is not { } uid)
                return false;

            controller.ResetCamera(uid);
            return false;
        }
    }

    private sealed class CameraRotateInputCmdHandler(SharedMoverController controller, Angle angle) : InputCmdHandler
    {
        public override bool HandleCmdMessage(IEntityManager entManager, ICommonSession? session, IFullInputCmdMessage message)
        {
            if (message.State != BoundKeyState.Up)
                return false;

            if (session?.AttachedEntity is not { } uid)
                return false;

            controller.RotateCamera(uid, angle);
            return false;
        }
    }

    private sealed class MoveInputCmdHandler(SharedMoverController controller, MoveButtons button) : InputCmdHandler
    {
        public override bool HandleCmdMessage(IEntityManager entityManager, ICommonSession? session, IFullInputCmdMessage message)
        {
            if (session?.AttachedEntity is not { } uid)
                return false;

            controller.HandleInputMove(uid, button, message.SubTick, message.State == BoundKeyState.Down);
            return false;
        }
    }

    #endregion

    #region Public API

    /// <summary>
    /// Whether the physics body was moved by this controller during the current physics step.
    /// </summary>
    public bool IsMoving(EntityUid uid)
    {
        return _movingEntities.Contains(uid);
    }

    /// <summary>
    /// Returns the velocity reduced by the friction.
    /// </summary>
    /// <param name="velocity">The current velocity.</param>
    /// <param name="minimumFrictionSpeed">The speed below which no friction is applied.</param>
    /// <param name="friction">The friction to apply.</param>
    /// <param name="frameTime">The time step.</param>
    public Vector2 ApplyFriction(Vector2 velocity, float minimumFrictionSpeed, float friction, float frameTime)
    {
        var speed = velocity.Length();
        if (speed < minimumFrictionSpeed)
            return velocity;

        var drop = MathF.Max(_stopSpeed, speed) * friction * frameTime;
        var newSpeed = MathF.Max(0f, speed - drop);

        // Also guards against dividing by zero when the entity stands still.
        if (newSpeed.Equals(speed))
            return velocity;

        return velocity * (newSpeed / speed);
    }

    /// <summary>
    /// Recalculates <see cref="InputMoverComponent.CanMove"/> by raising <see cref="UpdateCanMoveEvent"/>.
    /// </summary>
    public void RefreshCanMove(Entity<InputMoverComponent?> ent)
    {
        if (!MoverQuery.Resolve(ent, ref ent.Comp, false))
            return;

        var ev = new UpdateCanMoveEvent(true);
        RaiseLocalEvent(ent, ref ev);

        if (ent.Comp.CanMove == ev.CanMove)
            return;

        ent.Comp.CanMove = ev.CanMove;
        DirtyField(ent, ent.Comp, nameof(InputMoverComponent.CanMove));
    }

    /// <summary>
    /// Recalculates <see cref="InputMoverComponent.CanMoveWeightless"/> by raising <see cref="UpdateCanMoveWeightlessEvent"/>.
    /// </summary>
    public void RefreshCanMoveWeightless(Entity<InputMoverComponent?> ent)
    {
        if (!MoverQuery.Resolve(ent, ref ent.Comp, false))
            return;

        var ev = new UpdateCanMoveWeightlessEvent(false);
        RaiseLocalEvent(ent, ref ev);

        if (ent.Comp.CanMoveWeightless == ev.CanMove)
            return;

        ent.Comp.CanMoveWeightless = ev.CanMove;
        DirtyField(ent, ent.Comp, nameof(InputMoverComponent.CanMoveWeightless));
    }

    /// <summary>
    /// Recalculates <see cref="InputMoverComponent.RotateTowards"/> by raising <see cref="UpdateRotateTowardsEvent"/>.
    /// </summary>
    public void RefreshRotateTowards(Entity<InputMoverComponent?> ent)
    {
        if (!MoverQuery.Resolve(ent, ref ent.Comp, false))
            return;

        var ev = new UpdateRotateTowardsEvent(true);
        RaiseLocalEvent(ent, ref ev);

        if (ent.Comp.RotateTowards == ev.RotateTowards)
            return;

        ent.Comp.RotateTowards = ev.RotateTowards;
        DirtyField(ent, ent.Comp, nameof(InputMoverComponent.RotateTowards));
    }

    public void ResetCamera(EntityUid uid)
    {
        if (_cameraRotationLocked)
            return;

        if (!MoverQuery.TryComp(uid, out var mover))
            return;

        mover.LerpTarget = TimeSpan.Zero;
        mover.TargetRelativeRotation = Angle.Zero;
        DirtyFields(uid, mover, null, nameof(InputMoverComponent.LerpTarget), nameof(InputMoverComponent.TargetRelativeRotation));
    }

    public void RotateCamera(EntityUid uid, Angle angle)
    {
        if (_cameraRotationLocked)
            return;

        if (!MoverQuery.TryComp(uid, out var mover))
            return;

        mover.TargetRelativeRotation += angle;
        DirtyField(uid, mover, nameof(InputMoverComponent.TargetRelativeRotation));
    }

    public void SetDefaultSprinting(Entity<InputMoverComponent?> ent, bool value)
    {
        if (!MoverQuery.Resolve(ent, ref ent.Comp))
            return;

        if (ent.Comp.DefaultSprinting == value)
            return;

        ent.Comp.DefaultSprinting = value;
        DirtyField(ent, ent.Comp, nameof(InputMoverComponent.DefaultSprinting));

        RaiseMoveInputEvent((ent, ent.Comp));
    }

    /// <summary>
    /// Returns the world rotation the movement inputs of the entity are relative to.
    /// </summary>
    public Angle GetRelativeRotation(Entity<InputMoverComponent> ent)
    {
        if (!_transformQuery.TryComp(ent.Comp.Relative, out var transform))
            return ent.Comp.RelativeRotation;

        return _transform.GetWorldRotation(transform) + ent.Comp.RelativeRotation;
    }

    /// <summary>
    /// Returns the buttons with opposite directions cancelling each other out.
    /// </summary>
    public static MoveButtons GetNormalizedMovement(MoveButtons buttons)
    {
        if ((buttons & (MoveButtons.Left | MoveButtons.Right)) == (MoveButtons.Left | MoveButtons.Right))
            buttons &= ~(MoveButtons.Left | MoveButtons.Right);

        if ((buttons & (MoveButtons.Up | MoveButtons.Down)) == (MoveButtons.Up | MoveButtons.Down))
            buttons &= ~(MoveButtons.Up | MoveButtons.Down);

        return buttons;
    }

    #endregion

    #region Private API

    /// <summary>
    /// Returns the movement input of the entity, split into the walking and sprinting parts.
    /// During the tick inputs came in, the parts are weighted by the fraction of the tick they were held for.
    /// </summary>
    private (Vector2 Walking, Vector2 Sprinting) GetVelocityInput(Entity<InputMoverComponent> ent)
    {
        var direction = DirectionFromButtons(ent.Comp.HeldMoveButtons);
        if (!_gameTiming.InSimulation || _gameTiming.CurTick > ent.Comp.LastInputTick)
            return ent.Comp.Sprinting ? (Vector2.Zero, direction) : (direction, Vector2.Zero);

        var walk = ent.Comp.CurTickWalkMovement;
        var sprint = ent.Comp.CurTickSprintMovement;
        direction *= (ushort.MaxValue - ent.Comp.LastInputSubTick) / (float) ushort.MaxValue;

        return ent.Comp.Sprinting ? (walk, sprint + direction) : (walk + direction, sprint);
    }

    #region Movement

    /// <summary>
    /// Runs a movement update of the entity: updates its relative rotation, then converts its inputs into velocity.
    /// </summary>
    protected void HandleMove(Entity<InputMoverComponent> ent, float frameTime)
    {
        if (!_transformQuery.TryComp(ent, out var transform))
            return;

        UpdateRelative((ent, ent, transform), frameTime);

        if (!ent.Comp.CanMove)
        {
            ent.Comp.WishDirection = Vector2.Zero;
            return;
        }

        var beforeEv = new BeforeHandleMoveEvent((ent, ent, transform));
        RaiseLocalEvent(ent, ref beforeEv);

        if (beforeEv.Handled)
        {
            ent.Comp.WishDirection = beforeEv.WishDirection;
            return;
        }

        if (!_physicsQuery.TryComp(ent, out var physics))
            return;

        // Entities that can fly without pushing off of anything, e.g. with a jetpack, can move in the air too.
        if (physics.BodyStatus != BodyStatus.OnGround && !ent.Comp.CanMoveInAir && !ent.Comp.CanMoveWeightless)
        {
            ent.Comp.WishDirection = Vector2.Zero;
            return;
        }

        _movingEntities.Add(ent);

        var weightless = _gravity.IsWeightless(ent, physics, transform);
        var velocity = physics.LinearVelocity;

        var wishDirection = CalculateWishDirection(ent, ent.Comp.WalkSpeed, ent.Comp.SprintSpeed);
        var moving = wishDirection != Vector2.Zero;
        var canPush = true;

        float friction;
        float acceleration;

        if (weightless)
        {
            wishDirection *= ent.Comp.WeightlessModifier;
            canPush = CanMoveWeightless((ent, ent.Comp, physics, transform));

            if (canPush)
                friction = _airFriction * (moving ? ent.Comp.WeightlessFriction : ent.Comp.WeightlessFrictionNoInput);
            else
                friction = _offGridDamping * ent.Comp.FrictionOffGrid;

            acceleration = ent.Comp.WeightlessAcceleration;
        }
        else
        {
            friction = _frictionModifier * (moving ? ent.Comp.Friction : ent.Comp.FrictionNoInput);
            acceleration = ent.Comp.Acceleration;
        }

        // This way friction never exceeds acceleration when you're trying to move.
        if (moving)
            friction = MathF.Min(friction, acceleration);
        friction = MathF.Max(friction, _minFriction);

        velocity = ApplyFriction(velocity, ent.Comp.MinimumFrictionSpeed, friction, frameTime);

        if (canPush)
            velocity = Accelerate(velocity, wishDirection, acceleration, frameTime);

        PhysicsSystem.SetLinearVelocity(ent, velocity, body: physics);
        PhysicsSystem.SetAngularVelocity(ent, 0, body: physics);

        ent.Comp.WishDirection = wishDirection;

        var afterEv = new AfterHandleMoveEvent((ent, ent, transform), moving, weightless);
        RaiseLocalEvent(ent, ref afterEv);

        if (!moving)
            return;

        RotateTowards((ent, ent, transform), wishDirection);
    }

    /// <summary>
    /// Returns the velocity accelerated towards the wish direction, without exceeding its length along it.
    /// Velocity perpendicular to the wish direction is left to friction.
    /// </summary>
    /// <param name="velocity">The current velocity.</param>
    /// <param name="wishDirection">The velocity the entity tries to reach.</param>
    /// <param name="acceleration">The acceleration, in fractions of the wish speed per second.</param>
    /// <param name="frameTime">The time step.</param>
    private static Vector2 Accelerate(Vector2 velocity, Vector2 wishDirection, float acceleration, float frameTime)
    {
        if (wishDirection == Vector2.Zero)
            return velocity;

        var wishSpeed = wishDirection.Length();
        var direction = wishDirection / wishSpeed;

        var speed = wishSpeed - Vector2.Dot(velocity, direction);
        if (speed <= 0f)
            return velocity;

        var accelerationSpeed = MathF.Min(acceleration * frameTime * wishSpeed, speed);
        return velocity + direction * accelerationSpeed;
    }

    /// <summary>
    /// Turns the entity to face the direction it moves in.
    /// </summary>
    private void RotateTowards(Entity<InputMoverComponent, TransformComponent> ent, Vector2 direction)
    {
        if (!ent.Comp1.RotateTowards)
            return;

        // TODO: This raises a move event for every moving mob, and another one is raised by the physics solver.
        var worldRotation = _transform.GetWorldRotation(ent.Comp2);
        _transform.SetLocalRotation(ent, ent.Comp2.LocalRotation + direction.ToWorldAngle() - worldRotation, ent.Comp2);
    }

    private Vector2 CalculateWishDirection(Entity<InputMoverComponent> ent, float walkSpeed, float sprintSpeed)
    {
        var (walk, sprint) = GetVelocityInput(ent);

        var total = walk * walkSpeed + sprint * sprintSpeed;
        if (!_relativeMovement || total == Vector2.Zero)
            return total;

        var wishDirection = GetRelativeRotation(ent).RotateVec(total);
        DebugTools.Assert(MathHelper.CloseToPercent(total.Length(), wishDirection.Length()));
        return wishDirection;
    }

    /// <summary>
    /// Whether the weightless entity has something to push off of.
    /// </summary>
    private bool CanMoveWeightless(Entity<InputMoverComponent, PhysicsComponent, TransformComponent> ent)
    {
        if (ent.Comp1.CanMoveWeightless)
            return true;

        if (ent.Comp3.GridUid != null)
            return true;

        var ev = new GetGrabRangeEvent(0f);
        RaiseLocalEvent(ent, ref ev);

        return ev.Range > 0f && IsAroundCollider((ent, ent.Comp2, ent.Comp3), ev.Range);
    }

    /// <summary>
    /// Whether there is an anchored collidable entity within the range around the body.
    /// </summary>
    private bool IsAroundCollider(Entity<PhysicsComponent, TransformComponent> body, float range)
    {
        var enlargedAABB = _lookup.GetWorldAABB(body, body.Comp2).Enlarged(range);

        _aroundColliderSet.Clear();
        _lookup.GetEntitiesIntersecting(body.Comp2.MapID, enlargedAABB, _aroundColliderSet, TouchingFlags);
        foreach (var entity in _aroundColliderSet)
        {
            if (entity == body.Owner || _transform.IsParentOf(body.Comp2, entity))
                continue;

            if (!_physicsQuery.TryComp(entity, out var physics))
                continue;

            if (physics.BodyType != BodyType.Static || !physics.CanCollide || (body.Comp1.CollisionMask & physics.CollisionLayer) == 0)
                continue;

            // TODO: Добавить ивент для валидации другими системами.
            return true;
        }

        return false;
    }

    #endregion

    #region Relative Rotation

    /// <summary>
    /// Switches the relative entity once the timer started by a grid change runs out
    /// and lerps the relative rotation towards its target.
    /// </summary>
    private void UpdateRelative(Entity<InputMoverComponent, TransformComponent> ent, float frameTime)
    {
        var updateEv = new BeforeUpdateRelativeEvent((ent, ent.Comp1));
        RaiseLocalEvent(ent, ref updateEv);

        if (updateEv.Handled)
            return;

        if (ent.Comp1.LerpTarget != TimeSpan.Zero && ent.Comp1.LerpTarget <= _gameTiming.CurTime)
        {
            ent.Comp1.LerpTarget = TimeSpan.Zero;
            DirtyField(ent, ent.Comp1, nameof(InputMoverComponent.LerpTarget));

            var relativeEv = new GetRelativeEntityEvent(ent.Comp2.GridUid ?? ent.Comp2.MapUid);
            RaiseLocalEvent(ent, ref relativeEv);

            SwitchRelative(ent, relativeEv.Relative);
        }

        LerpRotation(ent, frameTime);
    }

    /// <summary>
    /// Makes the movement relative to the new entity, keeping the world rotation of the camera.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Moving onto a map keeps the current rotation.</item>
    /// <item>Moving onto a grid snaps the target rotation to the nearest cardinal direction of the grid,
    /// or to zero if the camera rotation is locked.</item>
    /// </list>
    /// </remarks>
    private void SwitchRelative(Entity<InputMoverComponent> ent, EntityUid? relative)
    {
        if (ent.Comp.Relative == relative)
            return;

        var relativeRotation = GetRelativeRotation(ent);
        if (_transformQuery.TryComp(relative, out var relativeTransform))
            relativeRotation = (relativeRotation - _transform.GetWorldRotation(relativeTransform)).FlipPositive();

        var targetRotation = Angle.Zero;
        if (_mapQuery.HasComp(relative))
            targetRotation = relativeRotation.Reduced();
        else if (_gridQuery.HasComp(relative) && !_cameraRotationLocked)
            targetRotation = relativeRotation.GetCardinalDir().ToAngle().Reduced();

        ent.Comp.Relative = relative;
        ent.Comp.RelativeRotation = relativeRotation;
        ent.Comp.TargetRelativeRotation = targetRotation;
        DirtyFields(
            ent, ent.Comp, null,
            nameof(InputMoverComponent.Relative),
            nameof(InputMoverComponent.RelativeRotation),
            nameof(InputMoverComponent.TargetRelativeRotation));
    }

    /// <summary>
    /// Moves <see cref="InputMoverComponent.RelativeRotation"/> towards <see cref="InputMoverComponent.TargetRelativeRotation"/>.
    /// </summary>
    public void LerpRotation(Entity<InputMoverComponent> ent, float frameTime)
    {
        var diff = Angle.ShortestDistance(ent.Comp.RelativeRotation, ent.Comp.TargetRelativeRotation);
        if (diff == Angle.Zero)
            return;

        if (diff.EqualsApprox(Angle.Zero, 0.001))
        {
            ent.Comp.TargetRelativeRotation = ent.Comp.TargetRelativeRotation.FlipPositive();
            ent.Comp.RelativeRotation = ent.Comp.TargetRelativeRotation;
            DirtyFields(ent, ent.Comp, null, nameof(InputMoverComponent.RelativeRotation), nameof(InputMoverComponent.TargetRelativeRotation));
            return;
        }

        var adjustment = diff * RotationLerpSpeed * frameTime;
        var minAdjustment = MinRotationLerpSpeed * frameTime;

        adjustment = diff < 0 ? Math.Clamp(Math.Min(adjustment, -minAdjustment), diff, -diff) : Math.Clamp(Math.Max(adjustment, minAdjustment), -diff, diff);

        ent.Comp.RelativeRotation = (ent.Comp.RelativeRotation + adjustment).FlipPositive();
        DirtyField(ent, ent.Comp, nameof(InputMoverComponent.RelativeRotation));
    }

    #endregion

    #region Input

    private Vector2 DirectionFromButtons(MoveButtons buttons)
    {
        var table = _diagonalMovement ? DiagonalDirectionVectors : CardinalDirectionVectors;
        return table[(int) buttons & DirectionMask];
    }

    private void HandleInputMove(EntityUid uid, MoveButtons button, ushort subTick, bool enabled)
    {
        if (!MoverQuery.TryComp(uid, out var mover))
            return;

        var ev = new BeforeHandleInputMoveEvent((uid, mover), button, subTick, enabled);
        RaiseLocalEvent(uid, ref ev);

        if (ev.Handled)
            return;

        SetMoveInput((uid, mover), button, subTick, enabled);
    }

    protected virtual void RaiseMoveInputEvent(Entity<InputMoverComponent> ent)
    {
        var oldButtons = ent.Comp.LastHandledMoveButtons;
        ent.Comp.LastHandledMoveButtons = ent.Comp.HeldMoveButtons;

        var moveEvent = new MoveInputEvent(ent, oldButtons);
        RaiseLocalEvent(ent, ref moveEvent);
    }

    private void HandleSubtick(InputMoverComponent comp, ushort subTick)
    {
        ResetSubtick(comp);

        if (subTick < comp.LastInputSubTick)
            return;

        var fraction = (subTick - comp.LastInputSubTick) / (float) ushort.MaxValue;
        ref var movement = ref comp.Sprinting ? ref comp.CurTickSprintMovement : ref comp.CurTickWalkMovement;
        movement += DirectionFromButtons(comp.HeldMoveButtons) * fraction;
        comp.LastInputSubTick = subTick;
    }

    private void ResetSubtick(InputMoverComponent comp)
    {
        if (_gameTiming.CurTick <= comp.LastInputTick)
            return;

        comp.CurTickSprintMovement = Vector2.Zero;
        comp.CurTickWalkMovement = Vector2.Zero;
        comp.LastInputTick = _gameTiming.CurTick;
        comp.LastInputSubTick = 0;
    }

    protected void SetMoveInput(Entity<InputMoverComponent> ent, MoveButtons buttons)
    {
        if (ent.Comp.HeldMoveButtons == buttons)
            return;

        ent.Comp.HeldMoveButtons = buttons;
        DirtyField(ent, ent.Comp, nameof(InputMoverComponent.HeldMoveButtons));

        RaiseMoveInputEvent(ent);
    }

    private void SetMoveInput(Entity<InputMoverComponent> ent, MoveButtons button, ushort subTick, bool enabled)
    {
        HandleSubtick(ent.Comp, subTick);

        var buttons = ent.Comp.HeldMoveButtons;

        if (enabled)
            buttons |= button;
        else
            buttons &= ~button;

        SetMoveInput(ent, buttons);
    }

    private static Vector2 GetAxes(MoveButtons button)
    {
        var x = ((button & MoveButtons.Right) != 0 ? 1 : 0) - ((button & MoveButtons.Left) != 0 ? 1 : 0);
        var y = ((button & MoveButtons.Up) != 0 ? 1 : 0) - ((button & MoveButtons.Down) != 0 ? 1 : 0);
        return new (x, y);
    }

    private static Vector2[] BuildDirectionVectors(bool diagonal)
    {
        var table = new Vector2[DirectionMask + 1];
        for (var i = 0; i < table.Length; i++)
        {
            var (x, y) = GetAxes((MoveButtons) i);
            if (!diagonal && x != 0)
                y = 0;

            var vec = new Vector2(x, y);
            table[i] = vec == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(vec);
        }

        return table;
    }

    #endregion

    #endregion
}

/// <summary>
/// Raised on an entity after its inputs are converted into velocity.
/// </summary>
/// <param name="Entity">The entity whose move.</param>
/// <param name="Moving">Shows whether the entity is currently moving.</param>
/// <param name="Weightless">Shows whether the entity is currently weightless.</param>
[ByRefEvent]
public readonly record struct AfterHandleMoveEvent(Entity<InputMoverComponent, TransformComponent> Entity, bool Moving, bool Weightless);

/// <summary>
/// Raised on an entity before a movement input is applied to it.
/// Handle it to consume the input, e.g. to forward it to another entity.
/// </summary>
[ByRefEvent]
public record struct BeforeHandleInputMoveEvent(Entity<InputMoverComponent> Entity, MoveButtons Button, ushort SubTick, bool Enabled)
{
    /// <summary>
    /// Determines whether move was processed by an external move handler.
    /// </summary>
    public bool Handled = false;
}

/// <summary>
/// Raised on an entity before its inputs are converted into velocity.
/// Handle it to move the entity in some other way.
/// </summary>
[ByRefEvent]
public record struct BeforeHandleMoveEvent(Entity<InputMoverComponent, TransformComponent> Entity)
{
    /// <summary>
    /// Determines whether movement was processed by an external move handler.
    /// </summary>
    public bool Handled = false;

    /// <summary>
    /// The wish direction to store on the mover if the movement was handled.
    /// </summary>
    public Vector2 WishDirection = Vector2.Zero;
}

/// <summary>
/// Raised on an entity before its relative rotation is updated.
/// Handle it to control the rotation in some other way, e.g. to copy it from another entity.
/// </summary>
[ByRefEvent]
public record struct BeforeUpdateRelativeEvent(Entity<InputMoverComponent> Entity)
{
    /// <summary>
    /// Determines whether the relative rotation was updated by an external handler.
    /// </summary>
    public bool Handled = false;
}

/// <summary>
/// Raised on an entity once the timer started by a grid change runs out, to get the entity its movement becomes relative to.
/// </summary>
/// <param name="Relative">The grid or map of the entity by default.</param>
[ByRefEvent]
public record struct GetRelativeEntityEvent(EntityUid? Relative);

/// <summary>
/// Raised on an entity to get the entity that controls its movement and predicts its effects, e.g. footstep sounds.
/// </summary>
/// <param name="Controller">The entity itself by default.</param>
[ByRefEvent]
public record struct GetMoverControllerEvent(EntityUid Controller);

/// <summary>
/// Raised on an entity whenever its held movement buttons change.
/// </summary>
/// <param name="Entity">The entity whose inputs changed. Its component already holds the new buttons.</param>
/// <param name="OldMovement">The buttons held before the change.</param>
[ByRefEvent]
public readonly record struct MoveInputEvent(Entity<InputMoverComponent> Entity, MoveButtons OldMovement)
{
    /// <summary>
    /// Whether any direction button is held now.
    /// </summary>
    public bool HasDirectionalMovement => Entity.Comp.HasDirectionalMovement;
}

/// <summary>
/// Raised on the entity whose inputs are now relayed to another entity, or no longer are.
/// </summary>
[ByRefEvent]
public readonly record struct MoverChangedEvent(EntityUid OldMover, EntityUid NewMover);

/// <summary>
/// Raised on an entity to recalculate <see cref="InputMoverComponent.CanMove"/>. Set <see cref="CanMove"/> to false to forbid moving.
/// </summary>
[ByRefEvent]
public record struct UpdateCanMoveEvent(bool CanMove);

/// <summary>
/// Raised on an entity to recalculate <see cref="InputMoverComponent.CanMoveWeightless"/>.
/// Set <see cref="CanMove"/> to true to let it move while weightless without anything to push off of.
/// </summary>
[ByRefEvent]
public record struct UpdateCanMoveWeightlessEvent(bool CanMove);

/// <summary>
/// Raised on an entity to recalculate <see cref="InputMoverComponent.RotateTowards"/>.
/// </summary>
[ByRefEvent]
public record struct UpdateRotateTowardsEvent(bool RotateTowards);

/// <summary>
/// Raised on a weightless entity to get how far it can reach to grab something and push off of it.
/// </summary>
/// <param name="Range">The reach in tiles. Zero by default, which means the entity can't grab anything.</param>
[ByRefEvent]
public record struct GetGrabRangeEvent(float Range);

/// <summary>
/// Sent by a client to change <see cref="InputMoverComponent.DefaultSprinting"/> of its entity.
/// </summary>
[Serializable, NetSerializable]
public sealed class ToggleSprintingRequestEvent(bool sprinting, ushort subTick) : EntityEventArgs
{
    public bool Sprinting = sprinting;
    public ushort SubTick = subTick;
}
