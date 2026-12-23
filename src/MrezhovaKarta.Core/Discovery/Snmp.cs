using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MrezhovaKarta.Core.Discovery;

public readonly record struct SnmpValue(byte Tag, byte[] Raw)
{
    public bool IsError => Tag is 0x80 or 0x81 or 0x82 or 0x05;
    public string AsString() => Encoding.UTF8.GetString(Raw).TrimEnd('\0');
    public long AsInt()
    {
        long v = Raw.Length > 0 && (Raw[0] & 0x80) != 0 && Tag == 0x02 ? -1 : 0;
        foreach (var b in Raw) v = (v << 8) | b;
        return v;
    }
    public string AsOid() => Snmp.DecodeOid(Raw);
}

/// <summary>Minimal SNMP v2c client (GET / GETBULK walk), read-only. No external library.</summary>
public static class Snmp
{
    // ---------- BER ----------
    private static void Len(MemoryStream ms, int n)
    {
        if (n < 0x80) { ms.WriteByte((byte)n); return; }
        var b = BitConverter.GetBytes(n).Reverse().SkipWhile(x => x == 0).ToArray();
        ms.WriteByte((byte)(0x80 | b.Length));
        ms.Write(b);
    }

    internal static byte[] Tlv(byte tag, byte[] content)
    {
        var ms = new MemoryStream();
        ms.WriteByte(tag);
        Len(ms, content.Length);
        ms.Write(content);
        return ms.ToArray();
    }

    internal static byte[] Int(long v)
    {
        var b = new List<byte>();
        do { b.Insert(0, (byte)(v & 0xFF)); v >>= 8; } while (v != 0 && v != -1);
        if (v == 0 && (b[0] & 0x80) != 0) b.Insert(0, 0);
        return Tlv(0x02, [.. b]);
    }

    public static byte[] EncodeOid(string oid)
    {
        var arcs = oid.Trim('.').Split('.').Select(long.Parse).ToArray();
        var ms = new MemoryStream();
        ms.WriteByte((byte)(arcs[0] * 40 + arcs[1]));
        foreach (var a in arcs.Skip(2))
        {
            var stack = new Stack<byte>();
            var v = a;
            stack.Push((byte)(v & 0x7F));
            while ((v >>= 7) > 0) stack.Push((byte)(0x80 | (v & 0x7F)));
            ms.Write(stack.ToArray());
        }
        return ms.ToArray();
    }

    public static string DecodeOid(byte[] b)
    {
        if (b.Length == 0) return "";
        var parts = new List<long> { b[0] / 40, b[0] % 40 };
        long v = 0;
        for (var i = 1; i < b.Length; i++)
        {
            v = (v << 7) | (uint)(b[i] & 0x7F);
            if ((b[i] & 0x80) == 0) { parts.Add(v); v = 0; }
        }
        return string.Join('.', parts);
    }

    /// <summary>pduType: 0xA0 GET, 0xA1 GETNEXT, 0xA5 GETBULK (nonRepeaters=0, maxRepetitions in the error-index field).</summary>
    public static byte[] Encode(int reqId, string community, byte pduType, IEnumerable<string> oids, int maxRepetitions = 0)
    {
        var vbs = new MemoryStream();
        foreach (var o in oids) vbs.Write(Tlv(0x30, [.. Tlv(0x06, EncodeOid(o)), .. Tlv(0x05, [])]));
        var pdu = Tlv(pduType, [.. Int(reqId), .. Int(0), .. Int(pduType == 0xA5 ? maxRepetitions : 0), .. Tlv(0x30, vbs.ToArray())]);
        return Tlv(0x30, [.. Int(1), .. Tlv(0x04, Encoding.UTF8.GetBytes(community)), .. pdu]);
    }

