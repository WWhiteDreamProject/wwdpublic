using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._White.Storages.Components;

/// <summary>
///     Metadata storing the expected uplink telecrystal value of a syndicate kit prototype
///     so integration tests can detect cost drift when uplink prices change.
/// </summary>
[RegisterComponent]
public sealed partial class SyndicateKitValueComponent : Component
{
    /// <summary>
    ///     Expected total value of the kit's contents (including <see cref="UnlistedCost"/>), in telecrystals.
    /// </summary>
    [DataField(required: true)]
    public FixedPoint2 ExpectedCost;

    /// <summary>
    ///     Allowed drift from <see cref="ExpectedCost"/> in telecrystals before the balance test fails.
    /// </summary>
    [DataField]
    public FixedPoint2 Tolerance = 2;

    /// <summary>
    ///     Optional estimated value in telecrystals for kit items not currently sold in the uplink.
    /// </summary>
    [DataField]
    public FixedPoint2 UnlistedCost;
}
