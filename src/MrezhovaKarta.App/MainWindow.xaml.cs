using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Net;

namespace MrezhovaKarta.App;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DeviceRow> _rows = [];
    private readonly Dictionary<string, DeviceRow> _byMac = new();
    private readonly ICollectionView _view;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromSeconds(1) };
    private volatile bool _dirty = true;
    private bool _loadingProfiles;

    private readonly TreePanel _cablePanel = new(cableOnly: true), _fullPanel = new(cableOnly: false);

    public MainWindow()
    {
        InitializeComponent();
        foreach (var a in UiSettings.DonateAmounts)
        {
            var b = new Button { Content = $"{a} €", MinWidth = 52 };
            b.Click += (_, _) => UiSettings.Open(UiSettings.DonateLink(a));
            DonateButtons.Children.Add(b);
        }
        var other = new Button { Content = Loc.T("DonateOther") };
        other.Click += (_, _) => UiSettings.Open(UiSettings.DonateUrl);
        DonateButtons.Children.Add(other);
        DonateRow.Visibility = App.Ui.HideDonate ? Visibility.Collapsed : Visibility.Visible;
        ConnectedHost.Content = _cablePanel;
        FullHost.Content = _fullPanel;
        _view = CollectionViewSource.GetDefaultView(_rows);
        _view.Filter = FilterRow;
        _view.SortDescriptions.Add(new SortDescription(nameof(DeviceRow.IpSort), ListSortDirection.Ascending));
        DevicesGrid.ItemsSource = _view;
        FitColumns();

        _refresh.Tick += (_, _) => { if (_dirty) Refresh(); };
        _refresh.Start();
        AttachEngine();
        LoadProfiles();
    }

    public void AttachEngine()
    {
        App.Engine.Inventory.Changed += () => _dirty = true;
        App.Engine.StatusChanged += () => Dispatcher.BeginInvoke(UpdateStatus);
        App.Engine.TopologyChanged += () => Dispatcher.BeginInvoke(RefreshTrees);
        RefreshTrees();
        _rows.Clear();
        _byMac.Clear();
        _dirty = true;
        LoadSettings();
    }

    /// <summary>The widths of the short columns of "All devices", from the texts in the chosen language.</summary>
    private void FitColumns()
    {
        double Text(string t, double size) => new FormattedText(t, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Brushes.Black, 1).WidthIncludingTrailingWhitespace;
        void Fit(DataGridColumn c, double least, string header, params string[] cells) =>
            c.Width = Math.Ceiling(Math.Max(least, Math.Max(Text(Loc.T(header), FontSize) + 24, cells.Select(x => Text(x, FontSize) + 18).DefaultIfEmpty().Max())));

        Fit(StatusColumn, 62, "ColStatus");
        Fit(LinkColumn, 80, "ColLink", Loc.T("LinkWired") + "?", Loc.T("LinkWifi"), Loc.T("LinkVirtual"));
        Fit(SsidColumn, 110, "ColSsid");
        Fit(SignalColumn, 140, "ColSignal", [Loc.T("NoSignalData"), .. Enum.GetValues<SignalLevel>().Select(q => $"-88 dBm · {Loc.T(SignalQuality.LangKey(q))}")]);
        Fit(SinceColumn, 90, "ColSince");
        Fit(OutagesColumn, 80, "ColOutages");
        ShareWidth();
    }

    /// <summary>The name, the vendor and the access point share the rest of the width.</summary>
    private void ShareWidth()
    {
        var rest = DevicesGrid.ActualWidth - SystemParameters.VerticalScrollBarWidth - 4
                   - DevicesGrid.Columns.Where(c => c != NameColumn && c != VendorColumn && c != ApColumn).Sum(c => c.Width.Value);
        NameColumn.Width = Math.Max(150, Math.Floor(rest * 2 / 4.8));
        VendorColumn.Width = Math.Max(90, Math.Floor(rest * 1.3 / 4.8));
        ApColumn.Width = Math.Max(100, Math.Floor(rest * 1.5 / 4.8));
    }

    private void DevicesGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged) ShareWidth();
    }

    private void RefreshTrees()
    {
        _cablePanel.Refresh();
        _fullPanel.Refresh();
    }

    // ---------- window behavior: close → tray ----------
    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
        App.Current.MainHidden();
    }

    // ---------- header ----------
    public void ReloadProfiles() => LoadProfiles();

    private void LoadProfiles()
    {
        _loadingProfiles = true;
        ProfileBox.ItemsSource = Profiles.All();
        ProfileBox.SelectedItem = Profiles.All().FirstOrDefault(p => p.Id == Profiles.Active().Id);
        _loadingProfiles = false;
    }

    private async void Profile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfiles || ProfileBox.SelectedItem is not Profile p || p.Id == Profiles.Active().Id) return;
        await App.Current.SwitchProfileAsync(p);
    }

    private void ScanNow_Click(object sender, RoutedEventArgs e) => _ = App.Engine.ScanNowAsync();

    private void UpdateStatus()
    {
        var eng = App.Engine;
        StatusText.Text = eng.Status;
        ScanProgress.Visibility = eng.Scanning ? Visibility.Visible : Visibility.Collapsed;
        ScanProgress.Value = eng.Progress;
        ScanButton.IsEnabled = !eng.Scanning;
        if (eng.Adapter is { } a)
            AdapterText.Text = $"{a.Address} · {a.Subnet} · gw {a.Gateway}";
    }

    // ---------- data refresh ----------
    private string? ApName(string? host)
    {
        if (host is null) return null;
        var r = App.Engine.Db.LoadRouters().FirstOrDefault(x => x.Host == host);
        if (!string.IsNullOrWhiteSpace(r?.DisplayName)) return r.DisplayName;
        var dev = App.Engine.Inventory.Snapshot().FirstOrDefault(d => d.Ip == host);
        if (dev is not null && (dev.ManualName ?? dev.ImportedName) is { } n) return n;
        var identity = App.Engine.RouterResults.GetValueOrDefault(host)?.Identity;
        return identity is null ? host : $"{identity} ({host})";
    }

    private void Refresh()
    {
        _dirty = false;
        var eng = App.Engine;
        var now = DateTime.UtcNow;
        var devices = eng.Inventory.Snapshot();
        var outages = eng.Db.Outages(now.AddDays(-7));
        var outCount = outages.GroupBy(o => o.Mac).ToDictionary(g => g.Key, g => g.Count());
        var lastEnd = outages.Where(o => o.EndUtc is not null).GroupBy(o => o.Mac)
            .ToDictionary(g => g.Key, g => g.Max(o => o.EndUtc!.Value));

        // cache AP names for this refresh
        var apCache = new Dictionary<string, string?>();
        string? Ap(string? h) => h is null ? null : apCache.TryGetValue(h, out var v) ? v : apCache[h] = ApName(h);

        var present = new HashSet<string>();
        foreach (var d in devices)
        {
            present.Add(d.Mac);
            if (!_byMac.TryGetValue(d.Mac, out var row))
            {
                row = new DeviceRow { Mac = d.Mac };
                _byMac[d.Mac] = row;
                _rows.Add(row);
            }
            DateTime? le = lastEnd.TryGetValue(d.Mac, out var x) ? x : null;
            row.Fill(d, Ap, outCount.GetValueOrDefault(d.Mac), le, now);
        }
        foreach (var gone in _byMac.Keys.Where(k => !present.Contains(k)).ToList())
        {
            _rows.Remove(_byMac[gone]);
            _byMac.Remove(gone);
        }
        _view.Refresh();
        CountText.Text = $"{_view.Cast<object>().Count()} / {_rows.Count}";

        // dashboard
        StatOnline.Text = devices.Count(d => d.Online).ToString();
        StatTotal.Text = devices.Count.ToString();
        var today = DateTime.Today.ToUniversalTime();
        StatNew.Text = devices.Count(d => !d.InBaseline && d.FirstSeen >= today).ToString();
        StatGone.Text = devices.Count(d => !d.Online).ToString();
        StatWifi.Text = devices.Count(d => d.ApSource is ApSource.MikroTik or ApSource.Asus).ToString();

        var warnings = Warnings.Build(eng, devices, Ap);
        WarningsList.ItemsSource = warnings;
        NoWarningsText.Visibility = warnings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        RoutersList.ItemsSource = eng.Db.LoadRouters().Select(r => new RouterRow(
            r.DisplayName ?? Ap(r.Host) ?? r.Host, r.Host, r.Kind.ToString(),
            r.Kind == RouterKind.None ? (r.Ssids ?? "") : r.LastError ?? (r.LastOk is { } ok ? "OK · " + ok.ToLocalTime().ToString("HH:mm:ss") : "…"),
            r.Kind == RouterKind.None || (r.LastError is null && r.LastOk is not null))).ToList();

        EventsList.ItemsSource = eng.Db.RecentEvents(40).Select(ev =>
            new EventRow(ev.TimeUtc.ToLocalTime().ToString("dd.MM HH:mm"), ev.Text, ev.Kind)).ToList();
        UpdateStatus();
    }

    // ---------- filtering ----------
    private bool FilterRow(object o)
    {
        if (o is not DeviceRow r) return false;
        if (FOnline?.IsChecked == true && !r.Online) return false;
        if (FOffline?.IsChecked == true && r.Online) return false;
        if (FNew?.IsChecked == true && !r.IsNew) return false;
        if (FKey?.IsChecked == true && !r.IsKey) return false;
        var q = SearchBox?.Text?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(q) || r.SearchText.Contains(q);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (_view is null) return;
        _view.Refresh();
        CountText.Text = $"{_view.Cast<object>().Count()} / {_rows.Count}";
    }

    private void DevicesGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => OpenCard_Click(sender, e);

    private void OpenCard_Click(object sender, RoutedEventArgs e)
    {
        if (DevicesGrid.SelectedItem is DeviceRow row) OpenCard(row.Mac);
    }

    public void OpenCard(string mac)
    {
        var d = App.Engine.Inventory.Get(mac);
        if (d is null) return;
        new DeviceWindow(d) { Owner = this }.ShowDialog();
        _dirty = true;
    }

    /// <summary>ПОУКИ R3.2: one click to fix a (guessed) name; the name lives in one place — the device record.</summary>
    private void RenameDevice_Click(object sender, RoutedEventArgs e)
    {
        if (DevicesGrid.SelectedItem is DeviceRow row) RenameDevice(row.Mac);
    }

    public void RenameDevice(string mac)
    {
        var d = App.Engine.Inventory.Get(mac);
        if (d is null) return;
        var name = InputBox.Ask(this, Loc.T("MenuRename") + " · " + (d.Ip ?? d.Mac), d.ManualName ?? Inventory.DisplayName(d).TrimEnd(' ', '?'));
        if (name is null) return;
        d.ManualName = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        App.Engine.Inventory.Update(d);
        _dirty = true;
    }

    private void DonateHide_Click(object sender, RoutedEventArgs e)
    {
        App.Ui.HideDonate = true;
        App.Ui.Save();
        DonateRow.Visibility = Visibility.Collapsed;
        DonateShowBox.IsChecked = false;
    }

    // ---------- notifications (stage 5) ----------
    private void LoadNotify()
    {
        var db = App.Engine.Db;
        var c = Notifier.Load(db);
        NNew.IsChecked = Notify.IsEnabled(db, EventKind.NewDevice);
        NOff.IsChecked = Notify.IsEnabled(db, EventKind.WentOffline);
        NAp.IsChecked = Notify.IsEnabled(db, EventKind.ApChanged);
        NWeak.IsChecked = Notify.IsEnabled(db, EventKind.WeakSignal);
        NInfo.IsChecked = Notify.IsEnabled(db, EventKind.Info);
        NOffMin.Text = c.OfflineMinutes.ToString();
        NBadMin.Text = c.BadSignalMinutes.ToString();
        NTgToken.Password = "";
        NTgToken.ToolTip = Notifier.HasSecret(db, Notifier.TelegramTokenKey) ? Loc.T("RouterPassKeep") : Loc.T("NotifyTgTokenTip");
        NTgChat.Text = c.TelegramChatId ?? "";
        NSmtpHost.Text = c.SmtpHost ?? "";
        NSmtpPort.Text = c.SmtpPort.ToString();
        NSmtpSsl.IsChecked = c.SmtpSsl;
        NSmtpUser.Text = c.SmtpUser ?? "";
        NSmtpPass.Password = "";
        NMailTo.Text = c.MailTo ?? "";
        NWebhook.Text = c.WebhookUrl ?? "";
    }

    private void NotifySave_Click(object sender, RoutedEventArgs e)
    {
        var db = App.Engine.Db;
        Notify.SetEnabled(db, EventKind.NewDevice, NNew.IsChecked == true);
        Notify.SetEnabled(db, EventKind.WentOffline, NOff.IsChecked == true);
        Notify.SetEnabled(db, EventKind.ApChanged, NAp.IsChecked == true);
        Notify.SetEnabled(db, EventKind.WeakSignal, NWeak.IsChecked == true);
        Notify.SetEnabled(db, EventKind.Info, NInfo.IsChecked == true);
        var c = Notifier.Load(db);
        c.OfflineMinutes = int.TryParse(NOffMin.Text, out var o) && o >= 0 ? o : 12;
        c.BadSignalMinutes = int.TryParse(NBadMin.Text, out var b) && b >= 0 ? b : 15;
        c.TelegramChatId = NTgChat.Text;
        c.SmtpHost = NSmtpHost.Text;
        c.SmtpPort = int.TryParse(NSmtpPort.Text, out var p) ? p : 587;
        c.SmtpSsl = NSmtpSsl.IsChecked == true;
        c.SmtpUser = NSmtpUser.Text;
        c.MailFrom = NSmtpUser.Text.Contains('@') ? NSmtpUser.Text : null;
        c.MailTo = NMailTo.Text;
        c.WebhookUrl = NWebhook.Text;
        Notifier.Save(db, c);
        if (NTgToken.Password.Length > 0) Notifier.SetSecret(db, Notifier.TelegramTokenKey, NTgToken.Password);
        if (NSmtpPass.Password.Length > 0) Notifier.SetSecret(db, Notifier.SmtpPassKey, NSmtpPass.Password);
        LoadNotify();
        NResult.Text = Loc.T("Saved");
    }

    private async void NotifyTest_Click(object sender, RoutedEventArgs e)
    {
        NotifySave_Click(sender, e);
        if (!Notifier.AnyChannel(App.Engine.Db)) { NResult.Text = Loc.T("NotifyNoChannel"); return; }
        NResult.Text = "…";
        var errors = await Notifier.SendAsync(App.Engine.Db, new Alert(EventKind.Info, null, Loc.T("AppTitle"), Loc.T("NotifyTestText")), CancellationToken.None);
        NResult.Text = errors.Count == 0 ? Loc.T("NotifyTestOk") : string.Join("\n", errors);
    }

    // ---------- discovered infrastructure (automatic modules) ----------
    private void LoadFoundInfra()
    {
        var eng = App.Engine;
        var routers = eng.Db.LoadRouters();
        SnmpBox.Text = eng.SnmpCommunity;
        FoundInfraList.ItemsSource = eng.Inventory.Snapshot()
            .Where(d => Core.Discovery.RoleDetector.IsInfrastructure(d.Role) || d.Role == DeviceRole.Hypervisor)
            .OrderBy(d => d.Role).ThenBy(d => d.Ip is null ? long.MaxValue : DeviceRow.IpKey(d.Ip))
            .Select(d =>
            {
                var rc = routers.FirstOrDefault(r => r.Host == d.Ip);
                var module = d.AdapterHint switch { "mikrotik" => "MikroTik", "asus" => "Asus", "snmp" => "SNMP", _ => "—" };
                var state = rc is not null
                    ? (rc.LastError is { } err ? "⚠ " + err : rc.LastOk is not null ? Loc.T("InfraReading") : "…")
                    : d.AdapterHint == "snmp" ? Loc.T("InfraSnmpAuto")
                    : d.AdapterHint is not null ? Loc.T("InfraNeedLogin")
                    : Loc.T("InfraNoModule");
                return new ListItem<Device>(d, $"{Inventory.DisplayName(d)} · {d.Ip} · {RoleText(d.Role)} · {Loc.T("InfraModule")}: {module} · {state}");
            }).ToList();
    }

    public static string RoleText(DeviceRole r) => r switch
    {
        DeviceRole.Gateway => Loc.T("RoleGateway"),
        DeviceRole.Router => Loc.T("RoleRouter"),
        DeviceRole.Switch => Loc.T("RoleSwitch"),
        DeviceRole.AccessPoint => Loc.T("RoleAp"),
        DeviceRole.Hypervisor => Loc.T("RoleHypervisor"),
        _ => "",
    };

    private void FoundInfraLogin_Click(object sender, RoutedEventArgs e)
    {
        if (FoundInfraList.SelectedItem is not ListItem<Device> it || it.Value.Ip is null) return;
        var d = it.Value;
        var rc = App.Engine.Db.LoadRouters().FirstOrDefault(r => r.Host == d.Ip)
                 ?? new RouterConfig { Host = d.Ip, Kind = RouterWindow.KindForHint(d.AdapterHint), DisplayName = d.ManualName ?? d.SelfName };
        if (new RouterWindow(rc) { Owner = this }.ShowDialog() == true) { LoadRouters(); LoadFoundInfra(); _ = App.Engine.ScanNowAsync(); }
    }

    private async void FoundInfraRescan_Click(object sender, RoutedEventArgs e)
    {
        await App.Engine.DiscoverAsync(CancellationToken.None);
        LoadFoundInfra();
    }

    private void SnmpSave_Click(object sender, RoutedEventArgs e)
    {
        App.Engine.SnmpCommunity = SnmpBox.Text.Trim();
        SavedText.Text = Loc.T("Saved");
    }

    // ---------- Home Assistant names ----------
    private void LoadHa()
    {
        HaUrlBox.Text = App.Engine.HaUrl ?? "";
        HaTokenBox.Password = "";
        HaTokenState.Text = App.Engine.HasHaToken ? Loc.T("RouterPassKeep") : "";
        HaResult.Text = App.Engine.IntegrationError ?? "";
    }

    private async void HaTest_Click(object sender, RoutedEventArgs e)
    {
        HaResult.Text = "…";
        try
        {
            var token = HaTokenBox.Password.Length > 0 ? HaTokenBox.Password : null; // null → the saved (DPAPI) token
            if (token is null && !App.Engine.HasHaToken) { HaResult.Text = Loc.T("HaNeedToken"); return; }
            var n = await App.Engine.ReadIntegrationNamesAsync(CancellationToken.None, HaUrlBox.Text.Trim(), token);
            HaResult.Text = string.Format(Loc.T("HaOk"), n);
        }
        catch (Exception ex) { HaResult.Text = ex.Message; }
    }

    private void HaSave_Click(object sender, RoutedEventArgs e)
    {
        App.Engine.HaUrl = string.IsNullOrWhiteSpace(HaUrlBox.Text) ? null : HaUrlBox.Text.Trim();
        if (HaTokenBox.Password.Length > 0) App.Engine.SetHaToken(HaTokenBox.Password);
        if (App.Engine.HaUrl is null) App.Engine.SetHaToken(null);
        LoadHa();
        HaResult.Text = Loc.T("Saved");
        _ = App.Engine.ScanNowAsync();
    }

    // ---------- settings ----------
    private void LoadSettings()
    {
        var eng = App.Engine;
        var adapters = LocalNetwork.DetectAll();
        var items = new List<string> { Loc.T("SetAdapterAuto") };
        items.AddRange(adapters.Select(a => a.Name));
        AdapterBox.ItemsSource = items;
        AdapterBox.SelectedItem = string.IsNullOrEmpty(eng.AdapterName) ? items[0] : eng.AdapterName;
        IntervalBox.Text = ((int)eng.ScanInterval.TotalSeconds).ToString();
        DnsBox.Text = eng.DnsServer ?? "";
        SubnetsBox.Text = eng.ExtraSubnets ?? "";
        NameRulesBox.Text = eng.Db.GetSetting("name_rules") ?? "";
        LanguageBox.ItemsSource = Languages.All.Select(l => l.Name).ToList();
        LanguageBox.SelectedIndex = Array.FindIndex(Languages.All, l => l.Code == Loc.Current);
        AutostartBox.IsChecked = UiSettings.Autostart;
        DonateShowBox.IsChecked = !App.Ui.HideDonate;
        AutoUpdateBox.IsChecked = App.Ui.AutoUpdate;
        UpdateText.Text = string.Format(Loc.T("UpdVersion"), typeof(App).Assembly.GetName().Version!.ToString(3));
        LoadHa();
        LoadNotify();
        LoadFoundInfra();
        LoadRouters();
        LoadRestarts();
    }

    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        var eng = App.Engine;
        eng.AdapterName = AdapterBox.SelectedIndex <= 0 ? null : AdapterBox.SelectedItem as string;
        if (int.TryParse(IntervalBox.Text, out var s) && s >= 30) eng.ScanInterval = TimeSpan.FromSeconds(s);
        eng.DnsServer = string.IsNullOrWhiteSpace(DnsBox.Text) ? null : DnsBox.Text.Trim();
        foreach (var sn in SubnetsBox.Text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            try { Subnet.Parse(sn); }
            catch (Exception ex) when (ex is FormatException or ArgumentException)
            {
                MessageBox.Show($"{sn}: {ex.Message}", Loc.T("AppTitle"));
                return;
            }
        }
        eng.ExtraSubnets = SubnetsBox.Text.Trim();
        eng.Db.SetSetting("name_rules", NameRulesBox.Text);
        NameRules.Load(NameRulesBox.Text);
        if (LanguageBox.SelectedIndex >= 0 && Languages.All[LanguageBox.SelectedIndex].Code is var lang && lang != Loc.Current)
        {
            Loc.Apply(lang);
            FitColumns();
            App.Ui.Language = lang;
            App.Ui.Save();
            App.Current.RebuildTrayMenu();
        }
        try { UiSettings.Autostart = AutostartBox.IsChecked == true; } catch { }
        App.Ui.HideDonate = DonateShowBox.IsChecked != true;
        App.Ui.AutoUpdate = AutoUpdateBox.IsChecked == true;
        App.Ui.Save();
        DonateRow.Visibility = App.Ui.HideDonate ? Visibility.Collapsed : Visibility.Visible;
        SavedText.Text = Loc.T("Saved");
        _dirty = true;
    }

    /// <summary>The check by hand; only the installed program downloads, a copy of the .exe just says that there is a newer version.</summary>
    private async void UpdateCheck_Click(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        UpdateText.Text = Loc.T("UpdChecking");
        var (result, version) = await Task.Run(() => App.Updates.CheckAsync(true, App.CanInstallUpdates));
        UpdateText.Text = string.Format(Loc.T(result switch
        {
            Core.Update.UpdateResult.UpToDate => "UpdUpToDate",
            Core.Update.UpdateResult.Ready => "UpdReady",
            Core.Update.UpdateResult.Available => "UpdAvailable",
            _ => "UpdFailed",
        }), version);
        UpdateButton.IsEnabled = true;
    }

    private void LoadRouters() =>
        RoutersSettingsList.ItemsSource = App.Engine.Db.LoadRouters()
            .Select(r => new ListItem<RouterConfig>(r, $"{r.Kind} · {r.Host}{(r.DisplayName is null ? "" : " · " + r.DisplayName)}{(r.User is null ? "" : " · " + r.User)}"))
            .ToList();

    private void AddRouter_Click(object sender, RoutedEventArgs e)
    {
        if (new RouterWindow(null) { Owner = this }.ShowDialog() == true) { LoadRouters(); _ = App.Engine.ScanNowAsync(); }
    }

    private void EditRouter_Click(object sender, RoutedEventArgs e)
    {
        if (RoutersSettingsList.SelectedItem is not ListItem<RouterConfig> it) return;
        if (new RouterWindow(it.Value) { Owner = this }.ShowDialog() == true) { LoadRouters(); _ = App.Engine.ScanNowAsync(); }
    }

    private void DeleteRouter_Click(object sender, RoutedEventArgs e)
    {
        if (RoutersSettingsList.SelectedItem is not ListItem<RouterConfig> it) return;
        if (MessageBox.Show($"{Loc.T("Delete")} {it.Value.Host}?", Loc.T("AppTitle"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        App.Engine.Db.DeleteRouter(it.Value.Id);
        LoadRouters();
        _dirty = true;
    }

    private void WipePasswords_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(Loc.T("WipeConfirm"), Loc.T("AppTitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        App.Engine.Db.WipeAllSecrets();
    }

    private void LoadRestarts()
    {
        var devs = App.Engine.Inventory.Snapshot().ToDictionary(d => d.Mac);
        RestartsList.ItemsSource = App.Engine.Db.LoadRestarts().Select(r => new ListItem<ScheduledRestart>(r,
            $"{(devs.TryGetValue(r.Mac, out var d) ? Inventory.DisplayName(d) + " " + d.Ip : r.Mac)} · {r.From:HH\\:mm}–{r.To:HH\\:mm} · ≤ {r.MaxMinutes} {Loc.T("CardExpectedMin")}")).ToList();
        App.Engine.Inventory.Restarts = App.Engine.Db.LoadRestarts();
    }

    private void AddRestart_Click(object sender, RoutedEventArgs e)
    {
        var dev = App.Engine.Inventory.Snapshot().FirstOrDefault(d => d.Ip == RsIp.Text.Trim() || d.Mac == MacUtil.Normalize(RsIp.Text));
        if (dev is null) { MessageBox.Show(Tr.T("Няма устройство с този IP/MAC.", "There is no device with this IP/MAC."), Loc.T("AppTitle")); return; }
        if (!TimeOnly.TryParse(RsFrom.Text, CultureInfo.InvariantCulture, out var from) ||
            !TimeOnly.TryParse(RsTo.Text, CultureInfo.InvariantCulture, out var to) ||
            !int.TryParse(RsMax.Text, out var max)) return;
        App.Engine.Db.AddRestart(new ScheduledRestart { Mac = dev.Mac, From = from, To = to, MaxMinutes = max });
        LoadRestarts();
    }

    private void DeleteRestart_Click(object sender, RoutedEventArgs e)
    {
        if (RestartsList.SelectedItem is not ListItem<ScheduledRestart> it) return;
        App.Engine.Db.DeleteRestart(it.Value.Id);
        LoadRestarts();
    }

    private async void NewProfile_Click(object sender, RoutedEventArgs e)
    {
        var name = InputBox.Ask(this, Loc.T("NewProfile"), "");
        if (string.IsNullOrWhiteSpace(name)) return;
        var p = Profiles.Add(name.Trim());
        LoadProfiles();
        ProfileBox.SelectedItem = Profiles.All().First(x => x.Id == p.Id);
        await Task.CompletedTask;
    }

    private void ImportNames_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Excel / CSV (*.xls;*.xlsx;*.csv;*.txt)|*.xls;*.xlsx;*.csv;*.txt|All files|*.*" };
        if (dlg.ShowDialog(this) != true) return;
        List<NameCandidate> candidates;
        try
        {
            candidates = NameImport.Extract(NameImport.ReadFile(dlg.FileName));
        }
        catch (Exception ex) when (ex is IOException or ExcelDataReader.Exceptions.ExcelReaderException or NotSupportedException)
        {
            MessageBox.Show(ex.Message, Loc.T("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        if (candidates.Count == 0)
        {
            MessageBox.Show(Loc.T("ImportNothing"), Loc.T("AppTitle"));
            return;
        }
        var w = new ImportPreviewWindow(dlg.FileName, candidates) { Owner = this };
        if (w.ShowDialog() != true) return;
        MessageBox.Show(string.Format(Loc.T("ImportDone"), w.Result.Applied, w.Result.Pending), Loc.T("AppTitle"));
        _dirty = true;
    }
}

public partial class MainWindow
{
    private void ImportJson_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json|All files|*.*" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var r = Importer.ImportSetupJson(App.Engine, File.ReadAllText(dlg.FileName));
            var msg = Tr.T($"Имена: {r.Names}\nРутери: {r.Routers}\nПланирани рестарти: {r.Restarts}\nПравила за известия: {r.Alerts}\nТопология: {(r.Topology ? Tr.T("да", "yes") : Tr.T("не", "no"))}", $"Names: {r.Names}\nRouters: {r.Routers}\nPlanned restarts: {r.Restarts}\nNotification rules: {r.Alerts}\nTopology: {(r.Topology ? Tr.T("да", "yes") : Tr.T("не", "no"))}");
            if (r.Notes.Count > 0) msg += "\n\n" + string.Join("\n", r.Notes);
            MessageBox.Show(msg, Loc.T("AppTitle"));
            LoadSettings();
            _dirty = true;
            _ = App.Engine.ScanNowAsync();
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or FormatException or InvalidOperationException)
        {
            MessageBox.Show(ex.Message, Loc.T("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

public sealed record ListItem<T>(T Value, string Text)
{
    public override string ToString() => Text;
}
