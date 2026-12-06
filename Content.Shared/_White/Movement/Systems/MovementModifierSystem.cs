using System.Diagnostics.CodeAnalysis;
using Content.Shared._White.Movement.Components;
using Content.Shared.Inventory;
using Robust.Shared.Timing;

namespace Content.Shared._White.Movement.Systems;

/// <summary>
/// Lets several systems modify the movement values of <see cref="InputMoverComponent"/> at once.
/// </summary>
public sealed class MovementModifierSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _gameTiming = default!;

    private EntityQuery<InputMoverComponent> _moverQuery;
    private EntityQuery<MovementModifierComponent> _modifierQuery;

    public override void Initialize()
    {
        base.Initialize();

        _moverQuery = GetEntityQuery<InputMoverComponent>();
        _modifierQuery = GetEntityQuery<MovementModifierComponent>();
    }

    #region Public API

    /// <summary>
    /// Changes the base walk speed, sprint speed and acceleration of the entity and recalculates its current values.
    /// </summary>
    /// <param name="ent">The entity whose values to change.</param>
    /// <param name="acceleration">The new base acceleration.</param>
    /// <param name="sprint">The new base sprint speed.</param>
    /// <param name="walk">The new base walk speed.</param>
    public void ChangeBaseSpeed(Entity<InputMoverComponent?, MovementModifierComponent?> ent, float acceleration, float sprint, float walk)
    {
        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2))
            return;

        ent.Comp2.BaseAcceleration = acceleration;
        ent.Comp2.BaseSprintSpeed = sprint;
        ent.Comp2.BaseWalkSpeed = walk;
        DirtyFields(ent, ent.Comp2, null, nameof(MovementModifierComponent.BaseAcceleration), nameof(MovementModifierComponent.BaseSprintSpeed), nameof(MovementModifierComponent.BaseWalkSpeed));

        RefreshMovementSpeedModifiers(ent);
        RefreshFrictionModifiers(ent);
    }

    /// <summary>
    /// Changes the base friction and acceleration of the entity and recalculates its current values.
    /// </summary>
    /// <param name="ent">The entity whose values to change.</param>
    /// <param name="friction">The new base friction while providing inputs.</param>
    /// <param name="frictionNoInput">The new base friction while not providing inputs.</param>
    /// <param name="acceleration">The new base acceleration.</param>
    public void ChangeBaseFriction(Entity<InputMoverComponent?, MovementModifierComponent?> ent, float friction, float frictionNoInput, float acceleration)
    {
        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2))
            return;

        ent.Comp2.BaseAcceleration = acceleration;
        ent.Comp2.BaseFriction = friction;
        ent.Comp2.BaseFrictionNoInput = frictionNoInput;
        DirtyFields(ent, ent.Comp2, null, nameof(MovementModifierComponent.BaseAcceleration), nameof(MovementModifierComponent.BaseFriction), nameof(MovementModifierComponent.BaseFrictionNoInput));

        RefreshFrictionModifiers(ent);
    }

    /// <summary>
    /// Recalculates the walk and sprint speed of the entity.
    /// Raises <see cref="RefreshMovementSpeedModifiersEvent"/> to collect the modifiers.
    /// </summary>
    /// <param name="ent">The entity whose values to recalculate.</param>
    public void RefreshMovementSpeedModifiers(Entity<InputMoverComponent?, MovementModifierComponent?> ent)
    {
        if (_gameTiming.ApplyingState)
            return;

        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2))
            return;

        var ev = new RefreshMovementSpeedModifiersEvent();
        RaiseLocalEvent(ent, ref ev);

        ent.Comp1.SprintSpeed = ent.Comp2.BaseSprintSpeed * ev.SprintSpeedModifier;
        ent.Comp1.WalkSpeed = ent.Comp2.BaseWalkSpeed * ev.WalkSpeedModifier;
        DirtyFields(ent, ent.Comp1, null, nameof(InputMoverComponent.SprintSpeed), nameof(InputMoverComponent.WalkSpeed));
    }

    /// <summary>
    /// Recalculates the friction and acceleration of the entity on the ground.
    /// Raises <see cref="RefreshFrictionModifiersEvent"/> to collect the modifiers.
    /// </summary>
    /// <param name="ent">The entity whose values to recalculate.</param>
    public void RefreshFrictionModifiers(Entity<InputMoverComponent?, MovementModifierComponent?> ent)
    {
        if (_gameTiming.ApplyingState)
            return;

        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2))
            return;

        var ev = new RefreshFrictionModifiersEvent
        {
            Acceleration = ent.Comp2.BaseAcceleration,
            Friction = ent.Comp2.BaseFriction,
            FrictionNoInput = ent.Comp2.BaseFrictionNoInput
        };
        RaiseLocalEvent(ent, ref ev);

        ent.Comp1.Acceleration = ev.Acceleration * ev.AccelerationModifier;
        ent.Comp1.Friction = ev.Friction * ev.FrictionModifier;
        ent.Comp1.FrictionNoInput = ev.FrictionNoInput * ev.FrictionNoInputModifier;
        DirtyFields(ent, ent.Comp1, null, nameof(InputMoverComponent.Acceleration), nameof(InputMoverComponent.Friction), nameof(InputMoverComponent.FrictionNoInput));
    }

    /// <summary>
    /// Recalculates the weightless acceleration, friction and speed modifier of the entity.
    /// Raises <see cref="RefreshWeightlessModifiersEvent"/> to collect the modifiers.
    /// </summary>
    /// <param name="ent">The entity whose values to recalculate.</param>
    public void RefreshWeightlessModifiers(Entity<InputMoverComponent?, MovementModifierComponent?> ent)
    {
        if (_gameTiming.ApplyingState)
            return;

        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2))
            return;

        var ev = new RefreshWeightlessModifiersEvent
        {
            Acceleration = ent.Comp2.BaseWeightlessAcceleration,
            Friction = ent.Comp2.BaseWeightlessFriction,
            FrictionNoInput = ent.Comp2.BaseWeightlessFrictionNoInput,
            Modifier = ent.Comp2.BaseWeightlessModifier
        };
        RaiseLocalEvent(ent, ref ev);

        ent.Comp1.WeightlessAcceleration = ev.Acceleration * ev.AccelerationMod;
        ent.Comp1.WeightlessFriction = ev.Friction * ev.FrictionMod;
        ent.Comp1.WeightlessFrictionNoInput = ev.FrictionNoInput * ev.FrictionNoInputMod;
        ent.Comp1.WeightlessModifier = ev.Modifier * ev.ModifierMod;
        DirtyFields(
            ent,
            ent.Comp1,
            null, 
            nameof(InputMoverComponent.WeightlessAcceleration),
            nameof(InputMoverComponent.WeightlessFriction),
            nameof(InputMoverComponent.WeightlessFrictionNoInput),
            nameof(InputMoverComponent.WeightlessModifier));
    }

    #endregion

    #region Private API

    private bool Resolve(EntityUid uid, [NotNullWhen(true)] ref InputMoverComponent? mover, [NotNullWhen(true)] ref MovementModifierComponent? modifier)
    {
        if (!_moverQuery.Resolve(uid, ref mover, false))
            return false;

        if (_modifierQuery.Resolve(uid, ref modifier, false))
            return true;

        modifier = EnsureComp<MovementModifierComponent>(uid);
        modifier.BaseAcceleration = mover.Acceleration;
        modifier.BaseFriction = mover.Friction;
        modifier.BaseFrictionOffGrid = mover.FrictionOffGrid;
        modifier.BaseFrictionNoInput = mover.FrictionNoInput;
        modifier.BaseSprintSpeed = mover.SprintSpeed;
        modifier.BaseWalkSpeed = mover.WalkSpeed;
        modifier.BaseWeightlessAcceleration = mover.WeightlessAcceleration;
        modifier.BaseWeightlessFriction = mover.WeightlessFriction;
        modifier.BaseWeightlessFrictionNoInput = mover.WeightlessFrictionNoInput;
        modifier.BaseWeightlessModifier = mover.WeightlessModifier;
        Dirty(uid, modifier);

        return true;
    }

    #endregion
}

