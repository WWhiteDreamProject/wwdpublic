using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.NUnit.Constraints;
using Content.Shared._White.Physics.Components;
using Content.Shared._White.Physics.Systems;
using Content.Shared.Physics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;

namespace Content.IntegrationTests.Tests._White.Physics;

[TestOf(typeof(PhysicsModifierSystem))]
[TestOf(typeof(PhysicsModifierComponent))]
public sealed class PhysicsModifierTest : GameTest
{
    private const string DummyId = "PhysicsModifierTestDummy";
    private const string ModifiedFixture = "modified";
    private const string UntouchedFixture = "untouched";

    private const int BaseMask = (int) CollisionGroup.Impassable;
    private const int BaseLayer = (int) CollisionGroup.Opaque;
    private const int UntouchedMask = (int) CollisionGroup.LowImpassable;
    private const int UntouchedLayer = (int) CollisionGroup.BulletImpassable;

    [TestPrototypes]
    private const string Prototypes = $@"
- type: entity
  id: {DummyId}
  components:
  - type: Physics
    bodyType: Dynamic
  - type: Fixtures
    fixtures:
      {ModifiedFixture}:
        shape:
          !type:PhysShapeCircle
          radius: 0.35
        mask:
        - Impassable
        layer:
        - Opaque
      {UntouchedFixture}:
        shape:
          !type:PhysShapeCircle
          radius: 0.35
        hard: false
        mask:
        - LowImpassable
        layer:
        - BulletImpassable
";

    [SidedDependency(Side.Server)] private readonly PhysicsModifierSystem _physicsModifier = null!;
    [SidedDependency(Side.Server)] private readonly PhysicsModifierTestSystem _testSystem = null!;
    [SidedDependency(Side.Server)] private readonly SharedPhysicsSystem _physics = null!;

    private EntityCoordinates _spawnCoords;

    /// <summary>
    /// Only the server is used, so the client doesn't need to be connected.
    /// </summary>
    public override PoolSettings PoolSettings => PsDisconnected;

    public override async Task DoSetup()
    {
        await base.DoSetup();

        var map = await Pair.CreateTestMap();
        _spawnCoords = map.GridCoords;
    }

    public override async Task DoTeardown()
    {
        await Server.WaitPost(() => _testSystem.Modifications.Clear());

        await base.DoTeardown();
    }



    [Test]
    [RunOnSide(Side.Server)]
    [Description("A modification is applied to its fixture only and is remembered in PhysicsModifierComponent.")]
    public void ApplyModification()
    {
        var dummy = SSpawnAtPosition(DummyId, _spawnCoords);

        Modify(
            dummy,
            new (
                ModifiedFixture,
                RemoveMask: (int) CollisionGroup.Impassable,
                AddMask: (int) CollisionGroup.MidImpassable,
                AddLayer: (int) CollisionGroup.HighImpassable));

        using (Assert.EnterMultipleScope())
        {
            AssertCollision(
                dummy,
                ModifiedFixture,
                (int) CollisionGroup.MidImpassable,
                BaseLayer | (int) CollisionGroup.HighImpassable);
            AssertCollision(dummy, UntouchedFixture, UntouchedMask, UntouchedLayer);

            Assert.That(dummy, Has.Comp<PhysicsModifierComponent>(Server));
            var modifier = SComp<PhysicsModifierComponent>(dummy);
            Assert.That(modifier.Fixtures.Keys, Is.EquivalentTo(new[] { ModifiedFixture }));

            var recorded = modifier.Fixtures[ModifiedFixture];
            Assert.That(recorded.RemovedMask, Is.EqualTo((int) CollisionGroup.Impassable));
            Assert.That(recorded.AddedMask, Is.EqualTo((int) CollisionGroup.MidImpassable));
            Assert.That(recorded.RemovedLayer, Is.EqualTo(0));
            Assert.That(recorded.AddedLayer, Is.EqualTo((int) CollisionGroup.HighImpassable));
        }
    }

    [Test]
    [RunOnSide(Side.Server)]
    [Description("Once nothing modifies the entity, the original collision is restored and the component is removed.")]
    public void RevertModification()
    {
        var dummy = SSpawnAtPosition(DummyId, _spawnCoords);

        Modify(
            dummy,
            new (
                ModifiedFixture,
                RemoveMask: (int) CollisionGroup.Impassable,
                AddMask: (int) CollisionGroup.MidImpassable,
                RemoveLayer: (int) CollisionGroup.Opaque,
                AddLayer: (int) CollisionGroup.HighImpassable));

        Modify(dummy, null);

        using (Assert.EnterMultipleScope())
        {
            AssertCollision(dummy, ModifiedFixture, BaseMask, BaseLayer);
            AssertCollision(dummy, UntouchedFixture, UntouchedMask, UntouchedLayer);
            Assert.That(dummy, Has.No.Comp<PhysicsModifierComponent>(Server));
        }
    }

