using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using VoiceShared;

namespace VoiceClient;

/// <summary>Paleta kolorów interfejsu (jeden motyw).</summary>
public sealed record Palette(Color Bg, Color Deep, Color Panel, Color Card, Color CardHead, Color Line, Color Text, Color Muted, Color Accent, Color AccentSoft, Color AccentDeep);

public static class Theme
{
    public static Brush B(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }

    /// <summary>Dostępne motywy: dark (domyślny), red, green, blue, cyan, magenta. Każdy użytkownik wybiera własny.</summary>
    public static readonly string[] Names = { "dark", "red", "green", "blue", "cyan", "magenta" };
    public static string Name { get; private set; } = "dark";

    // kolory bieżącego motywu: odczytywane w chwili tworzenia okien i elementów (XAML używa DynamicResource o tych samych nazwach)
    public static Brush Bg { get; private set; } = null!;
    public static Brush Deep { get; private set; } = null!;
    public static Brush Panel { get; private set; } = null!;
    public static Brush Card { get; private set; } = null!;
    public static Brush CardHead { get; private set; } = null!;
    public static Brush Line { get; private set; } = null!;
    public static Brush Text { get; private set; } = null!;
    public static Brush Muted { get; private set; } = null!;
    public static Brush Accent { get; private set; } = null!;
    public static Brush AccentSoft { get; private set; } = null!;
    public static Brush AccentDeep { get; private set; } = null!;

    public static readonly Brush Green = B("#3DDC57");   // "online" i mówiący użytkownik: niezależne od motywu

    static Color Hex(string h) => (Color)ColorConverter.ConvertFromString(h);

    static Color C(double h, double s, double l)
    {
        var (r, g, b) = ColorMath.Rgb(h, s, l);
        return Color.FromRgb(r, g, b);
    }

    // ciemna paleta z odcieniem danej barwy: tło, panele, karty i akcent w jednej tonacji
    static Palette Make(double h, double tint, double accS, double accL) => new(
        C(h, tint, .085), C(h, tint, .055), C(h, tint, .115), C(h, tint, .165), C(h, tint, .215), C(h, tint * .8, .28),
        C(h, .25, .93), C(h, .18, .64), C(h, accS, accL), C(h, .5, .26), C(h, .55, .21));

    public static Palette GetPalette(string name) => name switch
    {
        "red" => Make(0, .30, .78, .55),
        "green" => Make(140, .30, .60, .42),
        "blue" => Make(218, .42, .85, .58),
        "cyan" => Make(186, .38, .85, .42),
        "magenta" => Make(310, .30, .65, .56),
        _ => new Palette(Hex("#141922"), Hex("#0F131A"), Hex("#1B212C"), Hex("#262D3B"), Hex("#313A4D"), Hex("#3A4356"),
                         Hex("#E6E9EF"), Hex("#8B93A5"), Hex("#2F7BEA"), Hex("#24385E"), Hex("#1F3A5F"))
    };

    static Brush Fz(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    static Theme() { Apply("dark"); }

    /// <summary>Przełącza motyw: podmienia pędzle w zasobach aplikacji, więc cały interfejs (DynamicResource) odświeża się od razu.</summary>
    public static void Apply(string name)
    {
        if (!Names.Contains(name)) name = "dark";
        Name = name;
        var p = GetPalette(name);
        Bg = Fz(p.Bg); Deep = Fz(p.Deep); Panel = Fz(p.Panel); Card = Fz(p.Card); CardHead = Fz(p.CardHead); Line = Fz(p.Line);
        Text = Fz(p.Text); Muted = Fz(p.Muted); Accent = Fz(p.Accent); AccentSoft = Fz(p.AccentSoft); AccentDeep = Fz(p.AccentDeep);
        var res = Application.Current?.Resources;
        if (res == null) return;
        res["Bg"] = Bg; res["Deep"] = Deep; res["Panel"] = Panel; res["Card"] = Card; res["CardHead"] = CardHead; res["Line"] = Line;
        res["Text"] = Text; res["Muted"] = Muted; res["Accent"] = Accent; res["AccentSoft"] = AccentSoft; res["AccentDeep"] = AccentDeep;
    }

    static readonly Brush[] Av = new[] { "#2F7BEA", "#8E5BD9", "#E0653D", "#2FA7A0", "#C94B8B", "#7A8B2E", "#D1A32A", "#5B6EE1" }
        .Select(B).ToArray();
    public static Brush Avatar(string nick)
    {
        int h = 0;
        foreach (var ch in nick) h = h * 31 + ch;
        return Av[Math.Abs(h % Av.Length)];
    }
}

public class Notify : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Raise(params string[] names)
    {
        foreach (var n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }
}

public class UserVM : Notify
{
    public int Id { get; set; }
    public int ChannelId { get; set; }
    public int AdminChannelId { get; set; } = -1;
    public bool IsMe { get; set; }
    public string ChannelName { get; set; } = "";

