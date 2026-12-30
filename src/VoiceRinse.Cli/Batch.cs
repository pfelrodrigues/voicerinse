namespace VoiceRinse.Cli;

internal static class Batch
{
    public static async Task<int> RunAsync(Options options, CancellationToken token)
    {
        var local = File.Exists(options.Source);
        if (!local && !options.Source.Contains("://", StringComparison.Ordinal))
            throw new FileNotFoundException($"File '{options.Source}' not found.");

        IReadOnlyList<Video> items = local
            ? [new Video("", Path.GetFileName(options.Source), 1)]
            : await YouTube.ListAsync(options.Source, options.Single, token);
        if (options.List)
        {
            foreach (var item in items)
                Console.WriteLine($"{item.Index:D3} {item.Id} {item.Title}");
            return 0;
        }

        Directory.CreateDirectory(options.Output);
        using var model = new LazyModel(options);
        int failed = 0;
        foreach (var item in items)
        {
            token.ThrowIfCancellationRequested();
            Console.Error.WriteLine($"[{item.Index}/{items.Count}] {item.Title}");
            try
            {
                await ProcessAsync(item, options, model, token);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException)
            {
                Console.Error.WriteLine($"Failed to process '{item.Title}'. {e.Message}");
                failed++;
            }
        }
        if (failed > 0)
            Console.Error.WriteLine($"Failed to process {failed} of {items.Count} items.");
        return failed == 0 ? 0 : 1;
    }

    internal static string FileStem(Video item)
    {
        if (item.Id.Length == 0)
            return Path.GetFileNameWithoutExtension(item.Title) + ".sidon";
        var name = new string(item.Title.Select(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray());
        if (name.Length > 70)
            name = name[..(char.IsHighSurrogate(name[69]) ? 69 : 70)];
        return $"{item.Index:D3} - {name.Trim()} [{item.Id}]";
    }

    private static bool Skip(string output, bool force)
    {
        if (force || !File.Exists(output))
            return false;
        if (new FileInfo(output).Length == 0)
            throw new InvalidDataException($"The file '{output}' is empty. Use --force to replace it.");
        Console.Error.WriteLine($"Skipping existing file '{output}'");
        return true;
    }

    private static async Task ProcessAsync(Video item, Options options, LazyModel model, CancellationToken token)
    {
        var remote = item.Id.Length > 0;
        var stem = Path.Combine(options.Output, FileStem(item) + (options.Preview ? ".preview" : ""));
        if (remote && Skip(stem + ".mp4", options.Force))
            return;
        var work = Directory.CreateTempSubdirectory("voicerinse-");
        var pending = Path.Combine(options.Output, $".{Guid.NewGuid():N}.part");
        try
        {
            var source = remote ? await YouTube.DownloadAsync(item, work.FullName, token) : options.Source;
            if (options.Preview)
                source = await Media.PreviewAsync(source, work.FullName, token);
            var input = Path.Combine(work.FullName, "input.pcm");
            var restored = Path.Combine(work.FullName, "output.pcm");
            bool video = await Media.ExtractAsync(source, input, token);
            if (remote && !video)
                throw new InvalidDataException("The download has no video track.");
            var output = stem + (video ? ".mp4" : ".wav");
            if (!remote && Skip(output, options.Force))
                return;

            var sidon = await model.LoadAsync(token);
            using (var read = File.OpenRead(input))
            using (var write = File.Create(restored))
                AudioBlocks.Process(read, write, sidon.Restore, token, p => Console.Error.Write($"\rSidon · {p,3}%"));
            Console.Error.WriteLine();
            await Media.ExportAsync(source, restored, pending, video, token);
            token.ThrowIfCancellationRequested();
            File.Move(pending, output, options.Force);
            Console.WriteLine(output);
        }
        finally
        {
            File.Delete(pending);
            work.Delete(recursive: true);
        }
    }

    private sealed class LazyModel(Options options) : IDisposable
    {
        private Sidon? _model;

        public async Task<Sidon> LoadAsync(CancellationToken token)
        {
            if (_model != null)
                return _model;
            await ModelStore.PrepareAsync(options.Models, token);
            Console.Error.WriteLine($"Loading Sidon on the CPU with {options.Threads} threads...");
            _model = new Sidon(options.Models, options.Threads);
            return _model;
        }

        public void Dispose() => _model?.Dispose();
    }
}
