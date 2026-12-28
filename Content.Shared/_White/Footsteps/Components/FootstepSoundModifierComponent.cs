using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._White.Footsteps.Components;

/// <summary>
/// Determines the sound produced by footsteps when interacting with this entity.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FootstepSoundModifierComponent : Component
{
    /// <summary>
    /// Priority for audio processing by this specific handler. Priority is ranked from highest to lowest.
    /// </summary>
    [DataField]
    public int Priority;

    /// <summary>
    /// The sound of footsteps.
    /// </summary>
    [DataField, AutoNetworkedField]
    public SoundSpecifier? Sound;
}