/// <summary>
/// Raised on an entity to collect the modifiers of its friction and acceleration on the ground.
/// Relayed to its inventory, except pockets.
/// </summary>
[ByRefEvent]
public record struct RefreshFrictionModifiersEvent() : IInventoryRelayEvent
{
    SlotFlags IInventoryRelayEvent.TargetSlots => ~SlotFlags.POCKET;

    /// <summary>
    /// The acceleration on the ground. Starts at the base value, handlers may replace it.
    /// </summary>
    public float Acceleration;

    /// <summary>
    /// The acceleration modifier.
    /// </summary>
    public float AccelerationModifier = 1.0f;

    /// <summary>
    /// The friction modifier.
    /// </summary>
    public float FrictionModifier = 1.0f;

    /// <summary>
    /// The friction on the ground while providing inputs. Starts at the base value, handlers may replace it.
    /// </summary>
    public float Friction;

    /// <summary>
    /// The friction no input modifier.
    /// </summary>
    public float FrictionNoInputModifier = 1.0f;

    /// <summary>
    /// The friction on the ground while not providing inputs. Starts at the base value, handlers may replace it.
    /// </summary>
    public float FrictionNoInput;

    /// <summary>
    /// Multiplies the acceleration by the given modifier.
    /// </summary>
    public void ModifyAcceleration(float acceleration)
    {
        AccelerationModifier *= acceleration;
    }

