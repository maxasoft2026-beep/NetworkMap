namespace MrezhovaKarta.Core.Models;

public enum LinkKind
{
    Unknown = 0,
    Wired = 1,
    WiFi = 2,
    Virtual = 3,
}

/// <summary>Role found from behavior and protocols (gateway, MNDP/LLDP/CDP, SNMP, UPnP, management ports) — never from a list of addresses.</summary>
public enum DeviceRole
{
    Unknown = 0,
    Gateway = 1,
    Router = 2,
    Switch = 3,
    AccessPoint = 4,
    Hypervisor = 5,
}

/// <summary>Where the "which access point" answer came from.</summary>
public enum ApSource
{
    None = 0,
    MikroTik = 1,
    Asus = 2,
    Exclusion = 3, // "засечено по изключване"
}

/// <summary>One physical/virtual network device, identified by MAC (never by IP).</summary>
public sealed class Device
{
    public required string Mac { get; init; }          // normalized "aa:bb:cc:dd:ee:ff"
    public string? Ip { get; set; }
    public string? DnsName { get; set; }
    public string? NetBiosName { get; set; }
    public string? Vendor { get; set; }

    public string? ManualName { get; set; }
    public string? ImportedName { get; set; }
    /// <summary>Real name from an integration matched by MAC (e.g. Home Assistant device registry) — ПОУКИ R3.3.</summary>
    public string? IntegrationName { get; set; }
    public string? IntegrationSource { get; set; }
    /// <summary>MAC of the primary device when this MAC is a second interface of the same box (camera's Wi-Fi module) — R3.5.</summary>
    public string? LinkedTo { get; set; }

    // ---- discovered facts (universal discovery: mDNS, SSDP/UPnP, MNDP, SNMP, management ports) ----
    public string? MdnsName { get; set; }
    /// <summary>Name the device gives itself: UPnP friendlyName, MikroTik identity (MNDP), SNMP sysName.</summary>
    public string? SelfName { get; set; }
    public string? SelfNameSource { get; set; }
    /// <summary>Manufacturer / model / OS the device reports (UPnP, MNDP, SNMP sysDescr, web page title).</summary>
    public string? Model { get; set; }
    public DeviceRole Role { get; set; }
    public string? RoleWhy { get; set; }
    /// <summary>Suggested reader module ("mikrotik", "asus", "snmp"…), chosen automatically from what was found.</summary>
    public string? AdapterHint { get; set; }
    /// <summary>Found services: "tcp/80", "mdns/_printer._tcp", "upnp/InternetGatewayDevice", "snmp", "mndp"… (comma separated).</summary>
    public string? Services { get; set; }
    public LinkKind ManualLink { get; set; }
    public string? Note { get; set; }
    public bool IsKey { get; set; }
    public bool NoPing { get; set; }

    public DateTime FirstSeen { get; set; }
    public DateTime LastSeen { get; set; }
    public bool Online { get; set; }
    public bool InBaseline { get; set; } // part of the very first scan → never flagged as NEW

    // Wi-Fi association — CURRENT only (ПОУКИ R1.3): cleared when the device is missing from a successfully read AP table.
    // Exception (R1.4): if that AP could not be read this round, the association is kept and ApStale = true.
    public string? ApHost { get; set; }
    /// <summary>The AP it was not long ago (history only, never shown as the current one).</summary>
    public string? LastApHost { get; set; }
    /// <summary>The current AP could not be read in the last round — data is from <see cref="ApSeen"/>.</summary>
    public bool ApStale { get; set; }
    public ApSource ApSource { get; set; }
    public string? ApInterface { get; set; }
    public string? Ssid { get; set; }
    public int? SignalDbm { get; set; }
    public DateTime? ApSeen { get; set; }
    public bool EverSeenOnWifiTable { get; set; }

    /// <summary>Last successful/failed ping time for key devices.</summary>
    public DateTime? LastPing { get; set; }
    public double? LastRttMs { get; set; }

    public bool IsNew(DateTime nowUtc) => !InBaseline && nowUtc - FirstSeen < TimeSpan.FromHours(24);
}
