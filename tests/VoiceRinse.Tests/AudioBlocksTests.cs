using System.Runtime.InteropServices;

namespace VoiceRinse.Tests;

public class AudioBlocksTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(224000)]
    [InlineData(224001)]
    [InlineData(448100)]
    [InlineData(960033)]
    public void PreservesEverySampleAcrossBlockBoundaries(int count)
    {
        var samples = Enumerable.Range(0, count).Select(i => (float)i).ToArray();
        using var input = new MemoryStream(MemoryMarshal.AsBytes(samples.AsSpan()).ToArray());
        using var output = new MemoryStream();
        var progress = new List<int>();

        AudioBlocks.Process(input, output, Upsample, default, progress.Add);

        var result = MemoryMarshal.Cast<byte, float>(output.GetBuffer().AsSpan(0, (int)output.Length));
        Assert.Equal(count * 3, result.Length);
        Assert.Equal(100, progress[^1]);
        for (int i = 0; i < result.Length; i++)
            if (Math.Abs(result[i] - samples[i / 3]) > 0.1)
                Assert.Fail($"Discontinuity at sample {i}");
    }

    [Fact]
    public void CrossfadesOnlyTheOverlappingSamples()
    {
        using var input = new MemoryStream(new byte[320000 * sizeof(float)]);
        using var output = new MemoryStream();
        int block = 0;

        AudioBlocks.Process(input, output, x => Enumerable.Repeat((float)block++, x.Length * 3).ToArray(), default);

        var result = MemoryMarshal.Cast<byte, float>(output.ToArray());
        int start = 14 * 48000;
        Assert.Equal(0f, result[start - 1]);
        Assert.InRange(result[start + 2400], 0.49f, 0.51f);
        Assert.Equal(1f, result[start + 4800]);
    }

    [Fact]
    public void RejectsInvalidModelOutput()
    {
        using var input = new MemoryStream(new byte[sizeof(float)]);
        Assert.Throws<InvalidDataException>(() => AudioBlocks.Process(input, Stream.Null, _ => [0, float.NaN, 0], default));
        Assert.Throws<InvalidDataException>(() => AudioBlocks.Process(input, Stream.Null, _ => [0], default));
    }

    [Fact]
    public void StopsBeforeNextInferenceWhenCancelled()
    {
        using var input = new MemoryStream(new byte[320000 * sizeof(float)]);
        using var token = new CancellationTokenSource();
        using var output = new MemoryStream();
        void Cancel(int _) => token.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            AudioBlocks.Process(input, output, Upsample, token.Token, Cancel));
        Assert.Equal(14 * 48000 * sizeof(float), output.Length);
    }

    private static float[] Upsample(float[] x)
    {
        var result = new float[x.Length * 3];
        for (int i = 0; i < x.Length; i++)
            result.AsSpan(3 * i, 3).Fill(x[i]);
        return result;
    }
}