    string _nick = "";
    public string Nick { get => _nick; set { _nick = value; Raise(nameof(Nick), nameof(Initial), nameof(AvatarText), nameof(AvatarBrush)); } }
    Rank _rank;
    public Rank Rank
    {
        get => _rank;
        set { _rank = value; Raise(nameof(Rank), nameof(BadgeText), nameof(BadgeVis), nameof(BadgeBg), nameof(BadgeFg)); }
    }
    bool _speaking;
    public bool IsSpeaking
    {
        get => _speaking;
        set { if (_speaking == value) return; _speaking = value; Raise(nameof(IsSpeaking), nameof(RingBrush), nameof(NickBrush)); }
    }

    int _avatarId;
    public int AvatarId
    {
        get => _avatarId;
        set { _avatarId = value; Raise(nameof(AvatarId), nameof(AvatarText), nameof(AvatarFont), nameof(AvatarFontSize), nameof(AvatarBrush)); }
    }

    bool _canManage;
    /// <summary>Czy zalogowany użytkownik może zarządzać tą osobą (ranga, przeniesienie do Lobby).</summary>
    public bool CanManageUser { get => _canManage; set { if (_canManage == value) return; _canManage = value; Raise(nameof(CanManageUser), nameof(ManageVis)); } }
    public Visibility ManageVis => CanManageUser ? Visibility.Visible : Visibility.Collapsed;

    // ----- AFK, wiadomości prywatne -----
    bool _afk;
    public bool Afk { get => _afk; set { if (_afk == value) return; _afk = value; Raise(nameof(Afk), nameof(AfkVis), nameof(AvatarOpacity)); } }
    public Visibility AfkVis => Afk ? Visibility.Visible : Visibility.Collapsed;
    public double AvatarOpacity => Afk ? 0.5 : 1.0;
    string _game = "";
    public string Game { get => _game; set { if (_game == value) return; _game = value; Raise(nameof(Game), nameof(GameText), nameof(GameVis)); } }
    public string GameText => Game.Length > 0 ? Loc.T("playing", Game) : "";
    public Visibility GameVis => Game.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    int _unread;
    public int Unread { get => _unread; set { _unread = value; Raise(nameof(Unread), nameof(UnreadText)); } }
    public string UnreadText => Unread > 0 ? Unread.ToString() : "";
    public Visibility DmVis => IsMe ? Visibility.Collapsed : Visibility.Visible;

    // ----- głośność tego rozmówcy (lokalnie) -----
    int _volume = 100;
    bool _userMuted;
    public int Volume { get => _volume; set { _volume = Math.Clamp(value, 0, 200); RaiseVol(); } }
    public bool UserMuted { get => _userMuted; set { _userMuted = value; RaiseVol(); } }
    void RaiseVol() => Raise(nameof(Volume), nameof(UserMuted), nameof(VolumeText), nameof(VolumeGlyph), nameof(VolumeBrush));
    public float Gain => UserMuted ? 0f : Volume / 100f;
    public Visibility VolumeVis => IsMe ? Visibility.Collapsed : Visibility.Visible;
    public string VolumeGlyph => UserMuted || Volume == 0 ? "\uE74F" : "\uE767";
    public string VolumeText => UserMuted ? Loc.T("vol_muted") : Volume == 100 ? "" : Volume + "%";
    public Brush VolumeBrush => UserMuted || Volume == 0 ? Theme.B("#FF7B7B") : Volume != 100 ? Theme.B("#6AB7F0") : Theme.Muted;

