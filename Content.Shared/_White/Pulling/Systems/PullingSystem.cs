using System.Numerics;
using Content.Shared._White.Movement.Controllers;
using Content.Shared.Movement.Pulling.Components;

namespace Content.Shared._White.Pulling.Systems;

public sealed class PullingSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PullableComponent, BeforeHandleMoveEvent>(OnBeforeHandleMove);
    }

    #region Event Handling

    private void OnBeforeHandleMove(Entity<PullableComponent> ent, ref BeforeHandleMoveEvent args)
    {
        if (!ent.Comp.BeingPulled)
            return;

        args.Handled = true;
        args.WishDirection = Vector2.Zero;
    }

    #endregion
}
