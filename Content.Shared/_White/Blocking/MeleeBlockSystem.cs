using Content.Shared._White.StatusEffects.Systems;
using Content.Shared.Blocking;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Hands.Components;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._White.Blocking;

public sealed class MeleeBlockSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedPopupSystem _popupSystem = default!;
    [Dependency] private readonly WhiteStatusEffectsSystem _statusEffects = default!;

    private static readonly EntProtoId RecentlyBlockedStatusEffect = "StatusEffectRecentlyBlocked";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandsComponent, MeleeBlockAttemptEvent>(OnBlockAttempt,
            after: new[] {typeof(BlockingSystem)});
        SubscribeLocalEvent<MeleeWeaponComponent, MeleeHitEvent>(OnHit,
            before: new[] {typeof(StaminaSystem), typeof(MeleeThrowOnHitSystem)});
        SubscribeLocalEvent<MeleeBlockComponent, ExaminedEvent>(OnExamine);
    }

    private void OnExamine(Entity<MeleeBlockComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("melee-block-component-delay", ("delay", ent.Comp.Delay.TotalSeconds)));
    }

    private void OnHit(Entity<MeleeWeaponComponent> ent, ref MeleeHitEvent args)
    {
        if (!_timing.IsFirstTimePredicted)
            return;

        if (!ent.Comp.CanBeBlocked || !args.IsHit || args.Handled)
            return;

        if (args.Direction != null || args.HitEntities.Count != 1) // Heavy attacks are unblockable
            return;

        var hitEntity = args.HitEntities[0];

        if (hitEntity == args.User)
            return;

        var ev = new MeleeBlockAttemptEvent(args.User, args.BaseDamage + args.BonusDamage);
        RaiseLocalEvent(hitEntity, ev);

        if (ev.Handled)
            args.Handled = true;
    }

    private void OnBlockAttempt(Entity<HandsComponent> ent, ref MeleeBlockAttemptEvent args)
    {
        if (args.Handled || _statusEffects.HasStatusEffect<BlockBlockerStatusEffectComponent>(ent.Owner))
            return;

        var uid = ent.Comp.ActiveHandEntity;
        if (!TryComp(uid, out MeleeBlockComponent? block))
            return;

        if (TryComp(uid.Value, out ItemToggleComponent? toggle) && !toggle.Activated)
            return;

        _audio.PlayPredicted(block.BlockSound, ent, args.Attacker);
        _popupSystem.PopupPredicted(Loc.GetString("melee-block-event-blocked"), ent, args.Attacker);
        _damageable.TryChangeDamage(uid.Value, args.Damage);
        TryBlockBlocking(ent, block.Delay, true);
        args.Handled = true;
    }

    /// <summary>
    /// Attempts to prevent given entity from blocking melee attacks for the specified time.
    /// </summary>
    /// <param name="uid">The entity that should be prevented from blocking.</param>
    /// <param name="time">How long the entity cannot block.</param>
    /// <param name="refresh">If true, the remaining time is replaced with <paramref name="time"/>, otherwise <paramref name="time"/> is added to it.</param>
    /// <returns>True if the status effect was added or updated, false otherwise.</returns>
    public bool TryBlockBlocking(EntityUid uid, TimeSpan time, bool refresh)
    {
        if (time <= TimeSpan.Zero)
            return false;

        return refresh
            ? _statusEffects.TrySetStatusEffectDuration(uid, RecentlyBlockedStatusEffect, time)
            : _statusEffects.TryAddStatusEffectDuration(uid, RecentlyBlockedStatusEffect, time);
    }
}
