using Content.Shared._White.StatusEffects.Systems;
using Content.Shared._White.Vision.Components;
using Content.Shared.Eye.Blinding.Systems;

namespace Content.Shared._White.Vision.Systems;

/// <summary>
/// Handles status effects with <see cref="BlurryVisionStatusEffectComponent"/>,
/// adding their magnitude to the target's <see cref="Content.Shared.Eye.Blinding.Components.BlurryVisionComponent"/>.
/// </summary>
public sealed class BlurryVisionSystem : EntitySystem
{
    [Dependency] private readonly Eye.Blinding.Systems.BlurryVisionSystem _blurryVision = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlurryVisionStatusEffectComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<BlurryVisionStatusEffectComponent, StatusEffectRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<BlurryVisionStatusEffectComponent, StatusEffectRelayedEvent<GetBlurEvent>>(OnGetBlur);
    }

    private void OnApplied(Entity<BlurryVisionStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        ent.Comp.Applied = true;
        _blurryVision.UpdateBlurMagnitude(args.Target);
    }

    private void OnRemoved(Entity<BlurryVisionStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        if (TerminatingOrDeleted(args.Target))
            return;

        _blurryVision.UpdateBlurMagnitude(args.Target);
    }

    private void OnGetBlur(Entity<BlurryVisionStatusEffectComponent> ent, ref StatusEffectRelayedEvent<GetBlurEvent> args)
    {
        if (!ent.Comp.Applied)
            return;

        args.Args.Blur += ent.Comp.Magnitude;
    }
}
