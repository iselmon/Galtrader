using Galtrader.Core;
using Xunit;

namespace Galtrader.Tests;

public class TradeComputerTests
{
    private static PlayerRecord TraderWithData()
    {
        var p = new PlayerRecord { Username = "TCMP", PersonalName = "Tester", Planet = 3 };
        p.Equip[23] = 1;
        var row = new int[GameData.NtCargo + 1];
        row[0] = 2;                                   // samples
        for (int i = 1; i <= GameData.NtCargo; i++) row[i] = 100 + i;
        p.TradeData["LAVE"] = row;
        return p;
    }

    [Fact]
    public void CloneCopiesTheTradeTableDeeply()
    {
        var p = TraderWithData();
        var q = p.Clone();
        q.TradeData["LAVE"][1] = 999;
        q.TradeData["ZAONCE"] = new int[GameData.NtCargo + 1];
        Assert.Equal(101, p.TradeData["LAVE"][1]);
        Assert.False(p.TradeData.ContainsKey("ZAONCE"));
    }

    [Fact]
    public void TradeTableSurvivesSavingAndReloadingTheGalaxy()
    {
        var cfg = new GameConfig { NumPlanets = 20 };
        var path = Path.Combine(Path.GetTempPath(), "gt-test-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new GalaxyStore(cfg, path);
            store.BigBang(new Random(7));
            store.Saves["TCMP"] = TraderWithData();
            store.Save();

            var again = GalaxyStore.Load(cfg, path);
            var p = again.Saves["TCMP"];
            Assert.Equal(2, p.TradeData["LAVE"][0]);
            Assert.Equal(110, p.TradeData["LAVE"][10]);
            Assert.Single(p.TradeData);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void OldSaveFilesWithoutTradeDataStillLoad()
    {
        var cfg = new GameConfig { NumPlanets = 20 };
        var path = Path.Combine(Path.GetTempPath(), "gt-test-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new GalaxyStore(cfg, path);
            store.BigBang(new Random(8));
            store.Saves["OLDR"] = new PlayerRecord { Username = "OLDR" };
            store.Save();
            // strip the property the way a file written by an older build would lack it
            var json = System.Text.RegularExpressions.Regex.Replace(
                File.ReadAllText(path), ",?\\s*\"TradeData\":\\s*\\{\\s*\\}", "");
            Assert.DoesNotContain("TradeData", json);
            File.WriteAllText(path, json);

            var again = GalaxyStore.Load(cfg, path);
            Assert.NotNull(again.Saves["OLDR"].TradeData);
            Assert.Empty(again.Saves["OLDR"].TradeData);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
