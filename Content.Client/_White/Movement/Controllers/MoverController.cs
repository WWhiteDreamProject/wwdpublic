using Content.Shared._White.CCVar;
using Content.Shared._White.Movement;
using Content.Shared._White.Movement.Components;
using Content.Shared._White.Movement.Controllers;
using Robust.Client.Physics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._White.Movement.Controllers;

public sealed partial class MoverController : SharedMoverController
{
    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly IGameTiming _gameTiming = default!;
    [Dependency] private readonly IPlayerManager _player = default!;

    /// <summary>
    /// Raised when the local player starts or stops sprinting by default.
    /// </summary>
    public event Action<bool>? LocalPlayerInputMoverUpdated;

    /// <summary>
    /// Raised when the local player gets a mover, e.g. after being attached to a mob.
    /// </summary>
    public event Action<InputMoverComponent>? LocalPlayerInputMoverAdded;

    /// <summary>
    /// Raised when the local player loses its mover.
    /// </summary>
    public event Action? LocalPlayerInputMoverRemoved;

    private bool _localSprinting;

    private InputMoverComponent? _localMover;

    public override void Initialize()
    {
        base.Initialize();
        
        SubscribeLocalEvent<InputMoverComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<InputMoverComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<InputMoverComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<InputMoverComponent, UpdateIsPredictedEvent>(OnUpdateIsPredicted);

        Subs.CVar(_config, WhiteCVars.DefaultSprinting, OnDefaultSprintingChange);

        InitializeRelay();
    }

    public override void UpdateBeforeSolve(bool prediction, float frameTime)
    {
        base.UpdateBeforeSolve(prediction, frameTime);

        // Only the local player is predicted, everything else comes from the server.
        if (_player.LocalEntity is not { Valid: true, } player || !MoverQuery.TryComp(player, out var mover))
            return;

        HandleMove((player, mover), frameTime);

        // Lets other systems predict the entities the player controls, e.g. through a relay.
        var ev = new LocalMoverUpdateEvent(frameTime);
        RaiseLocalEvent(player, ref ev);
    }

    #region Event Handling

    protected override void OnInit(Entity<InputMoverComponent> ent, ref ComponentInit args)
    {
        base.OnInit(ent, ref args);

        if (_player.LocalEntity != ent)
            return;

        _localSprinting = ent.Comp.Sprinting;
        _localMover = ent.Comp;

        LocalPlayerInputMoverAdded?.Invoke(ent.Comp);
    }

    private void OnShutdown(Entity<InputMoverComponent> ent, ref ComponentShutdown args)
    {
        if (_player.LocalEntity != ent)
            return;

        _localMover = null;
        LocalPlayerInputMoverRemoved?.Invoke();
    }

    private void OnPlayerAttached(Entity<InputMoverComponent> ent, ref LocalPlayerAttachedEvent args)
    {
        SetMoveInput(ent, MoveButtons.None);

        _localSprinting = ent.Comp.Sprinting;
        _localMover = ent.Comp;

        LocalPlayerInputMoverAdded?.Invoke(ent.Comp);
    }

    private void OnPlayerDetached(Entity<InputMoverComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        SetMoveInput(ent, MoveButtons.None);

        _localMover = null;
        LocalPlayerInputMoverRemoved?.Invoke();
    }

    private void OnUpdateIsPredicted(Entity<InputMoverComponent> ent, ref UpdateIsPredictedEvent args)
    {
        if (ent.Owner != _player.LocalEntity)
            return;

        args.IsPredicted = true;
    }

    private void OnDefaultSprintingChange(bool value)
    {
        if (_localMover == null)
            return;

        var ev = new ToggleSprintingRequestEvent(value, _gameTiming.TickFraction);
        RaisePredictiveEvent(ev);
    }

    #endregion

    #region Public API

    /// <summary>
    /// Asks the server to swap whether the local player walks or sprints by default.
    /// </summary>
    public void ToggleDefaultSprinting()
    {
        if (_localMover == null)
            return;

        var ev = new ToggleSprintingRequestEvent(!_localMover.DefaultSprinting, _gameTiming.TickFraction);
        RaisePredictiveEvent(ev);
    }

    #endregion

    #region Private API

    protected override void RaiseMoveInputEvent(Entity<InputMoverComponent> ent)
    {
        base.RaiseMoveInputEvent(ent);

        if (ent.Owner != _player.LocalEntity)
            return;

        _localSprinting = ent.Comp.Sprinting;
        LocalPlayerInputMoverUpdated?.Invoke(_localSprinting);
    }

    #endregion
}

/// <summary>
/// Raised on the local player entity after its movement was predicted.
/// Handle it to predict the movement of other entities the player controls.
/// </summary>
/// <param name="FrameTime">The time step of the current movement update.</param>
[ByRefEvent]
public readonly record struct LocalMoverUpdateEvent(float FrameTime);
