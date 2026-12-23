using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Models;

namespace MrezhovaKarta.App;

/// <summary>Dashboard warnings and tips (spec 4.5).</summary>
public static class Warnings
{
    public static List<WarningItem> Build(Engine eng, IReadOnlyList<Device> devices, Func<string?, string?> apName)
    {
        var list = new List<WarningItem>();
        var routers = eng.Db.LoadRouters();

        foreach (var r in routers.Where(r => r.Kind != RouterKind.None && r.LastError is not null))
            list.Add(new WarningItem($"{apName(r.Host)}: {r.LastError}", true));

        if (eng.IntegrationError is { } ie)
            list.Add(new WarningItem(ie, false));

        if (!eng.Demo && routers.All(r => r.Kind == RouterKind.None))
            list.Add(new WarningItem(Tr.T("Съвет: добавете рутер или точка за достъп с поддържан модул (засега MikroTik или Asus) в Настройки → Рутери, за да виждате към коя точка е закачен всеки Wi-Fi уред, със сигнал и SSID.", "Tip: add a router or access point with a supported module (MikroTik or Asus for now) in Settings → Routers to see which access point each Wi-Fi device is connected to, with signal and SSID."), false));

        // ПОУКИ R6.1/R5.1: only "лош" (под −75) is warned about; weak-but-stable IoT links are normal.
        foreach (var d in devices.Where(d => d.Online && d.SignalDbm is { } s && SignalQuality.Of(s) == SignalLevel.Bad).OrderBy(d => d.SignalDbm))
            list.Add(new WarningItem(Tr.T($"Лош сигнал: {Inventory.DisplayName(d)} {d.SignalDbm} dBm на {apName(d.ApHost)} (както точката чува уреда)", $"Poor signal: {Inventory.DisplayName(d)} {d.SignalDbm} dBm on {apName(d.ApHost)} (as the access point hears the device)"), false));

        // Same SSID broadcast by a router that does not take part in "best AP" selection
        var readableSsids = eng.RouterResults.Values.SelectMany(r => r.InterfaceSsids.Values)
            .Select(Clean).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var r in routers.Where(r => r.Kind == RouterKind.None && !string.IsNullOrWhiteSpace(r.Ssids)))
        {
            var dup = r.Ssids!.Split(',').Select(Clean).Where(readableSsids.Contains).ToList();
            if (dup.Count > 0)
                list.Add(new WarningItem(
                    Tr.T($"{apName(r.Host)} също излъчва „{string.Join("“, „", dup)}“, но не участва в избора на най-добра точка — уреди може да се закачат за него вместо за по-близката точка. Помислете за отделно име на мрежата или черен списък.", $"{apName(r.Host)} also broadcasts \"{string.Join("\", \"", dup)}\" but is not considered when choosing the best access point — devices may connect to it instead of a closer one. Consider a separate network name or a block list."), false));
        }

        // ПОУКИ R5.3, R6.2, R6.3
        foreach (var (ap, since) in eng.ApsEmptySince)
            list.Add(new WarningItem(Tr.T($"{apName(ap)} е без нито един Wi-Fi клиент от {since.ToLocalTime():HH:mm} — често след рестарт на Wi-Fi-я; клиентите не се връщат сами.", $"{apName(ap)} has had no Wi-Fi clients since {since.ToLocalTime():HH:mm} — common after a Wi-Fi restart; clients do not come back by themselves."), false));
        var now = DateTime.UtcNow;
        var hops = eng.Db.ApHops(null, now.AddHours(-1)).GroupBy(h => h.Mac);
        foreach (var g in hops.Where(g => WifiInsights.OnTheEdge(g, now)))
            if (devices.FirstOrDefault(d => d.Mac == g.Key) is { } d)
                list.Add(new WarningItem(Tr.T($"{Inventory.DisplayName(d)} прескача между точки (на ръба): {string.Join(" ↔ ", g.Select(h => apName(h.ToAp)).Distinct())}", $"{Inventory.DisplayName(d)} hops between access points (on the edge): {string.Join(" ↔ ", g.Select(h => apName(h.ToAp)).Distinct())}"), false));
        foreach (var d in devices.Where(d => d.Online && d.SignalDbm is not null).Take(200))
            if (WifiInsights.Better(d, eng.Db.BestSignals(d.Mac), now) is { } b)
                list.Add(new WarningItem(Tr.T($"{Inventory.DisplayName(d)}: на {apName(d.ApHost)} е с {b.CurrentSignal} dBm, а {apName(b.Ap)} го е чувала с {b.BestSignal} dBm (+{b.Gain} dB). IoT уредите не сменят сами точката.", $"{Inventory.DisplayName(d)}: {b.CurrentSignal} dBm on {apName(d.ApHost)}, but {apName(b.Ap)} has heard it at {b.BestSignal} dBm (+{b.Gain} dB). IoT devices do not change the access point by themselves."), false));

        var excl = devices.Count(d => d.Online && d.ApSource == ApSource.Exclusion);
        if (excl > 0)
            list.Add(new WarningItem(Tr.T($"{excl} Wi-Fi уреда са засечени „по изключване“ (не са видени на четима точка) — вероятно са на главния рутер.", $"{excl} Wi-Fi devices were placed \"by exclusion\" (not seen on any readable access point) — they are probably on the main router."), false));

        // blocked Wi-Fi radio active
        foreach (var r in eng.RouterResults.Values)
            foreach (var a in r.AccessList.Where(a => a.Blocked))
                if (devices.FirstOrDefault(d => d.Mac == a.Mac) is { Online: true } d)
                    list.Add(new WarningItem(Tr.T($"{Inventory.DisplayName(d)} е блокиран на {apName(r.Host)} („{a.Comment}“), но е в мрежата — изключете Wi-Fi-я на устройството.", $"{Inventory.DisplayName(d)} is blocked on {apName(r.Host)} (\"{a.Comment}\") but is on the network — turn off the device's Wi-Fi."), true));

        return list;
    }

    private static string Clean(string s)
    {
        var i = s.IndexOf('(');
        return (i > 0 ? s[..i] : s).Trim();
    }
}
