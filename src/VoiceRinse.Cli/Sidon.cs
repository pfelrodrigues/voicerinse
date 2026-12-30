using Microsoft.ML.OnnxRuntime;

namespace VoiceRinse.Cli;

internal sealed class Sidon(string directory, int threads, bool directMl) : IRestorer
{
    private const string Encoder = "feature_extractor.int8.onnx";
    private const string Decoder = "decoder.onnx";
    private const int InputRate = 16000;
    private const int OutputRate = 48000;
    private const int Scale = OutputRate / InputRate;
    private readonly OnnxPair _sessions = new(directory, threads, Encoder, Decoder, directMl);

    public static RestorationModel Model { get; } = new("Sidon", "sidon-v0.1",
        new Uri("https://huggingface.co/OpenVoiceOS-Model-Exports/sidon/resolve/289a72a48d9e39c4efc3cf79fb3cd05178090292/"),
        InputRate, OutputRate,
        [
            new(Encoder, "98f14aef3405ecd76da41e639be297e6162d2cba108fa56aa1a6d8008a5d01e2"),
            new(Decoder, "6521283b3de97d44d2526247594951ff718a111fd0682242426f307ccc813c02")
        ], (path, count) => new Sidon(path, count, false), KeepLegacyVideoName: true,
        OpenDirectMl: (path, count) => new Sidon(path, count, true));

    internal static AudioBlocks Blocks { get; } = new(Scale, OutputRate / 10, WindowAt,
        (i, length) => (i + 1f) / (length + 1f));

    public void Restore(Stream input, Stream output, Action<int> progress, CancellationToken token) =>
        Blocks.Process(input, output, RestoreBlock, token, progress);

    public void Dispose() => _sessions.Dispose();

    private static AudioWindow WindowAt(long position, long count)
    {
        const int step = 14 * InputRate;
        var start = Math.Max(0, position - InputRate);
        var end = Math.Min(count, position + step + InputRate);
        return new AudioWindow(start, (int)(end - start), (int)Math.Min(step, count - position));
    }

    private float[] RestoreBlock(float[] samples)
    {
        if (Array.Exists(samples, x => !float.IsFinite(x)))
            throw new InvalidDataException("The input audio contains invalid samples.");
        var length = samples.Length * Scale;
        if (Array.TrueForAll(samples, x => x == 0))
            return new float[length];

        var features = SidonFeatures.Extract(samples);
        int frames = features.Length / 160;
        using var run = new RunOptions();
        using var input = OrtValue.CreateTensorValueFromMemory(features, [1, frames, 160]);
        using var encoded = _sessions.Analysis.Run(run, ["input_features"], [input], ["last_hidden_state"]);
        var hidden = encoded[0].GetTensorDataAsSpan<float>();
        var channels = new float[frames * 1024];
        for (int frame = 0; frame < frames; frame++)
            for (int channel = 0; channel < 1024; channel++)
                channels[channel * frames + frame] = hidden[frame * 1024 + channel];

        using var voice = OrtValue.CreateTensorValueFromMemory(channels, [1, 1024, frames]);
        using var decoded = _sessions.Synthesis.Run(run, ["features"], [voice], ["waveform"]);
        var waveform = decoded[0].GetTensorDataAsSpan<float>();
        return waveform[..length].ToArray();
    }
}
