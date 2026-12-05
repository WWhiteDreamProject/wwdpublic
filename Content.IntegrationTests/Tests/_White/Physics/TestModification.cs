namespace Content.IntegrationTests.Tests._White.Physics;

public readonly record struct TestModification(
    string FixtureId,
    int RemoveMask = 0,
    int AddMask = 0,
    int RemoveLayer = 0,
    int AddLayer = 0);
