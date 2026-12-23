namespace MrezhovaKarta.Core;

/// <summary>All user data lives under %LOCALAPPDATA%\MrezhovaKarta — never in the program folder, never in archives.</summary>
public static class AppPaths
{
    /// <summary>Another data folder (command line <c>--data-dir</c>, tests): a clean start without touching the real data.</summary>
    public static string? OverrideRoot { get; set; }

    public static string Root
    {
        get
        {
            var p = OverrideRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MrezhovaKarta");
            Directory.CreateDirectory(p);
            return p;
        }
    }

    public static string ProfilesFile => Path.Combine(Root, "profiles.json");

    public static string DatabaseFor(string profileId) => Path.Combine(Root, $"profile-{Sanitize(profileId)}.db");

    public static string LogFile => Path.Combine(Root, "log.txt");

    private static string Sanitize(string s) =>
        new(s.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());
}