    /// <summary>
    /// Multiplies the friction with and without inputs by the given modifiers.
    /// </summary>
    public void ModifyFriction(float friction, float noInput)
    {
        FrictionModifier *= friction;
        FrictionNoInputModifier *= noInput;
    }

    /// <summary>
    /// Multiplies the friction with and without inputs by the same modifier.
    /// </summary>
    public void ModifyFriction(float friction)
    {
        ModifyFriction(friction, friction);
    }
}

/// <summary>
/// Raised on an entity to collect the modifiers of its walk and sprint speed.
/// Relayed to its inventory, except pockets.
/// </summary>
[ByRefEvent]
public record struct RefreshMovementSpeedModifiersEvent() : IInventoryRelayEvent
{
    SlotFlags IInventoryRelayEvent.TargetSlots => ~SlotFlags.POCKET;

    /// <summary>
    /// The total walk speed modifier.
    /// </summary>
    public float WalkSpeedModifier = 1.0f;

    /// <summary>
    /// The total sprint speed modifier.
    /// </summary>
    public float SprintSpeedModifier = 1.0f;

    /// <summary>
    /// Multiplies the walk and sprint speed by the given modifiers.
    /// </summary>
    public void ModifySpeed(float walk, float sprint)
    {
        WalkSpeedModifier *= walk;
        SprintSpeedModifier *= sprint;
    }

    /// <summary>
    /// Multiplies the walk and sprint speed by the same modifier.
    /// </summary>
    public void ModifySpeed(float mod)
    {
        ModifySpeed(mod, mod);
    }
}

/// <summary>
/// Raised on an entity to collect the modifiers of its weightless movement.
/// Base values and multipliers are kept separately, so handlers can either replace the base or scale it.
/// </summary>
[ByRefEvent]
public record struct RefreshWeightlessModifiersEvent()
{
    /// <summary>
    /// The weightless acceleration.
    /// </summary>
    public float Acceleration;

    /// <summary>
    /// The multiplier of <see cref="Acceleration"/>.
    /// </summary>
    public float AccelerationMod = 1.0f;

    /// <summary>
    /// The weightless friction while providing inputs.
    /// </summary>
    public float Friction;

    /// <summary>
    /// The multiplier of <see cref="Friction"/>.
    /// </summary>
    public float FrictionMod = 1.0f;

    /// <summary>
    /// The weightless friction while not providing inputs.
    /// </summary>
    public float FrictionNoInput;

    /// <summary>
    /// The multiplier of <see cref="FrictionNoInput"/>.
    /// </summary>
    public float FrictionNoInputMod = 1.0f;

    /// <summary>
    /// The weightless speed modifier.
    /// </summary>
    public float Modifier;

    /// <summary>
    /// The multiplier of <see cref="Modifier"/>.
    /// </summary>
    public float ModifierMod = 1.0f;

    /// <summary>
    /// Multiplies the acceleration and the speed modifier by the given multipliers.
    /// </summary>
    public void ModifyAcceleration(float acceleration, float modifier)
    {
        AccelerationMod *= acceleration;
        ModifierMod *= modifier;
    }

    /// <summary>
    /// Multiplies the acceleration and the speed modifier by the same multiplier.
    /// </summary>
    public void ModifyAcceleration(float modifier)
    {
        ModifyAcceleration(modifier, modifier);
    }

    /// <summary>
    /// Multiplies the friction with and without inputs by the given multipliers.
    /// </summary>
    public void ModifyFriction(float friction, float noInput)
    {
        FrictionMod *= friction;
        FrictionNoInputMod *= noInput;
    }

    /// <summary>
    /// Multiplies the friction with and without inputs by the same multiplier.
    /// </summary>
    public void ModifyFriction(float friction)
    {
        ModifyFriction(friction, friction);
    }
}
