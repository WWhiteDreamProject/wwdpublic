using Content.Server._White.Shuttles.Controllers;
using Content.Shared.Shuttles.Components;

namespace Content.Server._White.Shuttles.Systems;

public sealed class PreventPilotSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PreventPilotComponent, UpdateCanPilotingEvent>(OnUpdateCanPiloting);
    }

    #region Event Handling

    private void OnUpdateCanPiloting(Entity<PreventPilotComponent> ent, ref UpdateCanPilotingEvent args)
    {
        args.CanPiloting = false;
    }

    #endregion
}
