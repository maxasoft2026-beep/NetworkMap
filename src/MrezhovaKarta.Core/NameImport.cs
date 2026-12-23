using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using ExcelDataReader;

namespace MrezhovaKarta.Core;

public sealed record SheetData(string Name, List<List<string>> Rows);

/// <param name="Uncertain">The same name is also written next to other MACs (typical for rows copied down in Excel) — check it.</param>
public sealed record NameCandidate(string Mac, string Name, string? Ip, string Sheet, int Row, bool Uncertain);

/// <summary>Finds "MAC → name" in arbitrary spreadsheets (spec section 7). Columns are detected by content.
/// Password / user / cloud-ID columns are never read into the result.</summary>
public static partial class NameImport
{
    [GeneratedRegex(@"парол|password|passw|pass\b|pwd|потреб|user|login|логин|cloud|port|порт|статус|status|serial|сериен", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenHeader();

    [GeneratedRegex(@"\bиме\b|name|наимен|описан|устройств|device|label", RegexOptions.IgnoreCase)]
    private static partial Regex NameHeader();

    [GeneratedRegex(@"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}")]
    private static partial Regex IpStart();

    // ---------- reading files ----------
    public static List<SheetData> ReadFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        // Excel keeps its files locked while open → share read/write.
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (ext is ".csv" or ".txt") return [ReadCsv(fs, Path.GetFileName(path))];

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); // old .xls uses code pages (cp1251)
        using var reader = ExcelReaderFactory.CreateReader(fs);
        var sheets = new List<SheetData>();
        do
        {
            var rows = new List<List<string>>();
            while (reader.Read())
            {
                var row = new List<string>(reader.FieldCount);
                for (var c = 0; c < reader.FieldCount; c++) row.Add(CellText(reader.GetValue(c)));
                rows.Add(row);
            }
            sheets.Add(new SheetData(reader.Name, rows));
        } while (reader.NextResult());
        return sheets;
    }

    private static string CellText(object? v) => v switch
    {
        null => "",
        double d => d.ToString("G", CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        _ => v.ToString()?.Trim() ?? "",
    };

    private static SheetData ReadCsv(Stream s, string name)
    {
        using var r = new StreamReader(s, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var rows = new List<List<string>>();
        string? line;
        while ((line = r.ReadLine()) is not null)
        {
            var sep = line.Contains(';') ? ';' : line.Contains('\t') ? '\t' : ',';
            rows.Add(line.Split(sep).Select(x => x.Trim().Trim('"')).ToList());
        }
        return new SheetData(name, rows);
    }

    // ---------- extraction ----------
    public static List<NameCandidate> Extract(IEnumerable<SheetData> sheets)
    {
        var all = new List<(NameCandidate C, int Filled)>();
        foreach (var sh in sheets) all.AddRange(ExtractSheet(sh));

        // How many different MACs carry exactly this name? >1 means "copied down" filler or ambiguous.
        var macsPerName = all.GroupBy(x => x.C.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(x => x.C.Mac).Distinct().Count(), StringComparer.OrdinalIgnoreCase);

        return all.GroupBy(x => x.C.Mac)
            .Select(g => g
                .OrderBy(x => macsPerName[x.C.Name] > 1 ? 1 : 0) // unique names first
                .ThenByDescending(x => x.Filled)                  // then the most complete row
                .ThenBy(x => x.C.Row)                             // then the first one
                .First())
            .Select(x => x.C with { Uncertain = macsPerName[x.C.Name] > 1 })
            .OrderBy(c => c.Sheet).ThenBy(c => c.Row)
            .ToList();
    }

    private static IEnumerable<(NameCandidate, int)> ExtractSheet(SheetData sh)
    {
        var rows = sh.Rows;
        if (rows.Count == 0) yield break;
        var width = rows.Max(r => r.Count);
        string Cell(int r, int c) => c < rows[r].Count ? rows[r][c] : "";

        // MAC column = the one where most cells are exactly a MAC address
        var macCounts = Enumerable.Range(0, width).Select(c => rows.Count(r => r.Count > c && MacUtil.Normalize(r[c]) is not null)).ToList();
        var macCol = macCounts.IndexOf(macCounts.Max());
        if (macCounts[macCol] < 1) yield break;

        // Header = first row without a MAC in the MAC column that has ≥2 texts
        var headerRow = Enumerable.Range(0, rows.Count)
            .FirstOrDefault(r => MacUtil.Normalize(Cell(r, macCol)) is null && rows[r].Count(x => x.Length > 0) >= 2, -1);
        string Header(int c) => headerRow >= 0 ? Cell(headerRow, c) : "";

        var macRows = Enumerable.Range(0, rows.Count).Where(r => MacUtil.Normalize(Cell(r, macCol)) is not null).ToList();
        var forbidden = Enumerable.Range(0, width).Where(c => ForbiddenHeader().IsMatch(Header(c))).ToHashSet();
        bool IsIpCol(int c) => macRows.Count(r => IpStart().IsMatch(Cell(r, c))) * 2 >= macRows.Count;
        var ipCol = Enumerable.Range(0, width).FirstOrDefault(c => c != macCol && IsIpCol(c), -1);

        static bool Texty(string s) => s.Any(char.IsLetter) && MacUtil.Normalize(s) is null && !IpStart().IsMatch(s);
        var nameCol = Enumerable.Range(0, width)
            .Where(c => c != macCol && c != ipCol && !forbidden.Contains(c))
            .Select(c => (c, score: macRows.Count(r => Texty(Cell(r, c))) + (NameHeader().IsMatch(Header(c)) ? 1000 : 0)))
            .Where(x => x.score > 0)
            .OrderByDescending(x => x.score).ThenBy(x => x.c)
            .Select(x => (int?)x.c).FirstOrDefault();
        if (nameCol is null) yield break;

        foreach (var r in macRows)
        {
            var name = Cell(r, nameCol.Value).Trim();
            if (!Texty(name)) continue;
            var ipText = ipCol >= 0 ? Cell(r, ipCol) : "";
            var ipMatch = IpStart().Match(ipText);
            string? ip = ipMatch.Success && IPAddress.TryParse(ipMatch.Value, out _) ? ipMatch.Value : null;
            var filled = rows[r].Count(x => x.Length > 0);
            yield return (new NameCandidate(MacUtil.Normalize(Cell(r, macCol))!, name, ip, sh.Name, r + 1, false), filled);
        }
    }

    /// <summary>Writes the chosen names as "imported names" (a manual name in the program still wins).
    /// MACs never seen in the network are kept aside and applied when the device appears — they do not create
    /// phantom "gone" devices.</summary>
    public static (int Applied, int Pending) Apply(Inventory inv, IEnumerable<NameCandidate> chosen)
    {
        var changed = new List<Models.Device>();
        var pending = 0;
        foreach (var c in chosen)
        {
            if (inv.Get(c.Mac) is { } d)
            {
                d.ImportedName = c.Name;
                changed.Add(d);
            }
            else
            {
                inv.SetPendingName(c.Mac, c.Name);
                pending++;
            }
        }
        inv.UpdateMany(changed);
        return (changed.Count, pending);
    }
}
