using Content.Shared._White.Movement;
using Content.Shared._White.Movement.Components;
using Content.Shared._White.Movement.Controllers;
using Robust.Shared.Player;

namespace Content.Server._White.Movement.Controllers;

public sealed class MoverController : SharedMoverController
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InputMoverComponent, PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<InputMoverComponent, PlayerDetachedEvent>(OnPlayerDetached);

        SubscribeLocalEvent<InputMoverRelayComponent, PlayerAttachedEvent>(OnRelayPlayerAttached);
        SubscribeLocalEvent<InputMoverRelayComponent, PlayerDetachedEvent>(OnRelayPlayerDetached);
    }

    public override void UpdateBeforeSolve(bool prediction, float frameTime)
    {
        base.UpdateBeforeSolve(prediction, frameTime);

        var query = EntityQueryEnumerator<InputMoverComponent>();
        while (query.MoveNext(out var uid, out var mover))
        {
            HandleMove((uid, mover), frameTime);
        }
    }

    #region Event Handling

    private void OnPlayerAttached(Entity<InputMoverComponent> ent, ref PlayerAttachedEvent args)
    {
        SetMoveInput(ent, MoveButtons.None);
    }

    private void OnPlayerDetached(Entity<InputMoverComponent> ent, ref PlayerDetachedEvent args)
    {
        SetMoveInput(ent, MoveButtons.None);
    }

    private void OnRelayPlayerAttached(Entity<InputMoverRelayComponent> ent, ref PlayerAttachedEvent args)
    {
        if (MoverQuery.TryComp(ent.Comp.Target, out var mover))
            SetMoveInput((ent.Comp.Target, mover), MoveButtons.None);
    }

    private void OnRelayPlayerDetached(Entity<InputMoverRelayComponent> ent, ref PlayerDetachedEvent args)
    {
        if (MoverQuery.TryComp(ent.Comp.Target, out var mover))
            SetMoveInput((ent.Comp.Target, mover), MoveButtons.None);
    }

    #endregion
}
