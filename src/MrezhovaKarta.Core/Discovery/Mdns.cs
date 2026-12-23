using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace MrezhovaKarta.Core.Discovery;

public sealed class MdnsInfo
{
    public string? Host { get; set; }
    public HashSet<string> Services { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// mDNS / DNS-SD (Bonjour, Avahi, Chromecast, printers, IoT). Legacy unicast queries (source port ≠ 5353), so the answers
/// come straight back to us: 1) which service types exist, 2) who offers them, 3) reverse names of known IPs.
/// </summary>
public static class Mdns
{
    private static readonly IPEndPoint Group = new(IPAddress.Parse("224.0.0.251"), 5353);

    public static async Task<Dictionary<IPAddress, MdnsInfo>> QueryAsync(IEnumerable<IPAddress> localAddresses, IReadOnlyCollection<IPAddress> targets, CancellationToken ct)
    {
        var result = new ConcurrentDictionary<IPAddress, MdnsInfo>();
        await Task.WhenAll(localAddresses.Select(local => QueryOnAsync(local, targets, result, ct)));
        return new Dictionary<IPAddress, MdnsInfo>(result);
    }

    private static async Task QueryOnAsync(IPAddress local, IReadOnlyCollection<IPAddress> targets, ConcurrentDictionary<IPAddress, MdnsInfo> result, CancellationToken ct)
    {
        using var udp = new UdpClient(new IPEndPoint(local, 0));
        try { udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, local.GetAddressBytes()); } catch (SocketException) { }
        var types = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        async Task Round(IEnumerable<byte[]> packets, int listenMs)
        {
            foreach (var p in packets)
            {
                try { await udp.SendAsync(p, Group, ct); } catch (SocketException) { return; }
            }
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(listenMs);
            while (!cts.IsCancellationRequested)
            {
                UdpReceiveResult r;
                try { r = await udp.ReceiveAsync(cts.Token); }
                catch (OperationCanceledException) { break; }
                catch (SocketException) { continue; }
                Absorb(r.RemoteEndPoint.Address, DnsWire.Parse(r.Buffer), result, types);
            }
        }

        try
        {
            await Round([DnsWire.Query(1, ("_services._dns-sd._udp.local", DnsWire.Ptr))], 1500);
            await Round(types.Keys.Take(40).Select((t, i) => DnsWire.Query((ushort)(100 + i), (t, DnsWire.Ptr))), 1500);
            // reverse lookups in batches of 10 questions per packet
            var rev = targets.Chunk(10).Select((c, i) => DnsWire.Query((ushort)(1000 + i), c.Select(ip => (DnsWire.ReverseName(ip), DnsWire.Ptr)).ToArray()));
            await Round(rev, 1500);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
    }

    /// <summary>Learns host names and service types from one answer (public for tests).</summary>
    public static void Absorb(IPAddress from, List<DnsRecord> recs, ConcurrentDictionary<IPAddress, MdnsInfo> result,
        ConcurrentDictionary<string, byte>? types = null)
    {
        var info = result.GetOrAdd(from, _ => new MdnsInfo());
        foreach (var r in recs)
        {
            if (r.Type == DnsWire.A && r.Address is not null && r.Name.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
            {
                var owner = result.GetOrAdd(r.Address, _ => new MdnsInfo());
                owner.Host ??= r.Name[..^6];
            }
            else if (r.Type == DnsWire.Ptr && r.Target is not null)
            {
                if (r.Name.EndsWith(".in-addr.arpa", StringComparison.OrdinalIgnoreCase))
                {
                    var ip = FromReverse(r.Name);
                    if (ip is not null)
                        result.GetOrAdd(ip, _ => new MdnsInfo()).Host ??= r.Target.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ? r.Target[..^6] : r.Target;
                }
                else if (r.Name.Equals("_services._dns-sd._udp.local", StringComparison.OrdinalIgnoreCase))
                {
                    types?.TryAdd(r.Target, 0);
                }
                else if (r.Name.StartsWith('_'))
                {
                    info.Services.Add(StripLocal(r.Name));
                }
            }
            else if (r.Type == DnsWire.Srv && r.Target is not null && r.Name.Contains("._", StringComparison.Ordinal))
            {
                info.Services.Add(StripLocal(r.Name[(r.Name.IndexOf("._", StringComparison.Ordinal) + 1)..]));
            }
        }
        if (info.Host is null && info.Services.Count == 0) result.TryRemove(from, out _);
    }

    private static string StripLocal(string s) => s.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ? s[..^6] : s;

    private static IPAddress? FromReverse(string name)
    {
        var p = name.Split('.');
        return p.Length >= 6 && IPAddress.TryParse($"{p[3]}.{p[2]}.{p[1]}.{p[0]}", out var ip) ? ip : null;
    }
}
