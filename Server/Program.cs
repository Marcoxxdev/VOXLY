using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using LiteNetLib;
using LiteNetLib.Utils;
using VoiceShared;

// VOXLY Server by Marcoxxdev

const string DefaultAdminPwd = "ZMIEN-MNIE-haslo-admina";
const string cfgPath = "config.json", chPath = "channels.json", ranksPath = "ranks.json", clientsPath = "clients.json", journalPath = "journal.json", rolesPath = "roles.json";
const int LobbyId = 1;
const int MaxAudioPacket = 1000, MaxAudioPerSec = 120;   // ramka głosu 20 ms = 50 pakietów/s (ok. 80 B); powyżej limitów pakiet jest odrzucany
var json = new JsonSerializerOptions { WriteIndented = true };

Console.WriteLine("VOXLY Server by Marcoxxdev, wersja " + ((Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version?.ToString(3) ?? "?"));
if (!File.Exists(cfgPath))
{
    WriteAtomic(cfgPath, JsonSerializer.Serialize(new Config(), json), false);
    Console.WriteLine("Utworzono config.json. Ustaw AdminPassword i uruchom ponownie.");
    return;
}
var cfg = ReadJson<Config>(cfgPath)!;
if (!File.ReadAllText(cfgPath).Contains("WebPanelEnabled")) WriteAtomic(cfgPath, JsonSerializer.Serialize(cfg, json));   // stary config.json dostaje pola panelu WWW (domyślnie wyłączony)
long startTick = Environment.TickCount64;   // do czasu pracy w panelu WWW

// ---------- stan serwera (jeden wątek, bez locków) ----------
var channels = LoadChannels();
var journal = LoadJournal();   // dziennik zdarzeń: wejścia, wyjścia, utraty połączenia (ostatnie 2000)
bool journalDirty = false; long journalSavedAt = Environment.TickCount64;   // dziennik zapisujemy z opóźnieniem (co ok. 5 s), nie przy każdym zdarzeniu
var ipFails = new Dictionary<string, IpFail>();       // błędne hasła per adres IP (blokada rośnie przy kolejnych seriach)
var roles = LoadRoles();       // własne rangi (id 3..7) z nazwą, kolorem i uprawnieniami (roles.json)
var clients = LoadClients();   // rejestr klientów (online i offline), klucz = SHA-256 z ClientId; trzyma też stałe rangi i bany
int nextClientId = clients.Count == 0 ? 1 : clients.Values.Max(c => c.Id) + 1;
PruneClients();
var users = new Dictionary<int, User>();
string radioStation = "", radioTitle = "";   // co aktualnie nadaje radio ("RDS"), odczytane z metadanych ICY
var radioLock = new object();
(string Url, int Index, string Station, string Title)? radioPending = null;
var radioList = new List<RadioMeta.Station>();   // stacje z playlisty (wczytane w tle)
string radioListUrl = "";                       // adres, dla którego lista jest aktualna
(string Url, List<RadioMeta.Station> List)? radioListPending = null;   // wynik z wątku tła, odbierany w głównej pętli (słownik użytkowników nie jest wielowątkowy)
var recentLost = new Dictionary<string, (long At, int Channel)>();   // klucz klienta -> kiedy i z jakiego kanału utracił połączenie (do wykrycia powrotu)
int nextChannelId = channels.Max(c => c.Id) + 1;
byte[] voiceKey = RandomNumberGenerator.GetBytes(32);   // klucz głosu, wydawany po zalogowaniu
string serverVersion = (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version?.ToString(3) ?? "?";
var colorRx = new Regex("^#[0-9A-Fa-f]{6}$");

var listener = new EventBasedNetListener();
var server = new NetManager(listener);
var w = new NetDataWriter();

listener.ConnectionRequestEvent += req =>
{
    if (server.ConnectedPeersCount >= cfg.MaxUsers) req.Reject();
    else req.AcceptIfKey(Wire.ProtocolKey);
};
// stan serwera dla listy serwerów w kliencie (bez logowania): liczba osób online, limit, nazwa. Ograniczone do ok. 5 zapytań/s z jednego IP.
server.UnconnectedMessagesEnabled = true;
var statusLast = new Dictionary<System.Net.IPAddress, long>();
listener.NetworkReceiveUnconnectedEvent += (ep, r, type) =>
{
    try
    {
        if (type != UnconnectedMessageType.BasicMessage || r.AvailableBytes < 8 || r.AvailableBytes > 64) return;
        if (r.GetString(32) != Wire.StatusQuery) return;
        int nonce = r.GetInt();
        long t = Environment.TickCount64;
        if (statusLast.TryGetValue(ep.Address, out var last) && t - last < 200) return;
        if (statusLast.Count > 2000) statusLast.Clear();
        statusLast[ep.Address] = t;
        var sw = new NetDataWriter();
        var onlineUsers = users.Values.Where(o => o.LoggedIn).ToList();
        // lista nicków dla osób, które dopiero wybierają serwer: tylko gdy admin pozwala i serwer nie ma hasła wejścia
        var names = cfg.PublicUserList && !cfg.ServerPasswordEnabled ? onlineUsers.Select(o => o.Nick) : null;
        Wire.WriteStatusReply(sw, nonce, onlineUsers.Count, cfg.MaxUsers, cfg.ServerPasswordEnabled, cfg.ChannelsTitle, serverVersion, names);
        server.SendUnconnectedMessage(sw, ep);
    }
    catch { }
    finally { r.Recycle(); }
};
listener.PeerConnectedEvent += peer => users[peer.Id] = new User(peer);
listener.PeerDisconnectedEvent += (peer, info) =>
{
    if (!users.Remove(peer.Id, out var u)) return;
    u.Ctl?.Dispose();
    EndCall(u);
    if (u.LoggedIn)
    {
        Console.WriteLine($"[-] {u.Nick} ({info.Reason})");
        var why = info.Reason.ToString();
        Journal(u.Nick, u.Kicked ? (byte)4 : why is "RemoteConnectionClose" or "DisconnectPeerCalled" ? (byte)2 : (byte)3);   // 2 = wyszedł, 3 = utrata połączenia
        if (u.Rec != null) { u.Rec.LastSeen = NowUnix(); SaveClients(); }
        if (!u.Kicked && why is not ("RemoteConnectionClose" or "DisconnectPeerCalled"))
        {
            // utrata połączenia: zapamiętaj klienta (powrót da dźwięk "connected") i uprzedź pozostałych przed odświeżonym stanem
            if (u.Key != null)
            {
                long now = NowUnix();
                foreach (var k in recentLost.Where(kv => now - kv.Value.At > 300).Select(kv => kv.Key).ToList()) recentLost.Remove(k);
                recentLost[u.Key] = (now, u.ChannelId);
            }
            UserEvent(1, peer.Id);
        }
        Broadcast();
    }
};
listener.NetworkReceiveEvent += (peer, r, ch, dm) =>
{
    try { Handle(peer, r); }
    catch (Exception ex) { Console.WriteLine($"Błędny pakiet od {peer.Address}: {ex.Message}"); }
    finally { r.Recycle(); }
};

// ---------- pakiety ----------
void Handle(NetPeer peer, NetPacketReader r)
{
    if (!users.TryGetValue(peer.Id, out var u)) return;
    var type = (Pkt)r.GetByte();
    switch (type)
    {
        case Pkt.Hello:
        {
            if (u.Ctl != null) return;
            var clientPub = r.GetBytesWithLength();
            using var ecdh = Crypto.NewKey();
            u.Ctl = new AesGcm(Crypto.Derive(ecdh, clientPub), 16);
            w.Reset();
            w.Put((byte)Pkt.HelloReply);
            w.PutBytesWithLength(ecdh.ExportSubjectPublicKeyInfo());
            w.Put(cfg.ServerPasswordEnabled);
            peer.Send(w, DeliveryMethod.ReliableOrdered);
            break;
        }
        case Pkt.Audio:
            // [Audio][seq u16][payload] -> [Audio][ID nadawcy][seq u16][payload]
            if (!u.LoggedIn || r.AvailableBytes < 3 || r.AvailableBytes > MaxAudioPacket || !AudioAllowed(u)) return;
            w.Reset();
            w.Put((byte)Pkt.Audio);
            w.Put((ushort)peer.Id);
            w.Put(r.RawData, r.Position, r.AvailableBytes);
            if (u.CallWith >= 0)
            {
                // rozmowa prywatna: głos trafia tylko do rozmówcy (nie na kanał)
                var partner = Find(u.CallWith);
                if (partner != null) partner.Peer.Send(w, DeliveryMethod.Unreliable);
            }
            else
                foreach (var o in users.Values)
                    if (o.LoggedIn && o.Peer.Id != peer.Id && o.ChannelId == u.ChannelId)
                        o.Peer.Send(w, DeliveryMethod.Unreliable);
            break;
        case Pkt.Whisper:
        {
            // szept: głos dostaje wyłącznie wskazana osoba, niezależnie od kanału
            if (!u.LoggedIn || r.AvailableBytes < 5 || r.AvailableBytes > MaxAudioPacket + 2 || !AudioAllowed(u)) return;
            var t = Find(r.GetUShort());
            if (t == null || t == u) return;
            w.Reset();
            w.Put((byte)Pkt.Whisper);
            w.Put((ushort)peer.Id);
            w.Put(r.RawData, r.Position, r.AvailableBytes);
            t.Peer.Send(w, DeliveryMethod.Unreliable);
            break;
        }
        case Pkt.Secure:
        {
            if (u.Ctl == null) return;
            var plain = Crypto.Open(u.Ctl, r.GetRemainingBytes());
            if (plain != null) OnMsg(u, new NetDataReader(plain));
            break;
        }
    }
}

void OnMsg(User u, NetDataReader r)
{
    var type = (Msg)r.GetByte();
    if (type == Msg.Login) { DoLogin(u, r); return; }
    if (!u.LoggedIn) return;
    switch (type)
    {
        case Msg.Join: DoJoin(u, r); break;
        case Msg.AdminLogin: DoAdminLogin(u, r); break;
        case Msg.CreateChannel: DoCreate(u, r); break;
        case Msg.DeleteChannel: DoDelete(u, r); break;
        case Msg.EditChannel: DoEdit(u, r); break;
        case Msg.MoveChannel: DoMove(u, r); break;
        case Msg.SetRank: DoSetRank(u, r); break;
        case Msg.Kick: DoKick(u, r); break;
        case Msg.SetServerPassword: DoServerPwd(u, r); break;
        case Msg.Chat: DoChat(u, r); break;
        case Msg.SetAvatar: DoAvatar(u, r); break;
        case Msg.SetAvatarImage: DoAvatarImage(u, r); break;
        case Msg.SaveRank: DoSaveRank(u, r); break;
        case Msg.DeleteRank: DoDeleteRank(u, r); break;
        case Msg.WatchClients: DoWatchClients(u, r); break;
        case Msg.SetTitle: DoSetTitle(u, r); break;
        case Msg.SetRadio: DoSetRadio(u, r); break;
        case Msg.SetRadioStation: DoSetRadioStation(u, r); break;
        case Msg.SetMaxUsers: DoSetMaxUsers(u, r); break;
        case Msg.SetMaxChannelDesc: DoSetMaxChannelDesc(u, r); break;
        case Msg.WatchLog: DoWatchLog(u, r); break;
        case Msg.ClearLog: DoClearLog(u); break;
        case Msg.MoveUser: DoMoveUser(u, r); break;
        case Msg.Dm: DoDm(u, r); break;
        case Msg.CallInvite: DoCallInvite(u, r); break;
        case Msg.CallReply: DoCallReply(u, r); break;
        case Msg.CallEnd: EndCall(u); break;
        case Msg.SetAfk: u.Afk = r.GetBool(); Broadcast(); break;
        case Msg.SetGame:
        {
            var g = Wire.CleanGame(r.GetString(Wire.MaxGame * 4));
            if (g != u.Game) { u.Game = g; Broadcast(); }
            break;
        }
        case Msg.ClientAction: DoClientAction(u, r); break;
    }
}

void DoLogin(User u, NetDataReader r)
{
    if (u.LoggedIn) return;
    var nick = r.GetString(Wire.MaxNick).Trim();
    var pwd = r.GetString(Wire.MaxPassword);
    var clientId = r.GetString(Wire.MaxClientId).Trim();
    var avatar = r.GetByte();
    if (cfg.ServerPasswordEnabled)
    {
        bool blocked = IpBlocked(u);   // zablokowany adres: hasła nawet nie sprawdzamy (odpowiedź jak przy błędnym)
        if (blocked || !Pw.Same(pwd, cfg.ServerPassword))
        {
            Send(u, x => { x.Put((byte)Msg.LoginFailed); x.Put(pwd.Length == 0 ? "ServerPasswordRequired" : "ServerPasswordWrong"); });
            if (blocked) u.DisconnectAt = Environment.TickCount64 + 400; else Fail(u);
            return;
        }
    }
    var key0 = clientId.Length >= 8 ? Pw.KeyOf(clientId) : null;   // bez ClientId nie ma stałego wpisu w rejestrze
    ClientRecord? existing = null;
    if (key0 != null) clients.TryGetValue(key0, out existing);
    if (existing is { Banned: true })
    {
        Console.WriteLine($"Odrzucono zbanowanego klienta: {nick} ({u.Peer.Address})");
        Send(u, x => { x.Put((byte)Msg.LoginFailed); x.Put("Banned"); });
        return;
    }
    if (nick.Length == 0) nick = "User" + u.Peer.Id;
    // ten sam klient (ten sam ClientId) wraca po zerwaniu połączenia: usuwamy jego starą, "wiszącą" sesję
    bool returned = false;   // klient wraca po utracie połączenia
    int resumeCh = -1;       // kanał, na którym był przed utratą połączenia
    if (key0 != null)
    {
        foreach (var old in users.Values.Where(o => o != u && o.LoggedIn && o.Key == key0).ToList())
        { Journal(old.Nick, 3); resumeCh = old.ChannelId; old.LoggedIn = false; old.Peer.Disconnect(); returned = true; }
        if (recentLost.Remove(key0, out var lost) && NowUnix() - lost.At <= 300) { returned = true; resumeCh = lost.Channel; }
    }   // stare, "wiszące" połączenie = utrata połączenia
    // nick musi być unikalny: nie może go używać nikt online ani żaden inny klient z rejestru (także offline)
    bool taken = users.Values.Any(o => o != u && o.LoggedIn && o.Nick.Equals(nick, StringComparison.OrdinalIgnoreCase))
              || clients.Values.Any(c => c != existing && c.Nick.Equals(nick, StringComparison.OrdinalIgnoreCase));
    if (taken)
    {
        Console.WriteLine($"Odrzucono zajęty nick: {nick} ({u.Peer.Address})");
        Send(u, x => { x.Put((byte)Msg.LoginFailed); x.Put("NickTaken"); });
        return;
    }
    var rec0 = key0 == null ? null : GetOrCreateRecord(key0, nick);
    u.Nick = nick; u.LoggedIn = true; u.LoginTick = Environment.TickCount64; u.ChannelId = LobbyId; u.Fails = 0;
    u.Avatar = avatar <= Wire.AvatarCount ? avatar : (byte)0;
    u.Key = key0; u.Rec = rec0;
    ApplyStoredRank(u);
    if (returned && resumeCh > 0 && resumeCh != LobbyId)   // po utracie połączenia wracamy na ostatni kanał, nie do Lobby
    {
        var rc = channels.FirstOrDefault(c => c.Id == resumeCh);
        if (rc != null && CanEnter(u, rc)) u.ChannelId = rc.Id;   // hasło kanału nie jest pytane ponownie: ta sama osoba była tam przed chwilą
    }
    if (u.Rec != null) { u.Rec.Nick = u.Nick; u.Rec.LastSeen = NowUnix(); SaveClients(); }
    Console.WriteLine($"[+] {u.Nick} ({u.Peer.Address}){(u.Rank != Rank.User ? " [" + u.Rank + "]" : "")}");
    Journal(u.Nick, 1);
    Send(u, x => { x.Put((byte)Msg.Welcome); x.Put(u.Peer.Id); x.PutBytesWithLength(voiceKey); });
    if (returned) UserEvent(2, u.Peer.Id);   // wszyscy (z nim włącznie) dostają to przed odświeżonym stanem
    Broadcast();
    SendRoles(u);       // własne rangi i ich uprawnienia
    SendRadio(u);       // adres radia i kanał, na którym gra
    SendChannelDescs(u);   // opisy kanałów
    SendRadioNow(u);    // nazwa stacji i bieżący utwór
    SendAvatarsTo(u);   // własne awatary osób, które już są na serwerze
}

void DoJoin(User u, NetDataReader r)
{
    int id = r.GetInt(); var pwd = r.GetString(Wire.MaxPassword);
    var ch = channels.FirstOrDefault(c => c.Id == id);
    if (ch == null || u.ChannelId == id) return;
    if (!CanEnter(u, ch)) { Err(u, "RankRequired"); return; }
    if (ch.HasPw && !(Has(u, Perm.EnterAll) || CanEditChannel(u, id)))
    {
        bool blocked = IpBlocked(u);
        if (blocked || !ch.Check(pwd)) { Err(u, "WrongChannelPassword"); if (!blocked) Fail(u); return; }
    }
    u.Fails = 0; u.ChannelId = id; Broadcast();
}

void DoAdminLogin(User u, NetDataReader r)
{
    var pwd = r.GetString(Wire.MaxPassword);
    if (cfg.AdminPassword == DefaultAdminPwd || cfg.AdminPassword.Length == 0)
    { Err(u, "AdminNotConfigured"); return; }
    bool blocked = IpBlocked(u);
    bool ok = !blocked && Pw.Same(pwd, cfg.AdminPassword);
    if (ok) { u.Rank = Rank.Admin; u.AdminChannelId = -1; u.Fails = 0; StoreRank(u); } else if (!blocked) Fail(u);   // hasło daje stałą rangę Admin
    if (!blocked) Console.WriteLine($"Logowanie admina {(ok ? "OK" : "BŁĄD")}: {u.Nick}");
    Send(u, x => { x.Put((byte)Msg.AdminResult); x.Put(ok); x.Put(cfg.ServerPasswordEnabled); });
    if (ok) Broadcast();
}

void DoCreate(User u, NetDataReader r)
{
    if (!Has(u, Perm.ManageChannels)) { NoPerm(u); return; }
    var name = r.GetString(Wire.MaxChannelName).Trim(); var color = r.GetString(16); var pwd = r.GetString(Wire.MaxPassword);
    byte access = r.GetByte();
    string? desc = r.AvailableBytes > 0 ? CleanDesc(r.GetString(Wire.MaxChannelDescLimit * 4), DescLimit()) : null;   // opis (starszy klient go nie wysyła)
    if (name.Length == 0 || !colorRx.IsMatch(color)) { Err(u, "InvalidNameOrColor"); return; }
    if (channels.Count >= Wire.MaxChannels) { Err(u, "ChannelLimit"); return; }
    var c = new ChannelData { Id = nextChannelId++, Name = name, Color = color, Access = (access & AccessMask()) | 4 };
    c.SetPassword(pwd);
    if (desc != null) c.Desc = desc;
    channels.Add(c); SaveChannels(); Broadcast(); BroadcastChannelDescs();
}

void DoDelete(User u, NetDataReader r)
{
    if (!Has(u, Perm.ManageChannels)) { NoPerm(u); return; }
    int id = r.GetInt();
    if (id == LobbyId) { Err(u, "LobbyProtected"); return; }
    DeleteChannel(id);
}

// Usuwa kanał (wspólne dla klienta i panelu WWW). False = nie było takiego kanału.
bool DeleteChannel(int id)
{
    if (channels.RemoveAll(c => c.Id == id) == 0) return false;
    foreach (var o in users.Values)
    {
        if (o.ChannelId == id) o.ChannelId = LobbyId;
        if (o.Rank == Rank.ChannelAdmin && o.AdminChannelId == id) { o.Rank = Rank.User; o.AdminChannelId = -1; }
    }
    bool ranksChanged = false;
    foreach (var rec in clients.Values.Where(x => x.Rank == Rank.ChannelAdmin && x.AdminChannelId == id))
    { rec.Rank = Rank.User; rec.AdminChannelId = -1; ranksChanged = true; }
    if (ranksChanged) SaveClients();
    if (cfg.RadioChannelId == id)   // usunięto kanał z radiem: radio wraca do Lobby
    {
        cfg.RadioChannelId = LobbyId; SaveConfig();
        foreach (var o in users.Values.Where(x => x.LoggedIn).ToList()) SendRadio(o);
    }
    foreach (var o in users.Values.ToList()) Evict(o);
    SaveChannels(); Broadcast(); BroadcastChannelDescs();
    return true;
}

void DoEdit(User u, NetDataReader r)
{
    int id = r.GetInt();
    var name = r.GetString(Wire.MaxChannelName).Trim(); var color = r.GetString(16);
    byte mode = r.GetByte(); var pwd = r.GetString(Wire.MaxPassword); byte access = r.GetByte();
    string? desc = r.AvailableBytes > 0 ? CleanDesc(r.GetString(Wire.MaxChannelDescLimit * 4), DescLimit()) : null;   // opis: brak = bez zmian (starszy klient)
    if (!CanEditChannel(u, id)) { NoPerm(u); return; }
    var ch = channels.FirstOrDefault(c => c.Id == id);
    if (ch == null || name.Length == 0 || !colorRx.IsMatch(color)) { Err(u, "InvalidChannelData"); return; }
    ch.Name = name; ch.Color = color;
    if (desc != null) ch.Desc = desc;
    if (Has(u, Perm.ManageChannels) && id != LobbyId)   // dostęp według rang zmienia tylko ten, kto zarządza kanałami; Lobby jest zawsze otwarte
    {
        ch.Access = (access & AccessMask()) | 4;
        foreach (var o in users.Values.Where(x => x.LoggedIn && x.ChannelId == id).ToList()) Evict(o);
    }
    if (mode == 1) ch.SetPassword(null);                       // usuń hasło
    else if (mode == 2 && pwd.Length > 0) ch.SetPassword(pwd); // ustaw nowe hasło (0 = bez zmian)
    SaveChannels(); Broadcast(); BroadcastChannelDescs();
}

void DoMove(User u, NetDataReader r)
{
    if (!Has(u, Perm.ManageChannels)) { NoPerm(u); return; }
    int id = r.GetInt(), idx = r.GetInt();
    MoveChannel(id, idx);
}

// Zmienia kolejność kanału (wspólne dla klienta i panelu WWW). False = nie było takiego kanału.
bool MoveChannel(int id, int idx)
{
    int cur = channels.FindIndex(c => c.Id == id);
    if (cur < 0) return false;
    var ch = channels[cur];
    channels.RemoveAt(cur);
    channels.Insert(Math.Clamp(idx, 0, channels.Count), ch);
    SaveChannels(); Broadcast();
    return true;
}

void DoSetRank(User u, NetDataReader r)
{
    if (!Has(u, Perm.AssignRanks)) { NoPerm(u); return; }
    int uid = r.GetInt(); var rank = (Rank)r.GetByte(); int cid = r.GetInt();
    if (!users.TryGetValue(uid, out var t) || !t.LoggedIn || !ValidRank(rank)) return;
    if (t == u) { Err(u, "OwnRank"); return; }
    if (!CanAssign(u, rank, t.Rank)) { NoPerm(u); return; }
    if (rank == Rank.ChannelAdmin && !channels.Any(c => c.Id == cid)) return;
    t.Rank = rank; t.AdminChannelId = rank == Rank.ChannelAdmin ? cid : -1;
    StoreRank(t);
    Evict(t);
    Console.WriteLine($"Ranga {rank} dla {t.Nick} (nadał: {u.Nick}){(t.Key == null ? " - tymczasowa (klient bez ClientId)" : ", zapisana na stałe")}");
    Broadcast();
}

void DoKick(User u, NetDataReader r)
{
    int uid = r.GetInt();
    if (!users.TryGetValue(uid, out var t) || !t.LoggedIn || t.ChannelId == LobbyId) return;
    if (!CanKickFrom(u, t.ChannelId) || Protected(u, t.Rank)) { NoPerm(u); return; }
    t.ChannelId = LobbyId;
    Err(t, "MovedToLobby", u.Nick);
    Broadcast();
}

void DoServerPwd(User u, NetDataReader r)
{
    if (!Has(u, Perm.ServerSettings)) { NoPerm(u); return; }
    bool enabled = r.GetBool(); var pwd = r.GetString(Wire.MaxPassword);
    if (enabled && pwd.Length == 0 && cfg.ServerPassword.Length == 0) { Err(u, "EnterServerPassword"); return; }
    cfg.ServerPasswordEnabled = enabled;
    if (pwd.Length > 0) cfg.ServerPassword = pwd;
    SaveConfig();
    Console.WriteLine($"Hasło serwera {(enabled ? "WŁĄCZONE" : "wyłączone")} (zmienił: {u.Nick})");
    Send(u, x => { x.Put((byte)Msg.AdminResult); x.Put(true); x.Put(cfg.ServerPasswordEnabled); });
}

void DoAvatar(User u, NetDataReader r)
{
    var a = r.GetByte();
    if (a > Wire.AvatarCount || a == u.Avatar) return;
    u.Avatar = a;
    Broadcast();
}

// własny awatar (obrazek 64x64): serwer tylko waliduje i przekazuje dalej, w pamięci (klient wysyła go po każdym zalogowaniu)
void DoAvatarImage(User u, NetDataReader r)
{
    var data = r.GetBytesWithLength();
    long now = Environment.TickCount64;
    if (data.Length > 0 && now - u.AvatarAt < 2000) return;       // wysyłanie nie częściej niż co 2 s (usunięcie zawsze działa)
    if (data.Length > 0 && Wire.UnpackAvatar(data) == null) return;   // uszkodzone albo zły rozmiar
    u.AvatarAt = now;
    u.AvatarImg = data.Length == 0 ? null : data;
    var w = new NetDataWriter();
    w.Put((byte)Msg.AvatarImage); w.Put(u.Peer.Id); w.PutBytesWithLength(u.AvatarImg ?? Array.Empty<byte>());
    var bytes = w.CopyData();
    foreach (var o in users.Values.Where(x => x.LoggedIn)) Transmit(o, bytes);
}

void SendAvatarsTo(User to)
{
    foreach (var o in users.Values.Where(x => x.LoggedIn && x != to && x.AvatarImg != null).ToList())
    {
        var w = new NetDataWriter();
        w.Put((byte)Msg.AvatarImage); w.Put(o.Peer.Id); w.PutBytesWithLength(o.AvatarImg!);
        Transmit(to, w.CopyData());
    }
}

void DoChat(User u, NetDataReader r)
{
    var text = r.GetString(Wire.MaxChat).Trim();
    if (text.Length == 0 || !ChatAllowed(u)) return;
    foreach (var o in users.Values.Where(x => x.LoggedIn && x.ChannelId == u.ChannelId))
        Send(o, x => { x.Put((byte)Msg.Chat); x.Put(u.Peer.Id); x.Put(text); });
}

// ---------- pomocnicze ----------
bool IsAdmin(User u) => u.Rank == Rank.Admin;

// ---------- własne rangi i uprawnienia ----------
RoleDef? RoleOf(Rank r) => (byte)r >= Wire.FirstCustomRank ? roles.FirstOrDefault(x => x.Id == (byte)r) : null;
int PermsOf(User u) => u.Rank == Rank.Admin ? Wire.AllPerms : (RoleOf(u.Rank)?.Perms ?? 0);
bool Has(User u, Perm p) => (PermsOf(u) & (int)p) == (int)p;
bool IsScopedCa(User u, int channelId) => u.Rank == Rank.ChannelAdmin && u.AdminChannelId == channelId;
bool CanEditChannel(User u, int channelId) => Has(u, Perm.ManageChannels) || IsScopedCa(u, channelId);
bool CanKickFrom(User u, int channelId) => Has(u, Perm.MoveUsers) || IsScopedCa(u, channelId);
bool CanEnter(User u, ChannelData ch) => Has(u, Perm.EnterAll) || IsScopedCa(u, ch.Id) || Wire.Allows((byte)ch.Access, u.Rank);
bool ValidRank(Rank r) => (byte)r <= (byte)Rank.Admin || RoleOf(r) != null;
int AccessMask() => roles.Aggregate(7, (m, x) => m | (1 << x.Id));   // bity rang, które istnieją (0..2 wbudowane + własne)

// Czy u może ustawić rangę newRank osobie, która ma teraz targetRank. Admin: zawsze. Inni z uprawnieniem AssignRanks: tylko User i własne
// rangi, i nigdy z większą liczbą uprawnień, niż sami mają; nie ruszają też Admina, Channel Admina ani osób z uprawnieniami, których sami nie mają.
bool CanAssign(User u, Rank newRank, Rank targetRank)
{
    if (IsAdmin(u)) return true;
    if (!Has(u, Perm.AssignRanks)) return false;
    if (targetRank is Rank.Admin or Rank.ChannelAdmin || newRank is Rank.Admin or Rank.ChannelAdmin) return false;
    int mine = PermsOf(u);
    if (RoleOf(targetRank) is { } tr && (tr.Perms & ~mine) != 0) return false;
    if (RoleOf(newRank) is { } nr && (nr.Perms & ~mine) != 0) return false;
    return true;
}

// Czy cel o randze targetRank jest chroniony przed wyrzuceniem, banem i przenoszeniem przez u.
bool Protected(User u, Rank targetRank)
{
    if (IsAdmin(u)) return false;
    if (targetRank == Rank.Admin) return true;
    if (u.Rank == Rank.ChannelAdmin) return false;          // Channel Admin chroni tylko Admina (jak dotąd)
    if (targetRank == Rank.ChannelAdmin) return true;
    return RoleOf(targetRank) is { } d && (d.Perms & ~PermsOf(u)) != 0;
}

byte[] RolesBytes()
{
    var w = new NetDataWriter();
    Wire.WriteRankDefs(w, roles.Select(x => new RankDef(x.Id, x.Name, x.Color, x.Perms)).ToList());
    return w.CopyData();
}
void SendRoles(User to) => Transmit(to, RolesBytes());
void BroadcastRoles() { var b = RolesBytes(); foreach (var o in users.Values.Where(x => x.LoggedIn)) Transmit(o, b); }

void DoSaveRank(User u, NetDataReader r)
{
    byte id = r.GetByte(); var name = r.GetString(Wire.MaxRankName).Trim(); var color = r.GetString(16); int perms = r.GetInt() & Wire.AllPerms;
    if (!IsAdmin(u)) { NoPerm(u); return; }
    var err = SaveRank(id, name, color, perms, u.Nick);
    if (err != null && err != "NotFound") Err(u, err);   // nieznane id: jak dotąd bez komunikatu
}

// Zapis rangi (nowa: id = Wire.NewRank), wspólny dla klienta i panelu WWW. Zwraca kod błędu albo null.
string? SaveRank(byte id, string name, string color, int perms, string who)
{
    if (name.Length == 0 || !colorRx.IsMatch(color)) return "InvalidRankData";
    if (name.ToLowerInvariant() is "user" or "admin" or "channel admin" || roles.Any(x => x.Id != id && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        return "RankNameTaken";
    RoleDef? def;
    if (id == Wire.NewRank)
    {
        byte free = 0;
        for (byte i = Wire.FirstCustomRank; i <= Wire.MaxRankId; i++) if (roles.All(x => x.Id != i)) { free = i; break; }
        if (free == 0) return "RankLimit";
        def = new RoleDef { Id = free }; roles.Add(def);
        foreach (var c in channels) c.Access |= 1 << free;   // nowa ranga wchodzi na istniejące kanały (Admin może to zmienić w edycji kanału)
        SaveChannels();
    }
    else
    {
        def = roles.FirstOrDefault(x => x.Id == id);
        if (def == null) return "NotFound";
    }
    def.Name = name; def.Color = color; def.Perms = perms;
    SaveRoles();
    Console.WriteLine($"Ranga \"{name}\" zapisana (uprawnienia: {(Perm)perms}) przez {who}");
    foreach (var o in users.Values.Where(x => x.LoggedIn && x.Rank == (Rank)def.Id).ToList()) Evict(o);
    BroadcastRoles(); Broadcast();
    return null;
}

void DoDeleteRank(User u, NetDataReader r)
{
    byte id = r.GetByte();
    if (!IsAdmin(u)) { NoPerm(u); return; }
    DeleteRank(id, u.Nick);
}

// Usuwa własną rangę (osoby z nią wracają do User). Wspólne dla klienta i panelu WWW. False = nie było takiej rangi.
bool DeleteRank(byte id, string who)
{
    var def = id >= Wire.FirstCustomRank ? roles.FirstOrDefault(x => x.Id == id) : null;
    if (def == null) return false;
    roles.Remove(def); SaveRoles();
    foreach (var o in users.Values) if (o.Rank == (Rank)id) { o.Rank = Rank.User; o.AdminChannelId = -1; }
    foreach (var rec in clients.Values.Where(x => x.Rank == (Rank)id)) { rec.Rank = Rank.User; rec.AdminChannelId = -1; }
    foreach (var c in channels) c.Access &= ~(1 << id);
    SaveClients(); SaveChannels();
    Console.WriteLine($"Usunięto rangę \"{def.Name}\" (przez {who})");
    foreach (var o in users.Values.Where(x => x.LoggedIn).ToList()) Evict(o);
    BroadcastRoles(); Broadcast();
    return true;
}

void SaveRoles()
{
    try { WriteAtomic(rolesPath, JsonSerializer.Serialize(roles, json)); }
    catch (Exception ex) { Console.WriteLine($"Nie można zapisać {rolesPath}: {ex.Message}"); }
}

List<RoleDef> LoadRoles()
{
    try
    {
        if (File.Exists(rolesPath))
            return (ReadJson<List<RoleDef>>(rolesPath) ?? new())
                .Where(x => x.Id >= Wire.FirstCustomRank && x.Id <= Wire.MaxRankId && x.Name.Length > 0).GroupBy(x => x.Id).Select(g => g.First()).ToList();
    }
    catch (Exception ex) { Console.WriteLine($"Nie można odczytać {rolesPath}: {ex.Message}"); }
    return new();
}

// Jeśli ranga użytkownika nie ma już dostępu do jego kanału (zmiana dostępu lub rangi), przenosimy go do Lobby.
void Evict(User o)
{
    var ch = channels.FirstOrDefault(c => c.Id == o.ChannelId);
    if (ch == null || CanEnter(o, ch)) return;
    o.ChannelId = LobbyId;
    Err(o, "AccessRevoked", ch.Name);
}

void NoPerm(User u) => Err(u, "NoPermission");
void Err(User u, string code, string arg = "") => Send(u, x => { x.Put((byte)Msg.Error); x.Put(code); x.Put(arg); });

// ---------- rejestr klientów ----------
long NowUnix() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

ClientRecord GetOrCreateRecord(string key, string nick)
{
    if (clients.TryGetValue(key, out var rec)) return rec;
    rec = new ClientRecord { Id = nextClientId++, Key = key, Nick = nick, FirstSeen = NowUnix(), LastSeen = NowUnix() };
    clients[key] = rec;
    SaveClients();
    return rec;
}

// Stała ranga: zapisana w rejestrze pod kluczem klienta, wraca przy każdym kolejnym połączeniu.
// Hasło admina (DoAdminLogin) też zapisuje rangę Admin na stałe (cofnięcie: Admin zmienia rangę w oknie zarządzania).
void ApplyStoredRank(User u)
{
    var rec = u.Rec;
    if (rec == null) return;
    if (rec.Rank == Rank.Admin) { u.Rank = Rank.Admin; u.AdminChannelId = -1; }
    else if (rec.Rank == Rank.ChannelAdmin && channels.Any(c => c.Id == rec.AdminChannelId))
    { u.Rank = Rank.ChannelAdmin; u.AdminChannelId = rec.AdminChannelId; }
    else if (RoleOf(rec.Rank) != null) { u.Rank = rec.Rank; u.AdminChannelId = -1; }   // własna ranga
    else if (rec.Rank != Rank.User) { rec.Rank = Rank.User; rec.AdminChannelId = -1; SaveClients(); }   // nieaktualny wpis (np. usunięty kanał albo ranga)
}

void StoreRank(User t)
{
    if (t.Rec == null) return;
    t.Rec.Rank = t.Rank; t.Rec.AdminChannelId = t.AdminChannelId;
    SaveClients();
}

List<ClientInfo> ClientInfos(User forWho) =>
    clients.Values.OrderBy(r => r.Id).Select(r =>
    {
        var o = users.Values.FirstOrDefault(x => x.LoggedIn && x.Rec == r);
        return new ClientInfo(r.Id, o?.Nick ?? r.Nick, o != null, o?.ChannelId ?? -1,
            o != null ? o.Rank : r.Rank, o != null ? o.AdminChannelId : r.AdminChannelId,
            r.Banned, r.LastSeen, r.FirstSeen, forWho.Rec == r);
    }).ToList();

void SendClients(User admin)
{
    var inner = new NetDataWriter();
    Wire.WriteClients(inner, ClientInfos(admin));
    Transmit(admin, inner.CopyData());
}

// Admini, którzy mają otwartą stronę „Klienci”, dostają odświeżoną listę po każdej zmianie.
void PushClients()
{
    foreach (var a in users.Values.Where(x => x.LoggedIn && x.Watch && Has(x, Perm.ViewClients)).ToList()) SendClients(a);
}

User? Find(int peerId) => users.TryGetValue(peerId, out var found) && found.LoggedIn ? found : null;

// Admin przenosi użytkownika na wskazany kanał (przeciągnięcie w kliencie). Siebie przenosi się zwykłym wejściem (Join).
void DoMoveUser(User u, NetDataReader r)
{
    int uid = r.GetInt(), cid = r.GetInt();
    var t = Find(uid);
    if (t == null || !channels.Any(c => c.Id == cid) || t.ChannelId == cid) return;
    if (!Has(u, Perm.MoveUsers) || (t != u && Protected(u, t.Rank))) { NoPerm(u); return; }
    t.ChannelId = cid;
    if (t != u) Err(t, "MovedByAdmin", u.Nick);
    Broadcast();
}

// Wiadomość prywatna: serwer tylko przekazuje ją adresatowi online (historia jest zapisywana lokalnie w kliencie).
void DoDm(User u, NetDataReader r)
{
    int to = r.GetInt();
    var text = r.GetString(Wire.MaxDm).Trim();
    if (text.Length == 0) return;
    var t = Find(to);
    if (t == null || t == u) { Err(u, "UserOffline"); return; }
    if (!ChatAllowed(u)) return;
    Send(t, x => { x.Put((byte)Msg.Dm); x.Put(u.Peer.Id); x.Put(u.Nick); x.Put(text); });
}

void DoCallInvite(User u, NetDataReader r)
{
    var t = Find(r.GetInt());
    if (t == null || t == u) { Err(u, "UserOffline"); return; }
    if (u.CallWith >= 0 || u.OutgoingTo >= 0 || u.IncomingFrom >= 0) { Err(u, "AlreadyInCall"); return; }
    if (t.CallWith >= 0 || t.IncomingFrom >= 0 || t.OutgoingTo >= 0) { Err(u, "UserBusy"); return; }
    u.OutgoingTo = t.Peer.Id; t.IncomingFrom = u.Peer.Id;
    Send(t, x => { x.Put((byte)Msg.CallInvite); x.Put(u.Peer.Id); x.Put(u.Nick); });
}

void DoCallReply(User u, NetDataReader r)   // odpowiada adresat
{
    int from = r.GetInt(); bool accept = r.GetBool();
    var caller = Find(from);
    if (caller == null || u.IncomingFrom != from) return;
    u.IncomingFrom = -1; caller.OutgoingTo = -1;
    if (accept) { u.CallWith = caller.Peer.Id; caller.CallWith = u.Peer.Id; }
    Send(caller, x => { x.Put((byte)Msg.CallReply); x.Put(u.Peer.Id); x.Put(accept); });
}

// Kończy rozmowę, anuluje dzwonienie albo odrzuca połączenie przychodzące (także przy rozłączeniu klienta).
void EndCall(User u)
{
    if (u.CallWith >= 0)
    {
        var partner = Find(u.CallWith);
        u.CallWith = -1;
        if (partner != null) { partner.CallWith = -1; Send(partner, x => { x.Put((byte)Msg.CallEnd); x.Put(u.Peer.Id); }); }
    }
    if (u.OutgoingTo >= 0)
    {
        var callee = Find(u.OutgoingTo);
        u.OutgoingTo = -1;
        if (callee != null) { callee.IncomingFrom = -1; Send(callee, x => { x.Put((byte)Msg.CallEnd); x.Put(u.Peer.Id); }); }
    }
    if (u.IncomingFrom >= 0)
    {
        var caller = Find(u.IncomingFrom);
        u.IncomingFrom = -1;
        if (caller != null) { caller.OutgoingTo = -1; Send(caller, x => { x.Put((byte)Msg.CallReply); x.Put(u.Peer.Id); x.Put(false); }); }
    }
}

// Admin zmienia limit użytkowników. Obowiązuje od razu dla nowych połączeń; osoby już połączone nie są rozłączane.
void DoSetMaxUsers(User u, NetDataReader r)
{
    if (!Has(u, Perm.ServerSettings)) { NoPerm(u); return; }
    int n = r.GetInt();
    if (n < 1 || n > Wire.MaxUsersLimit) { Err(u, "InvalidMaxUsers"); return; }
    cfg.MaxUsers = n;
    SaveConfig();
    Console.WriteLine($"Limit użytkowników: {n} (ustawił: {u.Nick})");
    Broadcast();
}

// Admin zmienia limit znaków opisu kanału. Dotyczy nowych i edytowanych opisów: istniejące, dłuższe opisy zostają, dopóki ktoś ich nie zmieni.
// Nowy limit trafia do klientów w stanie serwera (Broadcast), więc okno edycji kanału od razu go respektuje.
void DoSetMaxChannelDesc(User u, NetDataReader r)
{
    if (!Has(u, Perm.ServerSettings)) { NoPerm(u); return; }
    int n = r.GetInt();
    if (n < Wire.MinChannelDesc || n > Wire.MaxChannelDescLimit) { Err(u, "InvalidChannelDescLimit"); return; }
    cfg.MaxChannelDesc = n;
    SaveConfig();
    Console.WriteLine($"Limit znaków opisu kanału: {n} (ustawił: {u.Nick})");
    Broadcast();
}

/// <summary>Aktualny limit opisu kanału (z config.json, ograniczony do dozwolonego zakresu, także gdy ktoś wpisał głupią wartość ręcznie).</summary>
int DescLimit() => Math.Clamp(cfg.MaxChannelDesc, Wire.MinChannelDesc, Wire.MaxChannelDescLimit);

// ---------- dziennik zdarzeń ----------
List<LogInfo> LoadJournal()
{
    try { if (File.Exists(journalPath)) return ReadJson<List<LogInfo>>(journalPath) ?? new(); }
    catch (Exception ex) { Console.WriteLine($"Nie można odczytać {journalPath}: {ex.Message}"); }
    return new();
}

void SaveJournal()
{
    journalDirty = false; journalSavedAt = Environment.TickCount64;
    try { WriteAtomic(journalPath, JsonSerializer.Serialize(journal), false); }
    catch (Exception ex) { Console.WriteLine($"Nie można zapisać {journalPath}: {ex.Message}"); }
}

// Zapisuje zdarzenie z aktualną godziną i od razu wysyła je adminom, którzy mają otwarty dziennik.
/// <summary>Zdarzenie dla wszystkich zalogowanych: 1 = ktoś utracił połączenie, 2 = ktoś wrócił po utracie połączenia (klienty odtwarzają dźwięk).</summary>
void UserEvent(byte kind, int id)
{
    foreach (var o in users.Values.Where(x => x.LoggedIn).ToList())
        Send(o, x => { x.Put((byte)Msg.UserEvent); x.Put(kind); x.Put(id); });
}

void Journal(string nick, byte kind)
{
    var entry = new LogInfo(NowUnix(), nick, kind);
    journal.Add(entry);
    if (journal.Count > 2000) journal.RemoveRange(0, journal.Count - 2000);
    journalDirty = true;   // zapis w głównej pętli, najwyżej co 5 s (i przy zamknięciu serwera)
    foreach (var a in users.Values.Where(x => x.LoggedIn && x.WatchLog && Has(x, Perm.ViewLog)).ToList())
        Send(a, x => { x.Put((byte)Msg.LogEntry); x.Put(entry.Time); x.Put(entry.Nick); x.Put(entry.Kind); });
}

void DoWatchLog(User u, NetDataReader r)
{
    bool watch = r.GetBool();
    if (!Has(u, Perm.ViewLog)) { u.WatchLog = false; return; }
    u.WatchLog = watch;
    if (!watch) return;
    var inner = new NetDataWriter();
    Wire.WriteLog(inner, journal, 500);
    Transmit(u, inner.CopyData());
}

void DoClearLog(User u)
{
    if (!IsAdmin(u)) { NoPerm(u); return; }
    int n = journal.Count;
    journal.Clear();
    SaveJournal();
    Console.WriteLine($"Dziennik zdarzeń usunięty ({n} wpisów, usunął: {u.Nick})");
    var inner = new NetDataWriter();
    Wire.WriteLog(inner, journal, 500);   // pusta lista: otwarte dzienniki same się wyczyszczą
    var data = inner.CopyData();
    foreach (var a in users.Values.Where(x => x.LoggedIn && x.WatchLog && Has(x, Perm.ViewLog)).ToList()) Transmit(a, data);
}

void DoSetTitle(User u, NetDataReader r)
{
    if (!Has(u, Perm.ServerSettings)) { NoPerm(u); return; }
    cfg.ChannelsTitle = r.GetString(Wire.MaxTitle).Trim();
    SaveConfig();
    Console.WriteLine($"Nazwa listy kanałów: \"{cfg.ChannelsTitle}\" (ustawił: {u.Nick})");
    Broadcast();
}

/// <summary>Ping i czas online każdego zalogowanego: wszyscy widzą je przy nickach. Porcje po 100 osób, żeby wiadomość mieściła się w kilku pakietach.</summary>
void BroadcastStats()
{
    var everyone = users.Values.Where(u2 => u2.LoggedIn).ToList();
    if (everyone.Count == 0) return;
    long nowTick = Environment.TickCount64;
    foreach (var chunk in everyone.Chunk(100))
    {
        var rows = chunk.Select(u2 => (Id: u2.Peer.Id, Ping: (ushort)Math.Clamp(u2.Peer.Ping, 0, ushort.MaxValue), Secs: (uint)Math.Max(0, (nowTick - u2.LoginTick) / 1000))).ToList();
        foreach (var target in everyone)
            Send(target, x =>
            {
                x.Put((byte)Msg.UserStats); x.Put((ushort)rows.Count);
                foreach (var row in rows) { x.Put(row.Id); x.Put(row.Ping); x.Put(row.Secs); }
            });
    }
}

void SendRadioNow(User o) => Send(o, x => { x.Put((byte)Msg.RadioNow); x.Put(radioStation); x.Put(radioTitle); });

/// <summary>Opis z klienta: bez znaków sterujących (poza nową linią), przycięty do limitu ustawionego przez admina.</summary>
static string CleanDesc(string s, int max)
{
    s = new string(s.Replace("\r\n", "\n").Replace('\r', '\n').Where(c => c == '\n' || !char.IsControl(c)).ToArray()).Trim();
    return s.Length > max ? s[..max] : s;
}

/// <summary>Opisy kanałów (tylko niepuste): klient podmienia nimi całą swoją listę.</summary>
void SendChannelDescs(User o)
{
    var rows = channels.Where(c => !string.IsNullOrEmpty(c.Desc)).Select(c => (c.Id, c.Desc)).ToList();
    Send(o, x =>
    {
        x.Put((byte)Msg.ChannelDescs); x.Put((ushort)rows.Count);
        foreach (var (id, text) in rows) { x.Put(id); x.Put(text); }
    });
}

void BroadcastChannelDescs() { foreach (var o in users.Values.Where(x => x.LoggedIn).ToList()) SendChannelDescs(o); }

bool RadioListKnown() => radioListUrl == (cfg.RadioUrl ?? "") && radioList.Count > 0;
int RadioIdx() => radioList.Count == 0 ? 0 : Math.Clamp(cfg.RadioIndex, 0, radioList.Count - 1);

/// <summary>Radio: aktualny adres do odtwarzania (adres wybranej stacji) i kanał, plus konfiguracja i numer stacji. Dopóki lista stacji nie jest znana, klienci nie dostają adresu do odtwarzania.</summary>
void SendRadio(User o)
{
    string url = cfg.RadioUrl ?? "";
    if (url.Length == 0 || RadioListKnown())
    {
        string play = url.Length == 0 ? "" : radioList[RadioIdx()].Url;
        Send(o, x => { x.Put((byte)Msg.RadioInfo); x.Put(play); x.Put(cfg.RadioChannelId); });
    }
    int idx = RadioIdx(), count = RadioListKnown() ? radioList.Count : 0;
    string name = count > 0 ? radioList[idx].Name : "";
    Send(o, x => { x.Put((byte)Msg.RadioConfig); x.Put(url); x.Put((ushort)idx); x.Put((ushort)count); x.Put(name); });
}

void DoSetRadioStation(User u, NetDataReader r)
{
    if (!Has(u, Perm.ServerSettings)) { NoPerm(u); return; }
    int n = radioList.Count;
    if (!RadioListKnown() || n < 2) return;
    int i = (r.GetUShort() % n + n) % n;
    if (i == RadioIdx()) return;
    cfg.RadioIndex = i; SaveConfig();
    radioStation = radioTitle = "";   // nowa stacja: stare dane RDS tracą ważność
    Console.WriteLine($"Radio: stacja {i + 1}/{n} \"{radioList[i].Name}\" (zmienił: {u.Nick})");
    foreach (var o in users.Values.Where(x => x.LoggedIn).ToList()) { SendRadio(o); SendRadioNow(o); }
}

void DoSetRadio(User u, NetDataReader r)
{
    if (!Has(u, Perm.ServerSettings)) { NoPerm(u); return; }
    var url = r.GetString(Wire.MaxRadioUrl * 4).Trim();
    // tylko http(s), bez spacji; pusty adres wyłącza radio
    if (url.Length > 0 && (url.Length > Wire.MaxRadioUrl || url.Any(char.IsWhiteSpace) ||
        !Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
    { Err(u, "BadRadioUrl"); return; }
    int chId = r.AvailableBytes >= 4 ? r.GetInt() : cfg.RadioChannelId;   // starszy klient nie podaje kanału: zostaje dotychczasowy
    if (!channels.Any(c => c.Id == chId)) { Err(u, "BadRadioChannel"); return; }
    if (url != (cfg.RadioUrl ?? "")) { radioList = new(); radioListUrl = ""; cfg.RadioIndex = 0; }   // nowy adres: lista stacji wczytana od nowa
    cfg.RadioUrl = url; cfg.RadioChannelId = chId; SaveConfig();
    Console.WriteLine($"Radio: {(url.Length == 0 ? "wyłączone" : url)} na kanale {chId} (ustawił: {u.Nick})");
    radioStation = radioTitle = "";   // nowy adres: stare dane przestają obowiązywać, nowe przyjdą z najbliższego odczytu
    foreach (var o in users.Values.Where(x => x.LoggedIn).ToList()) { SendRadio(o); SendRadioNow(o); }
}

void DoWatchClients(User u, NetDataReader r)
{
    bool watch = r.GetBool();
    if (!Has(u, Perm.ViewClients)) { u.Watch = false; return; }
    u.Watch = watch;
    if (watch) SendClients(u);
}

void DoClientAction(User u, NetDataReader r)
{
    int id = r.GetInt(); byte act = r.GetByte(); var rank = (Rank)r.GetByte(); int cid = r.GetInt();
    var needed = act switch { Wire.ActSetRank => Perm.AssignRanks, Wire.ActKick => Perm.Kick, Wire.ActBan or Wire.ActUnban or Wire.ActForget => Perm.Ban, _ => Perm.None };
    if (needed == Perm.None || !Has(u, needed)) { NoPerm(u); return; }
    var rec = clients.Values.FirstOrDefault(x => x.Id == id);
    if (rec == null) return;
    if (rec == u.Rec) { Err(u, "SelfAction"); return; }
    if (act != Wire.ActSetRank && Protected(u, rec.Rank)) { NoPerm(u); return; }
    var online = users.Values.FirstOrDefault(o => o.LoggedIn && o.Rec == rec);
    switch (act)
    {
        case Wire.ActSetRank:
            if (!ValidRank(rank)) return;
            if (!CanAssign(u, rank, rec.Rank)) { NoPerm(u); return; }
            if (rank == Rank.ChannelAdmin && !channels.Any(c => c.Id == cid)) return;
            rec.Rank = rank; rec.AdminChannelId = rank == Rank.ChannelAdmin ? cid : -1;
            if (online != null) { online.Rank = rec.Rank; online.AdminChannelId = rec.AdminChannelId; Evict(online); }
            Console.WriteLine($"Ranga {rank} dla {rec.Nick} (nadał: {u.Nick}), zapisana na stałe");
            break;
        case Wire.ActBan:
            if (rec.Rank == Rank.Admin) { Err(u, "CannotBanAdmin"); return; }
            rec.Banned = true;
            Console.WriteLine($"Ban: {rec.Nick} (zbanował: {u.Nick})");
            if (online != null) { Err(online, "Banned"); online.Kicked = true; online.DisconnectAt = Environment.TickCount64 + 600; }
            break;
        case Wire.ActUnban:
            rec.Banned = false;
            Console.WriteLine($"Odbanowano: {rec.Nick} (przez: {u.Nick})");
            break;
        case Wire.ActForget:
            if (online != null) { Err(u, "ClientOnline"); return; }
            clients.Remove(rec.Key);
            Console.WriteLine($"Usunięto z rejestru: {rec.Nick} (przez: {u.Nick})");
            break;
        case Wire.ActKick:
            if (online == null) return;
            Err(online, "KickedFromServer", u.Nick);
            online.Kicked = true;
            online.DisconnectAt = Environment.TickCount64 + 600;   // chwila, żeby komunikat dotarł
            break;
        default: return;
    }
    SaveClients();
    Broadcast();   // odświeża też listę klientów adminów
}

void PruneClients()
{
    long limit = NowUnix() - 90L * 86400;   // nieaktywni od 90 dni, bez rangi i bez bana
    var old = clients.Where(kv => kv.Value.Rank == Rank.User && !kv.Value.Banned && kv.Value.LastSeen < limit).Select(kv => kv.Key).ToList();
    foreach (var k in old) clients.Remove(k);
    if (old.Count > 0) { SaveClients(); Console.WriteLine($"Usunięto z rejestru {old.Count} nieaktywnych klientów (ponad 90 dni)."); }
}

string IpOf(User u) { var a = u.Peer.Address; return (a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).ToString(); }
bool IpBlocked(User u) => ipFails.TryGetValue(IpOf(u), out var f) && f.BlockedUntil > Environment.TickCount64;

// Błędne hasło (serwera, admina lub kanału): licznik jest per adres IP, więc ponowne połączenie nie daje nowych prób.
// 5 błędów w 10 minut = blokada prób haseł na 1 min, każda kolejna seria podwaja czas (do ok. 64 min); godzina spokoju zeruje poziom.
void Fail(User u)
{
    var ip = IpOf(u); long now = Environment.TickCount64;
    if (!ipFails.TryGetValue(ip, out var f)) ipFails[ip] = f = new IpFail();
    if (now - f.LastFail > 10 * 60_000L) f.Count = 0;
    if (now - f.LastFail > 60 * 60_000L) f.Level = 0;
    f.LastFail = now;
    if (++f.Count < 5) return;
    long minutes = 1L << Math.Min(f.Level, 6);
    f.BlockedUntil = now + minutes * 60_000L; f.Level++; f.Count = 0;
    Console.WriteLine($"Zbyt wiele błędnych haseł z {ip}: blokada prób haseł na {minutes} min");
    u.DisconnectAt = Environment.TickCount64 + 400;   // chwila, żeby odpowiedź o błędnym haśle dotarła do klienta
}

// Limit wiadomości tekstowych (czat kanału i prywatne): 5 na 5 s na osobę.
bool ChatAllowed(User u)
{
    long now = Environment.TickCount64; var q = u.ChatTicks;
    while (q.Count > 0 && now - q.Peek() > 5000) q.Dequeue();
    if (q.Count >= 5) { Err(u, "RateLimited"); return false; }
    q.Enqueue(now);
    return true;
}

// Limit głosu: do MaxAudioPerSec pakietów na sekundę; 10 sekund z rzędu ponad limit = rozłączenie.
bool AudioAllowed(User u)
{
    long now = Environment.TickCount64;
    if (now - u.AudioWindow >= 1000)
    {
        if (u.AudioCount > MaxAudioPerSec)
        {
            if (++u.AudioStrikes >= 10) { Console.WriteLine($"Flood audio: rozłączono {u.Nick} ({IpOf(u)})"); u.Peer.Disconnect(); return false; }
        }
        else if (u.AudioStrikes > 0) u.AudioStrikes--;
        u.AudioWindow = now; u.AudioCount = 0;
    }
    return ++u.AudioCount <= MaxAudioPerSec;
}

void Transmit(User u, byte[] inner)
{
    if (u.Ctl == null) return;
    var o = new NetDataWriter();
    o.Put((byte)Pkt.Secure);
    o.Put(Crypto.Seal(u.Ctl, inner));
    u.Peer.Send(o, DeliveryMethod.ReliableOrdered);
}

void Send(User u, Action<NetDataWriter> build)
{
    var inner = new NetDataWriter();
    build(inner);
    Transmit(u, inner.CopyData());
}

void Broadcast()
{
    var chs = channels.Select(c => new ChannelInfo(c.Id, c.Name, c.Color, c.HasPw, (byte)c.Access)).ToList();
    var us = users.Values.Where(x => x.LoggedIn).Select(x => new UserInfo(x.Peer.Id, x.Nick, x.ChannelId, x.Rank, x.AdminChannelId, x.Avatar, x.Afk)).ToList();
    var inner = new NetDataWriter();
    Wire.WriteState(inner, chs, us, cfg.ChannelsTitle, cfg.MaxUsers, serverVersion, DescLimit());
    var bytes = inner.CopyData();
    var gw = new NetDataWriter();
    Wire.WriteGames(gw, users.Values.Where(x => x.LoggedIn && x.Game.Length > 0).Select(x => (x.Peer.Id, x.Game)).ToList());
    var gbytes = gw.CopyData();
    foreach (var o in users.Values.Where(x => x.LoggedIn)) { Transmit(o, bytes); Transmit(o, gbytes); }
    PushClients();
}

List<ChannelData> LoadChannels()
{
    if (File.Exists(chPath))
    {
        var l = ReadJson<List<ChannelData>>(chPath);
        if (l is { Count: > 0 } && l.Any(c => c.Id == LobbyId)) return l;
    }
    var def = new List<ChannelData>
    {
        new() { Id = 1, Name = "Lobby", Color = "#3DDC57" }, new() { Id = 2, Name = "Gaming", Color = "#3B82F6" },
        new() { Id = 3, Name = "Rozmowy", Color = "#A855F7" }, new() { Id = 4, Name = "AFK", Color = "#F5C518" }
    };
    WriteAtomic(chPath, JsonSerializer.Serialize(def, json));
    return def;
}

Dictionary<string, ClientRecord> LoadClients()
{
    var result = new Dictionary<string, ClientRecord>();
    try
    {
        if (File.Exists(clientsPath))
        {
            var list = ReadJson<List<ClientRecord>>(clientsPath) ?? new();
            foreach (var r in list.Where(x => !string.IsNullOrEmpty(x.Key))) result.TryAdd(r.Key, r);
        }
        else if (File.Exists(ranksPath))   // migracja ze starego ranks.json
        {
            var old = JsonSerializer.Deserialize<Dictionary<string, RankRecord>>(File.ReadAllText(ranksPath)) ?? new();
            long now = NowUnix();
            foreach (var (key, rr) in old)
                result[key] = new ClientRecord { Key = key, Nick = rr.Nick, Rank = rr.Rank, AdminChannelId = rr.AdminChannelId, FirstSeen = now, LastSeen = now };
            Console.WriteLine($"Zaimportowano {old.Count} rang z {ranksPath} do {clientsPath}.");
        }
    }
    catch (Exception ex) { Console.WriteLine($"Nie można odczytać rejestru klientów: {ex.Message}"); }
    int next = result.Count == 0 ? 1 : Math.Max(1, result.Values.Max(r => r.Id) + 1);
    var seen = new HashSet<int>();
    foreach (var r in result.Values)
        if (r.Id <= 0 || !seen.Add(r.Id)) { r.Id = next++; seen.Add(r.Id); }
    try { WriteAtomic(clientsPath, JsonSerializer.Serialize(result.Values.OrderBy(r => r.Id).ToList(), json)); } catch { }
    return result;
}

void SaveClients()
{
    try { WriteAtomic(clientsPath, JsonSerializer.Serialize(clients.Values.OrderBy(r => r.Id).ToList(), json)); }
    catch (Exception ex) { Console.WriteLine($"Nie można zapisać {clientsPath}: {ex.Message}"); }
}

void SaveChannels() => WriteAtomic(chPath, JsonSerializer.Serialize(channels, json));
void SaveConfig() => WriteAtomic(cfgPath, JsonSerializer.Serialize(cfg, json));

// Zapis atomowy: najpierw plik tymczasowy, potem podmiana (poprzednia wersja zostaje jako .bak). Awaria lub brak prądu w trakcie zapisu nie psuje pliku.
// Prawa dostępu istniejącego pliku są zachowane (config.json z hasłami ma 600), nowy plik powstaje z prawami 600.
static void WriteAtomic(string path, string text, bool backup = true)
{
    var tmp = path + ".tmp";
    using (var fs = new FileStream(tmp, new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite }))
    using (var w = new StreamWriter(fs, new System.Text.UTF8Encoding(false))) { w.Write(text); w.Flush(); fs.Flush(true); }
    if (File.Exists(path))
    {
        if (!OperatingSystem.IsWindows()) { try { File.SetUnixFileMode(tmp, File.GetUnixFileMode(path)); } catch { } }
        File.Replace(tmp, path, backup ? path + ".bak" : null);
    }
    else File.Move(tmp, path);
}

// Odczyt JSON; gdy plik jest uszkodzony, próbuje kopii .bak (z komunikatem w logu).
static T? ReadJson<T>(string path)
{
    try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path)); }
    catch (Exception ex) when (File.Exists(path + ".bak"))
    {
        Console.WriteLine($"Uszkodzony plik {path} ({ex.Message}). Wczytuję kopię {path}.bak.");
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path + ".bak"));
    }
}

