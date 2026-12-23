using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Net;
using MrezhovaKarta.Core.Storage;

namespace MrezhovaKarta.Core;

public sealed record Alert(EventKind Kind, string? Mac, string Title, string Text);

/// <summary>The list of known devices and the rules for keeping it right (section 3.3 of the spec).</summary>
public sealed class Inventory
{
    private readonly Db _db;
    private readonly Dictionary<string, Device> _devices;
    private readonly Dictionary<string, int> _missedScans = new();
    private readonly Lock _lock = new();

    /// <summary>A device must be missing from this many consecutive sweeps before it is shown as offline
    /// (sleepy Wi-Fi gadgets — Tuya/Sonoff — sometimes skip a reply). ПОУКИ R2.1: 3 consecutive misses.</summary>
    public int MissesBeforeOffline { get; set; } = 3;

    public event Action<Alert>? AlertRaised;
    public event Action? Changed;

    public Inventory(Db db)
    {
        _db = db;
        _devices = db.LoadDevices().ToDictionary(d => d.Mac);
        try
        {
            _pendingNames = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(db.GetSetting("pending_names") ?? "{}") ?? new();
        }
        catch (System.Text.Json.JsonException) { _pendingNames = new(); }
    }

    /// <summary>Imported names for MACs not seen yet (applied when the device appears).</summary>
    private readonly Dictionary<string, string> _pendingNames;

    public void SetPendingName(string mac, string name)
    {
        lock (_lock)
        {
            _pendingNames[mac] = name;
            _db.SetSetting("pending_names", System.Text.Json.JsonSerializer.Serialize(_pendingNames));
        }
    }

    public int PendingNameCount
    {
        get { lock (_lock) return _pendingNames.Count; }
    }

    private void ApplyPendingName(Device d)
    {
        if (!_pendingNames.Remove(d.Mac, out var name)) return;
        d.ImportedName ??= name;
        _db.SetSetting("pending_names", System.Text.Json.JsonSerializer.Serialize(_pendingNames));
    }

    public IReadOnlyList<Device> Snapshot()
    {
        lock (_lock) return [.. _devices.Values];
    }

    public Device? Get(string mac)
    {
        lock (_lock) return _devices.GetValueOrDefault(mac);
    }

    public bool BaselineDone => _db.GetSetting("baseline_done") == "1";

    public void ApplySweep(IReadOnlyList<Sighting> sightings, DateTime nowUtc)
    {
        var alerts = new List<Alert>();
        var firstScan = !BaselineDone;
        lock (_lock)
        {
            var seen = new HashSet<string>();
            foreach (var s in sightings)
            {
                seen.Add(s.Mac);
                var ip = s.Ip.ToString();
                if (!_devices.TryGetValue(s.Mac, out var d))
                {
                    d = new Device
                    {
                        Mac = s.Mac,
                        FirstSeen = nowUtc,
                        LastSeen = nowUtc,
                        InBaseline = firstScan,
                        Vendor = Oui.Instance.Lookup(s.Mac) ?? (MacUtil.IsLocallyAdministered(s.Mac) ? Tr.T("Случаен (личен) MAC", "Random (private) MAC") : null),
                    };
                    _devices[s.Mac] = d;
                    ApplyPendingName(d);
                    ApplyIntegrationName(d);
                    ReplaceStaleOnSameIp(d, ip, sightings, alerts);
                    if (!firstScan)
                    {
                        _db.AddEvent(EventKind.NewDevice, d.Mac, Tr.T($"Ново устройство {ip} ({d.Vendor ?? d.Mac})", $"New device {ip} ({d.Vendor ?? d.Mac})"));
                        alerts.Add(new Alert(EventKind.NewDevice, d.Mac, Tr.T("Ново устройство", "New device"), $"{ip} · {d.Mac} · {d.Vendor ?? Tr.T("неизвестен производител", "unknown vendor")}"));
                    }
                }
                d.Ip = ip;
                _missedScans.Remove(s.Mac);
                if (d.FirstSeen == nowUtc) { d.Online = true; d.LastSeen = nowUtc; }
                else MarkOnlineLocked(d, nowUtc);
            }

            // Key devices that are pinged are owned by the ping monitor (finer, 30 s resolution).
            foreach (var d in _devices.Values.Where(d => d.Online && !seen.Contains(d.Mac) && !PingOwns(d)))
            {
                var misses = _missedScans[d.Mac] = _missedScans.GetValueOrDefault(d.Mac) + 1;
                if (misses < MissesBeforeOffline) continue;
                MarkOfflineLocked(d, alerts);
            }

            _db.SaveDevices(_devices.Values);
            if (firstScan) _db.SetSetting("baseline_done", "1");
        }
        foreach (var a in alerts) AlertRaised?.Invoke(a);
        Changed?.Invoke();
    }

