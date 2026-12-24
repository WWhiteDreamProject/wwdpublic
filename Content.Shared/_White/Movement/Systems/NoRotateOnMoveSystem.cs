using Content.Shared._White.Movement.Controllers;
using Content.Shared.Movement.Components;

namespace Content.Shared._White.Movement.Systems;

public sealed class NoRotateOnMoveSystem : EntitySystem
{
    [Dependency] private readonly SharedMoverController _mover = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NoRotateOnMoveComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<NoRotateOnMoveComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<NoRotateOnMoveComponent, UpdateRotateTowardsEvent>(OnUpdateRotateTowards);
        
    }

    #region Event Handling

    private void OnInit(Entity<NoRotateOnMoveComponent> ent, ref ComponentInit args)
    {
        _mover.RefreshRotateTowards(ent.Owner);
    }

    private void OnRemove(Entity<NoRotateOnMoveComponent> ent, ref ComponentRemove args)
    {
        _mover.RefreshRotateTowards(ent.Owner);
    }

    private void OnUpdateRotateTowards(Entity<NoRotateOnMoveComponent> ent, ref UpdateRotateTowardsEvent args)
    {
        args.RotateTowards = false;
    }
    
    #endregion
}
