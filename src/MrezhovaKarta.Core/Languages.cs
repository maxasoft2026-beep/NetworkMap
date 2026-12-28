using System.Globalization;

namespace MrezhovaKarta.Core;

public static class Languages
{
    /// <summary>Code and name in the language itself, in the order of the menu. The window texts of "en" and "bg" are in
    /// Lang/*.xaml of the program, the other languages are in i18n/*.json.</summary>
    public static readonly (string Code, string Name)[] All =
    [
        ("en", "English"), ("bg", "Български"), ("de", "Deutsch"), ("fr", "Français"), ("es", "Español"), ("it", "Italiano"), ("pt", "Português"),
        ("pt-BR", "Português (Brasil)"), ("nl", "Nederlands"), ("pl", "Polski"), ("cs", "Čeština"), ("hu", "Magyar"), ("ro", "Română"), ("ru", "Русский"),
        ("el", "Ελληνικά"), ("tr", "Türkçe"), ("sv", "Svenska"), ("ja", "日本語"), ("ko", "한국어"), ("zh-CN", "简体中文"), ("id", "Bahasa Indonesia"),
    ];

    /// <summary>The code as it is written in <see cref="All"/> (the installer writes pt_BR and zh_CN), or null for an unknown one.</summary>
    public static string? Find(string? code)
    {
        code = code?.Trim().Replace('_', '-');
        return All.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase)).Code;
    }

    /// <summary>The language of Windows, if the program has it; otherwise English.</summary>
    public static string For(CultureInfo c)
    {
        for (; c.Name.Length > 0; c = c.Parent)
            if (Find(c.Name) is { } code) return code;
        return "en";
    }
}
