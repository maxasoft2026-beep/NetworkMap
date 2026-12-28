using System.Windows.Controls;
using System.Windows;
using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Models;

namespace MrezhovaKarta.App;

public partial class DeviceWindow : Window
{
    private readonly Device _d;
    private static readonly LinkKind[] LinkOrder = [LinkKind.Unknown, LinkKind.Wired, LinkKind.WiFi, LinkKind.Virtual];

    public DeviceWindow(Device d)
    {
        InitializeComponent();
        _d = d;
        TitleText.Text = Inventory.DisplayName(d);
        base.Title = TitleText.Text;

        var eng = App.Engine;
        var outages = eng.Db.Outages(DateTime.UtcNow.AddDays(-7), d.Mac);
        // two columns: the first is as wide as its longest text in the language of the program
        void L(string k, object? v)
        {
            if (v?.ToString() is not { Length: > 0 } text) return;
            var row = Facts.RowDefinitions.Count;
            Facts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var key = new TextBlock { Text = k, Margin = new Thickness(0, 1, 14, 1), Style = (Style)FindResource("MutedText"), TextWrapping = TextWrapping.NoWrap };
            var value = new TextBlock { Text = text, Margin = new Thickness(0, 1, 0, 1), TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(key, row);
            Grid.SetRow(value, row);
            Grid.SetColumn(value, 1);
            Facts.Children.Add(key);
            Facts.Children.Add(value);
        }
        L(Tr.T("Статус", "Status"), d.Online ? Tr.T("онлайн", "online") : Tr.T($"изчезнал от {d.LastSeen.ToLocalTime():dd.MM.yyyy HH:mm}", $"gone since {d.LastSeen.ToLocalTime():dd.MM.yyyy HH:mm}"));
        L("IP", d.Ip);
        L("MAC", d.Mac + (MacUtil.IsLocallyAdministered(d.Mac) ? Tr.T("  (случаен/локален)", "  (random/local)") : ""));
        L(Tr.T("Производител", "Vendor"), d.Vendor);
        L(Tr.T("DNS име", "DNS name"), d.DnsName);
        L("NetBIOS", d.NetBiosName);
        L(Tr.T("Внесено име", "Imported name"), d.ImportedName);
        L(Tr.T("Име от интегр.", "Integration name"), d.IntegrationName is null ? null : $"{d.IntegrationName} ({d.IntegrationSource})");
        if (Inventory.NameIsGuess(d)) L(Tr.T("Името", "Name"), Tr.T("непотвърдено — впишете ръчно име по-долу", "unconfirmed — enter a name below"));
        L(Tr.T("Връзка", "Link"), DeviceRow.LinkLabel(WifiAssociator.EffectiveLink(d)));
        if (d.ApHost is not null)
        {
            L(Tr.T("Точка", "Access point"), d.ApHost + (d.ApSource == ApSource.Exclusion ? Tr.T(" (по изключване)", " (by exclusion)") : $" ({d.ApSource})"));
            L(Tr.T("Интерфейс", "Interface"), d.ApInterface);
            L("SSID", d.Ssid);
            L(Tr.T("Сигнал", "Signal"), d.SignalDbm is { } s ? $"{s} dBm · {Loc.T(SignalQuality.LangKey(SignalQuality.Of(s)))} ({Loc.T("SignalHeardByAp")})"
                : d.ApSource == ApSource.Exclusion ? Loc.T("NoSignalData")
                : d.ApStale ? string.Format(Loc.T("ApStaleFrom"), d.ApSeen?.ToLocalTime().ToString("dd.MM HH:mm")) : "—");
            L(Tr.T("Последно на т.", "Last on AP"), d.ApSeen?.ToLocalTime().ToString("dd.MM HH:mm"));
        }
        if (d.LastApHost is not null && d.LastApHost != d.ApHost)
            L(Tr.T("Предишна точка", "Previous AP"), d.LastApHost + Tr.T(" (история, не е текуща)", " (history, not current)"));
        foreach (var r in eng.RouterResults.Values)
            foreach (var a in r.AccessList.Where(a => a.Mac == d.Mac))
                L("Access-list", $"{r.Host}: {(a.Blocked ? "block" : "allow")} {a.Comment}");
        // ПОУКИ R6.2–R6.4: hops, "on the edge", a better AP, what is blocked on this AP
        var now = DateTime.UtcNow;
        var hops = eng.Db.ApHops(d.Mac, now.AddDays(-7));
        if (WifiInsights.OnTheEdge(hops, now)) L(Tr.T("На ръба", "On the edge"), Tr.T("прескача между точки (2+ пъти за час)", "hops between access points (2+ times an hour)"));
        if (WifiInsights.Better(d, eng.Db.BestSignals(d.Mac), now) is { } better)
            L(Tr.T("По-добра точка", "Better AP"), $"{eng.ApLabel(better.Ap)}: {better.BestSignal} dBm (+{better.Gain} dB)");
        if (d.Ip is not null && eng.RouterResults.TryGetValue(d.Ip, out var own) && own.AccessList.Any(a => a.Blocked))
            L(Tr.T("Блокирани тук", "Blocked here"), string.Join(", ", own.AccessList.Where(a => a.Blocked).Select(a =>
                (eng.Inventory.Get(a.Mac) is { } bd ? Inventory.DisplayName(bd) : a.Mac) + (a.Comment is null ? "" : $" ({a.Comment})"))));
        if (d.Model is not null) L(Tr.T("Модел", "Model"), d.Model);
        if (d.RoleWhy is not null) L(Tr.T("Роля", "Role"), d.RoleWhy);
        if (d.Services is not null) L(Tr.T("Услуги", "Services"), d.Services);
        L(Tr.T("Първо видян", "First seen"), d.FirstSeen.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
        L(Tr.T("Пинг", "Ping"), d.LastRttMs is { } rtt ? $"{rtt:0} ms" : null);
        L(Tr.T("Прекъсв. 7 д", "Outages 7 d"), outages.Count);

        NameBox.Text = d.ManualName ?? "";
        LinkBox.ItemsSource = LinkOrder.Select(k => k == LinkKind.Unknown ? Loc.T("CardAuto") : DeviceRow.LinkLabel(k)).ToList();
        LinkBox.SelectedIndex = Array.IndexOf(LinkOrder, d.ManualLink);
        KeyBox.IsChecked = d.IsKey;
        NoPingBox.IsChecked = d.NoPing;
        NoteBox.Text = d.Note ?? "";

        // expected AP (R6.5)
        _aps = eng.Db.LoadRouters().Where(r => r.Kind is RouterKind.MikroTik or RouterKind.Asus or RouterKind.None).Select(r => r.Host)
            .Concat(eng.Inventory.Snapshot().Where(x => x.Role == DeviceRole.AccessPoint && x.Ip is not null).Select(x => x.Ip!)).Distinct().ToList();
        ExpectedApBox.ItemsSource = new[] { "—" }.Concat(_aps.Select(eng.ApLabel)).ToList();
        var rule = eng.LoadExpectedAp().FirstOrDefault(r => r.Mac == d.Mac);
        ExpectedApBox.SelectedIndex = rule is null ? 0 : _aps.IndexOf(rule.Ap) + 1;
        if (rule is not null) ExpectedMinBox.Text = rule.Minutes.ToString();

        // linked MAC (R3.5): "this MAC is a second interface of …"
        _others = eng.Inventory.Snapshot().Where(x => x.Mac != d.Mac && x.LinkedTo is null).OrderBy(x => Inventory.DisplayName(x)).ToList();
        LinkedBox.ItemsSource = new[] { "—" }.Concat(_others.Select(x => $"{Inventory.DisplayName(x)} ({x.Ip ?? x.Mac})")).ToList();
        LinkedBox.SelectedIndex = d.LinkedTo is null ? 0 : _others.FindIndex(x => x.Mac == d.LinkedTo) + 1;

        var hist = outages.Select(o => new EventRow(o.StartUtc.ToLocalTime().ToString("dd.MM HH:mm"),
                o.EndUtc is { } e ? Tr.T($"прекъсване {(int)(e - o.StartUtc).TotalMinutes} мин", $"outage, {(int)(e - o.StartUtc).TotalMinutes} min") : Tr.T("прекъсване (продължава)", "outage (still going on)"), EventKind.WentOffline))
            .Concat(eng.Db.RecentEvents(50, d.Mac).Select(ev => new EventRow(ev.TimeUtc.ToLocalTime().ToString("dd.MM HH:mm"), ev.Text, ev.Kind)))
            .OrderByDescending(x => x.Time).ToList();
        hist.InsertRange(0, hops.Take(20).Select(h => new EventRow(h.TimeUtc.ToLocalTime().ToString("dd.MM HH:mm"),
            $"Wi-Fi: {eng.ApLabel(h.FromAp)} → {eng.ApLabel(h.ToAp)}{(h.SignalDbm is { } s ? $" ({s} dBm)" : "")}", EventKind.ApChanged)));
        HistoryList.ItemsSource = hist.OrderByDescending(x => x.Time).ToList();
    }

    private List<string> _aps = [];
    private List<Device> _others = [];

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _d.ManualName = string.IsNullOrWhiteSpace(NameBox.Text) ? null : NameBox.Text.Trim();
        _d.ManualLink = LinkOrder[Math.Max(0, LinkBox.SelectedIndex)];
        _d.IsKey = KeyBox.IsChecked == true;
        _d.NoPing = NoPingBox.IsChecked == true;
        _d.Note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim();
        _d.LinkedTo = LinkedBox.SelectedIndex > 0 ? _others[LinkedBox.SelectedIndex - 1].Mac : null;
        var rules = App.Engine.LoadExpectedAp().Where(r => r.Mac != _d.Mac).ToList();
        if (ExpectedApBox.SelectedIndex > 0)
            rules.Add(new WifiInsights.ExpectedApRule(_d.Mac, _aps[ExpectedApBox.SelectedIndex - 1], int.TryParse(ExpectedMinBox.Text, out var m) && m > 0 ? m : 15));
        App.Engine.SaveExpectedAp(rules);
        App.Engine.Inventory.Update(_d);
        App.Engine.RebuildTopology();
        DialogResult = true;
    }

    private void Forget_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show($"{Loc.T("CardForget")}: {Inventory.DisplayName(_d)}?", Loc.T("AppTitle"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        App.Engine.Inventory.Remove(_d.Mac);
        DialogResult = true;
    }
}
