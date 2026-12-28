using Content.Shared._EE.Shadowling;
using Content.Shared._White.Storages.Systems;

namespace Content.Server._EE.Shadowling;


/// <summary>
/// This handles egg interactions.
/// </summary>
public sealed class ShadowlingHatchingSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        // The egg shouldn't be interactable by any means
        SubscribeLocalEvent<HatchingEggComponent, AttemptOpenStorageEvent>(OnEggOpenAttempt);
        SubscribeLocalEvent<HatchingEggComponent, AttemptCloseStorageEvent>(OnEggCloseAttempt);
    }

    private void OnEggOpenAttempt(EntityUid uid, HatchingEggComponent component, ref AttemptOpenStorageEvent args)
    {
        args.Cancelled = true;
    }

    private void OnEggCloseAttempt(EntityUid uid, HatchingEggComponent component, ref AttemptCloseStorageEvent args)
    {
        args.Cancelled = true;
    }
}
