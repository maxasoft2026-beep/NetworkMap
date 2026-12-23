using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace MrezhovaKarta.Core.Routers;

public sealed class RouterOsException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Result of one API command. A failed command is NOT an exception: RouterOS sends !trap and then !done,
/// and both must be consumed (otherwise the next command reads the stale !done and looks empty — a real bug we hit).</summary>
public sealed record ApiReply(List<Dictionary<string, string>> Rows, string? Trap, Dictionary<string, string> Done)
{
    public bool Ok => Trap is null;
}

/// <summary>Minimal RouterOS API client (TCP 8728, or TLS 8729). Read-only use.</summary>
public sealed class RouterOsApi : IAsyncDisposable
{
    private readonly TcpClient _tcp = new();
    private Stream _s = Stream.Null;
    public string? Version { get; private set; }

    private RouterOsApi() { }

    /// <summary>For tests: talk over an arbitrary stream.</summary>
    internal RouterOsApi(Stream s) => _s = s;

    public static async Task<RouterOsApi> ConnectAsync(string host, int port, bool tls, string user, string password, CancellationToken ct)
    {
        var api = new RouterOsApi();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            await api._tcp.ConnectAsync(host, port == 0 ? (tls ? 8729 : 8728) : port, cts.Token);
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            throw new RouterOsException(
                Tr.T($"Няма връзка с {host}:{(port == 0 ? 8728 : port)}. Включете API на MikroTik-а:\n", $"No connection to {host}:{(port == 0 ? 8728 : port)}. Turn on the API of the MikroTik:\n") +
                Tr.T($"/ip service set api disabled=no address=<IP на този компютър>/32", "/ip service set api disabled=no address=<IP of this computer>/32"), ex);
        }
        api._tcp.ReceiveTimeout = 10000;
        api._tcp.SendTimeout = 10000;
        Stream s = api._tcp.GetStream();
        if (tls)
        {
            var ssl = new SslStream(s, false, (_, _, _, _) => true); // routers use self-signed certificates
            await ssl.AuthenticateAsClientAsync(host);
            s = ssl;
        }
        api._s = s;

