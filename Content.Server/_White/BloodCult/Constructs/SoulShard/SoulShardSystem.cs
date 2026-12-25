using Content.Server.Bible.Components;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Mind;
using Content.Server.Popups;
using Content.Shared._Goobstation.Bible;
using Content.Shared._White.BloodCult;
using Content.Shared._White.BloodCult.BloodCultist;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Roles;
using Content.Shared.Timing;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._White.BloodCult.Constructs.SoulShard;

public sealed class SoulShardSystem : EntitySystem
{
    [Dependency] private readonly AppearanceSystem _appearanceSystem = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly SharedPointLightSystem _lightSystem = default!;
    [Dependency] private readonly TransformSystem _transform = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly SharedRoleSystem _roleSystem = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly UseDelaySystem _useDelay = default!;

    private static readonly EntProtoId ConstructRole = "MindRoleBloodCultConstruct";
    private static readonly EntProtoId PurifiedRole = "MindRolePurifiedConstruct";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SoulShardComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SoulShardComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<SoulShardComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<SoulShardComponent, MindAddedMessage>(OnShardMindAdded);
        SubscribeLocalEvent<SoulShardComponent, MindRemovedMessage>(OnShardMindRemoved);
    }

    private void OnMapInit(Entity<SoulShardComponent> shard, ref MapInitEvent args)
    {
        if (!shard.Comp.IsBlessed)
            return;

        _appearanceSystem.SetData(shard, SoulShardVisualState.Blessed, true);
        _lightSystem.SetColor(shard, shard.Comp.BlessedLightColor);
    }

    private void OnActivate(Entity<SoulShardComponent> shard, ref ActivateInWorldEvent args)
    {
        if (shard.Comp.ShadeUid is { } existingShade && !Exists(existingShade))
            shard.Comp.ShadeUid = null;

        if (!_mind.TryGetMind(shard, out var mindId, out _))
            return;

        if (!shard.Comp.IsBlessed)
        {
            if (!HasComp<BloodCultistComponent>(args.User))
                return;
            if (shard.Comp.ShadeUid.HasValue)
                DespawnShade(shard);
            else
                SpawnShade(shard, shard.Comp.ShadeProto, mindId);
            return;
        }

        if (shard.Comp.ShadeUid.HasValue)
            DespawnShade(shard);
        else
            SpawnShade(shard, shard.Comp.PurifiedShadeProto, mindId);
    }

    private void OnInteractUsing(Entity<SoulShardComponent> shard, ref InteractUsingEvent args)
    {
        if (args.Handled ||
            shard.Comp.IsBlessed ||
            !HasComp<BibleUserComponent>(args.User) ||
            !TryComp(args.Used, out BibleComponent? bible))
            return;

        if (TryComp<UseDelayComponent>(args.Used, out var useDelay) && !_useDelay.TryResetDelay((args.Used, useDelay), checkDelayed: true))
            return;

        args.Handled = true;

        _popup.PopupEntity(Loc.GetString("bible-sizzle"), args.User, args.User);
        _audio.PlayPvs(bible.HealSoundPath, args.User);
        _appearanceSystem.SetData(shard, SoulShardVisualState.Blessed, true);
        _lightSystem.SetColor(shard, shard.Comp.BlessedLightColor);
        shard.Comp.IsBlessed = true;

        if (TryComp<GhostRoleComponent>(shard, out var ghostRole))
        {
            ghostRole.RoleName = "ghost-role-information-soul-shard-holy-name";
            ghostRole.RoleDescription = "ghost-role-information-soul-shard-holy-description";
            ghostRole.RoleRules = "ghost-role-information-soul-shard-holy-rules";
        }

        if (shard.Comp.ShadeUid is { } oldShade)
        {
            if (Exists(oldShade) && _mind.TryGetMind(oldShade, out var shadeMindId, out var shadeMind))
            {
                PurifyMind(shadeMindId, shadeMind);
                var holyShade = Spawn(shard.Comp.PurifiedShadeProto, _transform.GetMapCoordinates(oldShade));
                _mind.UnVisit(shadeMindId, shadeMind);
                _mind.TransferTo(shadeMindId, holyShade, mind: shadeMind);
                shard.Comp.ShadeUid = holyShade;
                Del(oldShade);
            }
            else
            {
                if (Exists(oldShade))
                    Del(oldShade);
                shard.Comp.ShadeUid = null;
            }

            return;
        }

        if (_mind.TryGetMind(shard, out var mindId, out var mind))
            PurifyMind(mindId, mind);
    }

    private void OnShardMindAdded(Entity<SoulShardComponent> shard, ref MindAddedMessage args)
    {
        UpdateGlowVisuals(shard, true);

        // Returning from a manifested shade via DespawnShade: preserve existing roles and objectives.
        if (shard.Comp.ShadeUid is { } shadeUid && Exists(shadeUid))
            return;

        shard.Comp.ShadeUid = null;

        if (!TryComp<MindContainerComponent>(shard, out var mindContainer) ||
            !mindContainer.HasMind ||
            mindContainer.Mind is not { } mindId ||
            !TryComp<MindComponent>(mindId, out var mind))
            return;

        ClearObjectives(mindId, mind);
        _roleSystem.MindClearRoles((mindId, mind));
        _roleSystem.MindAddRole(mindId, shard.Comp.IsBlessed ? PurifiedRole : ConstructRole, mind: mind);
    }

    private void OnShardMindRemoved(Entity<SoulShardComponent> shard, ref MindRemovedMessage args) =>
        UpdateGlowVisuals(shard, false);

    private void PurifyMind(EntityUid mindId, MindComponent mind)
    {
        ClearObjectives(mindId, mind);
        _roleSystem.MindClearRoles((mindId, mind));
        _roleSystem.MindAddRole(mindId, PurifiedRole, mind: mind);
    }

    private void ClearObjectives(EntityUid mindId, MindComponent mind)
    {
        for (var i = mind.Objectives.Count - 1; i >= 0; i--)
        {
            _mind.TryRemoveObjective(mindId, mind, i);
        }
    }

    private void SpawnShade(Entity<SoulShardComponent> shard, EntProtoId proto, EntityUid mindId)
    {
        var position = _transform.GetMapCoordinates(shard);
        var shadeUid = Spawn(proto, position);
        _mind.TransferTo(mindId, shadeUid);
        _mind.UnVisit(mindId);
        shard.Comp.ShadeUid = shadeUid;
    }

    private void DespawnShade(Entity<SoulShardComponent> shard)
    {
        if (shard.Comp.ShadeUid is not { } shadeUid)
            return;

        if (Exists(shadeUid) && _mind.TryGetMind(shadeUid, out var mindId, out _))
        {
            _mind.TransferTo(mindId, shard);
            _mind.UnVisit(mindId);
        }

        if (Exists(shadeUid))
            Del(shadeUid);

        shard.Comp.ShadeUid = null;
    }

    private void UpdateGlowVisuals(Entity<SoulShardComponent> shard, bool state)
    {
        _appearanceSystem.SetData(shard, SoulShardVisualState.HasMind, state);
        _lightSystem.SetEnabled(shard, state);
    }
}