// ---------- panel WWW: API ----------
// Wywoływane w głównej pętli (WebPanel.Pump), więc ma bezpośredni dostęp do stanu serwera. Panel działa jak Admin (bez sprawdzania rang),
// a dostęp do niego chroni hasło panelu (WebPanelPassword, logowanie z blokadą po błędnych próbach w WebPanel).
static string? JStr(JsonElement b, string k) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
static int? JInt(JsonElement b, string k) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
static bool? JBool(JsonElement b, string k) => b.ValueKind == JsonValueKind.Object && b.TryGetProperty(k, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;

ApiResult ApiFail(string code) => new(code switch { "NotFound" or "NotOnline" => 404, "RankNameTaken" or "RankLimit" or "ChannelLimit" or "ClientOnline" => 409, _ => 400 }, new { error = code });
ApiResult ApiDone() => new(200);

string RankName(Rank r) => r switch { Rank.User => "User", Rank.ChannelAdmin => "Channel Admin", Rank.Admin => "Admin", _ => RoleOf(r)?.Name ?? "User" };

ApiResult HandleApi(ApiCall c)
{
    var p = c.Path; var b = c.Body;
    string head = p.Length > 0 ? p[0] : "";
    int id = p.Length > 1 && int.TryParse(p[1], out var pid) ? pid : -1;
    string sub = p.Length > 2 ? p[2] : "";
    bool get = c.Method == "GET", post = c.Method == "POST", put = c.Method == "PUT", del = c.Method == "DELETE";
    string who = "Panel WWW, " + c.Ip;

    // ----- przegląd -----
    if (head == "status" && get && p.Length == 1)
        return new(200, new
        {
            online = users.Values.Count(x => x.LoggedIn), max = cfg.MaxUsers, channels = channels.Count, ranks = roles.Count,
            uptime = (Environment.TickCount64 - startTick) / 1000, version = serverVersion, title = cfg.ChannelsTitle
        });

    // ----- kanały -----
    if (head == "channels")
    {
        if (get && p.Length == 1)
            return new(200, channels.Select(ch => new
            {
                id = ch.Id, name = ch.Name, color = ch.Color, hasPassword = ch.HasPw, access = ch.Access,
                users = users.Values.Count(x => x.LoggedIn && x.ChannelId == ch.Id), isLobby = ch.Id == LobbyId
            }).ToList());

        if (post && p.Length == 1)
        {
            var name = (JStr(b, "name") ?? "").Trim(); var color = JStr(b, "color") ?? ""; var pwd = JStr(b, "password") ?? "";
            int access = JInt(b, "access") ?? 7;
            if (name.Length == 0 || name.Length > Wire.MaxChannelName || !colorRx.IsMatch(color)) return ApiFail("InvalidNameOrColor");
            if (pwd.Length > Wire.MaxPassword) return ApiFail("InvalidPassword");
            if (channels.Count >= Wire.MaxChannels) return ApiFail("ChannelLimit");
            var ch = new ChannelData { Id = nextChannelId++, Name = name, Color = color, Access = (access & AccessMask()) | 4 };
            ch.SetPassword(pwd);
            channels.Add(ch); SaveChannels(); Broadcast(); BroadcastChannelDescs();
            Console.WriteLine($"Kanał \"{name}\" utworzony ({who})");
            return new(200, new { id = ch.Id });
        }

        if (id >= 0 && put && p.Length == 2)
        {
            var ch = channels.FirstOrDefault(x => x.Id == id);
            if (ch == null) return ApiFail("NotFound");
            var name = (JStr(b, "name") ?? "").Trim(); var color = JStr(b, "color") ?? "";
            string mode = JStr(b, "passwordMode") ?? "keep"; var pwd = JStr(b, "password") ?? "";
            if (name.Length == 0 || name.Length > Wire.MaxChannelName || !colorRx.IsMatch(color)) return ApiFail("InvalidChannelData");
            if (pwd.Length > Wire.MaxPassword || (mode == "set" && pwd.Length == 0)) return ApiFail("InvalidPassword");
            ch.Name = name; ch.Color = color;
            if (id != LobbyId && JInt(b, "access") is int acc)   // Lobby jest zawsze otwarte
            {
                ch.Access = (acc & AccessMask()) | 4;
                foreach (var o in users.Values.Where(x => x.LoggedIn && x.ChannelId == id).ToList()) Evict(o);
            }
            if (mode == "remove") ch.SetPassword(null);
            else if (mode == "set") ch.SetPassword(pwd);
            SaveChannels(); Broadcast(); BroadcastChannelDescs();
            Console.WriteLine($"Kanał \"{name}\" zmieniony ({who})");
            return ApiDone();
        }

        if (id >= 0 && del && p.Length == 2)
        {
            if (id == LobbyId) return ApiFail("LobbyProtected");
            var ch = channels.FirstOrDefault(x => x.Id == id);
            if (ch == null || !DeleteChannel(id)) return ApiFail("NotFound");
            Console.WriteLine($"Kanał \"{ch.Name}\" usunięty ({who})");
            return ApiDone();
        }

        if (id >= 0 && post && sub == "move" && p.Length == 3)
        {
            if (JInt(b, "index") is not int idx) return ApiFail("InvalidChannelData");
            return MoveChannel(id, idx) ? ApiDone() : ApiFail("NotFound");
        }
    }

    // ----- użytkownicy online -----
    if (head == "users")
    {
        if (get && p.Length == 1)
            return new(200, users.Values.Where(x => x.LoggedIn).OrderBy(x => x.Since).Select(x => new
            {
                id = x.Peer.Id, clientId = x.Rec?.Id ?? 0, nick = x.Nick, channelId = x.ChannelId, rank = (int)x.Rank, rankName = RankName(x.Rank),
                afk = x.Afk, game = x.Game, address = x.Peer.Address.ToString()
            }).ToList());

        if (id >= 0 && post && p.Length == 3)
        {
            var t = Find(id);
            if (t == null) return ApiFail("NotOnline");
            if (sub == "move")
            {
                if (JInt(b, "channelId") is not int cid || !channels.Any(x => x.Id == cid)) return ApiFail("InvalidChannel");
                if (t.ChannelId != cid) { t.ChannelId = cid; Err(t, "MovedByAdmin", "Panel WWW"); Broadcast(); }
                return ApiDone();
            }
            if (sub == "lobby")
            {
                if (t.ChannelId != LobbyId) { t.ChannelId = LobbyId; Err(t, "MovedToLobby", "Panel WWW"); Broadcast(); }
                return ApiDone();
            }
            if (sub == "disconnect")
            {
                Err(t, "KickedFromServer", "Panel WWW");
                t.Kicked = true;
                t.DisconnectAt = Environment.TickCount64 + 600;   // chwila, żeby komunikat dotarł
                Console.WriteLine($"Rozłączono {t.Nick} ({who})");
                return ApiDone();
            }
        }
    }

    // ----- klienci (rejestr online i offline) -----
    if (head == "clients")
    {
        if (get && p.Length == 1)
            return new(200, clients.Values.OrderBy(r => r.Id).Select(r =>
            {
                var o = users.Values.FirstOrDefault(x => x.LoggedIn && x.Rec == r);
                var rank = o != null ? o.Rank : r.Rank;
                return new
                {
                    id = r.Id, nick = o?.Nick ?? r.Nick, online = o != null, channelId = o?.ChannelId ?? -1,
                    rank = (int)rank, rankName = RankName(rank), adminChannelId = o != null ? o.AdminChannelId : r.AdminChannelId,
                    banned = r.Banned, lastSeen = r.LastSeen, firstSeen = r.FirstSeen
                };
            }).ToList());

        if (id >= 0 && post && p.Length == 3)
        {
            var rec = clients.Values.FirstOrDefault(x => x.Id == id);
            if (rec == null) return ApiFail("NotFound");
            var online = users.Values.FirstOrDefault(o => o.LoggedIn && o.Rec == rec);
            switch (sub)
            {
                case "ban":
                    if (rec.Rank == Rank.Admin) return ApiFail("CannotBanAdmin");
                    rec.Banned = true;
                    Console.WriteLine($"Ban: {rec.Nick} ({who})");
                    if (online != null) { Err(online, "Banned"); online.Kicked = true; online.DisconnectAt = Environment.TickCount64 + 600; }
                    break;
                case "unban":
                    rec.Banned = false;
                    Console.WriteLine($"Odbanowano: {rec.Nick} ({who})");
                    break;
                case "forget":
                    if (online != null) return ApiFail("ClientOnline");
                    clients.Remove(rec.Key);
                    Console.WriteLine($"Usunięto z rejestru: {rec.Nick} ({who})");
                    break;
                case "disconnect":
                    if (online == null) return ApiFail("NotOnline");
                    Err(online, "KickedFromServer", "Panel WWW");
                    online.Kicked = true;
                    online.DisconnectAt = Environment.TickCount64 + 600;
                    Console.WriteLine($"Rozłączono {online.Nick} ({who})");
                    break;
                case "rank":
                {
                    if (JInt(b, "rank") is not int rk || rk < 0 || rk > 255 || !ValidRank((Rank)(byte)rk)) return ApiFail("InvalidRank");
                    var rank = (Rank)(byte)rk; int cid = JInt(b, "channelId") ?? -1;
                    if (rank == Rank.ChannelAdmin && !channels.Any(x => x.Id == cid)) return ApiFail("InvalidChannel");
                    rec.Rank = rank; rec.AdminChannelId = rank == Rank.ChannelAdmin ? cid : -1;
                    if (online != null) { online.Rank = rec.Rank; online.AdminChannelId = rec.AdminChannelId; Evict(online); }
                    Console.WriteLine($"Ranga {rank} dla {rec.Nick} ({who}), zapisana na stałe");
                    break;
                }
                default: return ApiFail("NotFound");
            }
            SaveClients();
            Broadcast();   // odświeża też listy klientów adminów
            return ApiDone();
        }
    }

    // ----- rangi własne -----
    if (head == "ranks")
    {
        if (get && p.Length == 1)
            return new(200, new
            {
                custom = roles.OrderBy(x => x.Id).Select(x => new { id = x.Id, name = x.Name, color = x.Color, perms = x.Perms }).ToList(),
                maxCustom = Wire.MaxRankId - Wire.FirstCustomRank + 1, maxName = Wire.MaxRankName,
                perms = Enum.GetValues<Perm>().Where(x => x != Perm.None).Select(x => new { key = x.ToString(), bit = (int)x }).ToList()
            });

        if (post && p.Length == 1)
        {
            int rid = JInt(b, "id") ?? Wire.NewRank;
            var name = (JStr(b, "name") ?? "").Trim(); var color = JStr(b, "color") ?? "";
            if (rid < 0 || rid > 255 || name.Length > Wire.MaxRankName) return ApiFail("InvalidRankData");
            var err = SaveRank((byte)rid, name, color, (JInt(b, "perms") ?? 0) & Wire.AllPerms, who);
            return err == null ? ApiDone() : ApiFail(err);
        }

        if (id >= Wire.FirstCustomRank && id <= Wire.MaxRankId && del && p.Length == 2)
            return DeleteRank((byte)id, who) ? ApiDone() : ApiFail("NotFound");
    }

    // ----- dziennik zdarzeń (najnowsze na górze) -----
    if (head == "log" && get && p.Length == 1)
    {
        int limit = c.Query.TryGetValue("limit", out var ls) && int.TryParse(ls, out var l0) ? Math.Clamp(l0, 1, 2000) : 100;
        return new(200, journal.TakeLast(limit).Reverse().Select(e => new { time = e.Time, nick = e.Nick, kind = (int)e.Kind }).ToList());
    }

    // ----- ustawienia serwera -----
    if (head == "settings" && p.Length == 1)
    {
        if (get)
            return new(200, new
            {
                title = cfg.ChannelsTitle, maxTitle = Wire.MaxTitle, maxUsers = cfg.MaxUsers, maxUsersLimit = Wire.MaxUsersLimit,
                maxChannelDesc = DescLimit(), minChannelDesc = Wire.MinChannelDesc, maxChannelDescLimit = Wire.MaxChannelDescLimit,
                serverPasswordEnabled = cfg.ServerPasswordEnabled, hasServerPassword = cfg.ServerPassword.Length > 0, maxPassword = Wire.MaxPassword
            });

        if (put)
        {
            var title = JStr(b, "title")?.Trim(); int? max = JInt(b, "maxUsers"); int? maxDesc = JInt(b, "maxChannelDesc"); bool? enabled = JBool(b, "serverPasswordEnabled"); var spw = JStr(b, "serverPassword");
            if (title != null && title.Length > Wire.MaxTitle) return ApiFail("InvalidTitle");
            if (max is < 1 or > Wire.MaxUsersLimit) return ApiFail("InvalidMaxUsers");
            if (maxDesc is < Wire.MinChannelDesc or > Wire.MaxChannelDescLimit) return ApiFail("InvalidChannelDescLimit");
            if (spw != null && spw.Length > Wire.MaxPassword) return ApiFail("InvalidPassword");
            bool enable = enabled ?? cfg.ServerPasswordEnabled;
            string newPw = string.IsNullOrEmpty(spw) ? cfg.ServerPassword : spw;
            if (enable && newPw.Length == 0) return ApiFail("EnterServerPassword");
            if (title != null) cfg.ChannelsTitle = title;
            if (max != null) cfg.MaxUsers = max.Value;
            if (maxDesc != null) cfg.MaxChannelDesc = maxDesc.Value;
            cfg.ServerPasswordEnabled = enable; cfg.ServerPassword = newPw;
            SaveConfig();
            Console.WriteLine($"Ustawienia serwera zmienione ({who}), hasło serwera {(enable ? "WŁĄCZONE" : "wyłączone")}");
            Broadcast();
            return ApiDone();
        }
    }

    return ApiFail("NotFound");
}

// ---------- start ----------
if (cfg.AdminPassword == DefaultAdminPwd)
    Console.WriteLine("UWAGA: AdminPassword w config.json ma wartość domyślną. Logowanie admina jest zablokowane do czasu jej zmiany.");
server.Start(cfg.Port);
Console.WriteLine($"Serwer działa na UDP {cfg.Port} (max {cfg.MaxUsers} osób, hasło serwera: {(cfg.ServerPasswordEnabled ? "TAK" : "nie")}). Ctrl+C aby zakończyć.");

// Panel WWW (opcjonalny): WebPanelEnabled=true + WebPanelPassword w config.json. Panel słucha po TCP na tym samym numerze portu co serwer głosowy (Port, UDP);
// starsze konfiguracje z WebPanelPort > 0 działają jak dotąd na tym osobnym porcie.
int webPort = cfg.WebPanelPort > 0 ? cfg.WebPanelPort : (cfg.WebPanelEnabled ? cfg.Port : 0);
WebPanel? web = null;
if (webPort > 0)
{
    if (webPort > 65535 || cfg.WebPanelPassword.Length < 8)
        Console.WriteLine("UWAGA: panel WWW wyłączony. WebPanelPassword musi mieć co najmniej 8 znaków (a WebPanelPort, jeśli go ustawiłeś, mieścić się w zakresie 1-65535).");
    else
    {
        web = new WebPanel(webPort, cfg.WebPanelBind, cfg.WebPanelPassword, HandleApi, Console.WriteLine);
        if (web.Start()) Console.WriteLine($"Panel WWW (API dla Voxly Web) działa na TCP {webPort} (dostęp: {(string.IsNullOrEmpty(cfg.WebPanelBind) ? "wszystkie adresy" : cfg.WebPanelBind)}).");
        else { web.Dispose(); web = null; }
    }
}

// Radio w tle: wczytanie listy stacji z playlisty (m3u/pls) i odczyt "RDS" bieżącej stacji (co ok. 15 s, tylko gdy ktoś jest na serwerze).
// Wyniki odbiera główna pętla (słownik użytkowników nie jest wielowątkowy).
_ = Task.Run(async () =>
{
    string listUrl = ""; List<RadioMeta.Station>? stations = null; var listAt = DateTime.MinValue;
    string streamFor = ""; string? stream = null; string lastRadioLog = "";
    while (true)
    {
        string url = cfg.RadioUrl ?? ""; int idx = cfg.RadioIndex; bool failed = false;
        try
        {
            if (url.Length == 0) { stations = null; listUrl = ""; lock (radioLock) radioPending = ("", 0, "", ""); }
            else if (users.Count > 0)
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                if (stations == null || url != listUrl || DateTime.UtcNow - listAt > TimeSpan.FromMinutes(10))
                {
                    stations = await RadioMeta.ReadStationsAsync(url, cts.Token); listUrl = url; listAt = DateTime.UtcNow; streamFor = "";
                    lock (radioLock) radioListPending = (url, stations);
                }
                if (stations.Count > 0)
                {
                    int i = Math.Clamp(idx, 0, stations.Count - 1);
                    var st = stations[i];
                    if (stream == null || streamFor != st.Url) { stream = await RadioMeta.ResolveStreamUrlAsync(st.Url, cts.Token); streamFor = st.Url; }
                    if (stream != null)
                    {
                        var nowPlaying = await RadioMeta.ReadNowAsync(stream, cts.Token);
                        lock (radioLock) radioPending = (url, i, nowPlaying.Station, nowPlaying.Title);
                        string line = $"Radio (RDS) [{i + 1}/{stations.Count}]: stacja='{nowPlaying.Station}', tytuł='{nowPlaying.Title}' [{nowPlaying.Note}]";
                        if (line != lastRadioLog) { Console.WriteLine(line); lastRadioLog = line; }   // do logu tylko przy zmianie
                    }
                }
            }
        }
        catch (Exception ex)   // błąd sieci: następna próba z ponownym wczytaniem
        {
            failed = true; stations = null; stream = null; streamFor = "";
            string line = $"Radio: błąd odczytu: {ex.GetType().Name}: {ex.Message}";
            if (line != lastRadioLog) { Console.WriteLine(line); lastRadioLog = line; }
        }
        // czekanie: krótko, gdy lista stacji jest jeszcze nieznana; przerywane zmianą adresu lub stacji
        int wait = failed ? 10 : (url.Length > 0 && stations == null) || users.Count == 0 ? 2 : 15;
        for (int i = 0; i < wait && (cfg.RadioUrl ?? "") == url && cfg.RadioIndex == idx; i++) await Task.Delay(1000);
    }
});

