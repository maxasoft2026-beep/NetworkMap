using System.Net;
using System.Text;

namespace MrezhovaKarta.Core.Discovery;

public sealed record DnsRecord(string Name, int Type, byte[] Data, int DataOffset, string? Target, IPAddress? Address);

/// <summary>Minimal DNS wire format reader/writer (enough for mDNS answers: A, PTR, SRV, TXT).</summary>
public static class DnsWire
{
    public const int A = 1, Ptr = 12, Txt = 16, Srv = 33, Any = 255;

    public static byte[] Query(ushort id, params (string Name, int Type)[] questions)
    {
        var ms = new MemoryStream();
        ms.Write([(byte)(id >> 8), (byte)id, 0x00, 0x00, (byte)(questions.Length >> 8), (byte)questions.Length, 0, 0, 0, 0, 0, 0]);
        foreach (var (name, type) in questions)
        {
            foreach (var label in name.TrimEnd('.').Split('.'))
            {
                var lb = Encoding.UTF8.GetBytes(label);
                ms.WriteByte((byte)lb.Length);
                ms.Write(lb);
            }
            ms.WriteByte(0);
            ms.Write([(byte)(type >> 8), (byte)type, 0, 1]);
        }
        return ms.ToArray();
    }

    /// <summary>All records of all sections (answers, authority, additional).</summary>
    public static List<DnsRecord> Parse(byte[] buf)
    {
        var list = new List<DnsRecord>();
        if (buf.Length < 12) return list;
        int qd = buf[4] << 8 | buf[5];
        int rr = (buf[6] << 8 | buf[7]) + (buf[8] << 8 | buf[9]) + (buf[10] << 8 | buf[11]);
        var pos = 12;
        try
        {
            for (var i = 0; i < qd; i++) { ReadName(buf, ref pos); pos += 4; }
            for (var i = 0; i < rr && pos + 10 <= buf.Length; i++)
            {
                var name = ReadName(buf, ref pos) ?? "";
                var type = buf[pos] << 8 | buf[pos + 1];
                var len = buf[pos + 8] << 8 | buf[pos + 9];
                pos += 10;
                if (pos + len > buf.Length) break;
                string? target = null;
                IPAddress? addr = null;
                if (type == A && len == 4) addr = new IPAddress(buf.AsSpan(pos, 4));
                else if (type == Ptr) { var p = pos; target = ReadName(buf, ref p); }
                else if (type == Srv && len > 6) { var p = pos + 6; target = ReadName(buf, ref p); }
                list.Add(new DnsRecord(name.TrimEnd('.'), type, buf, pos, target?.TrimEnd('.'), addr));
                pos += len;
            }
        }
        catch (IndexOutOfRangeException) { }
        catch (ArgumentOutOfRangeException) { }
        return list;
    }

    public static string? ReadName(byte[] buf, ref int pos)
    {
        var sb = new StringBuilder();
        var jumped = false;
        var p = pos;
        for (var guard = 0; guard < 128 && p < buf.Length; guard++)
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
            sb.Append(Encoding.UTF8.GetString(buf, p, len));
            p += len;
        }
        if (!jumped) pos = p;
        return sb.ToString();
    }

    public static string ReverseName(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return $"{b[3]}.{b[2]}.{b[1]}.{b[0]}.in-addr.arpa";
    }
}
