using Content.Shared._EE.Shadowling.Components;
using Content.Shared._White.Storages.Systems;

namespace Content.Shared._EE.Shadowling;


/// <summary>
/// This handles Ascension Egg interactions
/// </summary>
public sealed class ShadowlingAscensionEggInteractionSystem : EntitySystem
{
    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        // The egg shouldn't be interactable by any means
        SubscribeLocalEvent<ShadowlingAscensionEggComponent, AttemptOpenStorageEvent>(OnEggOpenAttempt);
        SubscribeLocalEvent<ShadowlingAscensionEggComponent, AttemptCloseStorageEvent>(OnEggCloseAttempt);
    }

    private void OnEggOpenAttempt(EntityUid uid, ShadowlingAscensionEggComponent component, ref AttemptOpenStorageEvent args)
    {
        args.Cancelled = true;
    }

    private void OnEggCloseAttempt(EntityUid uid, ShadowlingAscensionEggComponent component, ref AttemptCloseStorageEvent args)
    {
        args.Cancelled = true;
    }
}
