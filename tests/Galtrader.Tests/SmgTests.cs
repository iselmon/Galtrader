using Galtrader.Core;
using Galtrader.Core.Smg;
using Xunit;

namespace Galtrader.Tests;

public class SmgTests
{
    [Fact]
    public void PutLineScrollsWhenDisplayIsFull()
    {
        var d = new VirtualDisplay("t", 2, 10);
        d.PutLine("one");
        d.PutLine("two");
        d.PutLine("three");
        Assert.Equal("two       ", d.RowText(1));
        Assert.Equal("three     ", d.RowText(2));
    }

    [Fact]
    public void PutLineAtCursorClearsRestOfLine()
    {
        var d = new VirtualDisplay("t", 3, 20);
        d.PutLine("CONDITION: OLDVALUE");
        d.SetCursorAbs(1, 12);
        d.PutLine("RED");
        Assert.Equal("CONDITION: RED      ", d.RowText(1));
    }

    [Fact]
    public void PasteboardComposesBorderAndTopmostWins()
    {
        var term = new ScriptedTerminal();
        var pb = new Pasteboard(term);
        var a = new VirtualDisplay("a", 2, 10, border: true);
        var b = new VirtualDisplay("b", 1, 5);
        a.PutLine("AAAAAAAAAA");
        a.PutLine("AAAAAAAAAA");
        b.PutLine("BBBBB");
        pb.Paste(a, 3, 2);
        pb.Paste(b, 3, 2);
        Assert.Equal("+----------+", pb.ScreenRow(2).Substring(0, 12));
        Assert.Equal("|BBBBBAAAAA|", pb.ScreenRow(3).Substring(0, 12));
        Assert.Equal("|AAAAAAAAAA|", pb.ScreenRow(4).Substring(0, 12));
        Assert.Equal("+----------+", pb.ScreenRow(5).Substring(0, 12));
        // re-pasting a brings it to the top
        pb.Paste(a, 3, 2);
        Assert.Equal("|AAAAAAAAAA|", pb.ScreenRow(3).Substring(0, 12));
        pb.Flush(null);
        Assert.Contains("\x1b[2J", term.Output);
        Assert.Contains("AAAAAAAAAA", term.Output);
    }

    [Fact]
    public void StatusLineFormatsLikeTheOriginal()
    {
        var term = new ScriptedTerminal();
        var disp = new Display(term);
        disp.SetupNormal();
        disp.DPos = 16000; disp.DDir = 1; disp.DEnergy = 100; disp.DMissiles = 2; disp.DFuel = 10; disp.DCredits = 150;
        disp.StatusLine();
        var row = disp.Pb.ScreenRow(1);
        Assert.StartsWith("Pos: 16000  Dir: 1    Energy: 100  Missiles: 2     Fuel: 10     Credits: 150", row);
    }

    [Fact]
    public void BasicHelpersBehaveLikeVaxBasic()
    {
        Assert.Equal("2000", Basic.Str(2000));
        Assert.Equal("1.5", Basic.Str(1.5));
        Assert.Equal("-5", Basic.Str(-5));
        Assert.Equal("a b c", Basic.EditInput("  a   b \t c  "));
        Assert.True(Basic.TryVal(" 42 ", out var v) && v == 42);
        Assert.False(Basic.TryVal("abc", out _));
        Assert.True(Basic.TryVal("", out var z) && z == 0);
        Assert.Equal("", Basic.Space(-3));
        Assert.True(Basic.StrEq("ABCX", "ABCX   "));
        Assert.Equal("bcd", Basic.Mid("abcde", 2, 3));
    }

    [Fact]
    public void PlanetNamesAreShort()
    {
        var rnd = new Random(1);
        for (int i = 0; i < 500; i++)
        {
            var n = PlanetNameGenerator.Generate(rnd);
            Assert.InRange(n.Length, 1, 10);
            Assert.DoesNotContain(" ", n);
        }
    }

    [Fact]
    public void BigBangCreatesConfiguredNumberOfPlanets()
    {
        var cfg = new GameConfig { NumPlanets = 60 };
        var store = new GalaxyStore(cfg, Path.Combine(Path.GetTempPath(), "gt-test-" + Guid.NewGuid() + ".json"));
        store.BigBang(new Random(7));
        Assert.Equal(60, store.NumPlanets);
        Assert.All(store.Planets, p =>
        {
            Assert.InRange(p.Zone, 1, 10);
            Assert.InRange(p.Tech, 1, 10);
            Assert.InRange(p.Law, 1, 10);
            Assert.InRange(p.Trade, 1, 12);
            Assert.InRange(p.Government, 1, 10);
            Assert.InRange(p.Population, 1, 10);
        });
        Assert.Equal(60, store.Planets.Select(p => p.Name).Distinct().Count());
    }

    [Fact]
    public void EveryWorldIsReachableAndStartPlanetHasNeighbours()
    {
        for (int seed = 1; seed <= 25; seed++)
        {
            var cfg = new GameConfig { NumPlanets = 100 };
            var store = new GalaxyStore(cfg, Path.Combine(Path.GetTempPath(), "gt-test-" + Guid.NewGuid() + ".json"));
            var rnd = new Random(seed);
            store.BigBang(rnd);
            Assert.Equal(1, store.ComponentCount(GalaxyStore.ConnectRange));
            for (int i = 1; i <= store.NumPlanets; i++)
                Assert.True(store.NeighboursWithin(i, GalaxyStore.ConnectRange) >= 1, $"seed {seed}: {store.Planet(i).Name} is isolated");
            int start = store.PickStartingPlanet(rnd);
            Assert.True(store.NeighboursWithin(start, GalaxyStore.ConnectRange) >= 2);
        }
    }

    [Fact]
    public void EnsureConnectivityRepairsAnIsolatedWorld()
    {
        var cfg = new GameConfig { NumPlanets = 50 };
        var store = new GalaxyStore(cfg, Path.Combine(Path.GetTempPath(), "gt-test-" + Guid.NewGuid() + ".json"));
        store.BigBang(new Random(3));
        // strand one world far outside the cluster, like EQUIPIT at (11,37) was
        var lonely = store.Planet(7);
        lonely.Xp = 70; lonely.Yp = 70;
        Assert.Equal(0, store.NeighboursWithin(7, GalaxyStore.ConnectRange));
        int moved = store.EnsureConnectivity(new Random(4));
        Assert.True(moved >= 1);
        Assert.True(store.NeighboursWithin(7, GalaxyStore.ConnectRange) >= 1);
        Assert.Equal(1, store.ComponentCount(GalaxyStore.ConnectRange));
        Assert.Same(lonely, store.Planet(7));   // keeps its name and index, so saved traders still point at it
    }
}
