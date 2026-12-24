using Content.Shared._White.Footsteps.Components;
using Content.Shared._White.Transform.Systems;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Robust.Shared.Audio;

namespace Content.Shared._White.Footsteps.Systems;

public sealed class FootstepSoundModifierSystem : EntitySystem
{
    [Dependency] private readonly FootstepSoundSystem _footstepSound = default!;

    private EntityQuery<FootstepSoundModifierComponent> _modifierQuery;

    public override void Initialize()
    {
        base.Initialize();

        _modifierQuery = GetEntityQuery<FootstepSoundModifierComponent>();

        SubscribeLocalEvent<FootstepSoundModifierComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<FootstepSoundModifierComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<FootstepSoundModifierComponent, GotEquippedEvent>(OnGotEquipped);
        SubscribeLocalEvent<FootstepSoundModifierComponent, GotUnequippedEvent>(OnGotUnequipped);
        SubscribeLocalEvent<FootstepSoundModifierComponent, GridRelayedEvent<UpdateFootstepSoundEvent>>(OnUpdateFootstepSound);
        SubscribeLocalEvent<FootstepSoundModifierComponent, InventoryRelayedEvent<UpdateFootstepSoundEvent>>(OnUpdateFootstepSound);
        SubscribeLocalEvent<FootstepSoundModifierComponent, MapRelayedEvent<UpdateFootstepSoundEvent>>(OnUpdateFootstepSound);
        SubscribeLocalEvent<FootstepSoundModifierComponent, UpdateFootstepSoundEvent>(OnUpdateFootstepSound);
    }

    #region Event Handling

    private void OnInit(Entity<FootstepSoundModifierComponent> ent, ref ComponentInit args)
    {
        _footstepSound.RefreshSound(ent.Owner);
    }

    private void OnRemove(Entity<FootstepSoundModifierComponent> ent, ref ComponentRemove args)
    {
        _footstepSound.RefreshSound(ent.Owner);
    }

    private void OnGotEquipped(Entity<FootstepSoundModifierComponent> ent, ref GotEquippedEvent args)
    {
        _footstepSound.RefreshSound(args.Equipee);
    }

    private void OnGotUnequipped(Entity<FootstepSoundModifierComponent> ent, ref GotUnequippedEvent args)
    {
        _footstepSound.RefreshSound(args.Equipee);
    }

    private void OnUpdateFootstepSound(Entity<FootstepSoundModifierComponent> ent, ref GridRelayedEvent<UpdateFootstepSoundEvent> args)
    {
        args.Args.SetSound(ent.Comp.Sound, ent.Comp.Priority);
    }

    private void OnUpdateFootstepSound(Entity<FootstepSoundModifierComponent> ent, ref InventoryRelayedEvent<UpdateFootstepSoundEvent> args)
    {
        args.Args.SetSound(ent.Comp.Sound, ent.Comp.Priority);
    }

    private void OnUpdateFootstepSound(Entity<FootstepSoundModifierComponent> ent, ref MapRelayedEvent<UpdateFootstepSoundEvent> args)
    {
        args.Args.SetSound(ent.Comp.Sound, ent.Comp.Priority);
    }

    private void OnUpdateFootstepSound(Entity<FootstepSoundModifierComponent> ent, ref UpdateFootstepSoundEvent args)
    {
        args.SetSound(ent.Comp.Sound, ent.Comp.Priority);
    }

    #endregion

    #region Public API

    /// <summary>
    /// Sets the footstep sound for an entity.
    /// </summary>
    public void SetSound(Entity<FootstepSoundModifierComponent?> ent, SoundSpecifier? sound)
    {
        if (!_modifierQuery.Resolve(ent, ref ent.Comp, false))
            return;

        if (ent.Comp.Sound == sound)
            return;

        ent.Comp.Sound = sound;
        Dirty(ent);
    }

    #endregion
}
