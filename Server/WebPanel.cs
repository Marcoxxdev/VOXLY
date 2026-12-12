using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>Wywołanie API (po uwierzytelnieniu), wykonywane w głównym wątku serwera. Path = segmenty po /api/.</summary>
sealed record ApiCall(string Method, string[] Path, Dictionary<string, string> Query, JsonElement Body, string Ip);
sealed record ApiResult(int Status, object? Data = null);

/// <summary>
/// Panel WWW: mały serwer HTTP wbudowany w serwer głosowy (HttpListener, bez dodatkowych bibliotek).
/// Dostęp: hasło panelu (WebPanelPassword) -> token sesji (Authorization: Bearer). Przed internetem postaw HTTPS (reverse proxy).
/// Operacje na stanie serwera są kolejkowane i wykonywane w głównym wątku (Pump), więc nie ma wyścigów z częścią głosową.
/// </summary>
sealed class WebPanel : IDisposable
{
    readonly HttpListener _http = new();
    readonly byte[] _passHash;
    readonly Func<ApiCall, ApiResult> _handle;
    readonly Action<string> _log;
    readonly ConcurrentQueue<Action> _queue = new();
    readonly object _gate = new();
    readonly Dictionary<string, DateTime> _tokens = new();
    readonly Dictionary<string, (int Fails, DateTime LockedUntil)> _fails = new();
    readonly string _prefix;
    readonly IPAddress? _onlyLocal;   // null = każdy adres; inaczej tylko połączenia na ten adres lokalny (loopback = dowolny adres loopback)
    bool _stopping;

    static readonly JsonSerializerOptions Js = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    const int MaxBody = 65536, MaxSessions = 30, MaxFails = 5;
    static readonly TimeSpan SessionIdle = TimeSpan.FromHours(8), LockTime = TimeSpan.FromMinutes(5);

    public WebPanel(int port, string bind, string password, Func<ApiCall, ApiResult> handle, Action<string> log)
    {
        _passHash = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        _handle = handle; _log = log;
        // HttpListener dopasowuje nagłówek Host do prefiksu (localhost, 127.0.0.1 i domena z reverse proxy to różne Host), więc nasłuchujemy
        // na wszystkich adresach, a ograniczenie do wskazanego adresu (domyślnie 127.0.0.1) wymuszamy sami przy każdym połączeniu.
        bool all = bind is "0.0.0.0" or "*" or "+" or "";
        _onlyLocal = all ? null : bind.Equals("localhost", StringComparison.OrdinalIgnoreCase) ? IPAddress.Loopback : IPAddress.TryParse(bind, out var ip) ? ip : IPAddress.Loopback;
        _prefix = $"http://+:{port}/";
        _http.Prefixes.Add(_prefix);
    }

    public bool Start()
    {
        try { _http.Start(); }
        catch (Exception ex) { _log($"Panel WWW nie wystartował ({_prefix}): {ex.Message}"); return false; }
        Task.Run(Loop);
        return true;
    }

    /// <summary>Wołać w pętli głównej serwera: wykonuje zakolejkowane operacje API.</summary>
    public void Pump() { while (_queue.TryDequeue(out var a)) a(); }

    public void Dispose() { _stopping = true; try { _http.Close(); } catch { } }

