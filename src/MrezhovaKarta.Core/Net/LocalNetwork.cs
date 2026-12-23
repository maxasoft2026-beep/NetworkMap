using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MrezhovaKarta.Core.Net;

public sealed record Subnet(IPAddress Network, int PrefixLength)
{
    public static Subnet Parse(string cidr)
    {
        var parts = cidr.Trim().Split('/');
        var ip = IPAddress.Parse(parts[0]);
        var len = parts.Length > 1 ? int.Parse(parts[1]) : 24;
        if (ip.AddressFamily != AddressFamily.InterNetwork || len < 16 || len > 30)
            throw new FormatException(Tr.T("Поддържат се IPv4 подмрежи от /16 до /30.", "IPv4 subnets from /16 to /30 are supported."));
        return new Subnet(Mask(ip, len), len);
    }

    public static Subnet From(IPAddress ip, int prefix) => new(Mask(ip, prefix), prefix);

    private static IPAddress Mask(IPAddress ip, int len)
    {
        var v = ToUInt(ip) & (len == 0 ? 0 : uint.MaxValue << (32 - len));
        return FromUInt(v);
    }

    public IEnumerable<IPAddress> Hosts()
    {
        var start = ToUInt(Network);
        var count = 1u << (32 - PrefixLength);
        for (uint i = 1; i < count - 1; i++) yield return FromUInt(start + i);
    }

    public int HostCount => (1 << (32 - PrefixLength)) - 2;

    public bool Contains(IPAddress ip) =>
        ip.AddressFamily == AddressFamily.InterNetwork && Mask(ip, PrefixLength).Equals(Network);

    public override string ToString() => $"{Network}/{PrefixLength}";

    internal static uint ToUInt(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
    }

    internal static IPAddress FromUInt(uint v) =>
        new([(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v]);
}

public sealed record AdapterInfo(
    string Name,
    string Description,
    IPAddress Address,
    Subnet Subnet,
    IPAddress? Gateway,
    IReadOnlyList<IPAddress> Dns,
    string Mac,
    bool IsWireless,
    bool IsVirtual = false);

public static class LocalNetwork
{
    /// <summary>Finds the active adapter: up, has IPv4 + default gateway, not loopback/tunnel; prefers the lowest-metric (fastest) one.</summary>
    public static AdapterInfo? DetectActive() => DetectAll().FirstOrDefault();

    /// <summary>All real (non-virtual) active adapters, the one with the default gateway first. Universal: no subnet is assumed.</summary>
    public static List<AdapterInfo> DetectScanTargets(string? onlyName = null)
    {
        var all = DetectAll();
        if (!string.IsNullOrEmpty(onlyName)) return all.Where(a => a.Name == onlyName).ToList();
        // real adapters; one without a gateway only if its subnet is small (a second LAN), never a huge one
        var real = all.Where(a => !a.IsVirtual && (a.Gateway is not null || a.Subnet.PrefixLength >= 22)).ToList();
        return real.Count > 0 ? real : all.Where(a => a.Gateway is not null).Take(1).ToList();
    }

    public static List<AdapterInfo> DetectAll()
    {
        var list = new List<(AdapterInfo info, int score)>();
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var props = ni.GetIPProperties();
            var uni = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
            if (uni is null) continue;
            var gw = props.GatewayAddresses.Select(g => g.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            var prefix = uni.PrefixLength is >= 16 and <= 30 ? uni.PrefixLength : 24;
            var mac = MacUtil.Normalize(ni.GetPhysicalAddress().ToString()) ?? "";
            var desc = ni.Description;
            var b0 = uni.Address.GetAddressBytes();
            if (b0[0] == 169 && b0[1] == 254) continue; // link-local (APIPA): no real network behind it
            var virt = desc.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("Loopback", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("Npcap", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("Tailscale", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("ZeroTier", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("OpenVPN", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("VPN", StringComparison.OrdinalIgnoreCase)
                       || ni.NetworkInterfaceType == NetworkInterfaceType.Ppp
                       || desc.Contains("VirtualBox", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("VMware", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("WSL", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("TAP", StringComparison.OrdinalIgnoreCase)
                       || desc.Contains("WireGuard", StringComparison.OrdinalIgnoreCase);
            var info = new AdapterInfo(ni.Name, desc, uni.Address, Subnet.From(uni.Address, prefix), gw,
                props.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList(),
                mac, ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211, virt
                     || desc.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || ni.Name.StartsWith("vEthernet", StringComparison.OrdinalIgnoreCase));
            var score = (gw is null ? 0 : 100) + (virt ? 0 : 50) + (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? 10 : 0);
            list.Add((info, score));
        }
        return list.OrderByDescending(x => x.score).Select(x => x.info).ToList();
    }
}
