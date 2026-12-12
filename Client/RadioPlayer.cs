using System.IO;
using NAudio.Wave;
using VoiceShared;
using NAudio.Wave.SampleProviders;

namespace VoiceClient;

/// <summary>
/// Odtwarza radio internetowe (strumień MP3 lub AAC) pod adresem ustawionym przez admina serwera. Adres może być
/// bezpośrednim strumieniem albo playlistą .m3u / .pls (wtedy bierzemy pierwszy adres strumienia z listy).
/// Odtwarzanie idzie przez bufor, więc chwilowe zacięcia sieci nie rwą dźwięku. Po zerwaniu strumienia próbuje wrócić.
/// Nie obsługuje Ogg/Vorbis ani HLS (.m3u8), bo Windows nie ma dla nich dekodera.
/// Dźwięk nie ma własnego urządzenia wyjściowego: trafia do wspólnego miksera silnika (jak głosy rozmówców), dzięki czemu
/// kasowanie echa widzi radio w sygnale odniesienia, a głośność główna i wyciszenie (deafen) działają na nie tak samo.
/// </summary>
public sealed class RadioPlayer : IDisposable
{
    const float DuckLevel = 0.3f;     // tyle głośności zostaje, gdy ktoś mówi na kanale
    const int MaxFailures = 5;        // tyle kolejnych nieudanych prób i rezygnujemy do następnego uruchomienia

    readonly Action<ISampleProvider> _add, _remove;   // podłączanie i odłączanie od miksera silnika
    CancellationTokenSource? _cts;
    string _url = "";
    volatile float _level;            // głośność docelowa (0..1) bez wyciszania
    volatile bool _duck;              // ktoś mówi: ściszamy radio
    volatile VolumeSampleProvider? _vol;
    DateTime _retryAfter;             // po wyczerpaniu prób następna dopiero po tym czasie (żeby nie męczyć serwera radia)
    float _cur = -1;                  // bieżąca głośność, zbliża się do docelowej (płynne ściszanie)
    System.Threading.Timer? _fade;

    public RadioPlayer(Action<ISampleProvider> addToMixer, Action<ISampleProvider> removeFromMixer) { _add = addToMixer; _remove = removeFromMixer; }

    public bool IsRunning => _cts is { IsCancellationRequested: false };

    /// <summary>Start (albo zmiana adresu). Gdy to samo już gra, nic nie robi.</summary>
    public void Start(string url, float level)
    {
        _level = level;
        if (_url == url && (IsRunning || DateTime.UtcNow < _retryAfter)) return;
        Stop();
        _url = url;
        var cts = _cts = new CancellationTokenSource();
        _fade = new System.Threading.Timer(_ => Fade(), null, 50, 50);
        _ = Task.Run(() => RunAsync(url, cts.Token));
    }

    /// <summary>Zmiana głośności działa od razu (bez czekania na zegar płynnego ściszania).</summary>
    public void SetLevel(float level)
    {
        _level = Math.Clamp(level, 0f, 1f);
        var v = _vol;
        if (v != null) { float t = Math.Clamp(_level * (_duck ? DuckLevel : 1f), 0f, 1f); _cur = t; v.Volume = t; }
    }
    public void SetDuck(bool duck) => _duck = duck;

    public void Stop()
    {
        // Radio milknie od razu: odpinamy je od miksera na wątku wywołującym (to szybkie).
        var v = _vol;
        if (v != null) { v.Volume = 0f; try { _remove(v); } catch { } }
        var cts = _cts;
        _cts = null; _url = ""; _retryAfter = default;
        _fade?.Dispose(); _fade = null;
        _vol = null; _cur = -1;
        // Cancel() wywołuje synchronicznie reader.Dispose(), które potrafi czekać na odczyt z sieci nawet kilka sekund.
        // Zrobione na wątku UI dawało zawieszenie przy wychodzeniu z kanału z radiem, więc idzie do puli wątków.
        if (cts != null) _ = Task.Run(() => { try { cts.Cancel(); } catch { } });
    }

    public void Dispose() => Stop();

    void Fade()
    {
        var v = _vol; if (v == null) return;
        float target = Math.Clamp(_level * (_duck ? DuckLevel : 1f), 0f, 1f);
        if (_cur < 0) _cur = target;
        _cur += Math.Clamp(target - _cur, -0.06f, 0.06f);
        v.Volume = _cur;
    }

    async Task RunAsync(string url, CancellationToken ct)
    {
        int failures = 0;
        while (!ct.IsCancellationRequested && failures < MaxFailures)
        {
            bool played = false;
            try { played = await PlayOnceAsync(url, ct); }
            catch (OperationCanceledException) { return; }
            catch { }
            failures = played ? 0 : failures + 1;
            try { await Task.Delay(TimeSpan.FromSeconds(played ? 2 : 5), ct); } catch { return; }
        }
        if (!ct.IsCancellationRequested) { _retryAfter = DateTime.UtcNow.AddSeconds(60); _cts?.Cancel(); }   // poddajemy się na minutę
    }

    /// <summary>Jedno połączenie ze strumieniem. Zwraca true, jeśli dźwięk zaczął grać (potem strumień się skończył lub zerwał).</summary>
    async Task<bool> PlayOnceAsync(string url, CancellationToken ct)
    {
        var stream = await RadioMeta.ResolveStreamUrlAsync(url, ct);
        if (stream == null || ct.IsCancellationRequested) return false;

        using var reader = new MediaFoundationReader(stream);
        using var reg = ct.Register(() => { try { reader.Dispose(); } catch { } });   // przerywa blokujący odczyt z sieci
        var buffer = new BufferedWaveProvider(reader.WaveFormat) { BufferDuration = TimeSpan.FromSeconds(10), ReadFully = true };

        // mikser silnika jest mono, 48 kHz, float: dopasowujemy kanały i częstotliwość próbkowania
        ISampleProvider sp = buffer.ToSampleProvider();
        if (sp.WaveFormat.Channels == 2) sp = new StereoToMonoSampleProvider(sp);
        else if (sp.WaveFormat.Channels != 1) throw new NotSupportedException("Nieobsługiwana liczba kanałów strumienia");
        if (sp.WaveFormat.SampleRate != VoiceEngine.Rate) sp = new WdlResamplingSampleProvider(sp, VoiceEngine.Rate);
        var vol = new VolumeSampleProvider(sp) { Volume = 0f };
        _cur = 0;

        bool started = false;
        try
        {
            var chunk = new byte[16384];
            while (!ct.IsCancellationRequested)
            {
                if (buffer.BufferLength - buffer.BufferedBytes < chunk.Length) { await Task.Delay(100, ct); continue; }   // bufor pełny: czekamy
                int n = await Task.Run(() => reader.Read(chunk, 0, chunk.Length), ct);
                if (n <= 0) break;                                    // strumień się skończył
                buffer.AddSamples(chunk, 0, n);
                if (!started && buffer.BufferedDuration > TimeSpan.FromSeconds(1.5)) { _vol = vol; _add(vol); started = true; }   // start po zebraniu zapasu
            }
        }
        finally
        {
            _vol = null;
            if (started) _remove(vol);
        }
        return started;
    }

    /// <summary>Tylko http i https (bez file://, ftp:// itp.).</summary>
    public static bool IsHttp(string s) => RadioMeta.IsHttp(s);
}
