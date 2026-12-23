using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using MrezhovaKarta.Core.Net;

namespace MrezhovaKarta.Core.Integrations;

/// <summary>
/// Real device names by MAC from Home Assistant's device registry (ПОУКИ R3.3: names from integrations such as eWeLink,
/// Tuya, ONVIF — matched by MAC). Read-only: only "auth" and "config/device_registry/list" are sent.
/// </summary>
public static class HomeAssistantNames
{
    public const string Source = "Home Assistant";

    public static async Task<Dictionary<string, string>> ReadAsync(string baseUrl, string token, CancellationToken ct)
    {
        var u = new Uri(baseUrl.TrimEnd('/') + "/api/websocket");
        var ws = new UriBuilder(u) { Scheme = u.Scheme == "https" ? "wss" : "ws" }.Uri;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var c = new ClientWebSocket();
        await c.ConnectAsync(ws, timeout.Token);
        try
        {
            await ReceiveAsync(c, timeout.Token); // auth_required
            await SendAsync(c, JsonSerializer.Serialize(new { type = "auth", access_token = token }), timeout.Token);
            using (var auth = JsonDocument.Parse(await ReceiveAsync(c, timeout.Token)))
                if (auth.RootElement.GetProperty("type").GetString() != "auth_ok")
                    throw new UnauthorizedAccessException(Tr.T("Home Assistant отказа токена.", "Home Assistant rejected the token."));
            await SendAsync(c, """{"id":1,"type":"config/device_registry/list"}""", timeout.Token);
            while (true)
            {
                using var doc = JsonDocument.Parse(await ReceiveAsync(c, timeout.Token));
                var root = doc.RootElement;
                if (!root.TryGetProperty("id", out var id) || id.GetInt32() != 1) continue;
                if (!root.GetProperty("success").GetBoolean()) throw new InvalidOperationException("device_registry/list: " + root);
                return Parse(root.GetProperty("result"));
            }
        }
        finally
        {
            try { await c.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); } catch { }
        }
    }

    /// <summary>One name per MAC: the user's own name in HA first, then the integration's name; junk names are skipped.</summary>
    public static Dictionary<string, string> Parse(JsonElement devices)
    {
        var best = new Dictionary<string, (string Name, int Rank)>();
        foreach (var d in devices.EnumerateArray())
        {
            if (d.TryGetProperty("disabled_by", out var dis) && dis.ValueKind == JsonValueKind.String) continue;
            var byUser = d.TryGetProperty("name_by_user", out var nbu) ? nbu.GetString() : null;
            var name = d.TryGetProperty("name", out var n) ? n.GetString() : null;
            if (!d.TryGetProperty("connections", out var conns)) continue;
            foreach (var con in conns.EnumerateArray())
            {
                if (con.GetArrayLength() < 2 || con[0].GetString() != "mac") continue;
                var mac = MacUtil.Normalize(con[1].GetString());
                if (mac is null) continue;
                var vendor = Oui.Instance.Lookup(mac);
                foreach (var (cand, rank) in new[] { (byUser, 2), (name, 1) })
                {
                    if (cand is null || !IsRealName(cand, mac, vendor)) continue;
                    if (!best.TryGetValue(mac, out var b) || rank > b.Rank) best[mac] = (cand.Trim(), rank);
                    break;
                }
            }
        }
        return best.ToDictionary(kv => kv.Key, kv => kv.Value.Name);
    }

    /// <summary>
    /// HA device trackers (MikroTik, nmap…) name devices by their MAC, IP or manufacturer — those are not names (R3.1).
    /// </summary>
    public static bool IsRealName(string name, string mac, string? vendor)
    {
        var s = name.Trim();
        if (s.Length < 2) return false;
        if (MacUtil.Normalize(s) == mac) return false;
        if (IPAddress.TryParse(s, out _)) return false;
        var ns = Letters(s);
        if (ns.Length == 0) return false;
        if (vendor is not null)
        {
            var nv = Letters(vendor);
            if (ns == nv || (ns.Length >= 5 && nv.StartsWith(ns, StringComparison.Ordinal)) || (nv.Length >= 5 && ns.StartsWith(nv, StringComparison.Ordinal)))
                return false;
        }
        return true;
    }

    private static string Letters(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static Task SendAsync(ClientWebSocket c, string json, CancellationToken ct) =>
        c.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, ct);

    private static async Task<string> ReceiveAsync(ClientWebSocket c, CancellationToken ct)
    {
        var buf = new byte[64 * 1024];
        using var ms = new MemoryStream();
        while (true)
        {
            var r = await c.ReceiveAsync(buf, ct);
            if (r.MessageType == WebSocketMessageType.Close) throw new IOException(Tr.T("Home Assistant затвори връзката.", "Home Assistant closed the connection."));
            ms.Write(buf, 0, r.Count);
            if (r.EndOfMessage) return Encoding.UTF8.GetString(ms.ToArray());
        }
    }
}
