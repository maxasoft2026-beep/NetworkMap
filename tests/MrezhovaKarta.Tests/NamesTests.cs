using System.Net;
using System.Text.Json;
using MrezhovaKarta.Core;
using MrezhovaKarta.Core.Integrations;
using MrezhovaKarta.Core.Models;
using MrezhovaKarta.Core.Net;
using MrezhovaKarta.Core.Storage;

namespace MrezhovaKarta.Tests;

/// <summary>ПОУКИ раздел 3 (имена) — fictional MACs/IPs only.</summary>
public class NamesTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mk-names-{Guid.NewGuid():N}.db");
    private readonly Db _db;

    public NamesTests() => _db = new Db(_path);

    public void Dispose()
    {
        _db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm" }) try { File.Delete(f); } catch { }
    }

    private static Sighting S(string ip, string mac) => new(IPAddress.Parse(ip), mac);

    [Fact]
    public void T3_1_VendorOnly_IsAGuess_NotADeviceType()
    {
        var d = new Device { Mac = "02:00:00:00:10:01", Vendor = "Espressif Inc." };
        Assert.Equal("Espressif Inc. ?", Inventory.DisplayName(d));
        Assert.True(Inventory.NameIsGuess(d));
    }

    [Fact]
    public void T3_1b_ImportedNameThatSaysProbably_IsAGuess()
    {
        var d = new Device { Mac = "02:00:00:00:10:02", ImportedName = "Пелетен котел (вероятно)" };
        Assert.True(Inventory.NameIsGuess(d));
        d.IntegrationName = "Ел. котел (от HA)";
        Assert.False(Inventory.NameIsGuess(d));
        Assert.Equal("Ел. котел (от HA)", Inventory.DisplayName(d));
    }

    [Fact]
    public void T3_2_SourceOrder_ManualIntegrationImportedDnsNetbiosVendor()
    {
        var d = new Device { Mac = "02:00:00:00:10:03", Vendor = "Tuya", NetBiosName = "NB-NAME", DnsName = "plug-1.lan" };
        Assert.Equal("plug-1", Inventory.DisplayName(d));
        d.ImportedName = "От файла";
        Assert.Equal("От файла", Inventory.DisplayName(d));
        d.IntegrationName = "Контакт хол";   // live integration name beats an old imported list
        Assert.Equal("Контакт хол", Inventory.DisplayName(d));
        d.ManualName = "Ръчно";
        Assert.Equal("Ръчно", Inventory.DisplayName(d));
        d.ManualName = null; d.ImportedName = null; d.IntegrationName = null; d.DnsName = null;
        Assert.Equal("NB-NAME", Inventory.DisplayName(d));
        Assert.False(Inventory.NameIsGuess(d));
    }

    [Theory]
    [InlineData("Ел. котел", true)]
    [InlineData("Камера 13 ONVIF", true)]
    [InlineData("02:00:00:00:20:01", false)]   // its own MAC
    [InlineData("02-00-00-00-20-01", false)]
    [InlineData("10.0.0.7", false)]            // an IP
    [InlineData(" ", false)]
    public void HaJunkNamesAreSkipped(string name, bool real) =>
        Assert.Equal(real, HomeAssistantNames.IsRealName(name, "02:00:00:00:20:01", null));

    [Fact]
    public void HaVendorNameIsNotAName()
    {
        Assert.False(HomeAssistantNames.IsRealName("Routerboard com", "02:00:00:00:20:02", "Routerboard.com"));
        Assert.False(HomeAssistantNames.IsRealName("JRC TOKKI Co  Ltd ", "02:00:00:00:20:02", "JRC TOKKI Co.,Ltd."));
        Assert.True(HomeAssistantNames.IsRealName("Точка двор", "02:00:00:00:20:02", "Routerboard.com"));
    }

    [Fact]
    public void HaRegistry_UserNameWins_JunkSkipped_DisabledIgnored()
    {
        var json = """
        [
          {"name":"02:00:00:00:30:01","name_by_user":null,"connections":[["mac","02:00:00:00:30:01"]]},
          {"name":"Smart Fuse PSF","name_by_user":"Ел. котел","connections":[["mac","02-00-00-00-30-01"]]},
          {"name":"Камера 6 ONVIF","name_by_user":null,"connections":[["mac","02:00:00:00:30:02"],["zigbee","x"]]},
          {"name":"Old","name_by_user":null,"disabled_by":"user","connections":[["mac","02:00:00:00:30:03"]]},
          {"name":"No MAC","connections":[]}
        ]
        """;
        var map = HomeAssistantNames.Parse(JsonDocument.Parse(json).RootElement);
        Assert.Equal(2, map.Count);
        Assert.Equal("Ел. котел", map["02:00:00:00:30:01"]);
        Assert.Equal("Камера 6 ONVIF", map["02:00:00:00:30:02"]);
    }

    [Fact]
    public void IntegrationNames_AppliedNow_AndToDevicesThatAppearLater_AndCleared()
    {
        var inv = new Inventory(_db);
        var t = DateTime.UtcNow;
        inv.ApplySweep([S("10.0.0.60", "02:00:00:00:40:01")], t);
        inv.ApplyIntegrationNames("HA", new Dictionary<string, string>
        {
            ["02:00:00:00:40:01"] = "Бойлер",
            ["02:00:00:00:40:02"] = "Котел (още не е в мрежата)",
        });
        Assert.Equal("Бойлер", Inventory.DisplayName(inv.Get("02:00:00:00:40:01")!));

        inv.ApplySweep([S("10.0.0.60", "02:00:00:00:40:01"), S("10.0.0.61", "02:00:00:00:40:02")], t.AddMinutes(2));
        Assert.Equal("Котел (още не е в мрежата)", Inventory.DisplayName(inv.Get("02:00:00:00:40:02")!));

        // removed from HA → the name from that source is cleared; persisted
        inv.ApplyIntegrationNames("HA", new Dictionary<string, string> { ["02:00:00:00:40:02"] = "Котел" });
        var reloaded = new Inventory(_db);
        Assert.Null(reloaded.Get("02:00:00:00:40:01")!.IntegrationName);
        Assert.Equal("Котел", reloaded.Get("02:00:00:00:40:02")!.IntegrationName);
        Assert.Equal("HA", reloaded.Get("02:00:00:00:40:02")!.IntegrationSource);
    }

    [Fact]
    public void T3_3_OneNameOnePlace_RenameIsSeenByEveryReader()
    {
        var inv = new Inventory(_db);
        inv.ApplySweep([S("10.0.0.62", "02:00:00:00:40:03")], DateTime.UtcNow);
        var d = inv.Get("02:00:00:00:40:03")!;
        d.ManualName = "Ново име";
        inv.Update(d);
        Assert.Equal("Ново име", Inventory.DisplayName(new Inventory(_db).Get("02:00:00:00:40:03")!));
    }
}
