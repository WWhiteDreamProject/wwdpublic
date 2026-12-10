using Content.Client.Strip;
using Content.Shared.IdentityManagement.Components;
using Content.Shared.Inventory;
using Content.Shared.Item;

namespace Content.Client._White.Modsuit;

public sealed class AnonymousIdentitySystem : EntitySystem
{
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly StrippableSystem _strippable = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<AnonymousIdentityComponent, ComponentStartup>(OnMaskChanged);
        SubscribeLocalEvent<AnonymousIdentityComponent, ComponentShutdown>(OnMaskChanged);
    }

    private void OnMaskChanged(EntityUid wearer, AnonymousIdentityComponent component, EntityEventArgs args)
    {
        _strippable.UpdateUi(wearer);
        if (_inventory.TryGetSlotEntity(wearer, "id", out var item))
            RaiseLocalEvent(wearer, new VisualsChangedEvent(GetNetEntity(item.Value), "id"));
    }
}
