using System.Globalization;

namespace MrezhovaKarta.Core.Storage;

public sealed record ApHop(DateTime TimeUtc, string Mac, string? FromAp, string? ToAp, int? SignalDbm);

public sealed record ApBest(string Mac, string Ap, int SignalDbm, DateTime SeenUtc);

/// <summary>Stage 5: Wi-Fi history (ПОУКИ R6.2) and the best signal seen per access point (R6.3).</summary>
public sealed partial class Db
{
    partial void MigrateV03()
    {
        Exec("""
            CREATE TABLE IF NOT EXISTS ap_history(id INTEGER PRIMARY KEY AUTOINCREMENT, ts TEXT, mac TEXT, from_ap TEXT, to_ap TEXT, signal INTEGER);
            CREATE INDEX IF NOT EXISTS ix_ap_history ON ap_history(mac, ts);
            CREATE TABLE IF NOT EXISTS ap_best(mac TEXT, ap TEXT, signal INTEGER, ts TEXT, PRIMARY KEY(mac, ap));
            """);
    }

    public void AddApHop(ApHop h) =>
        Exec("INSERT INTO ap_history(ts,mac,from_ap,to_ap,signal) VALUES($t,$m,$f,$o,$s)",
            ("$t", D(h.TimeUtc)), ("$m", h.Mac), ("$f", h.FromAp), ("$o", h.ToAp), ("$s", h.SignalDbm));

    public List<ApHop> ApHops(string? mac, DateTime sinceUtc) =>
        Query($"SELECT * FROM ap_history WHERE ts >= $s {(mac is null ? "" : "AND mac=$m")} ORDER BY ts DESC",
            r => new ApHop(PD(r, "ts")!.Value, S(r, "mac")!, S(r, "from_ap"), S(r, "to_ap"), r["signal"] is long l ? (int)l : null),
            ("$s", D(sinceUtc)), ("$m", mac));

    /// <summary>Keeps the strongest signal per device and AP (older than 7 days is replaced by a newer one).</summary>
    public void NoteSignal(string mac, string ap, int signal, DateTime nowUtc)
    {
        var old = BestSignals(mac).FirstOrDefault(b => b.Ap == ap);
        if (old is not null && old.SignalDbm >= signal && nowUtc - old.SeenUtc < TimeSpan.FromDays(7)) return;
        Exec("INSERT INTO ap_best(mac,ap,signal,ts) VALUES($m,$a,$s,$t) ON CONFLICT(mac,ap) DO UPDATE SET signal=$s,ts=$t",
            ("$m", mac), ("$a", ap), ("$s", signal), ("$t", D(nowUtc)));
    }

    public List<ApBest> BestSignals(string mac) =>
        Query("SELECT * FROM ap_best WHERE mac=$m", r => new ApBest(S(r, "mac")!, S(r, "ap")!, (int)L(r, "signal"),
            DateTime.Parse(S(r, "ts")!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)), ("$m", mac));

    public void PruneApHistory(DateTime beforeUtc) => Exec("DELETE FROM ap_history WHERE ts < $b", ("$b", D(beforeUtc)));
}
