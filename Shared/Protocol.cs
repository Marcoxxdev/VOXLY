using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using LiteNetLib.Utils;

namespace VoiceShared;

public enum Rank : byte { User = 0, ChannelAdmin = 1, Admin = 2 }   // 3..7 = własne rangi zdefiniowane przez Admina (patrz RankDef)

/// <summary>Uprawnienia własnych rang (serwerowe). Admin ma wszystkie, User i Channel Admin mają stałe uprawnienia wbudowane.</summary>
[Flags]
public enum Perm
{
    None = 0,
    EnterAll = 1,         // wchodzi do każdego kanału (ignoruje listę dostępu rang i hasło kanału)
    ManageChannels = 2,   // tworzenie, edycja (nazwa, kolor, hasło, dostęp), usuwanie i kolejność kanałów
    MoveUsers = 4,        // przenoszenie użytkowników między kanałami i do Lobby
    Kick = 8,             // rozłączanie użytkowników z serwera
    Ban = 16,             // ban, odban i usuwanie klientów z rejestru
    AssignRanks = 32,     // nadawanie rang innym (tylko własnych rang i User, nie więcej uprawnień niż sam ma)
    ViewClients = 64,     // lista klientów (rejestr serwera)
    ViewLog = 128,        // dziennik zdarzeń
    ServerSettings = 256  // hasło serwera, limit osób, nazwa listy kanałów
}

/// <summary>Własna ranga: Id 3..7, nazwa, kolor (#RRGGBB), maska uprawnień (Perm).</summary>
public record RankDef(byte Id, string Name, string Color, int Perms);

// Typ pakietu UDP (pierwszy bajt).
public enum Pkt : byte
{
    Audio = 1,       // [Audio][seq u16][nonce12|tag16|Opus]  (C->S)   |  [Audio][ID nadawcy u16][seq u16][...] (S->C)
    Hello = 2,       // C->S, jawnie: klucz publiczny ECDH klienta
    HelloReply = 3,  // S->C, jawnie: klucz publiczny ECDH serwera + czy serwer wymaga hasła
    Secure = 4,      // oba kierunki: [nonce12|tag16|zaszyfrowane (Msg + dane)], klucz sesji z ECDH
    Whisper = 5      // szept: [Whisper][ID odbiorcy u16][seq u16][...] (C->S)  |  [Whisper][ID nadawcy u16][seq u16][...] (S->C)
}

