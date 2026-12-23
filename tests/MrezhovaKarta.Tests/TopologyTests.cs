using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Routers;
using MrezhovaKarta.Core.Topology;

namespace MrezhovaKarta.Tests;

/// <summary>Stage 4 tree on a made-up network (no real addresses). ПОУКИ R4.*, R7.4, point 6 (empty configuration).</summary>
public class TopologyTests
{
    // fictional network: gateway G, managed switch S (10.0.0.4) with uplink ge1, a second switch S2 behind S/ge2,
    // devices A,B,C on S/ge3 (→ an unmanaged switch), D behind S2/ge5, an AP with two Wi-Fi clients, a hypervisor + VM
    private const string G = "02:00:00:00:00:01", S = "02:00:00:00:00:04", S2 = "02:00:00:00:00:05",
        A = "02:00:00:00:00:a1", B = "02:00:00:00:00:a2", C = "02:00:00:00:00:a3", D = "02:00:00:00:00:d1",
        Ap = "02:00:00:00:00:30", W1 = "02:00:00:00:00:71", W2 = "02:00:00:00:00:72",
        Hv = "02:00:00:00:00:52", Vm = "bc:24:11:00:00:01", Off = "02:00:00:00:00:99";

    private static Device Dev(string mac, string ip, DeviceRole role = DeviceRole.Unknown, bool online = true) =>
        new() { Mac = mac, Ip = ip, Role = role, Online = online, LastSeen = DateTime.UtcNow, ManualLink = LinkKind.Wired };

    private static List<Device> Devices() =>
    [
        Dev(G, "10.0.0.1", DeviceRole.Gateway), Dev(S, "10.0.0.4", DeviceRole.Router), Dev(S2, "10.0.0.5", DeviceRole.Switch),
        Dev(A, "10.0.0.11"), Dev(B, "10.0.0.12"), Dev(C, "10.0.0.13"), Dev(D, "10.0.0.14"),
        Dev(Ap, "10.0.0.30", DeviceRole.AccessPoint),
        new() { Mac = W1, Ip = "10.0.0.71", Online = true, ApSource = ApSource.MikroTik, ApHost = "10.0.0.30", SignalDbm = -60 },
        new() { Mac = W2, Ip = "10.0.0.72", Online = true, ApSource = ApSource.Exclusion, ApHost = "10.0.0.1" },
        Dev(Hv, "10.0.0.52", DeviceRole.Hypervisor), new() { Mac = Vm, Ip = "10.0.0.60", Online = true },
        Dev(Off, "10.0.0.99", online: false),
    ];

    private static List<RouterReadResult> Reads()
    {
        var s = new RouterReadResult { Host = "10.0.0.4" };
        void H(string mac, string port) => s.BridgeHosts.Add(new BridgeHost(mac, "10.0.0.4", port, false));
        H(G, "ge1"); H(W2, "ge1");                                        // uplink side (gateway seen there)
        H(S2, "ge2"); H(D, "ge2");                                        // the second switch and what is behind it
        H(A, "ge3"); H(B, "ge3"); H(C, "ge3");                           // three devices on one port
        H(Ap, "ge4"); H(W1, "ge4");                                       // the AP and its Wi-Fi client (must not become cable)
        H(S, "ge9"); s.BridgeHosts.Add(new BridgeHost("02:00:00:00:00:77", "10.0.0.4", "bridge", true));
        var s2 = new RouterReadResult { Host = "10.0.0.5" };
        s2.BridgeHosts.Add(new BridgeHost(G, "10.0.0.5", "ge1", false));
        s2.BridgeHosts.Add(new BridgeHost(S, "10.0.0.5", "ge1", false));
        s2.BridgeHosts.Add(new BridgeHost(D, "10.0.0.5", "ge5", false));
        var ap = new RouterReadResult { Host = "10.0.0.30" };
        ap.InterfaceSsids["wlan1"] = "test-ssid";
        ap.Clients.Add(new WifiClient(W1, "10.0.0.30", "wlan1", "test-ssid", -60, null, null));
        return [s, s2, ap];
    }

    private static TopoResult Build(IReadOnlyList<ManualEdge>? manual = null, IReadOnlyList<VirtualNode>? virt = null,
        Dictionary<string, HiddenDecision>? hidden = null) =>
        TopologyBuilder.Build(new TopologyInput
        {
            Devices = Devices(), GatewayIp = "10.0.0.1", Reads = Reads(),
            Manual = manual ?? [], Virtual = virt ?? [], Hidden = hidden ?? new(),
        });