bool running = true;
Console.CancelKeyPress += (_, e) => { e.Cancel = true; running = false; };
AppDomain.CurrentDomain.ProcessExit += (_, _) => { running = false; if (journalDirty) SaveJournal(); };   // SIGTERM (systemd): dziennik zapisujemy, zanim proces zniknie

long lastCheck = 0, lastStats = 0, lastPurge = 0;
while (running)
{
    server.PollEvents();
    web?.Pump();   // polecenia z panelu WWW wykonujemy w tym wątku (stan serwera nie jest wielowątkowy)
    long now = Environment.TickCount64;
    if (now - lastCheck > 250)
    {
        lastCheck = now;
        if (now - lastStats > 3000) { lastStats = now; BroadcastStats(); }
        (string Url, List<RadioMeta.Station> List)? lp;
        (string Url, int Index, string Station, string Title)? rp;
        lock (radioLock) { lp = radioListPending; radioListPending = null; rp = radioPending; radioPending = null; }
        if (lp is { } l1 && l1.Url == (cfg.RadioUrl ?? ""))   // wczytano listę stacji: rozsyłamy adres do odtwarzania i konfigurację
        {
            bool same = radioListUrl == l1.Url && radioList.Select(x => x.Url).SequenceEqual(l1.List.Select(x => x.Url));
            radioList = l1.List; radioListUrl = l1.Url;
            cfg.RadioIndex = RadioIdx();
            if (!same) foreach (var o in users.Values.Where(x => x.LoggedIn).ToList()) SendRadio(o);
        }
        if (rp is { } r1 && r1.Url == cfg.RadioUrl && r1.Index == RadioIdx() && (r1.Station != radioStation || r1.Title != radioTitle))
        {
            radioStation = r1.Station; radioTitle = r1.Title;
            foreach (var o in users.Values.Where(x => x.LoggedIn).ToList()) SendRadioNow(o);
        }
        if (journalDirty && now - journalSavedAt > 5000) SaveJournal();
        if (now - lastPurge > 60_000)   // sprzątanie starych wpisów blokad haseł
        {
            lastPurge = now;
            foreach (var k in ipFails.Where(x => x.Value.BlockedUntil < now && now - x.Value.LastFail > 60 * 60_000L).Select(x => x.Key).ToList()) ipFails.Remove(k);
        }
        // rozłączamy połączenia, które nie zalogowały się w 10 s
        foreach (var u in users.Values.ToList())
        {
            if (!u.LoggedIn && now - u.Since > 10000) u.Peer.Disconnect();
            else if (u.DisconnectAt != 0 && now >= u.DisconnectAt) { u.DisconnectAt = 0; u.Peer.Disconnect(); }
        }
    }
    Thread.Sleep(1);
}
if (journalDirty) SaveJournal();
web?.Dispose();
server.Stop();

