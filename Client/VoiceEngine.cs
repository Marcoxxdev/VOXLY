using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Concentus.Enums;
using Concentus.Structs;
using LiteNetLib;
using LiteNetLib.Utils;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using VoiceShared;

namespace VoiceClient;

/// <summary>Sieć + audio: mikrofon -> Opus -> AES-GCM -> UDP i odwrotnie (osobny dekoder i bufor na każdego rozmówcę).</summary>
public sealed class VoiceEngine : IDisposable
{
    public const int Rate = 48000, Frame = 960;   // ramka 20 ms

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    public event Action<List<ChannelInfo>, List<UserInfo>>? StateChanged;
    public event Action<int>? Connected;
    public event Action<string>? Disconnected;
    public event Action<int, string>? ChatReceived;
    public event Action<bool, bool>? AdminResult;   // (ok, serwer wymaga hasła)
    public event Action<string, string>? Error;   // (kod błędu, argument) - tłumaczy Loc.ServerError
    public event Action<int, string, string>? DmReceived;       // (id nadawcy, nick, tekst)
    public event Action<int, string>? CallIncoming;            // (id dzwoniącego, nick)
    public event Action<int, bool>? CallReplied;               // (id adresata, przyjął?)
    public event Action<int>? CallEnded;                       // rozmówca zakończył rozmowę / anulował dzwonienie
    public event Action<List<RankDef>>? RankDefsReceived;          // własne rangi z serwera (nazwa, kolor, uprawnienia)
    public event Action<int, byte[]>? AvatarImageReceived;        // własny awatar innej osoby (id, spakowane piksele; puste = usunięty)
    public event Action<Dictionary<int, string>>? GamesChanged;   // kto w co gra (id użytkownika -> nazwa gry)
    public event Action<string, int>? RadioChanged;           // adres radia (pusty = brak) i id kanału, na którym gra
    public event Action<List<(int Id, int Ping, int Secs)>>? UserStatsReceived;   // ping i czas online wszystkich użytkowników (z serwera)
    public event Action<Dictionary<int, string>>? ChannelDescsChanged;   // opisy kanałów (id kanału -> tekst)
    public event Action<string, int, int, string>? RadioConfigChanged;   // (skonfigurowany adres, numer stacji, liczba stacji, nazwa bieżącej stacji)
    public event Action<string, string>? RadioNowChanged;     // (nazwa stacji, bieżący utwór) odczytane przez serwer z metadanych radia
    public event Action<byte, int>? UserEventReceived;        // (rodzaj: 1 = utrata połączenia, 2 = powrót; id użytkownika)
    public event Action<int, string, int>? ServerInfoChanged;   // (limit użytkowników, wersja serwera, limit znaków opisu kanału)
    public event Action<List<LogInfo>>? LogListReceived;       // dziennik zdarzeń (Admin)
    public event Action<LogInfo>? LogEntryReceived;            // nowy wpis dziennika na żywo
    public event Action<string>? TitleChanged;                 // własna nazwa listy kanałów (pusta = domyślna)
    public event Action<List<ClientInfo>>? ClientsChanged;   // rejestr klientów (tylko dla Admina, po WatchClients)

    public AppSettings Settings { get; }
    public bool MicMuted { get; set; }
    public bool Deafened { get; set; }
    public float MicLevel { get; private set; }
    public const int NoWhisper = -2;
    /// <summary>Klawisze szeptu: (kod klawisza, ID odbiorcy; -1 = niedostępny).</summary>
    public volatile (int Key, int UserId)[] Whispers = Array.Empty<(int, int)>();
    /// <summary>NoWhisper = klawisz szeptu nie jest wciśnięty; -1 = odbiorca niedostępny; inaczej ID odbiorcy.</summary>
    public int WhisperTarget { get; private set; } = NoWhisper;
    public bool WhisperSupported { get; private set; }
    ushort _wseq;
    bool _afterWhisper;
    int _quiet;
    long _whisperUntil;
    public int MyId { get; private set; }
    /// <summary>Limit znaków opisu kanału ustawiony na serwerze (starszy serwer: domyślny).</summary>
    public int ChannelDescMax { get; private set; } = Wire.DefaultChannelDesc;
    public bool IsConnected { get; private set; }
    public int Ping => _net?.FirstPeer?.Ping ?? 0;
    /// <summary>
    /// Utrata pakietów głosu w % (ostatnie kilka sekund, liczona z numerów kolejnych pakietów od serwera). Gdy nikt nie mówi
    /// i brak próbek, zwraca wartość z LiteNetLib (utracone pakiety niezawodne), więc nie skacze do zera.
    /// </summary>
    public float Loss
    {
        get
        {
            double total = _rxTotal, lost = _rxLost;
            if (total >= 40) return (float)(100.0 * lost / total);
            return _net?.FirstPeer?.Statistics.PacketLossPercent ?? 0;
        }
    }
    double _rxTotal, _rxLost;
    /// <summary>Wołane co ok. 0,5 s: stare próbki tracą wagę (okno ok. 5 s).</summary>
    public void DecayLoss() { _rxTotal *= 0.9; _rxLost *= 0.9; }

