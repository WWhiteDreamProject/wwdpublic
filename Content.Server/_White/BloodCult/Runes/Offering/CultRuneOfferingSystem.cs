using Content.Server._White.GameTicking.Rules;
using Content.Server.Bible.Components;
using Content.Server.Body.Systems;
using Content.Server.Cuffs;
using Content.Server.Hands.Systems;
using Content.Server.Mind;
using Content.Server.Stunnable;
using Content.Shared._Shitmed.Targeting;
using Content.Shared._White.BloodCult.BloodCultist;
using Content.Shared._White.BloodCult.Runes;
using Content.Shared._White.BloodCult.Runes.Components;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffect;
using Robust.Server.GameObjects;
using System.Linq;

namespace Content.Server._White.BloodCult.Runes.Offering;

public sealed class CultRuneOfferingSystem : EntitySystem
{
    [Dependency] private readonly BloodCultRuleSystem _bloodCultRule = default!;
    [Dependency] private readonly BloodCultRuneSystem _bloodCultRune = default!;
    [Dependency] private readonly BodySystem _body = default!;
    [Dependency] private readonly CuffableSystem _cuffable = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly HandsSystem _hands = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly StatusEffectsSystem _statusEffects = default!;
    [Dependency] private readonly StunSystem _stun = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CultRuneOfferingComponent, InvokeRuneEvent>(OnOfferingRuneInvoked);
        SubscribeLocalEvent<CultRuneOfferingComponent, CultOfferingDoAfterEvent>(OnCultOfferingDoAfter);
    }

    private void OnOfferingRuneInvoked(Entity<CultRuneOfferingComponent> rune, ref InvokeRuneEvent args)
    {
        var possibleTargets = _bloodCultRune.GetTargetsNearRune(
            rune,
            rune.Comp.OfferingRange,
            entity => HasComp<BloodCultistComponent>(entity));

        if (possibleTargets.Count == 0)
        {
            args.Cancel();
            return;
        }

        var target = possibleTargets.First();
        if (!TryOffer(rune, target, args.User, args.Invokers.Count))
            args.Cancel();
    }

    private bool TryOffer(Entity<CultRuneOfferingComponent> rune, EntityUid target, EntityUid user, int invokersTotal)
    {
        // if the target is dead we should always sacrifice it.
        if (_mobState.IsDead(target))
        {
            StartSacrificeDoAfter(rune, target, user);
            return true;
        }

        if (!_mind.TryGetMind(target, out _, out _) || _bloodCultRule.IsTarget(target) ||
            HasComp<BibleUserComponent>(target) || HasComp<MindShieldComponent>(target))
            return TrySacrifice(rune, target, invokersTotal, user);

        return TryConvert(rune, target, user, invokersTotal);
    }

    private bool TrySacrifice(Entity<CultRuneOfferingComponent> rune, EntityUid target, int invokersAmount, EntityUid user)
    {
        if (invokersAmount < rune.Comp.AliveSacrificeInvokersAmount)
            return false;

        StartSacrificeDoAfter(rune, target, user);
        return true;
    }

    private bool TryConvert(Entity<CultRuneOfferingComponent> rune, EntityUid target, EntityUid user, int invokersTotal)
    {
        if (invokersTotal < rune.Comp.ConvertInvokersAmount)
            return false;

        Convert(rune, target, user);
        return true;
    }

    private void StartSacrificeDoAfter(Entity<CultRuneOfferingComponent> rune, EntityUid target, EntityUid? user)
    {
        if (!Exists(target))
            return;

        var doAfterArgs = new DoAfterArgs(
            EntityManager,
            user ?? target,
            rune.Comp.SacrificeDelay,
            new CultOfferingDoAfterEvent(),
            rune,
            target: target
        )
        {
            BreakOnMove = true,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void OnCultOfferingDoAfter(Entity<CultRuneOfferingComponent> rune, ref CultOfferingDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Args.Target == null)
            return;

        if (args.Target is not { Valid: true } target)
            return;

        Sacrifice(rune, target);
    }

    private void Sacrifice(Entity<CultRuneOfferingComponent> rune, EntityUid target)
    {
        var hasMind = _mind.TryGetMind(target, out var mindId, out var mind);
        var coords = _transform.GetMapCoordinates(target);

        _body.GibBody(target);

        if (!hasMind)
            return;

        var shard = Spawn(rune.Comp.SoulShardProto, coords);
        _mind.TransferTo(mindId, shard, mind: mind);
        _mind.UnVisit(mindId);

        var charges = _bloodCultRule.GetRevivalCharges();
        _bloodCultRule.SetRevivalCharges(charges + rune.Comp.ReviveChargesPerOffering);
    }

    private void Convert(Entity<CultRuneOfferingComponent> rune, EntityUid target, EntityUid user)
    {
        _bloodCultRule.Convert(target);
        _stun.TryStun(target, TimeSpan.FromSeconds(2f), false);
        if (TryComp(target, out CuffableComponent? cuffs) && cuffs.Container.ContainedEntities.Count >= 1)
        {
            var lastAddedCuffs = cuffs.LastAddedCuffs;
            _cuffable.Uncuff(target, user, lastAddedCuffs);
        }

        _statusEffects.TryRemoveStatusEffect(target, "Muted");
        _damageable.TryChangeDamage(target, rune.Comp.ConvertHealing, ignoreResistances: true, targetPart: TargetBodyPart.All);

        var dagger = Spawn(rune.Comp.DaggerProto, Transform(rune).Coordinates);
        _hands.TryPickupAnyHand(target, dagger, checkActionBlocker: false);
    }
}