class User(NetPeer peer)
{
    public NetPeer Peer { get; } = peer;
    public AesGcm? Ctl { get; set; }
    public string Nick { get; set; } = "";
    public string? Key { get; set; }          // SHA-256 z ClientId (stała tożsamość klienta)
    public ClientRecord? Rec { get; set; }    // wpis w rejestrze klientów (null, gdy klient nie ma ClientId)
    public long DisconnectAt { get; set; }    // 0 = brak; inaczej moment (TickCount64), po którym rozłączamy
    public bool Kicked { get; set; }          // rozłączany przez admina (wyrzucenie lub ban)
    public bool WatchLog { get; set; }        // Admin ma otwarty dziennik
    public bool Watch { get; set; }           // Admin ma otwartą stronę „Klienci"
    public bool LoggedIn { get; set; }
    public long LoginTick { get; set; }       // moment zalogowania (TickCount64): do czasu online
    public Rank Rank { get; set; } = Rank.User;
    public int AdminChannelId { get; set; } = -1;
    public byte Avatar { get; set; }
    public bool Afk { get; set; }             // klient bezczynny od 2 minut
    public byte[]? AvatarImg { get; set; }    // własny awatar (spakowany), tylko w pamięci
    public long AvatarAt { get; set; }
    public string Game { get; set; } = "";    // gra z listy klienta (pusta = nie gra); tylko w pamięci
    public int CallWith { get; set; } = -1;   // ID rozmówcy w trwającej rozmowie prywatnej
    public int IncomingFrom { get; set; } = -1;
    public int OutgoingTo { get; set; } = -1;
    public int ChannelId { get; set; }
    public int Fails { get; set; }
    public Queue<long> ChatTicks { get; } = new();   // chwile ostatnich wiadomości tekstowych (limit 5 na 5 s)
    public long AudioWindow { get; set; }            // początek bieżącej sekundy liczenia pakietów głosu
    public int AudioCount { get; set; }
    public int AudioStrikes { get; set; }            // kolejne sekundy ponad limit pakietów głosu
    public long Since { get; } = Environment.TickCount64;
}

