using Robust.Shared.GameStates;

namespace Content.Shared._White.Footsteps.Components;

/// <summary>
/// Determines whether the footstep sounds of a given entity are processed by any FootstepSoundSurfaceComponent.
/// </summary>
[RegisterComponent, NetworkedComponent, UnsavedComponent]
public sealed partial class FootstepSoundBySurfaceComponent : Component;
