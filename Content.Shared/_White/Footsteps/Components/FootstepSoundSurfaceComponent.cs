using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._White.Footsteps.Components;

/// <summary>
/// Determines the sound produced by footsteps when moving across this entity.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class FootstepSoundSurfaceComponent : Component
{
    /// <summary>
    /// Priority for audio processing by this specific handler. Priority is ranked from highest to lowest.
    /// </summary>
    [DataField]
    public int Priority;

    /// <summary>
    /// The sound of footsteps.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;
}
