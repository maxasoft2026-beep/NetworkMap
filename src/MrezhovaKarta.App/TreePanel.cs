using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MrezhovaKarta.Core.Topology;

namespace MrezhovaKarta.App;

/// <summary>
/// "How it's connected" (cable only) and "Full map" (everything): the tree + summary (confirmed / guesses / manual),
/// proposals for unmanaged switches, warnings, and the topology editor (right-click menu, drag a box onto another).
/// </summary>
public sealed class TreePanel : DockPanel
{
    private readonly bool _cableOnly;
    private readonly TopologyView _view = new();
    private readonly TextBlock _summary = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _notes = new();
    private readonly Expander _notesBox;

    public TreePanel(bool cableOnly)
    {
        _cableOnly = cableOnly;
        var bar = new DockPanel { Margin = new Thickness(0, 6, 0, 6), LastChildFill = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        Button B(string text, string tip, Action a)
        {
            var b = new Button { Content = text, ToolTip = tip, MinWidth = 40, Height = 34, Margin = new Thickness(0, 0, 6, 0), FontSize = 15 };
            b.Click += (_, _) => a();
            buttons.Children.Add(b);
            return b;
        }
        B("+", Loc.T("TreeZoomIn"), () => _view.ZoomBy(1.2));
        B("−", Loc.T("TreeZoomOut"), () => _view.ZoomBy(1 / 1.2));
        B("1:1", Loc.T("TreeZoom1"), _view.ResetZoom);
        B("⤢", Loc.T("TreeFit"), _view.Fit);
        B("⛶", Loc.T("TreeFullScreen"), OpenFullScreen);
        DockPanel.SetDock(buttons, Dock.Left);
        bar.Children.Add(buttons);
        bar.Children.Add(_summary);
        DockPanel.SetDock(bar, Dock.Top);
        Children.Add(bar);

        _notesBox = new Expander { Content = new ScrollViewer { Content = _notes, MaxHeight = 170, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
        DockPanel.SetDock(_notesBox, Dock.Top);
        Children.Add(_notesBox);

        var hint = new TextBlock { Text = Loc.T("TreeHint"), Foreground = (Brush)Application.Current.FindResource("Muted"), Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
        DockPanel.SetDock(hint, Dock.Bottom);
        Children.Add(hint);
        Children.Add(new Border { BorderBrush = (Brush)Application.Current.FindResource("Border"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = _view });

        _view.NodeDoubleClicked += n => { if (n.Device is { } d) Main?.OpenCard(d.Mac); };
        _view.NodeMenuRequested += ShowMenu;
        _view.NodeDropped += (src, dst) =>
        {
            if (MessageBox.Show(string.Format(Loc.T("TreeMoveAsk"), src.Name, dst.Name), Loc.T("AppTitle"), MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                Change(db => SetEdge(db, src, ParentRef(dst), null));
        };
    }

    private static MainWindow? Main => Application.Current.MainWindow as MainWindow ?? Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();

    public void Refresh()
    {
        var t = App.Engine.Topology;
        if (t is null)
        {
            _summary.Text = Loc.T("TreeWaiting");
            _view.SetTree(null);
            return;
        }
        _view.SetTree(t.Root, _cableOnly ? n => !n.ViaWifi && n.Kind is not NodeKind.WifiNet and not NodeKind.Group : null);
        _summary.Text = string.Format(Loc.T("TreeSummary"), t.Confirmed, t.Probable, t.Manual)
                        + (t.Confirmed == 0 ? "  " + Loc.T("TreeImproveHint") : "");

        _notes.Children.Clear();
        foreach (var p in t.Proposals)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            void Btn(string text, Action a) { var b = new Button { Content = text, Margin = new Thickness(4, 0, 0, 0) }; b.Click += (_, _) => a(); btns.Children.Add(b); }
            Btn(Loc.T("TreeConfirm"), () => Change(db => db.SetHiddenDecision(p.Key, 1, null)));
            Btn(Loc.T("TreeReject"), () => Change(db => db.SetHiddenDecision(p.Key, 2, null)));
            Btn(Loc.T("MenuRename"), () => RenameHidden(p.Key, t.Nodes.GetValueOrDefault(p.NodeId)?.Name ?? ""));
            DockPanel.SetDock(btns, Dock.Right);
            row.Children.Add(btns);
            row.Children.Add(new TextBlock { Text = "💡 " + string.Format(Loc.T("TreeProposal"), p.Count, p.SwitchName, p.Port), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            _notes.Children.Add(row);
        }
        foreach (var w in t.Warnings)
            _notes.Children.Add(new TextBlock { Text = "⚠ " + w, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.FindResource("Warn"), Margin = new Thickness(0, 2, 0, 2) });
        var count = t.Proposals.Count + t.Warnings.Count;
        _notesBox.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _notesBox.Header = string.Format(Loc.T("TreeNotes"), t.Proposals.Count, t.Warnings.Count);
        if (count > 0 && _notesBox.Tag is null) { _notesBox.IsExpanded = true; _notesBox.Tag = true; }
    }

    // ---------- editor ----------
    private static string Ref(TopoNode n) => n.Device?.Mac ?? n.Id;

    private static string ParentRef(TopoNode n) => n.Kind == NodeKind.Gateway ? "root" : Ref(n);

    /// <summary>One manual link per device: an older link by IP (from an imported list) is replaced, not doubled.</summary>
    private static void SetEdge(Core.Storage.Db db, TopoNode n, string parent, string? port)
    {
        if (n.Device?.Ip is { } ip) db.DeleteManualEdge("ip:" + ip);
        db.SetManualEdge(Ref(n), parent, port);
    }

    private static void Change(Action<Core.Storage.Db> a)
    {
        a(App.Engine.Db);
        App.Engine.RebuildTopology();
    }

    private void ShowMenu(TopoNode n, Point at)
    {
        var m = new ContextMenu();
        void Item(string text, Action a) { var i = new MenuItem { Header = text }; i.Click += (_, _) => a(); m.Items.Add(i); }
        var db = App.Engine.Db;
        var manual = db.LoadManualEdges().Any(e => e.Child == Ref(n) || (n.Device?.Ip is { } ip && e.Child == "ip:" + ip));

        if (n.Device is { } d)
        {
            Item(Loc.T("MenuOpenCard"), () => Main?.OpenCard(d.Mac));
            Item(Loc.T("MenuRename"), () => { Main?.RenameDevice(d.Mac); App.Engine.RebuildTopology(); });
        }
        if (n.Kind == NodeKind.HiddenSwitch)
        {
            var key = n.Id[2..];
            Item(Loc.T("TreeConfirm"), () => Change(x => x.SetHiddenDecision(key, 1, null)));
            Item(Loc.T("TreeReject"), () => Change(x => x.SetHiddenDecision(key, 2, null)));
            Item(Loc.T("MenuRename"), () => RenameHidden(key, n.Name));
        }
        if (n.Kind == NodeKind.ManualNode)
        {
            Item(Loc.T("MenuRename"), () =>
            {
                if (Main is { } w && InputBox.Ask(w, Loc.T("MenuRename"), n.Name) is { Length: > 0 } name)
                    Change(x => x.SaveVirtualNode(new VirtualNode(n.Id, name.Trim())));
            });
            Item(Loc.T("TreeDeleteNode"), () => Change(x => x.DeleteVirtualNode(n.Id)));
        }
        if (n.Kind is not NodeKind.Gateway and not NodeKind.WifiNet and not NodeKind.Group)
        {
            Item(Loc.T("TreeMoveUnder"), () => MoveUnder(n));
            Item(Loc.T("TreeAddSwitchAbove"), () => AddSwitchAbove(n));
            if (manual)
                Item(Loc.T("TreeBackToAuto"), () => Change(x =>
                {
                    x.DeleteManualEdge(Ref(n));
                    if (n.Device?.Ip is { } ip) x.DeleteManualEdge("ip:" + ip);
                }));
        }
        m.Items.Add(new Separator());
        Item(Loc.T("TreeWhy"), () => MessageBox.Show(TopologyView.TipFor(n), Loc.T("AppTitle")));
        m.PlacementTarget = _view;
        m.Placement = System.Windows.Controls.Primitives.PlacementMode.RelativePoint;
        m.HorizontalOffset = at.X;
        m.VerticalOffset = at.Y;
        m.IsOpen = true;
    }

    private static void RenameHidden(string key, string current)
    {
        if (Main is { } w && InputBox.Ask(w, Loc.T("MenuRename"), current) is { Length: > 0 } name)
            Change(x => x.SetHiddenDecision(key, 1, name.Trim()));
    }

    private static IEnumerable<TopoNode> Descendants(TopoNode n) => n.Children.SelectMany(c => Descendants(c).Prepend(c));

    private void MoveUnder(TopoNode n)
    {
        var t = App.Engine.Topology;
        if (t is null || Main is not { } owner) return;
        var bad = Descendants(n).Select(x => x.Id).Append(n.Id).ToHashSet();
        var options = t.Nodes.Values
            .Where(x => !bad.Contains(x.Id) && x.Kind is NodeKind.Gateway or NodeKind.Router or NodeKind.HiddenSwitch or NodeKind.ManualNode or NodeKind.WifiNet)
            .OrderBy(x => x.Kind).ThenBy(x => x.Name).ToList();
        var box = new ComboBox { ItemsSource = options.Select(o => o.Name + (o.Device?.Ip is { } ip ? $" ({ip})" : "")).ToList(), SelectedIndex = 0, MinWidth = 320, Margin = new Thickness(0, 6, 0, 10) };
        var port = new TextBox { MinWidth = 120, Margin = new Thickness(0, 4, 0, 10) };
        var ok = new Button { Content = Loc.T("Save"), IsDefault = true, Style = (Style)owner.FindResource("PrimaryButton") };
        var dlg = new Window
        {
            Title = Loc.T("TreeMoveUnder"), Owner = owner, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            Content = new StackPanel
            {
                Margin = new Thickness(14),
                Children =
                {
                    new TextBlock { Text = string.Format(Loc.T("TreeMovePrompt"), n.Name) }, box,
                    new TextBlock { Text = Loc.T("TreePortOptional") }, port,
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, new Button { Content = Loc.T("Cancel"), IsCancel = true } } },
                },
            },
        };
        ok.Click += (_, _) => dlg.DialogResult = true;
        if (dlg.ShowDialog() != true || box.SelectedIndex < 0) return;
        var target = options[box.SelectedIndex];
        Change(x => SetEdge(x, n, ParentRef(target), string.IsNullOrWhiteSpace(port.Text) ? null : port.Text.Trim()));
    }

    private static void AddSwitchAbove(TopoNode n)
    {
        if (Main is not { } w || InputBox.Ask(w, Loc.T("TreeAddSwitchAbove"), Loc.T("TreeNewSwitchName")) is not { Length: > 0 } name) return;
        var t = App.Engine.Topology;
        var parent = t is not null && n.ParentId is { } pid && t.Nodes.TryGetValue(pid, out var p) ? p : null;
        var id = "v:" + Guid.NewGuid().ToString("N")[..8];
        Change(x =>
        {
            x.SaveVirtualNode(new VirtualNode(id, name.Trim()));
            x.SetManualEdge(id, parent is null ? "root" : ParentRef(parent), n.Port);
            SetEdge(x, n, id, null);
        });
    }

    private void OpenFullScreen()
    {
        var panel = new TreePanel(_cableOnly) { Margin = new Thickness(10) };
        var w = new Window
        {
            Title = Loc.T("AppTitle"), WindowStyle = WindowStyle.None, WindowState = WindowState.Maximized,
            Background = (Brush)Application.Current.FindResource("Bg"), Content = panel, Owner = Main,
        };
        void Upd() => w.Dispatcher.BeginInvoke(panel.Refresh);
        App.Engine.TopologyChanged += Upd;
        w.Closed += (_, _) => App.Engine.TopologyChanged -= Upd;
        w.KeyDown += (_, e) => { if (e.Key is Key.Escape or Key.F11) w.Close(); };
        w.Loaded += (_, _) => { panel.Refresh(); };
        w.Show();
    }
}
