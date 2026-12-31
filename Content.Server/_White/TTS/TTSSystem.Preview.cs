using System.Text;
using Content.Shared._White.TTS;
using Content.Shared.Dataset;
using Content.Shared.Prototypes;
using Content.Shared.Random.Helpers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._White.TTS;

// ReSharper disable once InconsistentNaming
public sealed partial class TTSSystem
{
    [Dependency] private readonly IRobustRandom _robustRandom = default!;

    [ViewVariables] public ProtoId<LocalizedDatasetPrototype> SampleTextsPrototype = "TtsTemplateMessages";

    private async void OnRequestPreviewTTS(RequestPreviewTTSEvent ev, EntitySessionEventArgs args)
    {
        if (!_isEnabled || !_prototypeManager.TryIndex<TTSVoicePrototype>(ev.VoiceId, out var protoVoice))
            return;

        var txt = _robustRandom.Pick(_prototypeManager.Index(SampleTextsPrototype));
        var cacheId = GetCacheId(protoVoice, $"{nameof(VoiceRequestType.Preview)}-{StableHash(txt)}");

        var cached = await GetFromCache(cacheId);
        if (cached != null)
        {
            RaiseNetworkEvent(new PlayTTSEvent(cached), args.SenderSession);
            return;
        }

        var soundData = await GenerateTTS(txt, protoVoice.Speaker);
        if (soundData is null)
            return;

        RaiseNetworkEvent(new PlayTTSEvent(soundData), Filter.SinglePlayer(args.SenderSession), false); // not record for replay

        await SaveVoiceCache(cacheId, soundData);
    }

    /// <summary>
    /// Stable, run-independent hash used for persistent cache file names. Unlike
    /// <see cref="string.GetHashCode"/>, it produces the same value across processes/restarts.
    /// </summary>
    private static string StableHash(string text)
    {
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