// Komunikaty sterujące (wewnątrz Pkt.Secure).
public enum Msg : byte
{
    Login = 1,              // C->S: nick, hasło serwera, stały identyfikator klienta (ClientId), awatar (byte)
    Welcome = 2,            // S->C: ID, klucz głosu (32 B)
    LoginFailed = 3,        // S->C: kod błędu (np. ServerPasswordWrong)
    State = 4,              // S->C: kanały + użytkownicy
    Join = 5,               // C->S: id kanału, hasło kanału
    AdminLogin = 6,         // C->S: hasło administratora
    AdminResult = 7,        // S->C: ok, czy serwer wymaga hasła
    CreateChannel = 8,      // C->S: nazwa, kolor, hasło, dostęp (maska rang)[, opis]  (Admin)
    DeleteChannel = 9,      // C->S: id                             (Admin)
    EditChannel = 10,       // C->S: id, nazwa, kolor, tryb hasła, hasło, dostęp[, opis]  (Admin / Channel Admin tego kanału; dostęp zmienia tylko Admin)
    MoveChannel = 11,       // C->S: id, nowy indeks                (Admin)
    SetRank = 12,           // C->S: id użytkownika, ranga, id kanału (Admin)
    Kick = 13,              // C->S: id użytkownika (do Lobby)      (Admin / Channel Admin)
    SetServerPassword = 14, // C->S: włączone, hasło                (Admin)
    Chat = 15,              // C->S: tekst | S->C: id nadawcy, tekst
    Error = 16,             // S->C: kod błędu, argument (klient tłumaczy kod na swój język)
    SetAvatar = 17,         // C->S: numer awatara (0 = brak, 1..Wire.AvatarCount)
    WatchClients = 18,      // C->S: włączone (Admin): serwer wysyła i odświeża listę klientów
    ClientAction = 19,      // C->S: id klienta, akcja (Wire.Act*), ranga, id kanału   (Admin)
    ClientList = 20,        // S->C: rejestr klientów (online i offline)
    SetTitle = 21,          // C->S: nazwa listy kanałów widoczna u wszystkich (Admin; pusta = domyślna)
    MoveUser = 22,          // C->S: id użytkownika, id kanału (Admin przenosi innych)
    Dm = 23,                // C->S: id odbiorcy, tekst | S->C: id nadawcy, nick, tekst (wiadomość prywatna)
    CallInvite = 24,        // C->S: id adresata | S->C: id dzwoniącego, nick (rozmowa głosowa prywatna 1:1)
    CallReply = 25,         // C->S: id dzwoniącego, przyjęte? | S->C: id adresata, przyjęte?
    CallEnd = 26,           // C->S: zakończ/anuluj rozmowę | S->C: id rozmówcy, który zakończył
    SetAfk = 27,            // C->S: bezczynny od 2 min? (serwer rozsyła w stanie użytkowników)
    SetMaxUsers = 28,       // C->S: maksymalna liczba użytkowników na serwerze (Admin, 1..Wire.MaxUsersLimit)
    WatchLog = 29,          // C->S: włączone (Admin): serwer wysyła dziennik zdarzeń i na bieżąco nowe wpisy
    LogList = 30,           // S->C: dziennik (ostatnie wpisy, od najstarszego)
    LogEntry = 31,          // S->C: jeden nowy wpis dziennika
    SetGame = 32,           // C->S: nazwa gry z listy klienta (pusta = nie gra). Starsze serwery ignorują nieznany komunikat
    GameList = 33,          // S->C: [liczba u16][id użytkownika, nazwa gry]... tylko osoby, które grają. Starsze klienty ignorują
    SetAvatarImage = 34,    // C->S: własny awatar: spakowane (Deflate) piksele 64x64 BGRA, bajty z długością (puste = usuń). Starsze serwery ignorują
    AvatarImage = 35,       // S->C: id użytkownika, dane jak wyżej (puste = usunięty). Wysyłane przy zmianie i nowo zalogowanym. Starsze klienty ignorują
    RankDefs = 36,          // S->C: lista własnych rang [liczba u8][id, nazwa, kolor, uprawnienia i32]. Po zalogowaniu i po każdej zmianie. Starsze klienty ignorują
    SaveRank = 37,          // C->S: [id u8 (255 = nowa)][nazwa][kolor][uprawnienia i32]  (Admin)
    DeleteRank = 38,        // C->S: [id u8]  (Admin): osoby z tą rangą wracają do User
    SetRadio = 40,          // C->S: [adres (pusty = wyłączone)][id kanału]  (Admin / ranga z ServerSettings): radio grające na wybranym kanale (domyślnie Lobby); id kanału może zostać pominięte (starszy klient = bez zmiany kanału)
    RadioInfo = 41,         // S->C: [adres][id kanału]  aktualny adres radia i kanał, na którym gra (po zalogowaniu i przy każdej zmianie); pusty = brak
    SetMaxChannelDesc = 48, // C->S: [limit znaków opisu kanału i32]  (Admin / ranga z ServerSettings; Wire.MinChannelDesc..Wire.MaxChannelDescLimit). Starsze serwery ignorują nieznany komunikat
    ClearLog = 47,          // C->S: (tylko Admin) usuwa cały dziennik zdarzeń na serwerze; serwer odsyła pusty LogList do otwartych dzienników. Starsze serwery ignorują
    ChannelDescs = 46,      // S->C: [liczba u16]{[id kanału][opis]}  opisy kanałów (tylko niepuste); wysyłane po zalogowaniu i po każdej zmianie kanałów. Starsze klienty ignorują
    RadioConfig = 44,       // S->C: [skonfigurowany adres][numer stacji u16][liczba stacji u16][nazwa bieżącej stacji]  lista stacji z playlisty m3u/pls (liczba 0 = jeszcze nieznana)
    SetRadioStation = 45,   // C->S: [numer stacji u16]  (Admin / ranga z ServerSettings): przełącza stację radia dla wszystkich na kanale
    UserStats = 43,         // S->C: [liczba u16]{[id użytkownika][ping ms u16][sekundy online u32]}  co ok. 3 s dla wszystkich zalogowanych (ping i czas online widoczny przy nickach). Starsze klienty ignorują
    RadioNow = 42,          // S->C: [nazwa stacji][tytuł]  co aktualnie nadaje radio ("RDS"), odczytane przez serwer z metadanych ICY; puste = brak danych
    UserEvent = 39          // S->C: [rodzaj u8][id użytkownika]. Rodzaj 1 = utracił połączenie, 2 = wrócił po utracie połączenia. Wysyłane do wszystkich zalogowanych, przed odświeżonym stanem. Starsze klienty ignorują
}

