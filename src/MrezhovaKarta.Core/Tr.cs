namespace MrezhovaKarta.Core;

/// <summary>The two languages of the messages built in code (the window texts are in Lang/*.xaml).
/// Texts already saved in the history stay in the language they were written in.</summary>
public static class Tr
{
    /// <summary>Set by the program together with the window language.</summary>
    public static bool English { get; set; }

    public static string T(string bg, string en) => English ? en : bg;
}
