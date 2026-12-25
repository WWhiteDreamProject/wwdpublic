using Content.Shared._White.BloodCult.BloodCultist;
using Content.Shared._White.BloodCult.CultItem;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;

namespace Content.Shared._White.BloodCult.Items.VeilShifter;

public abstract class SharedVeilShifterSystem : EntitySystem
{
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VeilShifterComponent, UseInHandEvent>(OnUseInHand, before: [typeof(CultItemSystem)]);
    }

    protected virtual void OnUseInHand(Entity<VeilShifterComponent> veil, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        var user = args.User;
        if (HasComp<BloodCultistComponent>(user))
            return;

        args.Handled = true;
        _popup.PopupClient(Loc.GetString("veil-shifter-non-cultist", ("item", Name(veil))), veil, user);
        _hands.TryDrop(user, veil.Owner);
    }
}