    NetManager? _net;
    EventBasedNetListener? _listener;
    volatile bool _closing;
    string _nick = "", _password = "";
    ECDiffieHellman? _ecdh;
    AesGcm? _ctl;                       // klucz sesji sterowania (ECDH)
    readonly object _ctlLock = new();
    AesGcm? _txAes, _rxAes;             // klucz głosu wydany przez serwer

    // audio
    WaveInEvent? _in;
    WaveOutEvent? _out;
    MixingSampleProvider? _mixer;
    VolumeSampleProvider? _volume;
    readonly List<ISampleProvider> _extraOut = new();   // dodatkowe źródła dźwięku (radio): dołączane do miksera po każdym restarcie audio
    EchoDuck? _duck;                     // redukcja echa
    FarTap? _tap;                        // sygnał odniesienia dla AEC
    NoiseSuppressor? _ns;
    EchoCanceller? _aec;
    bool _nsWas, _aecWas;
    readonly float[] _fbuf = new float[Frame];
    OpusEncoder? _enc;
    readonly short[] _frame = new short[Frame];
    int _fill;
    readonly byte[] _opusBuf = new byte[1000];
    readonly NetDataWriter _wtx = new();
    ushort _seq;
    int _hang;
    long _lastTx;
    readonly ConcurrentDictionary<int, Voice> _voices = new();

    // Test mikrofonu: własny głos wraca do słuchawek po przejściu przez kodek Opus (tak, jak słyszą Cię inni).
    // Głośność poszczególnych rozmówców (tylko lokalnie): ID użytkownika -> mnożnik (0 = wyciszony, 1 = 100 %).
    readonly ConcurrentDictionary<int, float> _gains = new();
    public void SetUserGain(int userId, float gain)
    {
        _gains[userId] = gain;
        if (_voices.TryGetValue(userId, out var v)) v.Gate.Gain = gain;
    }

    volatile bool _loopback;
    Voice? _loop;
    public bool Loopback { get => _loopback; set => _loopback = value; }

    public VoiceEngine(AppSettings s) => Settings = s;

    // ---------- urządzenia ----------
    public static List<string> InputDevices()
    {
        var l = new List<string> { Loc.T("default_device") };
        for (int i = 0; i < WaveInEvent.DeviceCount; i++) l.Add(WaveInEvent.GetCapabilities(i).ProductName);
        return l;
    }
    public static List<string> OutputDevices()
    {
        var l = new List<string> { Loc.T("default_device") };
        for (int i = 0; i < WaveOut.DeviceCount; i++) l.Add(WaveOut.GetCapabilities(i).ProductName);
        return l;
    }
    // Windows zmienia nazwy urządzeń po ponownym podłączeniu (np. "(USB Audio)" -> "(2- USB Audio)") i obcina je do 31 znaków,
    // więc szukamy dokładnie, a potem po nazwie znormalizowanej (bez numeru "2- ") i po wspólnym początku.
    static string NormName(string n) => System.Text.RegularExpressions.Regex.Replace(n ?? "", @"\(\d+- ", "(").Trim().ToLowerInvariant();
    static int FindDevice(string name, int count, Func<int, string> nameOf)
    {
        if (string.IsNullOrEmpty(name)) return -1;
        for (int i = 0; i < count; i++) if (nameOf(i) == name) return i;
        string want = NormName(name);
        for (int i = 0; i < count; i++) if (NormName(nameOf(i)) == want) return i;
        for (int i = 0; i < count; i++)
        {
            string have = NormName(nameOf(i)); int n = Math.Min(have.Length, want.Length);
            if (n >= 12 && have[..n] == want[..n]) return i;
        }
        return -1;
    }
    static int IndexIn(string name) => FindDevice(name, WaveInEvent.DeviceCount, i => WaveInEvent.GetCapabilities(i).ProductName);
    static int IndexOut(string name) => FindDevice(name, WaveOut.DeviceCount, i => WaveOut.GetCapabilities(i).ProductName);

