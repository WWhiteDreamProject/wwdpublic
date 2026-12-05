using System.Numerics;
using Content.Shared._White.Storages.Systems;
using Content.Shared.Atmos;
using Content.Shared.Physics;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared._White.Storages.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true), AutoGenerateComponentPause]
[Access(typeof(SharedEntityStorageSystem), Other = AccessPermissions.ReadExecute)]
public sealed partial class EntityStorageComponent : Component
{
    /// <summary>
    /// Container ID for entity storage.
    /// </summary>
    public const string ContainerId = "entity_storage";

    /// <summary>
    /// Whether the container is sealed and traps air inside of it.
    /// </summary>
    [DataField]
    public bool Airtight = true;

    /// <summary>
    /// Whether all the contents stored should be deleted with the entity storage.
    /// </summary>
    [DataField]
    public bool DeleteContentsOnDestruction;

    /// <summary>
    /// Whether the entity still has collision when open.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool IsCollidableWhenOpen;

    /// <summary>
    /// Whether light is occluded by the storage.
    /// </summary>
    [DataField]
    public bool OccludesLight = true;

    /// <summary>
    /// Whether the entity storage is open or closed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Open;

    /// <summary>
    /// If true, it opens the storage when the entity inside of it moves
    /// If false, it prevents the storage from opening when the entity inside of it moves.
    /// This is for objects that you want the player to move while inside, like large cardboard boxes, without opening the storage.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool OpenOnMove = true;

    /// <summary>
    /// The collision groups checked, so that items are deposited or grabbed from inside walls.
    /// </summary>
    [DataField]
    public CollisionGroup EnteringOffsetCollisionFlags = CollisionGroup.Impassable | CollisionGroup.MidImpassable;

    /// <summary>
    /// Whether to show the contents when the storage is closed.
    /// </summary>
    [DataField]
    public bool ShowContents;

    /// <summary>
    /// Blacklist for what entities are not allowed to be inserted into this container.
    /// Blacklist takes priority over whitelist.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// Whitelist for what entities are allowed to be inserted into this container. If this is not null, the
    /// standard requirement that the entity must be an item or mob is waived.
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist = new()
    {
        Components =
        [
            "MobState",
            "Item",
        ],
    };

    /// <summary>
    /// How close you have to be to the "entering" spot to be able to enter.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float EnteringRange = 0.18f;

    /// <summary>
    /// Maximum width or height of an entity allowed inside the storage.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MaxSize = 1.0f;

    /// <summary>
    /// Gas currently contained in this entity storage.
    /// None while open. Grabs gas from the atmosphere when closed, and exposes any entities inside to it.
    /// </summary>
    [DataField]
    public GasMixture Air { get; set; } = new(200);

    /// <summary>
    /// The total amount of items that can fit in one entity storage.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Capacity = 30;

    /// <summary>
    /// Collision masks that get removed when the storage gets opened.
    /// </summary>
    [DataField]
    public int MasksToRemove = (int)(
        CollisionGroup.MidImpassable |
        CollisionGroup.HighImpassable |
        CollisionGroup.LowImpassable |
        CollisionGroup.BulletImpassable |
        CollisionGroup.Opaque);

    /// <summary>
    /// The sound made when closed.
    /// </summary>
    [DataField]
    public SoundSpecifier CloseSound = new SoundPathSpecifier("/Audio/Effects/closetclose.ogg");

    /// <summary>
    /// The sound made when opened.
    /// </summary>
    [DataField]
    public SoundSpecifier OpenSound = new SoundPathSpecifier("/Audio/Effects/closetopen.ogg");

    /// <summary>
    /// The delay between opening attempts when stuck inside an entity storage.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan InternalOpenAttemptDelay = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// The next time a player stuck inside the entity storage can attempt to open it from inside.
    /// </summary>
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan NextInternalOpenAttempt;

    /// <summary>
    /// The offset for where items are emptied/vacuumed for the EntityStorage.
    /// </summary>
    [DataField]
    public Vector2 EnteringOffset = new(0, 0);

    /// <summary>
    /// The contents of the storage.
    /// </summary>
    [ViewVariables]
    public Container Contents = default!;
}
