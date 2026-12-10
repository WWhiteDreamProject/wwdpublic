using Content.Server._White.TTS;
using Content.Server.IdentityManagement;
using Content.Server.Inventory;
using Content.Shared.Chat;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement.Components;

namespace Content.Server._White.Modsuit;

public sealed class AnonymousIdentitySystem : EntitySystem
{
    [Dependency] private readonly IdentitySystem _identity = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<AnonymousIdentityComponent, ComponentStartup>(OnIdentityChanged);
        SubscribeLocalEvent<AnonymousIdentityComponent, ComponentShutdown>(OnIdentityChanged);
        SubscribeLocalEvent<AnonymousIdentityComponent, TransformSpeakerNameEvent>(OnSpeakerName, after: [typeof(ServerInventorySystem)]);
        SubscribeLocalEvent<AnonymousIdentityComponent, TransformSpeakerVoiceEvent>(OnSpeakerVoice);
    }

    private void OnIdentityChanged(EntityUid uid, AnonymousIdentityComponent component, EntityEventArgs args)
        => _identity.QueueIdentityUpdate(uid);

    private void OnSpeakerName(EntityUid uid, AnonymousIdentityComponent component, TransformSpeakerNameEvent args)
        => args.VoiceName = Loc.GetString("voice-mask-default-name-override");

    private void OnSpeakerVoice(EntityUid uid, AnonymousIdentityComponent component, TransformSpeakerVoiceEvent args)
        => args.VoiceId = SharedHumanoidAppearanceSystem.DefaultVoice;
}
