using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Discovery;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Routers;

namespace MrezhovaKarta.Tests;

/// <summary>Universal discovery (no addresses of any real network; fictional data only).</summary>
public class DiscoveryTests
{
    // ---------- profile per network (by gateway MAC) ----------
    [Fact]
    public void ProfilePerNetwork_BindSwitchCreate()
    {
        var old = AppPaths.OverrideRoot;
        AppPaths.OverrideRoot = Path.Combine(Path.GetTempPath(), "mk-prof-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = Profiles.Active();
            Assert.Null(first.GatewayMac);

            var (p1, d1) = Profiles.ForGateway("02:00:00:00:aa:01", "Мрежа A");
            Assert.Equal(Profiles.NetworkDecision.Bound, d1);            // the existing (empty) profile takes the first network
            Assert.Equal(first.Id, p1.Id);
            Assert.Equal(Profiles.NetworkDecision.Same, Profiles.ForGateway("02:00:00:00:aa:01", "x").Decision);

            var (p2, d2) = Profiles.ForGateway("02:00:00:00:bb:02", "Мрежа B");
            Assert.Equal(Profiles.NetworkDecision.Created, d2);          // another network → a clean profile
            Assert.NotEqual(p1.Id, p2.Id);
            Assert.Equal(p2.Id, Profiles.Active().Id);
            Assert.NotEqual(AppPaths.DatabaseFor(p1.Id), AppPaths.DatabaseFor(p2.Id));

            var (p3, d3) = Profiles.ForGateway("02:00:00:00:aa:01", "y");
            Assert.Equal(Profiles.NetworkDecision.SwitchTo, d3);         // back home → its own data
            Assert.Equal(p1.Id, p3.Id);
            Assert.Equal(2, Profiles.All().Count);
        }
        finally { AppPaths.OverrideRoot = old; }
    }

    // ---------- mDNS ----------
    private static byte[] Answer(params byte[][] records)
    {
        var ms = new MemoryStream();
        ms.Write([0, 0, 0x84, 0, 0, 0, 0, (byte)records.Length, 0, 0, 0, 0]);
        foreach (var r in records) ms.Write(r);
        return ms.ToArray();
    }

    private static byte[] Name(string n)
    {
        var ms = new MemoryStream();
        foreach (var l in n.Split('.')) { var b = Encoding.UTF8.GetBytes(l); ms.WriteByte((byte)b.Length); ms.Write(b); }
        ms.WriteByte(0);
        return ms.ToArray();
    }

    private static byte[] Rr(string name, int type, byte[] data) =>
        [.. Name(name), (byte)(type >> 8), (byte)type, 0, 1, 0, 0, 0, 120, (byte)(data.Length >> 8), (byte)data.Length, .. data];

    [Fact]
    public void Mdns_LearnsHostAndServices()
    {
        var from = IPAddress.Parse("10.0.0.40");
        var pkt = Answer(
            Rr("_ipp._tcp.local", DnsWire.Ptr, Name("Printer X._ipp._tcp.local")),
            Rr("printer-x.local", DnsWire.A, [10, 0, 0, 40]),
            Rr("40.0.0.10.in-addr.arpa", DnsWire.Ptr, Name("printer-x.local")),
            Rr("_services._dns-sd._udp.local", DnsWire.Ptr, Name("_ipp._tcp.local")));
        var result = new ConcurrentDictionary<IPAddress, MdnsInfo>();
        var types = new ConcurrentDictionary<string, byte>();
        Mdns.Absorb(from, DnsWire.Parse(pkt), result, types);
        Assert.Equal("printer-x", result[from].Host);
        Assert.Contains("_ipp._tcp", result[from].Services);
        Assert.Contains("_ipp._tcp.local", types.Keys);
    }

