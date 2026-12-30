namespace VoiceRinse.Tests;

public sealed class ModelTests
{
    [Fact]
    public void DefaultsToSidonAndSeparatesModelCaches()
    {
        var original = Options.Parse(["lesson.wav"]).Audio;
        var alternative = Options.Parse(["lesson.wav", "--model", "VoiceFixer"]).Audio;

        Assert.Same(Sidon.Model, original.Model);
        Assert.Same(VoiceFixer.Model, alternative.Model);
        Assert.Equal("sidon-v0.1", Path.GetFileName(original.ModelDirectory));
        Assert.NotEqual(original.ModelDirectory, alternative.ModelDirectory);
        Assert.Equal(VoiceFixer.Model.CacheFolder, Path.GetFileName(alternative.ModelDirectory));
        Assert.Equal((16000, 48000), (original.InputRate, original.OutputRate));
        Assert.Equal((44100, 44100), (alternative.InputRate, alternative.OutputRate));
    }

    [Fact]
    public void KeepsPreviousVideoNamesAndSeparatesResultsByModel()
    {
        var local = new Video("", "lesson.wav", 1);
        var remote = new Video("demo_videoA", "Lesson", 2);

        Assert.Equal("lesson.sidon", Batch.FileStem(local, Sidon.Model.Id));
        Assert.Equal("lesson.voicefixer", Batch.FileStem(local, VoiceFixer.Model.Id));
        Assert.Equal("002 - Lesson [demo_videoA]", Batch.FileStem(remote, Sidon.Model.Id));
        Assert.Equal("002 - Lesson [demo_videoA].voicefixer", Batch.FileStem(remote, VoiceFixer.Model.Id));
    }

    [Fact]
    public async Task RunsAndResumesAnIndependentModelWithItsOwnSampleRate()
    {
        var folder = Directory.CreateTempSubdirectory("voicerinse-model-");
        try
        {
            var input = Path.Combine(folder.FullName, "lesson.wav");
            var previous = Path.Combine(folder.FullName, "lesson.sidon.wav");
            var output = Path.Combine(folder.FullName, "lesson.test.wav");
            var cache = Path.Combine(folder.FullName, "weights");
            await Command.RunAsync("ffmpeg", ["-v", "error", "-f", "lavfi", "-i", "sine=d=1:r=48000", input], default);
            await File.WriteAllTextAsync(previous, "keep");
            int opened = 0;
            var model = new RestorationModel("Test", "test", new Uri("https://example.org/"), 24000, 24000,
                [], (path, threads) =>
                {
                    opened++;
                    Assert.Equal(cache, path);
                    Assert.Equal(2, threads);
                    return new Passthrough();
                });
            var parsed = Options.Parse([input, "--models", cache, "--threads", "2", "-o", folder.FullName]);
            var options = parsed with { Audio = parsed.Audio with { Model = model } };

            Assert.Equal(0, await Batch.RunAsync(options, default));
            Assert.Equal(0, await Batch.RunAsync(options, default));

            Assert.Equal(1, opened);
            Assert.Equal("keep", await File.ReadAllTextAsync(previous));
            var info = await Command.RunAsync("ffprobe",
                ["-v", "error", "-show_entries", "stream=sample_rate,channels,duration", "-of", "csv=p=0", output], default);
            Assert.Equal("48000,1,1.000000", info.Trim());
            Assert.Empty(folder.GetFiles("*.part"));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private sealed class Passthrough : IRestorer
    {
        public void Restore(Stream input, Stream output, Action<int> progress, CancellationToken token)
        {
            Assert.Equal(24000 * sizeof(float), input.Length);
            input.CopyTo(output);
            progress(100);
        }

        public void Dispose() { }
    }
}
