using Robust.Shared.Containers;

namespace Content.Shared._White.Containers;

public sealed partial class WhiteContainerSystem : EntitySystem
{
    [Dependency] private readonly SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        InitializeRelay();
    }
}
