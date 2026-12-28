using Content.Client._White.Movement.Controllers;
using Content.Client._White.Movement.UserInterface.Widgets;
using Content.Client.Gameplay;
using Content.Client.Hands.Systems;
using Content.Shared._White.Movement.Components;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;

namespace Content.Client._White.Movement.UserInterface;

public sealed class MovementUIController : UIController, IOnStateEntered<GameplayState>, IOnSystemChanged<MoverController>
{
    [UISystemDependency] private readonly MoverController _moverController = default!;

    private InputMoverComponent? _mover;

    private MovementGui? MovementGui => UIManager.GetActiveUIWidgetOrNull<MovementGui>();

    public void OnSystemLoaded(MoverController system)
    {
        system.LocalPlayerInputMoverUpdated += OnInputMoverUpdated;
        system.LocalPlayerInputMoverAdded += OnInputMoverAdded;
        system.LocalPlayerInputMoverRemoved += OnInputMoverRemoved;
    }

    public void OnSystemUnloaded(MoverController system)
    {
        system.LocalPlayerInputMoverUpdated -= OnInputMoverUpdated;
        system.LocalPlayerInputMoverAdded -= OnInputMoverAdded;
        system.LocalPlayerInputMoverRemoved -= OnInputMoverRemoved;
    }

    public void OnStateEntered(GameplayState state)
    {
        MovementGui?.Visible = _mover is not null;
    }

    private void OnInputMoverUpdated(bool sprinting)
    {
        MovementGui?.OnInputMoverUpdated(sprinting);
    }

    private void OnInputMoverAdded(InputMoverComponent component)
    {
        MovementGui?.Visible = true;

        _mover = component;
        OnInputMoverUpdated(component.Sprinting);
    }

    private void OnInputMoverRemoved()
    {
        MovementGui?.Visible = false;

        _mover = null;
    }

    public void ToggleDefaultSprinting()
    {
        _moverController.ToggleDefaultSprinting();
    }
}
