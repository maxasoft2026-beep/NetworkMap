using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MrezhovaKarta.Core.Discovery;

public sealed record MndpInfo(string? Mac, string? Identity, string? Version, string? Platform, string? Board, IPAddress? Ip, string? Interface);

/// <summary>
/// MikroTik Neighbor Discovery (UDP 5678): devices answer a discovery request with identity, board, version and IP.
/// Only listening and an empty request are sent; nothing is changed.
/// </summary>
public static class Mndp
{
    public const int Port = 5678;

    /// <summary>Devices answer with a broadcast to port 5678 (not to our source port), so we listen on 5678 itself.</summary>
    public static async Task<List<MndpInfo>> DiscoverAsync(IEnumerable<(IPAddress Local, IPAddress Broadcast)> adapters, CancellationToken ct)
    {
        var bag = new ConcurrentDictionary<string, MndpInfo>();
        try
        {
            using var udp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
            for (var i = 0; i < 2; i++)
            {
                foreach (var (_, broadcast) in adapters) await udp.SendAsync(new byte[4], new IPEndPoint(broadcast, Port), ct);
                await udp.SendAsync(new byte[4], new IPEndPoint(IPAddress.Broadcast, Port), ct);
            }
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(2500);
            while (!cts.IsCancellationRequested)
            {
                UdpReceiveResult r;
                try { r = await udp.ReceiveAsync(cts.Token); }
                catch (OperationCanceledException) { break; }
                catch (SocketException) { continue; }
                if (Parse(r.Buffer, r.RemoteEndPoint.Address) is { } info)
                    bag[info.Mac ?? r.RemoteEndPoint.Address.ToString()] = info;
            }
        }
        catch (SocketException) { }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        return [.. bag.Values];
    }

    /// <summary>Header (4 bytes) + TLVs: type(2) length(2) value. 1 MAC, 5 identity, 7 version, 8 platform, 12 board,
    /// 16 interface name, 17 IPv4.</summary>
    public static MndpInfo? Parse(byte[] b, IPAddress? from = null)
    {
        if (b.Length < 8) return null;
        string? mac = null, id = null, ver = null, plat = null, board = null, iface = null;
        IPAddress? ip = null;
        var p = 4;
        while (p + 4 <= b.Length)
        {
            var type = b[p] << 8 | b[p + 1];
            var len = b[p + 2] << 8 | b[p + 3];
            p += 4;
            if (p + len > b.Length) break;
            var v = b.AsSpan(p, len);
            switch (type)
            {
                case 1 when len == 6: mac = MacUtil.Normalize(MacUtil.FromBytes(v)); break;
                case 5: id = Str(v); break;
                case 7: ver = Str(v); break;
                case 8: plat = Str(v); break;
                case 12: board = Str(v); break;
                case 16: iface = Str(v); break;
                case 17 when len == 4: ip = new IPAddress(v); break;
            }
            p += len;
        }
        if (mac is null && id is null) return null;
        return new MndpInfo(mac, id, ver, plat, board, ip ?? from, iface);
    }

    private static string? Str(ReadOnlySpan<byte> v)
    {
        var s = Encoding.UTF8.GetString(v).Trim('\0', ' ');
        return s.Length == 0 ? null : s;
    }
}
