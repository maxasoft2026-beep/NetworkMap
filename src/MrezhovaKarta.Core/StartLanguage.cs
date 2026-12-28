using System.Globalization;

namespace MrezhovaKarta.Core;

/// <summary>The language when the program has no saved UI settings yet.</summary>
public static class StartLanguage
{
    /// <param name="installer">Contents of language.txt, written by the installer; null when there is none.</param>
    /// <param name="hasData">There is data from an earlier start.</param>
    /// <param name="windows">The display language of Windows.</param>
    /// <returns>The language chosen in the installer. Without it: Bulgarian for data from a version before 0.5.0
    /// (those had no other language), otherwise the language of Windows.</returns>
    public static string Pick(string? installer, bool hasData, CultureInfo windows) =>
        Languages.Find(installer) ?? (hasData ? "bg" : Languages.For(windows));
}
