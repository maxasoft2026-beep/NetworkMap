using System.Text.Json;
using System.Text.Json.Nodes;
using MrezhovaKarta.Core.Models;

namespace MrezhovaKarta.Core;

public sealed record ApAlertRule(string Mac, string WhenOnAp, string Message);

/// <summary>Imports names (CSV) and a whole setup (JSON, spec section 10). Never contains passwords.</summary>
public static class Importer
{
    public sealed record JsonImportResult(int Names, int Routers, int Restarts, int Alerts, bool Topology, List<string> Notes);

    public static JsonImportResult ImportSetupJson(Engine eng, string json)
    {
        var notes = new List<string>();
        var root = JsonNode.Parse(json) ?? throw new JsonException(Tr.T("Празен файл.", "Empty file."));
        var inv = eng.Inventory;
        var db = eng.Db;

        if (root["subnet"]?.GetValue<string>() is { } subnet)
        {
            var own = eng.Adapter?.Subnet.ToString();
            if (own != subnet)
            {
                var extra = (eng.ExtraSubnets ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
                if (!extra.Contains(subnet)) { extra.Add(subnet); eng.ExtraSubnets = string.Join(",", extra); }
            }
        }
        if (root["dns"]?.GetValue<string>() is { } dns) eng.DnsServer = dns;

        // names
        var names = 0;
        if (root["names_by_mac"] is JsonObject nm)
        {
            var list = nm.Select(kv => (mac: MacUtil.Normalize(kv.Key), name: kv.Value?.GetValue<string>()))
                .Where(x => x.mac is not null && !string.IsNullOrWhiteSpace(x.name))
                .Select(x => new NameCandidate(x.mac!, x.name!, null, "json", 0, false)).ToList();
            var (applied, pending) = NameImport.Apply(inv, list);
            names = applied + pending;
        }

        // access points → routers (credentials are entered by the user afterwards)
        var routers = 0;
        if (root["access_points"] is JsonArray aps)
        {
            var existing = db.LoadRouters();
            foreach (var ap in aps.OfType<JsonObject>())
            {
                var host = ap["host"]?.GetValue<string>();
                if (host is null || existing.Any(r => r.Host == host)) continue;
                var kind = ap["type"]?.GetValue<string>()?.ToLowerInvariant() switch
                {
                    "mikrotik" => RouterKind.MikroTik,
                    "asus" => RouterKind.Asus,
                    _ => RouterKind.None,
                };
                var rc = new RouterConfig
                {
                    Kind = kind,
                    Host = host,
                    UseHttps = ap["protocol"]?.GetValue<string>() == "https",
                    Ssids = ap["ssids"] is JsonArray ss ? string.Join(", ", ss.Select(x => x?.GetValue<string>())) : null,
                };
                db.SaveRouter(rc);
                routers++;
            }
            if (routers > 0) notes.Add(Tr.T("Въведете потребител и парола за MikroTik/Asus в Настройки → Рутери.", "Enter the user and password for MikroTik/Asus in Settings → Routers."));
        }

        // planned restarts — by IP now, resolved to MAC when the device is known
        var restarts = 0;
        if (root["scheduled_restarts"] is JsonArray rs)
        {
            foreach (var r in rs.OfType<JsonObject>())
            {
                var host = r["host"]?.GetValue<string>();
                var dev = inv.Snapshot().FirstOrDefault(d => d.Ip == host);
                if (dev is null) { notes.Add(Tr.T($"Планиран рестарт за {host}: устройството още не е открито – добавете го след първото обхождане.", $"Planned restart for {host}: the device has not been found yet – add it after the first scan.")); continue; }
                db.AddRestart(new ScheduledRestart
                {
                    Mac = dev.Mac,
                    From = TimeOnly.Parse(r["from"]?.GetValue<string>() ?? "00:00"),
                    To = TimeOnly.Parse(r["to"]?.GetValue<string>() ?? "00:00"),
                    MaxMinutes = r["max_minutes"]?.GetValue<int>() ?? 10,
                });
                restarts++;
            }
            inv.Restarts = db.LoadRestarts();
        }

        // "device X on AP Y" alert rules
        var rules = LoadApAlerts(db);
        if (root["alerts"] is JsonArray al)
        {
            foreach (var a in al.OfType<JsonObject>())
            {
                var mac = MacUtil.Normalize(a["mac"]?.GetValue<string>());
                var ap = a["when_on_ap"]?.GetValue<string>();
                if (mac is null || ap is null) continue;
                rules.RemoveAll(x => x.Mac == mac && x.WhenOnAp == ap);
                rules.Add(new ApAlertRule(mac, ap, a["message"]?.GetValue<string>() ?? Tr.T($"{mac} мина на {ap}", $"{mac} moved to {ap}")));
            }
            SaveApAlerts(db, rules);
        }

        // topology is kept verbatim for the "How it's connected" tree (manual topology, highest priority)
        var topo = root["topology"] is JsonArray t;
        if (topo)
        {
            db.SetSetting("topology_json", root["topology"]!.ToJsonString());
            db.ImportTopology((JsonArray)root["topology"]!);
            db.SetSetting("topo_json_done", "1");
            eng.RebuildTopology();
        }

        return new JsonImportResult(names, routers, restarts, rules.Count, topo, notes);
    }

    public static List<ApAlertRule> LoadApAlerts(Storage.Db db)
    {
        try { return JsonSerializer.Deserialize<List<ApAlertRule>>(db.GetSetting("ap_alerts") ?? "[]") ?? []; }
        catch (JsonException) { return []; }
    }

    public static void SaveApAlerts(Storage.Db db, List<ApAlertRule> rules) =>
        db.SetSetting("ap_alerts", JsonSerializer.Serialize(rules));
}
