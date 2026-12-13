using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VoiceShared;

namespace VoiceClient;

/// <summary>Okno tworzenia i edycji własnej rangi: nazwa, kolor plakietki i uprawnienia. Zwraca null po anulowaniu (Id = NewRank dla nowej).</summary>
public static class RankDialog
{
    static readonly Regex Hex = new("^#[0-9A-Fa-f]{6}$");
    static readonly string[] Palette =
    {
        "#F5C518", "#FF8800", "#E5484D", "#EC4899", "#A855F7", "#3B82F6", "#22D3EE", "#3DDC57", "#84CC16", "#9CA3AF"
    };

    public static RankDef? Show(Window owner, RankDef? existing)
    {
        string color = existing != null && Hex.IsMatch(existing.Color) ? existing.Color : "#3B82F6";
        var win = new Window
        {
            Title = Loc.T(existing == null ? "rk_dlg_new" : "rk_dlg_edit"), Owner = owner, Width = 470, SizeToContent = SizeToContent.Height,
            MaxHeight = SystemParameters.WorkArea.Height * 0.92, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, Background = Theme.Panel, Foreground = Theme.Text, FontSize = 14
        };

        var name = new TextBox { Text = existing?.Name ?? "", MaxLength = Wire.MaxRankName, Margin = new Thickness(0, 4, 0, 10) };
        var previewText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold };
        var preview = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2, 7, 2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12), Child = previewText };

        var hexBox = new TextBox { Text = color, Width = 100, MaxLength = 7, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 12) };
        var swatches = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        var swatchList = new List<(Border b, string c)>();

        void Paint()
        {
            var (bg, fg) = RankRegistry.BadgeFor(color);
            preview.Background = bg; previewText.Foreground = fg;
            previewText.Text = (name.Text.Trim().Length > 0 ? name.Text.Trim() : Loc.T("rk_name")).ToUpperInvariant();
            foreach (var (b, c) in swatchList) b.BorderBrush = string.Equals(c, color, StringComparison.OrdinalIgnoreCase) ? Brushes.White : Brushes.Transparent;
        }
        name.TextChanged += (_, _) => Paint();

        foreach (var c in Palette)
        {
            var sw = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = Theme.B(c), Margin = new Thickness(0, 0, 6, 6), BorderThickness = new Thickness(2), Cursor = Cursors.Hand };
            string pick = c;
            sw.MouseLeftButtonUp += (_, _) => { color = pick; hexBox.Text = pick; Paint(); };
            swatches.Children.Add(sw); swatchList.Add((sw, c));
        }
        hexBox.TextChanged += (_, _) => { var t = hexBox.Text.Trim(); if (Hex.IsMatch(t)) { color = t.ToUpperInvariant(); Paint(); } };

        // uprawnienia
        var checks = new List<(Perm p, CheckBox cb)>();
        var permPanel = new StackPanel();
        foreach (var (perm, key) in RankRegistry.PermList)
        {
            var content = new StackPanel();
            content.Children.Add(new TextBlock { Text = Loc.T("perm_" + key), FontWeight = FontWeights.SemiBold });
            content.Children.Add(new TextBlock { Text = Loc.T("perm_" + key + "_d"), Foreground = Theme.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxWidth = 380, Margin = new Thickness(0, 1, 0, 0) });
            var cb = new CheckBox { Content = content, IsChecked = existing != null && (existing.Perms & (int)perm) != 0, Margin = new Thickness(0, 0, 0, 8), VerticalContentAlignment = VerticalAlignment.Top };
            checks.Add((perm, cb)); permPanel.Children.Add(cb);
        }

        RankDef? result = null;
        var error = new TextBlock { Foreground = Theme.B("#FF7B7B"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        var ok = new Button { Content = Loc.T("save"), Width = 100, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new Button { Content = Loc.T("cancel"), Width = 100, Background = Theme.CardHead, IsCancel = true };
        ok.Click += (_, _) =>
        {
            var n = name.Text.Trim();
            if (n.Length == 0) { error.Text = Loc.T("rk_err_name"); return; }
            if (!Hex.IsMatch(color)) { error.Text = Loc.T("rk_err_color"); return; }
            int perms = checks.Where(x => x.cb.IsChecked == true).Aggregate(0, (m, x) => m | (int)x.p);
            result = new RankDef(existing?.Id ?? Wire.NewRank, n, color.ToUpperInvariant(), perms);
            win.DialogResult = true;
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);

        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock { Text = Loc.T("rk_name") });
        root.Children.Add(name);
        root.Children.Add(preview);
        root.Children.Add(new TextBlock { Text = Loc.T("rk_color") });
        root.Children.Add(swatches);
        root.Children.Add(hexBox);
        root.Children.Add(new TextBlock { Text = Loc.T("rk_perms"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 2) });
        root.Children.Add(new TextBlock { Text = Loc.T("rk_perms_hint"), Foreground = Theme.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        root.Children.Add(permPanel);
        root.Children.Add(error);
        root.Children.Add(buttons);

        win.Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
        Paint();
        name.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
        return win.ShowDialog() == true ? result : null;
    }
}
