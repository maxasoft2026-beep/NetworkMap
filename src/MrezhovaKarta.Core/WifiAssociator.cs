using System.Net;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Routers;

namespace MrezhovaKarta.Core;

/// <summary>Decides which access point each Wi-Fi device hangs on (spec section 4.4).</summary>
public static class WifiAssociator
{
    /// <summary>Vendors whose MAC almost always means a Wi-Fi-only gadget.</summary>
    private static readonly string[] WifiChipVendors =
    [
        "Tuya", "Espressif", "Beken", "AltoBeam", "High-Flying", "HighFlying", "Ampak", "AMPAK", "FN-LINK", "FNLINK",
        "Realtek Semiconductor", "MediaTek", "Murata", "Azurewave", "AzureWave", "Shenzhen Bilian", "Lumi United", "Xiaomi Communications",
        "Hui Zhou Gaoshengda", "Leedarson", "Chongqing Fugui", "Tenda", "Wistron Neweb", "Sichuan AI-Link", "ITEAD",
    ];

    public static bool LooksLikeWifiChip(string? vendor) =>
        vendor is not null && WifiChipVendors.Any(v => vendor.Contains(v, StringComparison.OrdinalIgnoreCase));

    public static bool IsWifi(Device d) => d.ManualLink switch
    {
        LinkKind.WiFi => true,
        LinkKind.Wired or LinkKind.Virtual => false,
        _ => d.EverSeenOnWifiTable || LooksLikeWifiChip(d.Vendor)
             // randomized "private" MACs are phones/tablets/laptops on Wi-Fi (unless a hypervisor made them)
             || (MacUtil.IsLocallyAdministered(d.Mac) && !Hypervisors.Any(p => d.Mac.StartsWith(p, StringComparison.OrdinalIgnoreCase))),
    };

    public static bool IsVirtual(Device d) => d.ManualLink == LinkKind.Virtual
        || (d.ManualLink == LinkKind.Unknown && Hypervisors.Any(p => d.Mac.StartsWith(p, StringComparison.OrdinalIgnoreCase)));

    /// <summary>OUIs of hypervisor-generated MACs: Proxmox, VMware, Hyper-V, VirtualBox, QEMU/KVM, Xen, Parallels.</summary>
    public static readonly string[] Hypervisors =
        ["bc:24:11", "00:50:56", "00:0c:29", "00:05:69", "00:15:5d", "08:00:27", "0a:00:27", "52:54:00", "00:16:3e", "00:1c:42"];

    public static LinkKind EffectiveLink(Device d) =>
        d.ManualLink != LinkKind.Unknown ? d.ManualLink
        : IsVirtual(d) ? LinkKind.Virtual
        : IsWifi(d) ? LinkKind.WiFi
        : LinkKind.Unknown;

