using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Xml.Linq;

namespace MrezhovaKarta.Core.Discovery;

public sealed class UpnpInfo
{
    public string? FriendlyName { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? Server { get; set; }
    public HashSet<string> DeviceTypes { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string? Location { get; set; }
}

/// <summary>SSDP M-SEARCH + the UPnP device description (friendlyName, manufacturer, model, device types such as
/// InternetGatewayDevice / WLANAccessPointDevice). Read-only: only GET of the description file.</summary>
public static class Ssdp
{
    private static readonly IPEndPoint Group = new(IPAddress.Parse("239.255.255.250"), 1900);

    public static async Task<Dictionary<IPAddress, UpnpInfo>> SearchAsync(IEnumerable<IPAddress> localAddresses, CancellationToken ct)
    {
        var found = new ConcurrentDictionary<IPAddress, UpnpInfo>();
        await Task.WhenAll(localAddresses.Select(l => SearchOnAsync(l, found, ct)));
        using var http = Http.Client();
        await Parallel.ForEachAsync(found, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct }, async (kv, t) =>
        {
            if (kv.Value.Location is not { } loc) return;
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(t);
                cts.CancelAfter(3000);
                var xml = await http.GetStringAsync(loc, cts.Token);
                ParseDescription(xml, kv.Value);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.Xml.XmlException or InvalidOperationException) { }
        });
        return new Dictionary<IPAddress, UpnpInfo>(found);
    }

    private static async Task SearchOnAsync(IPAddress local, ConcurrentDictionary<IPAddress, UpnpInfo> found, CancellationToken ct)
    {
        try
        {
            using var udp = new UdpClient(new IPEndPoint(local, 0));
            var msg = Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: ssdp:all\r\n\r\n");
            for (var i = 0; i < 2; i++) await udp.SendAsync(msg, Group, ct);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(3000);
            while (!cts.IsCancellationRequested)
            {
                UdpReceiveResult r;
                try { r = await udp.ReceiveAsync(cts.Token); }
                catch (OperationCanceledException) { break; }
                catch (SocketException) { continue; }
                var info = found.GetOrAdd(r.RemoteEndPoint.Address, _ => new UpnpInfo());
                ParseResponse(Encoding.UTF8.GetString(r.Buffer), info);
            }
        }
        catch (SocketException) { }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
    }

    public static void ParseResponse(string text, UpnpInfo info)
    {
        foreach (var line in text.Split("\r\n"))
        {
            var i = line.IndexOf(':');
            if (i <= 0) continue;
            var k = line[..i].Trim().ToUpperInvariant();
            var v = line[(i + 1)..].Trim();
            if (k == "LOCATION" && info.Location is null && Uri.TryCreate(v, UriKind.Absolute, out _)) info.Location = v;
            else if (k == "SERVER") info.Server ??= v;
            else if (k == "ST" && v.StartsWith("urn:", StringComparison.OrdinalIgnoreCase) && v.Contains(":device:", StringComparison.OrdinalIgnoreCase))
                info.DeviceTypes.Add(TypeName(v));
        }
    }

    public static void ParseDescription(string xml, UpnpInfo info)
    {
        var doc = XDocument.Parse(xml);
        var devices = doc.Descendants().Where(e => e.Name.LocalName == "device").ToList();
        if (devices.Count == 0) return;
        string? V(XElement d, string n) => d.Elements().FirstOrDefault(e => e.Name.LocalName == n)?.Value.Trim() is { Length: > 0 } s ? s : null;
        var root = devices[0];
        info.FriendlyName ??= V(root, "friendlyName");
        info.Manufacturer ??= V(root, "manufacturer");
        info.Model ??= V(root, "modelName") ?? V(root, "modelDescription");
        foreach (var d in devices)
            if (V(d, "deviceType") is { } t) info.DeviceTypes.Add(TypeName(t));
    }

    /// <summary>"urn:schemas-upnp-org:device:InternetGatewayDevice:1" → "InternetGatewayDevice".</summary>
    public static string TypeName(string urn)
    {
        var p = urn.Split(':');
        var i = Array.FindIndex(p, x => x.Equals("device", StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < p.Length ? p[i + 1] : urn;
    }
}

internal static class Http
{
    /// <summary>Short timeouts; self-signed certificates of LAN devices are accepted (only titles/descriptions are read).</summary>
    public static HttpClient Client() => new(new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
        AllowAutoRedirect = true,
        MaxAutomaticRedirections = 3,
    })
    { Timeout = TimeSpan.FromSeconds(4) };
}
