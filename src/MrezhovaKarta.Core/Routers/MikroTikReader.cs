namespace MrezhovaKarta.Core.Routers;

/// <summary>Reads (never writes) Wi-Fi registrations, SSIDs, access-list, bridge hosts and neighbors from a MikroTik.</summary>
public static class MikroTikReader
{
    public static async Task<RouterReadResult> ReadAsync(string host, int port, bool tls, string user, string password, CancellationToken ct)
    {
        var res = new RouterReadResult { Host = host };
        RouterOsApi? api = null;
        try
        {
            api = await RouterOsApi.ConnectAsync(host, port, tls, user, password, ct);
            res.Version = api.Version;
            if (RouterOsApi.IsOutdated(api.Version))
                res.Warnings.Add(Tr.T($"RouterOS {api.Version} понякога прекъсва API връзката – препоръчва се обновяване (6.49.x работи).", $"RouterOS {api.Version} sometimes drops the API connection – an update is recommended (6.49.x works)."));

            res.Identity = (await api.PrintAsync("/system/identity", ct)).FirstOrDefault()?.GetValueOrDefault("name");

            // --- SSIDs per interface (v6 wireless, v7 wifi, v7 wifiwave2) ---
            foreach (var menu in new[] { "/interface/wireless", "/interface/wifi", "/interface/wifiwave2" })
            {
                foreach (var row in await api.PrintAsync(menu, ct))
                {
                    var name = row.GetValueOrDefault("name");
                    var ssid = row.GetValueOrDefault("ssid") ?? row.GetValueOrDefault("configuration.ssid");
                    if (name is not null && !string.IsNullOrEmpty(ssid)) res.InterfaceSsids[name] = ssid;
                }
            }

            // --- registration tables ---
            foreach (var menu in new[] { "/interface/wireless/registration-table", "/interface/wifi/registration-table", "/interface/wifiwave2/registration-table" })
            {
                foreach (var row in await api.PrintAsync(menu, ct))
                {
                    var mac = MacUtil.Normalize(row.GetValueOrDefault("mac-address"));
                    if (mac is null) continue;
                    var iface = row.GetValueOrDefault("interface");
                    var ssid = row.GetValueOrDefault("ssid") ?? (iface is null ? null : res.InterfaceSsids.GetValueOrDefault(iface));
                    var signal = ParseSignal(row.GetValueOrDefault("signal-strength") ?? row.GetValueOrDefault("signal"));
                    res.Clients.Add(new WifiClient(mac, host, iface, ssid, signal, row.GetValueOrDefault("band"), row.GetValueOrDefault("last-ip")));
                }
            }

            // --- access lists (block / never kick) ---
            foreach (var row in await api.PrintAsync("/interface/wireless/access-list", ct))
            {
                var mac = MacUtil.Normalize(row.GetValueOrDefault("mac-address"));
                if (mac is null || row.GetValueOrDefault("disabled") == "true") continue;
                var blocked = row.GetValueOrDefault("authentication") is "false" or "no";
                res.AccessList.Add(new AccessListEntry(mac, host, row.GetValueOrDefault("interface"), blocked, row.GetValueOrDefault("comment")));
            }
            foreach (var menu in new[] { "/interface/wifi/access-list", "/interface/wifiwave2/access-list" })
            {
                foreach (var row in await api.PrintAsync(menu, ct))
                {
                    var mac = MacUtil.Normalize(row.GetValueOrDefault("mac-address"));
                    if (mac is null || row.GetValueOrDefault("disabled") == "true") continue;
                    var blocked = row.GetValueOrDefault("action") == "reject";
                    res.AccessList.Add(new AccessListEntry(mac, host, row.GetValueOrDefault("interface"), blocked, row.GetValueOrDefault("comment")));
                }
            }

            // --- topology sources (used by the auto-tree, section 11) ---
            foreach (var row in await api.PrintAsync("/interface/bridge/host", ct))
            {
                var mac = MacUtil.Normalize(row.GetValueOrDefault("mac-address"));
                var onPort = row.GetValueOrDefault("on-interface") ?? row.GetValueOrDefault("interface");
                if (mac is null || onPort is null) continue;
                res.BridgeHosts.Add(new BridgeHost(mac, host, onPort, row.GetValueOrDefault("local") == "true"));
            }
            foreach (var row in await api.PrintAsync("/ip/neighbor", ct))
            {
                var ifaces = row.GetValueOrDefault("interface") ?? "";
                res.Neighbors.Add(new Neighbor(host, ifaces.Split(',')[0], MacUtil.Normalize(row.GetValueOrDefault("mac-address")),
                    row.GetValueOrDefault("address4") ?? row.GetValueOrDefault("address"), row.GetValueOrDefault("identity"),
                    row.GetValueOrDefault("platform") ?? row.GetValueOrDefault("board"), row.GetValueOrDefault("interface-name")));
            }
        }
        catch (RouterOsException ex) { res.Error = ex.Message; }
        catch (Exception ex) when (ex is IOException or System.Net.Sockets.SocketException or EndOfStreamException)
        {
            res.Error = RouterOsApi.IsOutdated(res.Version)
                ? Tr.T($"{host}: връзката прекъсна. Остаряла версия на RouterOS ({res.Version}) – обновете.", $"{host}: the connection was dropped. Outdated RouterOS version ({res.Version}) – please update.")
                : Tr.T($"{host}: връзката прекъсна ({ex.Message}).", $"{host}: the connection was dropped ({ex.Message}).");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { res.Error = Tr.T($"{host}: няма отговор (таймаут).", $"{host}: no answer (timeout)."); }
        finally
        {
            if (api is not null) await api.DisposeAsync();
        }
        return res;
    }

    /// <summary>"-63@HT20-7" → -63; "-63" → -63; "-63,-60" → -63.</summary>
    public static int? ParseSignal(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var cut = s.IndexOfAny(['@', ',', ' ']);
        if (cut > 0) s = s[..cut];
        return int.TryParse(s, out var v) ? v : null;
    }
}
