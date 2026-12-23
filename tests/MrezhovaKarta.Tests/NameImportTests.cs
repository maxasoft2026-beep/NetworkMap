using MrezhovaKarta.Core;

namespace MrezhovaKarta.Tests;

public class NameImportTests
{
    private static List<string> R(params string[] cells) => [.. cells];

    [Fact]
    public void FindsNameColumn_SkipsPasswords_AndPrefersUniqueCompleteRows()
    {
        var sheet = new SheetData("Лист1",
        [
            R("", "IP", "TCP Port", "MAC", "CloudID", "", "потребител", "парола", "Статус"),
            R("1", "10.0.0.20", "34567", "02:00:00:00:01:01", "cid1", "Рекордер 1", "admin", "SECRET-1", "в мрежата"),
            R("2", "10.0.0.53", "34567", "02:00:00:00:01:02", "cid2", "Камера двор", "admin", "SECRET-2", "в мрежата"),
            // rows "copied down" in Excel: same filler name on many different MACs
            R("", "10.0.0.31", "34567", "02:00:00:00:01:03", "cid3", "Камера копие", "admin", "*", ""),
            R("", "10.0.0.53", "34567", "02:00:00:00:01:02", "cid2", "Камера копие", "admin", "*", ""),
            R("", "10.0.0.20", "34567", "02:00:00:00:01:01", "cid1", "Камера копие", "admin", "*", ""),
            R("", "", "", "", "", "", "", "", ""),
            R("Разни стари:", "", "", "", "", "", "", "", ""),
        ]);
        var result = NameImport.Extract([sheet]);

        Assert.DoesNotContain(result, c => c.Name.Contains("SECRET") || c.Name == "admin" || c.Name.StartsWith("cid"));
        Assert.Equal("Рекордер 1", result.Single(c => c.Mac == "02:00:00:00:01:01").Name);
        Assert.Equal("Камера двор", result.Single(c => c.Mac == "02:00:00:00:01:02").Name);
        var only = result.Single(c => c.Mac == "02:00:00:00:01:03");
        Assert.Equal("Камера копие", only.Name);
        Assert.True(only.Uncertain);
        Assert.Equal("10.0.0.31", only.Ip);
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void SheetWithoutNamesGivesNothing()
    {
        var sheet = new SheetData("Sheet1",
        [
            R("IP", "TCP Port", "MAC", "CloudID"),
            R("10.0.0.6", "34567", "02:00:00:00:01:04", "cloud-id-1"),
        ]);
        Assert.Empty(NameImport.Extract([sheet]));
    }

    [Fact]
    public void SimpleCsvStyle()
    {
        var sheet = new SheetData("names.csv",
        [
            R("MAC", "Име"),
            R("02-00-00-00-01-05", "Котел"),
            R("02:00:00:00:01:06", "Инвертор"),
        ]);
        var r = NameImport.Extract([sheet]);
        Assert.Equal(["Котел", "Инвертор"], r.Select(x => x.Name));
        Assert.All(r, x => Assert.False(x.Uncertain));
    }
}
