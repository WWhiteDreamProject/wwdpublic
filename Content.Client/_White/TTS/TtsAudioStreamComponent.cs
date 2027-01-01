using Robust.Client.Audio;

namespace Content.Client._White.TTS;

[RegisterComponent]
public sealed partial class TtsAudioStreamComponent : Component
{
    public AudioStream Stream = default!;
}
