using Microsoft.ML.OnnxRuntime;

namespace VoiceRinse.Audio;

internal sealed class VoiceFixer(string directory, int threads) : IRestorer
{
    private const string Analysis = "analysis.onnx";
    private const string Vocoder = "vocoder.onnx";
    private const string Filters = "mel_filters.npy";
    private const int Rate = 44100;
    private const int Overlap = 100 * VoiceFixerFeatures.Hop;
    private readonly VoiceFixerFeatures _features = new(Path.Combine(directory, Filters));
    private readonly OnnxPair _sessions = new(directory, threads, Analysis, Vocoder);

    public static RestorationModel Model { get; } = new("VoiceFixer", "voicefixer-aa259fa5",
        new Uri("https://huggingface.co/OpenVoiceOS-Model-Exports/voicefixer/resolve/aa259fa578b9d5f4c76fda3cd967f73542b0e15b/"),
        Rate, Rate,
        [
            new(Analysis, "113d24062c5c9f87293a4e4771fbd4930136ccdff87ccbe6a6cb47726fc9cae9"),
            new(Vocoder, "51b513f2e5510bd7d1e61d255015d47e2fc7b5af95eb35f25b6e5030446c5310"),
            new(Filters, "d534ace99f19552fadd89d07d8cef0e3ff398b608ed2247c975c153b95b17f04")
        ], (path, count) => new VoiceFixer(path, count));

    internal static AudioBlocks Blocks { get; } = new(1, Overlap, WindowAt,
        (i, length) => (float)i / (length - 1));

    public void Restore(Stream input, Stream output, Action<int> progress, CancellationToken token) =>
        Blocks.Process(input, output, RestoreBlock, token, progress);

    public void Dispose() => _sessions.Dispose();

    private static AudioWindow WindowAt(long position, long count)
    {
        const int size = VoiceFixerFeatures.WindowSamples;
        if (count - position > size)
            return new AudioWindow(position, size, size - Overlap);

        const int hop = VoiceFixerFeatures.Hop;
        var alignedEnd = (count + hop - 1) / hop * hop;
        var start = Math.Max(0, alignedEnd - size);
        return new AudioWindow(start, (int)(count - start), (int)(count - position));
    }

    private float[] RestoreBlock(float[] samples)
    {
        if (Array.TrueForAll(samples, x => x == 0))
            return new float[samples.Length];

        long[] shape = [1, 1, VoiceFixerFeatures.Frames, VoiceFixerFeatures.Bands];
        using var run = new RunOptions();
        using var input = OrtValue.CreateTensorValueFromMemory(_features.Extract(samples), shape);
        using var prediction = _sessions.Analysis.Run(run, ["mel_orig"], [input], ["mel"]);
        var mel = prediction[0].GetTensorDataAsSpan<float>().ToArray();
        for (int i = 0; i < mel.Length; i++)
            mel[i] = MathF.Pow(10, Math.Min(mel[i], 5));

        using var voice = OrtValue.CreateTensorValueFromMemory(mel, shape);
        using var decoded = _sessions.Synthesis.Run(run, ["mel"], [voice], ["wav"]);
        var waveform = decoded[0].GetTensorDataAsSpan<float>();
        return waveform.Slice(VoiceFixerFeatures.Delay, samples.Length).ToArray();
    }
}
