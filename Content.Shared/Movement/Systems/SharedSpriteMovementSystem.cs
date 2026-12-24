using Content.Shared._White.Movement;
using Content.Shared._White.Movement.Controllers;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;

namespace Content.Shared.Movement.Systems;

public abstract class SharedSpriteMovementSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpriteMovementComponent, SpriteMoveEvent>(OnSpriteMoveInput);
        SubscribeLocalEvent<SpriteMovementComponent, MoveInputEvent>(OnMoveInput); // WD EDIT
    }

    // WD EDIT START
    private void OnMoveInput(Entity<SpriteMovementComponent> ent, ref MoveInputEvent args)
    {
        var ev = new SpriteMoveEvent(args.Entity.Comp.HeldMoveButtons != MoveButtons.None);
        OnSpriteMoveInput(ent, ref ev);
    }
    // WD EDIT END

    private void OnSpriteMoveInput(Entity<SpriteMovementComponent> ent, ref SpriteMoveEvent args)
    {
        if (ent.Comp.IsMoving == args.IsMoving)
            return;

        ent.Comp.IsMoving = args.IsMoving;
        Dirty(ent);
    }
}
