using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Net;
using MrezhovaKarta.Core.Routers;
using MrezhovaKarta.Core.Security;
using MrezhovaKarta.Core.Storage;
using Topology_ = MrezhovaKarta.Core.Topology;
using Demo_ = MrezhovaKarta.Core.Demo;

namespace MrezhovaKarta.Core;

/// <summary>Background worker for one profile: sweeps, reads routers, resolves names, pings key devices.</summary>
public sealed class Engine : IAsyncDisposable
{
    public Db Db { get; }
    public Inventory Inventory { get; }
    /// <summary>Primary adapter (the one with the default gateway) — its gateway is the root of the tree.</summary>
    public AdapterInfo? Adapter { get; private set; }
    /// <summary>All active real adapters that are scanned (ПОУКИ/универсалност: not only one).</summary>
    public IReadOnlyList<AdapterInfo> Adapters { get; private set; } = [];
    /// <summary>MAC of the primary gateway, once seen — identifies the network (profile per network).</summary>
    public string? GatewayMac { get; private set; }
    /// <summary>Raised when the gateway's MAC is known (first time or changed) → the app picks the profile of this network.</summary>
    public event Action<string, string>? GatewayIdentified;
    public DateTime? LastSweepUtc { get; private set; }
    public bool Scanning { get; private set; }
    public double Progress { get; private set; }
    public string Status { get; private set; } = "";

    /// <summary>Latest successful read per router host (for the tree, access-list display, warnings).</summary>
    public ConcurrentDictionary<string, RouterReadResult> RouterResults { get; } = new();

    public event Action<Alert>? AlertRaised;
    public event Action? StatusChanged;

    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _scanGate = new(1, 1);
    private Task? _loop, _pingLoop;
    private int _cycle;

    public Engine(Db db)
    {
        Db = db;
        Inventory = new Inventory(db);
        Inventory.AlertRaised += a => AlertRaised?.Invoke(a);
        Inventory.Restarts = db.LoadRestarts();
        NameRules.Load(db.GetSetting("name_rules"));
        // a topology imported before v0.2 (spec section 10 JSON) becomes manual links once
        if (db.GetSetting("topology_json") is { } tj && db.GetSetting("topo_json_done") != "1")
        {
            try { if (System.Text.Json.Nodes.JsonNode.Parse(tj) is System.Text.Json.Nodes.JsonArray a) db.ImportTopology(a); }
            catch (System.Text.Json.JsonException) { }
            db.SetSetting("topo_json_done", "1");
        }
    }

    // ---------- the tree (stage 4, spec section 11) ----------
    public Topology.TopoResult? Topology { get; private set; }
    public event Action? TopologyChanged;
    private readonly Lock _topoLock = new();

    /// <summary>Rebuilds the tree from what is known now (after every round and after any manual change).</summary>
    public void RebuildTopology()
    {
        lock (_topoLock)
        {
            var routers = Db.LoadRouters();
            var t = Topology_.TopologyBuilder.Build(new Topology_.TopologyInput
            {
                Devices = Inventory.Snapshot(),
                GatewayIp = Adapter?.Gateway?.ToString(),
                Routers = routers,
                Reads = RouterResults.Values.ToList(),
                Manual = Db.LoadManualEdges(),
                Virtual = Db.LoadVirtualNodes(),
                Hidden = Db.LoadHiddenDecisions(),
                Learned = Db.LoadLearnedPorts(),
                RouterName = host => routers.FirstOrDefault(r => r.Host == host)?.DisplayName,
                NowUtc = DateTime.UtcNow,
            });
            if (t.Learned.Count > 0) Db.SaveLearnedPorts(t.Learned);
            Topology = t;
            Db.SetSetting("topo_summary", $"nodes={t.Nodes.Count};confirmed={t.Confirmed};probable={t.Probable};manual={t.Manual};proposals={t.Proposals.Count};warnings={t.Warnings.Count}");
        }
        TopologyChanged?.Invoke();
    }

