using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Storage;

namespace MrezhovaKarta.Core;

public sealed record BetterAp(string Ap, int BestSignal, int CurrentSignal)
{
    public int Gain => BestSignal - CurrentSignal;
}

/// <summary>ПОУКИ R6.2–R6.5 and R5.3: hops between APs, "on the edge", better AP, AP left without clients, expected AP, bad signal for N min.</summary>
public static class WifiInsights
{
    /// <summary>R6.2/T6.2: two or more hops within an hour → the device sits on the edge between two APs.</summary>
    public static bool OnTheEdge(IEnumerable<ApHop> hops, DateTime nowUtc) =>
        hops.Count(h => nowUtc - h.TimeUtc <= TimeSpan.FromHours(1) && h.FromAp is not null && h.ToAp is not null) >= 2;

    /// <summary>R6.3/T6.3: another AP heard this device at least 10 dB stronger (within 7 days).</summary>
    public static BetterAp? Better(Device d, IEnumerable<ApBest> best, DateTime nowUtc, int minGainDb = 10)
    {
        if (d.SignalDbm is not { } cur || d.ApHost is null || d.ApSource is not (ApSource.MikroTik or ApSource.Asus)) return null;
        return best.Where(b => b.Ap != d.ApHost && nowUtc - b.SeenUtc < TimeSpan.FromDays(7) && b.SignalDbm - cur >= minGainDb)
            .OrderByDescending(b => b.SignalDbm).Select(b => new BetterAp(b.Ap, b.SignalDbm, cur)).FirstOrDefault();
    }

    public sealed record ExpectedApRule(string Mac, string Ap, int Minutes);
}

/// <summary>Rules that need time (state kept between rounds): bad signal for N minutes, AP left without clients, device not on
/// its expected AP for N minutes. Each condition alerts once until it clears.</summary>
public sealed class TimedRules
{
    private readonly Dictionary<string, DateTime> _badSince = new(), _wrongApSince = new();
    private readonly HashSet<string> _badAlerted = [], _wrongAlerted = [];
    private readonly Dictionary<string, int> _apClients = new();
    private readonly Dictionary<string, DateTime> _apEmptySince = new();

    public IReadOnlyDictionary<string, DateTime> ApsEmptySince => _apEmptySince;

    public List<Alert> Evaluate(IReadOnlyList<Device> devices, IReadOnlyDictionary<string, int> clientsPerAp,
        IReadOnlyList<WifiInsights.ExpectedApRule> expected, TimeSpan badFor, DateTime nowUtc, Func<string?, string> apName)
    {
        var alerts = new List<Alert>();

        // bad signal (< −75 dBm) for longer than badFor
        foreach (var d in devices)
        {
            var bad = d.Online && d.SignalDbm is { } s && SignalQuality.Of(s) == SignalLevel.Bad;
            if (!bad) { _badSince.Remove(d.Mac); _badAlerted.Remove(d.Mac); continue; }
            var since = _badSince.TryGetValue(d.Mac, out var t) ? t : _badSince[d.Mac] = nowUtc;
            if (nowUtc - since >= badFor && _badAlerted.Add(d.Mac))
                alerts.Add(new Alert(EventKind.WeakSignal, d.Mac, Tr.T("Лош сигнал", "Poor signal"),
                    Tr.T($"{Inventory.DisplayName(d)}: {d.SignalDbm} dBm на {apName(d.ApHost)} от {(int)(nowUtc - since).TotalMinutes} мин (както точката чува уреда)", $"{Inventory.DisplayName(d)}: {d.SignalDbm} dBm on {apName(d.ApHost)} for {(int)(nowUtc - since).TotalMinutes} min (as the access point hears the device)")));
        }

        // R5.3: an AP that had clients and now has none
        foreach (var (ap, n) in clientsPerAp)
        {
            var before = _apClients.GetValueOrDefault(ap, -1);
            if (n == 0 && before > 0)
            {
                _apEmptySince[ap] = nowUtc;
                alerts.Add(new Alert(EventKind.Info, null, Tr.T("Точка без клиенти", "Access point without clients"),
                    Tr.T($"{apName(ap)} остана без нито един Wi-Fi клиент (преди: {before}). Често е след рестарт на Wi-Fi-я — клиентите отиват другаде и не се връщат.", $"{apName(ap)} has no Wi-Fi clients left (before: {before}). Common after a Wi-Fi restart — the clients go elsewhere and do not come back.")));
            }
            if (n > 0) _apEmptySince.Remove(ap);
            _apClients[ap] = n;
        }

        // R6.5: an important device not on its expected AP for N minutes
        foreach (var r in expected)
        {
            var d = devices.FirstOrDefault(x => x.Mac == r.Mac);
            var wrong = d is { Online: true } && d.ApHost != r.Ap;
            if (!wrong) { _wrongApSince.Remove(r.Mac); _wrongAlerted.Remove(r.Mac); continue; }
            var since = _wrongApSince.TryGetValue(r.Mac, out var t) ? t : _wrongApSince[r.Mac] = nowUtc;
            if (nowUtc - since >= TimeSpan.FromMinutes(r.Minutes) && _wrongAlerted.Add(r.Mac))
                alerts.Add(new Alert(EventKind.ApChanged, r.Mac, Tr.T("Уред не е на очакваната точка", "Device is not on the expected access point"),
                    Tr.T($"{Inventory.DisplayName(d!)} е на {apName(d!.ApHost) ?? Tr.T("неизвестна точка", "an unknown access point")} вместо на {apName(r.Ap)} от {(int)(nowUtc - since).TotalMinutes} мин", $"{Inventory.DisplayName(d!)} has been on {apName(d!.ApHost) ?? Tr.T("неизвестна точка", "an unknown access point")} instead of {apName(r.Ap)} for {(int)(nowUtc - since).TotalMinutes} min")));
        }
        return alerts;
    }
}
