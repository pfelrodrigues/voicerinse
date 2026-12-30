namespace VoiceRinse.Audio;

public enum Device { Auto, Cpu, DirectMl }

public sealed record RestorationOptions
{
    public static string DefaultModel => ModelCatalog.Default.Id;
    public static IReadOnlyList<string> AvailableModels => ModelCatalog.Ids;

    internal RestorationModel Model { get; init; }
    public string ModelId => Model.Id;
    public string ModelName => Model.Name;
    public int InputRate => Model.InputRate;
    public int OutputRate => Model.OutputRate;
    public string ModelDirectory { get; }
    public int Threads { get; }
    public Device Device { get; internal init; }

    public RestorationOptions(string? model = null, string? modelDirectory = null, int? threads = null, Device device = Device.Auto)
    {
        if (threads is < 1 or > 256)
            throw new ArgumentOutOfRangeException(nameof(threads), "Choose a thread count between 1 and 256.");
        if (!Enum.IsDefined(device))
            throw new ArgumentOutOfRangeException(nameof(device));

        Model = model == null ? ModelCatalog.Default : ModelCatalog.Find(model);
        ModelDirectory = Path.GetFullPath(modelDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "voicerinse", Model.CacheFolder));
        Threads = threads ?? Math.Min(6, Environment.ProcessorCount);
#if WINDOWS
        Device = SelectDevice(device, Model, true);
#else
        Device = SelectDevice(device, Model, false);
#endif
    }

    internal static Device SelectDevice(Device requested, RestorationModel model, bool windows)
    {
        if (windows && model.OpenDirectMl != null)
            return requested;
        if (requested == Device.DirectMl)
            throw new ArgumentException($"DirectML is unavailable for {model.Name} on this system. Use the CPU instead.");
        return Device.Cpu;
    }
}
