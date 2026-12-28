using System.Windows;
using MrezhovaKarta.Core;

namespace MrezhovaKarta.App;

/// <summary>Language switching: swaps the dictionary with the window texts; all UI uses DynamicResource so it updates live.
/// English and Bulgarian are Lang/xx.xaml, the other languages are i18n/xx.json in Core.</summary>
public static class Loc
{
    public static string Current { get; private set; } = "bg";

    public static void Apply(string code)
    {
        code = Languages.Find(code) ?? "en";
        var dicts = Application.Current.Resources.MergedDictionaries;
        var old = dicts.FirstOrDefault(d => d.Source?.OriginalString.StartsWith("Lang/", StringComparison.Ordinal) == true);
        var fresh = new ResourceDictionary { Source = new Uri($"Lang/{(code == "bg" ? "bg" : "en")}.xaml", UriKind.Relative) };
        if (code is not ("bg" or "en"))
            foreach (var (key, text) in Translation.Load(code).Window) fresh[key] = text;
        if (old is not null) dicts[dicts.IndexOf(old)] = fresh;
        else dicts.Add(fresh);
        Current = code;
        Tr.Use(code);
    }

    public static string T(string key) => Application.Current.TryFindResource(key) as string ?? key;
}