class RoleDef
{
    public byte Id { get; set; }
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#3B82F6";
    public int Perms { get; set; }
}

class RankRecord
{
    public string Nick { get; set; } = "";   // tylko dla czytelności pliku
    public Rank Rank { get; set; }
    public int AdminChannelId { get; set; } = -1;
}

class ClientRecord
{
    public int Id { get; set; }                       // numer wpisu w rejestrze (używany w poleceniach admina)
    public string Key { get; set; } = "";             // SHA-256 z ClientId
    public string Nick { get; set; } = "";            // ostatni znany nick
    public Rank Rank { get; set; }
    public int AdminChannelId { get; set; } = -1;
    public bool Banned { get; set; }
    public long FirstSeen { get; set; }               // czas uniksowy (s)
    public long LastSeen { get; set; }
}

class ChannelData
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#3B82F6";
    public string Desc { get; set; } = "";   // opis kanału (wyświetlany w kliencie po kliknięciu ikony)
    public int Access { get; set; } = 7;      // maska rang uprawnionych do wejścia (bit = id rangi: 1 User, 2 Channel Admin, 4 Admin, 8..128 własne)
    public string? Salt { get; set; }
    public string? Hash { get; set; }
    [JsonIgnore] public bool HasPw => Hash != null;

    public void SetPassword(string? pwd)
    {
        if (string.IsNullOrEmpty(pwd)) { Salt = null; Hash = null; return; }
        var s = RandomNumberGenerator.GetBytes(16);
        Salt = Convert.ToBase64String(s);
        Hash = Convert.ToBase64String(Pw.Hash(pwd, s));
    }

    public bool Check(string pwd) =>
        Hash == null || Salt == null ||
        CryptographicOperations.FixedTimeEquals(Pw.Hash(pwd, Convert.FromBase64String(Salt)), Convert.FromBase64String(Hash));
}

