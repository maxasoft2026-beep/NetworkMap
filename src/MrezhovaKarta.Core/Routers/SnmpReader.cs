using System.Net;
using MrezhovaKarta.Core.Discovery;

namespace MrezhovaKarta.Core.Routers;

/// <summary>Any managed switch / router / AP that speaks SNMP (spec 11.1): MAC→port tables and LLDP neighbors. Read-only.</summary>
public static class SnmpReader
{
    public const string SysDescr = "1.3.6.1.2.1.1.1.0", SysObjectId = "1.3.6.1.2.1.1.2.0", SysName = "1.3.6.1.2.1.1.5.0";
    private const string Dot1dBasePortIfIndex = "1.3.6.1.2.1.17.1.4.1.2";
    private const string Dot1dTpFdbPort = "1.3.6.1.2.1.17.4.3.1.2";
    private const string Dot1dTpFdbStatus = "1.3.6.1.2.1.17.4.3.1.3";
    private const string Dot1qTpFdbPort = "1.3.6.1.2.1.17.7.1.2.2.1.2";
    private const string IfName = "1.3.6.1.2.1.31.1.1.1.1";
    private const string IfDescr = "1.3.6.1.2.1.2.2.1.2";
    private const string LldpLocPortId = "1.0.8802.1.1.2.1.3.7.1.3";
    private const string LldpRemChassisSubtype = "1.0.8802.1.1.2.1.4.1.1.4";
    private const string LldpRemChassisId = "1.0.8802.1.1.2.1.4.1.1.5";
    private const string LldpRemPortId = "1.0.8802.1.1.2.1.4.1.1.7";
    private const string LldpRemSysName = "1.0.8802.1.1.2.1.4.1.1.9";

    public sealed record Identity(string? Name, string? Descr, string? ObjectId);

    /// <summary>Does the device answer SNMP with this community? (used by discovery; ~1 s when nobody answers)</summary>
    public static async Task<Identity?> IdentifyAsync(IPAddress ip, string community, CancellationToken ct, int port = 161)
    {
        var r = await Snmp.GetAsync(ip, community, [SysName, SysDescr, SysObjectId], ct, 1000, port);
        if (r is null || r.Count == 0) return null;
        string? V(string oid) => r.FirstOrDefault(x => x.Oid == oid) is var x && x.Oid is not null && !x.Value.IsError
            ? (oid == SysObjectId ? x.Value.AsOid() : x.Value.AsString()) : null;
        return new Identity(V(SysName), V(SysDescr), V(SysObjectId));
    }

