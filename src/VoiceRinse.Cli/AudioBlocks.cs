using System.Runtime.InteropServices;

namespace VoiceRinse.Cli;

internal static class AudioBlocks
{
    private const int Context = 16000;
    private const int Step = 14 * Context;
    private const int Fade = 48000 / 10;

    public static void Process(Stream input, Stream output, Func<float[], float[]> restore,
        CancellationToken token, Action<int>? progress = null)
    {
        if (input.Length == 0 || input.Length % sizeof(float) != 0)
            throw new InvalidDataException("The input audio is empty or incomplete.");

        var count = input.Length / sizeof(float);
        float[] previous = [];
        for (long start = 0; start < count; start += Step)
        {
            token.ThrowIfCancellationRequested();
            var left = Math.Max(0, start - Context);
            var right = Math.Min(count, start + Step + Context);
            var samples = new float[right - left];
            input.Position = left * sizeof(float);
            input.ReadExactly(MemoryMarshal.AsBytes(samples.AsSpan()));
            var restored = restore(samples);
            if (restored.Length != samples.Length * 3 || Array.Exists(restored, x => !float.IsFinite(x)))
                throw new InvalidDataException("Sidon returned an invalid audio block.");

            var offset = (int)(start - left) * 3;
            var length = (int)Math.Min(Step, count - start) * 3;
            var current = restored.AsSpan(offset, length);
            for (int i = 0; i < previous.Length; i++)
            {
                var weight = (i + 1f) / (previous.Length + 1f);
                current[i] = previous[i] * (1 - weight) + current[i] * weight;
            }
            var tail = restored.AsSpan(offset + length);
            previous = tail[..Math.Min(tail.Length, Fade)].ToArray();
            output.Write(MemoryMarshal.AsBytes(current));
            progress?.Invoke((int)(100 * Math.Min(start + Step, count) / count));
        }
    }
}