    // ---------- SSDP / UPnP ----------
    [Fact]
    public void Ssdp_ParsesResponseAndDescription()
    {
        var info = new UpnpInfo();
        Ssdp.ParseResponse("HTTP/1.1 200 OK\r\nLOCATION: http://10.0.0.1:5000/desc.xml\r\nSERVER: Linux UPnP/1.0\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n\r\n", info);
        Ssdp.ParseDescription("""
            <root xmlns="urn:schemas-upnp-org:device-1-0"><device>
              <deviceType>urn:schemas-upnp-org:device:InternetGatewayDevice:1</deviceType>
              <friendlyName>Home Router</friendlyName><manufacturer>ACME</manufacturer><modelName>R-100</modelName>
              <deviceList><device><deviceType>urn:schemas-upnp-org:device:WANDevice:1</deviceType></device></deviceList>
            </device></root>
            """, info);
        Assert.Equal("http://10.0.0.1:5000/desc.xml", info.Location);
        Assert.Equal("Home Router", info.FriendlyName);
        Assert.Contains("InternetGatewayDevice", info.DeviceTypes);
        Assert.Contains("WANDevice", info.DeviceTypes);
        var c = RoleDetector.Classify(new Device { Mac = "02:00:00:00:00:01" }, new Facts { Upnp = info });
        Assert.Equal(DeviceRole.Router, c.Role);
        Assert.Equal("Home Router", c.SelfName);
        Assert.Equal("ACME R-100", c.Model);
    }

    // ---------- MNDP ----------
    private static byte[] Tlv(int t, byte[] v) => [(byte)(t >> 8), (byte)t, (byte)(v.Length >> 8), (byte)v.Length, .. v];

    [Fact]
    public void Mndp_ParsesTlvs()
    {
        byte[] pkt = [0, 0, 0, 1,
            .. Tlv(1, [2, 0, 0, 0, 0, 0x99]), .. Tlv(5, Encoding.UTF8.GetBytes("Switch hall")), .. Tlv(7, Encoding.UTF8.GetBytes("7.1")),
            .. Tlv(8, Encoding.UTF8.GetBytes("MikroTik")), .. Tlv(12, Encoding.UTF8.GetBytes("RB-X")), .. Tlv(17, [10, 0, 0, 4])];
        var m = Mndp.Parse(pkt)!;
        Assert.Equal("02:00:00:00:00:99", m.Mac);
        Assert.Equal("Switch hall", m.Identity);
        Assert.Equal(IPAddress.Parse("10.0.0.4"), m.Ip);
        var c = RoleDetector.Classify(new Device { Mac = m.Mac! }, new Facts { Mndp = m });
        Assert.Equal(DeviceRole.Router, c.Role);
        Assert.Equal("mikrotik", c.AdapterHint);
        Assert.Equal("Switch hall", c.SelfName);
        Assert.Null(Mndp.Parse([0, 0, 0, 0])); // our own empty request
    }

    // ---------- roles from behavior ----------
    [Fact]
    public void Roles_FromPortsAndWeb_NotFromAddresses()
    {
        var dev = new Device { Mac = "02:00:00:00:00:02" };
        Assert.Equal(DeviceRole.Gateway, RoleDetector.Classify(dev, new Facts { IsGateway = true }).Role);

        var api = new PortInfo(); api.Open.Add(8728);
        var c = RoleDetector.Classify(dev, new Facts { Ports = api });
        Assert.Equal(DeviceRole.Router, c.Role);
        Assert.Equal("mikrotik", c.AdapterHint);

        var pve = new PortInfo(); pve.Open.Add(8006);
        Assert.Equal(DeviceRole.Hypervisor, RoleDetector.Classify(dev, new Facts { Ports = pve }).Role);

        var cam = new PortInfo { HttpTitle = "Web Viewer" }; cam.Open.Add(80); cam.Open.Add(554);
        Assert.Equal(DeviceRole.Unknown, RoleDetector.Classify(dev, new Facts { Ports = cam }).Role);

        var asus = new PortInfo(); asus.Open.Add(80);
        var ac = RoleDetector.Classify(new Device { Mac = "02:00:00:00:00:03", Vendor = "ASUSTek COMPUTER INC." }, new Facts { Ports = asus });
        Assert.Equal(DeviceRole.AccessPoint, ac.Role);
        Assert.Equal("asus", ac.AdapterHint);
        Assert.StartsWith("вероятно", ac.Why);

        var sw = RoleDetector.Classify(dev, new Facts { Snmp = new SnmpReader.Identity("sw-1", "ACME 24-port Gigabit Switch", "1.3.6.1.4.1.9999") });
        Assert.Equal(DeviceRole.Switch, sw.Role);
        Assert.Equal("snmp", sw.AdapterHint);
        Assert.Equal("sw-1", sw.SelfName);
    }

