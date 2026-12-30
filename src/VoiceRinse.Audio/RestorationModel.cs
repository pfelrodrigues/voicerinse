namespace VoiceRinse.Audio;

internal interface IRestorer : IDisposable
{
    void Restore(Stream input, Stream output, Action<int> progress, CancellationToken token);
}

internal sealed record ModelFile(string Name, string Sha256);

internal sealed record RestorationModel(
    string Name, string CacheFolder, Uri Source, int InputRate, int OutputRate,
    ModelFile[] Files, Func<string, int, IRestorer> Open,
    Func<string, int, IRestorer>? OpenDirectMl = null)
{
    public string Id => Name.ToLowerInvariant();
}

internal static class ModelCatalog
{
    private static readonly RestorationModel[] Models = [Sidon.Model, VoiceFixer.Model];
    public static RestorationModel Default => Models[0];
    public static IReadOnlyList<string> Ids { get; } = Array.AsReadOnly(Models.Select(model => model.Id).ToArray());

    public static RestorationModel Find(string name) =>
        Array.Find(Models, model => model.Id.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"Unknown model '{name}'. Choose from {string.Join(", ", Ids)}.");
}
