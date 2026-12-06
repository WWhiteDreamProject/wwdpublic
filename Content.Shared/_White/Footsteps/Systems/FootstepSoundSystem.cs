using Content.Shared._White.Footsteps.Components;
using Content.Shared._White.Movement.Controllers;
using Content.Shared.Inventory;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._White.Footsteps.Systems;

public sealed class FootstepSoundSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _gameTiming = default!;

    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private EntityQuery<FootstepSoundComponent> _soundQuery;

    public override void Initialize()
    {
        base.Initialize();

        _soundQuery = GetEntityQuery<FootstepSoundComponent>();

        SubscribeLocalEvent<FootstepSoundComponent, AfterHandleMoveEvent>(OnAfterHandleMove);
    }

    #region Event Handling

    private void OnAfterHandleMove(Entity<FootstepSoundComponent> ent, ref AfterHandleMoveEvent args)
    {
        if (_gameTiming is not { IsFirstTimePredicted: true, InSimulation: true })
            return;

        if (!args.Moving || args.Weightless)
            return;

        var mover = args.Entity.Comp1;
        var transform = args.Entity.Comp2;

        var coordinates = _transform.GetMapCoordinates(ent, transform);
        var distance = mover.Sprinting ? ent.Comp.SprintDistance : ent.Comp.WalkDistance;
        var currentDistance = (coordinates.Position - ent.Comp.LastPosition.Position).Length();

        ent.Comp.Distance += currentDistance;
        ent.Comp.LastPosition = coordinates;

        if (ent.Comp.Distance < distance)
            return;

        ent.Comp.Distance = 0f;

        var ev = new AfterFootstepSoundEvent();
        RaiseLocalEvent(ent, ref ev);

        if (ent.Comp.Sound is not { } sound)
            return;

        var volume = sound.Params.Volume + (mover.Sprinting ? ent.Comp.SprintVolume : ent.Comp.WalkVolume);
        var audioParams = sound.Params.WithVolume(volume);

        _audio.PlayPredicted(sound, ent, ent, audioParams);
    }

    #endregion

    #region Public API

    /// <summary>
    /// Picks the footstep sound of the entity.
    /// </summary>
    public void RefreshSound(Entity<FootstepSoundComponent?> ent)
    {
        if (!_soundQuery.Resolve(ent, ref ent.Comp, false))
            return;

        var ev = new UpdateFootstepSoundEvent(null, 0);
        RaiseLocalEvent(ent, ref ev);

        if (ent.Comp.Sound == ev.Sound)
            return;

        ent.Comp.Sound = ev.Sound;
        DirtyField(ent, ent.Comp, nameof(FootstepSoundComponent.Sound));
    }

    #endregion
}

/// <summary>
/// Raised on an entity after a footstep sound has been produced.
/// </summary>
[ByRefEvent]
public record struct AfterFootstepSoundEvent : IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;
}

/// <summary>
/// Raised on an entity to determinate <see cref="FootstepSoundComponent.Sound"/>.
/// </summary>
[ByRefEvent]
public record struct UpdateFootstepSoundEvent(SoundSpecifier? Sound, int Priority) : IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;

    public void SetSound(SoundSpecifier? sound, int priority)
    {
        if (Sound != null && Priority < priority)
            return;

        Sound = sound;
        Priority = priority;
    }
}
