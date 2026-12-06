using Content.Shared._White.Movement.Controllers;
using Content.Shared.Hands;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Emoting;

namespace Content.Shared.Puppet;

// TODO deduplicate with BlockMovementComponent
public abstract class SharedVentriloquistPuppetSystem : EntitySystem
{
    [Dependency] private readonly SharedMoverController _mover = default!; // WD EDIT

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<VentriloquistPuppetComponent, UseAttemptEvent>(Cancel);
        SubscribeLocalEvent<VentriloquistPuppetComponent, InteractionAttemptEvent>(CancelInteract);
        SubscribeLocalEvent<VentriloquistPuppetComponent, DropAttemptEvent>(Cancel);
        SubscribeLocalEvent<VentriloquistPuppetComponent, PickupAttemptEvent>(Cancel);
        SubscribeLocalEvent<VentriloquistPuppetComponent, UpdateCanMoveEvent>(OnUpdateCanMove); // WD EDIT
        SubscribeLocalEvent<VentriloquistPuppetComponent, EmoteAttemptEvent>(Cancel);
        SubscribeLocalEvent<VentriloquistPuppetComponent, ChangeDirectionAttemptEvent>(Cancel);
        SubscribeLocalEvent<VentriloquistPuppetComponent, ComponentStartup>(OnStartup);
    }

    private void CancelInteract(Entity<VentriloquistPuppetComponent> ent, ref InteractionAttemptEvent args)
    {
        args.Cancelled = true;
    }

    // WD EDIT START
    private void OnUpdateCanMove(Entity<VentriloquistPuppetComponent> ent, ref UpdateCanMoveEvent args)
    {
        args.CanMove = false;
    }
    // WD EDIT END

    private void OnStartup(EntityUid uid, VentriloquistPuppetComponent component, ComponentStartup args)
    {
        _mover.RefreshCanMove(uid); // WD EDIT
    }

    private void Cancel<T>(EntityUid uid, VentriloquistPuppetComponent component, T args) where T : CancellableEntityEventArgs
    {
        args.Cancel();
    }
}
