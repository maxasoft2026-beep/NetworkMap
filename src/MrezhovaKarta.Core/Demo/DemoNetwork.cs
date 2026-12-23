using System.Net;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Net;
using MrezhovaKarta.Core.Routers;

namespace MrezhovaKarta.Core.Demo;

/// <summary>
/// A made-up network for screenshots and presentations (command line <c>--demo</c>): nothing is scanned or read,
/// every address, MAC and name below is fictional (10.0.0.0/24, locally administered MACs 02:…).
/// </summary>
public static class DemoNetwork
{
    public const string Ssid = "Home-WiFi";
    public static readonly AdapterInfo Adapter = new("Demo", "Demo adapter", IPAddress.Parse("10.0.0.50"),
        Subnet.Parse("10.0.0.0/24"), IPAddress.Parse("10.0.0.1"), [IPAddress.Parse("10.0.0.1")], "02:de:00:00:00:50", false);

    public sealed record DemoDevice(string Mac, string Ip, string Name, DeviceRole Role = DeviceRole.Unknown, bool Online = true, string? Model = null);

    private static string M(int n) => $"02:de:00:00:00:{n:x2}";

    public static readonly DemoDevice[] Devices =
    [
        new(M(1), "10.0.0.1", Tr.T("Рутер на доставчика", "Provider router"), DeviceRole.Gateway),
        new(M(2), "10.0.0.2", Tr.T("Суич офис (управляем)", "Office switch (managed)"), DeviceRole.Switch, Model: "24-port Gigabit Switch"),
        new(M(3), "10.0.0.3", Tr.T("Точка за достъп – хол", "Access point – living room"), DeviceRole.AccessPoint),
        new(M(4), "10.0.0.4", Tr.T("Точка за достъп – двор", "Access point – yard"), DeviceRole.AccessPoint),
        new(M(10), "10.0.0.10", Tr.T("Компютър офис", "Office computer")),
        new(M(11), "10.0.0.11", Tr.T("Мрежово хранилище (NAS)", "Network storage (NAS)")),
        new(M(12), "10.0.0.12", Tr.T("Принтер", "Printer")),
        new(M(20), "10.0.0.20", Tr.T("Сървър (хипервизор)", "Server (hypervisor)"), DeviceRole.Hypervisor),
        new("bc:24:11:de:00:21", "10.0.0.21", Tr.T("Виртуална машина – уеб", "Virtual machine – web")),
        new("bc:24:11:de:00:22", "10.0.0.22", Tr.T("Виртуална машина – бекъп", "Virtual machine – backup")),
        new(M(30), "10.0.0.30", Tr.T("Камера вход", "Entrance camera")),
        new(M(31), "10.0.0.31", Tr.T("Камера гараж", "Garage camera")),
        new(M(32), "10.0.0.32", Tr.T("Видеорекордер", "Video recorder")),
        new(M(40), "10.0.0.40", Tr.T("Телефон", "Phone")),
        new(M(41), "10.0.0.41", Tr.T("Телевизор", "TV")),
        new(M(42), "10.0.0.42", Tr.T("Лаптоп", "Laptop")),
        new(M(43), "10.0.0.43", Tr.T("Контакт бойлер", "Water heater plug")),
        new(M(50), "10.0.0.50", Tr.T("Този компютър", "This computer")),
        new(M(60), "10.0.0.60", Tr.T("Камера двор", "Yard camera")),
        new(M(61), "10.0.0.61", Tr.T("Поливна система", "Irrigation")),
        new(M(70), "10.0.0.70", Tr.T("Контакт климатик", "Air conditioner plug")),
        new(M(71), "10.0.0.71", Tr.T("Термостат", "Thermostat")),
        new(M(90), "10.0.0.90", Tr.T("Стар таблет", "Old tablet"), Online: false),
    ];

    public static List<Sighting> Sightings() =>
        Devices.Where(d => d.Online).Select(d => new Sighting(IPAddress.Parse(d.Ip), d.Mac)).ToList();

    /// <summary>Tables "read" from the switch and the two access points.</summary>
    public static List<(RouterKind Kind, RouterReadResult Result)> Reads()
    {
        var sw = new RouterReadResult { Host = "10.0.0.2", Identity = "office-switch", Version = "24-port Gigabit Switch" };
        void H(int n, string port) => sw.BridgeHosts.Add(new BridgeHost(M(n), "10.0.0.2", port, false));
        H(1, "ge1"); H(70, "ge1"); H(71, "ge1");                      // uplink towards the gateway
        H(3, "ge2"); H(40, "ge2"); H(41, "ge2"); H(42, "ge2"); H(43, "ge2");
        H(10, "ge3"); H(11, "ge4"); H(12, "ge4");                      // NAS + printer on one port → an unmanaged switch is proposed
        H(30, "ge5"); H(31, "ge5"); H(32, "ge5");                      // cameras + recorder behind a PoE switch
        H(20, "ge6"); sw.BridgeHosts.Add(new BridgeHost("bc:24:11:de:00:21", "10.0.0.2", "ge6", false));
        sw.BridgeHosts.Add(new BridgeHost("bc:24:11:de:00:22", "10.0.0.2", "ge6", false));
        H(4, "ge7"); H(60, "ge7"); H(61, "ge7"); H(50, "ge8");

        RouterReadResult Ap(string host, params (int Mac, int Sig)[] clients)
        {
            var r = new RouterReadResult { Host = host, Identity = host };
            r.InterfaceSsids["wlan1"] = Ssid;
            foreach (var (mac, sig) in clients) r.Clients.Add(new WifiClient(M(mac), host, "wlan1", Ssid, sig, "2ghz-n", null));
            return r;
        }
        return
        [
            (RouterKind.Snmp, sw),
            (RouterKind.MikroTik, Ap("10.0.0.3", (40, -46), (41, -58), (42, -63), (43, -71))),
            (RouterKind.MikroTik, Ap("10.0.0.4", (60, -79), (61, -66))),
        ];
    }

    /// <summary>Names, roles and the "probably Wi-Fi" chips for the demo devices (applied once per run).</summary>
    public static void Decorate(Inventory inv)
    {
        var changed = new List<Device>();
        foreach (var dd in Devices)
        {
            var d = inv.GetOrCreate(dd.Mac, DateTime.UtcNow);
            d.Ip ??= dd.Ip;
            d.ManualName = dd.Name;
            d.Role = dd.Role;
            d.Model = dd.Model;
            if (dd.Role != DeviceRole.Unknown) d.RoleWhy = Tr.T("демо данни", "demo data");
            if (dd.Ip is "10.0.0.70" or "10.0.0.71") d.ManualLink = LinkKind.WiFi; // on the gateway's own Wi-Fi ("by exclusion")
            if (dd.Ip is "10.0.0.10" or "10.0.0.11" or "10.0.0.12" or "10.0.0.20" or "10.0.0.30" or "10.0.0.31" or "10.0.0.32" or "10.0.0.50")
                d.ManualLink = LinkKind.Wired;
            if (!dd.Online) { d.Online = false; d.LastSeen = DateTime.UtcNow.AddHours(-30); }
            changed.Add(d);
        }
        inv.UpdateMany(changed);
    }
}
