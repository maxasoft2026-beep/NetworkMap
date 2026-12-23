using MrezhovaKarta.Core;
using System.Text;
using System.Windows;
using System.Windows.Media;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Security;

namespace MrezhovaKarta.App;

public partial class RouterWindow : Window
{
    private readonly RouterConfig _rc;
    private static readonly RouterKind[] Kinds = [RouterKind.MikroTik, RouterKind.Asus, RouterKind.Snmp, RouterKind.None];

    /// <summary>Kind from the module that discovery picked automatically for this device.</summary>
    public static RouterKind KindForHint(string? hint) => hint switch
    {
        "mikrotik" => RouterKind.MikroTik,
        "asus" => RouterKind.Asus,
        "snmp" => RouterKind.Snmp,
        _ => RouterKind.None,
    };

    public RouterWindow(RouterConfig? existing)
    {
        InitializeComponent();
        _rc = existing ?? new RouterConfig { Kind = RouterKind.MikroTik, Host = "" };
        KindBox.ItemsSource = new[] { "MikroTik (RouterOS API)", "Asus (HTTP)", Loc.T("RouterKindSnmp"), Loc.T("RouterKindNone") };
        KindBox.SelectedIndex = Array.IndexOf(Kinds, _rc.Kind);
        HostBox.Text = _rc.Host;
        PortBox.Text = _rc.Port.ToString();
        NameBox.Text = _rc.DisplayName ?? "";
        TlsBox.IsChecked = _rc.UseHttps;
        UserBox.Text = _rc.User ?? "";
        SsidsBox.Text = _rc.Ssids ?? "";
        if (_rc.Id != 0 && App.Engine.Db.GetRouterSecret(_rc.Id) is not null) KeepRun.Text = " — " + Loc.T("RouterPassKeep");
    }

    private RouterKind Kind => Kinds[Math.Max(0, KindBox.SelectedIndex)];

    private void Kind_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        HelpText.Text = Loc.T(Kind switch
        {
            RouterKind.MikroTik => "RouterHelpMikroTik",
            RouterKind.Asus => "RouterHelpAsus",
            RouterKind.Snmp => "RouterHelpSnmp",
            _ => "RouterHelpNone",
        });
        CredPanel.Visibility = Kind == RouterKind.None ? Visibility.Collapsed : Visibility.Visible;
        PassBox.IsEnabled = Kind != RouterKind.Snmp; // SNMP: the community goes in the user field
        SsidPanel.Visibility = Kind == RouterKind.None ? Visibility.Visible : Visibility.Collapsed;
        TestButton.Visibility = CredPanel.Visibility;
    }

    private bool Collect()
    {
        if (string.IsNullOrWhiteSpace(HostBox.Text)) { HostBox.Focus(); return false; }
        _rc.Kind = Kind;
        _rc.Host = HostBox.Text.Trim();
        _rc.Port = int.TryParse(PortBox.Text, out var p) ? p : 0;
        _rc.DisplayName = string.IsNullOrWhiteSpace(NameBox.Text) ? null : NameBox.Text.Trim();
        _rc.UseHttps = TlsBox.IsChecked == true;
        _rc.User = string.IsNullOrWhiteSpace(UserBox.Text) ? null : UserBox.Text.Trim();
        _rc.Ssids = string.IsNullOrWhiteSpace(SsidsBox.Text) ? null : SsidsBox.Text.Trim();
        return true;
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (!Collect()) return;
        TestButton.IsEnabled = false;
        TestResult.Foreground = Brushes.Black;
        TestResult.Text = "…";
        try
        {
            var pass = PassBox.Password.Length > 0 ? PassBox.Password : null;
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var res = await App.Engine.ReadRouterAsync(_rc, cts.Token, pass);
            var sb = new StringBuilder();
            if (!res.Ok)
            {
                TestResult.Foreground = (Brush)FindResource("Bad");
                sb.AppendLine(res.Error);
            }
            else
            {
                TestResult.Foreground = (Brush)FindResource("Ok");
                sb.AppendLine($"OK{(res.Identity is null ? "" : " · " + res.Identity)}{(res.Version is null ? "" : " · " + res.Version)}");
                sb.AppendLine(Tr.T($"Wi-Fi клиенти: {res.Clients.Count}", $"Wi-Fi clients: {res.Clients.Count}"));
                if (res.InterfaceSsids.Count > 0)
                    sb.AppendLine("SSID: " + string.Join(", ", res.InterfaceSsids.Select(kv => $"{kv.Key}={kv.Value}")));
                if (res.AccessList.Count > 0) sb.AppendLine(Tr.T($"Access-list записи: {res.AccessList.Count}", $"Access-list entries: {res.AccessList.Count}"));
                if (res.BridgeHosts.Count > 0) sb.AppendLine(Tr.T($"Bridge host (MAC→порт): {res.BridgeHosts.Count}", $"Bridge host (MAC→port): {res.BridgeHosts.Count}"));
                if (res.Neighbors.Count > 0) sb.AppendLine(Tr.T($"Съседи (MNDP/LLDP/CDP): {res.Neighbors.Count}", $"Neighbors (MNDP/LLDP/CDP): {res.Neighbors.Count}"));
            }
            foreach (var w in res.Warnings) sb.AppendLine("⚠ " + w);
            TestResult.Text = sb.ToString().TrimEnd();
        }
        finally
        {
            TestButton.IsEnabled = true;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!Collect()) return;
        _rc.LastError = null;
        var db = App.Engine.Db;
        db.SaveRouter(_rc);
        if (PassBox.Password.Length > 0) db.SetRouterSecret(_rc.Id, Secrets.Protect(PassBox.Password));
        PassBox.Clear();
        DialogResult = true;
    }
}
