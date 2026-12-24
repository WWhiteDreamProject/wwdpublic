namespace Content.Shared._White.Transform.Systems;

public sealed partial class WhiteTransformSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        InitializeRelay();
    }
}
