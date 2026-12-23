using System.Windows;

namespace MrezhovaKarta.App;

/// <summary>Language switching: swaps the Lang/xx.xaml dictionary; all UI uses DynamicResource so it updates live.
/// Adding a language = copy Lang/en.xaml to Lang/xx.xaml and translate.</summary>
public static class Loc
{
    public static readonly (string Code, string Name)[] Languages = [("en", "English"), ("bg", "Български")];

    public static string Current { get; private set; } = "bg";

    public static void Apply(string code)
    {
        if (!Languages.Any(l => l.Code == code)) code = "en";
        var dicts = Application.Current.Resources.MergedDictionaries;
        var old = dicts.FirstOrDefault(d => d.Source?.OriginalString.StartsWith("Lang/", StringComparison.Ordinal) == true);
        var fresh = new ResourceDictionary { Source = new Uri($"Lang/{code}.xaml", UriKind.Relative) };
        if (old is not null) dicts[dicts.IndexOf(old)] = fresh;
        else dicts.Add(fresh);
        Current = code;
        MrezhovaKarta.Core.Tr.English = code != "bg";
    }

    public static string T(string key) => Application.Current.TryFindResource(key) as string ?? key;
}
