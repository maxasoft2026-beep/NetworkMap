using System.Collections.Concurrent;
using System.Net;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Net;
using MrezhovaKarta.Core.Routers;

namespace MrezhovaKarta.Core.Discovery;

/// <summary>Everything learned about one address in one discovery round.</summary>
public sealed class Facts
{
    public bool IsGateway { get; set; }
    public MdnsInfo? Mdns { get; set; }
    public UpnpInfo? Upnp { get; set; }
    public MndpInfo? Mndp { get; set; }
    public PortInfo? Ports { get; set; }
    public SnmpReader.Identity? Snmp { get; set; }
}

public sealed record Classification(DeviceRole Role, string? Why, string? AdapterHint, string? Model, string? SelfName, string? SelfSource, string Services);

/// <summary>Role, reader module and names from behavior and protocols only (никакви списъци с адреси).</summary>
public static class RoleDetector
{
    /// <summary>Words in a router/AP web page title, realm or server header → it is network equipment.</summary>
    private static readonly string[] RouterWebBrands =
    [
        "ASUS", "TP-Link", "TP-LINK", "NETGEAR", "Netgear", "ZyXEL", "Zyxel", "Ubiquiti", "UniFi", "AirOS", "Huawei", "ZTE", "FRITZ!Box",
        "Keenetic", "RouterOS", "MikroTik", "Linksys", "D-Link", "Tenda", "Mercusys", "OpenWrt", "LuCI", "DD-WRT", "Xiaomi Router", "Mi Router",
        "Sagemcom", "Technicolor", "Speedport", "DrayTek", "Omada", "EnGenius", "Ruckus", "Aruba", "Cisco", "Synology Router", "Archer",
        "Deco", "Wireless Router", "Access Point",
    ];

    /// <summary>Makers whose devices with a web page are almost always routers/APs/switches (MAC OUI vendor text).</summary>
    private static readonly string[] NetworkVendors =
    [
        "ASUSTek", "TP-LINK", "TP-Link", "NETGEAR", "Ubiquiti", "Routerboard", "MikroTik", "Cisco", "Aruba", "Zyxel", "ZyXEL", "D-Link",
        "AVM", "Tenda", "Linksys", "Belkin", "Ruckus", "EnGenius", "Cambium", "Meraki", "Juniper", "Netgear", "Edimax", "DrayTek",
    ];

