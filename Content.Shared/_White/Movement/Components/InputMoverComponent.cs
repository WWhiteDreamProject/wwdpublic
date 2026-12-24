using System.Numerics;
using Content.Shared._White.Movement.Controllers;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Timing;

namespace Content.Shared._White.Movement.Components;

/// <summary>
/// Allows an entity to be moved by player or NPC inputs. Inputs are converted into movement by <see cref="SharedMoverController"/>.
/// </summary>
/// <remarks>
/// <para>
/// This component has to be able to handle server TPS being lower than client FPS,
/// while still having perfectly responsive movement client side.
/// We do this by keeping track of the exact sub-tick values that inputs are pressed on the client,
/// and then building a total movement vector based on those sub-tick steps.
/// </para>
/// <para>
/// We keep track of the last sub-tick a movement input came in.
/// Then, when a new input comes in, we calculate the fraction of the tick the LAST input was active for
/// (new sub-tick - last sub-tick) and add it to the total-this-tick movement vector
/// by multiplying that fraction by the movement direction for the last input.
/// This allows us to incrementally build the movement vector for the current tick,
/// without having to keep track of some kind of list of inputs and calculating it later.
/// </para>
/// <para>
/// We have to keep track of a separate movement vector for walking and sprinting,
/// since we don't know the movement speed while processing inputs.
/// We change which vector we write into based on whether we were sprinting after the previous input.
/// </para>
/// <para>
/// The state is networked with field deltas, so use <c>DirtyField</c> with the changed field instead of <c>Dirty</c>.
/// </para>
/// </remarks>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState(true, true), AutoGenerateComponentPause]
public sealed partial class InputMoverComponent : Component
{
    /// <summary>
    /// The time it takes for the movement to become relative to a new grid or map after traversing onto it.
    /// </summary>
    public const float LerpTime = 1.0f;

    /// <summary>
    /// Whether the entity is currently allowed to move in air.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool CanMoveInAir;

    /// <summary>
    /// The acceleration of the entity while standing on the ground.
    /// Multiplied by the acceleration of the tile.
    /// If it is ever less than the friction, the entity will be slower.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Acceleration = 20f;

    /// <summary>
    /// The friction of the entity while standing on the ground and providing inputs.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Friction = 2.5f;

    /// <summary>
    /// The friction of the entity while weightless and not touching anything.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float FrictionOffGrid = 1f;

    /// <summary>
    /// The friction of the entity while standing on the ground and not providing inputs.
    /// Multiplied by the <c>physics.tile_friction</c> CVar and the friction of the tile.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float FrictionNoInput = 2.5f;

    /// <summary>
    /// The minimum speed the entity has to be moving at before friction is applied.
    /// </summary>
    [DataField]
    public float MinimumFrictionSpeed = 0.005f;

    /// <summary>
    /// The sprint speed of the entity, in tiles per second.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SprintSpeed = 4.5f;

    /// <summary>
    /// The walk speed of the entity, in tiles per second.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float WalkSpeed = 2.5f;

    /// <summary>
    /// The acceleration of the entity while weightless and touching something to push off of.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float WeightlessAcceleration = 1f;

    /// <summary>
    /// The friction of the entity while weightless, touching something and providing inputs.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float WeightlessFriction = 1f;

    /// <summary>
    /// The friction of the entity while weightless, touching something and not providing inputs.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float WeightlessFrictionNoInput = 1f;

    /// <summary>
    /// The multiplier of the walk and sprint speed while weightless.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float WeightlessModifier = 0.7f;

    /// <summary>
    /// If we traverse on / off a grid then set a timer to update our relative inputs.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan LerpTarget;

    /// <summary>
    /// The current relative rotation. This will lerp towards the <see cref="TargetRelativeRotation"/>.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public Angle RelativeRotation;

    /// <summary>
    /// Although our movement might be relative to a particular entity we may have an additional relative rotation
    /// e.g. if we've snapped to a different cardinal direction.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public Angle TargetRelativeRotation = Angle.Zero;

    /// <summary>
    /// Whether the entity is currently allowed to move.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool CanMove = true;

    /// <summary>
    /// Whether the entity can move while weightless without anything to push off of, e.g. with a jetpack.
    /// Calculated by <see cref="SharedMoverController.RefreshCanMoveWeightless"/>, do not set it directly.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool CanMoveWeightless;

    /// <summary>
    /// Inverts the meaning of <see cref="MoveButtons.Walk"/>.
    /// If true, the entity walks by default and holding the button makes it sprint,
    /// if false, the entity sprints by default and holding the button makes it walk.
    /// </summary>
    /// <remarks>
    /// Despite the name, it is set from the client's <c>DefaultWalk</c> CVar for players.
    /// Kept as is to preserve the behaviour of the old component.
    /// </remarks>
    [ViewVariables, AutoNetworkedField]
    public bool DefaultSprinting = true;

    /// <summary>
    /// Does our input indicate actual movement, and not just modifiers?
    /// </summary>
    /// <remarks>
    /// This can be useful to filter out input from just pressing the walk button with no directions, for example.
    /// </remarks>
    [ViewVariables]
    public bool HasDirectionalMovement => (HeldMoveButtons & MoveButtons.AnyDirection) != MoveButtons.None;

    /// <summary>
    /// Whether the entity should rotate in the direction of motion.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool RotateTowards = true;

    /// <summary>
    /// Whether the entity is currently sprinting, taking <see cref="DefaultSprinting"/> into account.
    /// </summary>
    [ViewVariables]
    public bool Sprinting => DefaultSprinting ? (HeldMoveButtons & MoveButtons.Walk) != 0x0 : (HeldMoveButtons & MoveButtons.Walk) == 0x0;

    /// <summary>
    /// Entity our movement is relative to, the grid or map we are on.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Relative;

    /// <summary>
    /// The tick the last input came in.
    /// </summary>
    [ViewVariables]
    public GameTick LastInputTick;

    /// <summary>
    /// The movement buttons currently held.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public MoveButtons HeldMoveButtons = MoveButtons.None;

    /// <summary>
    /// The buttons that the move input events were last raised for.
    /// Used to detect button changes after a state was applied, since the generated state handling
    /// overwrites <see cref="HeldMoveButtons"/> before we can compare it.
    /// </summary>
    [ViewVariables]
    public MoveButtons LastHandledMoveButtons = MoveButtons.None;

    /// <summary>
    /// The sub-tick of <see cref="LastInputTick"/> the last input came in.
    /// </summary>
    [ViewVariables]
    public ushort LastInputSubTick;

    /// <summary>
    /// The sprint movement accumulated during the current tick, before the last input.
    /// </summary>
    [ViewVariables]
    public Vector2 CurTickSprintMovement;

    /// <summary>
    /// The walk movement accumulated during the current tick, before the last input.
    /// </summary>
    [ViewVariables]
    public Vector2 CurTickWalkMovement;

    /// <summary>
    /// The world-space velocity the entity tried to reach during the last movement update.
    /// </summary>
    /// <remarks>
    /// Not networked, the client calculates it on its own while predicting.
    /// </remarks>
    [ViewVariables]
    public Vector2 WishDirection;
}
