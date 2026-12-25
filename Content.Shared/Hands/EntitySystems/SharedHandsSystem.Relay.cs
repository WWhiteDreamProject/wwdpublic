using Content.Shared._White.Move;
using Content.Shared._White.Nutrition.Systems;
using Content.Shared._White.Movement.Systems;
using Content.Shared.Camera;
using Content.Shared.Hands.Components;

namespace Content.Shared.Hands.EntitySystems;

public abstract partial class SharedHandsSystem
{
    private void InitializeRelay()
    {
        SubscribeLocalEvent<HandsComponent, GetEyeOffsetRelayedEvent>(RelayEvent);
        SubscribeLocalEvent<HandsComponent, GetEyePvsScaleRelayedEvent>(RelayEvent);
        SubscribeLocalEvent<HandsComponent, RefreshMovementSpeedModifiersEvent>(RelayEvent);
        // WD EDIT START
        SubscribeLocalEvent<HandsComponent, GetUtensilsEvent>(RelayEvent);
        SubscribeLocalEvent<HandsComponent, MoveEventProxy>(RelayEvent);
        // WD EDIT END
    }

    private void RelayEvent<T>(Entity<HandsComponent> entity, ref T args) where T : notnull // WD EDIT
    {
        var ev = new HeldRelayedEvent<T>(args);
        foreach (var held in EnumerateHeld(entity, entity.Comp))
        {
            RaiseLocalEvent(held, ref ev);
        }

        args = ev.Args; // WD EDIT: Copy the by-ref struct events back.
    }
}
