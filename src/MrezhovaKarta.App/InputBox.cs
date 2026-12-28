using System.Windows;
using System.Windows.Controls;

namespace MrezhovaKarta.App;

public static class InputBox
{
    public static string? Ask(Window owner, string prompt, string initial)
    {
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 6, 0, 10), MinWidth = 280 };
        var ok = new Button { Content = Loc.T("Save"), IsDefault = true, Style = (Style)owner.FindResource("PrimaryButton") };
        var cancel = new Button { Content = Loc.T("Cancel"), IsCancel = true, Margin = new Thickness(0, 2, 0, 2) };
        var w = new Window
        {
            Title = Loc.T("AppTitle"),
            Owner = owner,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Style = (Style)owner.FindResource("AppWindow"),
            Content = new StackPanel
            {
                Margin = new Thickness(14),
                Children =
                {
                    new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap, MaxWidth = 480 },
                    box,
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
                },
            },
        };
        ok.Click += (_, _) => w.DialogResult = true;
        w.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return w.ShowDialog() == true ? box.Text : null;
    }
}
