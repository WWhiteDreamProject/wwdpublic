using Content.Server._White.Hearing;
using Content.Server.Chat.Systems;
using Content.Server.Language;
using Content.Shared._White.CCVar;
using Content.Shared._White.TTS;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Language;
using Content.Shared.Language.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._White.TTS;

// ReSharper disable once InconsistentNaming
public sealed partial class TTSSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
    [Dependency] private readonly TTSManager _ttsManager = default!;
    [Dependency] private readonly SharedTransformSystem _xforms = default!;
    [Dependency] private readonly LanguageSystem _language = default!;

    private const int MaxMessageChars = 100 * 2; // same as SingleBubbleCharLimit * 2
    private bool _isEnabled;

    public override void Initialize()
    {
        _cfg.OnValueChanged(WhiteCVars.TTSEnabled, v => _isEnabled = v, true);

        SubscribeLocalEvent<TTSComponent, EntitySpokeEvent>(OnEntitySpoke);

        SubscribeLocalEvent<TransformSpeechEvent>(OnTransformSpeech);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _ttsManager.ResetCache());

        SubscribeNetworkEvent<RequestPreviewTTSEvent>(OnRequestPreviewTTS);
    }

    private void OnEntitySpoke(EntityUid uid, TTSComponent component, EntitySpokeEvent args)
    {
        if (!args.Language.SpeechOverride.RequireSpeech) // e.g. Sign language
            return;

        RequireSpeakTTS(uid, args.Message, args.Language, args.IsWhisper ? TTSSendFlags.Whisper : TTSSendFlags.Default);
    }

    public void RequireSpeakTTS(
        EntityUid entity,
        Entity<TTSComponent?> speaker,
        string message,
        LanguagePrototype language,
        TTSSendFlags flags,
        Filter? filter = null
    )
    {
        if(!Resolve(speaker, ref speaker.Comp))
            return;

        var voiceId = speaker.Comp.VoicePrototypeId;
        var voiceEv = new TransformSpeakerVoiceEvent(speaker, voiceId);
        RaiseLocalEvent(speaker, voiceEv);
        voiceId = voiceEv.VoiceId;

        RequireSpeakTTS(entity, voiceId, message, language, flags, filter);
    }

    public void RequireSpeakTTS(
        Entity<TTSComponent?> entity,
        string message,
        LanguagePrototype language,
        TTSSendFlags flags,
        Filter? filter = null
    )
    {
        if(!Resolve(entity, ref entity.Comp))
            return;

        var voiceId = entity.Comp.VoicePrototypeId;
        var voiceEv = new TransformSpeakerVoiceEvent(entity, voiceId);
        RaiseLocalEvent(entity, voiceEv);
        voiceId = voiceEv.VoiceId;

        RequireSpeakTTS(entity, voiceId, message, language, flags, filter);
    }

    public void RequireSpeakTTS(
        EntityUid uid,
        ProtoId<TTSVoicePrototype> voiceId,
        string message,
        LanguagePrototype language,
        TTSSendFlags flags,
        Filter? filter = null
    )
    {
        if (!_prototypeManager.TryIndex(voiceId, out var protoVoice))
            return;

        RequireSpeakTTS(uid, protoVoice.Speaker, message, language, flags, filter);
    }

    public async void RequireSpeakTTS(EntityUid uid, string speaker, string message, LanguagePrototype language, TTSSendFlags flags, Filter? filter = null)
    {
        if (!_isEnabled || message.Length > MaxMessageChars)
            return;

        var normal = await GenerateTTS(message, speaker, flags.HasFlag(TTSSendFlags.Whisper));
        if (normal is null)
            return;

        var obfuscated = await GenerateTTS(_language.ObfuscateSpeech(message, language), speaker, flags.HasFlag(TTSSendFlags.Whisper));
        if (obfuscated is null)
            return;

        filter ??= Filter.Pvs(uid);

        var xformQuery = GetEntityQuery<TransformComponent>();
        var sourcePos = _xforms.GetWorldPosition(xformQuery.GetComponent(uid), xformQuery);
        var normalListeners = Filter.Empty();
        var obfuscatedListeners = Filter.Empty();
        foreach (var session in filter.Recipients)
        {
            if (!session.AttachedEntity.HasValue)
                continue;

            if (HasComp<DeafComponent>(session.AttachedEntity.Value))
                continue;

            if (flags.HasFlag(TTSSendFlags.Whisper))
            {
                var xform = xformQuery.GetComponent(session.AttachedEntity.Value);
                var distance = (sourcePos - _xforms.GetWorldPosition(xform, xformQuery)).Length();
                if (distance > ChatSystem.WhisperMuffledRange)
                    continue;


                if (TryComp(session.AttachedEntity.Value, out LanguageSpeakerComponent? lang) &&
                    _language.CanUnderstand(new(session.AttachedEntity.Value, lang), language.ID) &&
                    distance <= ChatSystem.WhisperClearRange)
                    normalListeners.AddPlayer(session);
                else
                    obfuscatedListeners.AddPlayer(session);
            }
            else
            {
                if (TryComp(session.AttachedEntity.Value, out LanguageSpeakerComponent? lang) &&
                    _language.CanUnderstand(new(session.AttachedEntity.Value, lang), language.ID))
                    normalListeners.AddPlayer(session);
                else
                    obfuscatedListeners.AddPlayer(session);
            }
        }

        RaiseNetworkEvent(new PlayTTSEvent(normal, GetNetEntity(uid), flags), normalListeners);
        RaiseNetworkEvent(new PlayTTSEvent(obfuscated, GetNetEntity(uid), flags), obfuscatedListeners, false);
    }
}

public sealed class TransformSpeakerVoiceEvent(EntityUid sender, string voiceId) : EntityEventArgs, IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;
    public EntityUid Sender = sender;
    public string VoiceId = voiceId;
}
