using Content.Shared._White.Containers;
using Content.Shared._White.Movement.Controllers;
using Content.Shared.Climbing.Systems;
using Robust.Shared.Containers;

namespace Content.Shared.Containers;

public sealed class ExitContainerOnMoveSystem : EntitySystem
{
    [Dependency] private readonly ClimbSystem _climb = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ExitContainerOnMoveComponent, ContainerRelayedEvent<MoveInputEvent>>(OnContainerRelay); // WD EDIT
    }

    private void OnContainerRelay(Entity<ExitContainerOnMoveComponent> ent, ref ContainerRelayedEvent<MoveInputEvent> args) // WD EDIT
    {
        // WD EDIT START
        if (!args.Args.HasDirectionalMovement)
            return;
        // WD EDIT END

        var (_, comp) = ent;
        if (!TryComp<ContainerManagerComponent>(ent, out var containerManager))
            return;

        if (!_container.TryGetContainer(ent, comp.ContainerId, out var container, containerManager) || !container.Contains(args.Entity))
            return;

        _climb.ForciblySetClimbing(args.Entity, ent);
        _container.RemoveEntity(ent, args.Entity, containerManager);
    }
}