    static string DefaultIds(NAudio.CoreAudioApi.DataFlow flow)
    {
        try
        {
            using var en = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            string a = "", b = "";
            try { using var d = en.GetDefaultAudioEndpoint(flow, NAudio.CoreAudioApi.Role.Multimedia); a = d.ID; } catch { }
            try { using var d = en.GetDefaultAudioEndpoint(flow, NAudio.CoreAudioApi.Role.Communications); b = d.ID; } catch { }
            return a + "|" + b;
        }
        catch { return ""; }
    }
    // "klucz" urządzenia: zmienia się, gdy wybrane urządzenie znika, wraca albo zmienia się urządzenie domyślne
    string InKey() => Settings.MicDevice.Length == 0 ? "default:" + DefaultIds(NAudio.CoreAudioApi.DataFlow.Capture) : "dev:" + IndexIn(Settings.MicDevice) + ":" + Settings.MicDevice;
    string OutKey() => Settings.SpeakerDevice.Length == 0 ? "default:" + DefaultIds(NAudio.CoreAudioApi.DataFlow.Render) : "dev:" + IndexOut(Settings.SpeakerDevice) + ":" + Settings.SpeakerDevice;

    string _inKey = "", _outKey = "";
    long _lastMicAt, _lastRecover;
    volatile bool _audioDead;
    bool _micErrShown, _spkErrShown;
    public event Action? AudioDevicesChanged;     // urządzenia audio zostały ponownie uruchomione (UI odświeża listy)

    /// <summary>
    /// Wołać co ok. 1,5 s z wątku UI. Gdy wybrane urządzenie zniknęło (wyjęty kabel/USB), wróciło, zmieniło się urządzenie domyślne,
    /// strumień przestał dostarczać dźwięk albo start się nie udał, uruchamia audio od nowa: bez ponownego łączenia z serwerem.
    /// </summary>
    public void CheckAudioDevices()
    {
        if (!IsConnected) return;
        long now = Environment.TickCount64;
        if (now - _lastRecover < 2500) return;
        bool keyChanged = InKey() != _inKey || OutKey() != _outKey;
        bool stalled = _in != null && now - _lastMicAt > 3000;
        bool failed = (_in == null || _out == null) && now - _lastRecover > 8000;
        if (!(keyChanged || stalled || failed || _audioDead)) return;
        _lastRecover = now; _audioDead = false;
        StopAudio();
        StartAudio(silent: true);
        AudioDevicesChanged?.Invoke();
    }

    // ---------- połączenie ----------
    public void Connect(string host, int port, string password, string nick)
    {
        Disconnect();
        _closing = false;
        _nick = nick;
        _password = password;
        _ecdh = Crypto.NewKey();

        _listener = new EventBasedNetListener();
        _net = new NetManager(_listener) { UnsyncedEvents = true, DisconnectTimeout = 8000 };

        _listener.PeerConnectedEvent += peer =>
        {
            if (_closing) return;
            // 1. wymiana kluczy (ECDH), dopiero potem logowanie
            var w = new NetDataWriter();
            w.Put((byte)Pkt.Hello);
            w.PutBytesWithLength(_ecdh!.ExportSubjectPublicKeyInfo());
            peer.Send(w, DeliveryMethod.ReliableOrdered);
        };
        _listener.PeerDisconnectedEvent += (peer, info) =>
        {
            if (_closing) return;
            IsConnected = false;
            StopAudio();
            Disconnected?.Invoke(info.Reason.ToString());
        };
        _listener.NetworkReceiveEvent += (peer, r, ch, dm) =>
        {
            try { if (!_closing) OnPacket(r); }
            catch { /* uszkodzony pakiet - ignorujemy */ }
            finally { r.Recycle(); }
        };

        _net.Start();
        _net.Connect(host, port, Wire.ProtocolKey);
    }

    public void Disconnect()
    {
        _gains.Clear();
        _closing = true;
        IsConnected = false;
        try { _net?.Stop(true); } catch { }
        _net = null;
        StopAudio();
        // stare ID nie mogą wskazać innej osoby po ponownym połączeniu
        Whispers = Whispers.Select(x => (x.Key, -1)).ToArray();
        WhisperTarget = NoWhisper;
        lock (_ctlLock) { _ctl?.Dispose(); _ctl = null; }
        _txAes?.Dispose(); _rxAes?.Dispose(); _txAes = _rxAes = null;
        _ecdh?.Dispose(); _ecdh = null;
    }

    void OnPacket(NetPacketReader r)
    {
        var type = (Pkt)r.GetByte();
        switch (type)
        {
            case Pkt.Audio: OnAudio(r, false); break;
            case Pkt.Whisper: OnAudio(r, true); break;
            case Pkt.HelloReply:
            {
                var serverPub = r.GetBytesWithLength();
                r.GetBool();   // czy serwer wymaga hasła (informacyjnie; decyzja po stronie serwera przy logowaniu)
                if (_ecdh == null) return;
                var key = Crypto.Derive(_ecdh, serverPub);
                lock (_ctlLock) _ctl = new AesGcm(key, 16);
                SendCtl(w => { w.Put((byte)Msg.Login); w.Put(_nick); w.Put(_password); w.Put(Settings.ClientId); w.Put((byte)Settings.Avatar); });
                break;
            }
            case Pkt.Secure:
            {
                byte[]? plain;
                lock (_ctlLock) plain = _ctl == null ? null : Crypto.Open(_ctl, r.GetRemainingBytes());
                if (plain != null) OnMsg(new NetDataReader(plain));
                break;
            }
        }
    }