        var gotReply = false;
        try
        {
            var r = await api.RunAsync(["/login", $"=name={user}", $"=password={password}"], cts.Token);
            gotReply = true;
            if (r.Ok && r.Done.TryGetValue("ret", out var challenge))
            {
                // pre-6.43 challenge/response login
                var md5 = MD5.HashData([0, .. Encoding.UTF8.GetBytes(password), .. Convert.FromHexString(challenge)]);
                r = await api.RunAsync(["/login", $"=name={user}", "=response=00" + Convert.ToHexStringLower(md5)], cts.Token);
            }
            if (!r.Ok) throw new RouterOsException(Tr.T($"Грешен потребител или парола за {host} ({r.Trap}).", $"Wrong user or password for {host} ({r.Trap})."));

            var res = await api.RunAsync(["/system/resource/print"], cts.Token);
            api.Version = res.Rows.FirstOrDefault()?.GetValueOrDefault("version");
        }
        catch (Exception ex) when (ex is IOException or EndOfStreamException or SocketException)
        {
            await api.DisposeAsync();
            throw new RouterOsException(gotReply
                ? Tr.T($"{host} прекъсна API връзката след входа. Ако е RouterOS 6.47.x — обновете (6.49.x работи).", $"{host} dropped the API connection after the login. If it is RouterOS 6.47.x — update it (6.49.x works).")
                // RouterOS accepts the TCP connection and closes it at once when /ip service api has an address list
                // that does not include this PC.
                : Tr.T($"{host} затваря API връзката веднага, преди вход: API е разрешен само за други IP адреси.\n", $"{host} closes the API connection at once, before the login: the API is allowed only for other IP addresses.\n") +
                  Tr.T($"Добавете този компютър в WinBox → IP → Services → api → Available From, или:\n", "Add this computer in WinBox → IP → Services → api → Available From, or:\n") +
                  Tr.T($"/ip service set api address=<сегашните адреси>,<IP на този компютър>/32", "/ip service set api address=<current addresses>,<IP of this computer>/32"), ex);
        }
        return api;
    }

    /// <summary>True for RouterOS 6.47.x, which is known to drop API sessions for no reason (6.44, 6.46 and 6.49 work).</summary>
    public static bool IsOutdated(string? version)
    {
        if (version is null) return false;
        var v = version.Split(' ')[0].Split('.');
        if (v.Length < 2 || !int.TryParse(v[0], out var major) || !int.TryParse(v[1], out var minor)) return false;
        return major == 6 && minor == 47;
    }

    public async Task<ApiReply> RunAsync(IEnumerable<string> words, CancellationToken ct)
    {
        await WriteSentenceAsync(words, ct);
        var rows = new List<Dictionary<string, string>>();
        string? trap = null;
        while (true)
        {
            var sentence = await ReadSentenceAsync(ct);
            if (sentence.Count == 0) continue;
            var attrs = ParseAttrs(sentence);
            switch (sentence[0])
            {
                case "!re": rows.Add(attrs); break;
                case "!trap": trap ??= attrs.GetValueOrDefault("message") ?? Tr.T("грешка", "error"); break; // keep reading until !done
                case "!done": return new ApiReply(rows, trap, attrs);
                case "!fatal": throw new IOException("RouterOS !fatal: " + string.Join(' ', sentence.Skip(1)));
            }
        }
    }

    /// <summary>Convenience: run "/path/print" and return rows, or empty list on !trap (e.g. menu doesn't exist on this version).</summary>
    public async Task<List<Dictionary<string, string>>> PrintAsync(string path, CancellationToken ct)
    {
        var r = await RunAsync([path.TrimEnd('/') + "/print"], ct);
        return r.Ok ? r.Rows : [];
    }

    internal static Dictionary<string, string> ParseAttrs(List<string> sentence)
    {
        var d = new Dictionary<string, string>();
        foreach (var w in sentence.Skip(1))
        {
            if (!w.StartsWith('=')) continue;
            var eq = w.IndexOf('=', 1);
            if (eq < 0) d[w[1..]] = "";
            else d[w[1..eq]] = w[(eq + 1)..];
        }
        return d;
    }

    // ---------- wire format ----------
    internal static byte[] EncodeLength(int len) => len switch
    {
        < 0x80 => [(byte)len],
        < 0x4000 => [(byte)(len >> 8 | 0x80), (byte)len],
        < 0x200000 => [(byte)(len >> 16 | 0xC0), (byte)(len >> 8), (byte)len],
        < 0x10000000 => [(byte)(len >> 24 | 0xE0), (byte)(len >> 16), (byte)(len >> 8), (byte)len],
        _ => [0xF0, (byte)(len >> 24), (byte)(len >> 16), (byte)(len >> 8), (byte)len],
    };

    internal static byte[] EncodeSentence(IEnumerable<string> words)
    {
        var ms = new MemoryStream();
        foreach (var w in words)
        {
            var b = Encoding.UTF8.GetBytes(w);
            ms.Write(EncodeLength(b.Length));
            ms.Write(b);
        }
        ms.WriteByte(0);
        return ms.ToArray();
    }

    private async Task WriteSentenceAsync(IEnumerable<string> words, CancellationToken ct)
    {
        await _s.WriteAsync(EncodeSentence(words), ct);
        await _s.FlushAsync(ct);
    }

    internal static async Task<List<string>> ReadSentenceAsync(Stream s, CancellationToken ct)
    {
        var words = new List<string>();
        while (true)
        {
            var len = await ReadLengthAsync(s, ct);
            if (len == 0) return words;
            var buf = new byte[len];
            await s.ReadExactlyAsync(buf, ct);
            words.Add(Encoding.UTF8.GetString(buf));
        }
    }

    private Task<List<string>> ReadSentenceAsync(CancellationToken ct) => ReadSentenceAsync(_s, ct);

    private static async Task<int> ReadLengthAsync(Stream s, CancellationToken ct)
    {
        var one = new byte[1];
        await s.ReadExactlyAsync(one, ct);
        int b = one[0];
        int extra;
        int value;
        if ((b & 0x80) == 0) return b;
        if ((b & 0xC0) == 0x80) { extra = 1; value = b & 0x3F; }
        else if ((b & 0xE0) == 0xC0) { extra = 2; value = b & 0x1F; }
        else if ((b & 0xF0) == 0xE0) { extra = 3; value = b & 0x0F; }
        else { extra = 4; value = 0; }
        var more = new byte[extra];
        await s.ReadExactlyAsync(more, ct);
        foreach (var x in more) value = value << 8 | x;
        return value;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_s != Stream.Null)
            {
                await _s.WriteAsync(EncodeSentence(["/quit"]));
                await _s.DisposeAsync();
            }
        }
        catch { }
        _tcp.Dispose();
    }
}