    public string Initial => Nick.Length > 0 ? Nick[..1].ToUpperInvariant() : "?";
    Brush? _customAvatar;
    /// <summary>Własny awatar (obrazek przesłany przez użytkownika); ma pierwszeństwo przed gotowym.</summary>
    public Brush? CustomAvatar
    {
        get => _customAvatar;
        set { if (ReferenceEquals(_customAvatar, value)) return; _customAvatar = value; Raise(nameof(CustomAvatar), nameof(AvatarText), nameof(AvatarBrush)); }
    }
    public string AvatarText => CustomAvatar != null || Avatars.Has(AvatarId) ? "" : Initial;   // przy awatarze-obrazku bez litery
    public FontFamily AvatarFont => Avatars.TextFont;
    public double AvatarFontSize => 15;
    public Brush AvatarBrush => CustomAvatar ?? (Avatars.Has(AvatarId) ? Avatars.Image(AvatarId) : Theme.Avatar(Nick));
    // ping i godzina wejścia na serwer (z serwera, widoczne przy nicku, na końcu wiersza)
    public static bool ShowStats = true;
    int _pingMs = -1;
    DateTime? _since;   // od kiedy jest online (czas lokalny)
    public void SetStats(int pingMs, int onlineSecs)
    {
        // Własny ping pochodzi z klienta (SetOwnPing), tak samo jak wartość na dole okna, więc obie zawsze pokazują to samo.
        // Pomiar serwera (inny moment, inna strona połączenia) służy tu tylko jako wartość startowa, zanim klient zmierzy swoją.
        if (!IsMe || _pingMs < 0) _pingMs = pingMs;
        var s = DateTime.Now.AddSeconds(-onlineSecs);
        if (_since == null || Math.Abs((s - _since.Value).TotalSeconds) > 5) _since = s;   // stabilna godzina (bez migania przy sekundowych różnicach)
        Raise(nameof(PingText), nameof(PingBrush), nameof(OnlineText), nameof(StatsVis));
    }
    /// <summary>Własny ping z lokalnego pomiaru klienta: ta sama liczba, która jest pokazywana na dole okna obok szyfrowania.</summary>
    public void SetOwnPing(int pingMs)
    {
        if (_pingMs == pingMs) return;
        _pingMs = pingMs;
        Raise(nameof(PingText), nameof(PingBrush), nameof(StatsVis));
    }
    public void RefreshStatsVisibility() => Raise(nameof(StatsVis));
    public Visibility StatsVis => ShowStats && (_pingMs >= 0 || _since != null) ? Visibility.Visible : Visibility.Collapsed;
    public string PingText => _pingMs >= 0 ? Loc.T("ping_label", _pingMs) : "";

    static readonly Color PingGood = Color.FromRgb(0x3D, 0xDC, 0x57), PingMid = Color.FromRgb(0xF5, 0xA6, 0x23), PingBad = Color.FromRgb(0xFF, 0x3B, 0x3B);
    static Color Lerp(Color a, Color b, double t) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    /// <summary>Płynna zmiana koloru wraz ze wzrostem pingu: zielony do 30 ms, potem przez pomarańczowy (ok. 130 ms) do czerwonego (od 260 ms).</summary>
    public static Color PingColor(int ms)
    {
        if (ms <= 30) return PingGood;
        if (ms >= 260) return PingBad;
        return ms <= 130 ? Lerp(PingGood, PingMid, (ms - 30) / 100.0) : Lerp(PingMid, PingBad, (ms - 130) / 130.0);
    }
    public Brush PingBrush { get { var b = new SolidColorBrush(PingColor(_pingMs < 0 ? 0 : _pingMs)); b.Freeze(); return b; } }

    /// <summary>Od której godziny jest online i jak długo: "Online od: 14:32 (01:25)" (gdy wszedł wcześniej niż dziś: "12.12 14:32").</summary>
    public string OnlineText
    {
        get
        {
            if (_since is not { } t) return "";
            var up = DateTime.Now - t; if (up < TimeSpan.Zero) up = TimeSpan.Zero;
            string since = t.Date == DateTime.Today ? t.ToString("HH:mm") : t.ToString("dd.MM HH:mm");
            return Loc.T("online_since", since) + $" ({(int)up.TotalHours:00}:{up.Minutes:00})";   // w nawiasie: jak długo trwa sesja (HH:MM)
        }
    }

