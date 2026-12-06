using Content.Shared._White.Movement.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared._White.Movement.Components;

/// <summary>
/// Remembers the unmodified movement values of an entity whose <see cref="InputMoverComponent"/> values
/// were changed by <see cref="MovementModifierSystem"/>, so they can be recalculated from scratch
/// without touching the values changed by anything else.
/// Added on the first modification.
/// </summary>
/// <remarks>
/// Base values are defined in yaml on <see cref="InputMoverComponent"/>.
/// While this component exists, change them through <see cref="MovementModifierSystem"/>,
/// otherwise the next refresh reverts the change.
/// </remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MovementModifierSystem))]
public sealed partial class MovementModifierComponent : Component
{
    [DataField, AutoNetworkedField]
    public float BaseAcceleration;

    [DataField, AutoNetworkedField]
    public float BaseFriction;

    [DataField, AutoNetworkedField]
    public float BaseFrictionOffGrid;

    [DataField, AutoNetworkedField]
    public float BaseFrictionNoInput;

    [DataField, AutoNetworkedField]
    public float BaseSprintSpeed;

    [DataField, AutoNetworkedField]
    public float BaseWalkSpeed;

    [DataField, AutoNetworkedField]
    public float BaseWeightlessAcceleration;

    [DataField, AutoNetworkedField]
    public float BaseWeightlessFriction;

    [DataField, AutoNetworkedField]
    public float BaseWeightlessFrictionNoInput;

    [DataField, AutoNetworkedField]
    public float BaseWeightlessModifier;
}