    // ---------- settings ----------
    public TimeSpan ScanInterval
    {
        get => TimeSpan.FromSeconds(int.TryParse(Db.GetSetting("scan_interval_s"), out var s) && s >= 30 ? s : 120);
        set => Db.SetSetting("scan_interval_s", ((int)value.TotalSeconds).ToString());
    }

    public TimeSpan PingInterval => TimeSpan.FromSeconds(30);

    /// <summary>DNS server for reverse lookups (e.g. a local DNS/DHCP server that knows hostnames). Empty = adapter's DNS.</summary>
    public string? DnsServer
    {
        get => Db.GetSetting("dns_server");
        set => Db.SetSetting("dns_server", value);
    }

    /// <summary>Extra subnets (comma separated CIDR) in addition to the adapter's own.</summary>
    public string? ExtraSubnets
    {
        get => Db.GetSetting("extra_subnets");
        set => Db.SetSetting("extra_subnets", value);
    }

    /// <summary>Optional fixed adapter name; empty = auto.</summary>
    public string? AdapterName
    {
        get => Db.GetSetting("adapter");
        set => Db.SetSetting("adapter", value);
    }

    public List<Subnet> Subnets()
    {
        var list = new List<Subnet>();
        foreach (var a in Adapters) list.Add(a.Subnet);
        foreach (var s in (ExtraSubnets ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            try { list.Add(Subnet.Parse(s)); } catch (FormatException) { }
        }
        return list.DistinctBy(s => s.ToString()).ToList();
    }

    // ---------- lifecycle ----------
    public void Start()
    {
        _loop = Task.Run(() => MainLoop(_cts.Token));
        _pingLoop = Task.Run(() => PingLoop(_cts.Token));
    }

    public Task ScanNowAsync() => Task.Run(() => CycleAsync(_cts.Token));

    private async Task MainLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await CycleAsync(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) { SetStatus(Tr.T("Грешка: ", "Error: ") + ex.Message); Log.Write(ex.ToString()); }
            try { await Task.Delay(ScanInterval, ct); } catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>Demo mode (<c>--demo</c>): a made-up network, nothing is scanned or read (screenshots, presentations).</summary>
    public bool Demo { get; set; }
    private bool _demoDecorated;

    private void DemoCycle()
    {
        Adapters = [Demo_.DemoNetwork.Adapter];
        Adapter = Demo_.DemoNetwork.Adapter;
        var now = DateTime.UtcNow;
        Inventory.ApplySweep(Demo_.DemoNetwork.Sightings(), now);
        if (!_demoDecorated) { Demo_.DemoNetwork.Decorate(Inventory); _demoDecorated = true; }
        var reads = Demo_.DemoNetwork.Reads();
        foreach (var (_, r) in reads) RouterResults[r.Host] = r;
        WifiAssociator.Apply(Inventory, reads.Where(x => x.Kind != RouterKind.Snmp).ToList(), "10.0.0.1", now);
        var gw = Demo_.DemoNetwork.Devices[0].Mac;
        if (GatewayMac != gw) { GatewayMac = gw; GatewayIdentified?.Invoke(gw, "10.0.0.1"); }
        RebuildTopology();
        _cycle++;
        LastSweepUtc = now;
        var all = Inventory.Snapshot();
        SetStatus(Tr.T($"ДЕМО: {all.Count(d => d.Online)} онлайн от {all.Count} (измислена мрежа).", $"DEMO: {all.Count(d => d.Online)} of {all.Count} online (made-up network)."));
    }

    private async Task CycleAsync(CancellationToken ct)
    {
        if (!await _scanGate.WaitAsync(0, ct)) return; // already running
        if (Demo)
        {
            try { DemoCycle(); } finally { _scanGate.Release(); StatusChanged?.Invoke(); }
            return;
        }
        try
        {
            Scanning = true;
            Adapters = LocalNetwork.DetectScanTargets(AdapterName);
            Adapter = Adapters.FirstOrDefault(a => a.Gateway is not null) ?? Adapters.FirstOrDefault();
            if (Adapter is null) { SetStatus(Tr.T("Няма активна мрежа.", "No active network.")); return; }

            var subnets = Subnets();
            SetStatus(Tr.T($"Обхождане на {string.Join(", ", subnets)}…", $"Scanning {string.Join(", ", subnets)}…"));
            var knownIps = Inventory.Snapshot().Where(d => d.Ip is not null).Select(d => d.Ip!).ToList();
            var sightings = await Scanner.SweepAsync(subnets, Adapters, knownIps,
                new Progress<double>(p => { Progress = p; StatusChanged?.Invoke(); }), ct);
            var now = DateTime.UtcNow;
            Inventory.ApplySweep(sightings, now);

            // Which network is this? (profile per network, recognized by the gateway's MAC)
            if (Adapter.Gateway is { } gw)
            {
                var gwMac = sightings.FirstOrDefault(s => s.Ip.Equals(gw))?.Mac ?? Arp.Resolve(gw);
                if (gwMac is not null && gwMac != GatewayMac)
                {
                    GatewayMac = gwMac;
                    GatewayIdentified?.Invoke(gwMac, gw.ToString());
                }
            }

            // universal discovery: first round, every 15 rounds, and when new devices appear
            var count = Inventory.Snapshot().Count;
            if (_cycle % 15 == 0 || count > _discoveredCount) { await DiscoverAsync(ct); _discoveredCount = count; }

            SetStatus(Tr.T("Четене на рутерите…", "Reading the routers…"));
            await ReadRoutersAsync(ct);

            SetStatus(Tr.T("Имена…", "Names…"));
            await ResolveNamesAsync(full: _cycle % 15 == 0, ct);
            if (_cycle % 15 == 0 || _integrationsDirty) await ReadIntegrationNamesAsync(ct);

            RebuildTopology();
            if (_cycle % 30 == 0) { Db.PruneHistory(DateTime.UtcNow.AddDays(-7)); Db.PruneApHistory(DateTime.UtcNow.AddDays(-30)); }
            _cycle++;
            LastSweepUtc = DateTime.UtcNow;
            var all = Inventory.Snapshot();
            SetStatus(Tr.T($"Готово: {all.Count(d => d.Online)} онлайн от {all.Count}.", $"Done: {all.Count(d => d.Online)} of {all.Count} online."));
        }
        finally
        {
            Scanning = false;
            Progress = 0;
            _scanGate.Release();
            StatusChanged?.Invoke();
        }
    }

    // ---------- stage 5: time-based Wi-Fi rules ----------
    private readonly TimedRules _rules = new();
    public IReadOnlyDictionary<string, DateTime> ApsEmptySince => _rules.ApsEmptySince;

    public List<WifiInsights.ExpectedApRule> LoadExpectedAp()
    {
        try { return System.Text.Json.JsonSerializer.Deserialize<List<WifiInsights.ExpectedApRule>>(Db.GetSetting("expected_ap") ?? "[]") ?? []; }
        catch (System.Text.Json.JsonException) { return []; }
    }

    public void SaveExpectedAp(List<WifiInsights.ExpectedApRule> rules) =>
        Db.SetSetting("expected_ap", System.Text.Json.JsonSerializer.Serialize(rules));

    /// <summary>Name for an AP host: router display name, device name, identity, or the address.</summary>
    public string ApLabel(string? host)
    {
        if (host is null) return "—";
        var r = Db.LoadRouters().FirstOrDefault(x => x.Host == host);
        if (!string.IsNullOrWhiteSpace(r?.DisplayName)) return r.DisplayName!;
        var d = Inventory.Snapshot().FirstOrDefault(x => x.Ip == host);
        return d is not null ? $"{Inventory.DisplayName(d)} ({host})" : host;
    }

    // ---------- discovery (mDNS, SSDP/UPnP, MNDP, management ports, SNMP) ----------
    private int _discoveredCount = -1;

    /// <summary>SNMP community used for discovery and automatic reading ("" = SNMP off). Default "public".</summary>
    public string SnmpCommunity
    {
        get => Db.GetSetting("snmp_community") ?? "public";
        set => Db.SetSetting("snmp_community", value);
    }

    public async Task DiscoverAsync(CancellationToken ct)
    {
        SetStatus(Tr.T("Откриване: mDNS, UPnP, MNDP, SNMP, портове…", "Discovery: mDNS, UPnP, MNDP, SNMP, ports…"));
        var own = Adapters.Select(a => a.Address).ToHashSet();
        var online = Inventory.Snapshot()
            .Where(d => d.Online && d.Ip is not null && IPAddress.TryParse(d.Ip, out var a) && !own.Contains(a) && Subnets().Any(s => s.Contains(a)))
            .Select(d => IPAddress.Parse(d.Ip!)).Distinct().ToList();
        var facts = await Discovery.DiscoveryRunner.RunAsync(Adapters, online, SnmpCommunity, ct);
        Inventory.ApplyFacts(facts);
    }

    public async Task<RouterReadResult> ReadRouterAsync(RouterConfig rc, CancellationToken ct, string? passwordOverride = null)
    {
        var pass = passwordOverride ?? Secrets.Unprotect(Db.GetRouterSecret(rc.Id)) ?? "";
        return rc.Kind switch
        {
            RouterKind.Snmp => await SnmpReader.ReadAsync(rc.Host, string.IsNullOrEmpty(rc.User) ? SnmpCommunity : rc.User!, ct, rc.Port is > 0 ? rc.Port : 161),
            RouterKind.MikroTik => await MikroTikReader.ReadAsync(rc.Host, rc.Port, rc.UseHttps, rc.User ?? "", pass, ct),
            RouterKind.Asus => await AsusReader.ReadAsync(rc.Host, rc.Port, rc.UseHttps, rc.User ?? "", pass, ct),
            _ => new RouterReadResult { Host = rc.Host },
        };
    }

    private async Task ReadRoutersAsync(CancellationToken ct)
    {
        var routers = Db.LoadRouters().Where(r => r.Enabled).ToList();
        var readable = routers.Where(r => r.Kind is RouterKind.MikroTik or RouterKind.Asus or RouterKind.Snmp).ToList();
        // Automatic modules (no login needed): infrastructure devices that answered SNMP are read without being configured.
        if (SnmpCommunity.Length > 0)
            foreach (var d in Inventory.Snapshot().Where(d => d.Online && d.Ip is not null && d.AdapterHint == "snmp"
                         && Discovery.RoleDetector.IsInfrastructure(d.Role) && routers.All(r => r.Host != d.Ip)))
                readable.Add(new RouterConfig { Kind = RouterKind.Snmp, Host = d.Ip!, Id = -1 });
        var results = await Task.WhenAll(readable.Select(async rc => (rc, res: await ReadRouterAsync(rc, ct))));
        foreach (var (rc, res) in results)
        {
            rc.LastError = res.Error ?? (res.Warnings.Count > 0 ? string.Join(" ", res.Warnings) : null);
            if (res.Ok)
            {
                rc.LastOk = DateTime.UtcNow;
                RouterResults[rc.Host] = res;
            }
            if (rc.Id >= 0) Db.SaveRouter(rc); // automatic ones are not stored as configured routers
        }
        var wifi = results.Where(x => x.rc.Kind is RouterKind.MikroTik or RouterKind.Asus).ToList();

        // Main router without API → "by exclusion". Falls back to the default gateway if nothing is configured.
        var exclusionHost = routers.FirstOrDefault(r => r.Kind == RouterKind.None)?.Host;
        if (exclusionHost is null && wifi.Count > 0) exclusionHost = Adapter?.Gateway?.ToString();
        if (wifi.Count == 0) return; // no AP table readable → Wi-Fi placement is a heuristic in the tree

        var before = Inventory.Snapshot().ToDictionary(d => d.Mac, d => d.ApHost);
        var now = DateTime.UtcNow;
        var alerts = WifiAssociator.Apply(Inventory, wifi.Select(x => (x.rc.Kind, x.res)).ToList(), exclusionHost, now);

        // ПОУКИ R6.2 / R6.3: history of hops between APs and the best signal per AP
        foreach (var d in Inventory.Snapshot())
        {
            var was = before.GetValueOrDefault(d.Mac);
            if (was != d.ApHost && (was is not null || d.ApHost is not null))
                Db.AddApHop(new Storage.ApHop(now, d.Mac, was, d.ApHost, d.SignalDbm));
            if (d.SignalDbm is { } sig && d.ApHost is not null && d.ApSource is ApSource.MikroTik or ApSource.Asus)
                Db.NoteSignal(d.Mac, d.ApHost, sig, now);
        }

        // rules that need time: bad signal for N min, AP left without clients, device not on its expected AP
        var cfg = Notifier.Load(Db);
        var perAp = wifi.Where(x => x.res.Ok).ToDictionary(x => x.rc.Host, x => x.res.Clients.Select(c => c.Mac).Distinct().Count());
        alerts.AddRange(_rules.Evaluate(Inventory.Snapshot(), perAp, LoadExpectedAp(), TimeSpan.FromMinutes(cfg.BadSignalMinutes), now, ApLabel));
        foreach (var a in alerts.Where(a => a.Kind is EventKind.WeakSignal or EventKind.Info)) Db.AddEvent(a.Kind, a.Mac, a.Text);
        foreach (var a in alerts.Where(a => a.Kind == EventKind.ApChanged)) Db.AddEvent(EventKind.ApChanged, a.Mac, a.Text);

        // User rules "device X on AP Y" (e.g. an inverter that roamed to the wrong AP) — repeated while true; the UI rate-limits.
        foreach (var rule in Importer.LoadApAlerts(Db))
        {
            var d = Inventory.Get(rule.Mac);
            if (d is { Online: true } && d.ApHost == rule.WhenOnAp && d.ApSource is ApSource.MikroTik or ApSource.Asus)
                alerts.Add(new Alert(EventKind.ApChanged, d.Mac, Tr.T("Уред на грешна точка", "Device on the wrong access point"), rule.Message));
        }
        foreach (var a in alerts) AlertRaised?.Invoke(a);
    }

    private async Task ResolveNamesAsync(bool full, CancellationToken ct)
    {
        IPAddress? dns = IPAddress.TryParse(DnsServer, out var d) ? d : Adapter?.Dns.FirstOrDefault();
        var targets = Inventory.Snapshot().Where(x => x.Online && x.Ip is not null && (full || x.DnsName is null)).ToList();
        var changed = new ConcurrentBag<Device>();
        await Parallel.ForEachAsync(targets, new ParallelOptions { MaxDegreeOfParallelism = 16, CancellationToken = ct }, async (dev, t) =>
        {
            var ip = IPAddress.Parse(dev.Ip!);
            var name = await NameResolver.ReverseDnsAsync(ip, dns, t);
            string? nb = null;
            if (name is null && dev.NetBiosName is null) nb = await NameResolver.NetBiosNameAsync(ip, t);
            if ((name is not null && name != dev.DnsName) || nb is not null)
            {
                if (name is not null) dev.DnsName = name;
                if (nb is not null) dev.NetBiosName = nb;
                changed.Add(dev);
            }
        });
        if (!changed.IsEmpty) Inventory.UpdateMany(changed);
    }

    // ---------- names from integrations (ПОУКИ R3.3) ----------
    private volatile bool _integrationsDirty = true;

    /// <summary>Home Assistant base URL, e.g. http://homeassistant.local:8123 (empty = off).</summary>
    public string? HaUrl
    {
        get => Db.GetSetting("ha_url");
        set { Db.SetSetting("ha_url", value); _integrationsDirty = true; }
    }

    public bool HasHaToken => Db.GetSetting("ha_token") is { Length: > 0 };

    /// <summary>Stored only DPAPI-protected (base64 of the protected blob); null clears it.</summary>
    public void SetHaToken(string? token)
    {
        Db.SetSetting("ha_token", string.IsNullOrEmpty(token) ? null : Convert.ToBase64String(Secrets.Protect(token)));
        _integrationsDirty = true;
    }

    private string? HaToken()
    {
        var b64 = Db.GetSetting("ha_token");
        if (string.IsNullOrEmpty(b64)) return null;
        try { return Secrets.Unprotect(Convert.FromBase64String(b64)); } catch (FormatException) { return null; }
    }

    public string? IntegrationError => Db.GetSetting("ha_last_error");

    public async Task<int> ReadIntegrationNamesAsync(CancellationToken ct, string? urlOverride = null, string? tokenOverride = null)
    {
        _integrationsDirty = false;
        var url = urlOverride ?? HaUrl;
        var token = tokenOverride ?? HaToken();
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrEmpty(token)) return 0;
        try
        {
            var names = await Integrations.HomeAssistantNames.ReadAsync(url, token, ct);
            if (urlOverride is null) Inventory.ApplyIntegrationNames(Integrations.HomeAssistantNames.Source, names);
            Db.SetSetting("ha_last_error", null);
            return names.Count;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            var msg = ex is OperationCanceledException ? Tr.T("няма отговор (таймаут)", "no answer (timeout)") : ex.Message;
            Db.SetSetting("ha_last_error", "Home Assistant: " + msg);
            Log.Write("ha names: " + msg);
            if (urlOverride is not null) throw;
            return 0;
        }
    }

