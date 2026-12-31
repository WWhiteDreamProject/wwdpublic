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

        var rawText = _robustRandom.Pick(_prototypeManager.Index(SampleTextsPrototype));
        var txt = Loc.GetString(rawText);
        var cacheId = GetCacheId(protoVoice, $"{nameof(VoiceRequestType.Preview)}-{string.GetHashCode(txt)}");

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
}
