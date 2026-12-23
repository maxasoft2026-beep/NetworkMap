using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using MrezhovaKarta.Core.Security;
using MrezhovaKarta.Core.Storage;

namespace MrezhovaKarta.Core;

/// <summary>Optional channels besides the Windows notification (spec section 8). Nothing is sent unless the user set it up.
/// Secrets (bot token, mail password) are kept only DPAPI-protected.</summary>
public sealed class NotifyConfig
{
    public string? TelegramChatId { get; set; }
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public bool SmtpSsl { get; set; } = true;
    public string? SmtpUser { get; set; }
    public string? MailFrom { get; set; }
    public string? MailTo { get; set; }
    public string? WebhookUrl { get; set; }
    /// <summary>Key device gone for longer than this → alert (ПОУКИ R2.4: IoT may need 4–11 min to come back).</summary>
    public int OfflineMinutes { get; set; } = 12;
    /// <summary>Bad signal (under −75 dBm) for longer than this → alert.</summary>
    public int BadSignalMinutes { get; set; } = 15;
}

public static class Notifier
{
    public static NotifyConfig Load(Db db) => new()
    {
        TelegramChatId = db.GetSetting("n_tg_chat"),
        SmtpHost = db.GetSetting("n_smtp_host"),
        SmtpPort = int.TryParse(db.GetSetting("n_smtp_port"), out var p) ? p : 587,
        SmtpSsl = db.GetSetting("n_smtp_ssl") != "0",
        SmtpUser = db.GetSetting("n_smtp_user"),
        MailFrom = db.GetSetting("n_mail_from"),
        MailTo = db.GetSetting("n_mail_to"),
        WebhookUrl = db.GetSetting("n_webhook"),
        OfflineMinutes = int.TryParse(db.GetSetting("offline_alert_min"), out var o) && o >= 0 ? o : 12,
        BadSignalMinutes = int.TryParse(db.GetSetting("bad_signal_min"), out var b) && b >= 0 ? b : 15,
    };

    public static void Save(Db db, NotifyConfig c)
    {
        db.SetSetting("n_tg_chat", Empty(c.TelegramChatId));
        db.SetSetting("n_smtp_host", Empty(c.SmtpHost));
        db.SetSetting("n_smtp_port", c.SmtpPort.ToString());
        db.SetSetting("n_smtp_ssl", c.SmtpSsl ? "1" : "0");
        db.SetSetting("n_smtp_user", Empty(c.SmtpUser));
        db.SetSetting("n_mail_from", Empty(c.MailFrom));
        db.SetSetting("n_mail_to", Empty(c.MailTo));
        db.SetSetting("n_webhook", Empty(c.WebhookUrl));
        db.SetSetting("offline_alert_min", c.OfflineMinutes.ToString());
        db.SetSetting("bad_signal_min", c.BadSignalMinutes.ToString());
    }

    private static string? Empty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public static void SetSecret(Db db, string key, string? value) =>
        db.SetSetting(key, string.IsNullOrEmpty(value) ? null : Convert.ToBase64String(Secrets.Protect(value)));

    public static bool HasSecret(Db db, string key) => db.GetSetting(key) is { Length: > 0 };

    private static string? Secret(Db db, string key)
    {
        var b = db.GetSetting(key);
        if (string.IsNullOrEmpty(b)) return null;
        try { return Secrets.Unprotect(Convert.FromBase64String(b)); } catch (FormatException) { return null; }
    }

    public const string TelegramTokenKey = "n_tg_token", SmtpPassKey = "n_smtp_pass";

    /// <summary>Sends to every configured channel; returns the errors (never contains secrets).</summary>
    public static async Task<List<string>> SendAsync(Db db, Alert a, CancellationToken ct)
    {
        var c = Load(db);
        var errors = new List<string>();
        var text = $"{a.Title}\n{a.Text}";
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        if (Secret(db, TelegramTokenKey) is { } tok && c.TelegramChatId is { } chat)
        {
            try
            {
                var r = await http.PostAsJsonAsync($"https://api.telegram.org/bot{tok}/sendMessage", new { chat_id = chat, text }, ct);
                if (!r.IsSuccessStatusCode) errors.Add($"Telegram: {(int)r.StatusCode}");
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { errors.Add("Telegram: " + e.GetType().Name); }
        }
        if (c.WebhookUrl is { } url)
        {
            try
            {
                var r = await http.PostAsJsonAsync(url, new { title = a.Title, text = a.Text, kind = a.Kind.ToString(), mac = a.Mac, time = DateTime.UtcNow }, ct);
                if (!r.IsSuccessStatusCode) errors.Add($"Webhook: {(int)r.StatusCode}");
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { errors.Add("Webhook: " + e.Message); }
        }
        if (c.SmtpHost is { } host && c.MailTo is { } to)
        {
            try
            {
                using var smtp = new SmtpClient(host, c.SmtpPort) { EnableSsl = c.SmtpSsl };
                if (c.SmtpUser is { } u) smtp.Credentials = new NetworkCredential(u, Secret(db, SmtpPassKey) ?? "");
                using var msg = new MailMessage(c.MailFrom ?? c.SmtpUser ?? to, to, Tr.T("Мрежова карта: ", "Network Map: ") + a.Title, a.Text);
                await smtp.SendMailAsync(msg, ct);
            }
            catch (Exception e) when (e is SmtpException or InvalidOperationException or FormatException) { errors.Add("E-mail: " + e.Message); }
        }
        return errors;
    }

    public static bool AnyChannel(Db db)
    {
        var c = Load(db);
        return (HasSecret(db, TelegramTokenKey) && c.TelegramChatId is not null) || c.WebhookUrl is not null || (c.SmtpHost is not null && c.MailTo is not null);
    }
}
