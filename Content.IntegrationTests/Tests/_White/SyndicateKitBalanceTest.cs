using System.Collections.Generic;
using System.Linq;
using Content.Server.Spawners.Components;
using Content.Server.Store.Conditions;
using Content.Server.Traitor.Uplink;
using Content.Shared._White.Storages;
using Content.Shared._White.Storages.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Storage.Components;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Tag;
using Content.Shared.Whitelist;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._White;

[TestFixture]
public sealed class SyndicateKitBalanceTest
{
    private static readonly EntProtoId SpawnerProtoId = "RandomSyndicateKitSpawner";
    private static readonly EntProtoId BaseKitProtoId = "BoxSyndicateKit";
    private static readonly EntProtoId UplinkPresetProtoId = "StorePresetUplink";
    private static readonly ProtoId<ListingPrototype> KitListingProtoId = "UplinkRandomSyndicateKit";
    private static readonly ProtoId<SyndicateKitPricingPrototype> PricingProtoId = "DefaultSyndicateKitPricing";
    private static readonly ProtoId<TagPrototype> NukeOpsUplinkTag = "NukeOpsUplink";
    private const string SurplusBundleComponent = "SurplusBundle";

    private enum ListingScope
    {
        Excluded,
        Traitor,
        NukieOnly,
    }

    private readonly record struct UnitPrice(decimal Cost, bool IsNukieOnly, string Source = null);

    private static decimal ToDecimal(FixedPoint2 value) => value.Value / 100m;

    private static bool IsOnlyNukeOpsTag(EntityWhitelist filter)
    {
        return filter.Tags is { Count: 1 } &&
               filter.Tags[0] == NukeOpsUplinkTag &&
               filter.Components is not { Length: > 0 } &&
               filter.MindRoles is not { Length: > 0 } &&
               filter.Sizes is not { Count: > 0 };
    }

    private static bool IsOnlySurplusBundleComponent(EntityWhitelist filter)
    {
        return filter.Components is { Length: 1 } &&
               filter.Components[0] == SurplusBundleComponent &&
               filter.Tags is not { Count: > 0 } &&
               filter.MindRoles is not { Length: > 0 } &&
               filter.Sizes is not { Count: > 0 };
    }

    private static ListingScope ClassifyListing(
        ListingPrototype listing,
        HashSet<ProtoId<StoreCategoryPrototype>> uplinkCategories)
    {
        if (!listing.Categories.Any(uplinkCategories.Contains))
            return ListingScope.Excluded;

        if (listing.Conditions == null)
            return ListingScope.Traitor;

        var isNukieOnly = false;
        var isTraitorOnly = false;

        foreach (var condition in listing.Conditions)
        {
            switch (condition)
            {
                case BuyerJobCondition:
                case BuyerSpeciesCondition:
                case BuyerDepartmentCondition:
                case BuyerAntagCondition:
                case BuyBeforeCondition:
                    return ListingScope.Excluded;
                case BuyerWhitelistCondition buyerCond:
                    if (buyerCond.Whitelist != null)
                        return ListingScope.Excluded;
                    if (buyerCond.Blacklist != null && !IsOnlySurplusBundleComponent(buyerCond.Blacklist))
                        return ListingScope.Excluded;
                    break;
                case StoreWhitelistCondition storeCond:
                    if (storeCond.Whitelist != null)
                    {
                        if (!IsOnlyNukeOpsTag(storeCond.Whitelist))
                            return ListingScope.Excluded;
                        isNukieOnly = true;
                    }

                    if (storeCond.Blacklist != null)
                    {
                        if (!IsOnlyNukeOpsTag(storeCond.Blacklist))
                            return ListingScope.Excluded;
                        isTraitorOnly = true;
                    }

                    break;
            }
        }

        if (isNukieOnly && isTraitorOnly)
            return ListingScope.Excluded;

        return isNukieOnly ? ListingScope.NukieOnly : ListingScope.Traitor;
    }

