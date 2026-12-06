using Content.Shared._White.Footsteps.Systems;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._White.Footsteps.Components;

/// <summary>
/// Allows entities to produce footstep sounds.
/// </summary>
[Access(typeof(FootstepSoundSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class FootstepSoundComponent : Component
{
    /// <summary>
    /// The distance one must cover by sprinting in order to produce a sound.
    /// </summary>
    [DataField]
    public float SprintDistance = 2;

    /// <summary>
    /// Sound volume while sprinting.
    /// </summary>
    [DataField]
    public float SprintVolume = 3.5f;

    /// <summary>
    /// The distance one must cover by walking in order to produce a sound.
    /// </summary>
    [DataField]
    public float WalkDistance = 1.5f;

    /// <summary>
    /// Sound volume while walking.
    /// </summary>
    [DataField]
    public float WalkVolume = 1.5f;

    /// <summary>
    /// Latest processing coordinates.
    /// </summary>
    [ViewVariables]
    public MapCoordinates LastPosition;

    /// <summary>
    /// The distance covered since the previous sound emission.
    /// </summary>
    [ViewVariables]
    public float Distance;

    /// <summary>
    /// The sound of footsteps.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public SoundSpecifier? Sound;
}
