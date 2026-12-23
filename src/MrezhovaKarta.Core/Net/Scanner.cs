using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MrezhovaKarta.Core.Net;

public sealed record Sighting(IPAddress Ip, string Mac);

public static class Scanner
{
    /// <summary>
    /// 1) Burst: a 1-byte UDP datagram (port 9, discard) + an async ping to every host. Sending anything forces Windows
    ///    to ARP for the address, so even devices that ignore ping get into the ARP table. /24 takes ≈3 s.
    /// 2) Read the Windows ARP table.
    /// 3) Known devices that did not show up get a direct SendARP (slow — Windows serializes it — so only for those few).
    /// </summary>
    public static async Task<List<Sighting>> SweepAsync(
        IReadOnlyList<Subnet> subnets, IReadOnlyList<AdapterInfo> selves, IReadOnlyCollection<string> knownIps,
        IProgress<double>? progress, CancellationToken ct)
    {
        var found = new ConcurrentDictionary<string, Sighting>(); // by IP
        var own = selves.Select(a => a.Address).ToHashSet();
        var hosts = subnets.SelectMany(s => s.Hosts()).Distinct().Where(ip => !own.Contains(ip)).ToList();

        // Big subnets go in chunks so we don't flood the LAN / exhaust sockets.
        var chunk = hosts.Count <= 1024 ? hosts.Count : 512;
        using (var udp = new UdpClient(AddressFamily.InterNetwork))
        {
            byte[] payload = [0];
            for (var i = 0; i < hosts.Count; i += chunk)
            {
                ct.ThrowIfCancellationRequested();
                var part = hosts.Skip(i).Take(chunk).ToList();
                foreach (var ip in part)
                {
                    try { udp.Send(payload, 1, new IPEndPoint(ip, 9)); } catch (SocketException) { }
                }
                await Task.WhenAll(part.Select(async ip =>
                {
                    using var p = new Ping();
                    try { await p.SendPingAsync(ip, TimeSpan.FromMilliseconds(1500), cancellationToken: ct); }
                    catch (Exception e) when (e is PingException or InvalidOperationException) { }
                }));
                progress?.Report(0.8 * Math.Min(1, (i + part.Count) / (double)hosts.Count));
            }
        }
        await Task.Delay(1200, ct); // late ARP replies

        foreach (var (ip, mac) in Arp.ReadTable())
            if (subnets.Any(s => s.Contains(ip)))
                found[ip.ToString()] = new Sighting(ip, mac);

        // Sleepy devices we already know: ask directly.
        var retry = knownIps.Where(ip => !found.ContainsKey(ip) && IPAddress.TryParse(ip, out var a) && subnets.Any(s => s.Contains(a)))
            .Select(IPAddress.Parse).ToList();
        var done = 0;
        await Parallel.ForEachAsync(retry, new ParallelOptions { MaxDegreeOfParallelism = 16, CancellationToken = ct }, (ip, _) =>
        {
            var mac = Arp.Resolve(ip);
            if (mac is not null) found[ip.ToString()] = new Sighting(ip, mac);
            progress?.Report(0.8 + 0.2 * Interlocked.Increment(ref done) / retry.Count);
            return ValueTask.CompletedTask;
        });

        foreach (var self in selves.Where(a => a.Mac.Length > 0 && subnets.Any(s => s.Contains(a.Address))))
            found[self.Address.ToString()] = new Sighting(self.Address, self.Mac);

        progress?.Report(1);
        return [.. found.Values];
    }
}
