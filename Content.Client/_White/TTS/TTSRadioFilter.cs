using System.IO;

namespace Content.Client._White.TTS;

/// <summary>
/// Applies a "radio" effect to TTS audio entirely on the client, without touching the engine.
/// The effect is a band-pass filter (cuts lows and highs, leaving a muffled, band-limited voice),
/// sample-rate reduction, bit-crushing distortion, and a layer of static noise.
/// </summary>
// ReSharper disable once InconsistentNaming
internal static class TTSRadioFilter
{
    /// <summary>
    /// High-pass cutoff in Hz. Removes low-frequency "rumble" to give the thin radio/telephone character.
    /// </summary>
    private const float HighPassHz = 250f;

    /// <summary>
    /// Low-pass cutoff in Hz. Removes high-frequency "sparkle", muffling the voice.
    /// </summary>
    private const float LowPassHz = 2800f;

    /// <summary>
    /// Amplitude of the added static, as a fraction of full scale (0..1).
    /// </summary>
    private const float StaticAmount = 0.05f;

    /// <summary>
    /// Effective bit depth used for bit-crushing. Lower = more distorted / crunchy.
    /// </summary>
    private const int BitDepth = 5;

    /// <summary>
    /// Sample-rate reduction factor for the sample-and-hold stage. Higher = lower effective bitrate.
    /// </summary>
    private const int SampleHold = 2;

    /// <summary>
    /// Returns a copy of <paramref name="wav"/> with the radio effect applied.
    /// If the data is not a supported PCM WAV, it is returned unchanged.
    /// </summary>
    public static byte[] Apply(byte[] wav)
    {
        if (wav.Length < 44)
            return wav;

        var result = (byte[]) wav.Clone();
        using var reader = new BinaryReader(new MemoryStream(result));

        if (new string(reader.ReadChars(4)) != "RIFF")
            return wav;

        reader.ReadUInt32(); // RIFF chunk size
        if (new string(reader.ReadChars(4)) != "WAVE")
            return wav;

        var channels = 0;
        var sampleRate = 0;
        var bitsPerSample = 0;
        var dataOffset = -1;
        var dataLength = 0;

        while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
        {
            var id = new string(reader.ReadChars(4));
            var size = reader.ReadInt32();

            if (id == "fmt ")
            {
                reader.ReadInt16(); // audio format (assume PCM)
                channels = reader.ReadInt16();
                sampleRate = reader.ReadInt32();
                reader.ReadInt32(); // byte rate
                reader.ReadInt16(); // block align
                bitsPerSample = reader.ReadInt16();

                // Skip any extra bytes beyond the standard 16-byte fmt chunk.
                var remaining = size - 16;
                if (remaining > 0)
                    reader.BaseStream.Position += remaining;
            }
            else if (id == "data")
            {
                dataOffset = (int) reader.BaseStream.Position;
                dataLength = size;
                break;
            }
            else
            {
                // Skip unknown chunks (LIST, JUNK, etc.).
                reader.BaseStream.Position += size;
            }
        }

        if (dataOffset < 0 || dataLength <= 0 || channels <= 0 || sampleRate <= 0 || bitsPerSample <= 0)
            return wav;

        Filter(result, dataOffset, dataLength, channels, sampleRate, bitsPerSample);
        return result;
    }

    private static void Filter(
        byte[] data,
        int offset,
        int length,
        int channels,
        int sampleRate,
        int bitsPerSample
        )
    {
        // One-pole filter coefficients.
        var hpAlpha = MathF.Exp(-2f * MathF.PI * HighPassHz / sampleRate);
        var lpAlpha = 1f - MathF.Exp(-2f * MathF.PI * LowPassHz / sampleRate);

        var random = new Random();
        var lpState = new float[channels];
        var hpState = new float[channels];
        var hpXPrev = new float[channels];
        var holdState = new float[channels];
        var holdCount = new int[channels];

        if (bitsPerSample == 16)
        {
            var sampleCount = length / 2;
            for (var i = 0; i < sampleCount; i++)
            {
                var ch = i % channels;
                var idx = offset + i * 2;

                var raw = (short) (data[idx] | (data[idx + 1] << 8));
                var x = raw / 32768f;

                var y = ProcessSample(ch, x, hpAlpha, lpAlpha, ref hpState, ref lpState, ref hpXPrev, random, ref holdState, ref holdCount);

                var outSample = (short) (Math.Clamp(y, -1f, 1f) * 32767f);
                data[idx] = (byte) (outSample & 0xFF);
                data[idx + 1] = (byte) ((outSample >> 8) & 0xFF);
            }
        }
        else if (bitsPerSample == 8)
        {
            for (var i = 0; i < length; i++)
            {
                var ch = i % channels;
                var idx = offset + i;

                var x = (data[idx] - 128) / 128f;
                var y = ProcessSample(ch, x, hpAlpha, lpAlpha, ref hpState, ref lpState, ref hpXPrev, random, ref holdState, ref holdCount);

                data[idx] = (byte) Math.Clamp((int) (Math.Clamp(y, -1f, 1f) * 128f + 128f), 0, 255);
            }
        }
        // Unsupported bit depths are left untouched.
    }

    private static float ProcessSample(
        int channel,
        float x,
        float hpAlpha,
        float lpAlpha,
        ref float[] hpState,
        ref float[] lpState,
        ref float[] hpXPrev,
        Random random,
        ref float[] holdState,
        ref int[] holdCount)
    {
        // High-pass (removes rumble).
        var hp = hpAlpha * (hpState[channel] + x - hpXPrev[channel]);
        hpState[channel] = hp;
        hpXPrev[channel] = x;

        // Low-pass (muffles the voice).
        var lp = lpState[channel] + lpAlpha * (hp - lpState[channel]);
        lpState[channel] = lp;

        // Sample-and-hold: lower the effective sample rate / bitrate.
        if (holdCount[channel] % SampleHold == 0)
            holdState[channel] = lp;
        holdCount[channel]++;
        var held = holdState[channel];

        // Bit-crush: quantize to a reduced bit depth for a crunchy, distorted character.
        var bitLevels = 1 << (BitDepth - 1);
        var crunched = MathF.Round(held * bitLevels) / bitLevels;

        // Add static.
        var staticNoise = (float) (random.NextDouble() * 2.0 - 1.0) * StaticAmount;

        return crunched + staticNoise;
    }
}