    [Theory]
    [InlineData("<html><head><title> Router  Login </title></head>", "Router Login")]
    [InlineData("<TITLE>a &amp; b</TITLE>", "a & b")]
    [InlineData("<p>no title</p>", null)]
    public void WebTitle(string html, string? expected) => Assert.Equal(expected, PortProbe.Title(html));

    // ---------- SNMP ----------
    [Theory]
    [InlineData("1.3.6.1.2.1.1.5.0")]
    [InlineData("1.3.6.1.2.1.17.7.1.2.2.1.2.1.2.0.0.0.0.153")]
    [InlineData("1.0.8802.1.1.2.1.4.1.1.9.0.3.1")]
    public void SnmpOidRoundTrip(string oid) => Assert.Equal(oid, Snmp.DecodeOid(Snmp.EncodeOid(oid)));

    /// <summary>A pretend managed switch on 127.0.0.1: GET + GETBULK over a small MIB.</summary>
    private sealed class FakeSwitch : IDisposable
    {
        private readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        private readonly SortedDictionary<string, (byte Tag, byte[] Raw)> _mib = new(Comparer<string>.Create(CompareOid));
        private readonly CancellationTokenSource _cts = new();
        public int Port => ((IPEndPoint)_udp.Client.LocalEndPoint!).Port;

        public FakeSwitch()
        {
            void S(string o, string v) => _mib[o] = (0x04, Encoding.UTF8.GetBytes(v));
            void I(string o, long v) => _mib[o] = (0x02, Snmp.Int(v)[2..]);
            S("1.3.6.1.2.1.1.1.0", "ACME 8-port Switch");
            _mib["1.3.6.1.2.1.1.2.0"] = (0x06, Snmp.EncodeOid("1.3.6.1.4.1.9999.1"));
            S("1.3.6.1.2.1.1.5.0", "sw-test");
            S("1.3.6.1.2.1.31.1.1.1.1.1", "ge1"); S("1.3.6.1.2.1.31.1.1.1.1.2", "ge2"); S("1.3.6.1.2.1.31.1.1.1.1.3", "ge3");
            I("1.3.6.1.2.1.17.1.4.1.2.1", 1); I("1.3.6.1.2.1.17.1.4.1.2.2", 2); I("1.3.6.1.2.1.17.1.4.1.2.3", 3);
            I("1.3.6.1.2.1.17.7.1.2.2.1.2.1.2.0.0.0.0.1", 1);   // uplink side
            I("1.3.6.1.2.1.17.7.1.2.2.1.2.1.2.0.0.0.0.2", 2);
            I("1.3.6.1.2.1.17.7.1.2.2.1.2.1.2.0.0.0.0.3", 3);
            I("1.3.6.1.2.1.17.7.1.2.2.1.2.1.2.0.0.0.0.4", 3);
            S("1.0.8802.1.1.2.1.3.7.1.3.2", "ge2");
            I("1.0.8802.1.1.2.1.4.1.1.4.0.2.1", 4);
            _mib["1.0.8802.1.1.2.1.4.1.1.5.0.2.1"] = (0x04, [2, 0, 0, 0, 0, 0x50]);
            S("1.0.8802.1.1.2.1.4.1.1.7.0.2.1", "port7");
            S("1.0.8802.1.1.2.1.4.1.1.9.0.2.1", "ap-room");
            _ = Task.Run(Loop);
        }

