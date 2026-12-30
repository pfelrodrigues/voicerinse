using System.Security.Cryptography;

namespace VoiceRinse.Cli;

internal static class ModelStore
{
    private const string BaseUrl = "https://huggingface.co/OpenVoiceOS-Model-Exports/sidon/resolve/289a72a48d9e39c4efc3cf79fb3cd05178090292/";
    public const string Encoder = "feature_extractor.int8.onnx";
    public const string Decoder = "decoder.onnx";

    public static async Task PrepareAsync(string directory, CancellationToken token)
    {
        Directory.CreateDirectory(directory);
        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromMinutes(20);
        await EnsureAsync(client, directory, Encoder, "98f14aef3405ecd76da41e639be297e6162d2cba108fa56aa1a6d8008a5d01e2", token);
        await EnsureAsync(client, directory, Decoder, "6521283b3de97d44d2526247594951ff718a111fd0682242426f307ccc813c02", token);
    }

    internal static async Task EnsureAsync(HttpClient client, string directory, string name, string checksum, CancellationToken token)
    {
        var path = Path.Combine(directory, name);
        if (File.Exists(path))
        {
            await VerifyAsync(path, checksum, token);
            return;
        }
        Console.Error.WriteLine($"Downloading {name}...");
        var temporary = path + $".{Guid.NewGuid():N}.part";
        try
        {
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using var response = await client.GetAsync(BaseUrl + name, HttpCompletionOption.ResponseHeadersRead, token);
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
            throw new InvalidDataException($"SHA-256 checksum mismatch for '{path}'. Use --models to select a different directory.");
    }
}