    void OnMsg(NetDataReader r)
    {
        var type = (Msg)r.GetByte();
        switch (type)
        {
            case Msg.Welcome:
            {
                MyId = r.GetInt();
                var voiceKey = r.GetBytesWithLength();
                _txAes = new AesGcm(voiceKey, 16);
                _rxAes = new AesGcm(voiceKey, 16);
                IsConnected = true;
                StartAudio();
                Connected?.Invoke(MyId);
                break;
            }
            case Msg.RankDefs: RankDefsReceived?.Invoke(Wire.ReadRankDefs(r)); break;
            case Msg.AvatarImage: { int id = r.GetInt(); AvatarImageReceived?.Invoke(id, r.GetBytesWithLength()); break; }
            case Msg.GameList: GamesChanged?.Invoke(Wire.ReadGames(r)); break;
            case Msg.RadioInfo: { var url = r.GetString(Wire.MaxRadioUrl * 4); RadioChanged?.Invoke(url, r.AvailableBytes >= 4 ? r.GetInt() : 1); break; }   // starszy serwer nie podaje kanału: Lobby (id 1)
            case Msg.ChannelDescs:
            {
                int n = r.GetUShort(); var d = new Dictionary<int, string>(n);
                for (int i = 0; i < n; i++) { int id = r.GetInt(); d[id] = r.GetString(Wire.MaxChannelDescLimit * 4); }
                ChannelDescsChanged?.Invoke(d); break;
            }
            case Msg.RadioConfig:
            {
                var cfgUrl = r.GetString(Wire.MaxRadioUrl * 4); int idx = r.GetUShort(), count = r.GetUShort();
                RadioConfigChanged?.Invoke(cfgUrl, idx, count, r.GetString(240)); break;
            }
            case Msg.UserStats:
            {
                int n = r.GetUShort(); var list = new List<(int, int, int)>(n);
                for (int i = 0; i < n; i++) list.Add((r.GetInt(), r.GetUShort(), (int)Math.Min(r.GetUInt(), int.MaxValue)));
                UserStatsReceived?.Invoke(list); break;
            }
            case Msg.RadioNow: { var station = r.GetString(240); RadioNowChanged?.Invoke(station, r.GetString(480)); break; }
            case Msg.UserEvent: { byte kind = r.GetByte(); UserEventReceived?.Invoke(kind, r.GetInt()); break; }
            case Msg.LoginFailed: Disconnected?.Invoke("LoginFailed|" + r.GetString()); break;
            case Msg.State:
            {
                var (c, u, title, maxUsers, srvVer, descMax) = Wire.ReadState(r);
                var alive = u.Select(x => x.Id).ToHashSet();
                foreach (var id in _voices.Keys.Where(k => !alive.Contains(k)).ToList())
                    if (_voices.TryRemove(id, out var v)) _mixer?.RemoveMixerInput(v.Gate);
                foreach (var gid in _gains.Keys.Where(k => !alive.Contains(k)).ToList()) _gains.TryRemove(gid, out _);
                StateChanged?.Invoke(c, u);
                TitleChanged?.Invoke(title);
                ChannelDescMax = descMax;
                WhisperSupported = Version.TryParse(srvVer, out var sv) && sv >= new Version(2, 8, 5);
                ServerInfoChanged?.Invoke(maxUsers, srvVer, descMax);
                break;
            }
            case Msg.AdminResult: { bool ok = r.GetBool(); AdminResult?.Invoke(ok, r.GetBool()); break; }
            case Msg.Chat: { int id = r.GetInt(); ChatReceived?.Invoke(id, r.GetString()); break; }
            case Msg.Dm: { int id = r.GetInt(); string nick = r.GetString(); DmReceived?.Invoke(id, nick, r.GetString()); break; }
            case Msg.CallInvite: { int id = r.GetInt(); CallIncoming?.Invoke(id, r.GetString()); break; }
            case Msg.CallReply: { int id = r.GetInt(); CallReplied?.Invoke(id, r.GetBool()); break; }
            case Msg.CallEnd: CallEnded?.Invoke(r.GetInt()); break;
            case Msg.LogList: LogListReceived?.Invoke(Wire.ReadLog(r)); break;
            case Msg.LogEntry: LogEntryReceived?.Invoke(new LogInfo(r.GetLong(), r.GetString(), r.GetByte())); break;
            case Msg.ClientList: ClientsChanged?.Invoke(Wire.ReadClients(r)); break;
            case Msg.Error: { var code = r.GetString(); Error?.Invoke(code, r.GetString()); break; }
        }
    }

