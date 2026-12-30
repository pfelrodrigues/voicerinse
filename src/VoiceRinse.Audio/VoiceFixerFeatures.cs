using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace VoiceRinse.Audio;

internal sealed class VoiceFixerFeatures(string filterPath)
{
    public const int Frames = 501;
    public const int Hop = 441;
    public const int Bands = 128;
    public const int WindowSamples = Frames * Hop;
    public const int Delay = FftSize / 2;
    private const int FftSize = 2048;
    private const int Bins = FftSize / 2 + 1;

    private static readonly Radix2Fft Fft = new(FftSize);
    private static readonly double[] Hann = Enumerable.Range(0, FftSize)
        .Select(i => 0.5 * (1 - Math.Cos(Math.Tau * i / FftSize)))
        .ToArray();
    private readonly (int Bin, int Band, float Weight)[] _filters = ReadFilters(filterPath);

    public float[] Extract(float[] samples)
    {
        if (samples.Length is 0 or > WindowSamples || Array.Exists(samples, x => !float.IsFinite(x)))
            throw new InvalidDataException("Invalid input block for VoiceFixer.");

        var signal = new float[WindowSamples + FftSize];
        samples.CopyTo(signal, Delay);
        const int last = Delay + WindowSamples - 1;
        for (int i = 1; i <= Delay; i++)
        {
            signal[Delay - i] = signal[Delay + i];
            signal[last + i] = signal[last - i];
        }

        var features = new float[Frames * Bands];
        Span<Complex> spectrum = stackalloc Complex[FftSize];
        Span<float> magnitude = stackalloc float[Bins];
        for (int frame = 0; frame < Frames; frame++)
        {
            for (int i = 0; i < FftSize; i++)
                spectrum[i] = signal[frame * Hop + i] * Hann[i];
            Fft.Transform(spectrum);
            for (int bin = 0; bin < Bins; bin++)
            {
                var value = spectrum[bin];
                magnitude[bin] = Math.Max(1e-4f, float.Hypot((float)value.Real, (float)value.Imaginary));
            }
            foreach (var (bin, band, weight) in _filters)
                features[frame * Bands + band] += magnitude[bin] * weight;
        }
        return features;
    }

    private static (int Bin, int Band, float Weight)[] ReadFilters(string path)
    {
        ReadOnlySpan<byte> data = File.ReadAllBytes(path);
        ReadOnlySpan<byte> signature = [0x93, .. "NUMPY"u8, 1, 0];
        if (data.Length < 10 || !data.StartsWith(signature))
            throw new InvalidDataException("Invalid VoiceFixer filter file.");

        int headerLength = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
        if (data.Length != 10 + headerLength + Bins * Bands * sizeof(float) ||
            Encoding.ASCII.GetString(data.Slice(10, headerLength)).TrimEnd() !=
            "{'descr': '<f4', 'fortran_order': False, 'shape': (1025, 128), }")
            throw new InvalidDataException("Unexpected VoiceFixer filter format.");

        var matrix = data[(10 + headerLength)..];
        var filters = new List<(int, int, float)>();
        for (int i = 0; i < Bins * Bands; i++)
        {
            float weight = BinaryPrimitives.ReadSingleLittleEndian(matrix[(i * sizeof(float))..]);
            if (!float.IsFinite(weight) || weight < 0)
                throw new InvalidDataException("Invalid weight in the VoiceFixer filters.");
            if (weight > 0)
                filters.Add((i / Bands, i % Bands, weight));
        }
        return filters.ToArray();
    }
}
