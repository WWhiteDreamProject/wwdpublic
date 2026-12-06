using Content.Shared._White.Movement.Controllers;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;

namespace Content.Shared._White.Xenomorphs.Stealth;

public sealed class StealthOnWalkSystem : EntitySystem
{
    [Dependency] private readonly SharedStealthSystem _stealth = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StealthOnWalkComponent, MoveInputEvent>(OnMoveInput);
    }

    private void OnMoveInput(Entity<StealthOnWalkComponent> ent, ref MoveInputEvent args)
    {
        var walking = !args.Entity.Comp.Sprinting;
        if (!TryComp<StealthComponent>(ent, out var stealth) || stealth.Enabled == walking)
            return;

        _stealth.SetEnabled(ent, walking, stealth);
        ent.Comp.Stealth = stealth.Enabled;
    }
}
