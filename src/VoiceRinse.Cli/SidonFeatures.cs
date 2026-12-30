using System.Numerics;

namespace VoiceRinse.Cli;

internal static class SidonFeatures
{
    private const int SampleRate = 16000;
    private const int TailPadding = 24000;
    private const int FrameSize = 400;
    private const int Hop = 160;
    private const int FftSize = 512;
    private const int MelBands = 80;
    private const double MelFloor = 1.192092955078125e-7;

    private static readonly double[] Window = Enumerable.Range(0, FrameSize)
        .Select(i => Math.Pow(0.5 - 0.5 * Math.Cos(Math.Tau * i / (FrameSize - 1)), 0.85))
        .ToArray();
    private static readonly Complex[] Roots = Enumerable.Range(0, FftSize / 2)
        .Select(i => Complex.FromPolarCoordinates(1, -Math.Tau * i / FftSize))
        .ToArray();
    private static readonly int[] Reversed = Enumerable.Range(0, FrameSize).Select(ReverseBits).ToArray();
    private static readonly (int Bin, double Weight)[][] Filters = CreateMelFilters();

    public static float[] Extract(float[] samples)
    {
        var signal = PrepareSignal(samples);
        var frames = 1 + (signal.Length - FrameSize) / Hop;
        var mel = new double[frames * MelBands];
        Span<Complex> spectrum = stackalloc Complex[FftSize];
        Span<double> power = stackalloc double[FftSize / 2 + 1];
        for (int frame = 0; frame < frames; frame++)
        {
            ComputePower(signal.AsSpan(frame * Hop, FrameSize), spectrum, power);
            for (int band = 0; band < MelBands; band++)
            {
                double energy = 0;
                foreach (var (bin, weight) in Filters[band])
                    energy += power[bin] * weight;
                mel[frame * MelBands + band] = Math.Log(Math.Max(energy, MelFloor));
            }
        }

        return NormalizeAndStack(mel, frames);
    }

    private static double[] PrepareSignal(float[] samples)
    {
        var signal = new double[Hop + samples.Length + TailPadding + Hop];
        float peak = 0;
        foreach (float sample in samples)
            peak = Math.Max(peak, Math.Abs(sample));
        if (peak == 0 || !float.IsFinite(peak))
            return signal;

        double angle = Math.Tau * 50 / SampleRate;
        double cosine = Math.Cos(angle);
        double alpha = Math.Sin(angle) / Math.Sqrt(2);
        double b0 = (1 + cosine) / (2 * (1 + alpha));
        double a1 = -2 * cosine / (1 + alpha);
        double a2 = (1 - alpha) / (1 + alpha);
        double z1 = 0, z2 = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double input = 0.9f * (samples[i] / peak);
            double output = b0 * input + z1;
            z1 = -2 * b0 * input + z2 - a1 * output;
            z2 = b0 * input - a2 * output;
            signal[Hop + i] = (float)output * 32768.0;
        }
        return signal;
    }

    private static int ReverseBits(int index)
    {
        int reversed = 0;
        for (int bit = 1; bit < FftSize; bit <<= 1)
        {
            reversed = (reversed << 1) | (index & 1);
            index >>= 1;
        }
        return reversed;
    }

    private static void ComputePower(ReadOnlySpan<double> frame, Span<Complex> spectrum, Span<double> power)
    {
        double mean = 0;
        foreach (var sample in frame)
            mean += sample;
        mean /= FrameSize;

        spectrum.Clear();
        double previous = frame[0] - mean;
        for (int i = 0; i < FrameSize; i++)
        {
            double current = frame[i] - mean;
            spectrum[Reversed[i]] = (current - 0.97 * previous) * Window[i];
            previous = current;
        }

        for (int size = 2; size <= FftSize; size *= 2)
        {
            int half = size / 2;
            int step = FftSize / size;
            for (int start = 0; start < FftSize; start += size)
            {
                for (int j = 0; j < half; j++)
                {
                    var even = spectrum[start + j];
                    var odd = spectrum[start + j + half] * Roots[j * step];
                    spectrum[start + j] = even + odd;
                    spectrum[start + j + half] = even - odd;
                }
            }
        }

        for (int i = 0; i < power.Length; i++)
        {
            var value = spectrum[i];
            power[i] = value.Real * value.Real + value.Imaginary * value.Imaginary;
        }
    }

    private static (int Bin, double Weight)[][] CreateMelFilters()
    {
        static double Mel(double hz) => Math.Log(1 + hz / 700);

        double low = Mel(20);
        double spacing = (Mel(SampleRate / 2.0) - low) / (MelBands + 1);
        var filters = new (int, double)[MelBands][];
        for (int band = 0; band < MelBands; band++)
        {
            var weights = new List<(int, double)>();
            for (int bin = 1; bin < FftSize / 2; bin++)
            {
                double position = (Mel((double)bin * SampleRate / FftSize) - low) / spacing;
                double weight = 1 - Math.Abs(position - (band + 1));
                if (weight > 0)
                    weights.Add((bin, weight));
            }
            filters[band] = weights.ToArray();
        }
        return filters;
    }

    private static float[] NormalizeAndStack(double[] mel, int frames)
    {
        var features = new float[(frames + frames % 2) * MelBands];
        for (int band = 0; band < MelBands; band++)
        {
            double mean = 0;
            for (int i = band; i < mel.Length; i += MelBands)
                mean += mel[i];
            mean /= frames;

            double sumSquares = 0;
            for (int i = band; i < mel.Length; i += MelBands)
            {
                mel[i] -= mean;
                sumSquares += mel[i] * mel[i];
            }
            double deviation = Math.Sqrt(sumSquares / (frames - 1) + 1e-7);
            for (int i = band; i < mel.Length; i += MelBands)
                features[i] = (float)(mel[i] / deviation);
        }
        features.AsSpan(mel.Length).Fill(1);
        return features;
    }
}
