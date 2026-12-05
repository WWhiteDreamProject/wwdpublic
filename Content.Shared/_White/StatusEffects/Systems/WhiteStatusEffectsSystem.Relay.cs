using Content.Shared._White.StatusEffects.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Rejuvenate;

namespace Content.Shared._White.StatusEffects.Systems;

public sealed partial class WhiteStatusEffectsSystem
{
    private void InitializeRelay()
    {
        SubscribeLocalEvent<StatusEffectContainerComponent, GetBlurEvent>(RelayEvent);
        SubscribeLocalEvent<StatusEffectContainerComponent, RejuvenateEvent>(RelayEvent);
    }

    private void RelayEvent<T>(EntityUid uid, StatusEffectContainerComponent component, T args) where T : class
    {
        if (!TryGetEffects((uid, component), out var effects))
            return;

        var ev = new StatusEffectRelayedEvent<T>(args, uid);

        foreach (var effect in effects)
        {
            RaiseLocalEvent(effect, ref ev);
        }
    }

    private void RelayEvent<T>(Entity<StatusEffectContainerComponent> ent, ref T args) where T : struct
    {
        if (!TryGetEffects(ent.AsNullable(), out var effects))
            return;

        var ev = new StatusEffectRelayedEvent<T>(args, ent);

        foreach (var effect in effects)
        {
            RaiseLocalEvent(effect, ref ev);
        }

        args = ev.Args;
    }
}

/// <summary>
/// An event wrapper for passing events related to status effect.
/// Raised on each status effect of the entity that received the original event.
/// </summary>
/// <typeparam name="TEvent">The type of the relayed event.</typeparam>
/// <param name="Args">The relayed event.</param>
/// <param name="Target">The entity the status effects are applied to, which received the original event.</param>
[ByRefEvent]
public record struct StatusEffectRelayedEvent<TEvent>(TEvent Args, EntityUid Target)
{
    /// <summary>
    /// The relayed event.
    /// </summary>
    public TEvent Args = Args;
}