static class Pw
{
    public static byte[] Hash(string pwd, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(pwd, salt, 20000, HashAlgorithmName.SHA256, 32);

    public static string KeyOf(string clientId) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("voxly-client:" + clientId)));

    public static bool Same(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}

class Config
{
    public int Port { get; set; } = 9050;
    public string AdminPassword { get; set; } = "ZMIEN-MNIE-haslo-admina";
    public int MaxUsers { get; set; } = 30;
    public int MaxChannelDesc { get; set; } = Wire.DefaultChannelDesc;   // maks. liczba znaków opisu kanału (Wire.MinChannelDesc..Wire.MaxChannelDescLimit); zmienia Admin w kliencie albo w panelu WWW
    public bool PublicUserList { get; set; } = true;     // pokazuj nicki osób online na liście serwerów w kliencie (przed wejściem; ukryte, gdy serwer ma hasło)
    public bool ServerPasswordEnabled { get; set; } = false;
    public string ServerPassword { get; set; } = "";
    public int RadioIndex { get; set; } = 0;           // numer stacji z playlisty (m3u/pls), ustawiany przez admina kółkiem nad RDS
    public int RadioChannelId { get; set; } = 1;       // kanał, na którym gra radio (domyślnie Lobby)
    public string RadioUrl { get; set; } = "";       // adres radia (strumień albo playlista .m3u/.pls) grającego klientom w Lobby; pusty = wyłączone
    public string ChannelsTitle { get; set; } = "";   // własna nazwa listy kanałów (pusta = domyślna); ustawia Admin w kliencie
    public bool WebPanelEnabled { get; set; } = false;           // panel WWW (API dla Voxly Web) włączony; słucha po TCP na tym samym numerze portu co serwer głosowy (Port)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int WebPanelPort { get; set; } = 0;                   // opcjonalnie: osobny port TCP panelu (starsze konfiguracje); 0 = użyj Port
    public string WebPanelBind { get; set; } = "127.0.0.1";     // adres, na którym panel przyjmuje połączenia (127.0.0.1 = tylko lokalnie; 0.0.0.0 = każdy, tylko z HTTPS przed panelem)
    public string WebPanelPassword { get; set; } = "";           // hasło panelu WWW (co najmniej 8 znaków); panel ma pełne uprawnienia Admina
}

class IpFail
{
    public int Count { get; set; }                    // błędne hasła w bieżącym oknie 10 min
    public int Level { get; set; }                    // ile razy adres był już blokowany (wydłuża blokadę)
    public long LastFail { get; set; } = long.MinValue / 4;
    public long BlockedUntil { get; set; }            // TickCount64, do kiedy hasła z tego adresu nie są sprawdzane
}