    bool _private;
    /// <summary>Trwa rozmowa prywatna z tą osobą (albo to Ty w takiej rozmowie): mówienie jest wtedy podświetlone na czerwono.</summary>
    public bool IsPrivate
    {
        get => _private;
        set { if (_private == value) return; _private = value; Raise(nameof(IsPrivate), nameof(RingBrush), nameof(NickBrush)); }
    }
    public static readonly Brush PrivateRed = Theme.B("#FF0000");
    public Brush RingBrush => IsSpeaking ? (IsPrivate ? PrivateRed : Theme.Green) : Brushes.Transparent;
    public Brush NickBrush => IsSpeaking ? (IsPrivate ? PrivateRed : Theme.Green) : Theme.Text;

    public string BadgeText => Rank == Rank.User ? "" : RankRegistry.Name(Rank).ToUpperInvariant();
    public Visibility BadgeVis => Rank == Rank.User ? Visibility.Collapsed : Visibility.Visible;
    public Brush BadgeBg => RankRegistry.Badge(Rank).Bg;
    public Brush BadgeFg => RankRegistry.Badge(Rank).Fg;
    public void RefreshBadge() => Raise(nameof(BadgeText), nameof(BadgeVis), nameof(BadgeBg), nameof(BadgeFg));

    /// <summary>Odświeża pędzle zależne od motywu po jego zmianie.</summary>
    public void RefreshTheme() => Raise(nameof(NickBrush), nameof(VolumeBrush), nameof(AvatarBrush));
}

public class ChannelVM : Notify
{
    public int Id { get; set; }
    string _name = "";
    public string Name { get => _name; set { _name = value; Raise(nameof(Name)); } }
    string _color = "#3B82F6";
    public string Color { get => _color; set { _color = value; Raise(nameof(Color), nameof(ColorBrush)); } }
    bool _pw;
    public bool HasPassword { get => _pw; set { _pw = value; Raise(nameof(HasPassword), nameof(LockVis)); } }
    byte _access = 7;
    public byte Access { get => _access; set { _access = value; Raise(nameof(Access), nameof(AccessVis), nameof(AccessText)); } }
    public Visibility AccessVis => Access == 7 ? Visibility.Collapsed : Visibility.Visible;
    public string AccessText => string.Join(", ", new[] { (1, "User"), (2, "Channel Admin"), (4, "Admin") }
        .Where(x => (Access & x.Item1) != 0).Select(x => x.Item2));
    bool _denied;
    /// <summary>Ranga zalogowanego użytkownika nie ma wstępu do tego kanału.</summary>
    public bool Denied { get => _denied; set { _denied = value; Raise(nameof(Denied), nameof(HeadOpacity)); } }
    public double HeadOpacity => Denied ? 0.5 : 1.0;
    string _radioText = "";
    /// <summary>"RDS": nazwa radia i bieżący utwór na kanale, na którym gra radio (pusty = nie pokazuj).</summary>
    public string RadioText { get => _radioText; set { if (_radioText == value) return; _radioText = value; Raise(nameof(RadioText), nameof(RadioVis)); } }
    string _desc = "";
    /// <summary>Opis kanału (ustawia go ten, kto edytuje kanał). Pusty = brak ikony informacji przy nazwie.</summary>
    public string Desc { get => _desc; set { if (_desc == value) return; _desc = value; Raise(nameof(Desc), nameof(DescVis)); } }
    public Visibility DescVis => string.IsNullOrEmpty(Desc) ? Visibility.Collapsed : Visibility.Visible;
    string _radioTip = "";
    public string RadioTip { get => _radioTip; set { if (_radioTip == value) return; _radioTip = value; Raise(nameof(RadioTip)); } }   // podpowiedź przy RDS (także o zmianie stacji kółkiem)
    public Visibility RadioVis => string.IsNullOrEmpty(RadioText) ? Visibility.Collapsed : Visibility.Visible;
    public Brush ColorBrush => Theme.B(Color);
    public Visibility LockVis => HasPassword ? Visibility.Visible : Visibility.Collapsed;
    public ObservableCollection<UserVM> Users { get; } = new();
}

/// <summary>Wiersz listy klientów serwera (online i offline) widoczny dla Admina.</summary>
public class ClientVM : Notify
{
    public int Id { get; set; }
    public string Nick { get; private set; } = "";
    public bool Online { get; private set; }
    public int ChannelId { get; private set; } = -1;
    public string ChannelName { get; private set; } = "";
    public Rank Rank { get; private set; }
    public int AdminChannelId { get; private set; } = -1;
    public bool Banned { get; private set; }
    public long LastSeen { get; private set; }
    public long FirstSeen { get; private set; }
    public bool You { get; private set; }

