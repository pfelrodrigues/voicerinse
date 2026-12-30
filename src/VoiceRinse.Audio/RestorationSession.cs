using Microsoft.ML.OnnxRuntime;

namespace VoiceRinse.Audio;

public sealed class RestorationSession : IDisposable
{
    private readonly RestorationOptions _options;
    private readonly Action<string>? _log;
    private Func<string, int, IRestorer>? _directMl;
    private IRestorer? _model;
    private int _state;
    private const int Idle = 0, Running = 1, Disposed = 2;

    public RestorationSession(RestorationOptions options, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        _log = log;
        _directMl = options.Device == Device.Cpu ? null : options.Model.OpenDirectMl;
    }

    public async Task RestoreAsync(Stream input, Stream output, Action<int>? progress = null, CancellationToken cancellationToken = default)
    {
        var state = Interlocked.CompareExchange(ref _state, Running, Idle);
        ObjectDisposedException.ThrowIf(state == Disposed, this);
        if (state == Running)
            throw new InvalidOperationException("This session is already processing another audio stream.");
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(output);
            if (!input.CanRead || !input.CanSeek)
                throw new ArgumentException("The input stream must be readable and seekable.", nameof(input));
            if (input == output || !output.CanWrite || !output.CanSeek || output.Length != 0 || output.Position != 0)
                throw new ArgumentException("Use an empty, writable, seekable output stream at position zero.", nameof(output));
            AudioBlocks.ValidateInput(input);
            if (_model == null)
                await ModelStore.PrepareAsync(_options.Model, _options.ModelDirectory, _log, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            RestoreWithFallback(input, output, progress ?? (_ => { }), cancellationToken);
        }
        finally
        {
            Volatile.Write(ref _state, Idle);
        }
    }

    private void RestoreWithFallback(Stream input, Stream output, Action<int> progress, CancellationToken token)
    {
        try
        {
            Restore(input, output, progress, token);
        }
        catch (Exception error) when (_directMl != null && _options.Device == Device.Auto &&
            error is OnnxRuntimeException or DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            _log?.Invoke($"DirectML failed. Restarting this item on the CPU. {error.Message}");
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
            var device = _directMl == null ? $"CPU with {_options.Threads} threads" : "GPU with DirectML";
            _log?.Invoke($"Loading {_options.ModelName} on the {device}...");
            _model = (_directMl ?? _options.Model.Open)(_options.ModelDirectory, _options.Threads);
        }
        _model.Restore(input, output, progress, token);
    }

    public void Dispose()
    {
        var state = Interlocked.CompareExchange(ref _state, Disposed, Idle);
        if (state == Running)
            throw new InvalidOperationException("Wait for processing to finish before disposing of the session.");
        if (state == Idle)
            _model?.Dispose();
    }
}
