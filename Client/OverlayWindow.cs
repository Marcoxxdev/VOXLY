using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace VoiceClient;

/// <summary>
/// Nakładka nad grami: kto aktualnie mówi, kto wszedł na serwer lub wyszedł oraz (opcjonalnie) opóźnienie.
/// To zwykłe, przezroczyste okno na wierzchu, "przepuszczające" myszkę i klawiaturę do gry. Nie wstrzykuje się w procesy gier,
/// więc nie ma kontaktu z anticheatami. Działa nad grami w trybie okno / okno bez obramowania
/// (Windows nie pozwala rysować nad grą w prawdziwym trybie "pełny ekran wyłączny").
/// </summary>
/// <summary>Osoba na nakładce: avatar jako pędzel (obrazek albo kolor) oraz litera, gdy avatar jest tylko kolorem.</summary>
public sealed record OverlayPerson(int Id, string Nick, Brush Avatar, string Letter, bool Private = false);

public sealed class OverlayWindow : Window
{
    public const int TopLeft = 0, TopRight = 1, BottomLeft = 2, BottomRight = 3;

    const int GWL_EXSTYLE = -20;
    const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    const double EdgeGap = 14;
    static readonly TimeSpan EventLife = TimeSpan.FromSeconds(6);

    readonly StackPanel _stack = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    readonly List<OverlayPerson> _speakers = new();
    readonly List<(string Text, bool Joined, Brush Avatar, string Letter, DateTime Until)> _events = new();
    int _corner = TopRight;
    int _ping = -1;          // < 0 = nie pokazuj
    bool _active;            // połączony z serwerem
    bool _preview;           // podgląd z ustawień (działa też bez połączenia)

    public OverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        Title = "VOXLY overlay";
        Content = _stack;
        _stack.Margin = new Thickness(0);
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        };
        SizeChanged += (_, _) => Reposition();
        _timer.Tick += (_, _) =>
        {
            if (_events.RemoveAll(x => x.Until <= DateTime.UtcNow) > 0) Rebuild();
            if (_preview && _events.Count == 0) { _preview = false; Rebuild(); }
        };
    }

    public void SetCorner(int corner) { _corner = Math.Clamp(corner, 0, 3); Reposition(); }

    /// <summary>Połączenie z serwerem: poza serwerem nakładka jest ukryta.</summary>
    public void SetActive(bool on) { if (_active == on) return; _active = on; if (!on) { _events.Clear(); _speakers.Clear(); } Rebuild(); }

    /// <summary>Podgląd z ustawień: na kilka sekund pokazuje przykładowe wpisy.</summary>
    public void Preview(string joined, string left)
    {
        _preview = true;
        PushEvent(joined, true, Theme.Avatar("Voxly"), "V"); PushEvent(left, false, Theme.Avatar("Voxly"), "V");
    }

    /// <summary>Opóźnienie w ms; null = nie pokazuj.</summary>
    public void SetPing(int? ms) { int v = ms ?? -1; if (v == _ping) return; _ping = v; Rebuild(); }

    /// <summary>Kto mówi. Kolejność jest stała: kto zaczął wcześniej, jest wyżej.</summary>
    public void SetSpeakers(IEnumerable<OverlayPerson> people)
    {
        var now = people.ToList();
        var next = _speakers.Select(sp => now.FirstOrDefault(n => n.Id == sp.Id)).OfType<OverlayPerson>()
            .Concat(now.Where(n => _speakers.All(sp => sp.Id != n.Id))).ToList();
        if (next.SequenceEqual(_speakers)) return;   // zmiana nicku lub avatara też odświeża nakładkę
        _speakers.Clear(); _speakers.AddRange(next);
        Rebuild();
    }

    /// <summary>Krótka informacja: ktoś wszedł na serwer (true) albo wyszedł (false).</summary>
    public void PushEvent(string text, bool joined, Brush avatar, string letter)
    {
        _events.Add((text, joined, avatar, letter, DateTime.UtcNow + EventLife));
        while (_events.Count > 5) _events.RemoveAt(0);
        Rebuild();
    }

    /// <summary>Okno gry bywa na innym monitorze niż VOXLY: nakładka ląduje na monitorze z aktywnym oknem.</summary>
    public void Reposition()
    {
        if (!IsVisible || ActualWidth <= 0) return;
        System.Drawing.Rectangle b;
        try { b = System.Windows.Forms.Screen.FromHandle(GetForegroundWindow()).Bounds; }
        catch { b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds; }
        var dpi = VisualTreeHelper.GetDpi(this);
        double l = b.Left / dpi.DpiScaleX, t = b.Top / dpi.DpiScaleY, w = b.Width / dpi.DpiScaleX, h = b.Height / dpi.DpiScaleY;
        Left = _corner is TopLeft or BottomLeft ? l + EdgeGap : l + w - ActualWidth - EdgeGap;
        Top = _corner is TopLeft or TopRight ? t + EdgeGap : t + h - ActualHeight - EdgeGap;
    }

    void Rebuild()
    {
        _stack.Children.Clear();
        _stack.HorizontalAlignment = HorizontalAlignment.Left;
        bool right = _corner is TopRight or BottomRight;
        if (_active || _preview)
        {
            foreach (var ev in _events)
                _stack.Children.Add(Pill(ev.Joined ? "＋" : "－", ev.Text, ev.Joined ? Theme.Green : Theme.B("#F5A623"), Brushes.White, right, ev.Avatar, ev.Letter));
            var talking = _active ? _speakers : new List<OverlayPerson> { new(0, "VOXLY", Theme.Avatar("Voxly"), "V") };
            foreach (var n in talking)
                { var col = n.Private ? UserVM.PrivateRed : Theme.Green; _stack.Children.Add(Pill("", n.Nick, col, col, right, n.Avatar, n.Letter, col)); }
            int ping = _active ? _ping : _ping >= 0 ? 24 : -1;
            if (ping >= 0)
            {
                var c = ping < 80 ? Theme.Green : ping < 160 ? Theme.B("#F5A623") : Theme.B("#FF7B7B");
                _stack.Children.Add(Pill("◆", ping + " ms", c, Brushes.White, right));
            }
        }
        if (_stack.Children.Count == 0) { if (IsVisible) Hide(); }
        else
        {
            if (!IsVisible) Show();
            UpdateLayout(); Reposition();
        }
        if (_events.Count == 0) _timer.Stop(); else _timer.Start();
    }

    static Border Pill(string glyph, string text, Brush glyphBrush, Brush textBrush, bool right, Brush? avatar = null, string letter = "", Brush? ring = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
        if (avatar != null)
        {
            var av = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = avatar, Margin = new Thickness(0, 0, 8, 0),
                BorderBrush = ring ?? Brushes.Transparent, BorderThickness = new Thickness(2), VerticalAlignment = VerticalAlignment.Center
            };
            if (letter.Length > 0)
                av.Child = new TextBlock { Text = letter, Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.Bold, FontFamily = new FontFamily("Segoe UI"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(av);
        }
        if (glyph.Length > 0)
            row.Children.Add(new TextBlock { Text = glyph, Foreground = glyphBrush, FontSize = 12, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) });
        row.Children.Add(new TextBlock { Text = text, Foreground = textBrush, FontSize = 14, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Segoe UI"), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis });
        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xB8, 0x10, 0x12, 0x18)),
            CornerRadius = new CornerRadius(avatar != null ? 17 : 7), Padding = avatar != null ? new Thickness(4, 3, 14, 3) : new Thickness(10, 5, 12, 5), Margin = new Thickness(0, 0, 0, 4),
            HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left, Child = row
        };
    }
}
