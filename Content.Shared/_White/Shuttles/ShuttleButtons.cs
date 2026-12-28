namespace Content.Shared._White.Shuttles;

/// <summary>
/// The shuttle piloting buttons held by a pilot.
/// </summary>
[Flags]
public enum ShuttleButtons : byte
{
    None = 0,
    StrafeUp = 1 << 0,
    StrafeDown = 1 << 1,
    StrafeLeft = 1 << 2,
    StrafeRight = 1 << 3,
    RotateLeft = 1 << 4,
    RotateRight = 1 << 5,
    Brake = 1 << 6,
}
