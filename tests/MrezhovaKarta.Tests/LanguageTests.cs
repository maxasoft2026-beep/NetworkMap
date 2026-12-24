using System.Text.RegularExpressions;
using MrezhovaKarta.Core;

namespace MrezhovaKarta.Tests;

/// <summary>English is the first language of the program: every Bulgarian text in the code needs its English pair.</summary>
public class LanguageTests
{
    private static string Src()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(d!.FullName, "MrezhovaKarta.slnx"))) d = d.Parent;
        return Path.Combine(d.FullName, "src");
    }

    [Fact]
    public void No_Bulgarian_text_without_English_pair()
    {
        string[] allowed = ["Български", "Product = ", "GeneratedRegex", "Contains(\"вероятно\""];
        var bad = Directory.GetFiles(Src(), "*.cs", SearchOption.AllDirectories).Concat(Directory.GetFiles(Src(), "*.xaml", SearchOption.AllDirectories))
            .Where(f => !Regex.IsMatch(f, @"[\\/](obj|bin|Lang)[\\/]"))
            .SelectMany(f => File.ReadLines(f).Select((l, i) => (f, i, l)))
            .Where(x => !x.l.Contains("Tr.T(") && !allowed.Any(x.l.Contains) && Regex.IsMatch(Regex.Replace(x.l, @"(^|\s)//.*", ""), "\"[^\"]*[а-яА-Я]"))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}: {x.l.Trim()}").ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Theory]
    [InlineData("en", false, "en")]
    [InlineData("en", true, "en")] // 0.5.0: English installer, but Bulgarian on the second start
    [InlineData("bg\r\n", false, "bg")]
    [InlineData("bg", true, "bg")]
    [InlineData(null, false, "en")]
    [InlineData(null, true, "bg")]
    [InlineData("xx", false, "en")]
    public void Start_language_is_the_one_from_the_installer(string? installer, bool hasData, string expected) =>
        Assert.Equal(expected, StartLanguage.Pick(installer, hasData));

    [Fact]
    public void Both_dictionaries_have_the_same_keys_and_places()
    {
        Dictionary<string, string> Read(string l) => Regex.Matches(File.ReadAllText(Path.Combine(Src(), "MrezhovaKarta.App", "Lang", l + ".xaml")), "x:Key=\"(\\w+)\"[^>]*>([^<]*)<")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        var (bg, en) = (Read("bg"), Read("en"));
        Assert.Equal(bg.Keys.Order(), en.Keys.Order());
        foreach (var k in bg.Keys)
        {
            Assert.DoesNotMatch("[а-яА-Я]", en[k]);
            Assert.Equal(Regex.Matches(bg[k], @"\{\d").Select(m => m.Value).Distinct().Order(), Regex.Matches(en[k], @"\{\d").Select(m => m.Value).Distinct().Order());
        }
    }
}
