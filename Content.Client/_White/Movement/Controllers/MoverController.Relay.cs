using Content.Shared._White.Movement;
using Content.Shared._White.Movement.Components;
using Robust.Client.Physics;
using Robust.Shared.Player;

namespace Content.Client._White.Movement.Controllers;

public sealed partial class MoverController
{
    private void InitializeRelay()
    {
        SubscribeLocalEvent<InputMoverRelayComponent, LocalMoverUpdateEvent>(OnLocalMoverUpdate);
        SubscribeLocalEvent<InputMoverRelayComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<InputMoverRelayComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        SubscribeLocalEvent<InputMoverRelayTargetComponent, UpdateIsPredictedEvent>(OnUpdateIsPredicted);
    }

    #region Event Handling

    private void OnLocalMoverUpdate(Entity<InputMoverRelayComponent> ent, ref LocalMoverUpdateEvent args)
    {
        if (!MoverQuery.TryComp(ent.Comp.Target, out var mover))
            return;

        HandleMove((ent.Comp.Target, mover), args.FrameTime);
    }

    private void OnPlayerAttached(Entity<InputMoverRelayComponent> ent, ref LocalPlayerAttachedEvent args)
    {
        if (!MoverQuery.TryComp(ent.Comp.Target, out var mover))
            return;

        SetMoveInput((ent.Comp.Target, mover), MoveButtons.None);

        PhysicsSystem.UpdateIsPredicted(ent);
        PhysicsSystem.UpdateIsPredicted(ent.Comp.Target);
    }

    private void OnPlayerDetached(Entity<InputMoverRelayComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        if (!MoverQuery.TryComp(ent.Comp.Target, out var mover))
            return;

        SetMoveInput((ent.Comp.Target, mover), MoveButtons.None);

        PhysicsSystem.UpdateIsPredicted(ent);
        PhysicsSystem.UpdateIsPredicted(ent.Comp.Target);
    }

    private void OnUpdateIsPredicted(Entity<InputMoverRelayTargetComponent> ent, ref UpdateIsPredictedEvent args)
    {
        if (ent.Comp.Source != _player.LocalEntity)
            return;

        args.IsPredicted = true;
    }

    #endregion
}