    /// <param name="results">Fresh reads from all readable APs (failed ones included — their clients keep that AP, marked ApStale).</param>
    /// <param name="exclusionHost">Host to attach "засечено по изключване" devices to (main router without API), or null.</param>
    public static List<Alert> Apply(Inventory inv, IReadOnlyList<(RouterKind Kind, RouterReadResult Result)> results,
        string? exclusionHost, DateTime nowUtc)
    {
        var alerts = new List<Alert>();
        var blocked = results.SelectMany(r => r.Result.AccessList).Where(a => a.Blocked)
            .Select(a => (a.Mac, a.ApHost)).ToHashSet();

        // Priority MikroTik > Asus: a MAC listed on both (stale roaming entry) goes to the MikroTik.
        var chosen = new Dictionary<string, (RouterKind Kind, WifiClient C)>();
        foreach (var (kind, res) in results.OrderBy(r => r.Kind == RouterKind.MikroTik ? 0 : 1))
        {
            if (!res.Ok) continue;
            foreach (var c in res.Clients)
            {
                if (blocked.Contains((c.Mac, c.ApHost))) continue; // blocked in access-list → never shown as attached there
                if (chosen.TryGetValue(c.Mac, out var prev))
                {
                    // same priority: prefer the stronger signal
                    if (prev.Kind != kind || (prev.C.SignalDbm ?? -200) >= (c.SignalDbm ?? -200)) continue;
                }
                chosen[c.Mac] = (kind, c);
            }
        }

        var changed = new List<Device>();
        foreach (var (mac, (kind, c)) in chosen)
        {
            var d = inv.GetOrCreate(mac, nowUtc);
            if (d.Ip is null && c.Ip is not null && IPAddress.TryParse(c.Ip, out _)) d.Ip = c.Ip;
            var src = kind == RouterKind.MikroTik ? ApSource.MikroTik : ApSource.Asus;
            // previous REAL access point (the current one, or the last one before it fell back to "by exclusion")
            var prev = d.ApSource is ApSource.MikroTik or ApSource.Asus ? d.ApHost : d.LastApHost;
            if (prev is not null && prev != c.ApHost)
                alerts.Add(new Alert(EventKind.ApChanged, mac, Tr.T("Уред смени точката", "Device changed access point"),
                    $"{Inventory.DisplayName(d)}: {prev} → {c.ApHost}"));
            d.ApHost = c.ApHost;
            d.LastApHost = c.ApHost;
            d.ApStale = false;
            d.ApSource = src;
            d.ApInterface = c.Interface;
            d.Ssid = c.Ssid ?? d.Ssid;
            d.SignalDbm = c.SignalDbm;
            d.ApSeen = nowUtc;
            d.EverSeenOnWifiTable = true;
            inv.MarkOnline(d, nowUtc); // associated to an AP = present, even if it ignored ARP
            changed.Add(d);
        }

        // APs whose read failed this round: their clients are unknown, not gone (ПОУКИ R1.4).
        var failed = results.Where(r => !r.Result.Ok).Select(r => r.Result.Host).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var d in inv.Snapshot())
        {
            if (chosen.ContainsKey(d.Mac)) continue;
            if (d.ApSource is ApSource.MikroTik or ApSource.Asus && d.ApHost is not null)
            {
                if (failed.Contains(d.ApHost))
                {
                    // The AP did not answer → keep it, but marked as old data (from ApSeen), without signal.
                    if (!d.ApStale || d.SignalDbm is not null) { d.ApStale = true; d.SignalDbm = null; changed.Add(d); }
                    continue;
                }
                // The AP was read and the device is NOT in its table → that association is stale. Never keep the
                // last seen AP as the current one (ПОУКИ R1.3) — it only stays as history (LastApHost).
                d.LastApHost = d.ApHost;
                ClearAp(d);
                changed.Add(d);
            }
            // "By exclusion" (R1.2): an online Wi-Fi device that is in no readable AP table RIGHT NOW is on the AP
            // that cannot be read (main router without API). Decided from the current round only.
            // never for infrastructure (an AP/router/switch is not a Wi-Fi client, ПОУКИ R4.4) or for the excluded host itself
            var wantExclusion = d.Online && exclusionHost is not null && IsWifi(d) && !IsVirtual(d)
                                && !Discovery.RoleDetector.IsInfrastructure(d.Role) && d.Ip != exclusionHost;
            if (wantExclusion)
            {
                if (d.ApSource != ApSource.Exclusion || d.ApHost != exclusionHost)
                {
                    d.ApSource = ApSource.Exclusion;
                    d.ApHost = exclusionHost;
                    d.ApInterface = null;
                    d.SignalDbm = null;
                    d.ApStale = false;
                    changed.Add(d);
                }
            }
            else if (d.ApSource == ApSource.Exclusion)
            {
                // offline (or no longer Wi-Fi) → not attached anywhere as current
                ClearAp(d);
                changed.Add(d);
            }
        }

        // A blocked (unused) Wi-Fi MAC that shows up online → tell the user to switch that radio off.
        foreach (var (mac, host) in blocked)
        {
            var d = inv.Get(mac);
            if (d is { Online: true })
                alerts.Add(new Alert(EventKind.Info, mac, Tr.T("Блокиран Wi-Fi модул е активен", "A blocked Wi-Fi module is active"),
                    Tr.T($"{Inventory.DisplayName(d)} е блокиран на {host}, но е в мрежата — изключете Wi-Fi-я на устройството.", $"{Inventory.DisplayName(d)} is blocked on {host} but is on the network — turn off the device's Wi-Fi.")));
        }

        inv.UpdateMany(changed.Distinct());
        return alerts;
    }

    private static void ClearAp(Device d)
    {
        d.ApSource = ApSource.None;
        d.ApHost = null;
        d.ApInterface = null;
        d.SignalDbm = null;
        d.ApStale = false;
    }
}
