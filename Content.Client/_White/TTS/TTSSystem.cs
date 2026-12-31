using System.IO;
using Content.Shared._White.Bark;
using Content.Shared._White.CCVar;
using Content.Shared.Chat;
using Content.Shared._White.TTS;
using Robust.Client.Audio;
using Robust.Client.ResourceManagement;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Utility;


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
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _cfg.UnsubValueChanged(WhiteCVars.TTSVolume, OnTtsVolumeChanged);
        _cfg.UnsubValueChanged(WhiteCVars.VoiceType, OnVoiceTypeChanged);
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

        var data = ev.IsRadio ? TTSRadioFilter.Apply(ev.Data) : ev.Data;

        using var memoryStream = new MemoryStream(data);
        var audioResource = _audioManager.LoadAudio(memoryStream);

        var audioParams = AudioParams.Default
            .WithVolume(AdjustVolume(ev.IsWhisper, ev.IsRadio))
            .WithMaxDistance(AdjustDistance(ev.IsWhisper));

        if (ev.SourceUid != null)
        {
            var sourceUid = GetEntity(ev.SourceUid.Value);
            if(sourceUid.IsValid())
            {
                if (ev.IsRadio)
                    _audio.PlayEntity(_radioAmbient, sourceUid, null, audioParams);
                _audio.PlayEntity(audioResource, sourceUid, null, audioParams);
            }
        }
        else
        {
            if (ev.IsRadio)
                _audio.PlayGlobal(_radioAmbient, null, audioParams);
            _audio.PlayGlobal(audioResource, null, audioParams);
        }
    }

    private float AdjustVolume(bool isWhisper, bool isRadio)
    {
        var volume = SharedAudioSystem.GainToVolume(_volume);

        if (isWhisper)
            volume -= SharedAudioSystem.GainToVolume(WhisperFade);

        if (isRadio)
            volume -= SharedAudioSystem.GainToVolume(RadioFade);

        return volume;
    }

    private float AdjustDistance(bool isWhisper)
    {
        return isWhisper ? SharedChatSystem.WhisperMuffledRange : SharedChatSystem.VoiceRange;
    }
}


public static class AudioManagerHelper
{
    // from: https://en.wikipedia.org/wiki/List_of_file_signatures
    private static readonly byte[] OggSignature = { (byte) 'O', (byte) 'g', (byte) 'g', (byte) 'S' };
    private static readonly byte[] RiffSignature = { (byte) 'R', (byte) 'I', (byte) 'F', (byte) 'F' };
    private const int WavSignatureStart = 8; // RIFF????WAVE
    private static readonly byte[] WavSignature = { (byte) 'W', (byte) 'A', (byte) 'V', (byte) 'E' };
    private const int MaxSignatureLength = 12; // RIFF????WAVE

    public static AudioStream LoadAudio(this IAudioManager audioManager, Stream fileStream)
    {
        var seekableStream = fileStream.CanSeek ? fileStream : fileStream.CopyToMemoryStream();
        byte[] signature = seekableStream.ReadExact(MaxSignatureLength);
        seekableStream.Seek(0, SeekOrigin.Begin);

        if (signature[..OggSignature.Length].SequenceEqual(OggSignature))
        {
            return audioManager.LoadAudioOggVorbis(seekableStream);
        }

        if (signature[..RiffSignature.Length].SequenceEqual(RiffSignature)
            && signature[WavSignatureStart..MaxSignatureLength].SequenceEqual(WavSignature))
        {
            return audioManager.LoadAudioWav(seekableStream);
        }

        throw new NotSupportedException("Unable to load audio files outside of ogg Vorbis or PCM wav");
    }

    internal static MemoryStream CopyToMemoryStream(this Stream stream)
    {
        var ms = new MemoryStream();
        stream.CopyTo(ms);
        ms.Seek(0, SeekOrigin.Begin);
        return ms;
    }
}
