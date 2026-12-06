using Content.Shared._White.CustomGhostSystem;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._White;

[TestFixture]
public sealed class CustomGhostDefaultTest
{
    [Test]
    public async Task CustomGhostDefaultPrototypePresent()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var prototypeManager = server.ResolveDependency<IPrototypeManager>();
        Assert.That(prototypeManager.HasIndex<CustomGhostPrototype>("default"));
        await pair.CleanReturnAsync();
    }
}