    public void Update(ClientInfo i, string channelName)
    {
        Nick = i.Nick; Online = i.Online; ChannelId = i.ChannelId; ChannelName = channelName; Rank = i.Rank;
        AdminChannelId = i.AdminChannelId; Banned = i.Banned; LastSeen = i.LastSeen; FirstSeen = i.FirstSeen; You = i.You;
        RefreshText();
        Raise(nameof(Online), nameof(Banned), nameof(Rank), nameof(SortKey), nameof(Nick), nameof(Initial), nameof(AvatarBrush),
              nameof(BadgeVis), nameof(BadgeBg), nameof(BadgeFg), nameof(BannedVis), nameof(YouVis), nameof(ManageVis), nameof(RowOpacity), nameof(StatusBrush));
    }

    /// <summary>Teksty zależne od języka i od czasu ("5 min temu").</summary>
    public void RefreshText() => Raise(nameof(StatusText), nameof(SubText), nameof(BadgeText));

    public string StatusText => Banned ? Loc.T("cl_banned") : Online ? Loc.T("cl_online") : Loc.T("cl_offline");
    public Brush StatusBrush => Banned ? Theme.B("#D9363E") : Online ? Theme.Green : Theme.B("#5A6275");
    public string SubText => Online
        ? (ChannelName.Length > 0 ? Loc.T("cl_in_channel", ChannelName) : Loc.T("cl_online"))
        : Loc.T("cl_last_seen", Ago(LastSeen));
    public string SortKey => (Online ? "0" : "1") + Nick.ToLowerInvariant();
    public void RefreshTheme() => Raise(nameof(NickBrush));

    public string Initial => Nick.Length > 0 ? Nick[..1].ToUpperInvariant() : "?";
    public Brush AvatarBrush => Theme.Avatar(Nick);
    public Brush NickBrush => Theme.Text;
    public double RowOpacity => Online ? 1.0 : 0.72;
    public Visibility BannedVis => Banned ? Visibility.Visible : Visibility.Collapsed;
    public Visibility YouVis => You ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ManageVis => You ? Visibility.Collapsed : Visibility.Visible;
    public string BadgeText => Rank == Rank.User ? "" : RankRegistry.Name(Rank).ToUpperInvariant();
    public Visibility BadgeVis => Rank == Rank.User ? Visibility.Collapsed : Visibility.Visible;
    public Brush BadgeBg => RankRegistry.Badge(Rank).Bg;
    public Brush BadgeFg => RankRegistry.Badge(Rank).Fg;
    public void RefreshBadge() => Raise(nameof(BadgeText), nameof(BadgeVis), nameof(BadgeBg), nameof(BadgeFg));

    public static string Ago(long unix)
    {
        var then = DateTimeOffset.FromUnixTimeSeconds(unix);
        var d = DateTimeOffset.UtcNow - then;
        if (d.TotalMinutes < 1) return Loc.T("ago_now");
        if (d.TotalHours < 1) return Loc.T("ago_min", (int)d.TotalMinutes);
        if (d.TotalDays < 1) return Loc.T("ago_hour", (int)d.TotalHours);
        if (d.TotalDays < 30) return Loc.T("ago_day", (int)d.TotalDays);
        return then.ToLocalTime().ToString("yyyy-MM-dd");
    }

