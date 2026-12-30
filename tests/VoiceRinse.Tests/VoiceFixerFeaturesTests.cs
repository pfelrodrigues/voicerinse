using System.Buffers.Binary;
using System.Text;

namespace VoiceRinse.Tests;

public sealed class VoiceFixerFeaturesTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void MatchesReferenceAtReflectedEdgesOfFullWindow()
    {
        File.WriteAllBytes(_path, FilterBank());
        var features = new VoiceFixerFeatures(_path).Extract(Signal(501 * 441));

        Assert.Equal(501 * 128, features.Length);
        Assert.Equal(3.039712f, features[0], 5);
        Assert.Equal(1.9482317f, features[1], 5);
        Assert.Equal(0.4294179f, features[127], 5);
        Assert.Equal(2.5382152f, features[128 + 1], 5);
        Assert.Equal(1.7457047f, features[499 * 128 + 1], 5);
        Assert.Equal(1.1298223f, features[^128], 5);
        Assert.Equal(0.83439344f, features[^1], 5);
    }

    [Fact]
    public void PadsShortAudioBeforeCenteringAndFloorsSilentFrames()
    {
        File.WriteAllBytes(_path, FilterBank());
        var features = new VoiceFixerFeatures(_path).Extract(Signal(16080));

        Assert.Equal(501 * 128, features.Length);
        Assert.Equal(2.3160384f, features[36 * 128 + 1], 5);
        Assert.Equal(0.25674617f, features[38 * 128 + 1], 5);
        Assert.Equal(1e-4f, features[39 * 128]);
        Assert.Equal(0f, features[39 * 128 + 2]);
        Assert.Equal(5e-5f, features[^1]);
    }

    [Fact]
    public void RejectsInvalidSamples()
    {
        File.WriteAllBytes(_path, FilterBank());
        var encoder = new VoiceFixerFeatures(_path);

        Assert.Throws<InvalidDataException>(() => encoder.Extract([]));
        Assert.Throws<InvalidDataException>(() => encoder.Extract([float.NaN]));
        Assert.Throws<InvalidDataException>(() => encoder.Extract(new float[501 * 441 + 1]));
    }

    [Fact]
    public void RejectsMalformedOrIncompleteFilterBanks()
    {
        var data = FilterBank();
        File.WriteAllBytes(_path, data.AsSpan(0, data.Length - 1));
        Assert.Throws<InvalidDataException>(() => new VoiceFixerFeatures(_path));

        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(128), float.NaN);
        File.WriteAllBytes(_path, data);
        Assert.Throws<InvalidDataException>(() => new VoiceFixerFeatures(_path));

        File.WriteAllBytes(_path, [0, 1]);
        Assert.Throws<InvalidDataException>(() => new VoiceFixerFeatures(_path));
    }

    private static float[] Signal(int length) =>
        Enumerable.Range(0, length).Select(i => (i * 73 % 257 - 128) / 128f).ToArray();

    private static byte[] FilterBank()
    {
        var data = new byte[128 + 1025 * 128 * sizeof(float)];
        data[0] = 0x93;
        "NUMPY"u8.CopyTo(data.AsSpan(1));
        data[6] = 1;
        data[8] = 118;
        const string header = "{'descr': '<f4', 'fortran_order': False, 'shape': (1025, 128), }";
        Encoding.ASCII.GetBytes(header.PadRight(117) + "\n", data.AsSpan(10));

        void Set(int bin, int band, float weight) =>
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(128 + (bin * 128 + band) * sizeof(float)), weight);

        Set(0, 0, 1);
        Set(7, 1, 0.75f);
        Set(91, 1, 0.25f);
        Set(1024, 127, 0.5f);
        return data;
    }
}