    private static Dictionary<string, int> CountFillContents(StorageFillComponent fill, string protoId)
    {
        var counts = new Dictionary<string, int>();
        foreach (var entry in fill.Contents)
        {
            if (entry.PrototypeId is not { } itemId)
                continue;

            Assert.That(entry.Amount, Is.GreaterThan(0),
                $"Prototype '{protoId}' has non-positive StorageFill amount ({entry.Amount}) for '{itemId}'.");
            Assert.That(entry.SpawnProbability, Is.EqualTo(1f),
                $"Prototype '{protoId}' has probabilistic StorageFill entry for '{itemId}' (prob={entry.SpawnProbability}).");
            Assert.That(entry.MaxAmount, Is.LessThanOrEqualTo(entry.Amount),
                $"Prototype '{protoId}' has variable StorageFill amount ({entry.Amount}..{entry.MaxAmount}) for '{itemId}'.");
            Assert.That(string.IsNullOrEmpty(entry.GroupId), Is.True,
                $"Prototype '{protoId}' has orGroup StorageFill entry '{entry.GroupId}' for '{itemId}'.");

            counts[itemId.Id] = counts.GetValueOrDefault(itemId.Id) + entry.Amount;
        }

        return counts;
    }

    [Test]
    public async Task SyndicateKitsStayWithinCostBoundsAndExpectedValue()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var compFact = server.ResolveDependency<IComponentFactory>();

        if (!protoMan.TryIndex(PricingProtoId, out var pricing))
        {
            Assert.Fail($"Pricing prototype '{PricingProtoId}' not found.");
            await pair.CleanReturnAsync();
            return;
        }

        if (!protoMan.TryIndex(UplinkPresetProtoId, out var uplinkPreset) ||
            !uplinkPreset.TryGetComponent<StoreComponent>(out var uplinkStore, compFact))
        {
            Assert.Fail($"Uplink preset '{UplinkPresetProtoId}' or its StoreComponent not found.");
            await pair.CleanReturnAsync();
            return;
        }

        var uplinkCategories = uplinkStore.Categories;
        var minTotalCost = ToDecimal(pricing.MinTotalCost);
        var maxTotalCost = ToDecimal(pricing.MaxTotalCost);

        var traitorPrices = new Dictionary<string, decimal>();
        var nukieOnlyPrices = new Dictionary<string, decimal>();

        foreach (var listing in protoMan.EnumeratePrototypes<ListingPrototype>())
        {
            if (listing.ProductEntity is not { } product)
                continue;

            if (!listing.Cost.TryGetValue(UplinkSystem.TelecrystalCurrencyPrototype, out var rawCost))
                continue;

            var scope = ClassifyListing(listing, uplinkCategories);
            if (scope == ListingScope.Excluded)
                continue;

            var cost = ToDecimal(rawCost);
            var target = scope == ListingScope.NukieOnly ? nukieOnlyPrices : traitorPrices;
            var key = product.Id;
            if (!target.TryGetValue(key, out var existing) || cost < existing)
                target[key] = cost;
        }

        UnitPrice? GetProductPrice(string productId)
        {
            if (traitorPrices.TryGetValue(productId, out var t))
                return new UnitPrice(t, false);
            if (nukieOnlyPrices.TryGetValue(productId, out var n))
                return new UnitPrice(n, true);
            return null;
        }

        var derivedUnitPrices = new Dictionary<string, UnitPrice>();

