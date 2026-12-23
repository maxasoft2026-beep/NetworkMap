using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using MrezhovaKarta.Core.Topology;

namespace MrezhovaKarta.Core.Storage;

/// <summary>Per-profile (= per network) topology data: manual links, user nodes, decisions on inferred switches, learned ports.</summary>
public sealed partial class Db
{
    partial void MigrateV02()
    {
        Exec("""
            CREATE TABLE IF NOT EXISTS topo_manual(child TEXT PRIMARY KEY, parent TEXT NOT NULL, port TEXT);
            CREATE TABLE IF NOT EXISTS topo_virtual(id TEXT PRIMARY KEY, name TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS topo_hidden(key TEXT PRIMARY KEY, state INTEGER NOT NULL, name TEXT);
            CREATE TABLE IF NOT EXISTS topo_learned(mac TEXT PRIMARY KEY, switch_mac TEXT NOT NULL, port TEXT NOT NULL, seen TEXT NOT NULL);
            """);
        MigrateV03();
    }

    /// <summary>Hook for stage 5 tables.</summary>
    partial void MigrateV03();

    public List<ManualEdge> LoadManualEdges() =>
        Query("SELECT * FROM topo_manual", r => new ManualEdge(S(r, "child")!, S(r, "parent")!, S(r, "port")));

    public void SetManualEdge(string child, string parent, string? port = null) =>
        Exec("INSERT INTO topo_manual(child,parent,port) VALUES($c,$p,$o) ON CONFLICT(child) DO UPDATE SET parent=$p,port=$o",
            ("$c", child), ("$p", parent), ("$o", port));

    public void DeleteManualEdge(string child) => Exec("DELETE FROM topo_manual WHERE child=$c", ("$c", child));

    public List<VirtualNode> LoadVirtualNodes() => Query("SELECT * FROM topo_virtual", r => new VirtualNode(S(r, "id")!, S(r, "name")!));

    public void SaveVirtualNode(VirtualNode v) =>
        Exec("INSERT INTO topo_virtual(id,name) VALUES($i,$n) ON CONFLICT(id) DO UPDATE SET name=$n", ("$i", v.Id), ("$n", v.Name));

    public void DeleteVirtualNode(string id)
    {
        Exec("DELETE FROM topo_virtual WHERE id=$i", ("$i", id));
        Exec("DELETE FROM topo_manual WHERE child=$i OR parent=$i", ("$i", id));
    }

    public Dictionary<string, HiddenDecision> LoadHiddenDecisions() =>
        Query("SELECT * FROM topo_hidden", r => new HiddenDecision(S(r, "key")!, (int)L(r, "state"), S(r, "name"))).ToDictionary(h => h.Key);

    public void SetHiddenDecision(string key, int state, string? name) =>
        Exec("INSERT INTO topo_hidden(key,state,name) VALUES($k,$s,$n) ON CONFLICT(key) DO UPDATE SET state=$s,name=$n",
            ("$k", key), ("$s", state), ("$n", name));

    public void DeleteHiddenDecision(string key) => Exec("DELETE FROM topo_hidden WHERE key=$k", ("$k", key));

    public Dictionary<string, LearnedPort> LoadLearnedPorts() =>
        Query("SELECT * FROM topo_learned", r => new LearnedPort(S(r, "mac")!, S(r, "switch_mac")!, S(r, "port")!,
            DateTime.Parse(S(r, "seen")!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind))).ToDictionary(l => l.Mac);

    public void SaveLearnedPorts(IEnumerable<LearnedPort> ports)
    {
        lock (_lock)
        {
            _tx = _c.BeginTransaction();
            try
            {
                foreach (var p in ports)
                    Exec("INSERT INTO topo_learned(mac,switch_mac,port,seen) VALUES($m,$s,$p,$t) ON CONFLICT(mac) DO UPDATE SET switch_mac=$s,port=$p,seen=$t",
                        ("$m", p.Mac), ("$s", p.SwitchMac), ("$p", p.Port), ("$t", D(p.SeenUtc)));
                _tx.Commit();
            }
            finally { _tx.Dispose(); _tx = null; }
        }
    }

    /// <summary>
    /// A topology list (spec section 10 format: id / name / parent / virtual) becomes manual links. Ids that are IP
    /// addresses refer to devices (resolved to MAC when the tree is built); other ids are user nodes. Returns links added.
    /// </summary>
    public int ImportTopology(JsonArray items)
    {
        var n = 0;
        string Ref(string id) => IPAddress.TryParse(id, out _) ? "ip:" + id : "v:" + id;
        foreach (var it in items.OfType<JsonObject>())
        {
            var id = it["id"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(id)) continue;
            var isVirtual = it["virtual"]?.GetValue<bool>() == true || !IPAddress.TryParse(id, out _);
            if (isVirtual) SaveVirtualNode(new VirtualNode("v:" + id, it["name"]?.GetValue<string>() ?? id));
            var parent = it["parent"]?.GetValue<string>();
            SetManualEdge(Ref(id), parent is null ? "root" : Ref(parent), it["via"]?.GetValue<string>());
            n++;
        }
        return n;
    }
}