public record ChannelInfo(int Id, string Name, string Color, bool HasPassword, byte Access);
/// <summary>Wpis w rejestrze klientów serwera (online lub offline). Id to numer wpisu w rejestrze, nie ID połączenia.</summary>
public record ClientInfo(int Id, string Nick, bool Online, int ChannelId, Rank Rank, int AdminChannelId, bool Banned, long LastSeen, long FirstSeen, bool You);
/// <summary>Wpis dziennika zdarzeń serwera. Kind: 1 = wejście, 2 = wyjście, 3 = utrata połączenia, 4 = rozłączony przez admina.</summary>
public record LogInfo(long Time, string Nick, byte Kind);
public record UserInfo(int Id, string Nick, int ChannelId, Rank Rank, int AdminChannelId, byte Avatar, bool Afk);

public static class Wire
{
    public const string ProtocolKey = "VOXLY-9";
    public const int MaxNick = 24, MaxChannelName = 32, MaxChat = 300, MaxChannels = 30, MaxPassword = 64, MaxClientId = 64, MaxTitle = 40, MaxRadioUrl = 300, DefaultChannelDesc = 1000, MinChannelDesc = 50, MaxChannelDescLimit = 2000, MaxDm = 500, MaxUsersLimit = 200, AvatarCount = 19;

    /// <summary>Maska dostępu do kanału: bit 1 = User, bit 2 = Channel Admin, bit 4 = Admin (Admin zawsze ma dostęp).</summary>
    public const byte AccessAll = 7;
    public static bool Allows(byte mask, Rank rank) => (mask & (1 << (int)rank)) != 0;

    public static void WriteState(NetDataWriter w, IReadOnlyList<ChannelInfo> channels, IReadOnlyList<UserInfo> users, string title, int maxUsers, string serverVersion, int maxChannelDesc = DefaultChannelDesc)
    {
        w.Put((byte)Msg.State);
        w.Put((ushort)channels.Count);
        foreach (var c in channels) { w.Put(c.Id); w.Put(c.Name); w.Put(c.Color); w.Put(c.HasPassword); w.Put(c.Access); }
        w.Put((ushort)users.Count);
        foreach (var u in users) { w.Put(u.Id); w.Put(u.Nick); w.Put(u.ChannelId); w.Put((byte)u.Rank); w.Put(u.AdminChannelId); w.Put(u.Avatar); w.Put(u.Afk); }
        w.Put(title); w.Put(maxUsers); w.Put(serverVersion);
        w.Put(maxChannelDesc);   // na końcu: starsze klienty przestają czytać po wersji serwera i go ignorują
    }

    // Wywołaj po odczytaniu bajtu Msg.State.
    public static (List<ChannelInfo>, List<UserInfo>, string, int, string, int) ReadState(NetDataReader r)
    {
        var channels = new List<ChannelInfo>();
        var users = new List<UserInfo>();
        int cc = r.GetUShort();
        for (int i = 0; i < cc; i++) channels.Add(new ChannelInfo(r.GetInt(), r.GetString(), r.GetString(), r.GetBool(), r.GetByte()));
        int uc = r.GetUShort();
        for (int i = 0; i < uc; i++) users.Add(new UserInfo(r.GetInt(), r.GetString(), r.GetInt(), (Rank)r.GetByte(), r.GetInt(), r.GetByte(), r.GetBool()));
        string title = r.GetString(); int maxUsers = r.GetInt(); string srvVer = r.GetString();
        int descMax = r.AvailableBytes >= 4 ? r.GetInt() : DefaultChannelDesc;   // starszy serwer nie wysyła limitu opisu
        return (channels, users, title, maxUsers, srvVer, Math.Clamp(descMax, MinChannelDesc, MaxChannelDescLimit));
    }

    // ---- własny awatar: surowe piksele 64x64 (premultiplied BGRA), więc odbiorca nie dekoduje żadnego formatu obrazu (nic do wykorzystania w pliku) ----
    public const int AvatarPx = 64, AvatarRaw = AvatarPx * AvatarPx * 4, MaxAvatarPacked = 24000;

    public static byte[] PackAvatar(byte[] raw)
    {
        using var ms = new MemoryStream();
        using (var ds = new DeflateStream(ms, CompressionLevel.SmallestSize, true)) ds.Write(raw, 0, raw.Length);
        return ms.ToArray();
    }

