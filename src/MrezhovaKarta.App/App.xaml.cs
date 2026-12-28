using System.IO;
using System.Windows;
using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Storage;
using MrezhovaKarta.Core.Update;
using WinForms = System.Windows.Forms;

namespace MrezhovaKarta.App;

public partial class App : Application
{
    private const string InstanceName = "MrezhovaKarta.SingleInstance.v1";
    private Mutex? _mutex;
    private EventWaitHandle? _showSignal, _exitSignal;
    private WinForms.NotifyIcon? _tray;
    private MainWindow? _main;
    private readonly Dictionary<string, DateTime> _lastAlert = new(); // anti-spam: 1 alert / device / 30 min

    public static Engine Engine { get; private set; } = null!;
    private static bool _demo;
    public static UiSettings Ui { get; private set; } = new();
    public static Updater Updates { get; } = new(new UpdaterOptions());
    /// <summary>Only the normal per-user installation updates itself (not a copy of the .exe and not an "all users" installation, which needs admin rights).</summary>
    public static bool CanInstallUpdates { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"))
        && Microsoft.Win32.Registry.GetValue(new UpdaterOptions().UninstallKey.Replace("HKCU", "HKEY_CURRENT_USER"), "UninstallString", null) is not null;
    private bool _exiting;
    private DateTime? _hiddenSince = DateTime.UtcNow;
    public static new App Current => (App)Application.Current;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--self-check", var expected]) { Environment.Exit(ProbeSelf(expected)); return; }

        // --data-dir <folder>: a separate, clean data folder (test with an empty configuration, a second site…)
        var di = Array.IndexOf(e.Args, "--data-dir");
        var dataDir = di >= 0 && di + 1 < e.Args.Length ? e.Args[di + 1] : null;
        _demo = e.Args.Contains("--demo"); // a made-up network for screenshots — never touches the real data
        if (_demo && dataDir is null) dataDir = Path.Combine(Path.GetTempPath(), "MrezhovaKarta-demo");
        if (dataDir is not null) AppPaths.OverrideRoot = Path.GetFullPath(dataDir);

        // Started while an update is being installed: close at once, the update script opens the program again.
        var updates = dataDir is null && CanInstallUpdates;
        if (updates && Updates.InstallingNow()) { Environment.Exit(0); return; }

        var inst = InstanceName + (dataDir is null ? "" : "." + new string(AppPaths.Root.Where(char.IsLetterOrDigit).TakeLast(60).ToArray()));
        // --exit: ask the running program to close (the installer and the uninstaller use it) and never start.
        if (e.Args.Contains("--exit"))
        {
            try { EventWaitHandle.OpenExisting(inst + ".exit").Set(); } catch { }
            Environment.Exit(0);
            return;
        }
        _mutex = new Mutex(true, inst, out var first);
        if (!first)
        {
            // Already running → ask the other instance to show its window.
            try { EventWaitHandle.OpenExisting(inst + ".show").Set(); } catch { }
            Shutdown();
            return;
        }
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, inst + ".show");
        _exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, inst + ".exit");
        new Thread(() =>
        {
            while (WaitHandle.WaitAny([_showSignal, _exitSignal]) == 0) Dispatcher.Invoke(ShowMain);
            Dispatcher.Invoke(() => ExitApp(install: false));
        }) { IsBackground = true }.Start();

        DispatcherUnhandledException += (_, ex) =>
        {
            Log.Write("UI: " + ex.Exception);
            MessageBox.Show(ex.Exception.Message, Loc.T("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        Ui = UiSettings.Load();
        Loc.Apply(Ui.Language);

        await StartEngineAsync(Profiles.Active());
        CreateTray();

        if (!e.Args.Contains("--tray")) ShowMain();
        if (updates) _ = UpdateLoopAsync();
        var ti = Array.IndexOf(e.Args, "--tab"); // open on a given tab (0 dashboard, 1 cable map, 2 full map, 3 devices, 4 settings)
        if (ti >= 0 && ti + 1 < e.Args.Length && int.TryParse(e.Args[ti + 1], out var tab) && _main is not null) _main.Tabs.SelectedIndex = tab;
    }

    /// <summary>
    /// Quiet update: a check at the start (at most once in 20 hours) and then once a day. The program usually stays
    /// in the tray for weeks, so a ready version is installed when the window has been hidden for 10 minutes.
    /// </summary>
    private async Task UpdateLoopAsync()
    {
        var next = DateTime.UtcNow;
        while (!_exiting)
        {
            try
            {
                if (Ui.AutoUpdate && DateTime.UtcNow >= next)
                {
                    next = DateTime.UtcNow + Updater.NextCheck();
                    await Task.Run(() => Updates.RunQuietAsync());
                }
                if (_main?.IsVisible == true) _hiddenSince = null; else _hiddenSince ??= DateTime.UtcNow;
                if (Ui.AutoUpdate && !_exiting && !Engine.Scanning && _hiddenSince is { } h && DateTime.UtcNow - h >= TimeSpan.FromMinutes(10)
                    && Updates.TryBeginIdleApply(DateTime.UtcNow)) { ExitApp(forUpdate: true); return; }
            }
            catch (Exception ex) { Log.Write("update: " + ex.Message); }
            await Task.Delay(TimeSpan.FromMinutes(1));
        }
    }

    /// <summary>After an update: do all parts load? Touches no settings, no database and no network.</summary>
    private static int ProbeSelf(string expected)
    {
        try
        {
            if (typeof(App).Assembly.GetName().Version is not { } v || v.ToString(3) != expected) return 2;
            foreach (var l in Languages.All) { Loc.Apply(l.Code); if (Loc.T("AppTitle") == "AppTitle") return 1; }
            foreach (var t in new[] { typeof(MainWindow), typeof(DeviceWindow), typeof(RouterWindow), typeof(Engine), typeof(MrezhovaKarta.Core.Net.Oui) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            using var c = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
            c.Open();
            return 0;
        }
        catch { return 1; }
    }

    public async Task StartEngineAsync(Profile p)
    {
        if (Engine is not null) await Engine.DisposeAsync();
        Engine = new Engine(new Db(AppPaths.DatabaseFor(p.Id))) { Demo = _demo };
        Engine.AlertRaised += a => Dispatcher.BeginInvoke(() => OnAlert(a));
        Engine.GatewayIdentified += (mac, ip) => Dispatcher.BeginInvoke(() => OnNetworkIdentified(mac, ip));
        Engine.Start();
        _main?.AttachEngine();
    }

    public async Task SwitchProfileAsync(Profile p)
    {
        Profiles.SetActive(p.Id);
        await StartEngineAsync(p);
    }

    /// <summary>Profile per network (by gateway MAC): another network → its own profile, an unknown one → a clean profile.</summary>
    private async void OnNetworkIdentified(string gatewayMac, string gatewayIp)
    {
        var vendor = MrezhovaKarta.Core.Net.Oui.Instance.Lookup(gatewayMac);
        var name = Tr.T($"Мрежа {gatewayIp}", $"Network {gatewayIp}") + (vendor is null ? "" : $" ({vendor})");
        var (p, decision) = Profiles.ForGateway(gatewayMac, name);
        if (decision is Profiles.NetworkDecision.Same or Profiles.NetworkDecision.Bound) return;
        Log.Write($"network: gateway {gatewayIp} {gatewayMac} → profile {p.Id} ({decision})");
        await StartEngineAsync(p);
        _main?.ReloadProfiles();
        _tray?.ShowBalloonTip(6000, Loc.T("AppTitle"),
            decision == Profiles.NetworkDecision.Created ? string.Format(Loc.T("NetworkNew"), p.Name) : string.Format(Loc.T("NetworkSwitched"), p.Name),
            WinForms.ToolTipIcon.Info);
    }

    private void CreateTray()
    {
        using var icoStream = GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))!.Stream;
        _tray = new WinForms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(icoStream),
            Text = Loc.T("AppTitle"),
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => ShowMain();
        _tray.BalloonTipClicked += (_, _) => ShowMain();
        RebuildTrayMenu();
    }

    public void RebuildTrayMenu()
    {
        if (_tray is null) return;
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(Loc.T("TrayOpen"), null, (_, _) => ShowMain());
        menu.Items.Add(Loc.T("TrayScan"), null, (_, _) => _ = Engine.ScanNowAsync());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        var donate = new WinForms.ToolStripMenuItem("❤ " + Loc.T("DonateTitle")) { ForeColor = System.Drawing.Color.FromArgb(46, 125, 50) };
        foreach (var a in UiSettings.DonateAmounts)
            donate.DropDownItems.Add(string.Format(Loc.T("DonateN"), a), null, (_, _) => UiSettings.Open(UiSettings.DonateLink(a)));
        donate.DropDownItems.Add(Loc.T("DonateOther"), null, (_, _) => UiSettings.Open(UiSettings.DonateUrl));
        menu.Items.Add(donate);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(Loc.T("TrayExit"), null, (_, _) => ExitApp());
        _tray.ContextMenuStrip = menu;
        _tray.Text = Loc.T("AppTitle");
    }

    public void ShowMain()
    {
        _main ??= new MainWindow();
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
    }

    public void MainHidden()
    {
        if (Ui.TrayHintShown || _tray is null) return;
        _tray.ShowBalloonTip(4000, Loc.T("AppTitle"), Loc.T("TrayStillRunning"), WinForms.ToolTipIcon.Info);
        Ui.TrayHintShown = true;
        Ui.Save();
    }

    private void OnAlert(Alert a)
    {
        if (!Notify.IsEnabled(Engine.Db, a.Kind)) return;
        var key = (a.Mac ?? "") + ":" + a.Kind;
        var now = DateTime.UtcNow;
        if (_lastAlert.TryGetValue(key, out var last) && now - last < TimeSpan.FromMinutes(30)) return;

        if (a.Kind == EventKind.WentOffline && a.Mac is not null)
        {
            // Only alert if the key device is still gone after N minutes.
            var delay = Notify.OfflineDelay(Engine.Db);
            _ = Task.Delay(delay).ContinueWith(_ => Dispatcher.BeginInvoke(() =>
            {
                var d = Engine.Inventory.Get(a.Mac);
                if (d is null || d.Online) return;
                Show(key, a with { Text = a.Text + Tr.T($" · > {delay.TotalMinutes:0} мин", $" · > {delay.TotalMinutes:0} min") });
            }));
            return;
        }
        Show(key, a);
    }

    private void Show(string key, Alert a)
    {
        _lastAlert[key] = DateTime.UtcNow;
        _tray?.ShowBalloonTip(8000, a.Title, a.Text,
            a.Kind is EventKind.WentOffline or EventKind.Error or EventKind.WeakSignal ? WinForms.ToolTipIcon.Warning : WinForms.ToolTipIcon.Info);
        // the same alert to Telegram / e-mail / Home Assistant webhook, if configured (spec section 8)
        var db = Engine.Db;
        if (!Notifier.AnyChannel(db)) return;
        _ = Task.Run(async () =>
        {
            var errors = await Notifier.SendAsync(db, a, CancellationToken.None);
            foreach (var e in errors) Log.Write("notify: " + e);
        });
    }

    /// <param name="install">false: only close, a ready update waits (closed by the installer or the uninstaller).</param>
    public async void ExitApp(bool forUpdate = false, bool install = true)
    {
        if (_exiting) return;
        _exiting = true;
        if (_tray is not null) { _tray.Visible = false; _tray.Dispose(); }
        if (Engine is not null) await Engine.DisposeAsync();
        _mutex?.ReleaseMutex();
        if (install && CanInstallUpdates && AppPaths.OverrideRoot is null && (forUpdate || Ui.AutoUpdate || Updates.AskedByHand)) Updates.ApplyOnExit(forUpdate)?.Dispose();
        Shutdown();
    }
}

/// <summary>Notification rules (spec section 8); stored per profile.</summary>
public static class Notify
{
    public static bool IsEnabled(Db db, EventKind k) => db.GetSetting("notify_" + (int)k) != "0";
    public static void SetEnabled(Db db, EventKind k, bool on) => db.SetSetting("notify_" + (int)k, on ? "1" : "0");

    /// <summary>ПОУКИ R2.4: a device may need 4–11 minutes to come back (default 12).</summary>
    public static TimeSpan OfflineDelay(Db db) => TimeSpan.FromMinutes(Notifier.Load(db).OfflineMinutes);
}