    // ---------- polecenia do serwera (szyfrowane kluczem sesji) ----------
    void SendCtl(Action<NetDataWriter> build)
    {
        var inner = new NetDataWriter();
        build(inner);
        byte[] sealedData;
        lock (_ctlLock)
        {
            if (_ctl == null) return;
            sealedData = Crypto.Seal(_ctl, inner.CopyData());
        }
        var w = new NetDataWriter();
        w.Put((byte)Pkt.Secure);
        w.Put(sealedData);
        _net?.FirstPeer?.Send(w, DeliveryMethod.ReliableOrdered);
    }

    public void Join(int channelId, string password = "") => SendCtl(w => { w.Put((byte)Msg.Join); w.Put(channelId); w.Put(password); });
    public void AdminLogin(string pwd) => SendCtl(w => { w.Put((byte)Msg.AdminLogin); w.Put(pwd); });
    public void CreateChannel(string name, string color, string pwd, byte access, string desc = "") => SendCtl(w => { w.Put((byte)Msg.CreateChannel); w.Put(name); w.Put(color); w.Put(pwd); w.Put(access); w.Put(desc); });
    public void DeleteChannel(int id) => SendCtl(w => { w.Put((byte)Msg.DeleteChannel); w.Put(id); });
    public void EditChannel(int id, string name, string color, byte pwdMode, string pwd, byte access, string desc = "") =>
        SendCtl(w => { w.Put((byte)Msg.EditChannel); w.Put(id); w.Put(name); w.Put(color); w.Put(pwdMode); w.Put(pwd); w.Put(access); w.Put(desc); });
    public void MoveChannel(int id, int newIndex) => SendCtl(w => { w.Put((byte)Msg.MoveChannel); w.Put(id); w.Put(newIndex); });
    public void SetRank(int userId, Rank rank, int channelId) => SendCtl(w => { w.Put((byte)Msg.SetRank); w.Put(userId); w.Put((byte)rank); w.Put(channelId); });
    public void Kick(int userId) => SendCtl(w => { w.Put((byte)Msg.Kick); w.Put(userId); });
    public void SetServerPassword(bool enabled, string pwd) => SendCtl(w => { w.Put((byte)Msg.SetServerPassword); w.Put(enabled); w.Put(pwd); });
    public void MoveUser(int userId, int channelId) => SendCtl(w => { w.Put((byte)Msg.MoveUser); w.Put(userId); w.Put(channelId); });
    public void SendDm(int toId, string text) => SendCtl(w => { w.Put((byte)Msg.Dm); w.Put(toId); w.Put(text); });
    public void CallInvite(int toId) => SendCtl(w => { w.Put((byte)Msg.CallInvite); w.Put(toId); });
    public void CallAnswer(int fromId, bool accept) => SendCtl(w => { w.Put((byte)Msg.CallReply); w.Put(fromId); w.Put(accept); });
    public void CallEnd() => SendCtl(w => w.Put((byte)Msg.CallEnd));
    public void SaveRank(byte id, string name, string color, int perms) => SendCtl(w => { w.Put((byte)Msg.SaveRank); w.Put(id); w.Put(name); w.Put(color); w.Put(perms); });
    public void DeleteRank(byte id) => SendCtl(w => { w.Put((byte)Msg.DeleteRank); w.Put(id); });
    public void SetAvatarImage(byte[] packed) => SendCtl(w => { w.Put((byte)Msg.SetAvatarImage); w.PutBytesWithLength(packed); });
    public void SetGame(string game) => SendCtl(w => { w.Put((byte)Msg.SetGame); w.Put(game); });
    public void SetAfk(bool afk) => SendCtl(w => { w.Put((byte)Msg.SetAfk); w.Put(afk); });
    /// <summary>Numer wybranego urządzenia wyjściowego (do dźwięków powiadomień).</summary>
    public int OutDeviceIndex => IndexOut(Settings.SpeakerDevice);
    public void ClearLog() => SendCtl(w => w.Put((byte)Msg.ClearLog));
    public void WatchLog(bool watch) => SendCtl(w => { w.Put((byte)Msg.WatchLog); w.Put(watch); });
    public void SetMaxUsers(int n) => SendCtl(w => { w.Put((byte)Msg.SetMaxUsers); w.Put(n); });
    public void SetMaxChannelDesc(int n) => SendCtl(w => { w.Put((byte)Msg.SetMaxChannelDesc); w.Put(n); });
    public void SetRadioStation(int index) => SendCtl(w => { w.Put((byte)Msg.SetRadioStation); w.Put((ushort)index); });
    public void SetRadio(string url, int channelId) => SendCtl(w => { w.Put((byte)Msg.SetRadio); w.Put(url); w.Put(channelId); });
    public void SetTitle(string title) => SendCtl(w => { w.Put((byte)Msg.SetTitle); w.Put(title); });
    public void WatchClients(bool watch) => SendCtl(w => { w.Put((byte)Msg.WatchClients); w.Put(watch); });
    public void ClientAction(int clientId, byte action, Rank rank, int channelId) =>
        SendCtl(w => { w.Put((byte)Msg.ClientAction); w.Put(clientId); w.Put(action); w.Put((byte)rank); w.Put(channelId); });
    public void SetAvatar(int id) => SendCtl(w => { w.Put((byte)Msg.SetAvatar); w.Put((byte)id); });
    public void SendChat(string text) => SendCtl(w => { w.Put((byte)Msg.Chat); w.Put(text); });

