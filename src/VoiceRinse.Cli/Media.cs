using System.Globalization;
using System.Text.Json;

namespace VoiceRinse.Cli;

internal static class Media
{
    private sealed record Track(int Index, string Codec, double Start, double? Duration);

    private sealed record Tracks(Track Audio, Track? Video)
    {
        public double Origin => Math.Min(Audio.Start, Video?.Start ?? Audio.Start);
        public double AudioDelay => Audio.Start - Origin;
    }

    public static async Task<string> PreviewAsync(string source, string directory, CancellationToken token)
    {
        var clip = Path.Combine(directory, "preview.mkv");
        var tracks = await ProbeAsync(source, token);
        var args = new List<string> { "-nostdin", "-v", "error", "-n", "-xerror", "-i", Path.GetFullPath(source), "-t", "30" };
        if (tracks.Video is not null)
            args.AddRange(["-map", $"0:{tracks.Video.Index}"]);
        args.AddRange(["-map", $"0:{tracks.Audio.Index}", "-c", "copy", clip]);
        await Command.RunAsync("ffmpeg", args, token);
        return clip;
    }

    public static async Task<bool> ExtractAsync(string source, string pcmPath, int sampleRate, CancellationToken token)
    {
        var tracks = await ProbeAsync(source, token);
        await Command.RunAsync("ffmpeg",
        [
            "-nostdin", "-v", "error", "-n", "-xerror", "-i", Path.GetFullPath(source),
            "-map", $"0:{tracks.Audio.Index}", "-ac", "1", "-ar", sampleRate.ToString(CultureInfo.InvariantCulture),
            "-f", "f32le", Path.GetFullPath(pcmPath)
        ], token);
        CheckAudioLength(pcmPath, sampleRate, tracks.Audio.Duration);
        return tracks.Video != null;
    }

    public static async Task ExportAsync(string source, string restoredPcm, string output, bool hasVideo,
        int sampleRate, CancellationToken token)
    {
        var input = await ProbeAsync(source, token);
        if (hasVideo != (input.Video != null))
            throw new InvalidDataException("The source tracks changed during restoration.");

        var duration = CheckAudioLength(restoredPcm, sampleRate, input.Audio.Duration);
        var args = new List<string> { "-nostdin", "-v", "error", "-n", "-xerror" };
        if (hasVideo)
        {
            args.AddRange(["-copyts", "-itsoffset", (-input.Origin).ToString("F6", CultureInfo.InvariantCulture),
                "-i", Path.GetFullPath(source)]);
        }

        args.AddRange(["-f", "f32le", "-ar", sampleRate.ToString(CultureInfo.InvariantCulture), "-ac", "1",
            "-i", Path.GetFullPath(restoredPcm)]);
        var delay = input.AudioDelay.ToString("F6", CultureInfo.InvariantCulture);
        args.AddRange(["-af", "loudnorm=I=-18:TP=-2:LRA=11,aresample=48000," +
            $"alimiter=limit=0.79:level=0:latency=1,asetpts=N/SR/TB+{delay}/TB"]);
        if (input.Video != null)
        {
            args.AddRange(["-map", $"0:{input.Video.Index}", "-map", "1:a:0", "-c:v", "copy",
                "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart", "-f", "mp4"]);
        }
        else
        {
            args.AddRange(["-c:a", "pcm_s24le", "-f", "wav"]);
        }

        args.Add(Path.GetFullPath(output));
        await Command.RunAsync("ffmpeg", args, token);
        var result = await ProbeAsync(output, token);
        ValidateOutput(input, result, duration);
    }

    private static void ValidateOutput(Tracks input, Tracks result, double duration)
    {
        var expectedCodec = input.Video == null ? "pcm_s24le" : "aac";
        if (result.Audio.Duration == null || Math.Abs(result.Audio.Duration.Value - duration) > 0.05 ||
            result.Audio.Codec != expectedCodec || result.Video?.Codec != input.Video?.Codec)
        {
            throw new InvalidDataException("The exported tracks differ from the original recording.");
        }

        if (input.Video is { } original && result.Video is { } video &&
            (Math.Abs((video.Start - result.Audio.Start) - (original.Start - input.Audio.Start)) > 0.05 ||
             original.Duration is not null && Math.Abs(video.Duration.GetValueOrDefault() - original.Duration.Value) > 0.05))
        {
            throw new InvalidDataException("The exported video has a different duration or is out of sync.");
        }
    }

    private static double CheckAudioLength(string pcm, int sampleRate, double? expected)
    {
        var bytes = new FileInfo(pcm).Length;
        var seconds = (double)bytes / (sampleRate * sizeof(float));
        if (bytes == 0 || bytes % sizeof(float) != 0 ||
            expected is > 0 && Math.Abs(seconds - expected.Value) > 0.15)
        {
            throw new InvalidDataException("The audio duration differs from the original.");
        }
        return seconds;
    }

    private static async Task<Tracks> ProbeAsync(string file, CancellationToken token)
    {
        var json = await Command.RunAsync("ffprobe",
        [
            "-v", "error", "-show_entries",
            "stream=index,codec_type,codec_name,start_time,duration:stream_disposition=attached_pic",
            "-of", "json", Path.GetFullPath(file)
        ], token);
        using var data = JsonDocument.Parse(json);
        Track? audio = null, video = null;
        foreach (var stream in data.RootElement.GetProperty("streams").EnumerateArray())
        {
            switch (stream.TryGetProperty("codec_type", out var type) ? type.GetString() : null)
            {
                case "audio":
                    audio ??= ReadTrack(stream);
                    break;
                case "video" when stream.GetProperty("disposition").GetProperty("attached_pic").GetInt32() == 0:
                    video ??= ReadTrack(stream);
                    break;
            }
        }
        return new Tracks(audio ?? throw new InvalidDataException("The file has no audio track."), video);
    }

    private static Track ReadTrack(JsonElement stream) =>
        new(stream.GetProperty("index").GetInt32(), stream.GetProperty("codec_name").GetString()!,
            Seconds(stream, "start_time") ?? 0, Seconds(stream, "duration"));

    private static double? Seconds(JsonElement stream, string field) =>
        stream.TryGetProperty(field, out var value) &&
        double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            ? seconds : null;
}