    /// <summary>Rozpakowuje awatar. Zwraca null, gdy dane są uszkodzone albo nie mają dokładnie AvatarRaw bajtów.</summary>
    public static byte[]? UnpackAvatar(byte[] packed)
    {
        if (packed.Length == 0 || packed.Length > MaxAvatarPacked) return null;
        try
        {
            using var ds = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            var buf = new byte[AvatarRaw];
            int n = 0;
            while (n < AvatarRaw) { int r = ds.Read(buf, n, AvatarRaw - n); if (r == 0) break; n += r; }
            if (n != AvatarRaw || ds.ReadByte() != -1) return null;
            return buf;
        }
        catch { return null; }
    }

    public const int MaxRankName = 24, AllPerms = 511;
    public const byte FirstCustomRank = 3, MaxRankId = 7, NewRank = 255;

    public static void WriteRankDefs(NetDataWriter w, IReadOnlyList<RankDef> list)
    {
        w.Put((byte)Msg.RankDefs);
        w.Put((byte)list.Count);
        foreach (var d in list) { w.Put(d.Id); w.Put(d.Name); w.Put(d.Color); w.Put(d.Perms); }
    }

    // Wywołaj po odczytaniu bajtu Msg.RankDefs.
    public static List<RankDef> ReadRankDefs(NetDataReader r)
    {
        var l = new List<RankDef>();
        int n = r.GetByte();
        for (int i = 0; i < n; i++) l.Add(new RankDef(r.GetByte(), r.GetString(MaxRankName), r.GetString(16), r.GetInt() & AllPerms));
        return l;
    }

    public const int MaxGame = 40;

    /// <summary>Czyści nazwę gry z sieci: bez znaków sterujących, przycięta do MaxGame.</summary>
    public static string CleanGame(string s)
    {
        var t = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        return t.Length > MaxGame ? t[..MaxGame] : t;
    }

    public static void WriteGames(NetDataWriter w, IReadOnlyList<(int Id, string Game)> list)
    {
        w.Put((byte)Msg.GameList);
        w.Put((ushort)list.Count);
        foreach (var (id, game) in list) { w.Put(id); w.Put(game); }
    }

    // Wywołaj po odczytaniu bajtu Msg.GameList.
    public static Dictionary<int, string> ReadGames(NetDataReader r)
    {
        var d = new Dictionary<int, string>();
        int n = r.GetUShort();
        for (int i = 0; i < n; i++) { int id = r.GetInt(); d[id] = CleanGame(r.GetString(MaxGame * 4)); }
        return d;
    }

    // ---- stan serwera bez logowania (lista serwerów na ekranie łączenia) ----
    // Wiadomości bez połączenia (LiteNetLib): zapytanie [StatusQuery][nonce],
    // odpowiedź [StatusReply][nonce][online][max][hasło?][nazwa][wersja]([lista?][liczba][nick]...).
    // Serwer ujawnia liczbę osób, limit, czy jest hasło, nazwę i wersję. Lista nicków (ostatni, opcjonalny człon) jest
    // wysyłana tylko wtedy, gdy admin na to pozwala (Config.PublicUserList) i serwer nie ma hasła wejścia.
    // Starsze serwery nie dopisują tego członu, a starsze klienty go ignorują.
    public const string StatusQuery = "VOXLY-STATUS?", StatusReply = "VOXLY-STATUS!";
    const int StatusNamesMaxCount = 60, StatusNamesMaxBytes = 900;   // odpowiedź musi zmieścić się w jednym datagramie

    public static void WriteStatusQuery(NetDataWriter w, int nonce) { w.Put(StatusQuery); w.Put(nonce); }

    /// <param name="names">Nicki osób online albo null, gdy lista ma pozostać ukryta.</param>
    public static void WriteStatusReply(NetDataWriter w, int nonce, int online, int max, bool password, string title, string version, IEnumerable<string>? names = null)
    {
        w.Put(StatusReply); w.Put(nonce); w.Put((ushort)Math.Clamp(online, 0, ushort.MaxValue)); w.Put((ushort)Math.Clamp(max, 0, ushort.MaxValue));
        w.Put(password); w.Put(title ?? ""); w.Put(version ?? "");
        w.Put(names != null);
        if (names == null) return;
        var list = new List<string>(); int bytes = 0;
        foreach (var n in names)
        {
            int b = System.Text.Encoding.UTF8.GetByteCount(n) + 2;
            if (list.Count >= StatusNamesMaxCount || bytes + b > StatusNamesMaxBytes) break;
            list.Add(n); bytes += b;
        }
        w.Put((byte)list.Count);
        foreach (var n in list) w.Put(n);
    }

