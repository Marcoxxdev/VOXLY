using NAudio.Wave;

namespace VoiceClient;

/// <summary>
/// Miękki ogranicznik na wyjściu: przy głośności głównej powyżej 100% (i przy sumowaniu kilku głosów) zamiast twardego
/// obcinania dźwięku, które trzeszczy, łagodnie spłaszcza szczyty. Poniżej progu 0,8 nie zmienia sygnału.
/// </summary>
public sealed class SoftLimiter : ISampleProvider
{
    const float Knee = 0.8f;   // do tego poziomu sygnał przechodzi bez zmian
    readonly ISampleProvider _src;
    public SoftLimiter(ISampleProvider src) => _src = src;
    public WaveFormat WaveFormat => _src.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        int n = _src.Read(buffer, offset, count);
        for (int i = offset; i < offset + n; i++)
        {
            float x = buffer[i], a = MathF.Abs(x);
            if (a <= Knee) continue;
            float y = Knee + (1f - Knee) * MathF.Tanh((a - Knee) / (1f - Knee));   // płynnie dąży do 1,0
            buffer[i] = x < 0 ? -y : y;
        }
        return n;
    }
}