    public static async Task<RouterReadResult> ReadAsync(string host, string community, CancellationToken ct, int port = 161)
    {
        var res = new RouterReadResult { Host = host };
        if (!IPAddress.TryParse(host, out var ip)) { res.Error = Tr.T($"{host}: невалиден адрес.", $"{host}: invalid address."); return res; }
        try
        {
            var id = await IdentifyAsync(ip, community, ct, port);
            if (id is null) { res.Error = Tr.T($"{host}: няма SNMP отговор (общност „{community}“).", $"{host}: no SNMP answer (community \"{community}\")."); return res; }
            res.Identity = id.Name;
            res.Version = id.Descr;

            // port names: bridge port → ifIndex → ifName (or ifDescr)
            var ifNames = new Dictionary<long, string>();
            foreach (var (oid, v) in await Snmp.WalkAsync(ip, community, IfName, ct, 2000, port)) ifNames[Last(oid)] = v.AsString();
            if (ifNames.Count == 0)
                foreach (var (oid, v) in await Snmp.WalkAsync(ip, community, IfDescr, ct, 2000, port)) ifNames[Last(oid)] = v.AsString();
            var basePort = new Dictionary<long, long>();
            foreach (var (oid, v) in await Snmp.WalkAsync(ip, community, Dot1dBasePortIfIndex, ct, 2000, port)) basePort[Last(oid)] = v.AsInt();
            string PortName(long bridgePort) =>
                basePort.TryGetValue(bridgePort, out var ifi) && ifNames.TryGetValue(ifi, out var n) ? n : $"port {bridgePort}";

            // MAC → port: Q-BRIDGE (VLAN aware) first, then plain BRIDGE-MIB
            var seen = new HashSet<string>();
            foreach (var (oid, v) in await Snmp.WalkAsync(ip, community, Dot1qTpFdbPort, ct, 8000, port))
            {
                var mac = MacFromIndex(oid, 6);
                var p = v.AsInt();
                if (mac is null || p <= 0 || !seen.Add(mac + "|" + p)) continue;
                res.BridgeHosts.Add(new BridgeHost(mac, host, PortName(p), false));
            }
            if (res.BridgeHosts.Count == 0)
            {
                var self = new HashSet<string>();
                foreach (var (oid, v) in await Snmp.WalkAsync(ip, community, Dot1dTpFdbStatus, ct, 8000, port))
                    if (v.AsInt() == 4 && MacFromIndex(oid, 6) is { } m) self.Add(m); // 4 = self
                foreach (var (oid, v) in await Snmp.WalkAsync(ip, community, Dot1dTpFdbPort, ct, 8000, port))
                {
                    var mac = MacFromIndex(oid, 6);
                    var p = v.AsInt();
                    if (mac is null || p <= 0) continue;
                    res.BridgeHosts.Add(new BridgeHost(mac, host, PortName(p), self.Contains(mac)));
                }
            }

            // LLDP neighbors
            var locPort = new Dictionary<long, string>();
            foreach (var (oid, v) in await Snmp.WalkAsync(ip, community, LldpLocPortId, ct, 500, port)) locPort[Last(oid)] = v.AsString();
            var sub = (await Snmp.WalkAsync(ip, community, LldpRemChassisSubtype, ct, 500, port)).ToDictionary(x => Tail(x.Oid, 3), x => x.Value.AsInt());
            var chassis = (await Snmp.WalkAsync(ip, community, LldpRemChassisId, ct, 500, port)).ToDictionary(x => Tail(x.Oid, 3), x => x.Value);
            var rport = (await Snmp.WalkAsync(ip, community, LldpRemPortId, ct, 500, port)).ToDictionary(x => Tail(x.Oid, 3), x => x.Value.AsString());
            foreach (var (oid, v) in await Snmp.WalkAsync(ip, community, LldpRemSysName, ct, 500, port))
            {
                var key = Tail(oid, 3);
                var localPortNum = long.Parse(key.Split('.')[1]);
                var mac = sub.GetValueOrDefault(key) == 4 && chassis.TryGetValue(key, out var c) && c.Raw.Length == 6
                    ? MacUtil.Normalize(MacUtil.FromBytes(c.Raw)) : null;
                res.Neighbors.Add(new Neighbor(host, locPort.GetValueOrDefault(localPortNum) ?? PortName(localPortNum), mac, null,
                    v.AsString(), "LLDP", rport.GetValueOrDefault(key)));
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { res.Error = Tr.T($"{host}: SNMP таймаут.", $"{host}: SNMP timeout."); }
        catch (Exception e) when (e is System.Net.Sockets.SocketException or FormatException) { res.Error = $"{host}: {e.Message}"; }
        return res;
    }

    private static long Last(string oid) => long.Parse(oid[(oid.LastIndexOf('.') + 1)..]);

    private static string Tail(string oid, int n) => string.Join('.', oid.Split('.')[^n..]);

    /// <summary>The last six arcs of the index are the MAC bytes.</summary>
    public static string? MacFromIndex(string oid, int n)
    {
        var p = oid.Split('.');
        if (p.Length < n) return null;
        try { return MacUtil.Normalize(MacUtil.FromBytes(p[^n..].Select(byte.Parse).ToArray())); }
        catch (FormatException) { return null; }
        catch (OverflowException) { return null; }
    }
}
