using VoiceRinse.Cli;

if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine(Options.Help);
    return args.Length == 0 ? 2 : 0;
}

using var cancellation = new ConsoleCancellation();
try
{
    return await Batch.RunAsync(Options.Parse(args), cancellation.Token);
}
catch (OperationCanceledException) when (cancellation.Token.IsCancellationRequested)
{
    Console.Error.WriteLine("Canceled. Run the same command to resume.");
    return 130;
}
catch (ArgumentException error)
{
    Console.Error.WriteLine($"{error.Message} Run with --help to see the available options.");
    return 2;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.GetBaseException().Message);
    return 1;
}

file sealed class ConsoleCancellation : IDisposable
{
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _source = new();
    private bool _disposed;

    public ConsoleCancellation() => Console.CancelKeyPress += OnCancel;

    public CancellationToken Token => _source.Token;

    private void OnCancel(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        lock (_gate)
        {
            if (!_disposed)
                _source.Cancel();
        }
    }

    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancel;
        lock (_gate)
        {
            _disposed = true;
            _source.Dispose();
        }
    }
}
