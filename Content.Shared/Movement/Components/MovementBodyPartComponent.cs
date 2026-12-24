using Robust.Shared.GameStates;

namespace Content.Shared.Movement.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class MovementBodyPartComponent : Component
{
    // WD EDIT START
    public const float DefaultWalkSpeed = 3f;
    public const float DefaultSprintSpeed = 5f;
    public const float DefaultAcceleration = 20f;
    // WD EDIT END

    [DataField("walkSpeed")]
    public float WalkSpeed = DefaultWalkSpeed; // WD EDIT

    [DataField("sprintSpeed")]
    public float SprintSpeed = DefaultSprintSpeed; // WD EDIT

    [DataField("acceleration")]
    public float Acceleration = DefaultAcceleration; // WD EDIT
}
