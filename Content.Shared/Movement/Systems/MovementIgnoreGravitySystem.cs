using Content.Shared._White.Movement.Controllers; // WD EDIT
using Content.Shared.Movement.Components;
using Robust.Shared.GameStates;

namespace Content.Shared.Movement.Systems;

public sealed class MovementIgnoreGravitySystem : EntitySystem
{
    [Dependency] private readonly SharedMoverController _mover = default!; // WD EDIT

    public override void Initialize()
    {
        SubscribeLocalEvent<MovementIgnoreGravityComponent, ComponentGetState>(GetState);
        SubscribeLocalEvent<MovementIgnoreGravityComponent, ComponentHandleState>(HandleState);
        SubscribeLocalEvent<MovementAlwaysTouchingComponent, UpdateCanMoveWeightlessEvent>(OnWeightless);
        // WD EDIT START
        SubscribeLocalEvent<MovementAlwaysTouchingComponent, ComponentStartup>(OnAlwaysTouchingChanged);
        SubscribeLocalEvent<MovementAlwaysTouchingComponent, ComponentShutdown>(OnAlwaysTouchingChanged);
        // WD EDIT END
    }

    private void OnWeightless(EntityUid uid, MovementAlwaysTouchingComponent component, ref UpdateCanMoveWeightlessEvent args)
    {
        if (component.LifeStage > ComponentLifeStage.Running) // WD EDIT
            return;

        args.CanMove = true;
    }

    // WD EDIT START
    private void OnAlwaysTouchingChanged<T>(Entity<MovementAlwaysTouchingComponent> ent, ref T args)
    {
        _mover.RefreshCanMoveWeightless(ent.Owner);
    }
    // WD EDIT END

    private void HandleState(EntityUid uid, MovementIgnoreGravityComponent component, ref ComponentHandleState args)
    {
        if (args.Next is null)
            return;

        component.Weightless = ((MovementIgnoreGravityComponentState) args.Next).Weightless;
    }

    private void GetState(EntityUid uid, MovementIgnoreGravityComponent component, ref ComponentGetState args)
    {
        args.State = new MovementIgnoreGravityComponentState(component);
    }
}
