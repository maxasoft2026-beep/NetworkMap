using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Routers;

namespace MrezhovaKarta.Core.Topology;

public enum NodeKind
{
    Gateway = 0,      // the root (default gateway / main router)
    Router = 1,       // router, managed switch or access point that the program knows about
    HiddenSwitch = 2, // inferred unmanaged switch (ПОУКИ R4.1)
    ManualNode = 3,   // a node the user added (PoE switch, port label…)
    WifiNet = 4,      // "Wi-Fi • <AP>" — every AP has one, even empty (R7.4)
    Device = 5,
    Vm = 6,
    Group = 7,        // e.g. "gone — position unknown now"
}

/// <summary>Spec 11.2: every link has a confidence — confirmed (table/neighbor), probable (heuristic), manual.</summary>
public enum Confidence
{
    Confirmed = 0,
    Probable = 1,
    Manual = 2,
}

public sealed class TopoNode
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public NodeKind Kind { get; set; }
    public Device? Device { get; init; }
    public string? ParentId { get; set; }
    /// <summary>Port on the parent switch (ether3…), when known.</summary>
    public string? Port { get; set; }
    public Confidence Confidence { get; set; }
    /// <summary>"Why do I think so" — shown on click (spec 11.2).</summary>
    public string Why { get; set; } = "";
    /// <summary>The link to the parent is Wi-Fi (blue dotted line).</summary>
    public bool ViaWifi { get; set; }
    public bool NameGuess { get; set; }
    public List<TopoNode> Children { get; } = [];
    /// <summary>Secondary MACs of the same box (R3.5).</summary>
    public List<Device> Linked { get; } = [];

    public bool? Online => Device is null ? null : Device.Online || Linked.Any(l => l.Online);
    public bool IsVirtualNode => Device is null;
}

public sealed record TopoProposal(string Key, string NodeId, string SwitchName, string Port, int Count);

public sealed class TopoResult
{
    public required TopoNode Root { get; init; }
    public Dictionary<string, TopoNode> Nodes { get; } = new();
    public List<string> Warnings { get; } = [];
    public List<TopoProposal> Proposals { get; } = [];
    public int Confirmed { get; set; }
    public int Probable { get; set; }
    public int Manual { get; set; }
    /// <summary>Cable positions seen in this round (persisted, used while a device is offline).</summary>
    public List<LearnedPort> Learned { get; } = [];
}

/// <summary>A manual link. Refs: a MAC, "ip:10.0.0.4", "v:&lt;id&gt;" (user node), "h:&lt;key&gt;" (inferred switch) or "root".</summary>
public sealed record ManualEdge(string Child, string Parent, string? Port);

public sealed record VirtualNode(string Id, string Name);

/// <summary>Inferred-switch decision: State 1 = confirmed, 2 = rejected; Name = user's name for it.</summary>
public sealed record HiddenDecision(string Key, int State, string? Name);

public sealed record LearnedPort(string Mac, string SwitchMac, string Port, DateTime SeenUtc);

public sealed class TopologyInput
{
    public required IReadOnlyList<Device> Devices { get; init; }
    public string? GatewayIp { get; init; }
    public IReadOnlyList<RouterConfig> Routers { get; init; } = [];
    public IReadOnlyList<RouterReadResult> Reads { get; init; } = [];
    public IReadOnlyList<ManualEdge> Manual { get; init; } = [];
    public IReadOnlyList<VirtualNode> Virtual { get; init; } = [];
    public IReadOnlyDictionary<string, HiddenDecision> Hidden { get; init; } = new Dictionary<string, HiddenDecision>();
    public IReadOnlyDictionary<string, LearnedPort> Learned { get; init; } = new Dictionary<string, LearnedPort>();
    /// <summary>Display names of routers (from settings) by host.</summary>
    public Func<string, string?>? RouterName { get; init; }
    public DateTime NowUtc { get; init; } = DateTime.UtcNow;
}
