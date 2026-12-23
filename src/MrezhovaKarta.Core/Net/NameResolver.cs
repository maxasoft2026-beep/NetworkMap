using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MrezhovaKarta.Core.Net;

/// <summary>Reverse DNS against a chosen server (e.g. a local AdGuard/Pi-hole that knows DHCP names) and NetBIOS names.</summary>
public static class NameResolver
{
    /// <summary>PTR lookup sent directly to <paramref name="server"/>. If server is null, uses the Windows resolver.</summary>
    public static async Task<string?> ReverseDnsAsync(IPAddress ip, IPAddress? server, CancellationToken ct)
    {
        if (server is null)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(2000);
                var e = await Dns.GetHostEntryAsync(ip.ToString(), cts.Token);
                return string.IsNullOrEmpty(e.HostName) || e.HostName == ip.ToString() ? null : e.HostName;
            }
            catch { return null; }
        }

        var b = ip.GetAddressBytes();
        var qname = $"{b[3]}.{b[2]}.{b[1]}.{b[0]}.in-addr.arpa";
        var id = (ushort)Random.Shared.Next(ushort.MaxValue);
        var query = BuildQuery(id, qname, 12);
        try
        {
            using var udp = new UdpClient(server.AddressFamily);
            await udp.SendAsync(query, new IPEndPoint(server, 53), ct);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(1500);
            var res = await udp.ReceiveAsync(cts.Token);
            return ParsePtr(res.Buffer, id);
        }
        catch { return null; }
    }

    internal static byte[] BuildQuery(ushort id, string name, ushort qtype)
    {
        var ms = new MemoryStream();
        ms.Write([(byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0]);
        foreach (var label in name.Split('.'))
        {
            var lb = Encoding.ASCII.GetBytes(label);
            ms.WriteByte((byte)lb.Length);
            ms.Write(lb);
        }
        ms.WriteByte(0);
        ms.Write([(byte)(qtype >> 8), (byte)qtype, 0, 1]);
        return ms.ToArray();
    }

    internal static string? ParsePtr(byte[] buf, ushort id)
    {
        if (buf.Length < 12 || (buf[0] << 8 | buf[1]) != id) return null;
        if ((buf[3] & 0x0F) != 0) return null; // rcode
        int qd = buf[4] << 8 | buf[5], an = buf[6] << 8 | buf[7];
        var pos = 12;
        for (var i = 0; i < qd; i++) { ReadName(buf, ref pos); pos += 4; }
        for (var i = 0; i < an; i++)
        {
            ReadName(buf, ref pos);
            if (pos + 10 > buf.Length) return null;
            var type = buf[pos] << 8 | buf[pos + 1];
            var rdlen = buf[pos + 8] << 8 | buf[pos + 9];
            pos += 10;
            if (type == 12)
            {
                var p = pos;
                return ReadName(buf, ref p)?.TrimEnd('.');
            }
            pos += rdlen;
        }
        return null;
    }

    private static string? ReadName(byte[] buf, ref int pos)
    {
        var sb = new StringBuilder();
        var jumped = false;
        var p = pos;
        for (var guard = 0; guard < 64 && p < buf.Length; guard++)
        {
            var len = buf[p];
            if (len == 0) { p++; break; }
            if ((len & 0xC0) == 0xC0)
            {
                if (p + 1 >= buf.Length) return null;
                if (!jumped) pos = p + 2;
                jumped = true;
                p = (len & 0x3F) << 8 | buf[p + 1];
                continue;
            }
            p++;
            if (p + len > buf.Length) return null;
            if (sb.Length > 0) sb.Append('.');
            sb.Append(Encoding.ASCII.GetString(buf, p, len));
            p += len;
        }
        if (!jumped) pos = p;
        return sb.ToString();
    }

    /// <summary>NetBIOS node status (UDP 137) — Windows PCs, NAS, some printers.</summary>
    public static async Task<string?> NetBiosNameAsync(IPAddress ip, CancellationToken ct)
    {
        byte[] q =
        [
            0x13, 0x37, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0x20,
            0x43, 0x4B, .. Enumerable.Repeat((byte)0x41, 30), 0, 0, 0x21, 0, 1,
        ];
        try
        {
            using var udp = new UdpClient();
            await udp.SendAsync(q, new IPEndPoint(ip, 137), ct);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(800);
            var res = await udp.ReceiveAsync(cts.Token);
            var b = res.Buffer;
            if (b.Length < 57) return null;
            var count = b[56];
            for (var i = 0; i < count && 57 + i * 18 + 18 <= b.Length; i++)
            {
                var off = 57 + i * 18;
                var suffix = b[off + 15];
                var flags = b[off + 16];
                if (suffix == 0x00 && (flags & 0x80) == 0) // unique workstation name
                    return Encoding.ASCII.GetString(b, off, 15).Trim();
            }
        }
        catch { }
        return null;
    }
}
