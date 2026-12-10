using Content.Shared._Goobstation.Clothing.Components;
using Content.Shared._Goobstation.Clothing.Systems;
using Content.Shared.Clothing;
using Content.Shared.IdentityManagement.Components;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;

namespace Content.Server._White.Modsuit;

public sealed class InfiltratorIdentitySystem : EntitySystem
{
    [Dependency] private readonly SharedPowerCellSystem _powerCell = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<InfiltratorIdentityComponent, ClothingControlSealCompleteEvent>(OnSealChanged);
        SubscribeLocalEvent<InfiltratorIdentityComponent, PowerCellChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<InfiltratorIdentityComponent, ClothingGotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<InfiltratorIdentityComponent, ClothingGotUnequippedEvent>(OnUnequipped);
        SubscribeLocalEvent<InfiltratorIdentityComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnSealChanged(Entity<InfiltratorIdentityComponent> suit, ref ClothingControlSealCompleteEvent args)
        => Refresh(suit);

    private void OnPowerChanged(EntityUid uid, InfiltratorIdentityComponent component, PowerCellChangedEvent args)
        => Refresh(uid);

    private void OnEquipped(Entity<InfiltratorIdentityComponent> suit, ref ClothingGotEquippedEvent args)
        => Refresh(suit, args.Wearer);

    private void OnUnequipped(Entity<InfiltratorIdentityComponent> suit, ref ClothingGotUnequippedEvent args)
        => RemComp<AnonymousIdentityComponent>(args.Wearer);

    private void OnShutdown(EntityUid uid, InfiltratorIdentityComponent component, ComponentShutdown args)
    {
        if (TryComp<SealableClothingControlComponent>(uid, out var control) && control.WearerEntity is { } wearer)
            RemComp<AnonymousIdentityComponent>(wearer);
    }

    private void Refresh(EntityUid suit, EntityUid? equippedBy = null)
    {
        var control = Comp<SealableClothingControlComponent>(suit);
        if ((equippedBy ?? control.WearerEntity) is not { } wearer)
            return;

        if (control.IsCurrentlySealed && _powerCell.HasDrawCharge(suit))
            EnsureComp<AnonymousIdentityComponent>(wearer);
        else
            RemComp<AnonymousIdentityComponent>(wearer);
    }
}