    // ---------- audio: start/stop ----------
    public void RestartAudio() { if (IsConnected) { StopAudio(); StartAudio(); } }

    /// <summary>Dodaje własne źródło dźwięku (mono, 48 kHz, float) do wspólnego miksera: słychać je razem z rozmówcami i trafia do sygnału odniesienia kasowania echa.</summary>
    public void AddOutput(ISampleProvider p) { lock (_extraOut) _extraOut.Add(p); _mixer?.AddMixerInput(p); }
    public void RemoveOutput(ISampleProvider p) { lock (_extraOut) _extraOut.Remove(p); _mixer?.RemoveMixerInput(p); }

    public void ApplyVolume() { if (_volume != null) _volume.Volume = Deafened ? 0f : (float)Settings.Volume; }

    void StartAudio(bool silent = false)
    {
        StopAudio();
        _lastRecover = Environment.TickCount64;
        _mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(Rate, 1)) { ReadFully = true };
        _volume = new VolumeSampleProvider(_mixer);
        _duck = new EchoDuck(new SoftLimiter(_volume));   // głośność główna może być powyżej 100%, więc szczyty ogranicza miękki limiter
        _tap = new FarTap(_duck);
        _ns = new NoiseSuppressor(); _aec = new EchoCanceller();
        _nsWas = _aecWas = false;
        _loop = new Voice();
        _mixer.AddMixerInput(_loop.Gate);
        lock (_extraOut) foreach (var p in _extraOut) _mixer.AddMixerInput(p);
        ApplyVolume();
        try
        {
            _out = new WaveOutEvent { DeviceNumber = IndexOut(Settings.SpeakerDevice), DesiredLatency = 80 };
            _out.Init(new SampleToWaveProvider(_tap));
            var outDev = _out;
            _out.PlaybackStopped += (_, a) => { if (a.Exception != null && ReferenceEquals(outDev, _out)) _audioDead = true; };   // urządzenie zniknęło w trakcie
            _out.Play();
            _spkErrShown = false;
        }
        catch (Exception ex)
        {
            try { _out?.Dispose(); } catch { }
            _out = null;
            if (!silent || !_spkErrShown) Error?.Invoke("SpkFail", ex.Message);   // przy automatycznym ponawianiu nie pokazujemy błędu w kółko
            _spkErrShown = true;
        }
        try
        {
            _enc = new OpusEncoder(Rate, 1, OpusApplication.OPUS_APPLICATION_VOIP) { Bitrate = 32000 };
            _fill = 0;
            _in = new WaveInEvent { DeviceNumber = IndexIn(Settings.MicDevice), WaveFormat = new WaveFormat(Rate, 16, 1), BufferMilliseconds = 20 };
            _in.DataAvailable += OnMic;
            var inDev = _in;
            _in.RecordingStopped += (_, a) => { if (a.Exception != null && ReferenceEquals(inDev, _in)) _audioDead = true; };
            _lastMicAt = Environment.TickCount64;
            _in.StartRecording();
            _micErrShown = false;
        }
        catch (Exception ex)
        {
            try { _in?.Dispose(); } catch { }
            _in = null;
            if (!silent || !_micErrShown) Error?.Invoke("MicFail", ex.Message);
            _micErrShown = true;
        }
        _inKey = InKey(); _outKey = OutKey();
    }

    void StopAudio()
    {
        try { if (_in != null) { _in.DataAvailable -= OnMic; _in.StopRecording(); _in.Dispose(); } } catch { }
        try { _out?.Stop(); _out?.Dispose(); } catch { }
        _in = null; _out = null; _mixer = null; _volume = null; _enc = null; _loop = null;
        if (_tap != null) _tap.Target = null;
        _duck = null; _tap = null; _ns = null; _aec = null;
        _voices.Clear();
    }

    // ---------- nadawanie ----------
    void OnMic(object? sender, WaveInEventArgs e)
    {
        _lastMicAt = Environment.TickCount64;   // watchdog: brak danych z mikrofonu przez 3 s = strumień padł
        // WaveIn nie gwarantuje dokładnie 960 próbek - składamy ramki ręcznie
        for (int i = 0; i + 1 < e.BytesRecorded; i += 2)
        {
            _frame[_fill++] = BitConverter.ToInt16(e.Buffer, i);
            if (_fill == Frame) { _fill = 0; ProcessFrame(); }
        }
    }

    /// <summary>Kasowanie echa i usuwanie szumów na ramce z mikrofonu (w miejscu, przed pomiarem poziomu i kodowaniem).</summary>
    void CleanFrame()
    {
        bool useAec = Settings.EchoCancellation, useNs = Settings.NoiseSuppression;
        var aec = _aec; var ns = _ns; var tap = _tap;
        if (aec != null && tap != null && useAec != _aecWas)
        {
            if (useAec) { aec.Reset(); tap.Target = aec; } else tap.Target = null;
            _aecWas = useAec;
        }
        if (ns != null && useNs != _nsWas) { if (useNs) ns.Reset(); _nsWas = useNs; }
        if (!(useAec && aec != null) && !(useNs && ns != null)) return;

        for (int i = 0; i < Frame; i++) _fbuf[i] = _frame[i] / 32768f;
        if (useAec && aec != null) aec.Process(_fbuf, Frame);
        if (useNs && ns != null) ns.Process(_fbuf, Frame);
        for (int i = 0; i < Frame; i++)
        {
            float v = _fbuf[i] * 32768f;
            _frame[i] = (short)(v > 32767f ? 32767 : v < -32768f ? -32768 : v);
        }
    }

    void ProcessFrame()
    {
        CleanFrame();
        double sum = 0;
        for (int i = 0; i < Frame; i++) sum += _frame[i] * (double)_frame[i];
        double rms = Math.Sqrt(sum / Frame) / 32768.0;
        double db = 20 * Math.Log10(Math.Max(rms, 1e-6));
        float level = (float)Math.Clamp((db + 60) / 60, 0, 1);   // -60 dB..0 dB -> 0..1
        MicLevel = level;

        int target = NoWhisper;
        foreach (var (key, id) in Whispers)
            if ((GetAsyncKeyState(key) & 0x8000) != 0) { target = id; break; }
        WhisperTarget = target;
        bool whisper = target != NoWhisper;
        long nowTick = Environment.TickCount64;
        if (whisper) { _afterWhisper = true; _whisperUntil = nowTick + 300; _quiet = 0; }
        else if (_afterWhisper)
        {
            // końcówka szeptu nie może trafić na kanał: czekamy chwilę, a przy wykrywaniu głosu także na ciszę
            _quiet = level > Settings.Threshold ? 0 : _quiet + 1;
            if (nowTick >= _whisperUntil && (Settings.Mode == "PTT" || _quiet >= 12)) _afterWhisper = false;
            _hang = 0;
        }

        bool talk = false;
        if (!MicMuted && !Deafened)
        {
            if (whisper) talk = true;
            else if (_afterWhisper) talk = false;
            else if (Settings.Mode == "PTT") talk = (GetAsyncKeyState(Settings.PttKey) & 0x8000) != 0;
            else
            {
                if (level > Settings.Threshold) _hang = 12;     // ~240 ms "ogona" po zakończeniu mowy
                talk = _hang > 0;
                if (_hang > 0) _hang--;
            }
        }
        _duck?.Set(talk && Settings.EchoReduction, Settings.EchoReductionDb);   // redukcja echa: ściszamy rozmówców, gdy mówisz
        if (!talk || _enc == null) return;

        _lastTx = Environment.TickCount64;
        int n = _enc.Encode(_frame, 0, Frame, _opusBuf, 0, _opusBuf.Length);
        if (_loopback && _loop != null)
        {
            var copy = new byte[n];
            Array.Copy(_opusBuf, copy, n);
            Feed(_loop, copy);
        }
        if (_txAes == null) return;
        if (whisper && (target < 0 || !WhisperSupported)) return;   // nigdy nie wysyłamy szeptu na kanał
        var pkt = Crypto.Seal(_txAes, _opusBuf.AsSpan(0, n));
        _wtx.Reset();
        if (whisper)
        {
            _wtx.Put((byte)Pkt.Whisper);
            _wtx.Put((ushort)target);
            _wtx.Put(_wseq++);
        }
        else
        {
            _wtx.Put((byte)Pkt.Audio);
            _wtx.Put(_seq++);
        }
        _wtx.Put(pkt);
        _net?.FirstPeer?.Send(_wtx, DeliveryMethod.Unreliable);
    }

    // ---------- odbiór ----------
    sealed class Voice
    {
        public OpusDecoder Dec = new OpusDecoder(Rate, 1);
        public BufferedWaveProvider Buf = new(new WaveFormat(Rate, 16, 1))
        { BufferDuration = TimeSpan.FromMilliseconds(500), DiscardOnBufferOverflow = true };
        public JitterGate Gate;
        public ushort Seq;
        public bool Has;
        public bool Whisper;
        public long Last;
        public short[] Pcm = new short[Frame];
        public byte[] Bytes = new byte[Frame * 2];
        public Voice() => Gate = new JitterGate(Buf);
    }

    void OnAudio(NetPacketReader r, bool whisper)
    {
        if (Deafened || _mixer == null || r.AvailableBytes < 4 + 28) return;
        int sender = r.GetUShort();
        ushort seq = r.GetUShort();
        var opus = _rxAes == null ? null : Crypto.Open(_rxAes, r.GetRemainingBytes());
        if (opus == null) return;

        if (!_voices.TryGetValue(sender, out var v))
        {
            v = new Voice();
            v.Gate.Gain = _gains.TryGetValue(sender, out var g) ? g : 1f;
            _voices[sender] = v;
            _mixer.AddMixerInput(v.Gate);
        }
        long now = Environment.TickCount64;
        if (now - v.Last > 2000) v.Has = false;     // nowa seria (albo nowy użytkownik z tym samym ID)
        v.Last = now;
        if (v.Whisper != whisper) { v.Whisper = whisper; v.Has = false; }   // szept i kanał mają osobną numerację

        if (v.Has)
        {
            short diff = (short)(seq - v.Seq);
            if (diff <= 0) return;                  // spóźniony lub zduplikowany pakiet
            if (diff < 200) { _rxTotal += diff; _rxLost += diff - 1; }   // ile miało przyjść, a ile zginęło
            for (int i = 1; i < diff && i <= 3; i++) Feed(v, null);   // ukrywanie utraconych pakietów (PLC)
        }
        else _rxTotal += 1;
        v.Seq = seq; v.Has = true;
        if (v.Buf.BufferedBytes > Frame * 2 * 10) v.Buf.ClearBuffer();   // trzymamy małe opóźnienie
        Feed(v, opus);
    }

    static void Feed(Voice v, byte[]? opus)
    {
        int n = v.Dec.Decode(opus, 0, opus?.Length ?? 0, v.Pcm, 0, Frame, false);
        if (n <= 0) return;
        Buffer.BlockCopy(v.Pcm, 0, v.Bytes, 0, n * 2);
        v.Buf.AddSamples(v.Bytes, 0, n * 2);
    }

    /// <summary>ID osoby, która właśnie do mnie szepcze, albo -1.</summary>
    public int WhisperFrom()
    {
        foreach (var (id, v) in _voices)
            if (v.Whisper && Environment.TickCount64 - v.Last < 250) return id;
        return -1;
    }

    public bool IsSpeaking(int id)
    {
        if (id == MyId) return Environment.TickCount64 - _lastTx < 250;
        return _voices.TryGetValue(id, out var v) && Environment.TickCount64 - v.Last < 250;
    }

    public void Dispose() => Disconnect();
}

