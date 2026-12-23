using System.Net;
using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Net;
using MrezhovaKarta.Core.Routers;
using MrezhovaKarta.Core.Storage;

namespace MrezhovaKarta.Tests;

/// <summary>A stream whose reads come from a canned buffer and whose writes are discarded.</summary>
internal sealed class ScriptedStream(byte[] input) : MemoryStream(input)
{
    public override void Write(byte[] buffer, int offset, int count) { }
    public override void Write(ReadOnlySpan<byte> buffer) { }
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default) => ValueTask.CompletedTask;
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct) => Task.CompletedTask;
}

public class RouterOsTests
{
    [Theory]
    [InlineData(0x7F, 1)]
    [InlineData(0x80, 2)]
    [InlineData(0x3FFF, 2)]
    [InlineData(0x4000, 3)]
    [InlineData(0x1FFFFF, 3)]
    [InlineData(0x200000, 4)]
    [InlineData(0x10000000, 5)]
    public async Task LengthRoundTrips(int len, int bytes)
    {
        var enc = RouterOsApi.EncodeLength(len);
        Assert.Equal(bytes, enc.Length);
        if (len > 100_000) return;
        var word = new string('x', len);
        var s = new MemoryStream(RouterOsApi.EncodeSentence([word]));
        var read = await RouterOsApi.ReadSentenceAsync(s, CancellationToken.None);
        Assert.Equal(word, Assert.Single(read));
    }

    [Fact]
    public async Task TrapIsFollowedByDone_AndNextCommandIsNotEmpty()
    {
        // Reply to cmd 1: !trap + !done.  Reply to cmd 2: one !re row + !done.
        byte[] wire =
        [
            .. RouterOsApi.EncodeSentence(["!trap", "=message=no such command prefix"]),
            .. RouterOsApi.EncodeSentence(["!done"]),
            .. RouterOsApi.EncodeSentence(["!re", "=mac-address=02:00:00:00:F0:66", "=signal-strength=-79@HT20-7"]),
            .. RouterOsApi.EncodeSentence(["!done"]),
        ];
        var api = new RouterOsApi(new ScriptedStream(wire));
        var r1 = await api.RunAsync(["/interface/wifi/registration-table/print"], CancellationToken.None);
        Assert.False(r1.Ok);
        Assert.Empty(r1.Rows);
        var r2 = await api.RunAsync(["/interface/wireless/registration-table/print"], CancellationToken.None);
        Assert.True(r2.Ok);
        var row = Assert.Single(r2.Rows);
        Assert.Equal("02:00:00:00:F0:66", row["mac-address"]);
    }

    [Theory]
    [InlineData("-63@HT20-7", -63)]
    [InlineData("-87", -87)]
    [InlineData("-60,-58", -60)]
    [InlineData("", null)]
    public void ParsesSignal(string s, int? expected) => Assert.Equal(expected, MikroTikReader.ParseSignal(s));

    [Theory]
    [InlineData("6.47.10", true)]
    [InlineData("6.49.23 (long-term)", false)]
    [InlineData("7.16", false)]
    [InlineData("6.44.6 (long-term)", false)] // works in practice (.4 RB750G)
    [InlineData("6.46.8 (long-term)", false)] // works in practice (.5 OmniTIK)
    public void OutdatedVersion(string v, bool outdated) => Assert.Equal(outdated, RouterOsApi.IsOutdated(v));
}

public class NetTests
{
    [Theory]
    [InlineData("02-AB-CD-12-34-56", "02:ab:cd:12:34:56")]
    [InlineData("02ab.cd12.3456", "02:ab:cd:12:34:56")]
    [InlineData("02ABCD123456", "02:ab:cd:12:34:56")]
    [InlineData("ff:ff:ff:ff:ff:ff", null)]
    [InlineData("zz:00:00:00:00:00", null)]
    public void NormalizesMac(string input, string? expected) => Assert.Equal(expected, MacUtil.Normalize(input));

    [Fact]
    public void SubnetHosts()
    {
        var s = Subnet.Parse("10.20.30.77/24");
        Assert.Equal("10.20.30.0/24", s.ToString());
        Assert.Equal(254, s.Hosts().Count());
        Assert.True(s.Contains(IPAddress.Parse("10.20.30.253")));
        Assert.False(s.Contains(IPAddress.Parse("10.20.31.1")));
    }

    [Fact]
    public void OuiKnowsCommonVendors()
    {
        Assert.Contains("Proxmox", Oui.Instance.Lookup("bc:24:11:00:00:01"));
        Assert.Contains("Espressif", Oui.Instance.Lookup("c8:2b:96:00:00:01"));
        Assert.Contains("High-Flying", Oui.Instance.Lookup("74:e9:d8:00:00:01"));
    }

