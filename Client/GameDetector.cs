using System.Diagnostics;
using System.IO;

namespace VoiceClient;

/// <summary>
/// Rozpoznaje uruchomioną grę z gotowej listy (po nazwie procesu, bez .exe). Tylko lista nazw procesów:
/// nie otwiera procesów gier, nie czyta ich pamięci i nie wstrzykuje niczego, więc nie ma kontaktu z anticheatami.
/// Programy spoza listy (przeglądarka, edytor itp.) nigdy nie są pokazywane.
/// </summary>
public static class GameDetector
{
    // nazwa procesu (bez .exe, wielkość liter bez znaczenia) -> nazwa wyświetlana. Kolejność = priorytet, gdy działa kilka gier.
    static readonly (string Process, string Name)[] Known =
    {
        ("cs2", "Counter-Strike 2"), ("csgo", "Counter-Strike: Global Offensive"),
        ("VALORANT-Win64-Shipping", "VALORANT"), ("League of Legends", "League of Legends"),
        ("dota2", "Dota 2"), ("r5apex", "Apex Legends"), ("r5apex_dx12", "Apex Legends"),
        ("FortniteClient-Win64-Shipping", "Fortnite"), ("RocketLeague", "Rocket League"),
        ("Overwatch", "Overwatch 2"), ("RainbowSix", "Rainbow Six Siege"), ("RainbowSix_Vulkan", "Rainbow Six Siege"),
        ("TslGame", "PUBG: BATTLEGROUNDS"), ("cod", "Call of Duty"), ("ModernWarfare", "Call of Duty: Modern Warfare"),
        ("iw3mp", "Call of Duty 4: Modern Warfare"), ("iw3sp", "Call of Duty 4: Modern Warfare"),
        ("MetroLL", "Metro: Last Light Redux"), ("metro", "Metro 2033 Redux"),
        ("BlackOpsColdWar", "Call of Duty: Black Ops Cold War"), ("Marvel-Win64-Shipping", "Marvel Rivals"),
        ("project8", "Deadlock"), ("left4dead2", "Left 4 Dead 2"), ("tf_win64", "Team Fortress 2"), ("gmod", "Garry's Mod"),
        ("GTA5", "Grand Theft Auto V"), ("GTA5_Enhanced", "Grand Theft Auto V"), ("RDR2", "Red Dead Redemption 2"),
        ("eldenring", "Elden Ring"), ("Cyberpunk2077", "Cyberpunk 2077"), ("witcher3", "The Witcher 3"),
        ("bg3", "Baldur's Gate 3"), ("bg3_dx11", "Baldur's Gate 3"), ("b1-Win64-Shipping", "Black Myth: Wukong"),
        ("MonsterHunterWilds", "Monster Hunter Wilds"), ("HogwartsLegacy", "Hogwarts Legacy"), ("Starfield", "Starfield"),
        ("SkyrimSE", "Skyrim"), ("Fallout4", "Fallout 4"), ("Wow", "World of Warcraft"), ("WowClassic", "World of Warcraft Classic"),
        ("ffxiv_dx11", "Final Fantasy XIV"), ("Diablo IV", "Diablo IV"), ("Hearthstone", "Hearthstone"),
        ("PathOfExile", "Path of Exile"), ("PathOfExile_x64", "Path of Exile"), ("destiny2", "Destiny 2"), ("Warframe.x64", "Warframe"),
        ("EscapeFromTarkov", "Escape from Tarkov"), ("RustClient", "Rust"), ("DayZ_x64", "DayZ"), ("SquadGame", "Squad"),
        ("HuntGame", "Hunt: Showdown"), ("ShooterGame", "ARK: Survival"), ("DeadByDaylight-Win64-Shipping", "Dead by Daylight"),
        ("Palworld-Win64-Shipping", "Palworld"), ("FactoryGame-Win64-Shipping", "Satisfactory"), ("valheim", "Valheim"),
        ("Helldivers2", "Helldivers 2"), ("LethalCompany", "Lethal Company"), ("Phasmophobia", "Phasmophobia"),
        ("SoTGame", "Sea of Thieves"), ("FallGuys_client_game", "Fall Guys"), ("Among Us", "Among Us"),
        ("Terraria", "Terraria"), ("Stardew Valley", "Stardew Valley"), ("Minecraft.Windows", "Minecraft"),
        ("RobloxPlayerBeta", "Roblox"), ("GenshinImpact", "Genshin Impact"), ("FC25", "EA SPORTS FC 25"), ("FC24", "EA SPORTS FC 24"),
        ("ForzaHorizon5", "Forza Horizon 5"), ("eurotrucks2", "Euro Truck Simulator 2"), ("acs", "Assetto Corsa"),

        // --- dodatkowe gry ze Steama (nazwy procesów; kolejność = priorytet, więc nowe są na końcu) ---
        // strzelanki i taktyczne
        ("hl", "Half-Life / Counter-Strike 1.6"),
        ("hl2", "Half-Life 2 / gra na silniku Source"),
        ("portal2", "Portal 2"),
        ("Discovery-Win64-Shipping", "THE FINALS"),
        ("bf6", "Battlefield 6"),
        ("BF2042", "Battlefield 2042"),
        ("bfv", "Battlefield V"),
        ("bf1", "Battlefield 1"),
        ("bf4", "Battlefield 4"),
        ("DeltaForceClient-Win64-Shipping", "Delta Force"),
        ("BlackOps3", "Call of Duty: Black Ops III"),
        ("t6mp", "Call of Duty: Black Ops II"),
        ("t6zm", "Call of Duty: Black Ops II"),
        ("BlackOpsMP", "Call of Duty: Black Ops"),
        ("BlackOps", "Call of Duty: Black Ops"),
        ("iw5mp", "Call of Duty: Modern Warfare 3 (2011)"),
        ("iw4mp", "Call of Duty: Modern Warfare 2 (2009)"),
        ("iw4sp", "Call of Duty: Modern Warfare 2 (2009)"),
        ("CoDWaWmp", "Call of Duty: World at War"),
        ("CoDWaW", "Call of Duty: World at War"),
        ("h1_mp64_ship", "Call of Duty: Modern Warfare Remastered"),
        ("HaloInfinite", "Halo Infinite"),
        ("MCC-Win64-Shipping", "Halo: The Master Chief Collection"),
        ("ReadyOrNotSteam-Win64-Shipping", "Ready or Not"),
        ("ReadyOrNot-Win64-Shipping", "Ready or Not"),
        ("payday2_win32_release", "PAYDAY 2"),
        ("PAYDAY3Client-Win64-Shipping", "PAYDAY 3"),
        ("Back4Blood", "Back 4 Blood"),
        ("Darktide", "Warhammer 40,000: Darktide"),
        ("vermintide2", "Warhammer: Vermintide 2"),
        ("HLL-Win64-Shipping", "Hell Let Loose"),
        ("Insurgency-Win64-Shipping", "Insurgency: Sandstorm"),
        ("arma3_x64", "Arma 3"),
        ("arma3", "Arma 3"),
        ("ArmaReforger", "Arma Reforger"),
        ("aces", "War Thunder"),
        ("NarakaBladepoint", "NARAKA: BLADEPOINT"),
        ("Brawlhalla", "Brawlhalla"),
        ("Goose Goose Duck", "Goose Goose Duck"),
        ("Stalker2-Win64-Shipping", "S.T.A.L.K.E.R. 2"),
        ("MetroExodus", "Metro Exodus"),
        ("Remnant2-Win64-Shipping", "Remnant II"),
        ("DeepRockGalactic", "Deep Rock Galactic"),
        ("FSD-Win64-Shipping", "Deep Rock Galactic"),
        // survival, współpraca i klimaty
        ("7DaysToDie", "7 Days to Die"),
        ("ProjectZomboid64", "Project Zomboid"),
        ("dontstarve_steam_x64", "Don't Starve Together"),
        ("Subnautica", "Subnautica"),
        ("SubnauticaZero", "Subnautica: Below Zero"),
        ("Raft", "Raft"),
        ("TheForest", "The Forest"),
        ("SonsOfTheForest", "Sons of the Forest"),
        ("Content Warning", "Content Warning"),
        ("REPO", "R.E.P.O."),
        ("Schedule I", "Schedule I"),
        ("enshrouded", "Enshrouded"),
        ("VRising", "V Rising"),
        ("Unturned", "Unturned"),
        ("Overcooked2", "Overcooked! 2"),
        ("ItTakesTwo", "It Takes Two"),
        ("Stray-Win64-Shipping", "Stray"),
        ("No Man's Sky", "No Man's Sky"),
        ("NMS", "No Man's Sky"),
        // RPG, akcja, przygodowe
        ("DarkSoulsIII", "Dark Souls III"),
        ("DarkSoulsII", "Dark Souls II"),
        ("DarkSoulsRemastered", "Dark Souls Remastered"),
        ("sekiro", "Sekiro: Shadows Die Twice"),
        ("armoredcore6", "Armored Core VI"),
        ("nightreign", "Elden Ring Nightreign"),
        ("MonsterHunterWorld", "Monster Hunter: World"),
        ("MonsterHunterRise", "Monster Hunter Rise"),
        ("re2", "Resident Evil 2"),
        ("re3", "Resident Evil 3"),
        ("re4", "Resident Evil 4"),
        ("re7", "Resident Evil 7"),
        ("re8", "Resident Evil Village"),
        ("DevilMayCry5", "Devil May Cry 5"),
        ("StreetFighter6", "Street Fighter 6"),
        ("Polaris-Win64-Shipping", "TEKKEN 8"),
        ("MK12", "Mortal Kombat 1"),
        ("TESV", "Skyrim (wersja podstawowa)"),
        ("OblivionRemastered-Win64-Shipping", "The Elder Scrolls IV: Oblivion Remastered"),
        ("Fallout76", "Fallout 76"),
        ("FalloutNV", "Fallout: New Vegas"),
        ("Fallout3", "Fallout 3"),
        ("Borderlands3", "Borderlands 3"),
        ("Borderlands2", "Borderlands 2"),
        ("Last Epoch", "Last Epoch"),
        ("PathOfExileSteam", "Path of Exile"),
        ("PathOfExile_x64Steam", "Path of Exile"),
        ("GhostOfTsushima", "Ghost of Tsushima"),
        ("GoW", "God of War"),
        ("GoWR", "God of War Ragnarök"),
        ("HorizonZeroDawn", "Horizon Zero Dawn"),
        ("HorizonForbiddenWest", "Horizon Forbidden West"),
        ("tlou-i", "The Last of Us Part I"),
        ("AlanWake2", "Alan Wake 2"),
        ("Control_DX12", "Control"),
        ("HITMAN3", "HITMAN World of Assassination"),
        ("HITMAN2", "HITMAN 2"),
        ("ACOdyssey", "Assassin's Creed Odyssey"),
        ("ACValhalla", "Assassin's Creed Valhalla"),
        ("ACOrigins", "Assassin's Creed Origins"),
        ("ACMirage", "Assassin's Creed Mirage"),
        ("ACShadows", "Assassin's Creed Shadows"),
        ("FarCry4", "Far Cry 4"),
        ("FarCry5", "Far Cry 5"),
        ("FarCry6", "Far Cry 6"),
        ("WatchDogs2", "Watch Dogs 2"),
        ("GTAIV", "Grand Theft Auto IV"),
        ("DyingLightGame", "Dying Light"),
        ("DyingLightGame_x64_rwdi", "Dying Light 2"),
        ("Dead Space", "Dead Space"),
        ("ManorLords-Win64-Shipping", "Manor Lords"),
        ("Cult Of The Lamb", "Cult of the Lamb"),
        ("EoCApp", "Divinity: Original Sin 2"),
        // indie i platformówki
        ("hollow_knight", "Hollow Knight"),
        ("Hades", "Hades"),
        ("Hades2", "Hades II"),
        ("Celeste", "Celeste"),
        ("Cuphead", "Cuphead"),
        ("VampireSurvivors", "Vampire Survivors"),
        ("Balatro", "Balatro"),
        ("Risk of Rain 2", "Risk of Rain 2"),
        ("GeometryDash", "Geometry Dash"),
        ("Stick Fight", "Stick Fight"),
        // strategie i symulatory
        ("CivilizationVI", "Sid Meier's Civilization VI"),
        ("CivilizationVI_DX12", "Sid Meier's Civilization VI"),
        ("CivilizationV", "Sid Meier's Civilization V"),
        ("AoE2DE_s", "Age of Empires II: Definitive Edition"),
        ("RelicCardinal", "Age of Empires IV"),
        ("Warhammer3", "Total War: WARHAMMER III"),
        ("stellaris", "Stellaris"),
        ("hoi4", "Hearts of Iron IV"),
        ("eu4", "Europa Universalis IV"),
        ("ck3", "Crusader Kings III"),
        ("victoria3", "Victoria 3"),
        ("factorio", "Factorio"),
        ("RimWorldWin64", "RimWorld"),
        ("OxygenNotIncluded", "Oxygen Not Included"),
        ("DSPGAME", "Dyson Sphere Program"),
        ("Cities", "Cities: Skylines"),
        ("Cities2", "Cities: Skylines II"),
        ("PlanetZoo", "Planet Zoo"),
        ("PlanetCoaster", "Planet Coaster"),
        ("TS4_x64", "The Sims 4"),
        ("KSP_x64", "Kerbal Space Program"),
        ("SpaceEngineers", "Space Engineers"),
        ("stormworks64", "Stormworks"),
        ("EliteDangerous64", "Elite Dangerous"),
        // wyścigi i sport
        ("amtrucks", "American Truck Simulator"),
        ("AC2-Win64-Shipping", "Assetto Corsa Competizione"),
        ("NeedForSpeedHeat", "Need for Speed Heat"),
        ("NeedForSpeedUnbound", "Need for Speed Unbound"),
        ("BeamNG.drive.x64", "BeamNG.drive"),
        ("FC26", "EA SPORTS FC 26"),
        ("NBA2K24", "NBA 2K24"),
        ("NBA2K25", "NBA 2K25"),
        ("NBA2K26", "NBA 2K26"),
        // MMO i sieciowe RPG
        ("eso64", "The Elder Scrolls Online"),
        ("Gw2-64", "Guild Wars 2"),
        ("LOSTARK", "Lost Ark"),
        ("NewWorld", "New World"),
        ("BlackDesert64", "Black Desert"),
        ("Albion-Online", "Albion Online"),
        ("ZenlessZoneZero", "Zenless Zone Zero"),
        ("RuneScape", "RuneScape"),
    };

