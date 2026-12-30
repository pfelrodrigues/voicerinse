using System.Text.Json;
using System.Web;

namespace VoiceRinse.Cli;

internal sealed record Video(string Id, string Title, int Index);

internal static class YouTube
{
    private static readonly string[] CommonArgs =
    [
        "--ignore-config", "--no-plugin-dirs", "--no-cache-dir",
        "--encoding", "utf-8", "--js-runtimes", "node"
    ];

    public static async Task<IReadOnlyList<Video>> ListAsync(string url, bool single, CancellationToken token)
    {
        var output = await Command.RunAsync("yt-dlp",
        [
            .. CommonArgs,
            "--flat-playlist", "--skip-download", "--ignore-no-formats-error",
            "--print", "%(.{id,title,playlist_index})j",
            "--", ResolveUrl(url, single)
        ], token);
        return ParseVideos(output);
    }

    public static async Task<string> DownloadAsync(Video video, string directory, CancellationToken token)
    {
        var url = VideoUrl(video.Id);
        var folder = Path.GetFullPath(directory);
        var name = $"source-{video.Id}";
        await Command.RunAsync("yt-dlp",
        [
            .. CommonArgs,
            "--no-playlist", "--no-progress", "--match-filters", "!is_live",
            "--format", "bv[ext=mp4][vcodec^=avc1]+ba/b[ext=mp4][vcodec^=avc1]/bv[ext=mp4]+ba/b[ext=mp4]",
            "--format-sort", "lang", "--merge-output-format", "mkv", "--remux-video", "mkv",
            "--paths", folder, "--output", $"{name}.%(ext)s",
            "--", url
        ], token);
        var path = Path.Combine(folder, $"{name}.mkv");
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            throw new InvalidDataException($"yt-dlp did not create a file for video {video.Id}.");
        return path;
    }

    internal static string ResolveUrl(string url, bool single)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("https" or "http")
            || uri.Host is not ("www.youtube.com" or "youtube.com" or "m.youtube.com" or "music.youtube.com" or "youtu.be")
            || uri.UserInfo.Length != 0 || !uri.IsDefaultPort)
            throw new ArgumentException("Enter a YouTube video or playlist URL.");

        var query = HttpUtility.ParseQueryString(uri.Query);
        if (!single && query["list"] is { Length: > 0 } list)
        {
            if (!IsIdentifier(list))
                throw new ArgumentException("Invalid playlist ID.");
            return $"https://www.youtube.com/playlist?list={list}";
        }

        var path = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return VideoUrl(path switch
        {
            [var id] when uri.Host == "youtu.be" => id,
            ["watch"] => query["v"],
            ["shorts" or "embed" or "live", var id] => id,
            _ => null
        });
    }

    internal static IReadOnlyList<Video> ParseVideos(string output)
    {
        var videos = new List<Video>();
        using var lines = new StringReader(output);
        while (lines.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            using var json = JsonDocument.Parse(line);
            var item = json.RootElement;
            var id = item.TryGetProperty("id", out var identifier) ? identifier.GetString() : null;
            if (id is not { Length: 11 } || !IsIdentifier(id))
                throw new InvalidDataException("yt-dlp returned an invalid video ID.");
            var title = item.TryGetProperty("title", out var name) ? name.GetString() : null;
            var index = item.TryGetProperty("playlist_index", out var position) && position.ValueKind == JsonValueKind.Number
                ? position.GetInt32()
                : videos.Count + 1;
            videos.Add(new Video(id, string.IsNullOrWhiteSpace(title) ? id : title, index));
        }
        if (videos.Count == 0)
            throw new InvalidDataException("yt-dlp found no videos.");
        return videos;
    }

    private static string VideoUrl(string? id)
    {
        if (id is not { Length: 11 } || !IsIdentifier(id))
            throw new ArgumentException("Enter a YouTube video URL with a valid video ID.");
        return $"https://www.youtube.com/watch?v={id}";
    }

    private static bool IsIdentifier(string value) =>
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
