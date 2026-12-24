using Content.Shared._White.Footsteps.Systems;
using Content.Shared._White.Movement.Controllers;
using Content.Shared._White.Movement.Systems;
using Content.Shared._White.Tiles.Components;
using Content.Shared.Inventory.Events;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._White.Tiles.Systems;

public sealed class TileAffectedSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDefinition = default!;

    [Dependency] private readonly FootstepSoundSystem _footstepSound = default!;
    [Dependency] private readonly MovementModifierSystem _movementModifier = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;

    private EntityQuery<MapGridComponent> _gridQuery;

    private const string ShoesSlot = "shoes";

    public override void Initialize()
    {
        base.Initialize();

        _gridQuery = GetEntityQuery<MapGridComponent>();

        SubscribeLocalEvent<TileAffectedComponent, BeforeHandleMoveEvent>(OnBeforeHandleMove);
        SubscribeLocalEvent<TileAffectedComponent, DidEquipEvent>(OnDidEquip);
        SubscribeLocalEvent<TileAffectedComponent, DidUnequipEvent>(OnDidUnequip);
        SubscribeLocalEvent<TileAffectedComponent, RefreshFrictionModifiersEvent>(OnRefreshFrictionModifiers);
        SubscribeLocalEvent<TileAffectedComponent, UpdateFootstepSoundEvent>(OnUpdateFootstepSound);
    }

    #region Event Handling

    private void OnBeforeHandleMove(Entity<TileAffectedComponent> ent, ref BeforeHandleMoveEvent args)
    {
        var tile = GetTile(args.Entity.Comp2);
        if (tile?.ID == ent.Comp.Tile)
            return;

        ent.Comp.Tile = tile?.ID;
        Dirty(ent);

        var ev = new TileChangedEvent(tile);
        RaiseLocalEvent(ent, ref ev);

        _footstepSound.RefreshSound(ent.Owner);
        _movementModifier.RefreshFrictionModifiers((ent.Owner, args.Entity.Comp1, null));
    }

    private void OnDidEquip(Entity<TileAffectedComponent> ent, ref DidEquipEvent args)
    {
        if (args.Slot != ShoesSlot)
            return;

        ent.Comp.HasShoes = true;
        _footstepSound.RefreshSound(ent.Owner);
    }

    private void OnDidUnequip(Entity<TileAffectedComponent> ent, ref DidUnequipEvent args)
    {
        if (args.Slot != ShoesSlot)
            return;

        ent.Comp.HasShoes = false;
        _footstepSound.RefreshSound(ent.Owner);
    }

    private void OnRefreshFrictionModifiers(Entity<TileAffectedComponent> ent, ref RefreshFrictionModifiersEvent args)
    {
        if (!_prototype.TryIndex(ent.Comp.Tile, out var tile))
            return;

        if (tile.MobAcceleration is { } acceleration)
            args.Acceleration = acceleration;

        if (tile.MobFriction is not { } friction)
            return;

        args.Friction = friction;
    }

    private void OnUpdateFootstepSound(Entity<TileAffectedComponent> ent, ref UpdateFootstepSoundEvent args)
    {
        if (!_prototype.TryIndex(ent.Comp.Tile, out var tile))
            return;

        var sound = ent.Comp.HasShoes ? tile.FootstepSounds : tile.BarestepSounds;
        args.SetSound(sound, tile.FootstepSoundPriority);
    }

    #endregion

    #region Private API

    /// <summary>
    /// Returns the definition of the tile the entity stands on, or null if it is not on a grid or the tile is empty.
    /// </summary>
    private ContentTileDefinition? GetTile(TransformComponent transform)
    {
        if (transform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return null;

        if (!_map.TryGetTileRef(gridUid, grid, transform.Coordinates, out var tile) || tile.Tile.IsEmpty)
            return null;

        return (ContentTileDefinition) _tileDefinition[tile.Tile.TypeId];
    }

    #endregion
}

/// <summary>
/// Event raised on an entity after changes to the tile it is standing on.
/// </summary>
[ByRefEvent]
public record struct TileChangedEvent(ContentTileDefinition? Tile);
