using Content.Shared._White.Tiles.Systems;
using Content.Shared.Maps;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._White.Tiles.Components;

/// <summary>
/// Determines whether this entity processes interactions with the tile it is standing on.
/// </summary>
[Access(typeof(TileAffectedSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class TileAffectedComponent : Component
{
    /// <summary>
    /// Is the entity currently wearing footwear? TODO: I dont love it 😭
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool HasShoes = false;

    /// <summary>
    /// The ID of the tile on which the entity is currently located.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public ProtoId<ContentTileDefinition>? Tile = null;
}
