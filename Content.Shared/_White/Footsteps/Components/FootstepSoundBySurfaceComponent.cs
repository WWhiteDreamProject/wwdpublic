using Robust.Shared.GameStates;

namespace Content.Shared._White.Footsteps.Components;

/// <summary>
/// Determines whether the footstep sounds of a given entity are processed by any FootstepSoundSurfaceComponent.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class FootstepSoundBySurfaceComponent : Component;