    public static Classification Classify(Device d, Facts f)
    {
        var why = new List<string>();
        var services = new List<string>();
        DeviceRole role = DeviceRole.Unknown;
        string? adapter = null, model = null, selfName = null, selfSrc = null;

        void Role(DeviceRole r, string reason)
        {
            why.Add(reason);
            if (Rank(r) > Rank(role)) role = r;
        }

        if (f.IsGateway) Role(DeviceRole.Gateway, Tr.T("шлюз по подразбиране на мрежовия адаптер", "default gateway of the network adapter"));

        if (f.Ports is { } p)
        {
            services.AddRange(p.Open.Order().Select(x => "tcp/" + x));
            if (p.Open.Contains(8728) || p.Open.Contains(8729)) { adapter = "mikrotik"; Role(DeviceRole.Router, Tr.T("отворен RouterOS API (порт 8728/8729)", "open RouterOS API (port 8728/8729)")); }
            if (p.Open.Contains(8291)) { adapter ??= "mikrotik"; Role(DeviceRole.Router, Tr.T("отворен Winbox (порт 8291)", "open Winbox (port 8291)")); }
            if (p.Open.Contains(8006)) { Role(DeviceRole.Hypervisor, Tr.T("Proxmox VE (порт 8006)", "Proxmox VE (port 8006)")); model ??= "Proxmox VE"; }
            if (p.Open.Contains(902) && (p.HttpTitle?.Contains("ESX", StringComparison.OrdinalIgnoreCase) ?? false))
            { Role(DeviceRole.Hypervisor, "VMware ESXi"); model ??= "VMware ESXi"; }
            var web = string.Join(" ", new[] { p.HttpTitle, p.HttpRealm, p.HttpServer }.Where(x => x is not null));
            var brand = RouterWebBrands.FirstOrDefault(b => web.Contains(b, StringComparison.OrdinalIgnoreCase));
            if (brand is not null)
            {
                Role(DeviceRole.Router, Tr.T($"уеб страница на мрежово устройство: „{Short(p.HttpTitle ?? p.HttpRealm ?? p.HttpServer)}“", $"web page of a network device: \"{Short(p.HttpTitle ?? p.HttpRealm ?? p.HttpServer)}\""));
                if (web.Contains("ASUS", StringComparison.OrdinalIgnoreCase) || (d.Vendor?.Contains("ASUSTek", StringComparison.OrdinalIgnoreCase) ?? false))
                    adapter ??= "asus";
                if (web.Contains("RouterOS", StringComparison.OrdinalIgnoreCase)) adapter ??= "mikrotik";
            }
            model ??= Short(p.HttpTitle);
        }

        if (f.Mndp is { } m)
        {
            services.Add("mndp");
            adapter ??= "mikrotik";
            Role(DeviceRole.Router, Tr.T($"обявява се по MNDP{(m.Board is null ? "" : $" ({m.Board})")}", $"announces itself by MNDP{(m.Board is null ? "" : $" ({m.Board})")}"));
            selfName ??= m.Identity; selfSrc ??= m.Identity is null ? null : "MNDP";
            model = string.Join(" ", new[] { m.Platform, m.Board, m.Version is null ? null : "v" + m.Version }.Where(x => x is not null));
        }

        if (f.Snmp is { } s)
        {
            services.Add("snmp");
            adapter ??= "snmp";
            var descr = s.Descr ?? "";
            if (Has(descr, "switch")) Role(DeviceRole.Switch, "SNMP: " + Short(descr));
            else if (Has(descr, "access point") || Has(descr, "wireless")) Role(DeviceRole.AccessPoint, "SNMP: " + Short(descr));
            else if (Has(descr, "router") || Has(descr, "RouterOS")) Role(DeviceRole.Router, "SNMP: " + Short(descr));
            else why.Add(Tr.T("отговаря на SNMP", "answers SNMP"));
            selfName ??= s.Name; selfSrc ??= s.Name is null ? null : "SNMP";
            model = Short(descr) ?? model;
        }

        if (f.Upnp is { } u)
        {
            services.AddRange(u.DeviceTypes.Select(t => "upnp/" + t));
            if (u.DeviceTypes.Any(t => t.StartsWith("InternetGatewayDevice", StringComparison.OrdinalIgnoreCase) || t.StartsWith("WANDevice", StringComparison.OrdinalIgnoreCase)))
                Role(DeviceRole.Router, Tr.T("UPnP: интернет шлюз (InternetGatewayDevice)", "UPnP: internet gateway (InternetGatewayDevice)"));
            if (u.DeviceTypes.Any(t => t.StartsWith("WLANAccessPoint", StringComparison.OrdinalIgnoreCase)))
                Role(DeviceRole.AccessPoint, Tr.T("UPnP: точка за достъп (WLANAccessPointDevice)", "UPnP: access point (WLANAccessPointDevice)"));
            selfName ??= u.FriendlyName; selfSrc ??= u.FriendlyName is null ? null : "UPnP";
            var um = string.Join(" ", new[] { u.Manufacturer, u.Model }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (um.Length > 0) model = um;
        }

        if (f.Mdns is { } md) services.AddRange(md.Services.Select(x => "mdns/" + x));

        // Weak hint (marked as a guess): a maker of network equipment + its own web page, nothing stronger found.
        if (role == DeviceRole.Unknown && f.Ports is { } wp && (wp.Open.Contains(80) || wp.Open.Contains(443))
            && NetworkVendors.FirstOrDefault(v => d.Vendor?.Contains(v, StringComparison.OrdinalIgnoreCase) ?? false) is { } nv)
        {
            Role(DeviceRole.AccessPoint, Tr.T($"вероятно: производител на мрежово оборудване ({nv}) с уеб страница", $"probably: network equipment vendor ({nv}) with a web page"));
            if (nv.StartsWith("ASUS", StringComparison.OrdinalIgnoreCase)) adapter ??= "asus";
        }

        return new Classification(role, why.Count == 0 ? null : string.Join("; ", why.Distinct()), adapter, model, selfName, selfSrc,
            string.Join(",", services.Distinct()));
    }

    private static int Rank(DeviceRole r) => r switch
    {
        DeviceRole.Gateway => 5,
        DeviceRole.Router => 4,
        DeviceRole.AccessPoint => 3,
        DeviceRole.Switch => 3,
        DeviceRole.Hypervisor => 1,
        _ => 0,
    };

    private static bool Has(string s, string w) => s.Contains(w, StringComparison.OrdinalIgnoreCase);

    private static string? Short(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return s.Length > 70 ? s[..70] + "…" : s;
    }

    public static bool IsInfrastructure(DeviceRole r) => r is DeviceRole.Gateway or DeviceRole.Router or DeviceRole.Switch or DeviceRole.AccessPoint;
}

/// <summary>One discovery round on all scanned adapters: mDNS, SSDP/UPnP, MNDP, management ports + web title, SNMP.</summary>
public static class DiscoveryRunner
{
    public static async Task<Dictionary<IPAddress, Facts>> RunAsync(IReadOnlyList<AdapterInfo> adapters, IReadOnlyCollection<IPAddress> online,
        string? snmpCommunity, CancellationToken ct)
    {
        var locals = adapters.Select(a => a.Address).ToList();
        var mdnsT = Safe(() => Mdns.QueryAsync(locals, online, ct), new Dictionary<IPAddress, MdnsInfo>());
        var ssdpT = Safe(() => Ssdp.SearchAsync(locals, ct), new Dictionary<IPAddress, UpnpInfo>());
        var mndpT = Safe(() => Mndp.DiscoverAsync(adapters.Select(a => (a.Address, Broadcast(a.Subnet))), ct), new List<MndpInfo>());
        var portT = Safe(() => PortProbe.ProbeAsync(online, ct), new Dictionary<IPAddress, PortInfo>());
        var snmp = new ConcurrentDictionary<IPAddress, SnmpReader.Identity>();
        var snmpT = string.IsNullOrWhiteSpace(snmpCommunity) ? Task.CompletedTask
            : Parallel.ForEachAsync(online, new ParallelOptions { MaxDegreeOfParallelism = 32, CancellationToken = ct }, async (ip, t) =>
            {
                try { if (await SnmpReader.IdentifyAsync(ip, snmpCommunity!, t) is { } id) snmp[ip] = id; }
                catch (Exception e) when (e is System.Net.Sockets.SocketException or InvalidOperationException) { }
            });
        await Task.WhenAll(mdnsT, ssdpT, mndpT, portT, snmpT);

        var facts = new Dictionary<IPAddress, Facts>();
        Facts F(IPAddress ip) => facts.TryGetValue(ip, out var f) ? f : facts[ip] = new Facts();
        foreach (var (ip, v) in mdnsT.Result) F(ip).Mdns = v;
        foreach (var (ip, v) in ssdpT.Result) F(ip).Upnp = v;
        foreach (var v in mndpT.Result) if (v.Ip is not null) F(v.Ip).Mndp = v;
        foreach (var (ip, v) in portT.Result) F(ip).Ports = v;
        foreach (var (ip, v) in snmp) F(ip).Snmp = v;
        foreach (var a in adapters)
            if (a.Gateway is { } gw) F(gw).IsGateway = true;
        return facts;
    }

    public static IPAddress Broadcast(Subnet s) =>
        Subnet.FromUInt(Subnet.ToUInt(s.Network) | (s.PrefixLength >= 32 ? 0 : uint.MaxValue >> s.PrefixLength));

    private static async Task<T> Safe<T>(Func<Task<T>> f, T fallback)
    {
        try { return await f(); }
        catch (Exception e) when (e is not OperationCanceledException) { Log.Write("discovery: " + e.Message); return fallback; }
    }
}