    [Test]
    [RunOnSide(Side.Server)]
    [Description("Changing the modification replaces the previous one instead of stacking on top of it.")]
    public void ReplaceModification()
    {
        var dummy = SSpawnAtPosition(DummyId, _spawnCoords);

        Modify(
            dummy,
            new (
                ModifiedFixture,
                RemoveMask: (int) CollisionGroup.Impassable,
                AddLayer: (int) CollisionGroup.HighImpassable));

        Modify(
            dummy,
            new (
                ModifiedFixture,
                AddMask: (int) CollisionGroup.MidImpassable));

        using (Assert.EnterMultipleScope())
        {
            AssertCollision(dummy, ModifiedFixture, BaseMask | (int) CollisionGroup.MidImpassable, BaseLayer);

            var recorded = SComp<PhysicsModifierComponent>(dummy).Fixtures[ModifiedFixture];
            Assert.That(recorded.RemovedMask, Is.EqualTo(0));
            Assert.That(recorded.AddedMask, Is.EqualTo((int) CollisionGroup.MidImpassable));
            Assert.That(recorded.RemovedLayer, Is.EqualTo(0));
            Assert.That(recorded.AddedLayer, Is.EqualTo(0));
        }
    }

    [Test]
    [RunOnSide(Side.Server)]
    [Description("Collision bits changed by anything else while modified are kept after the modification is reverted.")]
    public void PreserveExternalChanges()
    {
        var dummy = SSpawnAtPosition(DummyId, _spawnCoords);
        var fixtures = SComp<FixturesComponent>(dummy);
        var fixture = fixtures.Fixtures[ModifiedFixture];

        Modify(
            dummy,
            new (
                ModifiedFixture,
                RemoveMask: (int) CollisionGroup.Impassable,
                AddLayer: (int) CollisionGroup.HighImpassable));

        // Something else changes bits that the modification doesn't touch.
        _physics.SetCollisionMask(
            dummy,
            ModifiedFixture,
            fixture,
            fixture.CollisionMask | (int) CollisionGroup.LowImpassable,
            fixtures);
        _physics.SetCollisionLayer(
            dummy,
            ModifiedFixture,
            fixture,
            fixture.CollisionLayer | (int) CollisionGroup.BulletImpassable,
            fixtures);

        Modify(dummy, null);

        using (Assert.EnterMultipleScope())
        {
            AssertCollision(
                dummy,
                ModifiedFixture,
                BaseMask | (int) CollisionGroup.LowImpassable,
                BaseLayer | (int) CollisionGroup.BulletImpassable);
            Assert.That(dummy, Has.No.Comp<PhysicsModifierComponent>(Server));
        }
    }

    [Test]
    [RunOnSide(Side.Server)]
    [Description("A modification that changes nothing (removes absent bits, adds present ones) isn't remembered.")]
    public void NoOpModification()
    {
        var dummy = SSpawnAtPosition(DummyId, _spawnCoords);

        Modify(
            dummy,
            new (
                ModifiedFixture,
                RemoveMask: (int) CollisionGroup.LowImpassable,
                AddMask: (int) CollisionGroup.Impassable,
                RemoveLayer: (int) CollisionGroup.HighImpassable,
                AddLayer: (int) CollisionGroup.Opaque));

        using (Assert.EnterMultipleScope())
        {
            AssertCollision(dummy, ModifiedFixture, BaseMask, BaseLayer);
            Assert.That(dummy, Has.No.Comp<PhysicsModifierComponent>(Server));
        }
    }

    /// <summary>
    /// Sets the modification of the entity (null removes it) and refreshes its collision.
    /// </summary>
    private void Modify(EntityUid uid, TestModification? modification)
    {
        if (modification is { } value)
            _testSystem.Modifications[uid] = value;
        else
            _testSystem.Modifications.Remove(uid);

        _physicsModifier.RefreshCollision(uid);
    }

    private void AssertCollision(EntityUid uid, string id, int mask, int layer)
    {
        var fixture = SComp<FixturesComponent>(uid).Fixtures[id];
        Assert.That(fixture.CollisionMask, Is.EqualTo(mask), $"Unexpected collision mask of fixture {id}.");
        Assert.That(fixture.CollisionLayer, Is.EqualTo(layer), $"Unexpected collision layer of fixture {id}.");
    }
}
