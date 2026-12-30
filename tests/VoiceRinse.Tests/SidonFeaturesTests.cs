namespace VoiceRinse.Tests;

public sealed class SidonFeaturesTests
{
    [Fact]
    public void MatchesSidonReferenceAcrossBandsAndFrameBoundaries()
    {
        var samples = Enumerable.Range(0, 16080)
            .Select(i => (i * 73 % 257 - 128) / 128f)
            .ToArray();

        var features = SidonFeatures.Extract(samples);

        Assert.Equal(126 * 160, features.Length);
        Assert.Equal(1.1211902f, features[0], 5);
        Assert.Equal(1.1909174f, features[32], 5);
        Assert.Equal(1.2324033f, features[79], 5);
        Assert.Equal(1.1535954f, features[80], 5);
        Assert.Equal(1.2050422f, features[159], 5);
        Assert.Equal(1.2415149f, features[160], 5);
        Assert.Equal(1.2201288f, features[3320], 5);
        Assert.Equal(1.4171624f, features[8008], 5);
        Assert.Equal(-0.82536227f, features[20000], 5);
        Assert.All(features[^80..], value => Assert.Equal(1f, value));
    }

    [Fact]
    public void ScalingTheInputDoesNotChangeNormalizedFeatures()
    {
        float[] samples = [0.75f, -0.5f, 0.125f, 0, -1f, 0.5f];
        var quieter = samples.Select(value => value / 8).ToArray();

        Assert.Equal(SidonFeatures.Extract(samples), SidonFeatures.Extract(quieter));
    }

    [Fact]
    public void SilentFramesRemainFiniteAndCentered()
    {
        var features = SidonFeatures.Extract(new float[16000]);

        Assert.Equal(125 * 160, features.Length);
        Assert.All(features, value => Assert.InRange(value, -1e-6f, 1e-6f));
    }
}
