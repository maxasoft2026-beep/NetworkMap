using System.Text.RegularExpressions;

namespace MrezhovaKarta.Core;

/// <summary>Turns technical DNS names into something readable. User rules (regex → replacement) run first.</summary>
public static class NameRules
{
    public static List<(Regex Pattern, string Replacement)> UserRules { get; } = [];

    private static readonly string[] LocalSuffixes = [".lan", ".local", ".home", ".localdomain", ".home.arpa", ".fritz.box", ".router"];

    public static string? Apply(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim().TrimEnd('.');
        foreach (var (p, r) in UserRules)
            if (p.IsMatch(s)) return p.Replace(s, r);
        foreach (var suf in LocalSuffixes)
            if (s.EndsWith(suf, StringComparison.OrdinalIgnoreCase)) { s = s[..^suf.Length]; break; }
        return s;
    }

    /// <summary>Parses lines "regex => replacement".</summary>
    public static void Load(string? text)
    {
        UserRules.Clear();
        if (string.IsNullOrWhiteSpace(text)) return;
        foreach (var line in text.Split('\n'))
        {
            var i = line.IndexOf("=>", StringComparison.Ordinal);
            if (i <= 0) continue;
            try
            {
                UserRules.Add((new Regex(line[..i].Trim(), RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(50)), line[(i + 2)..].Trim()));
            }
            catch (ArgumentException) { }
        }
    }
}
