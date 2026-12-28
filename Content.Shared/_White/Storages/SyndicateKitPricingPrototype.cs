using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._White.Storages;

/// <summary>
///     Pricing rules for syndicate kit balance tests, defining global bounds and how items not sold
///     directly derive their telecrystal value from uplink bundles.
/// </summary>
[Prototype]
public sealed partial class SyndicateKitPricingPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public FixedPoint2 MinTotalCost;

    [DataField(required: true)]
    public FixedPoint2 MaxTotalCost;

    [DataField]
    public List<SyndicateKitBundlePrice> Bundles = new();
}

[DataDefinition]
public sealed partial class SyndicateKitBundlePrice
{
    [DataField(required: true)]
    public EntProtoId Item;

    [DataField(required: true)]
    public EntProtoId Bundle;

    [DataField(required: true)]
    public int Count;
}
