using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace VoiceClient;

/// <summary>
/// Dźwięki powiadomień na wybranym urządzeniu wyjściowym. Kolejność wyboru dla każdego zdarzenia:
/// 1) własny plik użytkownika w folderze sounds (obok settings.json): nazwa_zdarzenia.wav lub .mp3,
/// 2) dźwięk wbudowany w program (Assets/Sounds/*.wav),
/// 3) prosty ton generowany w kodzie (gdyby brakło pliku).
/// </summary>
public static class SoundFx
{
    const int Rate = 44100;

    static readonly Dictionary<string, short[]> Sounds = new()
    {
        ["join"] = Tone((660, 70), (880, 120)),                                  // ktoś wszedł na Twój kanał
        ["leave"] = Tone((880, 70), (587, 130)),                                 // ktoś wyszedł z Twojego kanału
        ["rank"] = Tone((523, 80), (659, 80), (784, 80), (1047, 220)),           // przyznano Ci rangę
        ["lost"] = Tone((392, 150), (330, 150), (262, 300)),                     // utrata połączenia
        ["dm"] = Tone((988, 60), (1319, 120)),                                   // wiadomość prywatna
        ["ring"] = Tone((880, 120), (0, 50), (880, 120), (0, 50), (880, 120)),   // dzwonek rozmowy
    };

    // tony zastępcze dla zdarzeń, które mają pliki (używane tylko, gdyby pliku zabrakło)
    static readonly Dictionary<string, string> Fallback = new()
    {
        ["user_joined"] = "join", ["admin_joined"] = "join", ["connected"] = "join", ["welcome"] = "rank",
        ["user_left"] = "leave", ["admin_left"] = "leave", ["rank_removed"] = "leave",
        ["rank_assigned"] = "rank", ["connection_lost"] = "lost", ["high_ping"] = "lost",
        ["channel_switched"] = "dm", ["channel_created"] = "dm", ["channel_moved"] = "dm", ["channel_deleted"] = "leave",
    };

    /// <summary>Gotowy dźwięk: próbki float i format (stałe w pamięci, żeby nie czytać pliku przy każdym odtworzeniu).</summary>
    sealed record Clip(byte[] Data, WaveFormat Format);
    static readonly Dictionary<string, (DateTime Stamp, Clip? Clip)> Cache = new();
    static readonly object Gate = new();

    /// <summary>Folder na własne dźwięki użytkownika.</summary>
    public static string UserDir => Path.Combine(Path.GetDirectoryName(AppSettings.FilePathPublic)!, "sounds");

    /// <summary>Tworzy folder na własne dźwięki wraz z krótką instrukcją.</summary>
    public static void EnsureUserDir()
    {
        try
        {
            Directory.CreateDirectory(UserDir);
            var readme = Path.Combine(UserDir, "README.txt");
            if (!File.Exists(readme))
                File.WriteAllText(readme,
                    "Własne dźwięki VOXLY.\r\n" +
                    "Wrzuć tu plik .wav lub .mp3 o nazwie zdarzenia, aby zastąpić dźwięk wbudowany (zmiana działa od razu, bez restartu).\r\n" +
                    "Najlepiej WAV 16-bit 44,1 lub 48 kHz, do kilku sekund. Usuń plik, aby wrócić do dźwięku wbudowanego.\r\n\r\n" +
                    "Nazwy zdarzeń:\r\n" +
                    "  welcome            - Ty wchodzisz na serwer\r\n" +
                    "  connected          - ktoś wrócił po utracie połączenia (słyszą wszyscy)\r\n" +
                    "  connection_lost    - ktoś utracił połączenie (słyszą wszyscy)\r\n" +
                    "  user_joined        - użytkownik wszedł na Twój kanał\r\n" +
                    "  user_left          - użytkownik wyszedł z Twojego kanału\r\n" +
                    "  admin_joined       - Admin lub Channel Admin wszedł na Twój kanał\r\n" +
                    "  admin_left         - Admin lub Channel Admin wyszedł z Twojego kanału\r\n" +
                    "  channel_switched   - Ty zmieniasz kanał\r\n" +
                    "  channel_created    - Ty tworzysz kanał\r\n" +
                    "  channel_moved      - Ty przenosisz kanał\r\n" +
                    "  channel_deleted    - Ty usuwasz kanał\r\n" +
                    "  high_ping          - Twój ping przekroczył ustawiony próg (domyślnie 100 ms)\r\n" +
                    "  rank_assigned      - dostałeś rangę\r\n" +
                    "  rank_removed       - odebrano Ci rangę\r\n" +
                    "  dm                 - wiadomość prywatna\r\n" +
                    "  ring               - dzwonek rozmowy prywatnej\r\n",
                    new System.Text.UTF8Encoding(true));
        }
        catch { }
    }

