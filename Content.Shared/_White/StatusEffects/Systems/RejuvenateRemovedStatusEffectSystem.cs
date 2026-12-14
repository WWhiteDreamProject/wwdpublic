using Content.Shared._White.StatusEffects.Components;
using Content.Shared.Rejuvenate;

namespace Content.Shared._White.StatusEffects.Systems;

public sealed class RejuvenateRemovedStatusEffectSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RejuvenateRemovedStatusEffectComponent, StatusEffectRelayedEvent<RejuvenateEvent>>(OnRejuvenate);
    }

    #region Event Handling

    private void OnRejuvenate(Entity<RejuvenateRemovedStatusEffectComponent> ent, ref StatusEffectRelayedEvent<RejuvenateEvent> args)
    {
        PredictedQueueDel(ent.Owner);
    }

    #endregion
}
