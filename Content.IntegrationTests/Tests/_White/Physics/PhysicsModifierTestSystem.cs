using System.Collections.Generic;
using Content.Shared._White.Physics.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics;

namespace Content.IntegrationTests.Tests._White.Physics;

/// <summary>
/// Modifies the collision of entities registered in <see cref="Modifications"/>, the way a real system would.
/// </summary>
public sealed class PhysicsModifierTestSystem : EntitySystem
{
    public readonly Dictionary<EntityUid, TestModification> Modifications = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FixturesComponent, UpdateCollisionEvent>(OnUpdateCollision);
    }

    private void OnUpdateCollision(Entity<FixturesComponent> ent, ref UpdateCollisionEvent args)
    {
        if (!Modifications.TryGetValue(ent, out var modification) || modification.FixtureId != args.FixtureId)
            return;

        args.Mask = (args.Mask & ~modification.RemoveMask) | modification.AddMask;
        args.Layer = (args.Layer & ~modification.RemoveLayer) | modification.AddLayer;
    }
}
