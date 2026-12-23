using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MrezhovaKarta.Core.Update;

/// <summary>
/// Тихо обновяване (правилото на MaxaSoft от 21.12.2026): при пускане, най-много веднъж на 20 часа, се чете общият файл
/// с версиите на maxasoft.app. По-новата версия се сваля на заден план, проверява се и се инсталира при затваряне.
/// Изпраща се само името и версията на програмата. Преносимата версия само проверява, и то по желание.
/// Всичко стои в {app}\update; подписът се проверява още веднъж точно преди инсталиране.
/// </summary>
public sealed class Updater(UpdaterOptions o)
{
    /// <summary>Името в versions.json и в заявката.</summary>
    public const string App = "MrezhovaKarta";
    /// <summary>Името, записано в самите файлове (ProductName).</summary>
    public const string Product = "Мрежова карта";
    public static readonly TimeSpan MinInterval = TimeSpan.FromHours(20);
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private readonly HttpClient _http = MakeClient(o);
    private readonly SemaphoreSlim _one = new(1, 1);
    private (string File, UpdateEntry Entry)? _ready;

    private string Dir => Path.Combine(o.AppDir, "update");
    private string StateFile => Path.Combine(Dir, "check.json");
    private string Marker => Path.Combine(Dir, "installing.txt");
    /// <summary>Записва го скриптът: версията, която не е тръгнала.</summary>
    private string FailedFile => Path.Combine(Dir, "failed.txt");
    private string Reopen => Path.Combine(Dir, "reopen.txt");

    /// <summary>Версията е поискана с бутона – инсталира се при изход и при изключено автоматично обновяване.</summary>
    public bool AskedByHand { get; private set; }

    /// <summary>Свалената и проверена версия, която чака затварянето на програмата.</summary>
    public string? ReadyVersion => _ready?.Entry.Version;

    public sealed class State
    {
        public DateTime LastOkUtc { get; set; }
        public string ETag { get; set; } = "";
        public string Body { get; set; } = "";
        /// <summary>Последното инсталиране на заден план (докато програмата стои до часовника).</summary>
        public DateTime LastIdleApplyUtc { get; set; }
    }

