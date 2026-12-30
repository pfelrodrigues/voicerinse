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

    internal static string FileStem(Video item, RestorationModel model)
    {
        if (item.Id.Length == 0)
            return $"{Path.GetFileNameWithoutExtension(item.Title)}.{model.Id}";
        var name = new string(item.Title.Select(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray());
        if (name.Length > 70)
            name = name[..(char.IsHighSurrogate(name[69]) ? 69 : 70)];
        var stem = $"{item.Index:D3} - {name.Trim()} [{item.Id}]";
        return model.KeepLegacyVideoName ? stem : $"{stem}.{model.Id}";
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
        var stem = Path.Combine(options.Output, FileStem(item, options.Model) + (options.Preview ? ".preview" : ""));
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
            bool video = await Media.ExtractAsync(source, input, options.Model.InputRate, token);
            if (remote && !video)
                throw new InvalidDataException("The download has no video track.");
            var output = stem + (video ? ".mp4" : ".wav");
            if (!remote && Skip(output, options.Force))
                return;

            var restorer = await model.LoadAsync(token);
            using (var read = File.OpenRead(input))
            using (var write = File.Create(restored))
                restorer.Restore(read, write, p => Console.Error.Write($"\r{options.Model.Name} · {p,3}%"), token);
            Console.Error.WriteLine();
            await Media.ExportAsync(source, restored, pending, video, options.Model.OutputRate, token);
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
        private IRestorer? _model;

        public async Task<IRestorer> LoadAsync(CancellationToken token)
        {
            if (_model != null)
                return _model;
            await ModelStore.PrepareAsync(options.Model, options.ModelDirectory, token);
            Console.Error.WriteLine($"Loading {options.Model.Name} on the CPU with {options.Threads} threads...");
            _model = options.Model.Open(options.ModelDirectory, options.Threads);
            return _model;
        }

        public void Dispose() => _model?.Dispose();
    }
}
