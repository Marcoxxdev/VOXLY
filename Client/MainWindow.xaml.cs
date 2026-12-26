using System.IO;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using VoiceShared;

namespace VoiceClient;

public partial class MainWindow : Window
{
    const int LobbyId = 1;
    const string DragFormat = "voxly.channel";
    const string UserFormat = "voxly.user";

    readonly AppSettings _s = AppSettings.Load();
    readonly VoiceEngine _e;
    readonly ObservableCollection<ChannelVM> _channels = new();
    readonly Dictionary<int, UserVM> _uv = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly DispatcherTimer _retryTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    bool _loading = true;
    string _capture = "";   // który skrót czeka na klawisz: "ptt", "mic", "spk" albo "" (żaden)
    // automatyczne ponowne łączenie
    bool _wasConnected, _reconnecting, _trying, _syncLang;
    int _attempt, _countdown, _port = 9050;
    string _host = "", _srvName = "", _lastReason = "";
    int _myId, _tick, _myChannel = LobbyId, _myAdminCh = -1;
    Rank _myRank = Rank.User;
    ChannelVM? _downChannel;
    Point _dragStart;

    bool IsAdmin => _myRank == Rank.Admin;

    // ---------- uprawnienia (Admin: wszystkie; własne rangi: wg ustawień z serwera; Channel Admin: tylko swój kanał) ----------
    int MyPerms => RankRegistry.Perms(_myRank);
    bool Has(Perm p) => (MyPerms & (int)p) == (int)p;
    bool IsScopedCa(int channelId) => _myRank == Rank.ChannelAdmin && _myAdminCh == channelId;
    bool CanEnter(ChannelVM c) => Has(Perm.EnterAll) || IsScopedCa(c.Id) || Wire.Allows(c.Access, _myRank);

    /// <summary>Czy cel o randze t jest chroniony przed wyrzuceniem, banem i przenoszeniem (te same zasady co na serwerze).</summary>
    bool IsProtected(Rank t)
    {
        if (IsAdmin) return false;
        if (t == Rank.Admin) return true;
        if (_myRank == Rank.ChannelAdmin) return false;
        if (t == Rank.ChannelAdmin) return true;
        return RankRegistry.Get(t) is { } d && (d.Perms & ~MyPerms) != 0;
    }

    /// <summary>Czy wolno zmienić rangę osobie, która ma teraz target (Admin: zawsze; inni: tylko User i własne rangi).</summary>
    bool CanAssignTo(Rank target) =>
        IsAdmin || (Has(Perm.AssignRanks) && target is not (Rank.Admin or Rank.ChannelAdmin)
                    && (RankRegistry.Get(target) is not { } d || (d.Perms & ~MyPerms) == 0));

    /// <summary>Własne rangi, które mogę nadać (bez tych z większymi uprawnieniami niż moje).</summary>
    IReadOnlyList<RankDef> AssignableRanks() => RankRegistry.Custom.Where(d => IsAdmin || (d.Perms & ~MyPerms) == 0).ToList();

    /// <summary>Przenoszenie do Lobby: Admin i rangi z uprawnieniem MoveUsers dowolnych osób, Channel Admin osób ze swojego kanału.</summary>
    bool CanMoveUser(UserVM t) => t.Id != _myId && !IsProtected(t.Rank) && t.ChannelId != LobbyId && (Has(Perm.MoveUsers) || IsScopedCa(t.ChannelId));

    /// <summary>Czy w oknie zarządzania pokazać wybór rangi (jest co wybrać i wolno zmienić rangę tej osobie).</summary>
    bool CanChangeRankOf(Rank target) => Has(Perm.AssignRanks) && CanAssignTo(target) && (IsAdmin || AssignableRanks().Count > 0);

    bool CanManageUser(UserVM t) => t.Id != _myId && (CanMoveUser(t) || CanChangeRankOf(t.Rank));

    bool CanManage(ChannelVM c) => Has(Perm.ManageChannels) || IsScopedCa(c.Id);

    public MainWindow()
    {
        Loc.I.Set(string.IsNullOrEmpty(_s.Language) ? Loc.Detect() : _s.Language);   // przed wczytaniem XAML-a
        Theme.Apply(_s.ThemeName);   // kolor interfejsu wybrany przez użytkownika
        InitializeComponent();
        _e = new VoiceEngine(_s);

        ChannelsList.ItemsSource = _channels;

        FillDevices();
        LoadMyAvatar();
        RefreshMeAvatar();
        BuildThemePicker();
        UpdateLoopButton();
        SyncLangCombos();
        ChkAutoReconnect.IsChecked = _s.AutoReconnect;

        InitServers();
        _pingTimer.Tick += (_, _) => PingTick();
        _pingTimer.Start();
        RefreshServerStatus();
        ApplyTitle("");
        SldChScale.Value = _s.ChannelScale; ApplyChannelScale();
        SldSoundVol.Value = Math.Clamp(_s.SoundVolume, 0, 100); LblSoundVol.Text = _s.SoundVolume + " %";
        TxtPingWarn.Text = _s.PingWarnMs.ToString();
        ChkRadio.IsChecked = _s.RadioEnabled; PnlRadio.IsEnabled = _s.RadioEnabled;
        SldRadioVol.Value = Math.Clamp(_s.RadioVolume, 0, 100); LblRadioVol.Text = _s.RadioVolume + " %";
        SldRadioBar.Value = Math.Clamp(_s.RadioVolume, 0, 100); LblRadioBar.Text = Loc.T("vol_radio", _s.RadioVolume);
        RbPtt.IsChecked = _s.Mode == "PTT"; RbVad.IsChecked = _s.Mode != "PTT";
        RefreshKeyButtons();
        UpdateWhispers();
        _keyTimer.Tick += (_, _) => PollMuteKeys();
        _keyTimer.Start();
        SldThreshold.Value = _s.Threshold; SldVolume.Value = Math.Clamp(_s.Volume, 0, 2); UpdateVolLabel();
        ChkNoise.IsChecked = _s.NoiseSuppression; ChkAec.IsChecked = _s.EchoCancellation; ChkEchoRed.IsChecked = _s.EchoReduction;
        CmbEchoRed.SelectedIndex = _s.EchoReductionDb >= 18 ? 2 : _s.EchoReductionDb >= 12 ? 1 : 0;
        PnlEchoRed.IsEnabled = _s.EchoReduction;

        _e.Connected += id => Dispatcher.InvokeAsync(() => OnConnected(id));
        _e.StateChanged += (c, u) => Dispatcher.InvokeAsync(() => ApplyState(c, u));
        _e.Disconnected += reason => Dispatcher.InvokeAsync(() => OnDisconnected(reason));
        _e.UserEventReceived += (kind, id) => Dispatcher.InvokeAsync(() => OnUserEvent(kind, id));
        _e.ChatReceived += (id, text) => Dispatcher.InvokeAsync(() => AddChat(id, text));
        _e.AdminResult += (ok, srvPwd) => Dispatcher.InvokeAsync(() =>
        {
            TxtAdminStatus.Foreground = ok ? Theme.Green : Brushes.IndianRed;
            TxtAdminStatus.Text = !ok ? Loc.T("admin_bad") : IsAdmin ? "" : Loc.T("admin_ok");
            if (ok && IsAdmin) { TxtAdminPageStatus.Foreground = Theme.Green; TxtAdminPageStatus.Text = Loc.T("admin_saved"); }
            ChkSrvPwd.IsChecked = srvPwd;
            PwdAdmin.Clear();
        });
        _e.Error += (code, arg) => Dispatcher.InvokeAsync(() =>
        {
            if (code is "Banned" or "KickedFromServer") _noReconnect = true;
            var msg = Loc.ServerError(code, arg);
            if (ConnectOverlay.Visibility == Visibility.Visible) TxtConnStatus.Text = msg;
            else MessageBox.Show(this, msg, "VOXLY");
        });

        TxtVersion.Text = Loc.T("upd_current", Updater.CurrentText);
        _updStatusTimer.Tick += (_, _) => { _updStatusTimer.Stop(); TxtUpdateStatus.Text = ""; };
        _volSaveTimer.Tick += (_, _) => { _volSaveTimer.Stop(); _s.Save(); };
        Loaded += async (_, _) => await CheckUpdateAsync(false);   // aktualizacje są sprawdzane zawsze
        InitClientsView();
        _e.TitleChanged += t => Dispatcher.InvokeAsync(() => ApplyTitle(t));
        _e.UserStatsReceived += list => Dispatcher.InvokeAsync(() => { foreach (var (id, ping, secs) in list) if (_uv.TryGetValue(id, out var uv)) uv.SetStats(ping, secs); });
        _e.ChannelDescsChanged += d => Dispatcher.InvokeAsync(() => { _chDescs = d; ApplyChannelDescs(); });
        _e.RadioConfigChanged += (cfgUrl, idx, count, name) => Dispatcher.InvokeAsync(() => ApplyRadioConfig(cfgUrl, idx, count, name));
        _e.RadioNowChanged += (station, title) => Dispatcher.InvokeAsync(() => { _radioStation = station; _radioTitle = title; RefreshRadioRds(); });
        _e.RadioChanged += (url, ch) => Dispatcher.InvokeAsync(() => ApplyRadioUrl(url, ch));
        CmbRadioChannel.ItemsSource = _channels;
        _e.RankDefsReceived += defs => Dispatcher.InvokeAsync(() =>
        {
            RankRegistry.Set(defs);
            foreach (var uvm in _uv.Values) { uvm.RefreshBadge(); uvm.CanManageUser = CanManageUser(uvm); }
            foreach (var cvm in _clients) cvm.RefreshBadge();
            foreach (var chv in _channels) chv.Denied = !CanEnter(chv);
            RefreshRankUi();
            RefreshRanksPanel();
        });
        _e.AudioDevicesChanged += () => Dispatcher.InvokeAsync(FillDevices);   // listy urządzeń w ustawieniach odświeżone
        _e.AvatarImageReceived += (id, data) => Dispatcher.InvokeAsync(() =>
        {
            if (id == _myId) _avatarEcho = true;   // serwer obsługuje własne awatary
            if (data.Length == 0) _avatarBrushes.Remove(id);
            else { var b = Avatars.FromPacked(data); if (b == null) return; _avatarBrushes[id] = b; }
            if (_uv.TryGetValue(id, out var v)) v.CustomAvatar = _avatarBrushes.GetValueOrDefault(id);
        });
        _e.GamesChanged += g => Dispatcher.InvokeAsync(() =>
        {
            _gotGameList = true;   // serwer zna tę funkcję
            foreach (var uv in _uv.Values) uv.Game = g.TryGetValue(uv.Id, out var name) ? name : "";
        });
        _e.ServerInfoChanged += (max, ver, descMax) => Dispatcher.InvokeAsync(() => ApplyServerInfo(max, ver, descMax));
        _e.LogListReceived += list => Dispatcher.InvokeAsync(() => ApplyLog(list));
        _e.LogEntryReceived += entry => Dispatcher.InvokeAsync(() => AddLog(entry));
        _e.DmReceived += (id, nick, text) => Dispatcher.InvokeAsync(() => OnDm(nick, text));
        _e.CallIncoming += (id, nick) => Dispatcher.InvokeAsync(() => OnCallIncoming(id, nick));
        _e.CallReplied += (id, ok) => Dispatcher.InvokeAsync(() => OnCallReplied(id, ok));
        _e.CallEnded += id => Dispatcher.InvokeAsync(() => OnCallEnded(id));
        _ringTimer.Tick += (_, _) => { if (_callState == CallState.Incoming) Sound("ring"); else _ringTimer.Stop(); };
        _callTimeout.Tick += (_, _) =>
        {
            _callTimeout.Stop();
            if (_callState != CallState.Outgoing) return;
            NoteDm(_callNick, Loc.T("call_noanswer"));
            _e.CallEnd(); ResetCall(); RefreshCalls();
        };
        UserVM.ShowStats = _s.ShowUserStats; ChkUserStats.IsChecked = _s.ShowUserStats;
        ChkShowGame.IsChecked = _s.ShowGame; ChkSounds.IsChecked = _s.SoundsEnabled; ChkTray.IsChecked = _s.TrayNotify; ChkTrayInactive.IsChecked = _s.TrayOnlyInactive;
        ChkOverlay.IsChecked = _s.OverlayEnabled; CmbOverlayCorner.SelectedIndex = Math.Clamp(_s.OverlayCorner, 0, 3);
        ChkOverlayPing.IsChecked = _s.OverlayPing; PnlOverlay.IsEnabled = _s.OverlayEnabled;
        ApplyOverlay();
        LogList.ItemsSource = _log;
        _log.CollectionChanged += (_, _) => TxtLogEmpty.Visibility = _log.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        InitTray();
        RefreshVersionTexts();
        _e.ClientsChanged += list => Dispatcher.InvokeAsync(() => ApplyClients(list));
        _timer.Tick += Timer_Tick;
        _timer.Start();
        _retryTimer.Tick += RetryTimer_Tick;
        Loc.I.LanguageChanged += ApplyLanguage;
        _loading = false;
    }

    // ---------- język ----------
    void FillDevices()
    {
        bool was = _loading; _loading = true;     // ustawianie list nie ma zapisywać ustawień
        var mics = VoiceEngine.InputDevices(); CmbMic.ItemsSource = mics;
        CmbMic.SelectedIndex = Math.Max(0, mics.IndexOf(_s.MicDevice));
        var spk = VoiceEngine.OutputDevices(); CmbSpk.ItemsSource = spk;
        CmbSpk.SelectedIndex = Math.Max(0, spk.IndexOf(_s.SpeakerDevice));
        _loading = was;
    }

    void SyncLangCombos()
    {
        _syncLang = true;
        int idx = Loc.I.Lang == "en" ? 1 : 0;
        CmbLang.SelectedIndex = idx; CmbLangConn.SelectedIndex = idx;
        _syncLang = false;
    }

