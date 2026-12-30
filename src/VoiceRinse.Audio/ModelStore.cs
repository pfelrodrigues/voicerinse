using System.Security.Cryptography;

namespace VoiceRinse.Audio;

internal static class ModelStore
{
    public static async Task PrepareAsync(RestorationModel model, string directory, Action<string>? log, CancellationToken token)
    {
        Directory.CreateDirectory(directory);
        using var client = new HttpClient();
        client.BaseAddress = model.Source;
        client.Timeout = TimeSpan.FromMinutes(20);
        foreach (var file in model.Files)
            await EnsureAsync(client, directory, file.Name, file.Sha256, token, log);
    }

    internal static async Task EnsureAsync(HttpClient client, string directory, string name, string checksum, CancellationToken token, Action<string>? log = null)
    {
        var path = Path.Combine(directory, name);
        if (File.Exists(path))
        {
            await VerifyAsync(path, checksum, token);
            return;
        }
        log?.Invoke($"Downloading {name}...");
        var temporary = path + $".{Guid.NewGuid():N}.part";
        try
        {
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using var response = await client.GetAsync(name, HttpCompletionOption.ResponseHeadersRead, token);
                response.EnsureSuccessStatusCode();
                await response.Content.CopyToAsync(output, token);
            }
            await VerifyAsync(temporary, checksum, token);
            File.Move(temporary, path);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static async Task VerifyAsync(string path, string checksum, CancellationToken token)
    {
        await using var file = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(file, token);
        if (!Convert.ToHexStringLower(hash).Equals(checksum, StringComparison.Ordinal))
            throw new InvalidDataException($"SHA-256 checksum mismatch for '{path}'. Select a different model directory.");
    }
}
