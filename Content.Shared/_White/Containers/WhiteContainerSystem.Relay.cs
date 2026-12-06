using Content.Shared._White.Movement.Controllers;

namespace Content.Shared._White.Containers;

public sealed partial class WhiteContainerSystem
{
    private void InitializeRelay()
    {
        SubscribeLocalEvent<TransformComponent, MoveInputEvent>(RelayEvent);
    }

    private void RelayEvent<T>(Entity<TransformComponent> ent, ref T args) where T : notnull
    {
        if (!_container.TryGetContainingContainer((ent, ent, null), out var container))
            return;

        var ev = new ContainerRelayedEvent<T>(args, ent);
        RaiseLocalEvent(container.Owner, ref ev);

        args = ev.Args;
    }
}

/// <summary>
/// An event wrapper for passing events related to container.
/// </summary>
/// <typeparam name="TEvent">The type of the relayed event.</typeparam>
/// <param name="Args">The relayed event.</param>
/// <param name="Entity">The entity the event was originally raised on.</param>
[ByRefEvent]
public record struct ContainerRelayedEvent<TEvent>(TEvent Args, Entity<TransformComponent> Entity)
{
    /// <summary>
    /// The relayed event.
    /// </summary>
    public TEvent Args = Args;
}