    [Fact]
    public void ParsesPtrAnswerWithCompression()
    {
        var q = NameResolver.BuildQuery(0x1234, "15.1.168.192.in-addr.arpa", 12);
        // response = query with QR bit and one answer pointing back to the question name (0xC00C)
        var name = "tuya-boiler.lan"u8.ToArray();
        var rdata = new List<byte>();
        foreach (var label in "tuya-boiler.lan".Split('.'))
        {
            rdata.Add((byte)label.Length);
            rdata.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
        }
        rdata.Add(0);
        byte[] resp =
        [
            .. q[..2], 0x81, 0x80, 0, 1, 0, 1, 0, 0, 0, 0, .. q[12..],
            0xC0, 0x0C, 0, 12, 0, 1, 0, 0, 0, 60, 0, (byte)rdata.Count, .. rdata,
        ];
        Assert.Equal("tuya-boiler.lan", NameResolver.ParsePtr(resp, 0x1234));
        Assert.Equal("tuya-boiler", NameRules.Apply("tuya-boiler.lan"));
        _ = name;
    }
}

public class InventoryTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mk-test-{Guid.NewGuid():N}.db");
    private readonly Db _db;

    public InventoryTests() => _db = new Db(_path);

    public void Dispose()
    {
        _db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm" }) try { File.Delete(f); } catch { }
    }

    private static Sighting S(string ip, string mac) => new(IPAddress.Parse(ip), mac);

    [Fact]
    public void FirstScanIsBaseline_LaterOnesAreNew()
    {
        var inv = new Inventory(_db);
        var alerts = new List<Alert>();
        inv.AlertRaised += alerts.Add;
        var t0 = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.10", "aa:bb:cc:00:00:01")], t0);
        Assert.Empty(alerts);
        Assert.False(inv.Get("aa:bb:cc:00:00:01")!.IsNew(t0));

        inv.ApplySweep([S("10.0.0.10", "aa:bb:cc:00:00:01"), S("10.0.0.11", "aa:bb:cc:00:00:02")], t0.AddMinutes(2));
        Assert.Single(alerts, a => a.Kind == EventKind.NewDevice);
        Assert.True(inv.Get("aa:bb:cc:00:00:02")!.IsNew(t0.AddMinutes(3)));
        Assert.False(inv.Get("aa:bb:cc:00:00:02")!.IsNew(t0.AddHours(25)));
    }

    [Fact]
    public void MissingDeviceIsKeptAndGoesOfflineAfterThreeMisses()
    {
        // ПОУКИ T2.1: misses 1 and 2 → still online; miss 3 → offline
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.10", "aa:bb:cc:00:00:01"), S("10.0.0.11", "aa:bb:cc:00:00:02")], t);
        inv.ApplySweep([S("10.0.0.10", "aa:bb:cc:00:00:01")], t.AddMinutes(2));
        inv.ApplySweep([S("10.0.0.10", "aa:bb:cc:00:00:01")], t.AddMinutes(4));
        Assert.True(inv.Get("aa:bb:cc:00:00:02")!.Online);
        inv.ApplySweep([S("10.0.0.10", "aa:bb:cc:00:00:01")], t.AddMinutes(6));
        var d = inv.Get("aa:bb:cc:00:00:02")!;
        Assert.False(d.Online);
        Assert.Single(_db.Outages(t.AddDays(-1), d.Mac));
        Assert.Equal(2, new Inventory(_db).Snapshot().Count); // persisted, not deleted
    }

    [Fact]
    public void NewMacOnSameIpReplacesStaleRecord_KeepingName()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.250", "02:00:00:00:00:51")], t);
        var old = inv.Get("02:00:00:00:00:51")!;
        old.ManualName = "Точка за достъп 2";
        inv.Update(old);
        inv.ApplySweep([], t.AddMinutes(2));
        inv.ApplySweep([], t.AddMinutes(4));
        inv.ApplySweep([], t.AddMinutes(6)); // now offline (3 misses)
        inv.ApplySweep([S("10.0.0.250", "02:00:00:00:00:52")], t.AddMinutes(8));
        Assert.Null(inv.Get("02:00:00:00:00:51"));
        Assert.Equal("Точка за достъп 2", inv.Get("02:00:00:00:00:52")!.ManualName);
    }

    [Fact]
    public void PlannedRestartWindowWrapsMidnight()
    {
        Assert.True(Inventory.InWindow(new TimeOnly(1, 0), new TimeOnly(23, 0), new TimeOnly(5, 0)));
        Assert.True(Inventory.InWindow(new TimeOnly(2, 30), new TimeOnly(2, 0), new TimeOnly(5, 0)));
        Assert.False(Inventory.InWindow(new TimeOnly(6, 0), new TimeOnly(2, 0), new TimeOnly(5, 0)));
    }

    [Fact]
    public void WifiAssociation_PriorityMemoryAndExclusion()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([
            S("10.0.0.70", "02:00:00:00:00:30"),   // Wi-Fi gadget — on AP 1 and (stale) on AP 2
            S("10.0.0.71", "02:00:00:00:00:31"),   // Wi-Fi gadget — on no readable AP → exclusion
            S("10.0.0.72", "00:11:22:33:44:55"),   // wired PC
        ], t);

        var mt = new RouterReadResult { Host = "10.0.0.20" };
        mt.Clients.Add(new WifiClient("02:00:00:00:00:30", "10.0.0.20", "wlan1", "test-ssid", -63, null, null));
        var asus = new RouterReadResult { Host = "10.0.0.30" };
        asus.Clients.Add(new WifiClient("02:00:00:00:00:30", "10.0.0.30", "2.4", "test-ssid", -50, null, null));

        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, mt), (RouterKind.Asus, asus)], "10.0.0.1", t);
        var gadget = inv.Get("02:00:00:00:00:30")!;
        Assert.Equal("10.0.0.20", gadget.ApHost);
        Assert.Equal(-63, gadget.SignalDbm);
        var other = inv.Get("02:00:00:00:00:31")!;
        Assert.Equal(ApSource.Exclusion, other.ApSource);
        Assert.Equal("10.0.0.1", other.ApHost);
        Assert.Null(inv.Get("00:11:22:33:44:55")!.ApHost);

        // Next round: the gadget disappears from all (successfully read) tables but is online → the old AP is NOT kept as
        // the current one (ПОУКИ R1.3); it is on the unreadable main router "by exclusion" (R1.2).
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, new RouterReadResult { Host = "10.0.0.20" })], "10.0.0.1", t.AddMinutes(2));
        gadget = inv.Get("02:00:00:00:00:30")!;
        Assert.Equal(ApSource.Exclusion, gadget.ApSource);
        Assert.Equal("10.0.0.1", gadget.ApHost);
        Assert.Equal("10.0.0.20", gadget.LastApHost);
        Assert.Null(gadget.SignalDbm);
    }

    // ---------- ПОУКИ (docs/POUKI-izpalnenie.md) — fictional addresses only ----------
    private const string Main = "10.0.0.1", ApB = "10.0.0.20", ApC = "10.0.0.30";
    private const string Plug = "02:00:00:00:00:a1"; // a Wi-Fi gadget (locally administered → counted as Wi-Fi)

    private static RouterReadResult Ap(string host, params (string Mac, int? Sig)[] clients)
    {
        var r = new RouterReadResult { Host = host };
        foreach (var (mac, sig) in clients) r.Clients.Add(new WifiClient(mac, host, "wlan1", "test-ssid", sig, null, null));
        return r;
    }

    private static RouterReadResult FailedAp(string host) => new() { Host = host, Error = "timeout" };

    [Fact]
    public void T1_1_GoneFromReadableAp_WhileOnline_GoesToMainRouterByExclusion()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.50", Plug)], t);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB, (Plug, -60)))], Main, t);
        Assert.Equal(ApB, inv.Get(Plug)!.ApHost);

        inv.ApplySweep([S("10.0.0.50", Plug)], t.AddMinutes(2));
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB))], Main, t.AddMinutes(2));
        var d = inv.Get(Plug)!;
        Assert.Equal(ApSource.Exclusion, d.ApSource);
        Assert.Equal(Main, d.ApHost);
        Assert.Null(d.SignalDbm);
        Assert.False(d.ApStale);
        Assert.Equal(ApB, d.LastApHost); // only as history
    }

    [Fact]
    public void T1_2_ApReadFailed_KeepsItMarkedStale_NotExclusion()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.50", Plug)], t);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB, (Plug, -60)))], Main, t);

        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, FailedAp(ApB))], Main, t.AddMinutes(2));
        var d = inv.Get(Plug)!;
        Assert.Equal(ApSource.MikroTik, d.ApSource);
        Assert.Equal(ApB, d.ApHost);
        Assert.True(d.ApStale);
        Assert.Null(d.SignalDbm);
        Assert.Equal(t, d.ApSeen); // "data from" time

        // AP answers again with the device → fresh, not stale
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB, (Plug, -58)))], Main, t.AddMinutes(4));
        Assert.False(inv.Get(Plug)!.ApStale);
        Assert.Equal(-58, inv.Get(Plug)!.SignalDbm);
    }

    [Fact]
    public void T1_3_OfflineAndInNoTable_IsNotAttachedAnywhere()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.50", Plug), S("10.0.0.51", "02:00:00:00:00:b2")], t);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB, (Plug, -60)))], Main, t);
        for (var i = 1; i <= 3; i++)
        {
            inv.ApplySweep([S("10.0.0.51", "02:00:00:00:00:b2")], t.AddMinutes(2 * i));
            WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB))], Main, t.AddMinutes(2 * i));
        }
        var d = inv.Get(Plug)!;
        Assert.False(d.Online);
        Assert.Equal(ApSource.None, d.ApSource);
        Assert.Null(d.ApHost);
        Assert.Equal(ApB, d.LastApHost);
    }

    [Fact]
    public void Exclusion_NeverForInfrastructure_OrTheGatewayItself()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.1", "02:00:00:00:00:e0"), S("10.0.0.31", "02:00:00:00:00:e1"), S("10.0.0.50", Plug)], t);
        var ap = inv.Get("02:00:00:00:00:e1")!;
        ap.Role = DeviceRole.AccessPoint;
        inv.Update(ap);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB))], Main.Replace("10.0.0.1", "10.0.0.1"), t);
        Assert.Equal(ApSource.None, inv.Get("02:00:00:00:00:e0")!.ApSource); // the gateway (random-looking MAC)
        Assert.Equal(ApSource.None, ap.ApSource);                           // an access point is not a client
        Assert.Equal(ApSource.Exclusion, inv.Get(Plug)!.ApSource);          // an ordinary gadget still is
    }

    [Fact]
    public void T1_4_NeverSeenOnAnyTable_OnlineWifi_IsByExclusion()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.50", Plug)], t);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB))], Main, t);
        Assert.Equal(ApSource.Exclusion, inv.Get(Plug)!.ApSource);
        Assert.Equal(Main, inv.Get(Plug)!.ApHost);
    }

    [Fact]
    public void T1_5_MovingBetweenReadableAps_RaisesOneAlert_EvenViaExclusion()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.50", Plug)], t);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB, (Plug, -60))), (RouterKind.MikroTik, Ap(ApC))], Main, t);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB)), (RouterKind.MikroTik, Ap(ApC))], Main, t.AddMinutes(2)); // via exclusion
        var alerts = WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB)), (RouterKind.MikroTik, Ap(ApC, (Plug, -55)))], Main, t.AddMinutes(4));
        Assert.Single(alerts, a => a.Kind == EventKind.ApChanged && a.Text.Contains($"{ApB} → {ApC}"));
        Assert.Equal(ApC, inv.Get(Plug)!.ApHost);
    }

    [Fact]
    public void T2_2_InApTable_ButNoArpReply_StaysOnline_AndMissCounterResets()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.50", Plug)], t);
        for (var i = 1; i <= 5; i++) // never answers ARP again, but is always in the AP table
        {
            inv.ApplySweep([], t.AddMinutes(2 * i));
            WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB, (Plug, -70)))], Main, t.AddMinutes(2 * i));
            Assert.True(inv.Get(Plug)!.Online);
        }
        Assert.Empty(_db.Outages(t.AddDays(-1), Plug));
    }

    [Theory]
    [InlineData(-30, SignalLevel.Excellent)]
    [InlineData(-49, SignalLevel.Excellent)]
    [InlineData(-50, SignalLevel.Good)]
    [InlineData(-65, SignalLevel.Good)]
    [InlineData(-66, SignalLevel.Weak)]
    [InlineData(-75, SignalLevel.Weak)]
    [InlineData(-76, SignalLevel.Bad)]
    [InlineData(-90, SignalLevel.Bad)]
    public void T6_1_SignalWords(int dbm, SignalLevel expected) => Assert.Equal(expected, SignalQuality.Of(dbm));

    [Fact]
    public void NewColumnsArePersisted()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.50", Plug)], t);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, Ap(ApB, (Plug, -60)))], Main, t);
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, FailedAp(ApB))], Main, t.AddMinutes(2));
        var reloaded = new Inventory(_db).Get(Plug)!;
        Assert.True(reloaded.ApStale);
        Assert.Equal(ApB, reloaded.LastApHost);
    }

    [Fact]
    public void BlockedOnAccessListIsNeverAttachedThere()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        var mt = new RouterReadResult { Host = "10.0.0.20" };
        mt.Clients.Add(new WifiClient("02:00:00:00:00:28", "10.0.0.20", "wlan1", "test-ssid", -70, null, null));
        mt.AccessList.Add(new AccessListEntry("02:00:00:00:00:28", "10.0.0.20", null, true, "block unused radio"));
        WifiAssociator.Apply(inv, [(RouterKind.MikroTik, mt)], null, t);
        Assert.Null(inv.Get("02:00:00:00:00:28"));
    }
}
