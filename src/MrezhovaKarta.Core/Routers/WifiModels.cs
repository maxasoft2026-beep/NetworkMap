namespace MrezhovaKarta.Core.Routers;

public sealed record WifiClient(string Mac, string ApHost, string? Interface, string? Ssid, int? SignalDbm, string? Band, string? Ip);

/// <summary>An access-list entry on a MikroTik: "block …" (authentication=no / action=reject) or "never kick" etc.</summary>
public sealed record AccessListEntry(string Mac, string ApHost, string? Interface, bool Blocked, string? Comment);

/// <summary>Bridge host table row: which MAC is behind which port of this switch/router.</summary>
public sealed record BridgeHost(string Mac, string SwitchHost, string Port, bool Local);

/// <summary>MNDP/LLDP/CDP neighbor as seen from one device.</summary>
public sealed record Neighbor(string FromHost, string FromPort, string? Mac, string? Ip, string? Identity, string? Platform, string? RemotePort);

public sealed class RouterReadResult
{
    public required string Host { get; init; }
    public string? Version { get; set; }
    public string? Identity { get; set; }
    public List<WifiClient> Clients { get; } = [];
    public List<AccessListEntry> AccessList { get; } = [];
    public List<BridgeHost> BridgeHosts { get; } = [];
    public List<Neighbor> Neighbors { get; } = [];
    public Dictionary<string, string> InterfaceSsids { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Warnings { get; } = [];
    public string? Error { get; set; }
    public bool Ok => Error is null;
}