/// <summary>Minimalny bufor jitter: zaczyna grać dopiero po zebraniu ~60 ms, po opróżnieniu znów czeka.</summary>
sealed class JitterGate : ISampleProvider
{
    readonly BufferedWaveProvider _buf;
    readonly ISampleProvider _src;
    bool _playing;
    /// <summary>Głośność tego rozmówcy (mnożnik; 0 = wyciszony). Ustawiana z interfejsu.</summary>
    public volatile float Gain = 1f;
    const int Prebuffer = VoiceEngine.Frame * 2 * 3;

    public JitterGate(BufferedWaveProvider buf) { _buf = buf; _src = buf.ToSampleProvider(); }
    public WaveFormat WaveFormat => _src.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        if (!_playing)
        {
            if (_buf.BufferedBytes < Prebuffer) { Array.Clear(buffer, offset, count); return count; }
            _playing = true;
        }
        _src.Read(buffer, offset, count);
        float g = Gain;
        if (g != 1f)
            for (int i = 0; i < count; i++)
            {
                float x = buffer[offset + i] * g;
                buffer[offset + i] = x > 1f ? 1f : x < -1f ? -1f : x;   // przy wzmocnieniu >100 % obcinamy zamiast przesterować
            }
        if (_buf.BufferedBytes == 0) _playing = false;
        return count;
    }
}
