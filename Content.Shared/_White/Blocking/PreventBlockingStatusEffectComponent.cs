using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._White.Blocking;

/// <summary>
/// Used in conjunction with <see cref="Content.Shared._White.StatusEffects.Components.StatusEffectComponent"/>
/// to prevent the entity the status effect is applied to from blocking melee attacks.
/// </summary>
[RegisterComponent, NetworkedComponent]
[EntityCategory("StatusEffects")]
public sealed partial class PreventBlockingStatusEffectComponent : Component;
