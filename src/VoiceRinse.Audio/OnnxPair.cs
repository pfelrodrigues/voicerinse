using Microsoft.ML.OnnxRuntime;

namespace VoiceRinse.Audio;

internal sealed class OnnxPair : IDisposable
{
    public InferenceSession Analysis { get; }
    public InferenceSession Synthesis { get; }

    public OnnxPair(string directory, int threads, string analysis, string synthesis, bool directMl = false)
    {
        using var options = new SessionOptions();
        options.IntraOpNumThreads = threads;
        options.InterOpNumThreads = 1;
        options.EnableCpuMemArena = true;
        options.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        if (directMl)
        {
            options.EnableMemoryPattern = false;
            options.ExecutionMode = ExecutionMode.ORT_SEQUENTIAL;
            options.AppendExecutionProvider_DML();
        }
        Analysis = new InferenceSession(Path.Combine(directory, analysis), options);
        try
        {
            Synthesis = new InferenceSession(Path.Combine(directory, synthesis), options);
        }
        catch
        {
            Analysis.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Synthesis.Dispose();
        Analysis.Dispose();
    }
}