    private static (byte Tag, int Start, int Len) Read(byte[] b, ref int p)
    {
        var tag = b[p++];
        int len = b[p++];
        if ((len & 0x80) != 0)
        {
            var n = len & 0x7F;
            len = 0;
            for (var i = 0; i < n; i++) len = (len << 8) | b[p++];
        }
        var start = p;
        p += len;
        return (tag, start, len);
    }

    public static (int ReqId, int Error, List<(string Oid, SnmpValue Value)> Vars)? Decode(byte[] b) => Decode(b, out _, 0xA2);

    /// <summary>Any PDU (tests use it to play a switch); <paramref name="expect"/> 0 = accept any type.</summary>
    internal static (int ReqId, int Error, List<(string Oid, SnmpValue Value)> Vars)? Decode(byte[] b, out byte pduType, byte expect)
    {
        pduType = 0;
        try
        {
            var p = 0;
            var msg = Read(b, ref p);
            p = msg.Start;
            Read(b, ref p); // version
            Read(b, ref p); // community
            var pdu = Read(b, ref p);
            pduType = pdu.Tag;
            if (expect != 0 && pdu.Tag != expect) return null;
            p = pdu.Start;
            var id = Read(b, ref p);
            var err = Read(b, ref p);
            Read(b, ref p);
            var list = Read(b, ref p);
            var vars = new List<(string, SnmpValue)>();
            var q = list.Start;
            while (q < list.Start + list.Len)
            {
                var vb = Read(b, ref q);
                var r = vb.Start;
                var oid = Read(b, ref r);
                var val = Read(b, ref r);
                vars.Add((DecodeOid(b[oid.Start..(oid.Start + oid.Len)]), new SnmpValue(val.Tag, b[val.Start..(val.Start + val.Len)])));
            }
            return ((int)new SnmpValue(0x02, b[id.Start..(id.Start + id.Len)]).AsInt(),
                (int)new SnmpValue(0x02, b[err.Start..(err.Start + err.Len)]).AsInt(), vars);
        }
        catch (IndexOutOfRangeException) { return null; }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    // ---------- transport ----------
    private static async Task<List<(string Oid, SnmpValue Value)>?> RequestAsync(IPAddress ip, string community, byte type, string[] oids,
        int maxRep, int timeoutMs, CancellationToken ct, int port = 161)
    {
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        var id = Random.Shared.Next(1, int.MaxValue);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await udp.SendAsync(Encode(id, community, type, oids, maxRep), new IPEndPoint(ip, port), ct);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeoutMs);
            try
            {
                while (true)
                {
                    var r = await udp.ReceiveAsync(cts.Token);
                    var d = Decode(r.Buffer);
                    if (d is { } ok && ok.ReqId == id) return ok.Error == 0 ? ok.Vars : [];
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
            catch (SocketException) { return null; }
        }
        return null;
    }

    public static Task<List<(string Oid, SnmpValue Value)>?> GetAsync(IPAddress ip, string community, string[] oids, CancellationToken ct, int timeoutMs = 1200, int port = 161) =>
        RequestAsync(ip, community, 0xA0, oids, 0, timeoutMs, ct, port);

    /// <summary>All rows under <paramref name="root"/> (GETBULK), at most <paramref name="max"/>.</summary>
    public static async Task<List<(string Oid, SnmpValue Value)>> WalkAsync(IPAddress ip, string community, string root, CancellationToken ct,
        int max = 5000, int port = 161)
    {
        var rows = new List<(string, SnmpValue)>();
        var next = root;
        while (rows.Count < max)
        {
            var r = await RequestAsync(ip, community, 0xA5, [next], 25, 2000, ct, port);
            if (r is null || r.Count == 0) break;
            var done = false;
            foreach (var (oid, v) in r)
            {
                if (!oid.StartsWith(root + ".", StringComparison.Ordinal) || v.Tag == 0x82) { done = true; break; }
                rows.Add((oid, v));
                next = oid;
            }
            if (done) break;
        }
        return rows;
    }
}