    /// <summary>Spec 3.3: a new MAC on an IP that used to belong to another, now-absent MAC replaces the old record
    /// (e.g. MikroTik answering with a different MAC after an upgrade). Safeguard: if the old record was named by hand
    /// and the vendor differs, it is probably just DHCP reusing the address — keep both.</summary>
    private void ReplaceStaleOnSameIp(Device fresh, string ip, IReadOnlyList<Sighting> sightings, List<Alert> alerts)
    {
        var old = _devices.Values.FirstOrDefault(o =>
            o.Mac != fresh.Mac && o.Ip == ip && !sightings.Any(s => s.Mac == o.Mac));
        if (old is null) return;
        var sameVendor = old.Vendor is not null && old.Vendor == fresh.Vendor;
        if (old.ManualName is not null && !sameVendor) return;

        fresh.ManualName = old.ManualName;
        fresh.ImportedName ??= old.ImportedName;
        fresh.Note = old.Note;
        fresh.IsKey = old.IsKey;
        fresh.NoPing = old.NoPing;
        fresh.ManualLink = old.ManualLink;
        fresh.InBaseline = old.InBaseline;
        fresh.FirstSeen = old.FirstSeen;
        _devices.Remove(old.Mac);
        _db.DeleteDevice(old.Mac);
        _db.DeleteOpenOutage(old.Mac);
        _db.AddEvent(EventKind.MacReplaced, fresh.Mac, Tr.T($"{ip}: MAC {old.Mac} е заменен от {fresh.Mac}; старият запис е премахнат", $"{ip}: MAC {old.Mac} was replaced by {fresh.Mac}; the old record was removed"));
    }

    public static bool PingOwns(Device d) => d.IsKey && !d.NoPing && d.Ip is not null;

    public IReadOnlyList<ScheduledRestart> Restarts { get; set; } = [];

    /// <summary>Called by the ping monitor / router tables.</summary>
    public void MarkOnline(Device d, DateTime nowUtc)
    {
        lock (_lock) MarkOnlineLocked(d, nowUtc);
    }

    public void MarkOffline(Device d)
    {
        var alerts = new List<Alert>();
        lock (_lock) MarkOfflineLocked(d, alerts);
        foreach (var a in alerts) AlertRaised?.Invoke(a);
    }

    private void MarkOnlineLocked(Device d, DateTime nowUtc)
    {
        _missedScans.Remove(d.Mac); // seen by any method (ARP, ping, AP table) → the miss counter starts over (R2.2)
        var wasOffline = !d.Online;
        d.Online = true;
        d.LastSeen = nowUtc;
        if (!wasOffline) return;

        // Planned restart filter (e.g. DVR every night 02:00–05:00 for < 10 min) — not an outage.
        var outage = _db.Outages(nowUtc.AddDays(-8), d.Mac).FirstOrDefault(o => o.EndUtc is null);
        if (outage is not null && IsPlannedRestart(d.Mac, outage.StartUtc, nowUtc))
        {
            _db.DeleteOpenOutage(d.Mac);
            _db.AddEvent(EventKind.Info, d.Mac, Tr.T($"{DisplayName(d)}: планиран рестарт ({(int)(nowUtc - outage.StartUtc).TotalMinutes} мин) – не се брои", $"{DisplayName(d)}: planned restart ({(int)(nowUtc - outage.StartUtc).TotalMinutes} min) – not counted"));
            return;
        }
        _db.EndOutage(d.Mac, nowUtc);
        _db.AddEvent(EventKind.CameOnline, d.Mac, Tr.T($"{DisplayName(d)} отново е в мрежата", $"{DisplayName(d)} is back on the network"));
    }

