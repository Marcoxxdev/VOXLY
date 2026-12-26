using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VoiceShared;

/// <summary>
/// Wspólne dla klienta i serwera: wyciąganie adresu strumienia z playlisty (.m3u / .pls) oraz odczyt "RDS" radia,
/// czyli nazwy stacji i aktualnie granego utworu z metadanych ICY (Icecast / Shoutcast).
/// </summary>
public static class RadioMeta
{
    static readonly HttpClient Http = CreateHttp();
    static HttpClient CreateHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("VOXLY-radio/1.0");
        return h;
    }

    /// <summary>Aktualnie nadawane: nazwa stacji i tytuł (każde może być puste).</summary>
    /// <param name="Note">Krótka diagnoza, skąd wzięły się dane (trafia do logu serwera).</param>
    public sealed record Now(string Station, string Title, string Note = "");

    /// <summary>Jedna stacja z playlisty: nazwa (może być pusta) i adres (strumień albo kolejna playlista).</summary>
    public sealed record Station(string Name, string Url);

    static readonly Regex PlsFile = new(@"^\s*File(\d+)\s*=\s*(\S+)\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);
    static readonly Regex PlsTitle = new(@"^\s*Title(\d+)\s*=\s*(.*?)\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);

    /// <summary>
    /// Wczytuje listę stacji z adresu: bezpośredni strumień daje jedną stację, playlista .m3u (nazwy z #EXTINF) albo .pls (Title1=...)
    /// daje wszystkie wpisy (do 200). Playlista bez żadnego wpisu jest traktowana jak pojedynczy strumień.
    /// </summary>
    public static async Task<List<Station>> ReadStationsAsync(string url, CancellationToken ct)
    {
        if (!IsHttp(url)) return new();
        using var resp = await Http.SendAsync(new HttpRequestMessage(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        string final = resp.RequestMessage?.RequestUri?.ToString() ?? url;
        string type = (resp.Content.Headers.ContentType?.MediaType ?? "").ToLowerInvariant();
        string path = new Uri(final).AbsolutePath.ToLowerInvariant();
        bool playlistType = type.Contains("mpegurl") || type.Contains("scpls") || type.Contains("pls") || type.StartsWith("text/");
        bool playlistExt = path.EndsWith(".m3u") || path.EndsWith(".pls");
        bool streamType = type.StartsWith("audio/") && !playlistType || type == "application/ogg" || type.Contains("aac");
        if ((streamType && !playlistExt) || (!playlistType && !playlistExt)) return new() { new Station("", final) };   // to strumień

        var buf = new byte[262144]; int len = 0, n;
        using (var st = await resp.Content.ReadAsStreamAsync(ct))
            while (len < buf.Length && (n = await st.ReadAsync(buf.AsMemory(len, buf.Length - len), ct)) > 0) len += n;
        string text = Encoding.UTF8.GetString(buf, 0, len);

        var list = new List<Station>();
        if (PlsFile.IsMatch(text))   // .pls: File1=..., Title1=...
        {
            var titles = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match m in PlsTitle.Matches(text)) titles[m.Groups[1].Value] = m.Groups[2].Value;
            foreach (Match m in PlsFile.Matches(text))
                if (IsHttp(m.Groups[2].Value) && list.Count < 200)
                    list.Add(new Station(Clean(titles.GetValueOrDefault(m.Groups[1].Value) ?? "", 60), m.Groups[2].Value));
        }
        else   // .m3u: opcjonalne linie #EXTINF:czas,Nazwa przed adresem
        {
            string? name = null;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase)) { int c = line.LastIndexOf(','); name = c >= 0 ? line[(c + 1)..].Trim() : null; continue; }
                if (line[0] == '#') continue;
                if (IsHttp(line) && list.Count < 200) { list.Add(new Station(Clean(name ?? "", 60), line)); name = null; }
            }
        }
        if (list.Count == 0) list.Add(new Station("", url));   // pusta lub nieznana playlista: próbujemy odtworzyć adres wprost
        return list;
    }

    /// <summary>Tylko http i https (bez file://, ftp:// itp.).</summary>
    public static bool IsHttp(string s) =>
        Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    static readonly Regex PlsLine = new(@"^\s*File\d+\s*=\s*(\S+)\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);
    // tytuł bywa w apostrofach lub cudzysłowach, a końcowy średnik czasem go brakuje
    static readonly Regex StreamTitle = new(@"StreamTitle\s*=\s*(?:'(.*?)'\s*(?:;|$|\0)|""(.*?)""\s*(?:;|$|\0))", RegexOptions.Singleline);
    static readonly Regex Body = new(@"<body[^>]*>(.*?)</body>", RegexOptions.Singleline | RegexOptions.IgnoreCase);

    /// <summary>Zwraca adres strumienia: jeśli podany adres to playlista (.m3u/.pls), wyciąga z niej pierwszy adres http(s).</summary>
    public static async Task<string?> ResolveStreamUrlAsync(string url, CancellationToken ct, int depth = 0)
    {
        if (depth > 2 || !IsHttp(url)) return null;
        using var resp = await Http.SendAsync(new HttpRequestMessage(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        string final = resp.RequestMessage?.RequestUri?.ToString() ?? url;
        string type = (resp.Content.Headers.ContentType?.MediaType ?? "").ToLowerInvariant();
        string path = new Uri(final).AbsolutePath.ToLowerInvariant();

        bool playlistType = type.Contains("mpegurl") || type.Contains("scpls") || type.Contains("pls") || type.StartsWith("text/");
        bool playlistExt = path.EndsWith(".m3u") || path.EndsWith(".pls");
        bool streamType = type.StartsWith("audio/") && !playlistType || type == "application/ogg" || type.Contains("aac");
        if (streamType && !playlistExt) return final;     // to już strumień
        if (!playlistType && !playlistExt) return final;  // nieznany typ: próbujemy wprost

        // playlista: czytamy najwyżej 64 KB
        var buf = new byte[65536]; int len = 0, n;
        using (var st = await resp.Content.ReadAsStreamAsync(ct))
            while (len < buf.Length && (n = await st.ReadAsync(buf.AsMemory(len, buf.Length - len), ct)) > 0) len += n;
        string text = Encoding.UTF8.GetString(buf, 0, len);

        string? next = null;
        var m = PlsLine.Match(text);
        if (m.Success) next = m.Groups[1].Value;
        else
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length > 0 && line[0] != '#' && IsHttp(line)) { next = line; break; }
            }
        if (next == null) return null;
        var lower = next.ToLowerInvariant();
        return lower.Contains(".m3u") || lower.Contains(".pls") ? await ResolveStreamUrlAsync(next, ct, depth + 1) : next;
    }

    /// <summary>
    /// Ustala, co aktualnie nadaje radio. Kolejno: metadane ICY w strumieniu (nazwa stacji z nagłówków, tytuł z bloków metadanych),
    /// a gdy strumień nie podaje tytułu: status Icecast (/status-json.xsl) i Shoutcast (/7.html).
    /// Zwraca to, co udało się ustalić (pola mogą być puste), wraz z krótką diagnozą w polu Note.
    /// </summary>
    public static async Task<Now> ReadNowAsync(string streamUrl, CancellationToken ct)
    {
        string station = "", title = "", note;
        using (var req = new HttpRequestMessage(HttpMethod.Get, streamUrl))
        {
            req.Headers.TryAddWithoutValidation("Icy-MetaData", "1");
            using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();

            string Header(string name) => resp.Headers.TryGetValues(name, out var v) ? v.FirstOrDefault() ?? "" : "";
            station = Clean(Header("icy-name"), 60);
            if (station.Length == 0) station = Clean(Header("ice-name"), 60);

            if (!int.TryParse(Header("icy-metaint"), out int metaint) || metaint is <= 0 or > 65536)
                note = "strumień nie podaje icy-metaint (brak metadanych w strumieniu)";
            else
            {
                note = $"icy-metaint={metaint}, bloki metadanych puste";
                try
                {
                    using var st = await resp.Content.ReadAsStreamAsync(ct);
                    var skip = new byte[4096]; var one = new byte[1];
                    for (int round = 0; round < 6 && title.Length == 0; round++)   // pierwsze bloki bywają puste: sprawdzamy do sześciu
                    {
                        for (int left = metaint; left > 0;)
                        {
                            int n = await st.ReadAsync(skip.AsMemory(0, Math.Min(skip.Length, left)), ct);
                            if (n <= 0) throw new EndOfStreamException();
                            left -= n;
                        }
                        await st.ReadExactlyAsync(one, ct);
                        int len = one[0] * 16;
                        if (len == 0) continue;
                        var meta = new byte[len];
                        await st.ReadExactlyAsync(meta, ct);
                        string text = Decode(meta);
                        var m = StreamTitle.Match(text);
                        if (m.Success) { title = Clean(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, 120); if (title.Length == 0) note = "StreamTitle jest pusty"; }
                        else note = "blok metadanych bez StreamTitle: " + Clean(text, 60);
                    }
                    if (title.Length > 0) note = "metadane ICY w strumieniu";
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { note += " (" + ex.GetType().Name + ")"; }
            }
        }

        if (title.Length == 0)   // strumień nie podał tytułu: pytamy o status serwera strumieniującego
        {
            var (fs, ft, fn) = await FromStatusPagesAsync(streamUrl, ct);
            if (ft.Length > 0) { title = ft; note += "; tytuł ze statusu serwera (" + fn + ")"; }
            if (station.Length == 0) station = fs;
        }
        return new Now(station, title, note);
    }

    /// <summary>Tytuł ze stron statusu: Icecast (status-json.xsl) albo Shoutcast (7.html). Każda próba ma własny, krótki limit czasu.</summary>
    static async Task<(string Station, string Title, string Source)> FromStatusPagesAsync(string streamUrl, CancellationToken ct)
    {
        if (!Uri.TryCreate(streamUrl, UriKind.Absolute, out var u)) return ("", "", "");
        string origin = u.GetLeftPart(UriPartial.Authority);
        string mount = u.AbsolutePath;

        try   // Icecast
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(TimeSpan.FromSeconds(5));
            var json = await Http.GetStringAsync(origin + "/status-json.xsl", cts.Token);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("icestats", out var stats) && stats.TryGetProperty("source", out var src))
            {
                var list = src.ValueKind == JsonValueKind.Array ? src.EnumerateArray().ToList() : new List<JsonElement> { src };
                var pick = list.FirstOrDefault(e => Str(e, "listenurl").EndsWith(mount, StringComparison.OrdinalIgnoreCase));
                if (pick.ValueKind != JsonValueKind.Object) pick = list.FirstOrDefault();
                if (pick.ValueKind == JsonValueKind.Object)
                {
                    string title = Str(pick, "title"), artist = Str(pick, "artist");
                    if (title.Length == 0) title = Str(pick, "yp_currently_playing");
                    if (artist.Length > 0 && title.Length > 0 && !title.Contains(artist, StringComparison.OrdinalIgnoreCase)) title = artist + " - " + title;
                    return (Clean(Str(pick, "server_name"), 60), Clean(title, 120), "Icecast");
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { }

        try   // Shoutcast
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(TimeSpan.FromSeconds(5));
            using var req = new HttpRequestMessage(HttpMethod.Get, origin + "/7.html");
            req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (VOXLY)");   // Shoutcast v1 wpuszcza tylko przeglądarki
            using var resp = await Http.SendAsync(req, cts.Token);
            resp.EnsureSuccessStatusCode();
            var m = Body.Match(await resp.Content.ReadAsStringAsync(cts.Token));
            if (m.Success)
            {
                var parts = m.Groups[1].Value.Split(',');   // aktualnie, status, szczyt, maks., unikalni, bitrate, tytuł (może zawierać przecinki)
                if (parts.Length >= 7) return ("", Clean(System.Net.WebUtility.HtmlDecode(string.Join(",", parts.Skip(6))), 120), "Shoutcast");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { }
        return ("", "", "");
    }

    static string Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    /// <summary>Metadane ICY są zwykle w UTF-8, a w starszych stacjach w Latin-1.</summary>
    static string Decode(byte[] b)
    {
        try { return new UTF8Encoding(false, true).GetString(b); }
        catch { return Encoding.Latin1.GetString(b); }
    }

    static string Clean(string s, int max)
    {
        s = new string(s.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return s.Length > max ? s[..max] : s;
    }
}
