using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MrezhovaKarta.Core;

namespace MrezhovaKarta.Tests;

/// <summary>Every Bulgarian text in the code needs its English pair, and every text is in all 21 languages.</summary>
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
        string[] allowed = ["Български", "Русский", "Product = ", "GeneratedRegex", "Contains(\"вероятно\""];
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
    [InlineData("pt_BR", false, "pt-BR")] // the names in the installer have no "-"
    [InlineData("zh_CN", true, "zh-CN")]
    [InlineData("el", false, "el")]
    [InlineData(null, false, "de")] // no installer: the language of Windows
    [InlineData("xx", false, "de")]
    [InlineData(null, true, "bg")]  // data from before 0.5.0
    public void Start_language_is_the_one_from_the_installer(string? installer, bool hasData, string expected) =>
        Assert.Equal(expected, StartLanguage.Pick(installer, hasData, CultureInfo.GetCultureInfo("de-AT")));

    [Theory]
    [InlineData("pt-PT", "pt")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("fi-FI", "en")]
    [InlineData("ja-JP", "ja")]
    public void Language_of_Windows(string windows, string expected) => Assert.Equal(expected, Languages.For(CultureInfo.GetCultureInfo(windows)));

    private static string App => Path.Combine(Src(), "MrezhovaKarta.App");

    private static Dictionary<string, string> Xaml(string l) =>
        XDocument.Load(Path.Combine(App, "Lang", l + ".xaml")).Root!.Elements()
            .ToDictionary(e => e.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))!.Value, e => e.Value);

    private static string Places(string s) => string.Join(" ", Regex.Matches(s, @"\{\d+\}").Select(m => m.Value).Distinct().Order());

    /// <summary>All Tr.T(bg, en) texts in the code, with {0}, {1}… for the values.</summary>
    private static List<(string Where, string Bg, string En)> Messages()
    {
        static string Template(ExpressionSyntax e)
        {
            if (e is LiteralExpressionSyntax l) return l.Token.ValueText;
            var n = 0;
            return string.Concat(((InterpolatedStringExpressionSyntax)e).Contents.Select(c => c is InterpolatedStringTextSyntax t ? t.TextToken.ValueText : "{" + n++ + "}"));
        }
        return Directory.GetFiles(Src(), "*.cs", SearchOption.AllDirectories).Where(f => !Regex.IsMatch(f, @"[\\/](obj|bin)[\\/]"))
            .SelectMany(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f)).GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(i => i.Expression.ToString() == "Tr.T")
                .Select(i => (Path.GetFileName(f), Template(i.ArgumentList.Arguments[0].Expression), Template(i.ArgumentList.Arguments[1].Expression)))).ToList();
    }

    [Fact]
    public void Bulgarian_and_English_have_the_same_keys_and_places()
    {
        var (bg, en) = (Xaml("bg"), Xaml("en"));
        Assert.Equal(bg.Keys.Order(), en.Keys.Order());
        foreach (var k in bg.Keys)
        {
            Assert.DoesNotMatch("[а-яА-Я]", en[k]);
            Assert.Equal(Places(bg[k]), Places(en[k]));
        }
        foreach (var (where, b, e) in Messages())
        {
            Assert.DoesNotMatch("[а-яА-Я]", e);
            Assert.True(Places(b) == Places(e), $"{where}: {e}");
        }
    }

    private static string[] OtherCodes => Languages.All.Select(l => l.Code).Where(c => c is not ("en" or "bg")).ToArray();
    public static TheoryData<string> Others => new(OtherCodes);

    [Fact]
    public void Twenty_one_languages_and_no_other_files()
    {
        Assert.Equal(21, Languages.All.Length);
        Assert.Equal(OtherCodes.Order(), Directory.GetFiles(Path.Combine(Src(), "MrezhovaKarta.Core", "i18n")).Select(Path.GetFileNameWithoutExtension).Order());
    }

    [Theory]
    [MemberData(nameof(Others))]
    public void Every_text_is_translated(string code)
    {
        var t = Translation.Load(code);
        var bad = new List<string>();
        void Check(string part, Dictionary<string, string> english, Dictionary<string, string> have)
        {
            bad.AddRange(english.Keys.Except(have.Keys).Select(k => $"{part}: missing: {k}"));
            bad.AddRange(have.Keys.Except(english.Keys).Select(k => $"{part}: not used: {k}"));
            foreach (var (k, en) in english)
            {
                if (!have.TryGetValue(k, out var s)) continue;
                if (string.IsNullOrWhiteSpace(s)) bad.Add($"{part}: empty: {k}");
                if (Places(s) != Places(en)) bad.Add($"{part}: other values: {k}");
                if (Edge(s) != Edge(en)) bad.Add($"{part}: spaces or line breaks: {k}");
                if (Regex.IsMatch(s, code == "ru" ? "[ієїґІЄЇҐ]" : "[а-яА-Я]")) bad.Add($"{part}: wrong letters: {k}");
            }
        }
        // the spaces at both ends and the number of lines
        static string Edge(string s) => $"{s.Length - s.TrimStart().Length} {s.Length - s.TrimEnd().Length} {s.Count(c => c == '\n')}";
        Check("window", Xaml("en"), t.Window);
        Check("messages", Messages().Select(m => m.En).Distinct().ToDictionary(m => m), t.Messages);
        Assert.True(bad.Count == 0, string.Join("\n", bad));
        // a forgotten English sentence: long texts are never the same in two languages
        var same = t.Window.Where(x => x.Value.Length > 25 && Xaml("en")[x.Key] == x.Value).Select(x => x.Key)
            .Concat(t.Messages.Where(x => x.Value.Length > 25 && x.Key == x.Value).Select(x => x.Key)).Where(k => !k.StartsWith("Proxmox VE")).ToList();
        Assert.True(same.Count == 0, "still English: " + string.Join("\n", same));
    }

    [Fact]
    public void Values_go_to_their_places_in_another_language()
    {
        var m = new Tr.Message(0, 0);
        m.AppendLiteral("a "); m.AppendFormatted(1.5, "0.00"); m.AppendLiteral(" {x} "); m.AppendFormatted((string?)null); m.AppendFormatted("{0}");
        Assert.Equal("a {0} {x} {1}{2}", m.Template);
        Assert.Equal($"a {1.5:0.00} {{x}} {{0}}", m.ToString());
        Assert.Equal("{0}|" + $"{1.5:0.00}", m.Fill("{2}|{0}{1}"));
    }

    [Fact]
    public void Installer_speaks_the_same_languages()
    {
        var iss = File.ReadAllText(Path.Combine(Src(), "..", "installer", "languages.iss"));
        Assert.Equal(Languages.All.Select(l => l.Code.Replace('-', '_')).Order(), Regex.Matches(iss, "(?m)^Name: \"(\\w+)\"").Select(m => m.Groups[1].Value).Order());
        foreach (var (code, _) in Languages.All)
        {
            string Text(string key) => Regex.Match(iss, $@"(?m)^{code.Replace('-', '_')}\.{key}=(.+?)\r?$").Groups[1].Value;
            Assert.Equal(code is "en" or "bg" ? Xaml(code)["AppTitle"] : Translation.Load(code).Window["AppTitle"], Text("ShownName"));
            foreach (var key in new[] { "NeedDotNet", "RemoveData" }) Assert.True(Text(key).Length > 20, $"{code}.{key}");
        }
    }
}