        private static int CompareOid(string a, string b)
        {
            var x = a.Split('.').Select(long.Parse).ToArray();
            var y = b.Split('.').Select(long.Parse).ToArray();
            for (var i = 0; i < Math.Min(x.Length, y.Length); i++) if (x[i] != y[i]) return x[i].CompareTo(y[i]);
            return x.Length.CompareTo(y.Length);
        }

        private async Task Loop()
        {
            while (!_cts.IsCancellationRequested)
            {
                UdpReceiveResult r;
                try { r = await _udp.ReceiveAsync(_cts.Token); } catch { return; }
                var req = Snmp.Decode(r.Buffer, out var pdu, 0);
                if (req is null) continue;
                var vars = new List<(string, (byte, byte[]))>();
                foreach (var (oid, _) in req.Value.Vars)
                {
                    if (pdu == 0xA0) vars.Add((oid, _mib.TryGetValue(oid, out var v) ? v : ((byte)0x80, [])));
                    else foreach (var kv in _mib.Where(k => CompareOid(k.Key, oid) > 0).Take(25)) vars.Add((kv.Key, kv.Value));
                }
                if (pdu != 0xA0 && vars.Count == 0) vars.Add((req.Value.Vars[0].Oid, (0x82, [])));
                var vbs = vars.SelectMany(v => Snmp.Tlv(0x30, [.. Snmp.Tlv(0x06, Snmp.EncodeOid(v.Item1)), .. Snmp.Tlv(v.Item2.Item1, v.Item2.Item2)])).ToArray();
                var resp = Snmp.Tlv(0x30, [.. Snmp.Int(1), .. Snmp.Tlv(0x04, Encoding.UTF8.GetBytes("public")),
                    .. Snmp.Tlv(0xA2, [.. Snmp.Int(req.Value.ReqId), .. Snmp.Int(0), .. Snmp.Int(0), .. Snmp.Tlv(0x30, vbs)])]);
                await _udp.SendAsync(resp, r.RemoteEndPoint);
            }
        }

        public void Dispose() { _cts.Cancel(); _udp.Dispose(); }
    }

    [Fact]
    public async Task SnmpReader_ReadsMacPortTableAndLldp_FromAnyBrand()
    {
        using var sw = new FakeSwitch();
        var id = await SnmpReader.IdentifyAsync(IPAddress.Loopback, "public", CancellationToken.None, sw.Port);
        Assert.Equal("sw-test", id!.Name);
        Assert.Equal("1.3.6.1.4.1.9999.1", id.ObjectId);

        var res = await SnmpReader.ReadAsync("127.0.0.1", "public", CancellationToken.None, sw.Port);
        Assert.True(res.Ok, res.Error);
        Assert.Equal("sw-test", res.Identity);
        Assert.Equal(4, res.BridgeHosts.Count);
        Assert.Equal("ge3", res.BridgeHosts.Single(b => b.Mac == "02:00:00:00:00:04").Port);
        Assert.Equal("ge1", res.BridgeHosts.Single(b => b.Mac == "02:00:00:00:00:01").Port);
        var n = Assert.Single(res.Neighbors);
        Assert.Equal("ge2", n.FromPort);
        Assert.Equal("ap-room", n.Identity);
        Assert.Equal("02:00:00:00:00:50", n.Mac);
        Assert.Equal("port7", n.RemotePort);
    }

    [Fact]
    public void BroadcastAddressOfAnySubnet()
    {
        Assert.Equal(IPAddress.Parse("10.20.30.255"), DiscoveryRunner.Broadcast(MrezhovaKarta.Core.Net.Subnet.Parse("10.20.30.0/24")));
        Assert.Equal(IPAddress.Parse("172.16.255.255"), DiscoveryRunner.Broadcast(MrezhovaKarta.Core.Net.Subnet.Parse("172.16.0.0/16")));
    }
}
