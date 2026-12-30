using System.Globalization;

namespace VoiceRinse.Tests;

public sealed class MediaTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("voicerinse-media-");
    private string FilePath(string name) => Path.Combine(_directory.FullName, name);

    public void Dispose() => _directory.Delete(recursive: true);

    [Theory]
    [InlineData("0", "0.4")]
    [InlineData("0.4", "0")]
    public async Task CopiesVideoAndKeepsRelativeAudioTiming(string videoStart, string audioStart)
    {
        var source = FilePath("café interview.mp4");
        var pcm = FilePath("input.pcm");
        var output = FilePath("output.mp4");
        await FfmpegAsync("-itsoffset", videoStart, "-f", "lavfi", "-i", "color=s=96x64:d=2:r=25",
            "-itsoffset", audioStart, "-f", "lavfi", "-i", "sine=d=2:r=48000", "-c:v", "mpeg4",
            "-fps_mode", "passthrough", "-c:a", "aac", source);

        Assert.True(await Media.ExtractAsync(source, pcm, 16000, default));
        await ExportWithResamplingAsync(source, pcm, output, true);

        Assert.Equal(await VideoHashAsync(source), await VideoHashAsync(output));
        var before = await AudioOffsetAsync(source);
        var after = await AudioOffsetAsync(output);
        Assert.True(Math.Abs(before) > 0.3);
        Assert.InRange(Math.Abs(after - before), 0, 0.025);
    }

    [Fact]
    public async Task ConvertsStereoToMonoAndExportsWav()
    {
        var source = FilePath("stereo.wav");
        var pcm = FilePath("input.pcm");
        var output = FilePath("output.wav");
        await FfmpegAsync("-f", "lavfi", "-i", "sine=d=1:r=44100", "-ac", "2", source);

        Assert.False(await Media.ExtractAsync(source, pcm, 16000, default));
        Assert.Equal(16000 * sizeof(float), new FileInfo(pcm).Length);
        await ExportWithResamplingAsync(source, pcm, output, false);

        var info = await Command.RunAsync("ffprobe",
            ["-v", "error", "-show_entries", "stream=codec_name,sample_rate,channels,duration",
                "-of", "csv=p=0", output], default);
        Assert.Equal("pcm_s24le,48000,1,1.000000", info.Trim());
    }

    [Fact]
    public async Task IgnoresEmbeddedCoverArt()
    {
        var source = FilePath("with-cover.m4a");
        await FfmpegAsync("-f", "lavfi", "-i", "sine=d=1", "-f", "lavfi", "-i", "color=s=96x64:d=0.04",
            "-c:a", "aac", "-c:v", "mjpeg", "-disposition:v", "attached_pic", source);

        Assert.False(await Media.ExtractAsync(source, FilePath("input.pcm"), 16000, default));
    }

    [Fact]
    public async Task RejectsTruncatedRestorationBeforeWritingOutput()
    {
        var source = FilePath("input.wav");
        var pcm = FilePath("short.pcm");
        var output = FilePath("output.wav");
        await FfmpegAsync("-f", "lavfi", "-i", "sine=d=2", source);
        await File.WriteAllBytesAsync(pcm, new byte[48000 * sizeof(float)]);

        await Assert.ThrowsAsync<InvalidDataException>(() => Media.ExportAsync(source, pcm, output, false, 48000, default));

        Assert.False(File.Exists(output));
    }

    [Fact]
    public async Task RejectsSilentVideoWithoutAnAudioStream()
    {
        var source = FilePath("no-audio.mp4");
        await FfmpegAsync("-f", "lavfi", "-i", "color=s=96x64:d=1", "-c:v", "mpeg4", source);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Media.ExtractAsync(source, FilePath("input.pcm"), 16000, default));
    }

    [Fact]
    public async Task KeepsFractionalSecondsAfterLoudnessNormalization()
    {
        var source = FilePath("lesson.mkv");
        var pcm = FilePath("input.pcm");
        var output = FilePath("output.mp4");
        await FfmpegAsync("-f", "lavfi", "-i", "color=s=64x48:r=10:d=30", "-f", "lavfi",
            "-i", "sine=d=30.0135:r=48000", "-c:v", "mpeg4", "-c:a", "pcm_s16le", source);
        Assert.True(await Media.ExtractAsync(source, pcm, 16000, default));
        await ExportWithResamplingAsync(source, pcm, output, true);
        var seconds = await Command.RunAsync("ffprobe", ["-v", "error", "-select_streams", "a:0",
            "-show_entries", "stream=duration", "-of", "csv=p=0", output], default);
        Assert.InRange(double.Parse(seconds, CultureInfo.InvariantCulture), 30.0, 30.04);
    }

    private async Task ExportWithResamplingAsync(string source, string pcm, string output, bool hasVideo)
    {
        var restored = FilePath("restored.pcm");
        await FfmpegAsync("-f", "f32le", "-ar", "16000", "-ac", "1", "-i", pcm,
            "-ar", "48000", "-f", "f32le", restored);
        await Media.ExportAsync(source, restored, output, hasVideo, 48000, default);
    }

    private static Task<string> FfmpegAsync(params string[] args) =>
        Command.RunAsync("ffmpeg", ["-v", "error", "-nostdin", .. args], default);

    private static Task<string> VideoHashAsync(string path) =>
        FfmpegAsync("-i", path, "-map", "0:v:0", "-c:v", "copy", "-f", "hash", "-");

    private static async Task<double> AudioOffsetAsync(string path)
    {
        var result = await Command.RunAsync("ffprobe",
            ["-v", "error", "-show_entries", "stream=start_time", "-of", "csv=p=0", path], default);
        var starts = result.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return double.Parse(starts[1], CultureInfo.InvariantCulture) - double.Parse(starts[0], CultureInfo.InvariantCulture);
    }
}
