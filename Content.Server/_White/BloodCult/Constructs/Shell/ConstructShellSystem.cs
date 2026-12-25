using System.Linq;
using Content.Server._White.BloodCult.Constructs.SoulShard;
using Content.Server.Mind;
using Content.Server.Popups;
using Content.Shared._White.RadialSelector;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Mind.Components;
using Content.Shared.RadialSelector;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Utility;

namespace Content.Server._White.BloodCult.Constructs.Shell;

public sealed class ConstructShellSystem : EntitySystem
{
    [Dependency] private readonly ItemSlotsSystem _slots = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly TransformSystem _transform = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ConstructShellComponent, GetVerbsEvent<ExamineVerb>>(OnGetVerbs);
        SubscribeLocalEvent<ConstructShellComponent, ComponentInit>(OnShellInit);
        SubscribeLocalEvent<ConstructShellComponent, ItemSlotInsertAttemptEvent>(OnSlotInsertAttempt);
        SubscribeLocalEvent<ConstructShellComponent, ContainerIsInsertingAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<ConstructShellComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ConstructShellComponent, RadialSelectorSelectedMessage>(OnConstructSelected);
        SubscribeLocalEvent<ConstructShellComponent, ComponentRemove>(OnShellRemove);
    }

    private void OnGetVerbs(Entity<ConstructShellComponent> shell, ref GetVerbsEvent<ExamineVerb> args)
    {
        var shellUid = shell.Owner;
        if (_ui.IsUiOpen(shellUid, RadialSelectorUiKey.Key))
            return;

        // Holy shitcode.
        Action action;
        if (args.User == shellUid)
        {
            action = () =>
            {
                _ui.SetUiState(shellUid, RadialSelectorUiKey.Key, new TrackedRadialSelectorState(shell.Comp.Constructs));
                _ui.TryToggleUi(shellUid, RadialSelectorUiKey.Key, shell);
            };
        }
        else if (_slots.GetItemOrNull(shell, shell.Comp.ShardSlotId) is { } shard && args.User == shard &&
                 TryComp(shard, out SoulShardComponent? soulShard))
        {
            action = () =>
            {
                _ui.SetUiState(shellUid,
                    RadialSelectorUiKey.Key,
                    new TrackedRadialSelectorState(soulShard.IsBlessed ? shell.Comp.PurifiedConstructs : shell.Comp.Constructs));
                _ui.TryToggleUi(shellUid, RadialSelectorUiKey.Key, shard);
            };
        }
        else
            return;

        args.Verbs.Add(new ExamineVerb
        {
            DoContactInteraction = true,
            Text = Loc.GetString("soul-shard-selector-form"),
            Icon = new SpriteSpecifier.Texture(
                new ResPath("/Textures/_White/Objects/Specific/BloodCult/construct_shell.rsi")),
            Act = action
        });
    }

    private void OnShellInit(Entity<ConstructShellComponent> shell, ref ComponentInit args)
    {
        _slots.AddItemSlot(shell, shell.Comp.ShardSlotId, shell.Comp.ShardSlot);
    }

    private void OnSlotInsertAttempt(Entity<ConstructShellComponent> shell, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Slot.ID != shell.Comp.ShardSlotId || args.Cancelled)
            return;

        if (!TryComp<MindContainerComponent>(args.Item, out var mindContainer) || !mindContainer.HasMind)
        {
            if (args.User != null)
                _popup.PopupEntity(Loc.GetString("soul-shard-try-insert-no-soul"), shell, args.User.Value);

            args.Cancelled = true;
        }
    }

    private void OnInsertAttempt(Entity<ConstructShellComponent> shell, ref ContainerIsInsertingAttemptEvent args)
    {
        if (args.Container.ID != shell.Comp.ShardSlotId)
            return;

        if (!TryComp(args.EntityUid, out SoulShardComponent? _) ||
            _ui.IsUiOpen(shell.Owner, RadialSelectorUiKey.Key))
        {
            args.Cancel();
            return;
        }

        if (!TryComp<MindContainerComponent>(args.EntityUid, out var mindContainer) || !mindContainer.HasMind)
            args.Cancel();
    }

    private void OnInserted(Entity<ConstructShellComponent> shell, ref EntInsertedIntoContainerMessage args)
    {
        var shellUid = shell.Owner;
        if (args.Container.ID != shell.Comp.ShardSlotId ||
            !TryComp(args.Entity, out SoulShardComponent? soulShard) ||
            _ui.IsUiOpen(shellUid, RadialSelectorUiKey.Key))
            return;

        _slots.SetLock(shell, shell.Comp.ShardSlotId, true);
        _ui.SetUiState(shellUid,
            RadialSelectorUiKey.Key,
            new TrackedRadialSelectorState(soulShard.IsBlessed ? shell.Comp.PurifiedConstructs : shell.Comp.Constructs));

        _ui.TryToggleUi(shellUid, RadialSelectorUiKey.Key, args.Entity);
    }

    private void OnConstructSelected(Entity<ConstructShellComponent> shell, ref RadialSelectorSelectedMessage args)
    {
        if (!_mind.TryGetMind(args.Actor, out var mindId, out var mind))
            return;

        var isBlessed = _slots.GetItemOrNull(shell, shell.Comp.ShardSlotId) is { } shard &&
                        TryComp<SoulShardComponent>(shard, out var soulShard) &&
                        soulShard.IsBlessed;

        var selected = args.SelectedItem;
        var allowed = isBlessed ? shell.Comp.PurifiedConstructs : shell.Comp.Constructs;
        if (allowed.All(entry => entry.Prototype != selected))
            return;

        _ui.CloseUi(shell.Owner, RadialSelectorUiKey.Key);
        var construct = Spawn(selected, _transform.GetMapCoordinates(shell));
        _mind.UnVisit(mindId, mind);
        _mind.TransferTo(mindId, construct, mind: mind);
        Del(shell);
    }

    private void OnShellRemove(Entity<ConstructShellComponent> shell, ref ComponentRemove args)
    {
        _slots.RemoveItemSlot(shell, shell.Comp.ShardSlot);
    }
}
