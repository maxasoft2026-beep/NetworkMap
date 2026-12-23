using System.Text.Json;

namespace MrezhovaKarta.Core;

/// <param name="GatewayMac">The network this profile belongs to, recognized by its gateway's MAC (null = not bound yet).</param>
public sealed record Profile(string Id, string Name, string? GatewayMac = null);

/// <summary>
/// One profile (own database: names, manual links, added switches…) per network. The network is recognized by the MAC
/// of its default gateway, so on another network the program starts clean and comes back to the right data at home.
/// </summary>
public static class Profiles
{
    private sealed class Store
    {
        public List<Profile> Items { get; set; } = [];
        public string? Active { get; set; }
    }

    private static readonly Lock L = new();

    private static Store Load()
    {
        try
        {
            if (File.Exists(AppPaths.ProfilesFile))
                return JsonSerializer.Deserialize<Store>(File.ReadAllText(AppPaths.ProfilesFile)) ?? new Store();
        }
        catch (JsonException) { }
        return new Store();
    }

    private static void Save(Store s) =>
        File.WriteAllText(AppPaths.ProfilesFile, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));

    public static List<Profile> All()
    {
        lock (L)
        {
            var s = Load();
            if (s.Items.Count == 0)
            {
                s.Items.Add(new Profile("default", Tr.T("Моята мрежа", "My network")));
                s.Active = "default";
                Save(s);
            }
            return s.Items;
        }
    }

    public static Profile Active()
    {
        var all = All();
        lock (L)
        {
            var s = Load();
            return all.FirstOrDefault(p => p.Id == s.Active) ?? all[0];
        }
    }

    public static void SetActive(string id)
    {
        lock (L)
        {
            var s = Load();
            s.Active = id;
            Save(s);
        }
    }

    public static Profile Add(string name, string? gatewayMac = null)
    {
        lock (L)
        {
            var s = Load();
            var p = new Profile(Guid.NewGuid().ToString("N")[..8], name, gatewayMac);
            s.Items.Add(p);
            Save(s);
            return p;
        }
    }

    public static void Rename(string id, string name) => Update(id, p => p with { Name = name });

    private static void Update(string id, Func<Profile, Profile> f)
    {
        lock (L)
        {
            var s = Load();
            var i = s.Items.FindIndex(p => p.Id == id);
            if (i >= 0) { s.Items[i] = f(s.Items[i]); Save(s); }
        }
    }

    public enum NetworkDecision { Same, Bound, SwitchTo, Created }

    /// <summary>
    /// The active profile saw gateway <paramref name="gatewayMac"/>. Decides which profile must be used:
    /// same network → keep; active profile not bound yet and no other profile owns this gateway → bind it;
    /// a profile owns this gateway → switch to it; unknown gateway → a new, empty profile.
    /// </summary>
    public static (Profile Profile, NetworkDecision Decision) ForGateway(string gatewayMac, string newName)
    {
        var all = All();
        var active = Active();
        if (active.GatewayMac == gatewayMac) return (active, NetworkDecision.Same);
        var owner = all.FirstOrDefault(p => p.GatewayMac == gatewayMac);
        if (owner is not null) { SetActive(owner.Id); return (owner, NetworkDecision.SwitchTo); }
        if (active.GatewayMac is null)
        {
            Update(active.Id, p => p with { GatewayMac = gatewayMac });
            return (active with { GatewayMac = gatewayMac }, NetworkDecision.Bound);
        }
        var created = Add(newName, gatewayMac);
        SetActive(created.Id);
        return (created, NetworkDecision.Created);
    }
}
