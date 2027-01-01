using System.IO;
using Content.Shared._White.Bark;
using Content.Shared._White.CCVar;
using Content.Shared.Chat;
using Content.Shared._White.TTS;
using Robust.Client.Audio;
using Robust.Client.ResourceManagement;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;


namespace Content.Client._White.TTS;

/// <summary>
/// Plays TTS audio in world
/// </summary>
// ReSharper disable once InconsistentNaming
public sealed class TTSSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly IAudioManager _audioManager = default!;
    [Dependency] private readonly IResourceCache _resourceCache = default!;

    private ISawmill _sawmill = default!;

    /// <summary>
    /// Reducing the volume of the TTS when whispering. Will be converted to logarithm.
    /// </summary>
    private const float WhisperFade = 4f;

    /// <summary>
    /// Reducing the volume of the TTS when it comes through a radio. Will be converted to logarithm.
    /// </summary>
    private const float RadioFade = 4f;

    private float _volume = 0.0f;

    private bool _clientSideEnabled;
    private AudioResource _radioAmbient = default!;

    public override void Initialize()
    {
        _radioAmbient = _resourceCache.GetResource<AudioResource>("/Audio/_White/TTS/radio.wav");
        _sawmill = Logger.GetSawmill("tts");
        _cfg.OnValueChanged(WhiteCVars.TTSVolume, OnTtsVolumeChanged, true);
        _cfg.OnValueChanged(WhiteCVars.VoiceType, OnVoiceTypeChanged, true);

        SubscribeNetworkEvent<PlayTTSEvent>(OnPlayTTS);
        SubscribeLocalEvent<TtsAudioStreamComponent, ComponentShutdown>(OnTtsAudioShutdown);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _cfg.UnsubValueChanged(WhiteCVars.TTSVolume, OnTtsVolumeChanged);
        _cfg.UnsubValueChanged(WhiteCVars.VoiceType, OnVoiceTypeChanged);
    }

    private void OnTtsAudioShutdown(EntityUid uid, TtsAudioStreamComponent component, ComponentShutdown args)
    {
        component.Stream.Dispose();
    }

    public void RequestGlobalTTS(string voiceId)
    {
        RaiseNetworkEvent(new RequestPreviewTTSEvent(voiceId));
    }

    private void OnTtsVolumeChanged(float volume)
    {
        _volume = volume;
    }

    private void OnVoiceTypeChanged(CharacterVoiceType voiceType)
    {
        _clientSideEnabled = voiceType == CharacterVoiceType.TTS;
    }

    private void OnPlayTTS(PlayTTSEvent ev)
    {
        if(!_clientSideEnabled)
            return;

        _sawmill.Verbose($"Play TTS audio {ev.Data.Length} bytes from {ev.SourceUid} entity");

        var isRadio = ev.TTSFlags.HasFlag(TTSSendFlags.Radio);
        var muteSelf = ev.TTSFlags.HasFlag(TTSSendFlags.SelfMute);

        var data = isRadio ? TTSRadioFilter.Apply(ev.Data) : ev.Data;

        using var memoryStream = new MemoryStream(data);
        var audioStream = _audioManager.LoadAudioWav(memoryStream);

        var audioParams = AudioParams.Default
            .WithVolume(AdjustVolume(ev.TTSFlags))
            .WithMaxDistance(AdjustDistance(ev.TTSFlags));

        (EntityUid Entity, AudioComponent Component)? playing = null;

        if (ev.SourceUid != null)
        {
            var sourceUid = GetEntity(ev.SourceUid.Value);
            if(sourceUid.IsValid())
            {
                if (isRadio)
                    _audio.PlayEntity(_radioAmbient, sourceUid, null, audioParams);
                if(!muteSelf)
                    playing = _audio.PlayEntity(audioStream, sourceUid, null, audioParams);
            }
        }
        else
        {
            if (isRadio)
                _audio.PlayGlobal(_radioAmbient, null, audioParams);
            if(!muteSelf)
                playing = _audio.PlayGlobal(audioStream, null, audioParams);
        }

        if (playing is { } audio)
            AddComp<TtsAudioStreamComponent>(audio.Entity).Stream = audioStream;
        else
            audioStream.Dispose();
    }

    private float AdjustVolume(TTSSendFlags flags)
    {
        var volume = SharedAudioSystem.GainToVolume(_volume);

        if (flags.HasFlag(TTSSendFlags.Whisper))
            volume -= SharedAudioSystem.GainToVolume(WhisperFade);

        if (flags.HasFlag(TTSSendFlags.Radio))
            volume -= SharedAudioSystem.GainToVolume(RadioFade);

        return volume;
    }

    private float AdjustDistance(TTSSendFlags flags) =>
        flags.HasFlag(TTSSendFlags.Whisper) ? SharedChatSystem.WhisperMuffledRange : SharedChatSystem.VoiceRange;
}
