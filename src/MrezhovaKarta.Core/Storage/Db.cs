using System.Globalization;
using Microsoft.Data.Sqlite;
using MrezhovaKarta.Core.Models;

namespace MrezhovaKarta.Core.Storage;

/// <summary>SQLite storage for one profile (one network/site). Thread-safe by serializing on a lock.</summary>
public sealed partial class Db : IDisposable
{
    private readonly SqliteConnection _c;
    private readonly Lock _lock = new(); // re-entrant
    private SqliteTransaction? _tx;

    public Db(string path)
    {
        _c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        _c.Open();
        Exec("PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;");
        Migrate();
    }

    public void Dispose() => _c.Dispose();

    private void Migrate()
    {
        Exec("""
            CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY, value TEXT);
            CREATE TABLE IF NOT EXISTS devices(
              mac TEXT PRIMARY KEY, ip TEXT, dns_name TEXT, netbios TEXT, vendor TEXT,
              manual_name TEXT, imported_name TEXT, manual_link INTEGER DEFAULT 0, note TEXT,
              is_key INTEGER DEFAULT 0, no_ping INTEGER DEFAULT 0,
              first_seen TEXT, last_seen TEXT, online INTEGER DEFAULT 0, baseline INTEGER DEFAULT 0,
              ap_host TEXT, ap_source INTEGER DEFAULT 0, ap_iface TEXT, ssid TEXT, signal INTEGER, ap_seen TEXT,
              ever_wifi INTEGER DEFAULT 0, last_ping TEXT, last_rtt REAL);
            CREATE TABLE IF NOT EXISTS events(id INTEGER PRIMARY KEY AUTOINCREMENT, ts TEXT, kind INTEGER, mac TEXT, text TEXT);
            CREATE INDEX IF NOT EXISTS ix_events_ts ON events(ts);
            CREATE TABLE IF NOT EXISTS outages(id INTEGER PRIMARY KEY AUTOINCREMENT, mac TEXT, start TEXT, end TEXT);
            CREATE INDEX IF NOT EXISTS ix_outages_mac ON outages(mac, start);
            CREATE TABLE IF NOT EXISTS routers(
              id INTEGER PRIMARY KEY AUTOINCREMENT, kind INTEGER, host TEXT, port INTEGER, https INTEGER,
              user TEXT, display TEXT, enabled INTEGER DEFAULT 1, ssids TEXT, secret BLOB, last_error TEXT, last_ok TEXT);
            CREATE TABLE IF NOT EXISTS restarts(id INTEGER PRIMARY KEY AUTOINCREMENT, mac TEXT, t_from TEXT, t_to TEXT, max_min INTEGER);
            """);
        // v0.1.2: current-AP-only association (ПОУКИ R1.3/R1.4) — columns added to existing databases.
        var cols = Query("PRAGMA table_info(devices)", r => S(r, "name")).ToHashSet();
        if (!cols.Contains("last_ap_host")) Exec("ALTER TABLE devices ADD COLUMN last_ap_host TEXT");
        if (!cols.Contains("ap_stale")) Exec("ALTER TABLE devices ADD COLUMN ap_stale INTEGER DEFAULT 0");
        // v0.1.3+: integration names (R3.3), linked MACs (R3.5)
        if (!cols.Contains("integration_name")) Exec("ALTER TABLE devices ADD COLUMN integration_name TEXT");
        if (!cols.Contains("integration_src")) Exec("ALTER TABLE devices ADD COLUMN integration_src TEXT");
        if (!cols.Contains("linked_to")) Exec("ALTER TABLE devices ADD COLUMN linked_to TEXT");
        foreach (var c in new[] { "mdns_name", "self_name", "self_src", "model", "role_why", "adapter_hint", "services" })
            if (!cols.Contains(c)) Exec($"ALTER TABLE devices ADD COLUMN {c} TEXT");
        if (!cols.Contains("role")) Exec("ALTER TABLE devices ADD COLUMN role INTEGER DEFAULT 0");
        MigrateV02();
    }

    /// <summary>Hook for later tables (topology, history); kept separate so each stage adds its own.</summary>
    partial void MigrateV02();

    // ---------- helpers ----------
    private void Exec(string sql, params (string, object?)[] p)
    {
        lock (_lock)
        {
            using var cmd = Cmd(sql, p);
            cmd.ExecuteNonQuery();
        }
    }

