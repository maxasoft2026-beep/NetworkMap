using System.Net;
using System.Runtime.InteropServices;

namespace MrezhovaKarta.Core.Net;

/// <summary>ARP without Npcap: SendARP actively asks "who has X" (works for Wi-Fi gadgets that ignore ping),
/// GetIpNetTable reads what Windows already knows.</summary>
public static class Arp
{
    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int SendARP(uint destIp, uint srcIp, byte[] macAddr, ref uint physAddrLen);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int GetIpNetTable(IntPtr pIpNetTable, ref int pdwSize, bool bOrder);

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_IPNETROW
    {
        public int dwIndex;
        public int dwPhysAddrLen;
        public byte mac0, mac1, mac2, mac3, mac4, mac5, mac6, mac7;
        public uint dwAddr;
        public int dwType; // 1 other, 2 invalid, 3 dynamic, 4 static
    }

    private static uint ToNative(IPAddress ip) => BitConverter.ToUInt32(ip.GetAddressBytes(), 0);

    /// <summary>Blocking ARP request (≈1–3 s when nobody answers). Returns normalized MAC or null.</summary>
    public static string? Resolve(IPAddress ip, IPAddress? source = null)
    {
        var buf = new byte[6];
        uint len = 6;
        var rc = SendARP(ToNative(ip), source is null ? 0 : ToNative(source), buf, ref len);
        return rc == 0 && len == 6 ? MacUtil.Normalize(MacUtil.FromBytes(buf)) : null;
    }

    public static List<(IPAddress Ip, string Mac)> ReadTable()
    {
        var result = new List<(IPAddress, string)>();
        var size = 0;
        GetIpNetTable(IntPtr.Zero, ref size, false);
        if (size <= 0) return result;
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            if (GetIpNetTable(buf, ref size, false) != 0) return result;
            var count = Marshal.ReadInt32(buf);
            var rowSize = Marshal.SizeOf<MIB_IPNETROW>();
            var ptr = buf + 4;
            for (var i = 0; i < count; i++, ptr += rowSize)
            {
                var row = Marshal.PtrToStructure<MIB_IPNETROW>(ptr);
                if (row.dwType == 2 || row.dwPhysAddrLen != 6) continue;
                var mac = MacUtil.Normalize(MacUtil.FromBytes([row.mac0, row.mac1, row.mac2, row.mac3, row.mac4, row.mac5]));
                if (mac is null || MacUtil.IsMulticast(mac)) continue;
                result.Add((new IPAddress(row.dwAddr), mac));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
        return result;
    }
}
