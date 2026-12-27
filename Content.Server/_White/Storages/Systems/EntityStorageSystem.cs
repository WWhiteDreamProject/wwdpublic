using System.Diagnostics.CodeAnalysis;
using Content.Server.Atmos.EntitySystems;
using Content.Server._White.Respirator.Systems;
using Content.Server.Construction;
using Content.Server.Construction.Components;
using Content.Shared._White.Storages.Components;
using Content.Shared._White.Storages.Systems;
using Content.Shared.Atmos;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server._White.Storages.Systems;

public sealed class EntityStorageSystem : SharedEntityStorageSystem
{
    [Dependency] private readonly IMapManager _mapManager = default!;

    [Dependency] private readonly AtmosphereSystem _atmosphere = default!;
    [Dependency] private readonly ConstructionSystem _construction = default!;
    [Dependency] private readonly MapSystem _map = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EntityStorageComponent, MapInitEvent>(OnMapInit);

        SubscribeLocalEvent<InsideEntityStorageComponent, AtmosExposedGetAirEvent>(OnAtmosExposedGetAir);
        SubscribeLocalEvent<InsideEntityStorageComponent, GetInhaleLocationEvent>(OnInhaleLocation);
        SubscribeLocalEvent<InsideEntityStorageComponent, GetExhaleLocationEvent>(OnExhaleLocation);
    }

    #region Event Handling

    protected override void OnInit(Entity<EntityStorageComponent> ent, ref ComponentInit args)
    {
        base.OnInit(ent, ref args);

        // TODO: Why it`s here?
        if (!TryComp<ConstructionComponent>(ent, out var construction))
            return;

        _construction.AddContainer(ent, EntityStorageComponent.ContainerId, construction);
    }

    private void OnMapInit(Entity<EntityStorageComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Open || ent.Comp.Air.TotalMoles != 0)
            return;

        TakeGas(ent);
    }

    private void OnAtmosExposedGetAir(Entity<InsideEntityStorageComponent> ent, ref AtmosExposedGetAirEvent args)
    {
        if (args.Handled)
            return;

        if (!StorageQuery.TryComp(ent.Comp.Storage, out var storage))
            return;

        if (!storage.Airtight)
            return;

        args.Gas = storage.Air;
        args.Handled = true;
    }

    private void OnInhaleLocation(Entity<InsideEntityStorageComponent> ent, ref GetInhaleLocationEvent args)
    {
        if (!StorageQuery.TryComp(ent.Comp.Storage, out var storage))
            return;

        if (!storage.Airtight)
            return;

        args.Gas = storage.Air;
    }

    private void OnExhaleLocation(Entity<InsideEntityStorageComponent> ent, ref GetExhaleLocationEvent args)
    {
        if (!StorageQuery.TryComp(ent.Comp.Storage, out var storage))
            return;

        if (!storage.Airtight)
            return;

        args.Gas = storage.Air;
    }

    #endregion

    #region Private API

    private bool TryGetTileMixture(Entity<EntityStorageComponent> ent, [NotNullWhen(true)] out GasMixture? mixture)
    {
        mixture = null;

        var coordinates = _transform.ToMapCoordinates(new EntityCoordinates(ent, ent.Comp.EnteringOffset));
        if (!_mapManager.TryFindGridAt(coordinates, out var gridUid, out var grid))
            return false;

        var tileRef = _map.GetTileRef(gridUid, grid, coordinates);
        if (_atmosphere.GetTileMixture(gridUid, null, tileRef.GridIndices, true) is not { } tileMixture)
            return false;

        mixture = tileMixture;
        return true;
    }

    public override void ReleaseGas(Entity<EntityStorageComponent> ent)
    {
        base.ReleaseGas(ent);

        if (!ent.Comp.Airtight)
            return;

        if (!TryGetTileMixture(ent, out var mixture))
            return;

        _atmosphere.Merge(mixture, ent.Comp.Air);
        ent.Comp.Air.Clear();
    }

    public override void TakeGas(Entity<EntityStorageComponent> ent)
    {
        base.TakeGas(ent);

        if (!ent.Comp.Airtight)
            return;

        if (!TryGetTileMixture(ent, out var mixture))
            return;

        _atmosphere.Merge(ent.Comp.Air, mixture.RemoveVolume(ent.Comp.Air.Volume));
    }

    #endregion
}
