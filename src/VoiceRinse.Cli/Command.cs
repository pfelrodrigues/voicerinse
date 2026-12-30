using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace VoiceRinse.Cli;

internal static class Command
{
    public static async Task<string> RunAsync(string executable, IReadOnlyList<string> args, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        using var process = new Process();
        process.StartInfo = start;
        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            throw new IOException($"Could not start {executable}. Check that it is on your PATH.", e);
        }

        var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await process.WaitForExitAsync(token);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
        }
        await Task.WhenAll(stdout, stderr);
        token.ThrowIfCancellationRequested();
        if (process.ExitCode != 0)
            throw new IOException($"{executable} exited with code {process.ExitCode}. {(await stderr).Trim()}");
        return await stdout;
    }
}
