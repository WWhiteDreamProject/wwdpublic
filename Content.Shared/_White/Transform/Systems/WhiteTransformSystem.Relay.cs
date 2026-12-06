using Content.Shared._White.Footsteps.Systems;

namespace Content.Shared._White.Transform.Systems;

public sealed partial class WhiteTransformSystem
{
    private void InitializeRelay()
    {
        SubscribeLocalEvent<TransformComponent, UpdateFootstepSoundEvent>(RelayToAll);
    }

    private void RelayToAll<T>(Entity<TransformComponent> ent, ref T args) where T : notnull
    {
        RelayGrid(ent, ref args);
        RelayMap(ent, ref args);
    }

    private void RelayGrid<T>(Entity<TransformComponent> ent, ref T args) where T : notnull
    {
        if (ent.Comp.GridUid is not {} grid)
            return;

        var ev = new GridRelayedEvent<T>(args, ent);
        RaiseLocalEvent(grid, ref ev);

        args = ev.Args;
    }

    private void RelayMap<T>(Entity<TransformComponent> ent, ref T args) where T : notnull
    {
        if (ent.Comp.MapUid is not {} map)
            return;

        var ev = new MapRelayedEvent<T>(args, ent);
        RaiseLocalEvent(map, ref ev);

        args = ev.Args;
    }
}

/// <summary>
/// An event wrapper for passing events related to grid.
/// </summary>
/// <typeparam name="TEvent">The type of the relayed event.</typeparam>
/// <param name="Args">The relayed event.</param>
/// <param name="Entity">The entity the event was originally raised on.</param>
[ByRefEvent]
public record struct GridRelayedEvent<TEvent>(TEvent Args, Entity<TransformComponent> Entity)
{
    /// <summary>
    /// The relayed event.
    /// </summary>
    public TEvent Args = Args;
}

/// <summary>
/// An event wrapper for passing events related to map.
/// </summary>
/// <typeparam name="TEvent">The type of the relayed event.</typeparam>
/// <param name="Args">The relayed event.</param>
/// <param name="Entity">The entity the event was originally raised on.</param>
[ByRefEvent]
public record struct MapRelayedEvent<TEvent>(TEvent Args, Entity<TransformComponent> Entity)
{
    /// <summary>
    /// The relayed event.
    /// </summary>
    public TEvent Args = Args;
}