    // ---------- availability (spec section 5) ----------
    private async Task PingLoop(CancellationToken ct)
    {
        var fails = new Dictionary<string, int>();
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var keys = Inventory.Snapshot().Where(Inventory.PingOwns).ToList();
                var results = await Task.WhenAll(keys.Select(async dev =>
                {
                    using var p = new Ping();
                    try
                    {
                        var r = await p.SendPingAsync(IPAddress.Parse(dev.Ip!), TimeSpan.FromSeconds(2), cancellationToken: ct);
                        return (dev, ok: r.Status == IPStatus.Success, rtt: (double)r.RoundtripTime);
                    }
                    catch { return (dev, ok: false, rtt: 0d); }
                }));
                var now = DateTime.UtcNow;
                foreach (var (dev, ok, rtt) in results)
                {
                    dev.LastPing = now;
                    if (ok)
                    {
                        dev.LastRttMs = rtt;
                        fails.Remove(dev.Mac);
                        Inventory.MarkOnline(dev, now);
                    }
                    else if ((fails[dev.Mac] = fails.GetValueOrDefault(dev.Mac) + 1) >= 2) // two misses (≈1 min) = down
                    {
                        Inventory.MarkOffline(dev);
                    }
                }
                if (results.Length > 0) Inventory.UpdateMany(results.Select(r => r.dev));
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { Log.Write("ping: " + ex.Message); }
            try { await Task.Delay(PingInterval, ct); } catch (OperationCanceledException) { return; }
        }
    }

    private void SetStatus(string s)
    {
        Status = s;
        StatusChanged?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try { await Task.WhenAll(_loop ?? Task.CompletedTask, _pingLoop ?? Task.CompletedTask); } catch { }
        Db.Dispose();
    }
}

public static class Log
{
    private static readonly Lock L = new();

    /// <summary>Never pass passwords here.</summary>
    public static void Write(string msg)
    {
        try
        {
            lock (L)
            {
                var f = AppPaths.LogFile;
                if (File.Exists(f) && new FileInfo(f).Length > 2_000_000) File.Delete(f);
                File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}{Environment.NewLine}");
            }
        }
        catch { }
    }
}
