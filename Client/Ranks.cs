using System.Windows.Media;
using VoiceShared;

namespace VoiceClient;

/// <summary>Własne rangi z serwera (nazwa, kolor, uprawnienia) oraz nazwy, kolory i opisy wszystkich rang w interfejsie.</summary>
public static class RankRegistry
{
    static Dictionary<byte, RankDef> _defs = new();

    /// <summary>Własne rangi (id 3..7) posortowane po id.</summary>
    public static IReadOnlyList<RankDef> Custom => _defs.Values.OrderBy(d => d.Id).ToList();
    public static void Set(IEnumerable<RankDef> defs) => _defs = defs.ToDictionary(d => d.Id);
    public static void Clear() => _defs = new();
    public static RankDef? Get(Rank r) => _defs.TryGetValue((byte)r, out var d) ? d : null;

    public static string Name(Rank r) => r switch
    {
        Rank.Admin => "Admin", Rank.ChannelAdmin => "Channel Admin", Rank.User => "User",
        _ => Get(r)?.Name ?? "Rank " + (byte)r
    };

    /// <summary>Maska uprawnień rangi (Admin ma wszystkie; User i Channel Admin mają tylko stałe, wbudowane).</summary>
    public static int Perms(Rank r) => r == Rank.Admin ? Wire.AllPerms : (Get(r)?.Perms ?? 0);

    /// <summary>Bity wszystkich istniejących własnych rang (do maski dostępu do kanału).</summary>
    public static byte CustomAccessMask => (byte)_defs.Keys.Aggregate(0, (m, id) => m | (1 << id));

    public static readonly (Perm Perm, string Key)[] PermList =
    {
        (Perm.EnterAll, "enterall"), (Perm.ManageChannels, "managechannels"), (Perm.MoveUsers, "moveusers"), (Perm.Kick, "kick"),
        (Perm.Ban, "ban"), (Perm.AssignRanks, "assignranks"), (Perm.ViewClients, "viewclients"), (Perm.ViewLog, "viewlog"),
        (Perm.ServerSettings, "serversettings")
    };

    /// <summary>Krótki opis uprawnień rangi, np. "Wyrzucanie z serwera, Ban".</summary>
    public static string Summary(int perms)
    {
        var l = PermList.Where(x => (perms & (int)x.Perm) != 0).Select(x => Loc.T("perm_" + x.Key)).ToList();
        return l.Count == 0 ? Loc.T("rk_noperms") : string.Join(", ", l);
    }

    /// <summary>Kolory plakietki rangi (tło półprzezroczyste, tekst w kolorze rangi).</summary>
    public static (Brush Bg, Brush Fg) Badge(Rank r)
    {
        if (r == Rank.Admin) return (Theme.B("#33F5C518"), Theme.B("#F5C518"));
        if (r == Rank.ChannelAdmin) return (Theme.B("#334AA3E0"), Theme.B("#6AB7F0"));
        return BadgeFor(Get(r)?.Color ?? "#4AA3E0");
    }

    public static (Brush Bg, Brush Fg) BadgeFor(string color)
    {
        var c = System.Text.RegularExpressions.Regex.IsMatch(color, "^#[0-9A-Fa-f]{6}$") ? color : "#4AA3E0";
        return (Theme.B("#33" + c[1..]), Theme.B(c));
    }
}
