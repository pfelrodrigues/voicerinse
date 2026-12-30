using Microsoft.ML.OnnxRuntime;

namespace VoiceRinse.Cli;

internal sealed class Sidon : IDisposable
{
    private readonly InferenceSession _encoder;
    private readonly InferenceSession _decoder;

    public Sidon(string directory, int threads)
    {
        using var options = new SessionOptions();
        options.IntraOpNumThreads = threads;
        options.InterOpNumThreads = 1;
        options.EnableCpuMemArena = true;
        options.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        _encoder = new InferenceSession(Path.Combine(directory, ModelStore.Encoder), options);
        try
        {
            _decoder = new InferenceSession(Path.Combine(directory, ModelStore.Decoder), options);
        }
        catch
        {
            _encoder.Dispose();
            throw;
        }
    }

    public float[] Restore(float[] samples)
    {
        if (Array.Exists(samples, x => !float.IsFinite(x)))
            throw new InvalidDataException("The input audio contains invalid samples.");
        var length = samples.Length * 3;
        if (Array.TrueForAll(samples, x => x == 0))
            return new float[length];

        var features = SidonFeatures.Extract(samples);
        int frames = features.Length / 160;
        using var run = new RunOptions();
        using var input = OrtValue.CreateTensorValueFromMemory(features, [1, frames, 160]);
        using var encoded = _encoder.Run(run, ["input_features"], [input], ["last_hidden_state"]);
        var hidden = encoded[0].GetTensorDataAsSpan<float>();
        var channels = new float[frames * 1024];
        for (int frame = 0; frame < frames; frame++)
            for (int channel = 0; channel < 1024; channel++)
                channels[channel * frames + frame] = hidden[frame * 1024 + channel];

        using var voice = OrtValue.CreateTensorValueFromMemory(channels, [1, 1024, frames]);
        using var decoded = _decoder.Run(run, ["features"], [voice], ["waveform"]);
        var waveform = decoded[0].GetTensorDataAsSpan<float>();
        return waveform[..length].ToArray();
    }

    public void Dispose()
    {
        _decoder.Dispose();
        _encoder.Dispose();
    }
}