    internal bool IsPlannedRestart(string mac, DateTime startUtc, DateTime endUtc)
    {
        var startLocal = TimeOnly.FromDateTime(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc).ToLocalTime());
        return Restarts.Any(r => r.Mac == mac && InWindow(startLocal, r.From, r.To)
                                 && endUtc - startUtc <= TimeSpan.FromMinutes(r.MaxMinutes));
    }

    private void MarkOfflineLocked(Device d, List<Alert> alerts)
    {
        if (!d.Online) return;
        d.Online = false;
        _db.StartOutage(d.Mac, d.LastSeen);
        _db.AddEvent(EventKind.WentOffline, d.Mac, Tr.T($"{DisplayName(d)} изчезна от мрежата", $"{DisplayName(d)} disappeared from the network"));
        if (d.IsKey)
            alerts.Add(new Alert(EventKind.WentOffline, d.Mac, Tr.T("Ключово устройство изчезна", "Key device disappeared"), $"{DisplayName(d)} ({d.Ip})"));
    }

    internal static bool InWindow(TimeOnly t, TimeOnly from, TimeOnly to) =>
        from <= to ? t >= from && t <= to : t >= from || t <= to;

    public void Update(Device d)
    {
        lock (_lock) _db.SaveDevice(d);
        Changed?.Invoke();
    }

    public void UpdateMany(IEnumerable<Device> devices)
    {
        lock (_lock) _db.SaveDevices(devices);
        Changed?.Invoke();
    }

    public void Remove(string mac)
    {
        lock (_lock)
        {
            _devices.Remove(mac);
            _db.DeleteDevice(mac);
        }
        Changed?.Invoke();
    }

    /// <summary>Adds a device known only from a router table (e.g. a Wi-Fi client that did not answer ARP).</summary>
    public Device GetOrCreate(string mac, DateTime nowUtc)
    {
        lock (_lock)
        {
            if (_devices.TryGetValue(mac, out var d)) return d;
            d = new Device
            {
                Mac = mac,
                FirstSeen = nowUtc,
                LastSeen = nowUtc,
                InBaseline = !BaselineDone,
                Vendor = Oui.Instance.Lookup(mac) ?? (MacUtil.IsLocallyAdministered(mac) ? Tr.T("Случаен (личен) MAC", "Random (private) MAC") : null),
            };
            _devices[mac] = d;
            ApplyPendingName(d);
            ApplyIntegrationName(d);
            return d;
        }
    }

    // ---------- universal discovery (mDNS, SSDP/UPnP, MNDP, SNMP, ports) ----------
    /// <summary>Stores what was found about each address; values are kept when a round finds nothing new.</summary>
    public int ApplyFacts(IReadOnlyDictionary<System.Net.IPAddress, Discovery.Facts> facts)
    {
        var changed = new List<Device>();
        lock (_lock)
        {
            var byIp = _devices.Values.Where(d => d.Ip is not null).GroupBy(d => d.Ip!)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.Online).ThenByDescending(d => d.LastSeen).First());
            foreach (var (ip, f) in facts)
            {
                Device? d = null;
                if (f.Mndp?.Mac is { } mm) _devices.TryGetValue(mm, out d);
                if (d is null && !byIp.TryGetValue(ip.ToString(), out d)) continue;
                var c = Discovery.RoleDetector.Classify(d, f);
                var before = (d.MdnsName, d.SelfName, d.SelfNameSource, d.Model, d.Role, d.RoleWhy, d.AdapterHint, d.Services);
                if (f.Mdns?.Host is { Length: > 0 } mh) d.MdnsName = mh;
                if (c.SelfName is not null) { d.SelfName = c.SelfName; d.SelfNameSource = c.SelfSource; }
                if (c.Model is not null) d.Model = c.Model;
                if (c.Role != DeviceRole.Unknown) { d.Role = c.Role; d.RoleWhy = c.Why; }
                else if (c.Why is not null) d.RoleWhy = c.Why;
                if (c.AdapterHint is not null) d.AdapterHint = c.AdapterHint;
                if (c.Services.Length > 0) d.Services = c.Services;
                if (before != (d.MdnsName, d.SelfName, d.SelfNameSource, d.Model, d.Role, d.RoleWhy, d.AdapterHint, d.Services)) changed.Add(d);
            }
            if (changed.Count > 0) _db.SaveDevices(changed);
        }
        if (changed.Count > 0) Changed?.Invoke();
        return changed.Count;
    }

    // ---------- naming (spec section 7, ПОУКИ R3.1–R3.3) ----------
    /// <summary>Order (ПОУКИ R3.3 — wins over the spec): manual → integration by MAC (Home Assistant… — live, so newer than an
    /// old list) → imported file/JSON → DHCP/DNS hostname → NetBIOS → manufacturer + "?" (only a hint, never a device type).
    /// Real case: an imported list said "pellet boiler", HA knew it is the electric boiler's smart fuse.</summary>
    public static string DisplayName(Device d)
    {
        if (!string.IsNullOrWhiteSpace(d.ManualName)) return d.ManualName!;
        if (!string.IsNullOrWhiteSpace(d.IntegrationName)) return d.IntegrationName!;
        if (!string.IsNullOrWhiteSpace(d.ImportedName)) return d.ImportedName!;
        var found = FoundName(d);
        if (!string.IsNullOrWhiteSpace(found)) return found!;
        return (d.Vendor ?? d.Mac) + " ?";
    }

    /// <summary>R3.2: the shown name is a guess (only the manufacturer, or an imported name that itself says it is unsure)
    /// → show it visibly as unconfirmed and offer "Rename".</summary>
    public static bool NameIsGuess(Device d)
    {
        if (!string.IsNullOrWhiteSpace(d.ManualName)) return false;
        if (!string.IsNullOrWhiteSpace(d.IntegrationName)) return false;
        if (!string.IsNullOrWhiteSpace(d.ImportedName))
            return d.ImportedName!.Contains("вероятно", StringComparison.OrdinalIgnoreCase)
                   || d.ImportedName.Contains("probably", StringComparison.OrdinalIgnoreCase) || d.ImportedName.TrimEnd().EndsWith('?');
        return string.IsNullOrWhiteSpace(FoundName(d));
    }

    /// <summary>Names found on the network: DHCP/DNS hostname → mDNS (.local) → the device's own name (UPnP/MNDP/SNMP) → NetBIOS.</summary>
    private static string? FoundName(Device d) =>
        NameRules.Apply(d.DnsName) ?? NameRules.Apply(d.MdnsName) ?? Clean(d.SelfName) ?? NameRules.Apply(d.NetBiosName);

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>Names by MAC from an integration (all MACs it knows; also kept for devices that appear later).</summary>
    private Dictionary<string, string> _integrationNames = new();
    private string? _integrationSource;

    public int ApplyIntegrationNames(string source, IReadOnlyDictionary<string, string> namesByMac)
    {
        var changed = new List<Device>();
        lock (_lock)
        {
            _integrationNames = new Dictionary<string, string>(namesByMac);
            _integrationSource = source;
            foreach (var d in _devices.Values)
            {
                var name = namesByMac.GetValueOrDefault(d.Mac);
                // only touch names that came from this same source (another integration's name is left alone)
                if (name is null && d.IntegrationSource != source) continue;
                if (d.IntegrationName == name && (name is null || d.IntegrationSource == source)) continue;
                d.IntegrationName = name;
                d.IntegrationSource = name is null ? null : source;
                changed.Add(d);
            }
            if (changed.Count > 0) _db.SaveDevices(changed);
        }
        if (changed.Count > 0) Changed?.Invoke();
        return changed.Count;
    }

    private void ApplyIntegrationName(Device d)
    {
        if (_integrationSource is null || !_integrationNames.TryGetValue(d.Mac, out var n)) return;
        d.IntegrationName = n;
        d.IntegrationSource = _integrationSource;
    }
}
