using Content.Shared.Movement.Pulling.Components;
using Robust.Client.Physics;
using Robust.Client.Player;

namespace Content.Client._White.Pullable.Systems;

public sealed class PullableSystem : EntitySystem
{
    [Dependency] private readonly IPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PullableComponent, UpdateIsPredictedEvent>(OnUpdateIsPredicted);
    }

    #region Event Handling

    private void OnUpdateIsPredicted(Entity<PullableComponent> ent, ref UpdateIsPredictedEvent args)
    {
        if (ent.Comp.Puller == _player.LocalEntity)
        {
            args.IsPredicted = true;
            return;
        }

        if (ent.Comp.Puller == null)
            return;

        args.BlockPrediction = true;
    }

    #endregion
}