    static readonly Dictionary<string, (string Name, int Prio)> Map = Build();
    static Dictionary<string, (string, int)> Build()
    {
        var d = new Dictionary<string, (string, int)>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Known.Length; i++) d.TryAdd(Known[i].Process, (Known[i].Name, i));
        return d;
    }

    // ---------- własne gry użytkownika: plik games.txt obok settings.json, linie "proces=Nazwa" ----------
    public static string CustomFile => Path.Combine(Path.GetDirectoryName(AppSettings.FilePathPublic)!, "games.txt");
    static Dictionary<string, string> _custom = new(StringComparer.OrdinalIgnoreCase);
    static DateTime _customStamp;

    const string Template =
        "# Własne gry dla opcji \"Pokaż innym, w co gram\".\r\n" +
        "# Jedna gra w linii: nazwa_procesu=Nazwa wyświetlana   (nazwa procesu bez .exe, wielkość liter bez znaczenia)\r\n" +
        "# Nazwę procesu znajdziesz w Menedżerze zadań (zakładka Szczegóły). Zmiany działają w ciągu kilku sekund.\r\n" +
        "# Linie zaczynające się od # są pomijane. Przykład:\r\n" +
        "# iw3mp=Call of Duty 4: Modern Warfare\r\n";

    /// <summary>Tworzy plik z instrukcją, jeśli go jeszcze nie ma.</summary>
    public static void EnsureCustomFile()
    {
        try { if (!File.Exists(CustomFile)) File.WriteAllText(CustomFile, Template, new System.Text.UTF8Encoding(true)); } catch { }
    }

    static void LoadCustom()
    {
        try
        {
            if (!File.Exists(CustomFile)) { _custom.Clear(); return; }
            var stamp = File.GetLastWriteTimeUtc(CustomFile);
            if (stamp == _customStamp) return;
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in File.ReadAllLines(CustomFile))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var proc = line[..eq].Trim(); var name = line[(eq + 1)..].Trim();
                if (proc.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) proc = proc[..^4];
                if (proc.Length > 0 && name.Length > 0) d[proc] = name.Length > 60 ? name[..60] : name;
            }
            _custom = d; _customStamp = stamp;
        }
        catch { /* uszkodzony plik: zostaje poprzednia lista */ }
    }

    /// <summary>Nazwa uruchomionej gry z listy albo pusty tekst. Wywoływać poza wątkiem UI (wylicza procesy).</summary>
    public static string Detect()
    {
        LoadCustom();
        string best = ""; int bestPrio = int.MaxValue;
        Process[] all;
        try { all = Process.GetProcesses(); } catch { return ""; }
        foreach (var p in all)
        {
            try
            {
                var pn = p.ProcessName;
                if (_custom.TryGetValue(pn, out var cn)) { best = cn; bestPrio = -1; }   // własne gry mają pierwszeństwo
                else if (Map.TryGetValue(pn, out var g) && g.Prio < bestPrio) { best = g.Name; bestPrio = g.Prio; }
            }
            catch { /* proces zakończył się w trakcie */ }
            finally { p.Dispose(); }
        }
        return best;
    }
}
