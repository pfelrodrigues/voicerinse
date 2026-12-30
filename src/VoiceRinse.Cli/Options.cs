namespace VoiceRinse.Cli;

internal enum Device { Auto, Cpu, DirectMl }

internal sealed record Options(string Source, string Output, RestorationModel Model, string ModelDirectory, int Threads,
    bool Single, bool List, bool Force, bool Preview, Device Device)
{
    public static string Help => $"""
        voicerinse <file or YouTube URL> [options]

        Restore speech in audio and video files. URLs with list= select a playlist.
        Save video as MP4 and audio as WAV. The original file stays intact.

          -o, --output DIR     Save results to DIR (default: ./restored)
          --single             Process only the linked video
          --list               List items without downloading media or models
          --preview            Restore the first 30 seconds of each item
          --device MODE        auto (default), cpu, or directml (Sidon on Windows)
          --threads N          Set CPU threads (default: up to 6)
          --model NAME         Choose from {ModelCatalog.Names} (default: {ModelCatalog.Default.Id})
          --models DIR         Use DIR for the selected model's weights
          --force              Replace existing files after checking the new output
          -h, --help           Show this help
        """;

    public static Options Parse(string[] args)
    {
        string? source = null;
        string output = "restored";
        var model = ModelCatalog.Default;
        var device = Device.Auto;
        string? models = null;
        int threads = Math.Min(6, Environment.ProcessorCount);
        bool single = false, list = false, force = false, preview = false;
        for (int i = 0; i < args.Length; i++)
        {
            string Value() => ++i < args.Length && !string.IsNullOrWhiteSpace(args[i]) && !args[i].StartsWith('-')
                ? args[i] : throw new ArgumentException($"Missing value for {args[i - 1]}.");

            switch (args[i])
            {
                case "--single": single = true; break;
                case "--list": list = true; break;
                case "--preview": preview = true; break;
                case "--force": force = true; break;
                case "-o" or "--output": output = Value(); break;
                case "--model": model = ModelCatalog.Find(Value()); break;
                case "--device":
                    device = Value().ToLowerInvariant() switch
                    {
                        "auto" => Device.Auto,
                        "cpu" => Device.Cpu,
                        "directml" => Device.DirectMl,
                        _ => throw new ArgumentException("Use --device auto, cpu, or directml.")
                    };
                    break;
                case "--models": models = Value(); break;
                case "--threads":
                    if (!int.TryParse(Value(), out threads) || threads is < 1 or > 256)
                        throw new ArgumentException("Choose a thread count between 1 and 256.");
                    break;
                default:
                    if (args[i].StartsWith('-'))
                        throw new ArgumentException($"Unknown option '{args[i]}'.");
                    if (source != null)
                        throw new ArgumentException("Specify a single input file or URL.");
                    source = args[i];
                    break;
            }
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        models ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "voicerinse", model.CacheFolder);
        return new(source, Path.GetFullPath(output), model, Path.GetFullPath(models), threads, single, list, force, preview,
            SelectDevice(device, model, OperatingSystem.IsWindows()));
    }

    internal static Device SelectDevice(Device requested, RestorationModel model, bool windows)
    {
        if (windows && model.OpenDirectMl != null)
            return requested;
        if (requested == Device.DirectMl)
            throw new ArgumentException($"DirectML is unavailable for {model.Name} on this system. Use --device cpu.");
        return Device.Cpu;
    }
}
