using System.Text;

namespace MrezhovaKarta.Core;

public static class MacUtil
{
    /// <summary>Normalizes any MAC spelling (AA-BB-.., aabb.ccdd.eeff, AABBCCDDEEFF) to "aa:bb:cc:dd:ee:ff". Returns null if invalid.</summary>
    public static string? Normalize(string? mac)
    {
        if (string.IsNullOrWhiteSpace(mac)) return null;
        var hex = new StringBuilder(12);
        foreach (var c in mac)
        {
            if (Uri.IsHexDigit(c)) hex.Append(char.ToLowerInvariant(c));
            else if (c is ':' or '-' or '.' or ' ') continue;
            else return null;
        }
        if (hex.Length != 12) return null;
        var s = hex.ToString();
        if (s == "000000000000" || s == "ffffffffffff") return null;
        return string.Join(':', Enumerable.Range(0, 6).Select(i => s.Substring(i * 2, 2)));
    }

    public static string FromBytes(ReadOnlySpan<byte> b) =>
        string.Join(':', b[..6].ToArray().Select(x => x.ToString("x2")));

    /// <summary>Locally administered bit set → randomized/private MAC (phones) or VM.</summary>
    public static bool IsLocallyAdministered(string mac) =>
        (Convert.ToByte(mac[..2], 16) & 0x02) != 0;

    public static bool IsMulticast(string mac) =>
        (Convert.ToByte(mac[..2], 16) & 0x01) != 0;
}
