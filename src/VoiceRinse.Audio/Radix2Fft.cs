using System.Numerics;

namespace VoiceRinse.Audio;

internal sealed class Radix2Fft
{
    private readonly Complex[] _roots;
    private readonly int[] _reversed;

    public Radix2Fft(int size)
    {
        if (!BitOperations.IsPow2(size))
            throw new ArgumentOutOfRangeException(nameof(size));

        _roots = Enumerable.Range(0, size / 2)
            .Select(i => Complex.FromPolarCoordinates(1, -Math.Tau * i / size)).ToArray();
        _reversed = new int[size];
        for (int i = 1; i < size; i++)
            _reversed[i] = (_reversed[i / 2] >> 1) | ((i & 1) * (size / 2));
    }

    public void Transform(Span<Complex> spectrum)
    {
        if (spectrum.Length != _reversed.Length)
            throw new ArgumentException("Invalid FFT size.", nameof(spectrum));

        for (int i = 0; i < spectrum.Length; i++)
        {
            int j = _reversed[i];
            if (i < j)
                (spectrum[i], spectrum[j]) = (spectrum[j], spectrum[i]);
        }

        for (int size = 2; size <= spectrum.Length; size *= 2)
        {
            int half = size / 2;
            int step = spectrum.Length / size;
            for (int start = 0; start < spectrum.Length; start += size)
            {
                for (int j = 0; j < half; j++)
                {
                    var even = spectrum[start + j];
                    var odd = spectrum[start + j + half] * _roots[j * step];
                    spectrum[start + j] = even + odd;
                    spectrum[start + j + half] = even - odd;
                }
            }
        }
    }
}
