using Content.Server.DoAfter;
using Content.Server.Mind;
using Content.Server.Stack;
using Content.Shared._White.BloodCult.Spells;
using Content.Shared._White.BloodCult.TwistedConstruction;
using Content.Shared.DoAfter;
using Content.Shared.Stacks;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._White.BloodCult.Spells;

public sealed class TwistedConstructionSystem : EntitySystem
{
    [Dependency] private readonly ContainerSystem _container = default!;
    [Dependency] private readonly DoAfterSystem _doAfter = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly TransformSystem _transform = default!;
    [Dependency] private readonly StackSystem _stack = default!;

    private static readonly EntProtoId SoulShard = "SoulShard";

    public override void Initialize()
    {
        SubscribeLocalEvent<BloodCultTwistedConstructionEvent>(OnTwistedConstruction);
        SubscribeLocalEvent<TwistedConstructionTargetComponent, TwistedConstructionDoAfterEvent>(OnDoAfter);
    }

    private void OnTwistedConstruction(BloodCultTwistedConstructionEvent ev)
    {
        if (ev.Handled || !TryComp(ev.Target, out TwistedConstructionTargetComponent? twistedConstruction))
            return;

        var args = new DoAfterArgs(
            EntityManager,
            ev.Performer,
            twistedConstruction.DoAfterDelay,
            new TwistedConstructionDoAfterEvent(),
            ev.Target);

        if (_doAfter.TryStartDoAfter(args))
            ev.Handled = true;
    }

    private void OnDoAfter(Entity<TwistedConstructionTargetComponent> target, ref TwistedConstructionDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        var pos = _transform.GetMapCoordinates(target);
        var replacement = Spawn(target.Comp.ReplacementProto, pos);
        if (TryComp(target, out StackComponent? stack) && TryComp(replacement, out StackComponent? targetStack))
            _stack.SetCount(replacement, stack.Count, targetStack);

        if (_mind.TryGetMind(target, out var mindId, out var mind))
        {
            var shard = Spawn(SoulShard, pos);
            _mind.UnVisit(mindId, mind);
            _mind.TransferTo(mindId, shard, mind: mind);

            if (_container.TryGetContainer(replacement, "Shard", out var container))
                _container.Insert(shard, container, force: true);
        }

        RemComp(target, target.Comp);
        QueueDel(target);
    }
}
