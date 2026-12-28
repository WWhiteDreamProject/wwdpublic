using Content.Shared._White.Movement.Components;

namespace Content.Shared._White.Movement.Controllers;

public abstract partial class SharedMoverController
{
    private void InitializeRelay()
    {
        SubscribeLocalEvent<InputMoverRelayComponent, AfterAutoHandleStateEvent>(OnAfterAutoHandle);
        SubscribeLocalEvent<InputMoverRelayComponent, BeforeHandleInputMoveEvent>(OnBeforeHandleInputMove);
        SubscribeLocalEvent<InputMoverRelayComponent, ComponentShutdown>(OnRelayShutdown);
        SubscribeLocalEvent<InputMoverRelayComponent, BeforeHandleMoveEvent>(OnBeforeHandleMove);
        SubscribeLocalEvent<InputMoverRelayComponent, GetRelativeEntityEvent>(OnGetRelativeEntity);

        SubscribeLocalEvent<InputMoverRelayTargetComponent, AfterAutoHandleStateEvent>(OnAfterAutoHandle);
        SubscribeLocalEvent<InputMoverRelayTargetComponent, ComponentShutdown>(OnRelayTargetShutdown);
        SubscribeLocalEvent<InputMoverRelayTargetComponent, BeforeUpdateRelativeEvent>(OnBeforeUpdateRelative);
        SubscribeLocalEvent<InputMoverRelayTargetComponent, GetMoverControllerEvent>(OnGetMoverController);
    }

    #region Event Handling

    private void OnAfterAutoHandle(Entity<InputMoverRelayComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        PhysicsSystem.UpdateIsPredicted(ent);
    }

    private void OnBeforeHandleInputMove(Entity<InputMoverRelayComponent> ent, ref BeforeHandleInputMoveEvent args)
    {
        args.Handled = true;

        SetMoveInput(args.Entity, MoveButtons.None);

        var attemptEv = new RelayInputMoveAttemptEvent();
        RaiseLocalEvent(ent, ref attemptEv);

        if (attemptEv.Cancelled)
            return;

        HandleInputMove(ent.Comp.Target, args.Button, args.SubTick, args.Enabled);
    }

    /// <summary>
    /// Cleans up the relay however it was removed: ends the relay on the target and stops its movement.
    /// </summary>
    private void OnRelayShutdown(Entity<InputMoverRelayComponent> ent, ref ComponentShutdown args)
    {
        var target = ent.Comp.Target;

        PhysicsSystem.UpdateIsPredicted(ent);
        PhysicsSystem.UpdateIsPredicted(target);

        if (MoverQuery.TryComp(target, out var targetMover))
            SetMoveInput((target, targetMover), MoveButtons.None);

        if (_gameTiming.ApplyingState)
            return;

        if (_relayTargetQuery.TryComp(target, out var relayTarget) && relayTarget.LifeStage <= ComponentLifeStage.Running)
            RemComp(target, relayTarget);

        if (TerminatingOrDeleted(ent))
            return;

        RefreshCanMove(ent.Owner);

        var ev = new MoverChangedEvent(target, ent);
        RaiseLocalEvent(ent, ref ev);
    }

    private void OnBeforeHandleMove(Entity<InputMoverRelayComponent> ent, ref BeforeHandleMoveEvent args)
    {
        args.Handled = true;
    }

    private void OnGetRelativeEntity(Entity<InputMoverRelayComponent> ent, ref GetRelativeEntityEvent args)
    {
        if (!_transformQuery.TryComp(ent.Comp.Target, out var transform))
            return;

        args.Relative = transform.GridUid ?? transform.MapUid;
    }

    private void OnAfterAutoHandle(Entity<InputMoverRelayTargetComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        PhysicsSystem.UpdateIsPredicted(ent);
    }

    /// <summary>
    /// Ends the relay on the source when the target stops being controlled.
    /// </summary>
    private void OnRelayTargetShutdown(Entity<InputMoverRelayTargetComponent> ent, ref ComponentShutdown args)
    {
        PhysicsSystem.UpdateIsPredicted(ent);

        if (_gameTiming.ApplyingState)
            return;

        if (_relayQuery.TryComp(ent.Comp.Source, out var relay) && relay.LifeStage <= ComponentLifeStage.Running)
            RemComp(ent.Comp.Source, relay);

        if (!TerminatingOrDeleted(ent))
            RefreshCanMove(ent.Owner);
    }

    private void OnBeforeUpdateRelative(Entity<InputMoverRelayTargetComponent> ent, ref BeforeUpdateRelativeEvent args)
    {
        if (!MoverQuery.TryComp(ent.Comp.Source, out var mover))
            return;

        args.Handled = true;

        args.Entity.Comp.Relative = mover.Relative;
        args.Entity.Comp.RelativeRotation = mover.RelativeRotation;
        args.Entity.Comp.TargetRelativeRotation = mover.TargetRelativeRotation;
    }

    private void OnGetMoverController(Entity<InputMoverRelayTargetComponent> ent, ref GetMoverControllerEvent args)
    {
        args.Controller = ent.Comp.Source;
    }

    #endregion

    #region Public API

    /// <summary>
    /// Stops relaying the inputs of the entity. The rest is cleaned up on the component shutdown.
    /// </summary>
    public void EndRelay(Entity<InputMoverRelayComponent?> ent)
    {
        if (!_relayQuery.Resolve(ent, ref ent.Comp, false))
            return;

        RemComp(ent, ent.Comp);
    }

    /// <summary>
    /// Stops relaying inputs to the entity. The rest is cleaned up on the component shutdown.
    /// </summary>
    public void EndRelayTarget(Entity<InputMoverRelayTargetComponent?> ent)
    {
        if (!_relayTargetQuery.Resolve(ent, ref ent.Comp, false))
            return;

        RemComp(ent, ent.Comp);
    }

    public void SetRelay(Entity<InputMoverComponent?> ent, Entity<InputMoverComponent?> target)
    {
        if (ent == target)
        {
            Log.Error($"An {ToPrettyString(ent)} attempted to relay movement to itself.");
            return;
        }

        if (!MoverQuery.Resolve(ent, ref ent.Comp, false))
            return;

        if (!MoverQuery.Resolve(target, ref target.Comp, false))
            return;

        EndRelay(ent.Owner);
        EndRelayTarget(target.Owner);

        var relay = AddComp<InputMoverRelayComponent>(ent);
        relay.Target = target;
        Dirty(ent, relay);

        var relayTarget = AddComp<InputMoverRelayTargetComponent>(target);
        relayTarget.Source = ent;
        Dirty(target, relayTarget);

        PhysicsSystem.UpdateIsPredicted(ent);
        PhysicsSystem.UpdateIsPredicted(target);

        RefreshCanMove(ent);

        var ev = new MoverChangedEvent(ent, target);
        RaiseLocalEvent(ent, ref ev);
    }

    #endregion
}

/// <summary>
/// Raised on an entity before its movement input is relayed to the entity it controls.
/// Cancel it to drop the input, e.g. when the entity is dead.
/// </summary>
[ByRefEvent]
public record struct RelayInputMoveAttemptEvent(bool Cancelled = false);
