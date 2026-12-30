namespace VoiceRinse.Tests;

public sealed class CliTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("voicerinse-test-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Theory]
    [InlineData("--threads", "0")]
    [InlineData("--threads", "abc")]
    [InlineData("--model", "missing")]
    [InlineData("--model", "--preview")]
    [InlineData("--device", "cuda")]
    [InlineData("--device", "1")]
    [InlineData("--device", "--force")]
    [InlineData("--output", "--preview")]
    [InlineData("--unknown", "x")]
    [InlineData("other", "file")]
    public void RejectsInvalidOptions(string key, string value) =>
        Assert.Throws<ArgumentException>(() => Options.Parse(["input", key, value]));

    [Fact]
    public void CreatesPortableFileNamesForYouTube()
    {
        var name = Batch.FileStem(new Video("demo_videoA", "Lesson: ..\\/ *?|<>\n" + new string('a', 100), 2), Sidon.Model.Id);
        Assert.Equal(name, Path.GetFileName(name));
        Assert.StartsWith("002 - Lesson_", name);
        Assert.EndsWith("[demo_videoA]", name);
        Assert.True(name.Length < 100);
    }

    [Fact]
    public async Task CancelsRunningFfmpeg()
    {
        using var cancellation = new CancellationTokenSource();
        var command = Command.RunAsync("ffmpeg",
            ["-nostdin", "-re", "-f", "lavfi", "-i", "anullsrc=d=30", "-f", "null", "-"], cancellation.Token);

        cancellation.Cancel();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => command.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }

    [Fact]
    public async Task IgnoresExistingPreviewWithoutLoadingSidon()
    {
        var input = Path.Combine(_folder.FullName, "lesson.wav");
        var output = Path.Combine(_folder.FullName, "lesson.sidon.preview.wav");
        var models = Path.Combine(_folder.FullName, "models");
        await Command.RunAsync("ffmpeg", ["-v", "error", "-f", "lavfi", "-i", "sine=d=31", input], default);
        await File.WriteAllTextAsync(output, "keep");
        var options = Options.Parse([input, "--preview", "--models", models, "-o", _folder.FullName]);
        Assert.Equal(0, await Batch.RunAsync(options, default));
        Assert.Equal("keep", await File.ReadAllTextAsync(output));
        Assert.False(Directory.Exists(models));
    }

    [Fact]
    public async Task ChecksModelIntegrityAndReusesOnlyVerifiedFiles()
    {
        var handler = new Download();
        using var client = new HttpClient(handler);
        client.BaseAddress = Sidon.Model.Source;
        const string checksum = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        Task Fetch() => ModelStore.EnsureAsync(client, _folder.FullName, "model", checksum, default);
        handler.Data = "corrupt";
        await Assert.ThrowsAsync<InvalidDataException>(Fetch);
        Assert.Empty(_folder.GetFiles());
        handler.Data = "abc";
        await Fetch();
        await Fetch();
        Assert.Equal(2, handler.Calls);
        await File.WriteAllTextAsync(Path.Combine(_folder.FullName, "model"), "error");
        await Assert.ThrowsAsync<InvalidDataException>(Fetch);
        Assert.Equal(2, handler.Calls);
    }

    private sealed class Download : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string Data { get; set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(Data) });
        }
    }
}