    private static HttpClient MakeClient(UpdaterOptions o)
    {
        var c = o.Handler is null ? new HttpClient() : new HttpClient(o.Handler, false);
        c.Timeout = TimeSpan.FromMinutes(15);
        c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"{App}/{Three(o.Current)}");
        return c;
    }

    public State LoadState()
    {
        try { return JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile), Json) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    private void SaveState(State s)
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(StateFile, JsonSerializer.Serialize(s)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static bool Due(State s, DateTime nowUtc) => s.LastOkUtc > nowUtc || nowUtc - s.LastOkUtc >= MinInterval;

    /// <summary>Версия, която е инсталирана, но не е тръгнала (и е върната старата), не се пробва пак сама 7 дни.</summary>
    public bool FailedRecently(string version)
    {
        try { return File.ReadAllText(FailedFile).Trim() == version && DateTime.UtcNow - File.GetLastWriteTimeUtc(FailedFile) < TimeSpan.FromDays(7); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Записът за Мрежова карта, ако е пълен, по https и по-нов от сегашната версия; иначе null.</summary>
    public static UpdateEntry? Parse(string body, Version current)
    {
        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("apps", out var apps) || !apps.TryGetProperty(App, out var e)) return null;
        var x = e.Deserialize<UpdateEntry>(Json);
        return x is not null && Version.TryParse(x.Version, out var v) && v.Build >= 0 && v.Revision < 0 && v > Three(current)
               && x.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
               && x.Sha256.Length == 64 && x.Size is > 0 and < 500_000_000 ? x : null;
    }

    private static Version Three(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    /// <summary>Тихата проверка при пускане: нищо не показва и никога не хвърля. Един опит, без повторения.</summary>
    public async Task RunQuietAsync(CancellationToken ct = default)
    {
        var s = LoadState();
        if (Due(s, DateTime.UtcNow)) { await CheckAsync(false, true, ct); return; }
        // Свалена по-рано, но неинсталирана (напр. компютърът е изключен с отворена програма) – чака затварянето.
        await _one.WaitAsync(ct);
        try
        {
            if (_ready is null && Parse(s.Body, o.Current) is { } e && !FailedRecently(e.Version)
                && await Task.Run(() => Accepted(SetupFile(e), e), ct)) _ready = (SetupFile(e), e);
        }
        catch (JsonException) { }
        finally { _one.Release(); }
    }

    /// <param name="byHand">Бутонът „Провери за обновление“: пробва и версия, която преди не е тръгнала.</param>
    /// <param name="download">false – само казва има ли по-нова (преносимата версия).</param>
    public async Task<(UpdateResult Result, string Version)> CheckAsync(bool byHand, bool download, CancellationToken ct = default)
    {
        await _one.WaitAsync(ct);
        try
        {
            AskedByHand |= byHand;
            if (_ready is { } r) return (UpdateResult.Ready, r.Entry.Version);
            var s = LoadState();
            using var q = new HttpRequestMessage(HttpMethod.Get, o.VersionsUrl);
            bool known = s.ETag.Length > 0 && s.Body.Length > 0;
            if (known) q.Headers.TryAddWithoutValidation("If-None-Match", s.ETag);
            using (var a = await _http.SendAsync(q, ct))
            {
                if (!(known && a.StatusCode == HttpStatusCode.NotModified))
                {
                    a.EnsureSuccessStatusCode();
                    s.Body = await a.Content.ReadAsStringAsync(ct);
                    s.ETag = a.Headers.ETag?.ToString() ?? "";
                }
            }
            var entry = Parse(s.Body, o.Current);
            s.LastOkUtc = DateTime.UtcNow;
            if (download) SaveState(s);                       // преносимата версия не оставя нищо
            if (entry is null) return (UpdateResult.UpToDate, "");
            if (!download) return (UpdateResult.Available, entry.Version);
            if (!byHand && FailedRecently(entry.Version)) return (UpdateResult.Available, entry.Version);
            var file = await DownloadAsync(entry, ct);
            if (file is null) return (UpdateResult.Failed, entry.Version);
            _ready = (file, entry);
            return (UpdateResult.Ready, entry.Version);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return (UpdateResult.Failed, ""); }
        finally { _one.Release(); }
    }

    /// <summary>Следващата проверка на работеща програма: след денонощие, с до 2 часа по-рано или по-късно.</summary>
    public static TimeSpan NextCheck() => TimeSpan.FromHours(24) + TimeSpan.FromMinutes(Random.Shared.Next(-120, 121));

    /// <summary>
    /// Инсталиране, докато прозорецът е скрит: най-много веднъж на 20 часа – ако не успее (напр. няма място),
    /// програмата да не се затваря и отваря отново и отново.
    /// </summary>
    public bool TryBeginIdleApply(DateTime nowUtc)
    {
        if (_ready is null) return false;
        var s = LoadState();
        if (s.LastIdleApplyUtc <= nowUtc && nowUtc - s.LastIdleApplyUtc < MinInterval) return false;
        s.LastIdleApplyUtc = nowUtc;
        SaveState(s);
        return LoadState().LastIdleApplyUtc == nowUtc;   // ако не може да се запише, не се и опитва
    }

    private string SetupFile(UpdateEntry e) => Path.Combine(Dir, $"MrezhovaKarta-Setup-{Version.Parse(e.Version)}.exe");

    private async Task<string?> DownloadAsync(UpdateEntry e, CancellationToken ct)
    {
        Directory.CreateDirectory(Dir);
        var file = SetupFile(e);
        foreach (var old in Directory.GetFiles(Dir, "MrezhovaKarta-Setup-*")) if (old != file) Delete(old);
        if (!Accepted(file, e))
        {
            var part = file + ".part";
            try
            {
                using (var a = await _http.GetAsync(e.Url, HttpCompletionOption.ResponseHeadersRead, ct))
                {
                    a.EnsureSuccessStatusCode();
                    await using var from = await a.Content.ReadAsStreamAsync(ct);
                    await using var to = File.Create(part);
                    var buf = new byte[128 * 1024];
                    long all = 0;
                    for (int n; (n = await from.ReadAsync(buf, ct)) > 0;)
                    {
                        if ((all += n) > e.Size) return null;   // по-голям от обявения – спира се веднага
                        await to.WriteAsync(buf.AsMemory(0, n), ct);
                    }
                }
                if (!Complete(part, e)) return null;
                File.Move(part, file, true);
            }
            finally { Delete(part); }
        }
        if (Accepted(file, e)) return file;
        Delete(file);
        return null;
    }

    /// <summary>Размерът и отпечатъкът са като обявените.</summary>
    public static bool Complete(string file, UpdateEntry e)
    {
        var i = new FileInfo(file);
        if (!i.Exists || i.Length != e.Size) return false;
        using var s = i.OpenRead();
        return Convert.ToHexString(SHA256.HashData(s)).Equals(e.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Името и версията, записани в самия (подписан) инсталатор, са точно обявените – стар или друг
    /// инсталатор на MaxaSoft не може да мине за нова версия на Мрежова карта.
    /// </summary>
    public static bool IsThisVersion(string file, string version)
    {
        var i = FileVersionInfo.GetVersionInfo(file);
        return i.ProductName?.Trim() == Product && Version.TryParse(version, out var v)
               && (i.FileMajorPart, i.FileMinorPart, i.FileBuildPart) == (v.Major, v.Minor, v.Build);
    }

    private bool Accepted(string file, UpdateEntry e)
    {
        try { return Complete(file, e) && o.Signed(file) && IsThisVersion(file, e.Version); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static void Delete(string f)
    {
        try { File.Delete(f); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// При затваряне: пуска помощен скрипт, който изчаква програмата, пази копие на сегашната версия, инсталира тихо
    /// и пробва новата; ако тя не тръгне, връща старата. Връща процеса на скрипта или null, ако няма какво да се прави.
    /// </summary>
    /// <param name="reopenInTray">Програмата е затворена само заради обновяването – скриптът я отваря пак, до часовника.</param>
    public Process? ApplyOnExit(bool reopenInTray = false)
    {
        if (_ready is not { } r) return null;
        _ready = null;
        try
        {
            if (!Accepted(r.File, r.Entry)) { Delete(r.File); return null; }
            Delete(Reopen);
            var ps1 = Path.Combine(Dir, "apply.ps1");
            using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream("apply.ps1")!)
            using (var to = File.Create(ps1)) from.CopyTo(to);
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory };
            foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", ps1, "-App", o.AppDir, "-Setup", r.File,
                         "-Version", r.Entry.Version, "-WaitFor", Environment.ProcessId.ToString(), "-Key", o.UninstallKey }) i.ArgumentList.Add(a);
            var p = Process.Start(i);
            if (p is not null) File.WriteAllText(Marker, p.Id.ToString());
            if (p is not null && reopenInTray) File.WriteAllText(Reopen, "--tray");
            return p;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { return null; }
    }

    /// <summary>
    /// Програмата е пусната, докато се обновява: тя трябва веднага да се затвори (иначе заключва файловете си),
    /// а скриптът я отваря сам, щом свърши.
    /// </summary>
    public bool InstallingNow()
    {
        try
        {
            if (!File.Exists(Marker) || DateTime.UtcNow - File.GetLastWriteTimeUtc(Marker) > TimeSpan.FromMinutes(15)) return false;
            using var p = Process.GetProcessById(int.Parse(File.ReadAllText(Marker)));
            if (p.HasExited || !p.ProcessName.Equals("powershell", StringComparison.OrdinalIgnoreCase)) return false;
            File.WriteAllText(Reopen, "");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException
                                       or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }
}

public enum UpdateResult { UpToDate, Available, Ready, Failed }

public sealed class UpdateEntry
{
    public string Version { get; set; } = "";
    public string Url { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
}

public sealed class UpdaterOptions
{
    public string VersionsUrl { get; init; } = "https://maxasoft.app/versions.json";
    public string AppDir { get; init; } = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    public Version Current { get; init; } = Assembly.GetExecutingAssembly().GetName().Version!;
    /// <summary>Ключът на Inno Setup (AppId от installer\MrezhovaKarta.iss).</summary>
    public string UninstallKey { get; init; } = @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{6E1A3B2C-6F2D-4A57-9D3E-8B1F5C2A7E40}_is1";
    // Само за тестовете:
    internal Func<string, bool> Signed { get; init; } = Signature.IsMaxaSoft;
    internal HttpMessageHandler? Handler { get; init; }
}
