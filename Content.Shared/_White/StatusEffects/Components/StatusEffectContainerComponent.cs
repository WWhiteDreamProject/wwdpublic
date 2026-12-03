using Content.Shared._White.StatusEffects.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared._White.StatusEffects.Components;

/// <summary>
/// Adds container for status effect entities that are applied to entity.
/// Is applied automatically upon adding any status effect.
/// Can be used for tracking currently applied status effects.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(WhiteStatusEffectsSystem))]
public sealed partial class StatusEffectContainerComponent : Component
{
    /// <summary>
    /// Container ID for status effects.
    /// </summary>
    public const string ContainerId = "status-effects";

    /// <summary>
    /// The actual container holding references to the active status effects
    /// </summary>
    [ViewVariables]
    public Container? ActiveEffects;
}
