using System.Net;
using System.Text;
using System.Text.Json;

namespace MrezhovaKarta.Core.Routers;

/// <summary>Asus router/AP HTTP API: login.cgi → appGet.cgi (client list + SSIDs) → Logout.asp.
/// Logout is mandatory, otherwise Asus locks the user out of its web UI.</summary>
public static class AsusReader
{
    private const string UserAgent = "asusrouter-Android-DUTUtil-1.0.0.245";

    public static async Task<RouterReadResult> ReadAsync(string host, int port, bool https, string user, string password, CancellationToken ct)
    {
        var res = new RouterReadResult { Host = host };
        var baseUri = new Uri($"{(https ? "https" : "http")}://{host}{(port is 0 or 80 or 443 ? "" : ":" + port)}/");
        var cookies = new CookieContainer();
        using var handler = new HttpClientHandler
        {
            CookieContainer = cookies,
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true, // self-signed router cert
            AllowAutoRedirect = false,
        };
        using var http = new HttpClient(handler) { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        http.DefaultRequestHeaders.Referrer = baseUri;

        var loggedIn = false;
        try
        {
            var auth = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}"));
            using var login = await http.PostAsync("login.cgi",
                new FormUrlEncodedContent([new("login_authorization", auth)]), ct);
            var body = await login.Content.ReadAsStringAsync(ct);
            var token = TryJson(body)?.RootElement.TryGetProperty("asus_token", out var t) == true ? t.GetString() : null;
            if (string.IsNullOrEmpty(token))
            {
                res.Error = body.Contains("error_status", StringComparison.Ordinal)
                    ? Tr.T($"{host}: Asus отказа входа (грешна парола или временно блокиран след много опити).", $"{host}: Asus rejected the login (wrong password, or blocked for a while after many attempts).")
                    : Tr.T($"{host}: Asus не върна asus_token – проверете адреса и протокола (http/https).", $"{host}: Asus returned no asus_token – check the address and the protocol (http/https).");
                return res;
            }
            loggedIn = true;
            cookies.Add(baseUri, new Cookie("asus_token", token));

            // SSIDs
            var ssidJson = TryJson(await http.GetStringAsync("appGet.cgi?hook=nvram_get(wl0_ssid);nvram_get(wl1_ssid);nvram_get(wl2_ssid)", ct));
            if (ssidJson is not null)
            {
                foreach (var (key, band) in new[] { ("wl0_ssid", "2.4"), ("wl1_ssid", "5"), ("wl2_ssid", "5-2") })
                    if (ssidJson.RootElement.TryGetProperty(key, out var v) && v.GetString() is { Length: > 0 } ssid)
                        res.InterfaceSsids[band] = ssid;
            }

            // Clients
            var clJson = TryJson(await http.GetStringAsync("appGet.cgi?hook=get_clientlist()", ct));
            if (clJson is null || !clJson.RootElement.TryGetProperty("get_clientlist", out var list))
            {
                res.Error = Tr.T($"{host}: Asus не върна списък с клиенти.", $"{host}: Asus returned no client list.");
                return res;
            }
            foreach (var p in list.EnumerateObject())
            {
                var mac = MacUtil.Normalize(p.Name);
                if (mac is null || p.Value.ValueKind != JsonValueKind.Object) continue;
                var isWl = Str(p.Value, "isWL");
                if (isWl is null or "0" or "") continue; // wired client of the AP — not a Wi-Fi association
                if (Str(p.Value, "isOnline") is "0") continue;
                var band = isWl switch { "1" => "2.4", "2" => "5", "3" => "5-2", _ => isWl };
                int? rssi = int.TryParse(Str(p.Value, "rssi"), out var r) && r != 0 ? r : null;
                res.Clients.Add(new WifiClient(mac, host, band, res.InterfaceSsids.GetValueOrDefault(band), rssi,
                    band == "2.4" ? "2,4 GHz" : "5 GHz", Str(p.Value, "ip")));
            }
        }
        catch (HttpRequestException ex) { res.Error = Tr.T($"{host}: няма връзка ({ex.Message}).", $"{host}: no connection ({ex.Message})."); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { res.Error = Tr.T($"{host}: няма отговор (таймаут).", $"{host}: no answer (timeout)."); }
        finally
        {
            if (loggedIn)
            {
                try { await http.GetAsync("Logout.asp", CancellationToken.None); } catch { }
            }
        }
        return res;
    }

    private static JsonDocument? TryJson(string s)
    {
        try { return JsonDocument.Parse(s); } catch (JsonException) { return null; }
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            _ => null,
        } : null;
}