    async Task Loop()
    {
        while (!_stopping && _http.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await _http.GetContextAsync(); }
            catch { if (_stopping) return; continue; }
            _ = Task.Run(() => Serve(ctx));
        }
    }

    Task<T> OnMain<T>(Func<T> f)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Enqueue(() => { try { tcs.SetResult(f()); } catch (Exception e) { tcs.SetException(e); } });
        return tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    static string ClientIp(HttpListenerRequest req)
    {
        var ip = req.RemoteEndPoint?.Address;
        // za reverse proxy (localhost) bierzemy prawdziwy adres z X-Forwarded-For
        if (ip != null && IPAddress.IsLoopback(ip) && req.Headers["X-Forwarded-For"] is { Length: > 0 } xff)
            return xff.Split(',')[0].Trim();
        return ip?.ToString() ?? "?";
    }

    async Task Serve(HttpListenerContext ctx)
    {
        var req = ctx.Request; var res = ctx.Response;
        try
        {
            res.Headers["X-Content-Type-Options"] = "nosniff";
            res.Headers["X-Frame-Options"] = "DENY";
            res.Headers["Referrer-Policy"] = "no-referrer";
            string path = req.Url?.AbsolutePath ?? "/";
            bool api = path.StartsWith("/api/");

            if (api)
            {
                // nagłówki CORS także dla odmów: inaczej przeglądarka ukrywa przyczynę (pokazałoby się tylko "brak połączenia")
                res.Headers["Access-Control-Allow-Origin"] = "*";     // autoryzacja tokenem w nagłówku (nie ciasteczka), więc wiele serwerów z jednej strony jest bezpieczne
                res.Headers["Access-Control-Allow-Headers"] = "Authorization, Content-Type";
                res.Headers["Access-Control-Allow-Methods"] = "GET, POST, PUT, DELETE, OPTIONS";
                res.Headers["Access-Control-Allow-Private-Network"] = "true";   // strona z internetu -> panel w sieci prywatnej (Chrome)
                res.Headers["Cache-Control"] = "no-store";
                if (req.HttpMethod == "OPTIONS") { res.StatusCode = 204; res.Close(); return; }
            }

            if (_onlyLocal != null)
            {
                var local = req.LocalEndPoint?.Address;
                bool ok = local != null && (IPAddress.IsLoopback(_onlyLocal) ? IPAddress.IsLoopback(local) : local.Equals(_onlyLocal) || (local.IsIPv4MappedToIPv6 && local.MapToIPv4().Equals(_onlyLocal)));
                if (!ok)   // panel dostępny tylko na wskazanym adresie (WebPanelBind); strona dostaje 403 bez treści, API czytelny kod
                {
                    if (api) Json(res, 403, new { error = "LocalOnly" });
                    else { res.StatusCode = 403; res.ContentLength64 = 0; res.Close(); }
                    return;
                }
            }

            if (api) { await Api(req, res, path); return; }
            if (req.HttpMethod != "GET" && req.HttpMethod != "HEAD") { Text(res, 405, "text/plain", "405"); return; }
            res.Headers["Content-Security-Policy"] = "default-src 'self'; connect-src *; img-src 'self' data:; style-src 'self'; script-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            res.Headers["Cache-Control"] = "no-cache";
            switch (path)
            {
                case "/": case "/index.html": Text(res, 200, "text/html; charset=utf-8", WebAssets.Index); break;
                case "/app.js": Text(res, 200, "application/javascript; charset=utf-8", WebAssets.Js); break;
                case "/style.css": Text(res, 200, "text/css; charset=utf-8", WebAssets.Css); break;
                case "/favicon.svg": Text(res, 200, "image/svg+xml", WebAssets.Favicon); break;
                default: Text(res, 404, "text/plain", "404"); break;
            }
        }
        catch (Exception ex)
        {
            try { Json(res, ex is TimeoutException ? 503 : 500, new { error = ex is TimeoutException ? "Busy" : "ServerError" }); } catch { }
            // żądania odrzucone już przez HttpListener (np. POST bez Content-Length -> 411) i zerwane połączenia nie trafiają do logu
            if (ex is not (TimeoutException or NullReferenceException or ObjectDisposedException or HttpListenerException or IOException)) _log("Panel WWW błąd: " + ex.Message);
        }
    }

    async Task Api(HttpListenerRequest req, HttpListenerResponse res, string path)
    {
        string ip = ClientIp(req);
        var seg = path[5..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        JsonElement body = default;
        if (req.HasEntityBody)
        {
            if (req.ContentLength64 > MaxBody) { Json(res, 413, new { error = "TooLarge" }); return; }
            using var ms = new MemoryStream();
            var buf = new byte[4096]; int n;
            while ((n = await req.InputStream.ReadAsync(buf)) > 0) { ms.Write(buf, 0, n); if (ms.Length > MaxBody) { Json(res, 413, new { error = "TooLarge" }); return; } }
            if (ms.Length > 0)
            {
                try { body = JsonDocument.Parse(ms.ToArray()).RootElement.Clone(); }
                catch { Json(res, 400, new { error = "BadJson" }); return; }
            }
        }

        if (seg.Length == 1 && seg[0] == "login" && req.HttpMethod == "POST") { await Login(res, ip, body); return; }

        string? token = req.Headers["Authorization"] is { } h && h.StartsWith("Bearer ") ? h[7..].Trim() : null;
        if (!ValidToken(token)) { Json(res, 401, new { error = "Unauthorized" }); return; }
        if (seg.Length == 1 && seg[0] == "logout" && req.HttpMethod == "POST") { lock (_gate) _tokens.Remove(token!); Json(res, 200, new { ok = true }); return; }

        var query = new Dictionary<string, string>();
        foreach (var k in req.QueryString.AllKeys) if (k != null) query[k] = req.QueryString[k] ?? "";
        var call = new ApiCall(req.HttpMethod, seg, query, body, ip);
        var result = await OnMain(() => _handle(call));
        Json(res, result.Status, result.Data ?? new { ok = true });
    }

    async Task Login(HttpListenerResponse res, string ip, JsonElement body)
    {
        lock (_gate)
        {
            if (_fails.TryGetValue(ip, out var f) && f.LockedUntil > DateTime.UtcNow)
            {
                int wait = (int)(f.LockedUntil - DateTime.UtcNow).TotalSeconds + 1;
                res.Headers["Retry-After"] = wait.ToString();
                Json(res, 429, new { error = "Locked", retryAfter = wait });
                return;
            }
        }
        string pwd = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("password", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
        bool ok = CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(pwd)), _passHash);
        if (!ok)
        {
            await Task.Delay(400);   // spowalnia zgadywanie
            lock (_gate)
            {
                var cur = _fails.TryGetValue(ip, out var f) ? f : (0, DateTime.MinValue);
                int n = cur.Item1 + 1;
                _fails[ip] = n >= MaxFails ? (0, DateTime.UtcNow + LockTime) : (n, DateTime.MinValue);
                if (_fails.Count > 1000) _fails.Clear();
                if (n >= MaxFails) _log($"Panel WWW: zablokowano logowanie z {ip} na 5 minut (zbyt wiele błędnych haseł)");
            }
            Json(res, 401, new { error = "BadPassword" });
            return;
        }
        string tok = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        lock (_gate)
        {
            _fails.Remove(ip);
            var now = DateTime.UtcNow;
            foreach (var k in _tokens.Where(kv => kv.Value < now).Select(kv => kv.Key).ToList()) _tokens.Remove(k);
            while (_tokens.Count >= MaxSessions) _tokens.Remove(_tokens.OrderBy(kv => kv.Value).First().Key);
            _tokens[tok] = now + SessionIdle;
        }
        _log($"Panel WWW: zalogowano z {ip}");
        Json(res, 200, new { token = tok });
    }

    bool ValidToken(string? t)
    {
        if (string.IsNullOrEmpty(t)) return false;
        lock (_gate)
        {
            if (!_tokens.TryGetValue(t, out var exp) || exp < DateTime.UtcNow) { _tokens.Remove(t); return false; }
            _tokens[t] = DateTime.UtcNow + SessionIdle;   // sesja wygasa po 8 h bezczynności
            return true;
        }
    }

    static void Json(HttpListenerResponse res, int status, object data) =>
        Text(res, status, "application/json; charset=utf-8", JsonSerializer.Serialize(data, Js));

    static void Text(HttpListenerResponse res, int status, string type, string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        res.StatusCode = status; res.ContentType = type; res.ContentLength64 = bytes.Length;
        res.OutputStream.Write(bytes, 0, bytes.Length);
        res.Close();
    }
}
