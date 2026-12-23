using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace MrezhovaKarta.Core.Discovery;

public sealed class PortInfo
{
    public HashSet<int> Open { get; } = [];
    public string? HttpTitle { get; set; }
    public string? HttpServer { get; set; }
    public string? HttpRealm { get; set; }
}

/// <summary>TCP connect to a few management ports (no login, nothing sent except the connect / one HTTP GET of "/").</summary>
public static partial class PortProbe
{
    /// <summary>22 SSH, 23 Telnet, 80/443/8080/8443 web, 554 RTSP (cameras), 8006 Proxmox VE, 8291 Winbox,
    /// 8728/8729 RouterOS API, 9100 printers, 902 VMware ESXi.</summary>
    public static readonly int[] Ports = [22, 23, 80, 443, 554, 8006, 8080, 8291, 8443, 8728, 8729, 9100, 902];

    public static async Task<Dictionary<IPAddress, PortInfo>> ProbeAsync(IReadOnlyCollection<IPAddress> targets, CancellationToken ct)
    {
        var res = new ConcurrentDictionary<IPAddress, PortInfo>();
        var jobs = targets.SelectMany(ip => Ports.Select(p => (ip, p))).ToList();
        await Parallel.ForEachAsync(jobs, new ParallelOptions { MaxDegreeOfParallelism = 48, CancellationToken = ct }, async (job, t) =>
        {
            if (await IsOpenAsync(job.ip, job.p, 1200, t)) res.GetOrAdd(job.ip, _ => new PortInfo()).Open.Add(job.p);
        });

        using var http = Http.Client();
        await Parallel.ForEachAsync(res, new ParallelOptions { MaxDegreeOfParallelism = 12, CancellationToken = ct }, async (kv, t) =>
        {
            var o = kv.Value.Open;
            var url = o.Contains(80) ? $"http://{kv.Key}/" : o.Contains(443) ? $"https://{kv.Key}/" : o.Contains(8080) ? $"http://{kv.Key}:8080/" : null;
            if (url is null) return;
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(t);
                cts.CancelAfter(4000);
                using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                kv.Value.HttpServer = resp.Headers.Server.ToString() is { Length: > 0 } s ? s : null;
                kv.Value.HttpRealm = resp.Headers.WwwAuthenticate.FirstOrDefault()?.Parameter;
                var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
                var buf = new byte[32 * 1024];
                var n = await stream.ReadAtLeastAsync(buf, buf.Length, false, cts.Token);
                kv.Value.HttpTitle = Title(System.Text.Encoding.UTF8.GetString(buf, 0, n));
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException) { }
        });
        return new Dictionary<IPAddress, PortInfo>(res);
    }

    public static async Task<bool> IsOpenAsync(IPAddress ip, int port, int timeoutMs, CancellationToken ct)
    {
        using var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);
        try { await s.ConnectAsync(ip, port, cts.Token); return true; }
        catch (Exception e) when (e is SocketException or OperationCanceledException) { return false; }
    }

    [GeneratedRegex(@"<title[^>]*>\s*(.*?)\s*</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRx();

    public static string? Title(string html)
    {
        var m = TitleRx().Match(html);
        if (!m.Success) return null;
        var t = WebUtility.HtmlDecode(m.Groups[1].Value).Trim();
        t = Regex.Replace(t, @"\s+", " ");
        return t.Length is > 0 and < 120 ? t : null;
    }
}
