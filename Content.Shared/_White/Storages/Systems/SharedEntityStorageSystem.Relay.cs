using System.Linq;
using Content.Shared._White.Storages.Components;
using Content.Shared.Movement.Events;

namespace Content.Shared._White.Storages.Systems;

public abstract partial class SharedEntityStorageSystem
{
    private void InitializeRelay()
    {
        SubscribeLocalEvent<InsideEntityStorageComponent, MoveInputEvent>(RelayToStorage);
    }

    private void RelayToContents<T>(EntityUid uid, EntityStorageComponent component, ref T args) where T : class
    {
        var ev = new StorageRelayedToContentsEvent<T>(args, uid);

        var entities = component.Contents.ContainedEntities.ToArray();
        foreach (var entity in entities)
        {
            RaiseLocalEvent(entity, ref ev);
        }

        args = ev.Args;
    }

    private void RelayToContents<T>(Entity<EntityStorageComponent> ent, ref T args) where T : struct
    {
        var ev = new StorageRelayedToContentsEvent<T>(args, ent);

        var entities = ent.Comp.Contents.ContainedEntities.ToArray();
        foreach (var entity in entities)
        {
            RaiseLocalEvent(entity, ref ev);
        }

        args = ev.Args;
    }

    private void RelayToStorage<T>(EntityUid uid, InsideEntityStorageComponent component, ref T args) where T : class
    {
        var ev = new ContentsRelayedToStorageEvent<T>(args, uid);
        RaiseLocalEvent(component.Storage, ref ev);
        args = ev.Args;
    }

    private void RelayToStorage<T>(Entity<InsideEntityStorageComponent> ent, ref T args) where T : struct
    {
        var ev = new ContentsRelayedToStorageEvent<T>(args, ent);
        RaiseLocalEvent(ent.Comp.Storage, ref ev);
        args = ev.Args;
    }
}

/// <summary>
/// Raised on every entity inside an entity storage when an event is relayed from that storage.
/// </summary>
/// <typeparam name="TEvent">The type of the relayed event.</typeparam>
/// <param name="Args">The relayed event.</param>
/// <param name="Storage">The entity storage the event was originally raised on.</param>
[ByRefEvent]
public record struct StorageRelayedToContentsEvent<TEvent>(TEvent Args, EntityUid Storage)
{
    /// <summary>
    /// The relayed event. Changes made to it are copied back to the original event.
    /// </summary>
    public TEvent Args = Args;
}

/// <summary>
/// Raised on an entity storage when an event is relayed from an entity inside of it.
/// </summary>
/// <typeparam name="TEvent">The type of the relayed event.</typeparam>
/// <param name="Args">The relayed event.</param>
/// <param name="Contained">The entity inside the storage the event was originally raised on.</param>
[ByRefEvent]
public record struct ContentsRelayedToStorageEvent<TEvent>(TEvent Args, EntityUid Contained)
{
    /// <summary>
    /// The relayed event. Changes made to it are copied back to the original event.
    /// </summary>
    public TEvent Args = Args;
}
