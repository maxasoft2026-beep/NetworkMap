using System.IO.Compression;

namespace MrezhovaKarta.Core.Net;

/// <summary>MAC → vendor using the embedded Wireshark "manuf" file (supports /24, /28 and /36 prefixes).
/// An updated copy may be placed in %LOCALAPPDATA%\MrezhovaKarta\manuf(.gz) and wins over the embedded one.</summary>
public sealed class Oui
{
    private readonly Dictionary<ulong, string>[] _byLen = [new(), new(), new()]; // 24, 28, 36 bits
    private static readonly int[] Lens = [24, 28, 36];

    public static Oui Instance { get; } = Load();

    private static Oui Load()
    {
        var o = new Oui();
        try
        {
            var external = Path.Combine(AppPaths.Root, "manuf.gz");
            Stream? s = File.Exists(external) ? File.OpenRead(external)
                : typeof(Oui).Assembly.GetManifestResourceStream("MrezhovaKarta.Core.manuf.gz");
            if (s is null) return o;
            using (s)
            using (var gz = new GZipStream(s, CompressionMode.Decompress))
            using (var r = new StreamReader(gz))
            {
                o.Parse(r);
            }
        }
        catch
        {
            // vendor names are nice-to-have; never crash
        }
        return o;
    }

    internal void Parse(TextReader r)
    {
        string? line;
        while ((line = r.ReadLine()) is not null)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var cols = line.Split('\t', StringSplitOptions.TrimEntries);
            if (cols.Length < 2) continue;
            var prefix = cols[0];
            var bits = 24;
            var slash = prefix.IndexOf('/');
            if (slash > 0)
            {
                bits = int.Parse(prefix[(slash + 1)..]);
                prefix = prefix[..slash];
            }
            var idx = Array.IndexOf(Lens, bits);
            if (idx < 0) continue;
            var hex = prefix.Replace(":", "").Replace("-", "");
            if (hex.Length < 6) continue;
            hex = hex.PadRight(12, '0')[..12];
            var key = Convert.ToUInt64(hex, 16) >> (48 - bits);
            var name = cols.Length >= 3 && cols[2].Length > 0 ? cols[2] : cols[1];
            _byLen[idx][key] = name;
        }
    }

    public string? Lookup(string mac)
    {
        var hex = mac.Replace(":", "");
        if (hex.Length != 12) return null;
        var v = Convert.ToUInt64(hex, 16);
        for (var i = Lens.Length - 1; i >= 0; i--)
            if (_byLen[i].TryGetValue(v >> (48 - Lens[i]), out var n)) return n;
        return null;
    }
}