    /// <param name="names">Lista nicków albo null (serwer jej nie udostępnia lub jest starszej wersji).</param>
    public static bool TryReadStatusReply(NetDataReader r, out int nonce, out int online, out int max, out bool password, out string title, out string version, out List<string>? names)
    {
        nonce = online = max = 0; password = false; title = version = ""; names = null;
        try
        {
            if (r.GetString(32) != StatusReply) return false;
            nonce = r.GetInt(); online = r.GetUShort(); max = r.GetUShort(); password = r.GetBool();
            title = r.GetString(MaxTitle * 4); version = r.GetString(32);
        }
        catch { return false; }
        try
        {
            if (r.AvailableBytes > 0 && r.GetBool())
            {
                int n = r.GetByte(); var list = new List<string>(n);
                for (int i = 0; i < n; i++) list.Add(r.GetString(MaxNick * 4));
                names = list;
            }
        }
        catch { names = null; }   // uszkodzony człon opcjonalny nie unieważnia reszty odpowiedzi
        return true;
    }

    // akcje Admina na kliencie (Msg.ClientAction)
    public const byte ActSetRank = 1, ActBan = 2, ActUnban = 3, ActForget = 4, ActKick = 5;

    public static void WriteClients(NetDataWriter w, IReadOnlyList<ClientInfo> list)
    {
        w.Put((byte)Msg.ClientList);
        int n = Math.Min(list.Count, 2000);
        w.Put((ushort)n);
        for (int i = 0; i < n; i++)
        {
            var c = list[i];
            w.Put(c.Id); w.Put(c.Nick); w.Put(c.Online); w.Put(c.ChannelId); w.Put((byte)c.Rank); w.Put(c.AdminChannelId);
            w.Put(c.Banned); w.Put(c.LastSeen); w.Put(c.FirstSeen); w.Put(c.You);
        }
    }

    public static void WriteLog(NetDataWriter w, IReadOnlyList<LogInfo> list, int max)
    {
        w.Put((byte)Msg.LogList);
        int n = Math.Min(list.Count, max);
        w.Put((ushort)n);
        for (int i = list.Count - n; i < list.Count; i++) { w.Put(list[i].Time); w.Put(list[i].Nick); w.Put(list[i].Kind); }
    }

    // Wywołaj po odczytaniu bajtu Msg.LogList.
    public static List<LogInfo> ReadLog(NetDataReader r)
    {
        var list = new List<LogInfo>();
        int n = r.GetUShort();
        for (int i = 0; i < n; i++) list.Add(new LogInfo(r.GetLong(), r.GetString(), r.GetByte()));
        return list;
    }

    // Wywołaj po odczytaniu bajtu Msg.ClientList.
    public static List<ClientInfo> ReadClients(NetDataReader r)
    {
        var list = new List<ClientInfo>();
        int n = r.GetUShort();
        for (int i = 0; i < n; i++)
            list.Add(new ClientInfo(r.GetInt(), r.GetString(), r.GetBool(), r.GetInt(), (Rank)r.GetByte(), r.GetInt(),
                r.GetBool(), r.GetLong(), r.GetLong(), r.GetBool()));
        return list;
    }
}

public static class Crypto
{
    public static ECDiffieHellman NewKey() => ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

    /// <summary>Klucz sesji (32 B) = SHA-256 ze wspólnego sekretu ECDH.</summary>
    public static byte[] Derive(ECDiffieHellman mine, byte[] otherPublicKey)
    {
        using var other = ECDiffieHellman.Create();
        other.ImportSubjectPublicKeyInfo(otherPublicKey, out _);
        return mine.DeriveKeyFromHash(other.PublicKey, HashAlgorithmName.SHA256);
    }

    /// <summary>AES-256-GCM: [nonce 12][tag 16][szyfrogram].</summary>
    public static byte[] Seal(AesGcm aes, ReadOnlySpan<byte> plain)
    {
        var res = new byte[28 + plain.Length];
        RandomNumberGenerator.Fill(res.AsSpan(0, 12));
        aes.Encrypt(res.AsSpan(0, 12), plain, res.AsSpan(28), res.AsSpan(12, 16));
        return res;
    }

    public static byte[]? Open(AesGcm aes, ReadOnlySpan<byte> data)
    {
        if (data.Length < 28) return null;
        var plain = new byte[data.Length - 28];
        try { aes.Decrypt(data[..12], data[28..], data[12..28], plain); }
        catch { return null; }   // zły klucz lub uszkodzony pakiet
        return plain;
    }
}