    [Fact]
    public void Root_IsTheGateway_AndSwitchesHangByMacPortTables()
    {
        var t = Build();
        Assert.Equal(G, t.Root.Id);
        Assert.Equal(G, t.Nodes[S].ParentId);                 // nothing above S → under the gateway (guess)
        Assert.Equal(Confidence.Probable, t.Nodes[S].Confidence);
        Assert.Equal(S, t.Nodes[S2].ParentId);
        Assert.Equal("ge2", t.Nodes[S2].Port);
        Assert.Equal(Confidence.Confirmed, t.Nodes[S2].Confidence);
    }

    [Fact]
    public void T4_3_DeepestPortWins_UplinkIgnored()
    {
        var t = Build();
        Assert.Equal(S2, t.Nodes[D].ParentId);                // seen on S/ge2 (2 MACs) and S2/ge5 (1 MAC) → S2
        Assert.Equal("ge5", t.Nodes[D].Port);
        Assert.Contains("ge5", t.Nodes[D].Why);
    }

    [Fact]
    public void T4_1_ThreeDevicesOnOnePort_ProposeUnmanagedSwitch()
    {
        var t = Build();
        var h = TopologyBuilder.HiddenId(S, "ge3");
        Assert.Equal(NodeKind.HiddenSwitch, t.Nodes[h].Kind);
        Assert.Equal(S, t.Nodes[h].ParentId);
        Assert.All(new[] { A, B, C }, m => Assert.Equal(h, t.Nodes[m].ParentId));
        Assert.Single(t.Proposals, p => p.NodeId == h && p.Count == 3);

        var rejected = Build(hidden: new() { [S + "|ge3"] = new HiddenDecision(S + "|ge3", 2, null) });
        Assert.False(rejected.Nodes.ContainsKey(h));
        Assert.Equal(S, rejected.Nodes[A].ParentId);

        var confirmed = Build(hidden: new() { [S + "|ge3"] = new HiddenDecision(S + "|ge3", 1, "Суич кухня") });
        Assert.Equal("Суич кухня", confirmed.Nodes[h].Name);
        Assert.Equal(Confidence.Manual, confirmed.Nodes[h].Confidence);
        Assert.Empty(confirmed.Proposals);
    }

    [Fact]
    public void WifiClients_GoUnderTheirAp_NotOntoACablePort_AndExclusionUnderTheGatewayWifi()
    {
        var t = Build();
        Assert.Equal(S, t.Nodes[Ap].ParentId);
        Assert.Equal(TopologyBuilder.WifiId(Ap), t.Nodes[W1].ParentId);
        Assert.True(t.Nodes[W1].ViaWifi);
        Assert.Equal(Confidence.Confirmed, t.Nodes[W1].Confidence);
        Assert.Equal(TopologyBuilder.WifiId(G), t.Nodes[W2].ParentId);
        Assert.Equal(Confidence.Probable, t.Nodes[W2].Confidence);
        Assert.Contains("изключване", t.Nodes[W2].Why);
    }

    [Fact]
    public void CablePortBeatsExclusion()
    {
        // a gadget with a Wi-Fi-looking chip, "by exclusion" on the gateway's Wi-Fi, but a switch sees it on a cable port
        var devs = Devices();
        var g = new Device { Mac = "02:00:00:00:00:e1", Ip = "10.0.0.15", Online = true, ApSource = ApSource.Exclusion, ApHost = "10.0.0.1" };
        devs.Add(g);
        var reads = Reads();
        reads[0].BridgeHosts.Add(new BridgeHost(g.Mac, "10.0.0.4", "ge6", false));
        var t = TopologyBuilder.Build(new TopologyInput { Devices = devs, GatewayIp = "10.0.0.1", Reads = reads });
        Assert.Equal(S, t.Nodes[g.Mac].ParentId);
        Assert.Equal("ge6", t.Nodes[g.Mac].Port);
        Assert.False(t.Nodes[g.Mac].ViaWifi);
        Assert.Equal(TopologyBuilder.WifiId(G), t.Nodes[W2].ParentId); // a real exclusion device stays on Wi-Fi
    }

    [Fact]
    public void T7_2_EveryAccessPointHasAWifiNode_EvenEmpty()
    {
        var devs = Devices();
        devs.Add(Dev("02:00:00:00:00:31", "10.0.0.31", DeviceRole.AccessPoint));
        var t = TopologyBuilder.Build(new TopologyInput { Devices = devs, GatewayIp = "10.0.0.1", Reads = Reads() });
        var w = t.Nodes[TopologyBuilder.WifiId("02:00:00:00:00:31")];
        Assert.Empty(w.Children);
        Assert.Equal(NodeKind.WifiNet, w.Kind);
    }

