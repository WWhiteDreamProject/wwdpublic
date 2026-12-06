using Content.Shared._White.Movement.Controllers;
using Robust.Shared.GameStates;

namespace Content.Shared._White.Movement.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(SharedMoverController))]
public sealed partial class InputMoverRelayTargetComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public EntityUid Source;
}