        Assert.Multiple(() =>
        {
            Assert.That(minTotalCost, Is.LessThanOrEqualTo(maxTotalCost),
                $"Pricing prototype '{PricingProtoId}' has minTotalCost ({minTotalCost:0.##}) > maxTotalCost ({maxTotalCost:0.##}).");

            if (!protoMan.TryIndex(KitListingProtoId, out var kitListing))
            {
                Assert.Fail($"Kit listing '{KitListingProtoId}' not found.");
            }
            else
            {
                Assert.That(kitListing.ProductEntity, Is.EqualTo(SpawnerProtoId),
                    $"Kit listing '{KitListingProtoId}' should sell '{SpawnerProtoId}', got '{kitListing.ProductEntity}'.");

                if (!kitListing.Cost.TryGetValue(UplinkSystem.TelecrystalCurrencyPrototype, out var kitRawCost))
                {
                    Assert.Fail($"Kit listing '{KitListingProtoId}' is missing Telecrystal cost.");
                }
                else
                {
                    var kitCost = ToDecimal(kitRawCost);
                    Assert.That(minTotalCost, Is.GreaterThanOrEqualTo(kitCost),
                        $"Pricing prototype '{PricingProtoId}' minTotalCost ({minTotalCost:0.##}) is below '{KitListingProtoId}' cost ({kitCost:0.##} TC).");
                }
            }

            foreach (var rule in pricing.Bundles)
            {
                var itemId = rule.Item.Id;
                var bundleId = rule.Bundle.Id;

                Assert.That(rule.Count, Is.GreaterThan(0),
                    $"Bundle rule for '{itemId}' in '{bundleId}' has non-positive count ({rule.Count}).");
                if (rule.Count <= 0)
                    continue;

                if (derivedUnitPrices.ContainsKey(itemId))
                {
                    Assert.Fail($"Duplicate derivation rule for '{itemId}' in '{PricingProtoId}' (bundle '{bundleId}').");
                    continue;
                }

                if (GetProductPrice(bundleId) is not { } bundlePrice)
                {
                    Assert.Fail($"Bundle '{bundleId}' used to derive '{itemId}' in '{PricingProtoId}' is missing from uplink listings.");
                    continue;
                }

                if (traitorPrices.ContainsKey(itemId) || nukieOnlyPrices.ContainsKey(itemId))
                {
                    Assert.Fail(
                        $"Item '{itemId}' derived from bundle '{bundleId}' is now listed directly in the uplink; "
                        + $"remove the redundant rule from '{PricingProtoId}'.");
                    continue;
                }

                if (!protoMan.TryIndex<EntityPrototype>(bundleId, out var bundleProto))
                {
                    Assert.Fail($"Bundle prototype '{bundleId}' not found.");
                    continue;
                }

                if (!bundleProto.TryGetComponent<StorageFillComponent>(out var bundleFill, compFact))
                {
                    Assert.Fail($"Bundle '{bundleId}' is missing StorageFillComponent.");
                    continue;
                }

                var counts = CountFillContents(bundleFill, bundleId);
                Assert.That(counts.GetValueOrDefault(itemId), Is.EqualTo(rule.Count),
                    $"Bundle '{bundleId}' expected {rule.Count}x '{itemId}' in StorageFill, found {counts.GetValueOrDefault(itemId)}.");

                foreach (var extraId in counts.Keys)
                {
                    if (extraId == itemId)
                        continue;

                    if (traitorPrices.ContainsKey(extraId) || nukieOnlyPrices.ContainsKey(extraId))
                    {
                        Assert.Fail(
                            $"Bundle '{bundleId}' extra item '{extraId}' is now listed separately in the uplink; "
                            + $"update derived pricing for '{itemId}' in '{PricingProtoId}' to avoid double-counting.");
                    }
                }

                derivedUnitPrices[itemId] = new UnitPrice(bundlePrice.Cost / rule.Count, bundlePrice.IsNukieOnly, $"bundle:{bundleId}");
            }

            UnitPrice? GetUnitPrice(string itemId)
            {
                if (traitorPrices.TryGetValue(itemId, out var direct))
                    return new UnitPrice(direct, false);
                if (derivedUnitPrices.TryGetValue(itemId, out var derived))
                    return derived;
                if (nukieOnlyPrices.TryGetValue(itemId, out var nukie))
                    return new UnitPrice(nukie, true);
                return null;
            }

            if (!protoMan.TryIndex(SpawnerProtoId, out var spawnerProto))
            {
                Assert.Fail($"Prototype '{SpawnerProtoId}' not found.");
                return;
            }

            if (!spawnerProto.TryGetComponent<RandomSpawnerComponent>(out var spawner, compFact))
            {
                Assert.Fail($"'{SpawnerProtoId}' is missing RandomSpawnerComponent.");
                return;
            }

            var kitProtoIds = spawner.Prototypes.Select(id => id.Id).ToList();
            var uniqueKitIds = new HashSet<string>(kitProtoIds);

            var duplicateKitIds = kitProtoIds
                .GroupBy(id => id)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();
            Assert.That(duplicateKitIds, Is.Empty,
                $"'{SpawnerProtoId}' contains duplicate kit prototypes: [{string.Join(", ", duplicateKitIds)}].");

            var orphanedKitIds = protoMan.EnumeratePrototypes<EntityPrototype>()
                .Where(p => !p.Abstract &&
                            !uniqueKitIds.Contains(p.ID) &&
                            (p.TryGetComponent<SyndicateKitValueComponent>(out _, compFact) ||
                             protoMan.EnumerateParents<EntityPrototype>(p.ID).Any(parent => parent.ID == BaseKitProtoId.Id)))
                .Select(p => p.ID)
                .ToList();
            Assert.That(orphanedKitIds, Is.Empty,
                $"Found syndicate kit prototypes missing from '{SpawnerProtoId}': [{string.Join(", ", orphanedKitIds)}].");

            foreach (var kitProtoId in uniqueKitIds)
            {
                if (!protoMan.TryIndex<EntityPrototype>(kitProtoId, out var kitProto))
                {
                    Assert.Fail($"Kit prototype '{kitProtoId}' not found.");
                    continue;
                }

                if (!kitProto.TryGetComponent<StorageFillComponent>(out var fill, compFact))
                {
                    Assert.Fail($"Kit '{kitProtoId}' is missing StorageFillComponent.");
                    continue;
                }

                if (!kitProto.TryGetComponent<SyndicateKitValueComponent>(out var valueComp, compFact))
                {
                    Assert.Fail($"Kit '{kitProtoId}' is missing {nameof(SyndicateKitValueComponent)}.");
                    continue;
                }

                var unlistedCost = ToDecimal(valueComp.UnlistedCost);
                var expected = ToDecimal(valueComp.ExpectedCost);
                var tolerance = ToDecimal(valueComp.Tolerance);

                Assert.That(unlistedCost, Is.GreaterThanOrEqualTo(0m),
                    $"Kit '{kitProtoId}' has negative {nameof(SyndicateKitValueComponent.UnlistedCost)} ({unlistedCost:0.##}).");
                Assert.That(tolerance, Is.GreaterThanOrEqualTo(0m),
                    $"Kit '{kitProtoId}' has negative {nameof(SyndicateKitValueComponent.Tolerance)} ({tolerance:0.##}).");

                var total = unlistedCost;
                var breakdown = new List<string>();
                var nukiePriced = new List<string>();

                if (unlistedCost != 0m)
                    breakdown.Add($"UnlistedCost={unlistedCost:0.##}");

                var counts = CountFillContents(fill, kitProtoId);
                foreach (var (itemId, amount) in counts)
                {
                    if (GetUnitPrice(itemId) is not { } unitPrice)
                        continue;

                    var lineTotal = unitPrice.Cost * amount;
                    total += lineTotal;

                    var tags = new List<string>();
                    if (unitPrice.Source != null)
                        tags.Add(unitPrice.Source);
                    if (unitPrice.IsNukieOnly)
                    {
                        tags.Add("nukie");
                        nukiePriced.Add($"{amount}x {itemId}");
                    }

                    var suffix = tags.Count > 0 ? $" [{string.Join(", ", tags)}]" : string.Empty;
                    breakdown.Add($"{amount}x {itemId}={lineTotal:0.##}{suffix}");
                }

                var details = $"Total={total:0.##} TC. Priced: [{string.Join(", ", breakdown)}]"
                              + (nukiePriced.Count > 0 ? $". Nukie-only priced: [{string.Join(", ", nukiePriced)}]" : string.Empty);

                Assert.That(total, Is.InRange(minTotalCost, maxTotalCost),
                    $"Kit '{kitProtoId}' exited global TC bounds [{minTotalCost:0.##}, {maxTotalCost:0.##}]. {details}");

                var diff = total - expected;

                Assert.That(Math.Abs(diff), Is.LessThanOrEqualTo(tolerance),
                    $"Kit '{kitProtoId}' drifted by {diff:+0.##;-0.##;0} TC from {nameof(SyndicateKitValueComponent.ExpectedCost)} "
                    + $"{expected:0.##} TC (tolerance ±{tolerance:0.##} TC). "
                    + $"Update the kit so its actual and expected costs match (Resources/Prototypes/_White/Catalog/Fills/Boxes/syndicate.yml). {details}");
            }
        });

        await pair.CleanReturnAsync();
    }
}
