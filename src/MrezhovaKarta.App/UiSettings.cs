using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using MrezhovaKarta.Core;

namespace MrezhovaKarta.App;

/// <summary>Per-user UI settings that are not tied to a network profile.</summary>
public sealed class UiSettings
{
    public string Language { get; set; } = "en";
    public bool TrayHintShown { get; set; }
    /// <summary>Once a day: ask maxasoft.app for a newer version and install it quietly while the window is hidden or on exit.</summary>
    public bool AutoUpdate { get; set; } = true;
    /// <summary>The user hid the small "support the project" row (spec 14.1: hideable forever, no pop-ups).</summary>
    public bool HideDonate { get; set; }

    /// <summary>Same method as the other MaxaSoft programs (NumPad): PayPal.me with fixed amounts or any amount.</summary>
    public const string DonateUrl = "https://paypal.me/ozdravkov";
    public static readonly int[] DonateAmounts = [2, 5, 10, 20];
    public static string DonateLink(int amount) => $"{DonateUrl}/{amount}EUR";

    public static void Open(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private static string FilePath => Path.Combine(AppPaths.Root, "ui.json");

    public static UiSettings Load()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<UiSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (JsonException) { }
        // saved at once: the next start must not have to guess the language again (0.5.0 went Bulgarian on the second start)
        var first = new UiSettings { Language = FirstLanguage() };
        try { first.Save(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return first;
    }

    private static string FirstLanguage()
    {
        string? chosen = null;
        try { chosen = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "language.txt")); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return StartLanguage.Pick(chosen, File.Exists(AppPaths.ProfilesFile), System.Globalization.CultureInfo.CurrentUICulture);
    }

    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this));

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "MrezhovaKarta";

    public static bool Autostart
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(RunName) is not null;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(RunName, $"\"{Environment.ProcessPath}\" --tray");
            else k.DeleteValue(RunName, false);
        }
    }
}
