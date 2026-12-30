using System.Runtime.InteropServices;

namespace VoiceRinse.Audio;

internal readonly record struct AudioWindow(long Start, int Size, int Advance);

internal sealed class AudioBlocks(int scale, int fade, Func<long, long, AudioWindow> windowAt,
    Func<int, int, float> fadeWeight)
{
    public static void ValidateInput(Stream input)
    {
        if (input.Length == 0 || input.Length % sizeof(float) != 0)
            throw new InvalidDataException("The input audio is empty or incomplete.");
    }

    public void Process(Stream input, Stream output, Func<float[], float[]> restore,
        CancellationToken token, Action<int>? progress = null)
    {
        ValidateInput(input);

        var count = input.Length / sizeof(float);
        float[] previous = [];
        long position = 0;
        while (position < count)
        {
            token.ThrowIfCancellationRequested();
            var window = windowAt(position, count);
            var samples = new float[window.Size];
            input.Position = window.Start * sizeof(float);
            input.ReadExactly(MemoryMarshal.AsBytes(samples.AsSpan()));
            var restored = restore(samples);
            if (restored.Length != samples.Length * scale || Array.Exists(restored, x => !float.IsFinite(x)))
                throw new InvalidDataException("The model returned an invalid audio block.");

            var offset = (int)(position - window.Start) * scale;
            var length = window.Advance * scale;
            var current = restored.AsSpan(offset, length);
            for (int i = 0; i < previous.Length; i++)
            {
                var weight = fadeWeight(i, previous.Length);
                current[i] = previous[i] * (1 - weight) + current[i] * weight;
            }
            var tail = restored.AsSpan(offset + length);
            previous = tail[..Math.Min(tail.Length, fade)].ToArray();
            output.Write(MemoryMarshal.AsBytes(current));
            position += window.Advance;
            progress?.Invoke((int)(100 * position / count));
        }
    }
}