    [Fact]
    public void VmUnderTheOnlyHypervisor_GoneDevicesInTheirGroup()
    {
        var t = Build();
        Assert.Equal(Hv, t.Nodes[Vm].ParentId);
        Assert.Equal(NodeKind.Vm, t.Nodes[Vm].Kind);
        Assert.Equal(TopologyBuilder.GoneGroupId, t.Nodes[Off].ParentId);
    }

    [Fact]
    public void T4_2_ManualWins_DisagreementIsAWarning_UserNodesWork()
    {
        var t = Build(
            manual: [new ManualEdge("v:poe", "ip:10.0.0.4", "ge2"), new ManualEdge(D, "v:poe", null), new ManualEdge("ip:10.0.0.12", "root", null)],
            virt: [new VirtualNode("v:poe", "PoE суич")]);
        Assert.Equal("v:poe", t.Nodes[D].ParentId);
        Assert.Equal(Confidence.Manual, t.Nodes[D].Confidence);
        Assert.Equal(S, t.Nodes["v:poe"].ParentId);
        Assert.Contains(t.Warnings, w => w.Contains("ръчно") && w.Contains("10.0.0.5") == false); // D: manual S, auto S2 → warned
        Assert.Equal(G, t.Nodes[B].ParentId);                                                      // by IP reference
        Assert.Contains(t.Warnings, w => w.StartsWith(t.Nodes[B].Name));
    }

    [Fact]
    public void ManualCycle_FallsBackToRoot_WithWarning()
    {
        var t = Build(manual: [new ManualEdge(A, B, null), new ManualEdge(B, A, null)]);
        Assert.Contains(t.Warnings, w => w.Contains("кръг"));
        Assert.All(t.Nodes.Values.Where(n => n != t.Root), n => Assert.True(t.Nodes.ContainsKey(n.ParentId!)));
    }

    [Fact]
    public void LinkedMacs_AreOneNode()
    {
        var devs = Devices();
        devs.Add(new Device { Mac = "02:00:00:00:00:a9", Ip = "10.0.0.19", Online = true, LinkedTo = A });
        var t = TopologyBuilder.Build(new TopologyInput { Devices = devs, GatewayIp = "10.0.0.1", Reads = Reads() });
        Assert.False(t.Nodes.ContainsKey("02:00:00:00:00:a9"));
        Assert.Single(t.Nodes[A].Linked);
    }

    [Fact]
    public void Point6_EmptyConfiguration_StillBuildsATree_WithGuessesMarked()
    {
        var devs = new List<Device>
        {
            new() { Mac = "02:00:00:00:10:01", Ip = "192.0.2.1", Online = true, Role = DeviceRole.Gateway },
            new() { Mac = "02:00:00:00:10:02", Ip = "192.0.2.2", Online = true },                     // random MAC → Wi-Fi guess
            new() { Mac = "00:11:22:33:44:55", Ip = "192.0.2.3", Online = true },
            new() { Mac = "02:00:00:00:10:04", Ip = "192.0.2.4", Online = true, Role = DeviceRole.AccessPoint },
        };
        var t = TopologyBuilder.Build(new TopologyInput { Devices = devs, GatewayIp = "192.0.2.1" });
        Assert.Equal("02:00:00:00:10:01", t.Root.Id);
        Assert.Equal(0, t.Confirmed);
        Assert.Equal(3, t.Probable);
        Assert.Equal("192.0.2.1".Length > 0 ? "02:00:00:00:10:01" : "", t.Nodes["00:11:22:33:44:55"].ParentId);
        Assert.Equal(TopologyBuilder.UnknownWifiId, t.Nodes["02:00:00:00:10:02"].ParentId);
        Assert.True(t.Nodes.ContainsKey(TopologyBuilder.WifiId("02:00:00:00:10:04")));
        Assert.All(t.Nodes.Values.Where(n => n.Device is not null && n != t.Root), n => Assert.False(string.IsNullOrEmpty(n.Why)));
    }

    [Fact]
    public void NoGatewayDeviceYet_RootIsAPlaceholder()
    {
        var t = TopologyBuilder.Build(new TopologyInput { Devices = [], GatewayIp = null });
        Assert.Equal(TopologyBuilder.RootFallbackId, t.Root.Id);
        Assert.Single(t.Nodes);
    }
}