    void Lang_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_syncLang || _loading) return;
        if ((sender as ComboBox)?.SelectedItem is not ComboBoxItem { Tag: string code }) return;
        _s.Language = code; _s.Save();
        Loc.I.Set(code);       // odświeża XAML i wywołuje ApplyLanguage
        SyncLangCombos();
    }

    // napisy ustawiane z kodu trzeba odświeżyć ręcznie (te z XAML-a odświeżają się same)
    void ApplyLanguage()
    {
        BuildThemePicker();
        foreach (var sv in _servers) sv.RefreshTheme();   // odświeża też napisy "online" / "brak odpowiedzi"
        _tray?.SetTexts(Loc.T("tray_show"), Loc.T("tray_exit"));
        RefreshVersionTexts();
        foreach (var lv in _log) lv.RefreshText();
        _defNames.Clear(); FillDefChannels();
        ApplyTitle(_chTitle);
        UpdateVolLabel();
        FillClientFilter();
        foreach (var c in _clients) c.RefreshText();
        TxtVersion.Text = Loc.T("upd_current", Updater.CurrentText);
        if (_update != null && !_updating) ShowUpdateBanner();
        UpdateLoopButton();
        FillDevices();
        RefreshKeyButtons();
        BtnConnect.Content = Loc.T(BtnConnect.IsEnabled ? "connect" : "connecting");
        UpdateMuteButtons();
        RefreshRankUi();
        UpdateReconnectText();
    }

    // ---------- awatary ----------
    byte[]? _myAvatarPacked;                 // własny obraz (spakowane piksele 64x64) albo null
    Brush? _myAvatarBrush;
    readonly Dictionary<int, Brush> _avatarBrushes = new();   // własne awatary osób na serwerze (id -> pędzel)
    long _avatarSentAt; bool _avatarEcho;

    void LoadMyAvatar()
    {
        _myAvatarPacked = null; _myAvatarBrush = null;
        if (!_s.CustomAvatar) return;
        try
        {
            var packed = File.ReadAllBytes(AppSettings.AvatarFile);
            _myAvatarBrush = Avatars.FromPacked(packed);
            if (_myAvatarBrush != null) _myAvatarPacked = packed;
        }
        catch { }
        if (_myAvatarPacked == null) { _s.CustomAvatar = false; _s.Save(); }
    }

    void ChooseAvatar_Click(object sender, RoutedEventArgs e)
    {
        var res = AvatarDialog.Show(this, _s.Avatar, _myAvatarPacked != null);
        if (res == null) return;
        if (res.Raw != null)
        {
            var packed = Wire.PackAvatar(res.Raw);
            try { Directory.CreateDirectory(Path.GetDirectoryName(AppSettings.AvatarFile)!); File.WriteAllBytes(AppSettings.AvatarFile, packed); }
            catch { /* brak zapisu: awatar będzie działał do końca sesji */ }
            _myAvatarPacked = packed; _myAvatarBrush = Avatars.FromRaw(res.Raw);
            _s.CustomAvatar = true; _s.Avatar = 0; _s.Save();
            if (_e.IsConnected) { _e.SetAvatar(0); UploadMyAvatar(); }
        }
        else
        {
            bool hadCustom = _myAvatarPacked != null;
            _myAvatarPacked = null; _myAvatarBrush = null;
            _s.CustomAvatar = false; _s.Avatar = res.Preset; _s.Save();
            try { File.Delete(AppSettings.AvatarFile); } catch { }
            TxtAvatarStatus.Text = "";
            if (_e.IsConnected)
            {
                _e.SetAvatar(res.Preset);
                if (hadCustom) _e.SetAvatarImage(Array.Empty<byte>());
            }
        }
        RefreshMeAvatar();
        ApplyMyAvatarToList();
    }

    void UploadMyAvatar()
    {
        if (_myAvatarPacked == null) return;
        _avatarEcho = false; _avatarSentAt = Environment.TickCount64;
        _e.SetAvatarImage(_myAvatarPacked);
    }

    /// <summary>Własny awatar widać na liście od razu, także gdy serwer nie obsługuje własnych obrazków.</summary>
    void ApplyMyAvatarToList()
    {
        if (_myAvatarBrush != null) _avatarBrushes[_myId] = _myAvatarBrush; else _avatarBrushes.Remove(_myId);
        if (_uv.TryGetValue(_myId, out var me)) me.CustomAvatar = _myAvatarBrush;
    }

    void CheckAvatarServer()
    {
        // wysłaliśmy własny obraz, a serwer nie odesłał go z powrotem = serwer jest starszy
        bool old = _e.IsConnected && _myAvatarPacked != null && !_avatarEcho && _avatarSentAt > 0 && Environment.TickCount64 - _avatarSentAt > 6000;
        TxtAvatarStatus.Text = old ? Loc.T("avatar_old_server") : "";
    }

    void RefreshMeAvatar()
    {
        bool img = _myAvatarBrush != null || Avatars.Has(_s.Avatar);
        string initial = _s.Nick.Length > 0 ? _s.Nick[..1].ToUpperInvariant() : "?";
        Brush bg = _myAvatarBrush ?? (Avatars.Has(_s.Avatar) ? Avatars.Image(_s.Avatar) : Theme.Avatar(_s.Nick));
        MeInitial.Text = img ? "" : initial;
        MeInitial.FontFamily = Avatars.TextFont;
        MeInitial.FontSize = 20;
        MeAvatar.Background = bg;
        AvatarPreviewInitial.Text = img ? "" : initial;
        AvatarPreviewInitial.FontFamily = Avatars.TextFont;
        AvatarPreview.Background = bg;
    }

    void AutoReconnect_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.AutoReconnect = ChkAutoReconnect.IsChecked == true; _s.Save();
    }

    // ---------- łączenie ----------
    // ---------- kolor interfejsu (motyw) ----------
    void BuildThemePicker()
    {
        ThemePanel.Children.Clear();
        foreach (var name in Theme.Names)
        {
            var pal = Theme.GetPalette(name);
            var inner = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            inner.Children.Add(new Border { Width = 34, Height = 8, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(pal.Accent), Margin = new Thickness(0, 0, 0, 6) });
            inner.Children.Add(new TextBlock { Text = Loc.T("th_" + name), FontSize = 11, Foreground = new SolidColorBrush(pal.Text), HorizontalAlignment = HorizontalAlignment.Center });
            var tile = new Border
            {
                Width = 86, Height = 56, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(pal.Card), BorderThickness = new Thickness(2),
                BorderBrush = name == Theme.Name ? Brushes.White : new SolidColorBrush(pal.Line), Child = inner
            };
            string pick = name;
            tile.MouseLeftButtonUp += (_, _) => SetTheme(pick);
            ThemePanel.Children.Add(tile);
        }
    }

    void SetTheme(string name)
    {
        _s.ThemeName = name; _s.Save();
        Theme.Apply(name);
        foreach (var sv in _servers) sv.RefreshTheme();
        foreach (var uv in _uv.Values) uv.RefreshTheme();
        UpdateMuteButtons(); UpdateLoopButton(); UpdateNet();
        BuildThemePicker();
    }

    // ---------- własny pasek tytułu ----------
    void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    void Max_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    void Close_Click(object sender, RoutedEventArgs e) => Close();

    void Window_StateChanged(object? sender, EventArgs e)
    {
        bool max = WindowState == WindowState.Maximized;
        IcoMax.Text = max ? "\uE923" : "\uE922";
        // okno bez ramki systemowej po maksymalizacji wystaje poza ekran o grubość ramki zmiany rozmiaru
        RootGrid.Margin = max ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
    }

    // ---------- powiadomienia na pasku tytułu (kto wszedł na serwer) ----------
    readonly Queue<(string text, Brush brush)> _barQueue = new();
    bool _barBusy;

    void ShowBar(string text, Brush? brush = null)
    {
        if (_barQueue.Count < 8) _barQueue.Enqueue((text, brush ?? Theme.Green));
        if (!_barBusy) _ = PumpBar();
    }

    /// <summary>Wyświetla kolejno komunikaty jako tekst płynący przez pasek tytułu z lewej do prawej.</summary>
    async Task PumpBar()
    {
        _barBusy = true;
        while (_barQueue.Count > 0)
        {
            var (text, brush) = _barQueue.Dequeue();
            TxtBarNotice.Text = "●  " + text;
            TxtBarNotice.Foreground = brush;
            TxtBarNotice.Visibility = Visibility.Visible;
            TxtBarNotice.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double w = TxtBarNotice.DesiredSize.Width, h = TxtBarNotice.DesiredSize.Height;
            double width = Math.Max(BarCanvas.ActualWidth, 200);
            Canvas.SetTop(TxtBarNotice, Math.Max(0, (BarCanvas.ActualHeight - h) / 2));
            var done = new TaskCompletionSource();
            var anim = new DoubleAnimation(-w, width, TimeSpan.FromSeconds((width + w) / 110.0));   // ok. 110 px/s
            anim.Completed += (_, _) => done.TrySetResult();
            BarShift.BeginAnimation(TranslateTransform.XProperty, anim);
            await done.Task;
            TxtBarNotice.Visibility = Visibility.Collapsed;
        }
        _barBusy = false;
    }

    // ---------- dziennik zdarzeń serwera (panel admina) ----------
    readonly ObservableCollection<LogVM> _log = new();
    bool _watchingLog;

    void ApplyLog(List<LogInfo> list)
    {
        _log.Clear();
        for (int i = list.Count - 1; i >= 0; i--) _log.Add(new LogVM(list[i]));   // najnowsze na górze
    }

    void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        if (!IsAdmin) return;
        if (MessageBox.Show(this, Loc.T("log_clear_q"), Loc.T("log_clear"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
            _e.ClearLog();   // serwer usuwa wpisy i odsyła pustą listę, która czyści widok
    }

    void AddLog(LogInfo entry)
    {
        _log.Insert(0, new LogVM(entry));
        while (_log.Count > 2000) _log.RemoveAt(_log.Count - 1);
    }

    // ---------- wersje, limit użytkowników, link do pobrania ----------
    string _srvVersion = "";

    void RefreshVersionTexts()
    {
        string cur = Updater.CurrentText;
        TxtSideVersion.Text = Loc.T("ver_short", cur);
        TxtConnVersion.Text = Loc.T("ver_short", cur);
        TxtFooter.Text = Loc.T("footer", cur);
        TxtVersions.Text = Loc.T("ver_both", cur, string.IsNullOrEmpty(_srvVersion) ? "?" : _srvVersion);
    }

    void ApplyServerInfo(int maxUsers, string serverVersion, int descMax)
    {
        _srvVersion = serverVersion;
        if (!TxtMaxUsers.IsKeyboardFocusWithin) TxtMaxUsers.Text = maxUsers.ToString();
        if (!TxtDescMax.IsKeyboardFocusWithin) TxtDescMax.Text = descMax.ToString();
        RefreshVersionTexts();
    }

    void SaveMaxUsers_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtMaxUsers.Text.Trim(), out int n) || n < 1 || n > 200)
        {
            MessageBox.Show(this, Loc.T("adm_maxusers_bad"), "VOXLY");
            return;
        }
        _e.SetMaxUsers(n);
        TxtAdminPageStatus.Foreground = Theme.Green; TxtAdminPageStatus.Text = Loc.T("adm_sent");
    }

    void SaveDescMax_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtDescMax.Text.Trim(), out int n) || n < Wire.MinChannelDesc || n > Wire.MaxChannelDescLimit)
        {
            MessageBox.Show(this, Loc.T("adm_descmax_bad"), "VOXLY");
            return;
        }
        _e.SetMaxChannelDesc(n);
        TxtAdminPageStatus.Foreground = Theme.Green; TxtAdminPageStatus.Text = Loc.T("adm_sent");
    }

    async void CopyLink_Click(object sender, MouseButtonEventArgs e)
    {
        try { Clipboard.SetText(Updater.DownloadUrl); }
        catch { return; }   // schowek bywa chwilowo zajęty przez inny program
        IcoCopy.Text = "\uE73E"; IcoCopy.Foreground = Theme.Green;   // ptaszek: skopiowano
        await Task.Delay(1500);
        IcoCopy.Text = "\uE8C8"; IcoCopy.Foreground = Theme.Muted;
    }

    void Download_Click(object sender, MouseButtonEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(Updater.DownloadUrl) { UseShellExecute = true }); }
        catch { }
    }

    // ---------- dźwięki i powiadomienia w zasobniku ----------
    TrayService? _tray;
    Dictionary<int, int> _prevCh = new();
    Dictionary<int, string> _prevNicks = new();
    int _prevMyChannel = -1;
    Rank _prevMyRank = Rank.User;
    bool _haveBaseline;
    Dictionary<int, Rank> _prevRanks = new();
    readonly HashSet<int> _lostIds = new(), _returnedIds = new();   // z komunikatów serwera: kto utracił połączenie / wrócił (żeby nie dublować dźwięków wejścia i wyjścia)
    bool _skipSwitchSound;   // automatyczne wejście na domyślny kanał nie jest "zmianą kanału"
    bool _highPing; DateTime _lastHighPing;
    RadioPlayer? _radio;
    string _radioUrl = "";   // adres radia z serwera
    string _radioStation = "", _radioTitle = "";   // "RDS" z serwera
    string _radioStationName = "";                   // nazwa bieżącej stacji z playlisty (m3u/pls)
    int _radioIndex, _radioCount;                    // numer bieżącej stacji i liczba stacji w playliście
    bool _radioCfgSeen;                              // serwer wysyła konfigurację radia (nowsze serwery)
    int _radioWheelAcc; DateTime _lastStationChange;
    Dictionary<int, string> _chDescs = new();   // opisy kanałów z serwera
    int _radioChannel = LobbyId;   // kanał, na którym gra radio (wybiera admin)

    internal VoiceEngine Engine => _e;

    void Sound(string name)
    {
        if (!_s.SoundsEnabled || _e.Deafened) return;
        SoundFx.Play(name, _e.OutDeviceIndex, (float)(_s.Volume * _s.SoundVolume / 100.0));   // głośność główna razy głośność powiadomień
    }

    void InitTray()
    {
        _tray = new TrayService();
        _tray.SetTexts(Loc.T("tray_show"), Loc.T("tray_exit"));
        _tray.OpenRequested += () => { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); };
        _tray.ExitRequested += () => Application.Current.Shutdown();
    }

    /// <summary>Dymek w zasobniku Windows, ale tylko gdy okno programu jest nieaktywne lub zminimalizowane.</summary>
    void Toast(string text)
    {
        if (!_s.TrayNotify) return;
        if (_s.TrayOnlyInactive && IsActive && WindowState != WindowState.Minimized) return;
        _tray?.Balloon("VOXLY", text);
    }

    void PingWarn_Changed(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        if (int.TryParse(TxtPingWarn.Text.Trim(), out int v)) { _s.PingWarnMs = Math.Clamp(v, 0, 5000); _volSaveTimer.Stop(); _volSaveTimer.Start(); }
    }

    void PingWarn_LostFocus(object sender, RoutedEventArgs e) => TxtPingWarn.Text = _s.PingWarnMs.ToString();   // niepoprawny wpis wraca do ostatniej dobrej wartości

    void SoundVol_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _s.SoundVolume = (int)Math.Round(SldSoundVol.Value);
        LblSoundVol.Text = _s.SoundVolume + " %";
        _volSaveTimer.Stop(); _volSaveTimer.Start();   // zapis z opóźnieniem
    }

    /// <summary>Po puszczeniu suwaka odtwarza przykładowy dźwięk, żeby było słychać nowy poziom.</summary>
    void SoundVol_Released(object sender, MouseButtonEventArgs e) => Dispatcher.InvokeAsync(() => Sound("user_joined"), DispatcherPriority.Background);

    void Sounds_Changed(object sender, RoutedEventArgs e) { if (_loading) return; _s.SoundsEnabled = ChkSounds.IsChecked == true; _s.Save(); }
    void TrayInactive_Changed(object sender, RoutedEventArgs e) { if (_loading) return; _s.TrayOnlyInactive = ChkTrayInactive.IsChecked == true; _s.Save(); }
    void TestTray_Click(object sender, RoutedEventArgs e) => _tray?.Balloon("VOXLY", Loc.T("tray_test_text"));

    // ---------- nakładka nad grami ----------
    OverlayWindow? _overlay;
    static string InitialOf(string nick) => nick.Length > 0 ? nick[..1].ToUpperInvariant() : "?";

    void ApplyOverlay()
    {
        if (!_s.OverlayEnabled) { _overlay?.Close(); _overlay = null; return; }
        _overlay ??= new OverlayWindow();
        _overlay.SetCorner(_s.OverlayCorner);
        _overlay.SetPing(_s.OverlayPing ? _e.Ping : null);
        _overlay.SetActive(_e.IsConnected);
    }

    void Overlay_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.OverlayEnabled = ChkOverlay.IsChecked == true; PnlOverlay.IsEnabled = _s.OverlayEnabled;
        _s.Save(); ApplyOverlay();
    }

    void OverlayCorner_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CmbOverlayCorner.SelectedIndex < 0) return;
        _s.OverlayCorner = CmbOverlayCorner.SelectedIndex; _s.Save(); ApplyOverlay();
    }

    void OverlayPing_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.OverlayPing = ChkOverlayPing.IsChecked == true; _s.Save(); ApplyOverlay();
    }

    void OverlayTest_Click(object sender, RoutedEventArgs e)
    {
        ApplyOverlay();
        _overlay?.Preview(Loc.T("tray_joined", "Voxly"), Loc.T("tray_left", "Voxly"));
    }

    void Tray_Changed(object sender, RoutedEventArgs e) { if (_loading) return; _s.TrayNotify = ChkTray.IsChecked == true; _s.Save(); }

    /// <summary>Admin i Channel Admin mają własne dźwięki wejścia i wyjścia z kanału (własne rangi: jak zwykli użytkownicy).</summary>
    static bool IsStaff(Rank r) => r == Rank.Admin || r == Rank.ChannelAdmin;

    /// <summary>Serwer uprzedza wszystkich: ktoś utracił połączenie (1) albo wrócił po utracie połączenia (2).</summary>
    void OnUserEvent(byte kind, int id)
    {
        if (id == _myId) return;   // swój powrót obsługuje OnConnected
        if (kind == 1) { _lostIds.Add(id); Sound("connection_lost"); }
        else if (kind == 2) { _returnedIds.Add(id); Sound("connected"); }
    }

    /// <summary>Porównuje nowy stan z poprzednim: dźwięki wejścia i wyjścia z kanału, nowa ranga, powiadomienie o nowej osobie.</summary>
    void NotifyChanges(List<UserInfo> us)
    {
        var me = us.FirstOrDefault(u => u.Id == _myId);
        if (_haveBaseline && me != null)
        {
            int myCh = me.ChannelId;
            bool movedMe = _prevMyChannel != myCh;
            foreach (var u in us)
            {
                if (u.Id == _myId) continue;
                if (!_prevCh.TryGetValue(u.Id, out int pc))
                {
                    ShowBar(Loc.T("tray_joined", u.Nick));   // pasek na górze okna
                    if (_overlay != null)
                    {
                        var custom = _avatarBrushes.GetValueOrDefault(u.Id);   // własny obraz może dojść dopiero chwilę później
                        bool img = custom != null || Avatars.Has(u.Avatar);
                        _overlay.PushEvent(Loc.T("tray_joined", u.Nick), true, custom ?? (Avatars.Has(u.Avatar) ? Avatars.Image(u.Avatar) : Theme.Avatar(u.Nick)), img ? "" : InitialOf(u.Nick));
                    }
                    Toast(Loc.T("tray_joined", u.Nick));   // nowa osoba na serwerze
                    bool back = _returnedIds.Remove(u.Id);   // wrócił po utracie połączenia: gra "connected" (z komunikatu serwera), nie wejście na kanał
                    if (u.ChannelId == myCh && !back) Sound(IsStaff(u.Rank) ? "admin_joined" : "user_joined");
                }
                else if (!movedMe && pc != u.ChannelId)
                {
                    if (u.ChannelId == myCh) Sound(IsStaff(u.Rank) ? "admin_joined" : "user_joined");
                    else if (pc == myCh) Sound(IsStaff(u.Rank) ? "admin_left" : "user_left");
                }
            }
            foreach (var gone in _prevCh.Keys.ToList())   // ktoś wyszedł z serwera lub stracił połączenie
                if (gone != _myId && !us.Any(x => x.Id == gone) && _prevNicks.TryGetValue(gone, out var goneNick))
                {
                    ShowBar(Loc.T("tray_left", goneNick), Theme.B("#F5A623"));
                    if (_overlay != null)   // wychodzący jest jeszcze w _uv, więc mamy jego avatar
                    {
                        if (_uv.TryGetValue(gone, out var gv)) _overlay.PushEvent(Loc.T("tray_left", goneNick), false, gv.AvatarBrush, gv.AvatarText);
                        else _overlay.PushEvent(Loc.T("tray_left", goneNick), false, Theme.Avatar(goneNick), InitialOf(goneNick));
                    }
                    Toast(Loc.T("tray_left", goneNick));
                }
            foreach (var kv in _prevCh.ToList())   // ktoś rozłączył się z Twojego kanału (po utracie połączenia gra "connection_lost" z komunikatu serwera)
                if (kv.Key != _myId && !us.Any(x => x.Id == kv.Key))
                {
                    bool lost = _lostIds.Remove(kv.Key);
                    if (!movedMe && !lost && kv.Value == myCh) Sound(_prevRanks.TryGetValue(kv.Key, out var gr) && IsStaff(gr) ? "admin_left" : "user_left");
                }
            if (movedMe)   // Ty zmieniasz kanał (sam albo przeniesiony)
            {
                if (_skipSwitchSound) _skipSwitchSound = false; else Sound("channel_switched");
            }
            if (me.Rank != _prevMyRank)   // Twoja ranga: przyznana albo odebrana
                Sound(me.Rank == Rank.User ? "rank_removed" : _prevMyRank == Rank.User || me.Rank > _prevMyRank ? "rank_assigned" : "rank_removed");
        }
        _prevRanks = us.ToDictionary(x => x.Id, x => x.Rank);
        _prevCh = us.ToDictionary(x => x.Id, x => x.ChannelId);
        _prevNicks = us.ToDictionary(x => x.Id, x => x.Nick);
        _prevMyChannel = me?.ChannelId ?? -1;
        _prevMyRank = me?.Rank ?? Rank.User;
        _haveBaseline = me != null;
    }

    // ---------- wiadomości prywatne ----------
    readonly Dictionary<string, DmWindow> _dms = new(StringComparer.OrdinalIgnoreCase);
    string HistKey => _host + ":" + _port;

    UserVM? FindUser(string nick) => _uv.Values.FirstOrDefault(v => v.Nick.Equals(nick, StringComparison.OrdinalIgnoreCase));

    void UserDm_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: UserVM t }) OpenDm(t.Nick, true);
    }

    DmWindow OpenDm(string nick, bool activate)
    {
        if (!_dms.TryGetValue(nick, out var w))
        {
            w = new DmWindow(this, HistKey, nick, FindUser(nick)?.Id ?? -1);
            w.Closed += (_, _) => _dms.Remove(nick);
            _dms[nick] = w;
            w.RefreshCall(_callState, _callNick, _callSince);
            w.Show();
        }
        if (activate)
        {
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
        }
        DmOpened(nick);
        return w;
    }

    internal void DmOpened(string nick)
    {
        var u = FindUser(nick);
        if (u != null && u.Unread != 0) u.Unread = 0;
    }

    void OnDm(string fromNick, string text)
    {
        var m = new DmMessage { Time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Mine = false, Text = text };
        DmHistory.Append(HistKey, fromNick, m);
        if (_dms.TryGetValue(fromNick, out var w))
        {
            w.AddMessage(m);
            if (w.IsActive) return;   // rozmowa jest na wierzchu: bez dźwięku i powiadomienia
        }
        else
        {
            var u = FindUser(fromNick);
            if (u != null) u.Unread++;   // licznik nieprzeczytanych przy ikonie wiadomości
        }
        Sound("dm");
        Toast(Loc.T("tray_dm", fromNick));
    }

    // ---------- rozmowy głosowe prywatne (1:1) ----------
    CallState _callState;
    int _callPeer = -1;
    string _callNick = "";
    DateTime _callSince = DateTime.Now;
    readonly DispatcherTimer _ringTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
    readonly DispatcherTimer _callTimeout = new() { Interval = TimeSpan.FromSeconds(30) };

    internal CallState CurrentCall => _callState;

    void RefreshCalls() { foreach (var dw in _dms.Values) dw.RefreshCall(_callState, _callNick, _callSince); }

    void ResetCall()
    {
        _callState = CallState.None; _callPeer = -1; _callNick = "";
        _ringTimer.Stop(); _callTimeout.Stop();
    }

    void NoteDm(string nick, string text)
    {
        if (_dms.TryGetValue(nick, out var dw)) dw.SystemNote(text);
    }

    internal void StartCall(string nick, int peerId)
    {
        if (_callState != CallState.None || peerId < 0) return;
        _callState = CallState.Outgoing; _callPeer = peerId; _callNick = nick; _callSince = DateTime.Now;
        _e.CallInvite(peerId);
        _callTimeout.Stop(); _callTimeout.Start();   // po 30 s bez odpowiedzi anulujemy
        RefreshCalls();
    }

    internal void AnswerCall(bool accept)
    {
        if (_callState != CallState.Incoming) return;
        _ringTimer.Stop();
        _e.CallAnswer(_callPeer, accept);
        if (accept) { _callState = CallState.Active; _callSince = DateTime.Now; }
        else ResetCall();
        RefreshCalls();
    }

    internal void HangUp()
    {
        if (_callState == CallState.None) return;
        _e.CallEnd();
        ResetCall();
        RefreshCalls();
    }

    void OnCallIncoming(int id, string nick)
    {
        if (_callState != CallState.None) { _e.CallAnswer(id, false); return; }   // zajęty: odrzucamy
        _callState = CallState.Incoming; _callPeer = id; _callNick = nick; _callSince = DateTime.Now;
        OpenDm(nick, true);
        RefreshCalls();
        Sound("ring"); _ringTimer.Stop(); _ringTimer.Start();
        Toast(Loc.T("tray_call", nick));
    }

    void OnCallReplied(int id, bool accepted)
    {
        if (_callState != CallState.Outgoing || _callPeer != id) return;
        _callTimeout.Stop();
        if (accepted) { _callState = CallState.Active; _callSince = DateTime.Now; }
        else { NoteDm(_callNick, Loc.T("call_declined")); ResetCall(); }
        RefreshCalls();
    }

    void OnCallEnded(int id)
    {
        if (_callState == CallState.None || _callPeer != id) return;
        NoteDm(_callNick, Loc.T("call_ended"));
        ResetCall(); RefreshCalls();
        Sound("leave");
    }

    // ---------- AFK (bezczynność 2 minuty) ----------
    bool _afk;

    [StructLayout(LayoutKind.Sequential)]
    struct LastInputInfo { public uint cbSize; public uint dwTime; }

    [DllImport("user32.dll")]
    static extern bool GetLastInputInfo(ref LastInputInfo plii);

    static TimeSpan IdleTime()
    {
        var li = new LastInputInfo { cbSize = (uint)Marshal.SizeOf<LastInputInfo>() };
        if (!GetLastInputInfo(ref li)) return TimeSpan.Zero;
        return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - li.dwTime));
    }

    // gra z gotowej listy (GameDetector), tylko gdy włączona w ustawieniach; wysyłana do serwera przy zmianie
    string? _sentGame;
    bool _gameBusy, _gotGameList;
    long _gameSentAt;

    void SetMyGameLocal(string game)
    {
        if (_uv.TryGetValue(_myId, out var me)) me.Game = game;   // własna gra widoczna od razu, także gdy serwer jest starszy
    }

    void CheckGame()
    {
        if (_gameBusy) return;
        if (!_s.ShowGame)
        {
            TxtGameStatus.Text = "";
            if (_e.IsConnected && !string.IsNullOrEmpty(_sentGame)) { _sentGame = ""; _e.SetGame(""); }
            if (_e.IsConnected) SetMyGameLocal("");
            return;
        }
        _gameBusy = true;
        Task.Run(GameDetector.Detect).ContinueWith(t => Dispatcher.InvokeAsync(() =>
        {
            _gameBusy = false;
            if (!_s.ShowGame) return;
            var game = t.IsCompletedSuccessfully ? t.Result : "";
            if (_e.IsConnected && game != _sentGame) { _sentGame = game; _gameSentAt = Environment.TickCount64; _e.SetGame(game); }
            if (_e.IsConnected) SetMyGameLocal(game);

            // stan wykrywania widać w ustawieniach (także bez połączenia)
            bool oldServer = _e.IsConnected && game.Length > 0 && !_gotGameList && Environment.TickCount64 - _gameSentAt > 6000;
            TxtGameStatus.Foreground = game.Length > 0 ? Theme.Green : Theme.Muted;
            TxtGameStatus.Text = game.Length > 0 ? Loc.T("game_detected", game) : Loc.T("game_none");
            if (oldServer)
            {
                TxtGameStatus.Foreground = Theme.B("#F5A623");
                TxtGameStatus.Text += "\n" + Loc.T("game_old_server");
            }
        }));
    }

    void UserStats_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.ShowUserStats = ChkUserStats.IsChecked == true; UserVM.ShowStats = _s.ShowUserStats; _s.Save();
        foreach (var v in _uv.Values) v.RefreshStatsVisibility();
    }

    void SoundsFolder_Click(object sender, RoutedEventArgs e)
    {
        SoundFx.EnsureUserDir();
        try { Process.Start(new ProcessStartInfo(SoundFx.UserDir) { UseShellExecute = true }); } catch { }
    }

    void CustomGames_Click(object sender, RoutedEventArgs e)
    {
        GameDetector.EnsureCustomFile();
        try { Process.Start(new ProcessStartInfo(GameDetector.CustomFile) { UseShellExecute = true }); }
        catch { try { Process.Start("notepad.exe", GameDetector.CustomFile); } catch { } }
    }

    void ShowGame_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.ShowGame = ChkShowGame.IsChecked == true; _s.Save();
        CheckGame();
    }

    void CheckAfk()
    {
        // bezczynność = brak klawiatury i myszy w całym systemie; mówienie przez mikrofon liczy się jako aktywność
        bool idle = IdleTime() >= TimeSpan.FromMinutes(2) && !_e.IsSpeaking(_myId);
        if (idle == _afk) return;
        _afk = idle;
        _e.SetAfk(idle);
    }

    // ---------- domyślny kanał po połączeniu (osobno dla każdego serwera) ----------
    string SrvKey => (_host + ":" + _port).ToLowerInvariant();
    readonly List<int> _defIds = new();
    readonly List<string> _defNames = new();
    bool _fillingDef, _pendingAutoJoin;
    int _resumeChannel = -1;   // kanał sprzed utraty połączenia: po powrocie wracamy na niego, a nie na domyślny (także gdy to Lobby)
    string _resumeSrv = "", _resumePwd = "";   // serwer, którego dotyczy _resumeChannel, oraz hasło kanału (tylko w pamięci), żeby wrócić też na kanał z hasłem
    int _resumePwdChannel = -1;
    DateTime _resumeAt;                          // kiedy utraciliśmy połączenie: po 5 minutach wchodzimy na domyślny
    static readonly TimeSpan ResumeWindow = TimeSpan.FromMinutes(5);

    void FillDefChannels()
    {
        var names = new List<string> { Loc.T("def_channel_none") };
        names.AddRange(_channels.Select(c => c.Name));
        if (names.SequenceEqual(_defNames)) return;   // bez zmian: nie przebudowujemy listy (nie zamykamy rozwiniętej)
        _defNames.Clear(); _defNames.AddRange(names);
        _defIds.Clear(); _defIds.Add(0); _defIds.AddRange(_channels.Select(c => c.Id));
        _fillingDef = true;
        CmbDefChannel.ItemsSource = names;
        int cur = _s.DefaultChannels.TryGetValue(SrvKey, out int id) ? _defIds.IndexOf(id) : 0;
        CmbDefChannel.SelectedIndex = Math.Max(0, cur);
        _fillingDef = false;
    }

    void DefChannel_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _fillingDef || CmbDefChannel.SelectedIndex < 0 || CmbDefChannel.SelectedIndex >= _defIds.Count) return;
        int id = _defIds[CmbDefChannel.SelectedIndex];
        if (id == 0) _s.DefaultChannels.Remove(SrvKey); else _s.DefaultChannels[SrvKey] = id;
        _s.Save();
    }

    // ---------- zapisane serwery ----------
    readonly ObservableCollection<ServerVM> _servers = new();
    ServerVM? _selServer;
    bool _autoName;            // nazwa serwera ma zostać pobrana z nazwy listy kanałów przy pierwszym wejściu
    ServerEntry? _connEntry;   // wpis na liście, z którego aktualnie się łączymy

    // liczba osób online przy każdym zapisanym serwerze (zapytanie bez logowania, odświeżane co 10 s, gdy widać ekran łączenia)
    readonly ServerPinger _pinger = new();
    readonly DispatcherTimer _pingTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    int _pingTick;

    void RefreshServerStatus()
    {
        _pingTick = 0;
        foreach (var sv in _servers) _pinger.Query(sv);
    }

    void PingTick()
    {
        if (ConnectOverlay.Visibility != Visibility.Visible && PgServers.Visibility != Visibility.Visible) return;
        _pinger.Poll();
        if (++_pingTick >= 40) RefreshServerStatus();   // 40 x 250 ms = 10 s
    }

    void InitServers()
    {
        foreach (var entry in _s.Servers) _servers.Add(new ServerVM(entry));
        ServerList.ItemsSource = _servers;
        ServerSwitchList.ItemsSource = _servers;
        _servers.CollectionChanged += (_, _) => TxtNoServers.Visibility = _servers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SelectServer(_servers.FirstOrDefault(x => x.Entry.Id == _s.LastServerId) ?? _servers.FirstOrDefault());
    }

    void SelectServer(ServerVM? sv)
    {
        if (_selServer != null) _selServer.IsSelected = false;
        _selServer = sv;
        if (sv != null) sv.IsSelected = true;
        var entry = sv?.Entry;
        TxtHost.Text = entry?.Host ?? "";
        TxtNick.Text = entry?.Nick ?? _s.Nick;     // nowy serwer: podpowiadamy ostatnio użyty nick
        PwdKey.Password = entry?.Password ?? "";
        ChkRemember.IsChecked = true;
        BtnDeleteServer.Visibility = sv != null ? Visibility.Visible : Visibility.Collapsed;
        TxtConnStatus.Text = "";
    }

    // ---------- rangi (Admin): lista własnych rang, tworzenie, edycja, usuwanie ----------
    void RefreshRanksPanel()
    {
        RankList.Children.Clear();
        TxtRankStatus.Text = "";
        void Row(string name, Brush bg, Brush fg, string desc, RankDef? def)
        {
            var badge = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2, 7, 2), Background = bg, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = name.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = fg } };
            var text = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            text.Children.Add(badge);
            text.Children.Add(new TextBlock { Text = desc, FontSize = 12, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            var dock = new DockPanel();
            if (def != null)
            {
                var del = new Button { Content = Loc.T("rk_delete"), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(6, 0, 0, 0), Background = Theme.CardHead, VerticalAlignment = VerticalAlignment.Center };
                del.Click += (_, _) => DeleteRank(def);
                var edit = new Button { Content = Loc.T("rk_edit"), Padding = new Thickness(10, 5, 10, 5), VerticalAlignment = VerticalAlignment.Center };
                edit.Click += (_, _) => EditRank(def);
                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                btns.Children.Add(edit); btns.Children.Add(del);
                DockPanel.SetDock(btns, Dock.Right);
                dock.Children.Add(btns);
            }
            dock.Children.Add(text);
            RankList.Children.Add(new Border { Background = Theme.Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 6), Child = dock });
        }
        foreach (var r in new[] { Rank.User, Rank.ChannelAdmin, Rank.Admin })
        {
            var (bg, fg) = r == Rank.User ? (Theme.B("#334A5266"), Theme.Muted) : RankRegistry.Badge(r);
            Row(RankRegistry.Name(r), bg, fg, Loc.T(r == Rank.User ? "rk_user_d" : r == Rank.ChannelAdmin ? "rk_ca_d" : "rk_admin_d"), null);
        }
        foreach (var d in RankRegistry.Custom)
        {
            var (bg, fg) = RankRegistry.BadgeFor(d.Color);
            Row(d.Name, bg, fg, RankRegistry.Summary(d.Perms), d);
        }
    }

    void AddRank_Click(object sender, RoutedEventArgs e)
    {
        if (RankRegistry.Custom.Count >= Wire.MaxRankId - Wire.FirstCustomRank + 1) { TxtRankStatus.Text = Loc.T("rk_limit"); return; }
        var r = RankDialog.Show(this, null);
        if (r != null) _e.SaveRank(Wire.NewRank, r.Name, r.Color, r.Perms);
    }

    void EditRank(RankDef d)
    {
        var r = RankDialog.Show(this, d);
        if (r != null) _e.SaveRank(d.Id, r.Name, r.Color, r.Perms);
    }

    void DeleteRank(RankDef d)
    {
        if (MessageBox.Show(this, Loc.T("rk_delete_q", d.Name), Loc.T("rk_delete"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) _e.DeleteRank(d.Id);
    }

    // ---------- zakładka "Serwery": przełączanie bez wracania do ekranu logowania ----------
    void SwitchServer_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ServerVM sv }) SwitchTo(sv);
    }

    void SwitchTo(ServerVM sv)
    {
        if (_e.IsConnected && _connEntry == sv.Entry) { ShowPage("ch"); return; }
        _e.Disconnect();            // jak "Opuść": czyścimy stan, potem od razu łączymy z zapisanymi danymi serwera
        ShowConnect(null);
        SelectServer(sv);
        Connect_Click(this, new RoutedEventArgs());
    }

    void AddServerFromTab_Click(object sender, RoutedEventArgs e)
    {
        _e.Disconnect();
        ShowConnect(null);
        SelectServer(null);
    }

    void Server_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ServerVM sv }) SelectServer(sv);
    }

    void AddServer_Click(object sender, RoutedEventArgs e)
    {
        SelectServer(null);
        TxtHost.Focus();
    }

    void DeleteServer_Click(object sender, RoutedEventArgs e)
    {
        if (_selServer == null) return;
        if (MessageBox.Show(this, Loc.T("srv_delete_q", _selServer.Name), "VOXLY", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _s.Servers.Remove(_selServer.Entry);
        _servers.Remove(_selServer);
        _selServer = null;
        SelectServer(_servers.FirstOrDefault());
        _s.Save();
    }

    /// <summary>Zapisuje bieżący formularz jako serwer na liście (nowy wpis albo edycja zaznaczonego).</summary>
    void UpsertServer(string name, string host, string nick, string password, bool autoName)
    {
        if (_selServer == null)
        {
            var entry = new ServerEntry();
            _s.Servers.Add(entry);
            var vm = new ServerVM(entry);
            _servers.Add(vm);
            _selServer = vm; vm.IsSelected = true;
            BtnDeleteServer.Visibility = Visibility.Visible;
        }
        var en = _selServer.Entry;
        en.Name = name; en.Host = host; en.Nick = nick; en.Password = password; en.AutoName = autoName;
        _selServer.Refresh();
        _s.LastServerId = en.Id;
    }

    // ---------- własna nazwa listy kanałów (ustawia Admin) ----------
    string _chTitle = "";

    void ApplyTitle(string title)
    {
        _chTitle = title;
        if (_autoName && !string.IsNullOrWhiteSpace(title))   // nazwa serwera = nazwa listy kanałów ustawiona przez admina (aktualizowana przy każdym połączeniu)
        {
            _srvName = title.Trim();
            TxtServer.Text = _srvName;
            if (_connEntry != null && _connEntry.Name != _srvName)
            {
                _connEntry.Name = _srvName;
                _servers.FirstOrDefault(x => x.Entry == _connEntry)?.Refresh();
                _s.Save();
            }
        }
        TxtChannelsTitle.Text = string.IsNullOrWhiteSpace(title) ? Loc.T("voice_channels") : title;
        if (!TxtChTitle.IsKeyboardFocusWithin) TxtChTitle.Text = title;
    }

    // ---------- opisy kanałów ----------
    /// <summary>Lista kanałów odświeża się razem ze stanem, więc opisy z serwera przypisujemy ponownie.</summary>
    void ApplyChannelDescs()
    {
        foreach (var c in _channels) c.Desc = _chDescs.TryGetValue(c.Id, out var d) ? d : "";
    }

    /// <summary>
    /// Kliknięcie ikony na końcu nagłówka kanału: okienko z opisem (bez wchodzenia na kanał). Tekst można zaznaczyć myszką
    /// i skopiować (Ctrl+C, menu prawego przycisku albo przycisk Kopiuj), dla każdego użytkownika.
    /// </summary>
    void ChannelDesc_Click(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement { Tag: ChannelVM c } icon || string.IsNullOrEmpty(c.Desc)) return;

        // Okienko (Popup) dziedziczy właściwości po elemencie, przy którym stoi, czyli po ikonie z czcionką symboli
        // (Segoe MDL2 Assets): bez jawnej czcionki litery rysowałyby się jako kwadraty.
        var font = this.FontFamily;
        var title = new TextBlock { Text = c.Name, FontFamily = font, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 0, 0, 6), Foreground = Theme.Text };
        var body = new TextBox
        {
            Text = c.Desc, IsReadOnly = true, IsReadOnlyCaretVisible = false, TextWrapping = TextWrapping.Wrap,
            FontFamily = font, FontSize = 13, Foreground = Theme.Text, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Padding = new Thickness(0), MinWidth = 220, MaxWidth = 360, Cursor = Cursors.IBeam,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 320
        };
        var copy = new Button { Content = Loc.T("ch_desc_copy"), FontFamily = font, FontSize = 12, Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        copy.Click += (_, _) =>
        {
            try { System.Windows.Clipboard.SetText(c.Desc); copy.Content = Loc.T("ch_desc_copied"); }
            catch { /* schowek bywa chwilowo zajęty przez inny program */ }
        };
        var stack = new StackPanel(); stack.Children.Add(title); stack.Children.Add(body); stack.Children.Add(copy);
        var card = new Border
        {
            Background = Theme.Panel, BorderBrush = Theme.CardHead, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(8), Child = stack,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.5 }
        };
        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = icon, Placement = System.Windows.Controls.Primitives.PlacementMode.Left, StaysOpen = false,
            AllowsTransparency = true, PopupAnimation = System.Windows.Controls.Primitives.PopupAnimation.Fade, Child = card
        };
        popup.IsOpen = true;
    }

    // ---------- radio w Lobby ----------
    float RadioLevel => _s.RadioVolume / 100f;   // głośność główna działa już w mikserze silnika, więc tu jej nie mnożymy

    /// <summary>Radio gra tylko na kanale wybranym przez admina (domyślnie Lobby), gdy jesteś połączony, opcja jest włączona, admin ustawił adres i nie masz wyciszonego dźwięku (deafen).</summary>
    void UpdateRadio()
    {
        bool onRadio = _e.IsConnected && _s.RadioEnabled && _radioUrl.Length > 0 && _myChannel == _radioChannel;   // jesteś na kanale z radiem
        PnlRadioBar.Visibility = onRadio ? Visibility.Visible : Visibility.Collapsed;                           // suwak głośności radia przy głośności głównej
        bool want = onRadio && !_e.Deafened;
        if (!want) { _radio?.Stop(); return; }
        _radio ??= new RadioPlayer(_e.AddOutput, _e.RemoveOutput);
        _radio.Start(_radioUrl, RadioLevel);
        _radio.SetLevel(RadioLevel);
    }

    void ApplyRadioUrl(string url, int channelId)
    {
        if (url != _radioUrl) _radio?.Stop();   // nowy adres: zacznij od nowa
        _radioUrl = url; _radioChannel = channelId;
        if (url.Length == 0) { _radioStation = _radioTitle = ""; }
        if (!_radioCfgSeen && !TxtRadioUrl.IsKeyboardFocusWithin) TxtRadioUrl.Text = url;   // starszy serwer: pole pokazuje adres odtwarzany
        SyncRadioChannelCombo();
        UpdateRadio();
    }

    /// <summary>Lista kanałów odświeża się razem ze stanem, więc zaznaczenie trzeba przywracać.</summary>
    /// <summary>"RDS": obok nazwy kanału z radiem pokazuje nazwę stacji i aktualny utwór.</summary>
    void RefreshRadioRds()
    {
        string name = (_radioStationName.Length > 0 ? _radioStationName : _radioStation).Trim();
        string head = ((_radioCount > 1 ? $"[{_radioIndex + 1}/{_radioCount}] " : "") + name).Trim();
        string text = string.Join(" – ", new[] { head, _radioTitle }.Where(x => x.Trim().Length > 0));
        string tip = text + (CanSwitchStation ? "\n" + Loc.T("radio_wheel_hint") : "");
        foreach (var c in _channels)
        {
            bool on = _radioUrl.Length > 0 && c.Id == _radioChannel;
            c.RadioText = on ? text : ""; c.RadioTip = on ? tip : "";
        }
    }

    /// <summary>Stację zmienia tylko ranga z uprawnieniem do ustawień serwera, i tylko gdy playlista ma więcej niż jedną stację.</summary>
    bool CanSwitchStation => _radioCount > 1 && Has(Perm.ServerSettings);

    void ApplyRadioConfig(string cfgUrl, int index, int count, string name)
    {
        _radioCfgSeen = true;
        _radioIndex = index; _radioCount = count; _radioStationName = name;
        if (!TxtRadioUrl.IsKeyboardFocusWithin) TxtRadioUrl.Text = cfgUrl;
        RefreshRadioRds();
    }

    /// <summary>Kółko myszy nad RDS: poprzednia (do góry) lub następna (w dół) stacja z playlisty, wspólna dla wszystkich na kanale.</summary>
    void RadioRds_Wheel(object sender, MouseWheelEventArgs e)
    {
        if (!CanSwitchStation) return;   // brak uprawnień: kółko przewija listę jak zwykle
        e.Handled = true;
        _radioWheelAcc += e.Delta;
        if (Math.Abs(_radioWheelAcc) < 120) return;
        int step = _radioWheelAcc > 0 ? -1 : 1; _radioWheelAcc = 0;
        if ((DateTime.UtcNow - _lastStationChange).TotalMilliseconds < 300) return;   // ochrona przed serią zdarzeń z gładkiego przewijania
        _lastStationChange = DateTime.UtcNow;
        _e.SetRadioStation((_radioIndex + step + _radioCount) % _radioCount);
    }

    void SyncRadioChannelCombo()
    {
        RefreshRadioRds();
        if (CmbRadioChannel.IsDropDownOpen) return;
        CmbRadioChannel.SelectedValue = _radioChannel;
    }

    void SaveRadio_Click(object sender, RoutedEventArgs e)
    {
        var url = TxtRadioUrl.Text.Trim();
        if (url.Length > 0 && (!RadioPlayer.IsHttp(url) || url.Any(char.IsWhiteSpace)))
        { TxtAdminPageStatus.Foreground = Theme.B("#FF7B7B"); TxtAdminPageStatus.Text = Loc.T("adm_radio_bad"); return; }
        _e.SetRadio(url, CmbRadioChannel.SelectedValue is int chId ? chId : LobbyId);
        TxtAdminPageStatus.Foreground = Theme.Green; TxtAdminPageStatus.Text = Loc.T("adm_sent");
    }

    void Radio_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.RadioEnabled = ChkRadio.IsChecked == true; PnlRadio.IsEnabled = _s.RadioEnabled;
        _s.Save(); UpdateRadio();
    }

    /// <summary>Głośność radia jest jedna: suwak w Ustawieniach i suwak przy głośności głównej pokazują tę samą wartość.</summary>
    void SetRadioVolume(int pct)
    {
        pct = Math.Clamp(pct, 0, 100);
        _s.RadioVolume = pct;
        _syncRadioSliders = true;   // ustawiamy oba suwaki bez wywoływania ich obsługi (osobna flaga: _loading bywa zajęte przez inne operacje i gubiło ruchy suwaka)
        try
        {
            if ((int)Math.Round(SldRadioVol.Value) != pct) SldRadioVol.Value = pct;
            if ((int)Math.Round(SldRadioBar.Value) != pct) SldRadioBar.Value = pct;
        }
        finally { _syncRadioSliders = false; }
        LblRadioVol.Text = pct + " %"; LblRadioBar.Text = Loc.T("vol_radio", pct);
        _radio?.SetLevel(RadioLevel);
        _volSaveTimer.Stop(); _volSaveTimer.Start();
    }

    bool _syncRadioSliders;

    void RadioVol_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncRadioSliders || _loading) return;
        SetRadioVolume((int)Math.Round(SldRadioVol.Value));
    }

    void RadioBar_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncRadioSliders || _loading) return;
        SetRadioVolume((int)Math.Round(SldRadioBar.Value));
    }

    void RadioBar_Wheel(object sender, MouseWheelEventArgs e)
    {
        SetRadioVolume((int)Math.Round(SldRadioBar.Value) + (e.Delta > 0 ? 5 : -5));
        e.Handled = true;
    }

    void SaveTitle_Click(object sender, RoutedEventArgs e)
    {
        _e.SetTitle(TxtChTitle.Text.Trim());
        TxtAdminPageStatus.Foreground = Theme.Green; TxtAdminPageStatus.Text = Loc.T("adm_sent");
    }

    // ---------- rozmiar listy kanałów ----------
    void ApplyChannelScale()
    {
        double sc = Math.Clamp(_s.ChannelScale, 0.7, 1.4);
        ChannelsList.LayoutTransform = new ScaleTransform(sc, sc);
        LblChScale.Text = (int)Math.Round(sc * 100) + "%";
    }

    void ChScale_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _s.ChannelScale = Math.Round(SldChScale.Value, 2);
        ApplyChannelScale();
        _volSaveTimer.Stop(); _volSaveTimer.Start();   // zapis z opóźnieniem
    }

    void Channels_Wheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;   // bez Ctrl zwykłe przewijanie
        SldChScale.Value = Math.Clamp(_s.ChannelScale + (e.Delta > 0 ? 0.05 : -0.05), 0.7, 1.4);
        e.Handled = true;
    }

    void Connect_Click(object sender, RoutedEventArgs e)
    {
        var hostText = TxtHost.Text.Trim();
        var nick = TxtNick.Text.Trim();
        // nazwę serwera ustawia Admin (nazwa listy kanałów) - klient tylko ją pobiera przy połączeniu
        var srvName = _selServer?.Entry.Name ?? "";
        if (srvName.Length == 0) srvName = hostText;
        bool autoName = true;
        if (hostText.Length == 0 || nick.Length == 0)
        {
            TxtConnStatus.Text = Loc.T("fill_host_nick");
            return;
        }
        string host = hostText; int port = 9050;
        int idx = hostText.LastIndexOf(':');
        if (idx > 0 && hostText.Count(c => c == ':') == 1 && int.TryParse(hostText[(idx + 1)..], out var p))
        { host = hostText[..idx]; port = p; }

        _host = host; _port = port; _srvName = srvName; _autoName = autoName;
        _s.Host = hostText; _s.Nick = nick; _s.ServerPassword = PwdKey.Password; _s.Remember = ChkRemember.IsChecked == true;
        if (_s.Remember) { UpsertServer(srvName, hostText, nick, PwdKey.Password, autoName); _connEntry = _selServer?.Entry; }
        else _connEntry = null;
        _s.Save();

        TxtConnStatus.Text = "";
        BtnConnect.IsEnabled = false; BtnConnect.Content = Loc.T("connecting");
        _e.MicMuted = false; _e.Deafened = false; UpdateMuteButtons();
        try { _e.Connect(host, port, _s.ServerPassword, nick); }
        catch (Exception ex) { ShowConnect(Loc.T("error_prefix") + " " + ex.Message, keepResume: true); }
    }

    void OnConnected(int id)
    {
        _myId = id;
        _pendingAutoJoin = true; _skipSwitchSound = false; _afk = false; _sentGame = null; _gotGameList = false;
        UploadMyAvatar();   // własny obraz trzeba wysłać po każdym zalogowaniu (serwer trzyma go tylko w pamięci)   // po (ponownym) połączeniu wyślij grę od nowa
        bool wasReconnect = _reconnecting;
        _wasConnected = true;
        StopReconnect();
        ConnectOverlay.Visibility = Visibility.Collapsed;
        TxtServer.Text = _srvName.Length > 0 ? _srvName : _s.Host;
        TxtMe.Text = _s.Nick;
        RefreshMeAvatar();
        foreach (var sv in _servers) sv.IsCurrent = _connEntry != null && sv.Entry == _connEntry;
        if (!wasReconnect) ShowPage("ch");
        Sound(wasReconnect ? "connected" : "welcome");   // powrót po utracie połączenia albo zwykłe wejście na serwer
    }

    void ShowConnect(string? message, bool keepResume = false)
    {
        if (!keepResume) { _resumeChannel = -1; _resumePwd = ""; _resumePwdChannel = -1; }   // świadome rozłączenie: następne wejście na domyślny kanał
        _radio?.Stop(); _radioUrl = ""; _radioChannel = LobbyId; _radioStation = _radioTitle = ""; _radioStationName = ""; _radioIndex = _radioCount = 0; _radioCfgSeen = false;
        ApplyTitle("");
        _watching = false; _clients.Clear(); _noReconnect = false;
        _haveBaseline = false; _prevCh.Clear(); _prevNicks.Clear(); _prevRanks.Clear(); _lostIds.Clear(); _returnedIds.Clear(); _defNames.Clear(); _srvVersion = "";
        _watchingLog = false; _log.Clear();
        ResetCall(); RefreshCalls();
        foreach (var dw in _dms.Values) dw.SetPeer(-1);
        _e.Loopback = false; UpdateLoopButton();
        _wasConnected = false;
        StopReconnect();
        _channels.Clear(); _uv.Clear(); ChatBox.Document.Blocks.Clear();
        _myRank = Rank.User; _myAdminCh = -1;
        RefreshRankUi();
        TxtAdminStatus.Text = ""; TxtAdminPageStatus.Text = "";
        foreach (var sv in _servers) sv.IsCurrent = false;
        RankRegistry.Clear();
        ConnectOverlay.Visibility = Visibility.Visible;
        RefreshServerStatus();
        BtnConnect.IsEnabled = true; BtnConnect.Content = Loc.T("connect");
        TxtConnStatus.Text = message ?? "";
    }

    static string ReasonText(string r)
    {
        if (r.StartsWith("LoginFailed|")) return Loc.ServerError(r["LoginFailed|".Length..]);
        return r switch
        {
            "ConnectionFailed" => Loc.T("r_connfailed"),
            "ConnectionRejected" => Loc.T("r_rejected"),
            "Timeout" => Loc.T("r_timeout"),
            "RemoteConnectionClose" => Loc.T("r_remoteclose"),
            _ => Loc.T("r_other", r)
        };
    }

    void Leave_Click(object sender, RoutedEventArgs e)
    {
        _e.Disconnect();
        ShowConnect(null);
    }

    // ---------- automatyczne ponowne łączenie ----------
    void OnDisconnected(string reason)
    {
        if (_wasConnected && !_reconnecting)   // utrata połączenia (raz, nie przy każdej próbie)
        {
            Sound("connection_lost");
            if (!_pendingAutoJoin) { _resumeChannel = _myChannel; _resumeSrv = SrvKey; _resumeAt = DateTime.UtcNow; }   // gdy stan jeszcze nie doszedł, zostaje wcześniejszy zapis
        }
        _haveBaseline = false; _lostIds.Clear(); _returnedIds.Clear(); _watchingLog = false; ResetCall(); RefreshCalls();
        _watching = false;
        _e.Loopback = false; UpdateLoopButton();
        _e.Disconnect();
        // zły login/hasło nie ma sensu ponawiać; ponawiamy tylko, gdy wcześniej byliśmy połączeni
        bool fatal = reason.StartsWith("LoginFailed|") || _noReconnect;   // ban lub rozłączenie przez admina: bez automatycznego łączenia
        if (!fatal && _s.AutoReconnect && (_wasConnected || _reconnecting))
        {
            _trying = false;
            _lastReason = ReasonText(reason);
            if (!_reconnecting) { _reconnecting = true; _attempt = 0; _countdown = 2; }
            else _countdown = _attempt < 5 ? 3 : 10;   // po kilku nieudanych próbach łączymy rzadziej
            ReconnectOverlay.Visibility = Visibility.Visible;
            _retryTimer.Start();
            UpdateReconnectText();
            return;
        }
        ShowConnect(ReasonText(reason), keepResume: !_noReconnect);   // utrata połączenia bez automatycznego łączenia: ręczne łączenie też wraca na ostatni kanał
    }

    void RetryTimer_Tick(object? sender, EventArgs e)
    {
        if (!_reconnecting || _trying) return;
        if (--_countdown > 0) { UpdateReconnectText(); return; }
        _trying = true; _attempt++;
        UpdateReconnectText();
        try { _e.Connect(_host, _port, _s.ServerPassword, _s.Nick); }
        catch (Exception ex)
        {
            _trying = false; _lastReason = ex.Message; _countdown = 5;
            UpdateReconnectText();
        }
    }

    void UpdateReconnectText()
    {
        if (!_reconnecting) return;
        TxtReconnectReason.Text = _lastReason;
        TxtReconnectState.Text = _trying ? Loc.T("reconnecting", _attempt) : Loc.T("reconnect_in", _countdown, _attempt + 1);
    }

    void StopReconnect()
    {
        _reconnecting = false; _trying = false;
        _retryTimer.Stop();
        ReconnectOverlay.Visibility = Visibility.Collapsed;
    }

    void CancelReconnect_Click(object sender, RoutedEventArgs e)
    {
        _e.Disconnect();
        ShowConnect(null, keepResume: true);
    }

    // ---------- stan z serwera ----------
    void ApplyState(List<ChannelInfo> cs, List<UserInfo> us)
    {
        NotifyChanges(us);
        var me = us.FirstOrDefault(u => u.Id == _myId);
        if (me != null && me.Avatar != _s.Avatar) { _s.Avatar = me.Avatar; RefreshMeAvatar(); }
        _myRank = me?.Rank ?? Rank.User;
        _myAdminCh = me?.AdminChannelId ?? -1;
        _myChannel = me?.ChannelId ?? LobbyId;
        UpdateRadio();
        Dispatcher.InvokeAsync(() => { SyncRadioChannelCombo(); ApplyChannelDescs(); }, DispatcherPriority.Background);   // po odświeżeniu listy kanałów
        RefreshRankUi();

        for (int i = _channels.Count - 1; i >= 0; i--)
            if (!cs.Any(c => c.Id == _channels[i].Id)) _channels.RemoveAt(i);
        for (int i = 0; i < cs.Count; i++)
        {
            var c = cs[i];
            var vm = _channels.FirstOrDefault(x => x.Id == c.Id);
            if (vm == null) { vm = new ChannelVM { Id = c.Id }; _channels.Insert(Math.Min(i, _channels.Count), vm); }
            vm.Name = c.Name; vm.Color = c.Color; vm.HasPassword = c.HasPassword; vm.Access = c.Access;
            int cur = _channels.IndexOf(vm);
            if (cur != i) _channels.Move(cur, i);
        }

        var alive = us.Select(u => u.Id).ToHashSet();
        foreach (var id in _uv.Keys.Where(k => !alive.Contains(k)).ToList()) _uv.Remove(id);
        foreach (var id in _avatarBrushes.Keys.Where(k => !alive.Contains(k) && k != _myId).ToList()) _avatarBrushes.Remove(id);
        foreach (var u in us)
        {
            if (!_uv.TryGetValue(u.Id, out var v)) _uv[u.Id] = v = new UserVM { Id = u.Id };
            v.Nick = u.Nick; v.AvatarId = u.Avatar; v.ChannelId = u.ChannelId; v.Rank = u.Rank; v.AdminChannelId = u.AdminChannelId; v.IsMe = u.Id == _myId;
            v.ChannelName = cs.FirstOrDefault(c => c.Id == u.ChannelId)?.Name ?? "";
            v.Afk = u.Afk;
            v.CustomAvatar = _avatarBrushes.GetValueOrDefault(u.Id);
            if (!v.IsMe)   // zapamiętana głośność tego rozmówcy (po nicku)
            {
                var sv = _s.GetUserVolume(u.Nick);
                v.Volume = sv.Volume; v.UserMuted = sv.Muted;
                _e.SetUserGain(u.Id, v.Gain);
            }
        }
        ApplyMyAvatarToList();   // własny obraz widać od razu, nawet gdy serwer jest starszy
        foreach (var ch in _channels)
        {
            ch.Users.Clear();
            foreach (var u in us.Where(u => u.ChannelId == ch.Id)) ch.Users.Add(_uv[u.Id]);
        }
        foreach (var ch in _channels) ch.Denied = !CanEnter(ch);
        foreach (var v in _uv.Values) v.CanManageUser = CanManageUser(v);
        foreach (var dw in _dms.Values) dw.SetPeer(FindUser(dw.Nick)?.Id ?? -1);   // okna rozmów prywatnych: kto jest online
        FillDefChannels();
        if (_pendingAutoJoin && me != null)   // domyślny kanał wybrany przez użytkownika dla tego serwera
        {
            _pendingAutoJoin = false;
            // po utracie połączenia (do 5 min, ten sam serwer): ostatni kanał, także Lobby. Domyślny kanał tylko przy zwykłym wejściu na serwer.
            bool resume = _resumeChannel > 0 && _resumeSrv == SrvKey && DateTime.UtcNow - _resumeAt <= ResumeWindow;
            int target = -1;
            if (resume) target = _resumeChannel;
            else if (_s.DefaultChannels.TryGetValue(SrvKey, out int defId)) target = defId;
            string? rpwd = resume && _resumePwdChannel == target && _resumePwd.Length > 0 ? _resumePwd : null;
            _resumeChannel = -1;
            if (target > 0 && target != _myChannel)   // serwer zwykle sam przywraca kanał; to zapas (starszy serwer, restart serwera)
            {
                var dc = _channels.FirstOrDefault(c => c.Id == target);
                bool needPwd = dc != null && dc.HasPassword && !CanManage(dc);
                if (dc != null && !dc.Denied && (!needPwd || rpwd != null))
                {
                    _skipSwitchSound = true;
                    Dispatcher.InvokeAsync(() => { if (needPwd) _e.Join(dc.Id, rpwd!); else JoinChannel(dc); });
                }
            }
        }
        UpdateWhispers();   // ID odbiorców zmieniają się po wejściu / wyjściu osób
        RefreshWhisperList();
    }

    void RefreshRankUi()
    {
        bool canClients = Has(Perm.ViewClients), canPanel = Has(Perm.ServerSettings) || Has(Perm.ViewLog) || IsAdmin;
        BtnNavClients.Visibility = canClients ? Visibility.Visible : Visibility.Collapsed;
        if (!canClients && PgClients.Visibility == Visibility.Visible) ShowPage("ch");
        BtnAddChannel.Visibility = Has(Perm.ManageChannels) ? Visibility.Visible : Visibility.Collapsed;
        BtnNavAdmin.Visibility = canPanel ? Visibility.Visible : Visibility.Collapsed;   // panel: ustawienia serwera, dziennik i rangi (każda sekcja wg uprawnień)
        if (!canPanel && PgAdmin.Visibility == Visibility.Visible) ShowPage("ch");
        PnlSrvSettings.Visibility = Has(Perm.ServerSettings) ? Visibility.Visible : Visibility.Collapsed;
        PnlLog.Visibility = Has(Perm.ViewLog) ? Visibility.Visible : Visibility.Collapsed;
        BtnClearLog.Visibility = IsAdmin ? Visibility.Visible : Visibility.Collapsed;   // usuwanie dziennika: tylko Admin
        PnlRanks.Visibility = IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        PnlAdminLogin.Visibility = IsAdmin ? Visibility.Collapsed : Visibility.Visible;
        TxtMeRank.Text = RankRegistry.Name(_myRank);
        TxtChannelsHint.Text = _myRank switch
        {
            Rank.Admin => Loc.T("hint_admin"),
            Rank.ChannelAdmin => Loc.T("hint_ca"),
            _ => ""
        };
    }

    void Timer_Tick(object? sender, EventArgs e)
    {
        if (!_e.IsConnected) { _overlay?.SetActive(false); _radio?.Stop(); WhisperBadge.Visibility = Visibility.Collapsed; return; }
        UpdateWhisperBadge();
        int callPeer = _callState == CallState.Active ? _callPeer : -1;   // rozmowa prywatna 1:1: mówienie obu stron jest czerwone
        foreach (var v in _uv.Values) { v.IsPrivate = callPeer >= 0 && (v.Id == callPeer || v.Id == _myId); v.IsSpeaking = _e.IsSpeaking(v.Id); }
        if (_overlay != null)   // nakładka: kto mówi w moim kanale (słyszę tych ludzi, więc oni się liczą)
        {
            _overlay.SetActive(true);
            _overlay.SetSpeakers(_uv.Values.Where(v => v.IsSpeaking && (v.ChannelId == _myChannel || v.IsPrivate)).Select(v => new OverlayPerson(v.Id, v.Nick, v.AvatarBrush, v.AvatarText, v.IsPrivate)));
            if (_tick % 10 == 0) _overlay.Reposition();   // gra mogła trafić na inny monitor
        }
        MicBar.Value = _e.MicLevel;
        _radio?.SetDuck(_e.WhisperFrom() >= 0 || _uv.Values.Any(v => v.IsSpeaking && (v.ChannelId == _myChannel || v.IsPrivate)));   // ktoś mówi: radio ciszej
        if (++_tick % 5 == 0) UpdateNet();
        if (_tick % 10 == 0) UpdateRadio();   // m.in. reakcja na wyciszenie (deafen) i zmianę urządzenia wyjściowego
        if (_tick % 15 == 0) _e.CheckAudioDevices();   // co ok. 1,5 s: wyjęty/ponownie włożony kabel słuchawek albo mikrofonu
        if (_tick % 50 == 0) { CheckAfk(); CheckGame(); CheckAvatarServer(); }   // co ok. 5 s
    }

    void UpdateNet()
    {
        _e.DecayLoss();
        int ping = _e.Ping; float loss = _e.Loss;
        _overlay?.SetPing(_s.OverlayPing ? ping : null);
        int warn = _s.PingWarnMs;   // próg z ustawień (0 = ostrzeżenia wyłączone)
        if (warn > 0 && ping > warn)   // wysoki ping: jeden sygnał na przekroczenie progu (i najwyżej co 30 s)
        {
            if (!_highPing && DateTime.UtcNow - _lastHighPing > TimeSpan.FromSeconds(30)) { _lastHighPing = DateTime.UtcNow; Sound("high_ping"); }
            _highPing = true;
        }
        else if (warn <= 0 || ping < warn * 0.8) _highPing = false;   // ponowne uzbrojenie dopiero po wyraźnym spadku
        TxtPing.Text = ping + " ms";
        if (_uv.TryGetValue(_myId, out var meVm)) meVm.SetOwnPing(ping);   // ta sama liczba, w tej samej chwili, przy moim nicku
        TxtLoss.Text = Loc.T("loss_text", loss < 0.05f ? "0" : loss.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture));
        TxtLoss.Foreground = loss > 5 ? Theme.B("#FF7B7B") : loss > 1 ? Theme.B("#F5A623") : Theme.Muted;
        int bars = ping < 50 ? 4 : ping < 100 ? 3 : ping < 200 ? 2 : 1;
        if (loss > 5) bars = Math.Max(1, bars - 1);
        var on = Theme.Accent; var off = Theme.B("#4A5266");
        Bar1.Fill = bars >= 1 ? on : off; Bar2.Fill = bars >= 2 ? on : off;
        Bar3.Fill = bars >= 3 ? on : off; Bar4.Fill = bars >= 4 ? on : off;
    }

    // ---------- kanały: wejście, menu ----------
    void Channel_Down(object sender, MouseButtonEventArgs e)
    {
        _downChannel = (sender as FrameworkElement)?.Tag as ChannelVM;
        _dragStart = e.GetPosition(null);
    }

    void Channel_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ChannelVM c } && _downChannel == c) JoinChannel(c);
        _downChannel = null;
    }

    void JoinChannel(ChannelVM c)
    {
        if (c.Id == _myChannel) return;
        if (c.Denied) { MessageBox.Show(this, Loc.ServerError("RankRequired"), "VOXLY"); return; }
        if (c.HasPassword && !CanManage(c))
        {
            var pwd = Dialogs.Prompt(this, Loc.T("ch_pwd_title"), Loc.T("ch_pwd_prompt", c.Name), true);
            if (pwd == null) return;
            _resumePwdChannel = c.Id; _resumePwd = pwd;   // tylko w pamięci: do powrotu na kanał z hasłem po utracie połączenia
            _e.Join(c.Id, pwd);
        }
        else _e.Join(c.Id);
    }

    static ContextMenu NewMenu() => new() { Style = (Style)Application.Current.FindResource("DarkContextMenu") };   // ciemne menu z App.xaml

    static MenuItem Item(string header, Action act, bool check = false)
    {
        var m = new MenuItem { Header = header, IsChecked = check, Style = (Style)Application.Current.FindResource("DarkMenuItem") };
        m.Click += (_, _) => act();
        return m;
    }

    void Channel_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: ChannelVM c } || !CanManage(c)) return;
        var menu = NewMenu();
        menu.Items.Add(Item(Loc.T("m_edit"), () =>
        {
            var r = ChannelDialog.Show(this, Loc.T("m_edit_title"), c.Name, c.Color, c.HasPassword, true, c.Access, Has(Perm.ManageChannels) && c.Id != LobbyId, c.Desc, _e.ChannelDescMax);
            if (r != null) _e.EditChannel(c.Id, r.Name, r.Color, r.PwdMode, r.Password, r.Access, r.Description);
        }));
        if (Has(Perm.ManageChannels) && c.Id != LobbyId)
            menu.Items.Add(Item(Loc.T("m_delete"), () =>
            {
                if (MessageBox.Show(this, Loc.T("m_delete_q", c.Name), Loc.T("m_delete"),
                        MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) { _e.DeleteChannel(c.Id); Sound("channel_deleted"); }
            }));
        menu.IsOpen = true;
    }

    void AddChannel_Click(object sender, RoutedEventArgs e)
    {
        var r = ChannelDialog.Show(this, Loc.T("m_new_title"), "", "#3B82F6", false, true, (byte)(Wire.AccessAll | RankRegistry.CustomAccessMask), true, "", _e.ChannelDescMax);
        if (r != null) { _e.CreateChannel(r.Name, r.Color, r.PwdMode == 2 ? r.Password : "", r.Access, r.Description); Sound("channel_created"); }
    }

    // ---------- zarządzanie użytkownikiem: rangi i przenoszenie ----------
    void User_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: UserVM t } row) return;
        var menu = NewMenu();
        if (!t.IsMe) menu.Items.Add(Item(Loc.T("m_dm"), () => OpenDm(t.Nick, true)));
        if (!t.IsMe) menu.Items.Add(Item(Loc.T("m_volume"), () => ShowVolumePopup(t, row)));
        if (!t.IsMe) menu.Items.Add(Item(Loc.T("m_whisper"), () => ChooseWhisperKey(t.Nick)));
        if (CanManageUser(t)) menu.Items.Add(Item(Loc.T("m_manage"), () => OpenUserDialog(t)));
        if (menu.Items.Count > 0) menu.IsOpen = true;
    }

    // ---------- głośność poszczególnych użytkowników ----------
    void UserVolume_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: UserVM t } btn) ShowVolumePopup(t, btn);
    }

    void ShowVolumePopup(UserVM t, FrameworkElement target)
    {
        if (t.IsMe) return;
        var muted = Theme.Muted;
        var valueText = new TextBlock { Foreground = muted, HorizontalAlignment = HorizontalAlignment.Right };
        var slider = new Slider
        {
            Minimum = 0, Maximum = 200, Value = t.Volume, Width = 230, SmallChange = 5, LargeChange = 10,
            TickFrequency = 50, TickPlacement = TickPlacement.BottomRight, Margin = new Thickness(0, 6, 0, 0)
        };
        var mute = new CheckBox { Content = Loc.T("vol_mute"), IsChecked = t.UserMuted, Margin = new Thickness(0, 10, 0, 0) };
        var reset = new Button
        {
            Content = Loc.T("vol_reset"), Background = Theme.CardHead, Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left
        };
        void Apply()
        {
            t.Volume = (int)Math.Round(slider.Value);
            t.UserMuted = mute.IsChecked == true;
            valueText.Text = t.Volume + "%";
            _s.SetUserVolume(t.Nick, t.Volume, t.UserMuted);   // zapis do pliku dopiero po zamknięciu okienka
            _e.SetUserGain(t.Id, t.Gain);
        }
        valueText.Text = t.Volume + "%";
        slider.ValueChanged += (_, _) => Apply();
        mute.Checked += (_, _) => Apply();
        mute.Unchecked += (_, _) => Apply();
        reset.Click += (_, _) => { slider.Value = 100; mute.IsChecked = false; Apply(); };

        var header = new DockPanel();
        DockPanel.SetDock(valueText, Dock.Right);
        header.Children.Add(valueText);
        header.Children.Add(new TextBlock { Text = t.Nick, FontWeight = FontWeights.SemiBold, FontSize = 15, Margin = new Thickness(0, 0, 16, 0) });
        var panel = new StackPanel();
        panel.Children.Add(header); panel.Children.Add(slider); panel.Children.Add(mute); panel.Children.Add(reset);
        panel.Children.Add(new TextBlock
        {
            Text = Loc.T("vol_hint"), Foreground = muted, FontSize = 11, TextWrapping = TextWrapping.Wrap,
            MaxWidth = 230, Margin = new Thickness(0, 10, 0, 0)
        });
        var border = new Border
        {
            Child = panel, Background = Theme.Card, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(14)
        };
        System.Windows.Documents.TextElement.SetForeground(border, Theme.Text);   // Popup nie dziedziczy koloru tekstu z okna
        var popup = new Popup
        {
            PlacementTarget = target, Placement = PlacementMode.Bottom, StaysOpen = false,
            AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade, Child = border
        };
        popup.Closed += (_, _) => _s.Save();
        // otwieramy po zamknięciu ewentualnego menu kontekstowego, inaczej popup zamknie się od razu
        Dispatcher.InvokeAsync(() => popup.IsOpen = true, DispatcherPriority.Background);
    }

    void OpenUserDialog(UserVM t)
    {
        if (!CanManageUser(t)) return;
        var r = UserDialog.Show(this, t, _channels.ToList(), CanChangeRankOf(t.Rank), CanMoveUser(t), IsAdmin, AssignableRanks());
        if (r == null) return;
        if (r.MoveToLobby) _e.Kick(t.Id);
        else _e.SetRank(t.Id, r.Rank, r.ChannelId);
    }

    // ---------- klienci serwera (online i offline), tylko Admin ----------
    readonly ObservableCollection<ClientVM> _clients = new();
    ICollectionView? _clientsView;
    bool _watching, _noReconnect;

    void InitClientsView()
    {
        _clientsView = CollectionViewSource.GetDefaultView(_clients);
        _clientsView.Filter = ClientFilter;
        _clientsView.SortDescriptions.Add(new SortDescription(nameof(ClientVM.SortKey), ListSortDirection.Ascending));
        if (_clientsView is ICollectionViewLiveShaping live)   // sortowanie i filtr reagują na zmianę stanu bez przeładowania listy
        {
            if (live.CanChangeLiveSorting) { live.LiveSortingProperties.Add(nameof(ClientVM.SortKey)); live.IsLiveSorting = true; }
            if (live.CanChangeLiveFiltering)
            {
                live.LiveFilteringProperties.Add(nameof(ClientVM.Online));
                live.LiveFilteringProperties.Add(nameof(ClientVM.Banned));
                live.IsLiveFiltering = true;
            }
        }
        ClientsList.ItemsSource = _clientsView;
        FillClientFilter();
    }

    void FillClientFilter()
    {
        bool was = _loading; _loading = true;
        int i = Math.Max(0, CmbClientFilter.SelectedIndex);
        CmbClientFilter.ItemsSource = new[] { Loc.T("cl_f_all"), Loc.T("cl_f_online"), Loc.T("cl_f_offline"), Loc.T("cl_f_banned") };
        CmbClientFilter.SelectedIndex = i;
        _loading = was;
    }

    bool ClientFilter(object o)
    {
        var c = (ClientVM)o;
        var q = TxtClientSearch.Text.Trim();
        if (q.Length > 0 && !c.Nick.Contains(q, StringComparison.OrdinalIgnoreCase)) return false;
        return CmbClientFilter.SelectedIndex switch { 1 => c.Online, 2 => !c.Online, 3 => c.Banned, _ => true };
    }

    void ClientFilter_Changed(object sender, SelectionChangedEventArgs e) { if (!_loading) _clientsView?.Refresh(); }
    void ClientSearch_Changed(object sender, TextChangedEventArgs e) { if (!_loading) _clientsView?.Refresh(); }

    void ApplyClients(List<ClientInfo> list)
    {
        var ids = list.Select(i => i.Id).ToHashSet();
        for (int i = _clients.Count - 1; i >= 0; i--)
            if (!ids.Contains(_clients[i].Id)) _clients.RemoveAt(i);
        foreach (var info in list)
        {
            var vm = _clients.FirstOrDefault(x => x.Id == info.Id);
            if (vm == null) { vm = new ClientVM { Id = info.Id }; _clients.Add(vm); }
            vm.Update(info, _channels.FirstOrDefault(c => c.Id == info.ChannelId)?.Name ?? "");
        }
        TxtClientStats.Text = Loc.T("cl_stats", list.Count(i => i.Online), list.Count(i => !i.Online), list.Count(i => i.Banned));
    }

    void ClientManage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ClientVM c }) OpenClientDialog(c);
    }

    void OpenClientDialog(ClientVM c)
    {
        if (!Has(Perm.ViewClients) || c.You) return;
        bool prot = IsProtected(c.Rank);
        bool canRank = CanChangeRankOf(c.Rank);
        bool canBan = Has(Perm.Ban) && !prot, canKick = Has(Perm.Kick) && !prot;
        if (!canRank && !canBan && !canKick) return;
        var r = ClientDialog.Show(this, c, _channels.ToList(), canRank, canBan, canKick, IsAdmin, AssignableRanks());
        if (r == null) return;
        _e.ClientAction(c.Id, (byte)r.Act, r.Rank, r.ChannelId);
    }

    // ---------- aktualizacje (GitHub Releases) ----------
    UpdateInfo? _update;
    bool _updating;

    async void CheckUpdate_Click(object sender, RoutedEventArgs e) => await CheckUpdateAsync(true);

    readonly DispatcherTimer _updStatusTimer = new() { Interval = TimeSpan.FromSeconds(8) };

    void SetUpdateStatus(string text, Brush brush, bool autoClear)
    {
        _updStatusTimer.Stop();
        TxtUpdateStatus.Foreground = brush;
        TxtUpdateStatus.Text = text;
        if (autoClear) _updStatusTimer.Start();
    }

    async Task CheckUpdateAsync(bool manual)
    {
        if (_updating) return;
        if (manual)
        {
            SetUpdateStatus(Loc.T("upd_checking"), Theme.Muted, false);
            BtnCheckUpdate.IsEnabled = false;
        }
        try
        {
            var info = await Updater.CheckAsync();
            if (info != null)
            {
                _update = info;
                ShowUpdateBanner();
                SetUpdateStatus(Loc.T("upd_available", info.VersionText), Theme.Green, true);
            }
            else if (manual)
            {
                SetUpdateStatus(Loc.T("upd_latest", Updater.CurrentText), Theme.Green, true);
            }
        }
        catch (Exception ex)
        {
            if (manual) SetUpdateStatus(Loc.T("upd_error", ex.Message), Brushes.IndianRed, false);
        }
        finally { BtnCheckUpdate.IsEnabled = true; }
    }

    void ShowUpdateBanner()
    {
        if (_update == null) return;
        TxtUpdateBanner.Text = Loc.T("upd_banner", _update.VersionText, Updater.CurrentText);
        PbUpdate.Visibility = Visibility.Collapsed;
        BtnUpdateNow.IsEnabled = true; BtnUpdateLater.IsEnabled = true;
        UpdateBanner.Visibility = Visibility.Visible;
    }

    void UpdateLater_Click(object sender, RoutedEventArgs e) => UpdateBanner.Visibility = Visibility.Collapsed;

    async void UpdateNow_Click(object sender, RoutedEventArgs e)
    {
        if (_update == null || _updating) return;
        _updating = true;
        BtnUpdateNow.IsEnabled = false; BtnUpdateLater.IsEnabled = false;
        PbUpdate.Value = 0; PbUpdate.Visibility = Visibility.Visible;
        try
        {
            var progress = new Progress<double>(p =>
            {
                PbUpdate.Value = p;
                TxtUpdateBanner.Text = Loc.T("upd_downloading", (int)(p * 100));
            });
            var path = await Updater.DownloadAsync(_update, progress);
            TxtUpdateBanner.Text = Loc.T("upd_installing");
            Updater.LaunchInstaller(path);
            Application.Current.Shutdown();   // instalator zamknie resztę, wgra nową wersję i uruchomi ją ponownie
        }
        catch (Exception ex)
        {
            TxtUpdateBanner.Text = Loc.T("upd_error", ex.Message);
            PbUpdate.Visibility = Visibility.Collapsed;
            BtnUpdateNow.IsEnabled = true; BtnUpdateLater.IsEnabled = true;
            _updating = false;
        }
    }

    // ---------- test mikrofonu ----------
    void Loop_Click(object sender, RoutedEventArgs e)
    {
        _e.Loopback = !_e.Loopback;
        UpdateLoopButton();
    }

    void UpdateLoopButton()
    {
        BtnLoop.Content = Loc.T(_e.Loopback ? "loop_stop" : "loop_start");
        BtnLoop.Background = _e.Loopback ? Theme.B("#D9363E") : Theme.Accent;
    }

    // ---------- kanały: przeciąganie (drag and drop) ----------
    void Channel_Move(object sender, MouseEventArgs e)
    {
        if (!Has(Perm.ManageChannels) || e.LeftButton != MouseButtonState.Pressed || _downChannel == null) return;
        var d = e.GetPosition(null) - _dragStart;
        if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var src = _downChannel;
        _downChannel = null;
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(DragFormat, src.Id), DragDropEffects.Move);
    }

    bool CanDrop(DragEventArgs e) =>
        (Has(Perm.ManageChannels) && e.Data.GetDataPresent(DragFormat)) ||
        (e.Data.GetDataPresent(UserFormat) && (Has(Perm.MoveUsers) || (int)e.Data.GetData(UserFormat)! == _myId));

    UserVM? _downUser;
    Point _userDragStart;

    static bool InsideButton(DependencyObject? d, DependencyObject stop)
    {
        while (d != null && d != stop)
        {
            if (d is Button) return true;
            d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    void UserRow_Down(object sender, MouseButtonEventArgs e)
    {
        _downUser = (sender as FrameworkElement)?.Tag as UserVM;
        _userDragStart = e.GetPosition(null);
        if (e.OriginalSource is DependencyObject src && InsideButton(src, (DependencyObject)sender)) _downUser = null;   // klik w przycisk to nie przeciąganie
    }

    void UserRow_Move(object sender, MouseEventArgs e)
    {
        if (_downUser == null || e.LeftButton != MouseButtonState.Pressed) return;
        if (!(_downUser.Id == _myId || Has(Perm.MoveUsers))) return;   // swoją osobę może przeciągać każdy, cudzą tylko ten, kto może przenosić
        var d = e.GetPosition(null) - _userDragStart;
        if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var u = _downUser;
        _downUser = null;
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(UserFormat, u.Id), DragDropEffects.Move);
    }

    void Card_DragEnter(object sender, DragEventArgs e)
    {
        if (CanDrop(e) && sender is Border b) b.BorderBrush = Theme.Accent;
    }

    void Card_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = CanDrop(e) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    void Card_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is Border b) b.BorderBrush = Brushes.Transparent;
    }

    void Card_Drop(object sender, DragEventArgs e)
    {
        if (sender is not Border { Tag: ChannelVM target } b) return;
        b.BorderBrush = Brushes.Transparent;
        if (e.Data.GetDataPresent(UserFormat))   // użytkownik upuszczony na kanał
        {
            int uid = (int)e.Data.GetData(UserFormat)!;
            if (uid == _myId) JoinChannel(target);                       // siebie przenosisz jak zwykłym wejściem (hasło, ranga)
            else if (Has(Perm.MoveUsers)) _e.MoveUser(uid, target.Id);   // przenoszenie innych (Admin i rangi z uprawnieniem)
            e.Handled = true;
            return;
        }
        if (!Has(Perm.ManageChannels) || !e.Data.GetDataPresent(DragFormat)) return;
        int srcId = (int)e.Data.GetData(DragFormat)!;
        if (srcId != target.Id) { _e.MoveChannel(srcId, _channels.IndexOf(target)); Sound("channel_moved"); }
        e.Handled = true;
    }

    // ---------- czat ----------
    void AddChat(int id, string text)
    {
        var nick = (_uv.TryGetValue(id, out var u) ? u.Nick : "?") + ":";
        var p = new System.Windows.Documents.Paragraph();
        p.Inlines.Add(new System.Windows.Documents.Run(DateTime.Now.ToString("HH:mm") + " ") { Foreground = Theme.Muted });
        p.Inlines.Add(new System.Windows.Documents.Run(nick + " ") { Foreground = Theme.B("#6AA5FF"), FontWeight = FontWeights.SemiBold });
        p.Inlines.Add(new System.Windows.Documents.Run(text));
        ChatBox.Document.Blocks.Add(p);
        Dispatcher.InvokeAsync(() => ChatBox.ScrollToEnd(), DispatcherPriority.Background);
    }

    void SendChat_Click(object sender, RoutedEventArgs e)
    {
        var t = TxtChat.Text.Trim();
        if (t.Length == 0) return;
        _e.SendChat(t); TxtChat.Clear();
    }

    void TxtChat_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { SendChat_Click(sender, e); e.Handled = true; }
    }

    // ---------- nawigacja ----------
    void Nav_Click(object sender, RoutedEventArgs e) => ShowPage((string)((Button)sender).Tag);

    void ShowPage(string p)
    {
        PgClients.Visibility = p == "clients" && Has(Perm.ViewClients) ? Visibility.Visible : Visibility.Collapsed;
        bool want = p == "clients" && Has(Perm.ViewClients);   // lista klientów jest odświeżana na żywo tylko na otwartej stronie
        if (want != _watching) { _watching = want; if (_e.IsConnected) _e.WatchClients(want); }
        PgChannels.Visibility = p == "ch" ? Visibility.Visible : Visibility.Collapsed;
        PgChat.Visibility = p == "chat" ? Visibility.Visible : Visibility.Collapsed;
        PgServers.Visibility = p == "servers" ? Visibility.Visible : Visibility.Collapsed;
        if (p == "servers") { TxtNoServers.Visibility = _servers.Count == 0 ? Visibility.Visible : Visibility.Collapsed; RefreshServerStatus(); }   // liczba osób online przy każdym serwerze
        PgSettings.Visibility = p == "set" ? Visibility.Visible : Visibility.Collapsed;
        PgAdmin.Visibility = p == "admin" && (IsAdmin || Has(Perm.ServerSettings) || Has(Perm.ViewLog)) ? Visibility.Visible : Visibility.Collapsed;
        bool wantLog = p == "admin" && Has(Perm.ViewLog);   // dziennik jest odświeżany na żywo tylko na otwartej stronie panelu
        if (wantLog != _watchingLog) { _watchingLog = wantLog; if (_e.IsConnected) _e.WatchLog(wantLog); }
    }

    // ---------- przyciski dolnego paska ----------
    void Mic_Click(object sender, RoutedEventArgs e) { _e.MicMuted = !_e.MicMuted; UpdateMuteButtons(); }

    void Deaf_Click(object sender, RoutedEventArgs e)
    {
        _e.Deafened = !_e.Deafened;
        _e.ApplyVolume();
        UpdateMuteButtons();
    }

    void UpdateMuteButtons()
    {
        bool mic = _e.MicMuted || _e.Deafened;   // zagłuszenie wycisza też mikrofon
        BtnMic.Background = mic ? Theme.B("#D9363E") : Theme.Accent;
        MicSlash.Visibility = mic ? Visibility.Visible : Visibility.Collapsed;
        LblMic.Text = Loc.T(mic ? "unmute_mic" : "mute_mic");
        BtnDeaf.Background = _e.Deafened ? Theme.B("#D9363E") : Theme.Accent;
        DeafSlash.Visibility = _e.Deafened ? Visibility.Visible : Visibility.Collapsed;
        LblDeaf.Text = Loc.T(_e.Deafened ? "unmute_sound" : "mute_sound");
    }

    // ---------- ustawienia ----------
    static string KeyName(int key) => key switch
    {
        0 => Loc.T("key_none"),
        0x04 => Loc.T("key_mid"),
        0x05 => Loc.T("key_x1"),
        0x06 => Loc.T("key_x2"),
        var vk => KeyInterop.KeyFromVirtualKey(vk).ToString()
    };

    // ---------- skróty wyciszania (działają też, gdy okno jest w tle) ----------
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    readonly DispatcherTimer _keyTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    bool _micKeyDown, _spkKeyDown;   // poprzedni stan: przełączamy raz na naciśnięcie, nie przez cały czas trzymania

    static bool IsDown(int vk) => vk != 0 && (GetAsyncKeyState(vk) & 0x8000) != 0;

    void PollMuteKeys()
    {
        bool mic = IsDown(_s.MicKey), spk = IsDown(_s.SpeakerKey);
        bool micPressed = mic && !_micKeyDown, spkPressed = spk && !_spkKeyDown;
        _micKeyDown = mic; _spkKeyDown = spk;
        if (_capture.Length > 0 || _dialogOpen || !_e.IsConnected) return;
        // pisanie na czacie w Voxly nie przełącza wyciszenia
        if (Application.Current.Windows.OfType<Window>().Any(w => w.IsActive) &&
            Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or PasswordBox) return;
        if (micPressed) Mic_Click(this, new RoutedEventArgs());
        if (spkPressed) Deaf_Click(this, new RoutedEventArgs());
    }

    void RefreshKeyButtons()
    {
        BtnPttKey.Content = _capture == "ptt" ? Loc.T("ptt_press") : Loc.T("ptt_key", KeyName(_s.PttKey));
        BtnMicKey.Content = _capture == "mic" ? Loc.T("hk_press") : Loc.T("hk_mic", KeyName(_s.MicKey));
        BtnSpkKey.Content = _capture == "spk" ? Loc.T("hk_press") : Loc.T("hk_spk", KeyName(_s.SpeakerKey));
        RefreshWhisperList();
    }

    // ---------- szept do wybranej osoby ----------
    bool _dialogOpen;

    void UpdateWhispers() => _e.Whispers = _s.WhisperKeys.Select(kv => (kv.Value, FindUser(kv.Key) is { IsMe: false } u ? u.Id : -1)).ToArray();

    void RemoveWhisperKey(int vk)
    {
        foreach (var nick in _s.WhisperKeys.Where(kv => kv.Value == vk).Select(kv => kv.Key).ToList()) _s.WhisperKeys.Remove(nick);
    }

    void ChooseWhisperKey(string nick)
    {
        var key = nick.ToLowerInvariant();
        _dialogOpen = true;
        int? vk = WhisperKeyDialog.Show(this, nick, _s.WhisperKeys.TryGetValue(key, out var old) ? KeyName(old) : KeyName(0));
        _dialogOpen = false;
        _micKeyDown = _spkKeyDown = true;
        if (vk == null) return;
        if (vk == 0) _s.WhisperKeys.Remove(key);
        else if (vk == _s.PttKey || vk == _s.MicKey || vk == _s.SpeakerKey) { MessageBox.Show(this, Loc.T("wh_taken"), "VOXLY"); return; }
        else { RemoveWhisperKey(vk.Value); _s.WhisperKeys[key] = vk.Value; }
        _s.Save();
        UpdateWhispers();
        RefreshWhisperList();
    }

    void RefreshWhisperList()
    {
        PnlWhispers.Children.Clear();
        foreach (var (nick, vk) in _s.WhisperKeys.OrderBy(kv => kv.Key).ToList())
        {
            var name = FindUser(nick)?.Nick ?? nick;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var change = new Button { Content = name + ": " + KeyName(vk) };
            change.Click += (_, _) => ChooseWhisperKey(name);
            var remove = new Button { Content = Loc.T("wh_remove"), Margin = new Thickness(8, 0, 0, 0) };
            remove.Click += (_, _) => { _s.WhisperKeys.Remove(nick); _s.Save(); UpdateWhispers(); RefreshWhisperList(); };
            row.Children.Add(change); row.Children.Add(remove);
            PnlWhispers.Children.Add(row);
        }
    }

    void UpdateWhisperBadge()
    {
        string text = "";
        int to = _e.WhisperTarget;
        if (to != VoiceEngine.NoWhisper)
            text = _e.MicMuted || _e.Deafened ? Loc.T("wh_muted")
                 : !_e.WhisperSupported ? Loc.T("wh_server")
                 : _uv.TryGetValue(to, out var t) ? Loc.T("wh_to", t.Nick) : Loc.T("wh_offline");
        else if (_uv.TryGetValue(_e.WhisperFrom(), out var f)) text = Loc.T("wh_from", f.Nick);
        TxtWhisper.Text = text;
        WhisperBadge.Visibility = text.Length > 0 && _e.IsConnected ? Visibility.Visible : Visibility.Collapsed;
    }

    void StartCapture(string target)
    {
        _capture = target;
        TxtKeyStatus.Visibility = Visibility.Collapsed;
        RefreshKeyButtons();
    }

    /// <summary>Przypisuje klawisz; jeden klawisz może mieć tylko jedną funkcję.</summary>
    void AssignKey(int vk)
    {
        string target = _capture;
        _capture = "";
        if (target == "ptt")
        {
            _s.PttKey = vk;
            if (_s.MicKey == vk) _s.MicKey = 0;
            if (_s.SpeakerKey == vk) _s.SpeakerKey = 0;
            RemoveWhisperKey(vk);
        }
        else if (vk != 0 && vk == _s.PttKey) TxtKeyStatus.Visibility = Visibility.Visible;
        else if (target == "mic")
        {
            _s.MicKey = vk;
            if (_s.SpeakerKey == vk) _s.SpeakerKey = 0;
        }
        else
        {
            _s.SpeakerKey = vk;
            if (_s.MicKey == vk) _s.MicKey = 0;
        }
        if (target != "ptt" && vk != 0 && vk != _s.PttKey) RemoveWhisperKey(vk);
        UpdateWhispers();
        _micKeyDown = _spkKeyDown = true;   // klawisz jest jeszcze wciśnięty, nie traktuj tego jako użycia skrótu
        _s.Save();
        RefreshKeyButtons();
    }

    void Mic_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CmbMic.SelectedIndex < 0) return;
        _s.MicDevice = CmbMic.SelectedIndex == 0 ? "" : (string)CmbMic.SelectedItem;
        _s.Save(); _e.RestartAudio();
    }

    void Spk_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CmbSpk.SelectedIndex < 0) return;
        _s.SpeakerDevice = CmbSpk.SelectedIndex == 0 ? "" : (string)CmbSpk.SelectedItem;
        _s.Save(); _e.RestartAudio();
    }

    void Mode_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.Mode = RbPtt.IsChecked == true ? "PTT" : "VAD";
        _s.Save();
    }

    void PttKey_Click(object sender, RoutedEventArgs e) => StartCapture("ptt");
    void MicKey_Click(object sender, RoutedEventArgs e) => StartCapture("mic");
    void SpkKey_Click(object sender, RoutedEventArgs e) => StartCapture("spk");

    void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_capture.Length == 0) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        e.Handled = true;
        if (key == Key.Escape) { _capture = ""; RefreshKeyButtons(); }
        else if (_capture != "ptt" && key is Key.Delete or Key.Back) AssignKey(0);   // usunięcie skrótu
        else AssignKey(KeyInterop.VirtualKeyFromKey(key));
    }

    // przyciski myszy (lewy i prawy pomijamy, żeby nie blokować klikania)
    void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_capture.Length == 0) return;
        int vk = e.ChangedButton switch
        {
            MouseButton.Middle => 0x04,
            MouseButton.XButton1 => 0x05,
            MouseButton.XButton2 => 0x06,
            _ => 0
        };
        if (vk == 0) return;
        e.Handled = true;
        AssignKey(vk);
    }

    // usuwanie szumów / kasowanie echa / redukcja echa (zmiany działają od razu, bez ponownego łączenia)
    void Fx_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || ChkNoise == null || ChkAec == null || ChkEchoRed == null || CmbEchoRed == null || PnlEchoRed == null) return;
        _s.NoiseSuppression = ChkNoise.IsChecked == true;
        _s.EchoCancellation = ChkAec.IsChecked == true;
        _s.EchoReduction = ChkEchoRed.IsChecked == true;
        if (CmbEchoRed.SelectedItem is ComboBoxItem { Tag: string t } && int.TryParse(t, out var db)) _s.EchoReductionDb = db;
        PnlEchoRed.IsEnabled = _s.EchoReduction;
        _s.Save();
    }

    void Threshold_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _s.Threshold = SldThreshold.Value; _s.Save();
    }

    readonly DispatcherTimer _volSaveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };

    void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _s.Volume = SldVolume.Value;
        _e.ApplyVolume();
        UpdateVolLabel();
        _volSaveTimer.Stop(); _volSaveTimer.Start();   // zapis do pliku dopiero chwilę po zakończeniu ruchu suwaka
    }

    void Volume_Wheel(object sender, MouseWheelEventArgs e)
    {
        SldVolume.Value = Math.Clamp(SldVolume.Value + (e.Delta > 0 ? 0.05 : -0.05), 0, 2);
        e.Handled = true;
    }

    /// <summary>Podwójne kliknięcie na suwaku wraca do 100%.</summary>
    void Volume_Reset(object sender, MouseButtonEventArgs e) { SldVolume.Value = 1; e.Handled = true; }

    void UpdateVolLabel()
    {
        int pct = (int)Math.Round(SldVolume.Value * 100);
        LblVol.Text = Loc.T("vol_master", pct);
        if (pct > 100) LblVol.Foreground = Theme.B("#F5A623"); else LblVol.SetResourceReference(TextBlock.ForegroundProperty, "Muted");   // pomarańczowy = wzmocnienie ponad 100%
        IcoVol.Text = pct == 0 ? "\uE74F" : "\uE767";
    }

    void AdminLogin_Click(object sender, RoutedEventArgs e)
    {
        if (PwdAdmin.Password.Length > 0) _e.AdminLogin(PwdAdmin.Password);
    }

    void SaveSrvPwd_Click(object sender, RoutedEventArgs e)
    {
        _e.SetServerPassword(ChkSrvPwd.IsChecked == true, TxtSrvPwd.Text);
        TxtSrvPwd.Clear();
    }

    void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _timer.Stop();
        _pingTimer.Stop(); _pinger.Dispose();
        _retryTimer.Stop();
        _volSaveTimer.Stop();
        _tray?.Dispose();
        _radio?.Dispose(); _radio = null;
        _overlay?.Close(); _overlay = null;   // inaczej ukryte okno nakładki trzymałoby proces przy życiu
        _s.Save();   // zapis ustawień (np. głośności), gdyby timer jeszcze nie zdążył
        _e.Dispose();
    }
}