    public static string Full(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}

/// <summary>Wiersz listy zapisanych serwerów na ekranie łączenia.</summary>
public class ServerVM : Notify
{
    public ServerEntry Entry { get; }
    public ServerVM(ServerEntry e) { Entry = e; }
    bool _sel;
    public bool IsSelected { get => _sel; set { _sel = value; Raise(nameof(IsSelected), nameof(RowBg), nameof(RowBorder)); } }
    public string Name => Entry.Name;
    public string Host => Entry.Host;
    public Brush RowBg => IsSelected ? Theme.AccentSoft : Theme.Card;
    public Brush RowBorder => IsSelected ? Theme.Accent : Brushes.Transparent;
    public void Refresh() => Raise(nameof(Name), nameof(Host));
    public void RefreshTheme() => Raise(nameof(RowBg), nameof(RowBorder), nameof(OnlineText), nameof(OnlineBrush), nameof(CurrentBrush));

    // serwer, z którym jesteśmy teraz połączeni (zakładka "Serwery")
    bool _cur;
    public bool IsCurrent { get => _cur; set { if (_cur == value) return; _cur = value; Raise(nameof(IsCurrent), nameof(CurrentBrush), nameof(CurrentVis), nameof(SwitchVis)); } }
    public Brush CurrentBrush => IsCurrent ? Theme.Green : Theme.Line;
    public Visibility CurrentVis => IsCurrent ? Visibility.Visible : Visibility.Collapsed;
    public Visibility SwitchVis => IsCurrent ? Visibility.Collapsed : Visibility.Visible;

    // liczba osób online (odpowiedź serwera na zapytanie o stan)
    public PingState Ping { get; private set; }
    public int Online { get; private set; }
    public int Max { get; private set; }
    public bool HasPassword { get; private set; }
    public string Title { get; private set; } = "";
    public IReadOnlyList<string>? Names { get; private set; }   // nicki osób online; null = serwer nie udostępnia listy
    public void SetStatus(PingState state, int online, int max, bool pwd, string title, IReadOnlyList<string>? names = null)
    {
        Ping = state; Online = online; Max = max; HasPassword = pwd; Title = title; Names = state == PingState.Ok ? names : null;
        Raise(nameof(OnlineText), nameof(OnlineBrush), nameof(OnlineTip));
    }
    /// <summary>Podpowiedź po najechaniu myszką na serwer w oknie łączenia: kto jest teraz online.</summary>
    public string OnlineTip => Ping switch
    {
        PingState.Ok => Names == null ? Loc.T("srv_tip_hidden")
            : Names.Count == 0 ? Loc.T("srv_tip_empty")
            : Loc.T("srv_tip_head", Online) + "\n" + string.Join("\n", Names.Select(n => "• " + n))
              + (Online > Names.Count ? "\n" + Loc.T("srv_tip_more", Online - Names.Count) : ""),
        PingState.NoResponse => Loc.T("srv_noresp"),
        _ => "…"
    };
    public string OnlineText => Ping switch
    {
        PingState.Ok => (HasPassword ? "\uD83D\uDD12 " : "") + Loc.T("srv_online", Online, Max),
        PingState.NoResponse => Loc.T("srv_noresp"),
        _ => "…"
    };
    public Brush OnlineBrush => Ping switch
    {
        PingState.Ok => Max > 0 && Online >= Max ? Theme.B("#FF7B7B") : Theme.Green,
        PingState.NoResponse => Theme.B("#FF7B7B"),
        _ => Theme.Muted
    };
}

/// <summary>Wiersz dziennika zdarzeń serwera (panel admina).</summary>
public class LogVM : Notify
{
    public LogInfo Info { get; }
    public LogVM(LogInfo info) { Info = info; }
    public string TimeText => DateTimeOffset.FromUnixTimeSeconds(Info.Time).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
    public string Nick => Info.Nick;
    public string KindText => Info.Kind switch
    {
        1 => Loc.T("log_join"), 2 => Loc.T("log_leave"), 3 => Loc.T("log_lost"), 4 => Loc.T("log_kick"), _ => "?"
    };
    public Brush KindBrush => Info.Kind switch
    {
        1 => Theme.Green, 2 => Theme.Muted, 3 => Theme.B("#FF7B7B"), 4 => Theme.B("#F5A623"), _ => Theme.Text
    };
    public void RefreshText() => Raise(nameof(KindText));
}
