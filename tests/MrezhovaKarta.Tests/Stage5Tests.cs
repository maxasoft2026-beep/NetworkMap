using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Storage;

namespace MrezhovaKarta.Tests;

/// <summary>Stage 5 (ПОУКИ R5.3, R6.2–R6.5, spec section 8) — fictional data only.</summary>
public class Stage5Tests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mk-s5-{Guid.NewGuid():N}.db");
    private readonly Db _db;
    private const string ApB = "10.0.0.20", ApC = "10.0.0.30", Mac = "02:00:00:00:05:01";

    public Stage5Tests() => _db = new Db(_path);

    public void Dispose()
    {
        _db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm" }) try { File.Delete(f); } catch { }
    }

    private static string Name(string? h) => h ?? "—";

    [Fact]
    public void T6_2_TwoHopsWithinAnHour_IsOnTheEdge()
    {
        var t = DateTime.UtcNow;
        _db.AddApHop(new ApHop(t.AddMinutes(-50), Mac, ApB, ApC, -55));
        Assert.False(WifiInsights.OnTheEdge(_db.ApHops(Mac, t.AddDays(-1)), t));
        _db.AddApHop(new ApHop(t.AddMinutes(-10), Mac, ApC, ApB, -71));
        Assert.True(WifiInsights.OnTheEdge(_db.ApHops(Mac, t.AddDays(-1)), t));
        Assert.False(WifiInsights.OnTheEdge(_db.ApHops(Mac, t.AddDays(-1)), t.AddHours(2)));
    }

    [Fact]
    public void T6_3_BetterAp_WhenAnotherApHeardIt10dBStronger()
    {
        var t = DateTime.UtcNow;
        _db.NoteSignal(Mac, ApC, -60, t.AddHours(-3));
        _db.NoteSignal(Mac, ApC, -70, t.AddHours(-1));            // weaker → the best (-60) is kept
        _db.NoteSignal(Mac, ApB, -78, t);
        var d = new Device { Mac = Mac, Online = true, ApHost = ApB, ApSource = ApSource.MikroTik, SignalDbm = -78 };
        var b = WifiInsights.Better(d, _db.BestSignals(Mac), t);
        Assert.NotNull(b);
        Assert.Equal(ApC, b!.Ap);
        Assert.Equal(18, b.Gain);
        d.SignalDbm = -65;
        Assert.Null(WifiInsights.Better(d, _db.BestSignals(Mac), t)); // only +5 dB
    }

    [Fact]
    public void T6_4_NotOnExpectedAp_OneAlertAfterNMinutes_UntilItClears()
    {
        var rules = new TimedRules();
        var d = new Device { Mac = Mac, Online = true, ApHost = ApC, ApSource = ApSource.MikroTik, SignalDbm = -60 };
        var expected = new List<WifiInsights.ExpectedApRule> { new(Mac, ApB, 15) };
        var t = DateTime.UtcNow;
        var empty = new Dictionary<string, int>();
        Assert.Empty(rules.Evaluate([d], empty, expected, TimeSpan.FromMinutes(15), t, Name));
        Assert.Empty(rules.Evaluate([d], empty, expected, TimeSpan.FromMinutes(15), t.AddMinutes(14), Name));
        Assert.Single(rules.Evaluate([d], empty, expected, TimeSpan.FromMinutes(15), t.AddMinutes(16), Name), a => a.Kind == EventKind.ApChanged);
        Assert.Empty(rules.Evaluate([d], empty, expected, TimeSpan.FromMinutes(15), t.AddMinutes(30), Name)); // not again
        d.ApHost = ApB;
        Assert.Empty(rules.Evaluate([d], empty, expected, TimeSpan.FromMinutes(15), t.AddMinutes(31), Name));
        d.ApHost = ApC;
        rules.Evaluate([d], empty, expected, TimeSpan.FromMinutes(15), t.AddMinutes(32), Name);
        Assert.Single(rules.Evaluate([d], empty, expected, TimeSpan.FromMinutes(15), t.AddMinutes(48), Name)); // a new episode
    }

    [Fact]
    public void BadSignal_OnlyAfterNMinutes_Once()
    {
        var rules = new TimedRules();
        var d = new Device { Mac = Mac, Online = true, ApHost = ApB, ApSource = ApSource.MikroTik, SignalDbm = -80 };
        var t = DateTime.UtcNow;
        var none = new Dictionary<string, int>();
        Assert.Empty(rules.Evaluate([d], none, [], TimeSpan.FromMinutes(15), t, Name));
        Assert.Single(rules.Evaluate([d], none, [], TimeSpan.FromMinutes(15), t.AddMinutes(16), Name), a => a.Kind == EventKind.WeakSignal);
        Assert.Empty(rules.Evaluate([d], none, [], TimeSpan.FromMinutes(15), t.AddMinutes(20), Name));
        d.SignalDbm = -74; // "weak" is not "bad" — no alert (R5.1: weak IoT links are normal)
        Assert.Empty(rules.Evaluate([d], none, [], TimeSpan.FromMinutes(15), t.AddMinutes(60), Name));
    }

    [Fact]
    public void T5_1_ApLeftWithoutClients_AlertsOnce_NeverHadClients_NoAlert()
    {
        var rules = new TimedRules();
        var t = DateTime.UtcNow;
        Assert.Empty(rules.Evaluate([], new Dictionary<string, int> { [ApB] = 4, [ApC] = 0 }, [], TimeSpan.FromMinutes(15), t, Name));
        var a = rules.Evaluate([], new Dictionary<string, int> { [ApB] = 0, [ApC] = 0 }, [], TimeSpan.FromMinutes(15), t.AddMinutes(2), Name);
        Assert.Single(a, x => x.Text.Contains(ApB));
        Assert.True(rules.ApsEmptySince.ContainsKey(ApB));
        Assert.False(rules.ApsEmptySince.ContainsKey(ApC));
        Assert.Empty(rules.Evaluate([], new Dictionary<string, int> { [ApB] = 0 }, [], TimeSpan.FromMinutes(15), t.AddMinutes(4), Name));
        rules.Evaluate([], new Dictionary<string, int> { [ApB] = 2 }, [], TimeSpan.FromMinutes(15), t.AddMinutes(6), Name);
        Assert.False(rules.ApsEmptySince.ContainsKey(ApB));
    }

    [Fact]
    public void NotifyConfig_RoundTrip_DefaultsFollowTheLessons()
    {
        var c = Notifier.Load(_db);
        Assert.Equal(12, c.OfflineMinutes);   // R2.4
        Assert.Equal(15, c.BadSignalMinutes);
        Assert.False(Notifier.AnyChannel(_db));
        c.WebhookUrl = "http://127.0.0.1:9/hook";
        c.OfflineMinutes = 20;
        Notifier.Save(_db, c);
        Notifier.SetSecret(_db, Notifier.TelegramTokenKey, "fake-token");
        Assert.True(Notifier.HasSecret(_db, Notifier.TelegramTokenKey));
        Assert.DoesNotContain("fake-token", _db.GetSetting(Notifier.TelegramTokenKey)!); // stored encrypted only
        var back = Notifier.Load(_db);
        Assert.Equal(20, back.OfflineMinutes);
        Assert.True(Notifier.AnyChannel(_db));
    }
}
