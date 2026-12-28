using MrezhovaKarta.Core.Discovery;
using MrezhovaKarta.Core.Models;

namespace MrezhovaKarta.Core.Topology;

/// <summary>
/// Builds "who is connected to whom" (spec section 11, ПОУКИ R4/R7) in ANY network, from what was discovered:
/// MAC→port tables (deepest port, uplink towards the gateway ignored), MNDP/LLDP neighbors, Wi-Fi tables,
/// hypervisors for VMs, and heuristics that are always marked as such. Manual corrections always win (R4.3).
/// </summary>
public static class TopologyBuilder
{
    /// <summary>Interface names that are not a physical cable port (Wi-Fi, tunnels, bridges, VLANs…).</summary>
    private static readonly string[] NonPhysical =
        ["wlan", "wifi", "cap", "eoip", "gre", "pptp", "l2tp", "sstp", "ovpn", "ppp", "bridge", "vxlan", "wg", "vlan", "bond", "lo", "ipip", "6to4", "veth", "zt", "br-", "ath", "ra", "rai"];

    public static bool IsPhysicalPort(string port) =>
        !NonPhysical.Any(p => port.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    public const string RootFallbackId = "root", GoneGroupId = "g:gone", UnknownWifiId = "w:?";

    public static string WifiId(string apMac) => "w:" + apMac;
    public static string HiddenId(string switchMac, string port) => "h:" + switchMac + "|" + port;

    public static TopoResult Build(TopologyInput inp)
    {
        var devs = inp.Devices;
        var byMac = devs.GroupBy(d => d.Mac).ToDictionary(g => g.Key, g => g.First());
        Device? ByIp(string? ip) => ip is null ? null
            : devs.Where(d => d.Ip == ip).OrderByDescending(d => d.Online).ThenByDescending(d => d.LastSeen).FirstOrDefault();
        string NameOf(Device d) => (d.Ip is not null ? inp.RouterName?.Invoke(d.Ip) : null) ?? Inventory.DisplayName(d);
        Device Primary(Device d) => d.LinkedTo is { } p && p != d.Mac && byMac.TryGetValue(p, out var pd) ? pd : d;

        // ---------- root (the gateway of this network) ----------
        var gw = ByIp(inp.GatewayIp);
        if (gw is not null) gw = Primary(gw);
        var root = gw is not null
            ? new TopoNode { Id = gw.Mac, Name = NameOf(gw), Kind = NodeKind.Gateway, Device = gw, Confidence = Confidence.Confirmed, Why = Tr.T("шлюз по подразбиране на тази мрежа", "default gateway of this network") }
            : new TopoNode { Id = RootFallbackId, Name = inp.GatewayIp is null ? Tr.T("Мрежа", "Network") : Tr.T($"Шлюз {inp.GatewayIp}", $"Gateway {inp.GatewayIp}"), Kind = NodeKind.Gateway, Why = Tr.T("шлюзът още не е открит", "the gateway has not been found yet") };
        var res = new TopoResult { Root = root };
        var N = res.Nodes;
        N[root.Id] = root;

        var reads = inp.Reads.Where(r => r.Ok).GroupBy(r => r.Host).ToDictionary(g => g.Key, g => g.First());
        bool IsInfra(Device d) => RoleDetector.IsInfrastructure(d.Role)
                                  || (d.Ip is not null && (inp.Routers.Any(r => r.Host == d.Ip) || reads.ContainsKey(d.Ip)));
        bool IsVm(Device d) => WifiAssociator.IsVirtual(d);

        // ---------- device nodes (linked MACs fold into their primary, R3.5) ----------
        foreach (var d in devs)
        {
            var p = Primary(d);
            if (p != d) continue;
            if (N.ContainsKey(d.Mac)) continue;
            N[d.Mac] = new TopoNode
            {
                Id = d.Mac, Name = NameOf(d), Device = d, NameGuess = Inventory.NameIsGuess(d),
                Kind = IsInfra(d) ? NodeKind.Router : IsVm(d) ? NodeKind.Vm : NodeKind.Device,
            };
        }
        foreach (var d in devs.Where(d => Primary(d) != d)) N[Primary(d).Mac].Linked.Add(d);

        foreach (var v in inp.Virtual)
            N[v.Id] = new TopoNode { Id = v.Id, Name = v.Name, Kind = NodeKind.ManualNode, Confidence = Confidence.Manual, Why = Tr.T("добавен ръчно", "added by hand") };

        // ---------- Wi-Fi nodes: every known access point has one, even empty (R7.4) ----------
        TopoNode WifiNode(Device ap)
        {
            var id = WifiId(ap.Mac);
            if (N.TryGetValue(id, out var w)) return w;
            w = new TopoNode
            {
                Id = id, Name = "Wi-Fi • " + NameOf(ap), Kind = NodeKind.WifiNet, ParentId = ap.Mac,
                Confidence = Confidence.Confirmed, Why = Tr.T("Wi-Fi мрежата на тази точка за достъп", "the Wi-Fi network of this access point"),
            };
            N[id] = w;
            return w;
        }
        foreach (var r in reads.Values.Where(r => r.Clients.Count > 0 || r.InterfaceSsids.Count > 0))
            if (ByIp(r.Host) is { } ap) WifiNode(Primary(ap));
        foreach (var rc in inp.Routers.Where(r => r.Kind == RouterKind.None))
            if (ByIp(rc.Host) is { } ap) WifiNode(Primary(ap));
        foreach (var d in devs.Where(d => d.Role == DeviceRole.AccessPoint && Primary(d) == d)) WifiNode(d);

        // ---------- cable: MAC→port tables (deepest port) ----------
        var gwMac = gw?.Mac;
        var obs = new Dictionary<string, List<(string Sw, string Port, int Count)>>();
        var uplinkOf = new Dictionary<string, string?>();
        foreach (var r in reads.Values.Where(r => r.BridgeHosts.Count > 0))
        {
            if (ByIp(r.Host) is not { } swd) continue;
            var sw = Primary(swd);
            var byPort = r.BridgeHosts
                .Where(b => !b.Local && IsPhysicalPort(b.Port) && b.Mac != sw.Mac)
                .GroupBy(b => b.Port).ToDictionary(g => g.Key, g => g.Select(b => byMac.TryGetValue(b.Mac, out var bd) ? Primary(bd).Mac : b.Mac).Distinct().ToList());
            // the port towards the gateway is the uplink — what is seen there is "above", not "behind"
            string? uplink = gwMac is null ? null : byPort.FirstOrDefault(kv => kv.Value.Contains(gwMac)).Key;
            if (uplink is null && byPort.Count >= 2) uplink = byPort.OrderByDescending(kv => kv.Value.Count).First().Key;
            uplinkOf[sw.Mac] = uplink;
            foreach (var (port, macs) in byPort)
            {
                if (port == uplink) continue;
                foreach (var m in macs)
                {
                    if (!obs.TryGetValue(m, out var l)) obs[m] = l = [];
                    l.Add((sw.Mac, port, macs.Count));
                }
            }
        }

        var nobs = new Dictionary<string, (string Sw, string Port, string Proto)>();
        foreach (var r in reads.Values)
        {
            if (ByIp(r.Host) is not { } swd) continue;
            var sw = Primary(swd);
            foreach (var n in r.Neighbors)
            {
                if (!IsPhysicalPort(n.FromPort) || uplinkOf.GetValueOrDefault(sw.Mac) == n.FromPort) continue;
                var t = n.Mac is not null && byMac.TryGetValue(n.Mac, out var tm) ? tm : ByIp(n.Ip);
                if (t is null) continue;
                t = Primary(t);
                if (t.Mac == sw.Mac) continue;
                nobs.TryAdd(t.Mac, (sw.Mac, n.FromPort, n.Platform == "LLDP" ? "LLDP" : "MNDP/LLDP"));
            }
        }

        // "By exclusion" is only a guess: if a switch sees the device on a cable port, that is stronger evidence (cable wins).
        bool WifiNow(Device d) => d.ApSource != ApSource.None && !IsInfra(d) && !(d.ApSource == ApSource.Exclusion && obs.ContainsKey(d.Mac));
        string SwName(string mac) => N.TryGetValue(mac, out var s) ? s.Name : mac;

        foreach (var node in N.Values.Where(n => n.Device is not null && n != root).ToList())
        {
            var d = node.Device!;
            if (IsVm(d) || WifiNow(d)) continue;
            if (obs.TryGetValue(d.Mac, out var o))
            {
                var best = o.OrderBy(x => x.Count).First();
                Place(node, best.Sw, best.Port, Confidence.Confirmed, Tr.T($"таблица MAC→порт на {SwName(best.Sw)}: порт {best.Port}", $"MAC→port table of {SwName(best.Sw)}: port {best.Port}"));
                res.Learned.Add(new LearnedPort(d.Mac, best.Sw, best.Port, inp.NowUtc));
            }
            else if (nobs.TryGetValue(d.Mac, out var nb))
                Place(node, nb.Sw, nb.Port, Confidence.Confirmed, Tr.T($"съсед по {nb.Proto} на {SwName(nb.Sw)}, порт {nb.Port}", $"{nb.Proto} neighbor of {SwName(nb.Sw)}, port {nb.Port}"));
            else if (inp.Learned.TryGetValue(d.Mac, out var lp) && N.ContainsKey(lp.SwitchMac) && lp.SwitchMac != d.Mac)
                Place(node, lp.SwitchMac, lp.Port, Confidence.Probable,
                    Tr.T($"последно видян в таблицата на {SwName(lp.SwitchMac)}, порт {lp.Port} ({lp.SeenUtc.ToLocalTime():dd.MM HH:mm})", $"last seen in the table of {SwName(lp.SwitchMac)}, port {lp.Port} ({lp.SeenUtc.ToLocalTime():dd.MM HH:mm})"));
        }

        // ---------- inferred unmanaged switches (R4.1) ----------
        foreach (var g in N.Values.Where(n => n.Port is not null && n.ParentId is not null && n.Device is not null)
                     .GroupBy(n => (Sw: n.ParentId!, Port: n.Port!)).Where(g => g.Count() >= 2).ToList())
        {
            var key = g.Key.Sw + "|" + g.Key.Port;
            var dec = inp.Hidden.GetValueOrDefault(key);
            if (dec?.State == 2) continue; // rejected by the user
            var id = HiddenId(g.Key.Sw, g.Key.Port);
            var h = new TopoNode
            {
                Id = id, Kind = NodeKind.HiddenSwitch, ParentId = g.Key.Sw, Port = g.Key.Port,
                Name = dec?.Name ?? Tr.T($"Обикновен суич (без IP) — {SwName(g.Key.Sw)}, {g.Key.Port}", $"Plain switch (no IP) — {SwName(g.Key.Sw)}, {g.Key.Port}"),
                Confidence = dec?.State == 1 ? Confidence.Manual : Confidence.Probable,
                Why = Tr.T($"на порт {g.Key.Port} на {SwName(g.Key.Sw)} се виждат {g.Count()} устройства — значи там има неуправляем суич", $"{g.Count()} devices are seen on port {g.Key.Port} of {SwName(g.Key.Sw)} — so there is an unmanaged switch there"),
            };
            N[id] = h;
            foreach (var c in g) { c.ParentId = id; c.Port = null; }
            if (dec is null) res.Proposals.Add(new TopoProposal(key, id, SwName(g.Key.Sw), g.Key.Port, g.Count()));
        }

        // ---------- virtual machines → hypervisor ----------
        var hypervisors = N.Values.Where(n => n.Device?.Role == DeviceRole.Hypervisor).ToList();
        foreach (var node in N.Values.Where(n => n.Kind == NodeKind.Vm && n.ParentId is null).ToList())
        {
            if (hypervisors.Count == 1)
                Place(node, hypervisors[0].Id, null, Confidence.Probable, Tr.T($"виртуална машина (MAC на хипервизор) → единственият открит хипервизор {hypervisors[0].Name}", $"virtual machine (hypervisor MAC) → the only hypervisor found, {hypervisors[0].Name}"));
            else
                Place(node, root.Id, null, Confidence.Probable, hypervisors.Count == 0 ? Tr.T("виртуална машина; хипервизорът не е открит", "virtual machine; the hypervisor has not been found") : Tr.T("виртуална машина; не е ясно на кой от хипервизорите е", "virtual machine; it is not clear on which hypervisor"));
        }

        // ---------- Wi-Fi ----------
        foreach (var node in N.Values.Where(n => n.Device is { } d && WifiNow(d) && n.ParentId is null).ToList())
        {
            var d = node.Device!;
            var ap = ByIp(d.ApHost);
            if (ap is null) continue;
            var w = WifiNode(Primary(ap));
            var why = d.ApSource == ApSource.Exclusion
                ? Tr.T("по изключване: онлайн Wi-Fi уред, който не е в таблицата на нито една четима точка", "by exclusion: an online Wi-Fi device that is not in the table of any readable access point")
                : d.ApStale ? Tr.T($"точката не отговаря — данни от {d.ApSeen?.ToLocalTime():HH:mm}", $"the access point is not answering — data from {d.ApSeen?.ToLocalTime():HH:mm}")
                : d.SignalDbm is { } s ? Tr.T($"в таблицата на точката, сигнал {s} dBm", $"in the table of the access point, signal {s} dBm")
                    : Tr.T("в таблицата на точката", "in the table of the access point");
            Place(node, w.Id, null, d.ApSource == ApSource.Exclusion || d.ApStale ? Confidence.Probable : Confidence.Confirmed, why);
            node.ViaWifi = true;
        }

        // ---------- everything else: guesses, clearly marked ----------
        foreach (var node in N.Values.Where(n => n.ParentId is null && n != root && n.Device is not null).ToList())
        {
            var d = node.Device!;
            if (!d.Online && !IsInfra(d))
            {
                var g = N.TryGetValue(GoneGroupId, out var gg) ? gg : N[GoneGroupId] = new TopoNode
                {
                    Id = GoneGroupId, Name = Tr.T("Изчезнали — мястото не е известно сега", "Gone — current place unknown"), Kind = NodeKind.Group, ParentId = root.Id,
                    Confidence = Confidence.Probable, Why = Tr.T("не са в мрежата и няма данни къде са били", "not on the network, no data where they were"),
                };
                Place(node, g.Id, null, Confidence.Probable, Tr.T("не е в мрежата и няма данни къде е бил", "not on the network, no data where it was"));
            }
            else if (WifiAssociator.IsWifi(d) && !IsInfra(d))
            {
                var w = N.TryGetValue(UnknownWifiId, out var uw) ? uw : N[UnknownWifiId] = new TopoNode
                {
                    Id = UnknownWifiId, Name = Tr.T("Wi-Fi — точката не е известна", "Wi-Fi — access point unknown"), Kind = NodeKind.WifiNet, ParentId = root.Id,
                    Confidence = Confidence.Probable, Why = Tr.T("нито една точка за достъп не може да се прочете — въведете вход за точките", "no access point can be read — enter a login for the access points"),
                };
                Place(node, w.Id, null, Confidence.Probable, Tr.T("вероятно Wi-Fi (по производителя на чипа или случаен MAC); точката не може да се прочете", "probably Wi-Fi (by the chip vendor or a random MAC); the access point cannot be read"));
                node.ViaWifi = true;
            }
            else
                Place(node, root.Id, null, Confidence.Probable, Tr.T("няма данни от суич; предполагам, че е до шлюза", "no data from a switch; assumed to be next to the gateway"));
        }
        foreach (var v in N.Values.Where(n => n.Kind == NodeKind.ManualNode && n.ParentId is null))
            v.ParentId = root.Id;

        // ---------- manual corrections (always win, R4.3) ----------
        string? Resolve(string r)
        {
            if (r == "root") return root.Id;
            if (r.StartsWith("ip:", StringComparison.Ordinal)) return ByIp(r[3..]) is { } d ? Primary(d).Mac : null;
            if (r.Contains(':') && r.Length == 17 && byMac.TryGetValue(r, out var m)) return Primary(m).Mac;
            return N.ContainsKey(r) ? r : null;
        }
        var pending = new List<(TopoNode Node, string? AutoParent, Confidence AutoConf, string AutoWhy)>();
        foreach (var e in inp.Manual)
        {
            var c = Resolve(e.Child);
            var p = Resolve(e.Parent);
            if (c is null || p is null || c == p || !N.TryGetValue(c, out var node)) continue; // device not discovered (yet)
            pending.Add((node, node.ParentId, node.Confidence, node.Why));
            node.ParentId = p;
            node.Port = e.Port;
            node.Confidence = Confidence.Manual;
            node.Why = Tr.T("ръчно зададено", "set by hand");
            node.ViaWifi = N[p].Kind == NodeKind.WifiNet;
        }

        // cycles / missing parents → root, with a warning
        foreach (var n in N.Values.Where(n => n != root))
        {
            var seen = new HashSet<string> { n.Id };
            var cur = n;
            while (cur.ParentId is not null && cur.ParentId != root.Id)
            {
                if (!N.TryGetValue(cur.ParentId, out var up) || !seen.Add(up.Id))
                {
                    res.Warnings.Add(Tr.T($"{n.Name}: връзката образува кръг или сочи към липсващ възел — показан е под шлюза.", $"{n.Name}: the link makes a loop or points to a missing node — shown under the gateway."));
                    n.ParentId = root.Id;
                    break;
                }
                cur = up;
            }
            n.ParentId ??= root.Id;
        }

        string? Anchor(string? id)
        {
            for (var guard = 0; id is not null && guard < 64; guard++)
            {
                if (!N.TryGetValue(id, out var n)) return null;
                if (n.Device is not null || n == root) return n.Id;
                id = n.ParentId;
            }
            return null;
        }
        foreach (var (node, autoParent, autoConf, autoWhy) in pending)
        {
            var a = Anchor(autoParent);
            var m = Anchor(node.ParentId);
            if (autoConf == Confidence.Confirmed && a is not null && m is not null && a != m)
                res.Warnings.Add(Tr.T($"{node.Name}: ръчно е под „{N[m].Name}“, а автоматично ({autoWhy}) излиза под „{N[a].Name}“.", $"{node.Name}: set by hand under \"{N[m].Name}\", but found automatically ({autoWhy}) under \"{N[a].Name}\"."));
        }

        // ---------- children, empty helpers ----------
        foreach (var n in N.Values.Where(n => n != root)) N[n.ParentId!].Children.Add(n);
        foreach (var empty in N.Values.Where(n => n.Kind is NodeKind.HiddenSwitch or NodeKind.Group && n.Children.Count == 0).ToList())
        {
            N[empty.ParentId!].Children.Remove(empty);
            N.Remove(empty.Id);
            res.Proposals.RemoveAll(p => p.NodeId == empty.Id);
        }
        foreach (var n in N.Values) n.Children.Sort(Order);

        foreach (var n in N.Values.Where(n => n != root && n.Device is not null || n.Kind == NodeKind.HiddenSwitch))
        {
            switch (n.Confidence)
            {
                case Confidence.Confirmed: res.Confirmed++; break;
                case Confidence.Probable: res.Probable++; break;
                default: res.Manual++; break;
            }
        }
        return res;

        void Place(TopoNode n, string parent, string? port, Confidence c, string why)
        {
            n.ParentId = parent;
            n.Port = port;
            n.Confidence = c;
            n.Why = why;
        }
    }

    /// <summary>Infrastructure first, then Wi-Fi nets, then devices by IP; gone devices last.</summary>
    private static int Order(TopoNode a, TopoNode b)
    {
        static int Rank(TopoNode n) => n.Kind switch
        {
            NodeKind.Router or NodeKind.HiddenSwitch or NodeKind.ManualNode => 0,
            NodeKind.WifiNet => 1,
            NodeKind.Group => 3,
            _ => 2,
        };
        var r = Rank(a).CompareTo(Rank(b));
        if (r != 0) return r;
        static long Ip(TopoNode n) => n.Device?.Ip is { } ip ? ip.Split('.').Aggregate(0L, (acc, p) => acc * 256 + (long.TryParse(p, out var v) ? v : 0)) : long.MaxValue;
        r = Ip(a).CompareTo(Ip(b));
        return r != 0 ? r : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
    }
}
