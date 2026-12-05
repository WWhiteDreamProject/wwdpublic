using Content.Shared._White.Vision.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._White.Vision.Components;

/// <summary>
/// Used in conjunction with <see cref="Content.Shared._White.StatusEffects.Components.StatusEffectComponent"/>
/// to blur the vision of the entity the status effect is applied to.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(BlurryVisionSystem))]
[EntityCategory("StatusEffects")]
public sealed partial class BlurryVisionStatusEffectComponent : Component
{
    /// <summary>
    /// Amount of blur added to the target's vision while the status effect is active.
    /// Stacks with eye damage and other blur status effects.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Magnitude = 4f;

    /// <summary>
    /// If true, this status effect has been applied.
    /// </summary>
    [ViewVariables]
    public bool Applied;
}
