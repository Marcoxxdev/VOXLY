using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace VoiceClient;

/// <summary>Wybór klawisza szeptu. Zwraca kod klawisza, 0 = usuń, null = anuluj.</summary>
static class WhisperKeyDialog
{
    public static int? Show(Window owner, string nick, string currentKey)
    {
        int? result = null;
        var root = new StackPanel { Margin = new Thickness(18) };
        root.Children.Add(new TextBlock { Text = nick, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        root.Children.Add(new TextBlock { Text = Loc.T("wh_press"), TextWrapping = TextWrapping.Wrap });
        root.Children.Add(new TextBlock { Text = Loc.T("wh_current", currentKey), Foreground = Theme.Muted, Margin = new Thickness(0, 8, 0, 0) });
        root.Children.Add(new TextBlock { Text = Loc.T("wh_cancel"), Foreground = Theme.Muted, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) });

        var win = new Window
        {
            Owner = owner, Title = Loc.T("wh_title"), Content = root, Width = 360, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            Background = Theme.Panel, Foreground = Theme.Text, FontSize = 14
        };
        void Done(int? vk) { result = vk; win.Close(); }
        win.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            e.Handled = true;
            if (key == Key.Escape) Done(null);
            else if (key is Key.Delete or Key.Back) Done(0);
            else if (KeyInterop.VirtualKeyFromKey(key) is var vk and > 0) Done(vk);
        };
        win.PreviewMouseDown += (_, e) =>
        {
            int vk = e.ChangedButton switch { MouseButton.Middle => 0x04, MouseButton.XButton1 => 0x05, MouseButton.XButton2 => 0x06, _ => 0 };
            if (vk != 0) { e.Handled = true; Done(vk); }
        };
        win.ShowDialog();
        return result;
    }
}
