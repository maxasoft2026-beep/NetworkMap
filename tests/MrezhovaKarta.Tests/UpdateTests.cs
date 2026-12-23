using System.Net;
using System.Security.Cryptography;
using MrezhovaKarta.Core.Update;

namespace MrezhovaKarta.Tests;

/// <summary>Тихото обновяване – без интернет: отговорите на сайта са от теста.</summary>
public sealed class UpdateTests : IDisposable
{
    private readonly string _d = Directory.CreateTempSubdirectory("mv_upd_").FullName;
    public void Dispose() => Directory.Delete(_d, true);

    private sealed class Site(Func<HttpRequestMessage, HttpResponseMessage> f) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        { Asked.Add(r.RequestUri + " | " + r.Headers.UserAgent + " | " + r.Headers.IfNoneMatch); return Task.FromResult(f(r)); }
    }

    // Истински файл с име и версия в него: самата MrezhovaKarta.Core.dll (Product = Мрежова карта).
    private static readonly string Real = typeof(Updater).Assembly.Location;
    private static readonly byte[] Bytes = File.ReadAllBytes(Real);
    private static readonly string Ver = typeof(Updater).Assembly.GetName().Version!.ToString(3);
    private static readonly Version Older = new(0, 1, 0);

    private static string Body(string? version = null, string? sha = null, long? size = null, string url = "https://x.test/s.exe", string app = "MrezhovaKarta") =>
        $$$"""{"apps":{"{{{app}}}":{"version":"{{{version ?? Ver}}}","url":"{{{url}}}","sha256":"{{{sha ?? Convert.ToHexString(SHA256.HashData(Bytes))}}}","size":{{{size ?? Bytes.Length}}} } } }""";

    private (Updater U, Site S) Make(string body, byte[]? file = null, Func<string, bool>? signed = null, Version? current = null)
    {
        var s = new Site(r =>
        {
            if (r.RequestUri!.AbsolutePath != "/versions.json") return new(HttpStatusCode.OK) { Content = new ByteArrayContent(file ?? Bytes) };
            if (r.Headers.IfNoneMatch.Count > 0) return new(HttpStatusCode.NotModified);
            return new(HttpStatusCode.OK) { Content = new StringContent(body), Headers = { ETag = new("\"a\"") } };
        });
        return (new Updater(new UpdaterOptions { VersionsUrl = "https://x.test/versions.json", AppDir = _d, Current = current ?? Older, Signed = signed ?? (_ => true), Handler = s }), s);
    }

    [Fact]
    public async Task Good_update_is_ready_and_only_name_and_version_are_sent()
    {
        var (u, s) = Make(Body());
        Assert.Equal((UpdateResult.Ready, Ver), await u.CheckAsync(false, true));
        Assert.Equal(Ver, u.ReadyVersion);
        Assert.StartsWith("https://x.test/versions.json | MrezhovaKarta/0.1.0 | ", s.Asked[0]);
        Assert.Equal(2, s.Asked.Count);
    }

    [Fact]
    public async Task Unsigned_changed_or_wrong_file_is_refused_and_removed()
    {
        var changed = (byte[])Bytes.Clone(); changed[^1] ^= 1;
        foreach (var u in new[]
        {
            Make(Body(), signed: _ => false).U,                       // без подпис на MaxaSoft
            Make(Body(), changed).U,                                  // променен
            Make(Body(size: Bytes.Length + 1)).U,                     // непълен
            Make(Body(size: Bytes.Length - 1)).U,                     // по-голям от обявения
            Make(Body("9.9.9")).U,                                    // стар файл, представен за нова версия
        })
        {
            Assert.Equal(UpdateResult.Failed, (await u.CheckAsync(true, true)).Result);
            Assert.Null(u.ReadyVersion);
            Assert.Null(u.ApplyOnExit());
            Assert.Empty(Directory.GetFiles(_d, "*.exe*", SearchOption.AllDirectories));
            Directory.Delete(Path.Combine(_d, "update"), true);       // следващият случай започва начисто
        }
    }

    [Fact]
    public void Entries_that_are_not_for_us_are_ignored()
    {
        Assert.NotNull(Updater.Parse(Body(), Older));
        Assert.Null(Updater.Parse(Body(), new Version(Ver)));                    // същата версия
        Assert.Null(Updater.Parse(Body("0.0.9"), Older));                        // по-стара
        Assert.Null(Updater.Parse(Body(url: "http://x.test/s.exe"), Older));     // без https
        Assert.Null(Updater.Parse(Body(app: "MaxaRemote"), Older));
        Assert.Null(Updater.Parse(Body(sha: "12"), Older));
        Assert.Null(Updater.Parse(Body("../../x"), Older));
    }

    [Fact]
    public async Task Asks_once_in_20_hours_and_keeps_a_downloaded_version()
    {
        await Make(Body()).U.RunQuietAsync();
        var (u, s) = Make(Body());                                               // следващо пускане
        await u.RunQuietAsync();
        Assert.Empty(s.Asked);
        Assert.Equal(Ver, u.ReadyVersion);
        await u.CheckAsync(true, true);
        var now = DateTime.UtcNow;
        Assert.False(Updater.Due(new() { LastOkUtc = now.AddHours(-19) }, now));
        Assert.True(Updater.Due(new() { LastOkUtc = now.AddHours(-20) }, now));
        Assert.True(Updater.Due(new() { LastOkUtc = now.AddDays(3) }, now));     // сверен часовник
    }

    [Fact]
    public async Task Unchanged_list_is_not_sent_again()
    {
        await Make(Body("0.0.9")).U.CheckAsync(false, true);
        var (u, s) = Make("няма да се прочете");
        Assert.Equal(UpdateResult.UpToDate, (await u.CheckAsync(true, true)).Result);
        Assert.EndsWith("| \"a\"", s.Asked.Single());
    }

    [Fact]
    public async Task A_version_that_did_not_start_waits_a_week_unless_asked_by_hand()
    {
        Directory.CreateDirectory(Path.Combine(_d, "update"));
        var f = Path.Combine(_d, "update", "failed.txt");
        File.WriteAllText(f, Ver + "\r\n");
        Assert.Equal(UpdateResult.Available, (await Make(Body()).U.CheckAsync(false, true)).Result);
        File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-8));
        Assert.Equal(UpdateResult.Ready, (await Make(Body()).U.CheckAsync(false, true)).Result);
    }

    [Fact]
    public async Task No_network_is_quiet_and_portable_leaves_nothing()
    {
        var bad = new Updater(new UpdaterOptions { AppDir = _d, Current = Older, Handler = new Site(_ => throw new HttpRequestException("няма мрежа")) });
        await bad.RunQuietAsync();
        Assert.Equal(UpdateResult.Failed, (await bad.CheckAsync(true, true)).Result);
        Assert.Equal((UpdateResult.Available, Ver), await Make(Body()).U.CheckAsync(true, false));
        Assert.Empty(Directory.GetFileSystemEntries(_d));
    }

    [Fact]
    public void Signature_of_unsigned_and_foreign_files_is_refused()
    {
        Assert.False(Signature.IsMaxaSoft(Real));
        Assert.False(Signature.IsMaxaSoft(Path.Combine(AppContext.BaseDirectory, "няма.exe")));
        var foreign = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        if (File.Exists(foreign)) Assert.False(Signature.IsMaxaSoft(foreign));   // подписан, но от Microsoft
    }

    [Fact]
    public async Task Background_install_is_tried_at_most_once_in_20_hours()
    {
        var u = Make(Body()).U;
        var now = DateTime.UtcNow;
        Assert.False(u.TryBeginIdleApply(now));                                  // няма свалена версия
        await u.RunQuietAsync();
        Assert.True(u.TryBeginIdleApply(now));
        Assert.False(u.TryBeginIdleApply(now.AddHours(19)));
        Assert.True(u.TryBeginIdleApply(now.AddHours(21)));
    }

    [Fact]
    public void Next_check_is_after_a_day_with_a_random_shift()
    {
        for (int i = 0; i < 200; i++) Assert.InRange(Updater.NextCheck().TotalHours, 22, 26);
    }

    /// <summary>Пробата след обновяване не бива да пипа настройките, базата или мрежата.</summary>
    [Fact]
    public void Self_check_touches_no_data_and_no_network()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "MrezhovaKarta.slnx"))) d = d.Parent;
        var app = File.ReadAllText(Path.Combine(d!.FullName, "src", "MrezhovaKarta.App", "App.xaml.cs"));
        Assert.Contains("Environment.Exit(ProbeSelf(expected))", app);
        int a = app.IndexOf("private static int ProbeSelf", StringComparison.Ordinal);
        var body = app[a..app.IndexOf("public async Task StartEngineAsync", a, StringComparison.Ordinal)];
        foreach (var bad in new[] { "new MainWindow", "new Engine", "UiSettings.Load", "Profiles.", "Shutdown(" }) Assert.DoesNotContain(bad, body);
    }
}