    static Clip? ReadFloat(ISampleProvider src)
    {
        var fmt = WaveFormat.CreateIeeeFloatWaveFormat(src.WaveFormat.SampleRate, src.WaveFormat.Channels);
        var ms = new MemoryStream(); var buf = new float[fmt.SampleRate * fmt.Channels]; int n;
        long limit = (long)fmt.SampleRate * fmt.Channels * 10;   // dźwięki dłuższe niż 10 s są odrzucane
        while ((n = src.Read(buf, 0, buf.Length)) > 0)
        {
            var b = new byte[n * 4]; Buffer.BlockCopy(buf, 0, b, 0, b.Length); ms.Write(b, 0, b.Length);
            if (ms.Length / 4 > limit) return null;
        }
        return ms.Length == 0 ? null : new Clip(ms.ToArray(), fmt);
    }

    static Clip? LoadUser(string name)
    {
        foreach (var ext in new[] { ".wav", ".mp3" })
        {
            var path = Path.Combine(UserDir, name + ext);
            if (!File.Exists(path)) continue;
            var stamp = File.GetLastWriteTimeUtc(path);
            lock (Gate)
                if (Cache.TryGetValue(path, out var c) && c.Stamp == stamp) return c.Clip;
            Clip? clip = null;
            try { using var r = new AudioFileReader(path); clip = ReadFloat(r); } catch { }   // uszkodzony plik: wbudowany dźwięk
            lock (Gate) Cache[path] = (stamp, clip);
            if (clip != null) return clip;
        }
        return null;
    }

    static Clip? LoadBuiltIn(string name)
    {
        string key = "builtin:" + name;
        lock (Gate)
            if (Cache.TryGetValue(key, out var c)) return c.Clip;
        Clip? clip = null;
        try
        {
            using var st = typeof(SoundFx).Assembly.GetManifestResourceStream("Sounds/" + name + ".wav");
            if (st != null) { using var r = new WaveFileReader(st); clip = ReadFloat(r.ToSampleProvider()); }
        }
        catch { }
        lock (Gate) Cache[key] = (default, clip);
        return clip;
    }

    static short[]? ToneFor(string name)
    {
        if (Sounds.TryGetValue(name, out var t)) return t;
        return Fallback.TryGetValue(name, out var f) && Sounds.TryGetValue(f, out var t2) ? t2 : null;
    }

    static short[] Tone(params (double freq, double ms)[] notes)
    {
        var data = new List<short>();
        foreach (var (freq, ms) in notes)
        {
            int n = (int)(Rate * ms / 1000);
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)Rate;
                // krótkie narastanie i wyciszanie, żeby dźwięk nie "trzaskał"
                double env = Math.Min(1.0, i / (Rate * 0.006)) * Math.Min(1.0, (n - i) / (Rate * 0.03));
                double v = freq <= 0 ? 0 : Math.Sin(2 * Math.PI * freq * t) + 0.25 * Math.Sin(4 * Math.PI * freq * t);
                data.Add((short)(v * env * 0.3 * short.MaxValue / 1.25));
            }
        }
        return data.ToArray();
    }

    public static void Play(string name, int device, float volume)
    {
        try
        {
            var clip = LoadUser(name) ?? LoadBuiltIn(name);
            RawSourceWaveStream raw;
            if (clip != null) raw = new RawSourceWaveStream(new MemoryStream(clip.Data), clip.Format);
            else
            {
                var samples = ToneFor(name);
                if (samples == null) return;
                var bytes = new byte[samples.Length * 2];
                Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
                raw = new RawSourceWaveStream(new MemoryStream(bytes), new WaveFormat(Rate, 16, 1));
            }
            var vol = new VolumeSampleProvider(raw.ToSampleProvider()) { Volume = Math.Clamp(volume, 0f, 1f) };
            var wo = new WaveOutEvent { DeviceNumber = device };
            wo.PlaybackStopped += (_, _) => { wo.Dispose(); raw.Dispose(); };
            wo.Init(vol);
            wo.Play();
        }
        catch { /* brak urządzenia wyjściowego: pomijamy dźwięk */ }
    }
}
