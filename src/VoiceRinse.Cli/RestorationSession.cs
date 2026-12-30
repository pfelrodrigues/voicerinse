using Microsoft.ML.OnnxRuntime;

namespace VoiceRinse.Cli;

internal sealed class RestorationSession(Options options) : IDisposable
{
    private Func<string, int, IRestorer>? _directMl = options.Device == Device.Cpu ? null : options.Model.OpenDirectMl;
    private IRestorer? _model;

    public async Task RestoreAsync(Stream input, Stream output, Action<int> progress, CancellationToken token)
    {
        if (_model == null)
            await ModelStore.PrepareAsync(options.Model, options.ModelDirectory, token);
        token.ThrowIfCancellationRequested();
        try
        {
            Restore(input, output, progress, token);
        }
        catch (Exception error) when (_directMl != null && options.Device == Device.Auto &&
            error is OnnxRuntimeException or DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            Console.Error.WriteLine($"\nDirectML failed. Restarting this item on the CPU. {error.Message}");
            _model?.Dispose();
            _model = null;
            _directMl = null;
            input.Position = 0;
            output.SetLength(0);
            output.Position = 0;
            Restore(input, output, progress, token);
        }
    }

    private void Restore(Stream input, Stream output, Action<int> progress, CancellationToken token)
    {
        if (_model == null)
        {
            var device = _directMl == null ? $"CPU with {options.Threads} threads" : "GPU with DirectML";
            Console.Error.WriteLine($"Loading {options.Model.Name} on the {device}...");
            _model = (_directMl ?? options.Model.Open)(options.ModelDirectory, options.Threads);
        }
        _model.Restore(input, output, progress, token);
    }

    public void Dispose() => _model?.Dispose();
}