    private SqliteCommand Cmd(string sql, (string, object?)[] p)
    {
        var cmd = _c.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = _tx;
        foreach (var (k, v) in p) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        return cmd;
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string, object?)[] p)
    {
        lock (_lock)
        {
            using var cmd = Cmd(sql, p);
            using var r = cmd.ExecuteReader();
            var list = new List<T>();
            while (r.Read()) list.Add(map(r));
            return list;
        }
    }

    private static string? D(DateTime? d) => d?.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
    private static DateTime? PD(SqliteDataReader r, string col)
    {
        var o = r[col];
        return o is string s ? DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) : null;
    }
    private static string? S(SqliteDataReader r, string col) => r[col] as string;
    private static long L(SqliteDataReader r, string col) => r[col] is long l ? l : 0;

    // ---------- settings ----------
    public string? GetSetting(string key) =>
        Query("SELECT value FROM settings WHERE key=$k", r => S(r, "value"), ("$k", key)).FirstOrDefault();

    public void SetSetting(string key, string? value) =>
        Exec("INSERT INTO settings(key,value) VALUES($k,$v) ON CONFLICT(key) DO UPDATE SET value=$v", ("$k", key), ("$v", value));

    // ---------- devices ----------
    public List<Device> LoadDevices() => Query("SELECT * FROM devices", MapDevice);

    private static Device MapDevice(SqliteDataReader r) => new()
    {
        Mac = S(r, "mac")!,
        Ip = S(r, "ip"),
        DnsName = S(r, "dns_name"),
        NetBiosName = S(r, "netbios"),
        Vendor = S(r, "vendor"),
        ManualName = S(r, "manual_name"),
        ImportedName = S(r, "imported_name"),
        ManualLink = (LinkKind)L(r, "manual_link"),
        Note = S(r, "note"),
        IsKey = L(r, "is_key") != 0,
        NoPing = L(r, "no_ping") != 0,
        FirstSeen = PD(r, "first_seen") ?? DateTime.UtcNow,
        LastSeen = PD(r, "last_seen") ?? DateTime.UtcNow,
        Online = L(r, "online") != 0,
        InBaseline = L(r, "baseline") != 0,
        ApHost = S(r, "ap_host"),
        ApSource = (ApSource)L(r, "ap_source"),
        ApInterface = S(r, "ap_iface"),
        Ssid = S(r, "ssid"),
        SignalDbm = r["signal"] is long sig ? (int)sig : null,
        ApSeen = PD(r, "ap_seen"),
        EverSeenOnWifiTable = L(r, "ever_wifi") != 0,
        LastApHost = S(r, "last_ap_host"),
        ApStale = L(r, "ap_stale") != 0,
        IntegrationName = S(r, "integration_name"),
        IntegrationSource = S(r, "integration_src"),
        LinkedTo = S(r, "linked_to"),
        MdnsName = S(r, "mdns_name"),
        SelfName = S(r, "self_name"),
        SelfNameSource = S(r, "self_src"),
        Model = S(r, "model"),
        Role = (DeviceRole)L(r, "role"),
        RoleWhy = S(r, "role_why"),
        AdapterHint = S(r, "adapter_hint"),
        Services = S(r, "services"),
        LastPing = PD(r, "last_ping"),
        LastRttMs = r["last_rtt"] is double rtt ? rtt : null,
    };

    public void SaveDevice(Device d) => Exec("""
        INSERT INTO devices(mac,ip,dns_name,netbios,vendor,manual_name,imported_name,manual_link,note,is_key,no_ping,
          first_seen,last_seen,online,baseline,ap_host,ap_source,ap_iface,ssid,signal,ap_seen,ever_wifi,last_ping,last_rtt,
          last_ap_host,ap_stale,integration_name,integration_src,linked_to,
          mdns_name,self_name,self_src,model,role,role_why,adapter_hint,services)
        VALUES($mac,$ip,$dns,$nb,$ven,$mn,$in,$ml,$note,$key,$np,$fs,$ls,$on,$bl,$aph,$aps,$api,$ssid,$sig,$apseen,$ew,$lp,$lr,$lah,$ast,$itn,$its,$lnk,
          $mdns,$sn,$ss,$mdl,$role,$rw,$ah,$svc)
        ON CONFLICT(mac) DO UPDATE SET ip=$ip,dns_name=$dns,netbios=$nb,vendor=$ven,manual_name=$mn,imported_name=$in,
          manual_link=$ml,note=$note,is_key=$key,no_ping=$np,first_seen=$fs,last_seen=$ls,online=$on,baseline=$bl,
          ap_host=$aph,ap_source=$aps,ap_iface=$api,ssid=$ssid,signal=$sig,ap_seen=$apseen,ever_wifi=$ew,last_ping=$lp,last_rtt=$lr,
          last_ap_host=$lah,ap_stale=$ast,integration_name=$itn,integration_src=$its,linked_to=$lnk,
          mdns_name=$mdns,self_name=$sn,self_src=$ss,model=$mdl,role=$role,role_why=$rw,adapter_hint=$ah,services=$svc
        """,
        ("$mdns", d.MdnsName), ("$sn", d.SelfName), ("$ss", d.SelfNameSource), ("$mdl", d.Model), ("$role", (int)d.Role),
        ("$rw", d.RoleWhy), ("$ah", d.AdapterHint), ("$svc", d.Services),
        ("$lah", d.LastApHost), ("$ast", d.ApStale ? 1 : 0),
        ("$itn", d.IntegrationName), ("$its", d.IntegrationSource), ("$lnk", d.LinkedTo),
        ("$mac", d.Mac), ("$ip", d.Ip), ("$dns", d.DnsName), ("$nb", d.NetBiosName), ("$ven", d.Vendor),
        ("$mn", d.ManualName), ("$in", d.ImportedName), ("$ml", (int)d.ManualLink), ("$note", d.Note),
        ("$key", d.IsKey ? 1 : 0), ("$np", d.NoPing ? 1 : 0), ("$fs", D(d.FirstSeen)), ("$ls", D(d.LastSeen)),
        ("$on", d.Online ? 1 : 0), ("$bl", d.InBaseline ? 1 : 0), ("$aph", d.ApHost), ("$aps", (int)d.ApSource),
        ("$api", d.ApInterface), ("$ssid", d.Ssid), ("$sig", d.SignalDbm), ("$apseen", D(d.ApSeen)),
        ("$ew", d.EverSeenOnWifiTable ? 1 : 0), ("$lp", D(d.LastPing)), ("$lr", d.LastRttMs));

    public void SaveDevices(IEnumerable<Device> devices)
    {
        lock (_lock)
        {
            _tx = _c.BeginTransaction();
            try
            {
                foreach (var d in devices) SaveDevice(d);
                _tx.Commit();
            }
            finally
            {
                _tx.Dispose();
                _tx = null;
            }
        }
    }

    public void DeleteDevice(string mac) => Exec("DELETE FROM devices WHERE mac=$m", ("$m", mac));

    // ---------- events ----------
    public void AddEvent(EventKind kind, string? mac, string text) =>
        Exec("INSERT INTO events(ts,kind,mac,text) VALUES($t,$k,$m,$x)", ("$t", D(DateTime.UtcNow)), ("$k", (int)kind), ("$m", mac), ("$x", text));

    public List<NetEvent> RecentEvents(int limit = 200, string? mac = null) =>
        Query($"SELECT * FROM events {(mac is null ? "" : "WHERE mac=$m")} ORDER BY id DESC LIMIT $l",
            r => new NetEvent(L(r, "id"), PD(r, "ts")!.Value, (EventKind)L(r, "kind"), S(r, "mac"), S(r, "text") ?? ""),
            ("$l", limit), ("$m", mac));

    // ---------- outages ----------
    public void StartOutage(string mac, DateTime startUtc) =>
        Exec("INSERT INTO outages(mac,start,end) VALUES($m,$s,NULL)", ("$m", mac), ("$s", D(startUtc)));

    public void EndOutage(string mac, DateTime endUtc) =>
        Exec("UPDATE outages SET end=$e WHERE mac=$m AND end IS NULL", ("$m", mac), ("$e", D(endUtc)));

    public void DeleteOpenOutage(string mac) =>
        Exec("DELETE FROM outages WHERE mac=$m AND end IS NULL", ("$m", mac));

    public List<Outage> Outages(DateTime sinceUtc, string? mac = null) =>
        Query($"SELECT * FROM outages WHERE (end IS NULL OR end >= $s) {(mac is null ? "" : "AND mac=$m")} ORDER BY start DESC",
            r => new Outage(S(r, "mac")!, PD(r, "start")!.Value, PD(r, "end")), ("$s", D(sinceUtc)), ("$m", mac));

    public void PruneHistory(DateTime beforeUtc)
    {
        Exec("DELETE FROM outages WHERE end IS NOT NULL AND end < $b", ("$b", D(beforeUtc)));
        Exec("DELETE FROM events WHERE ts < $b", ("$b", D(beforeUtc.AddDays(-23)))); // events kept 30 days
    }

    // ---------- routers ----------
    public List<RouterConfig> LoadRouters() => Query("SELECT * FROM routers ORDER BY id", r => new RouterConfig
    {
        Id = L(r, "id"),
        Kind = (RouterKind)L(r, "kind"),
        Host = S(r, "host")!,
        Port = (int)L(r, "port"),
        UseHttps = L(r, "https") != 0,
        User = S(r, "user"),
        DisplayName = S(r, "display"),
        Enabled = L(r, "enabled") != 0,
        Ssids = S(r, "ssids"),
        LastError = S(r, "last_error"),
        LastOk = PD(r, "last_ok"),
    });

    public long SaveRouter(RouterConfig rc)
    {
        if (rc.Id == 0)
        {
            lock (_lock)
            {
                using var cmd = Cmd("""
                    INSERT INTO routers(kind,host,port,https,user,display,enabled,ssids,last_error,last_ok)
                    VALUES($k,$h,$p,$s,$u,$d,$e,$ss,$le,$lo); SELECT last_insert_rowid();
                    """, RouterParams(rc));
                rc.Id = (long)cmd.ExecuteScalar()!;
                return rc.Id;
            }
        }
        Exec("""
            UPDATE routers SET kind=$k,host=$h,port=$p,https=$s,user=$u,display=$d,enabled=$e,ssids=$ss,last_error=$le,last_ok=$lo
            WHERE id=$id
            """, [.. RouterParams(rc), ("$id", rc.Id)]);
        return rc.Id;
    }

    private static (string, object?)[] RouterParams(RouterConfig rc) =>
    [
        ("$k", (int)rc.Kind), ("$h", rc.Host), ("$p", rc.Port), ("$s", rc.UseHttps ? 1 : 0), ("$u", rc.User),
        ("$d", rc.DisplayName), ("$e", rc.Enabled ? 1 : 0), ("$ss", rc.Ssids), ("$le", rc.LastError), ("$lo", D(rc.LastOk)),
    ];

    public void DeleteRouter(long id) => Exec("DELETE FROM routers WHERE id=$id", ("$id", id));

    /// <summary>Stores an already DPAPI-protected secret. Plain text never reaches this method.</summary>
    public void SetRouterSecret(long id, byte[]? protectedBlob) =>
        Exec("UPDATE routers SET secret=$b WHERE id=$id", ("$id", id), ("$b", protectedBlob));

    public byte[]? GetRouterSecret(long id) =>
        Query("SELECT secret FROM routers WHERE id=$id", r => r["secret"] as byte[], ("$id", id)).FirstOrDefault();

    public void WipeAllSecrets() => Exec("UPDATE routers SET secret=NULL");

    // ---------- scheduled restarts ----------
    public List<ScheduledRestart> LoadRestarts() => Query("SELECT * FROM restarts", r => new ScheduledRestart
    {
        Id = L(r, "id"),
        Mac = S(r, "mac")!,
        From = TimeOnly.Parse(S(r, "t_from")!, CultureInfo.InvariantCulture),
        To = TimeOnly.Parse(S(r, "t_to")!, CultureInfo.InvariantCulture),
        MaxMinutes = (int)L(r, "max_min"),
    });

    public void AddRestart(ScheduledRestart s) =>
        Exec("INSERT INTO restarts(mac,t_from,t_to,max_min) VALUES($m,$f,$t,$x)",
            ("$m", s.Mac), ("$f", s.From.ToString("HH:mm", CultureInfo.InvariantCulture)),
            ("$t", s.To.ToString("HH:mm", CultureInfo.InvariantCulture)), ("$x", s.MaxMinutes));

    public void DeleteRestart(long id) => Exec("DELETE FROM restarts WHERE id=$id", ("$id", id));
}
