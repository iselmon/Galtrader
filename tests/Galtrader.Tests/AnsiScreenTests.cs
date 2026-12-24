using Galtrader.Core;
using Galtrader.Core.Terminal;
using Xunit;

namespace Galtrader.Tests;

public class AnsiScreenTests
{
    [Fact]
    public void PositionsTextWithCursorAddressing()
    {
        var s = new AnsiScreen();
        s.Feed("\x1b[2J\x1b[3;5HHello\x1b[24;1Hbottom");
        Assert.Equal("    Hello", s.RowText(3));
        Assert.Equal("bottom", s.RowText(24));
        Assert.Equal(24, s.CursorRow);
        Assert.Equal(7, s.CursorCol);
    }

    [Fact]
    public void TracksBoldBlinkAndReverse()
    {
        var s = new AnsiScreen();
        s.Feed("\x1b[1;1H\x1b[0;1mB\x1b[0;7mR\x1b[0;5mL\x1b[0mN");
        Assert.Equal(CellAttr.Bold, s.AttrAt(1, 1));
        Assert.Equal(CellAttr.Reverse, s.AttrAt(1, 2));
        Assert.Equal(CellAttr.Blink, s.AttrAt(1, 3));
        Assert.Equal(CellAttr.None, s.AttrAt(1, 4));
        Assert.Equal("BRLN", s.RowText(1));
    }

    [Fact]
    public void CarriageReturnLineFeedAndBackspaceBehaveLikeATerminal()
    {
        var s = new AnsiScreen(3, 10);
        s.Feed("one\r\ntwo\r\nthree\r\nfour");          // fourth line scrolls the first away
        Assert.Equal("two", s.RowText(1));
        Assert.Equal("three", s.RowText(2));
        Assert.Equal("four", s.RowText(3));
        s.Feed("\b \b");                               // the server's rubout sequence
        Assert.Equal("fou", s.RowText(3));
        Assert.Equal(4, s.CursorCol);
    }

    [Fact]
    public void EraseAndUnknownSequencesAreHandled()
    {
        var s = new AnsiScreen(4, 10);
        s.Feed("\x1b[1;1Haaaaaaaaaa\x1b[2;1Hbbbbbbbbbb\x1b[2;4H\x1b[K");
        Assert.Equal("aaaaaaaaaa", s.RowText(1));
        Assert.Equal("bbb", s.RowText(2));
        s.Feed("\x1b[?25l\x1b[31;42m\x1b[5A\x1b(B\x1b[2J");  // hide cursor, colours, cursor up, charset, clear
        Assert.False(s.CursorVisible);
        Assert.Equal("", s.RowText(1));
        s.Feed("\x1b[?25h");
        Assert.True(s.CursorVisible);
    }

    [Fact]
    public void ChangedEventFiresOncePerFeed()
    {
        var s = new AnsiScreen();
        int n = 0;
        s.Changed += () => n++;
        s.Feed("abc\x1b[2;2Hdef");
        Assert.Equal(1, n);
    }

    /// <summary>
    /// Plays the opening of a real game through a scripted terminal, feeds everything the
    /// server wrote into the emulator and checks that the emulator shows exactly the
    /// screen the server's own display layer believes it drew.
    /// </summary>
    [Fact]
    public void EmulatorReproducesTheServersScreenDuringAGame()
    {
        var cfg = new GameConfig { NumPlanets = 40, LockWaitSeconds = 5, MaxPlayers = 16 };
        var store = new GalaxyStore(cfg, Path.Combine(Path.GetTempPath(), "gt-test-" + Guid.NewGuid() + ".json"));
        store.BigBang(new Random(42));
        var reg = new SessionRegistry();
        var term = new ScriptedTerminal();
        term.TypeLine("EMU");
        term.TypeLine("y");
        term.TypeLine("");
        term.TypeLine("");
        var session = new GameSession(store, term, reg, _ => { }) { FastMode = true };
        session.Disp.IdlePollMs = 20;

        int mainPrompts = 0;
        int comparisons = 0;
        term.OnEmpty = () =>
        {
            string p = session.Disp.LastPrompt;
            if (p == null) return null;
            switch (p)
            {
                case "--More--": return " ";
                case "Enter your name, Commander> ": return "Tester\r";
                case "Ship to purchase> ": return "2\r";
                case "Your Offer> (0 to abort) ": return "200000\r";
                case "Buy it? (y/n)": return "y\r";
                case "REALLY QUIT? (Y/N) ": return "y\r";
                case "TRADE> ": return "q\r";
                case "MAIN> ":
                {
                    // everything written so far has been flushed: replay it into the emulator
                    var screen = new AnsiScreen();
                    screen.Feed(term.Output);
                    Assert.Equal(Normalize(session.Disp.ScreenText()), Normalize(screen.ScreenText()));
                    comparisons++;
                    mainPrompts++;
                    return mainPrompts switch { 1 => "c\r", 2 => "t\r", 3 => "p\r", _ => "q\r" };
                }
                default: return "\r";
            }
        };
        session.Run();
        Assert.True(comparisons >= 3, $"only {comparisons} screens compared");
        Assert.Contains("You retire.", session.Disp.TranscriptText);
    }

    private static string Normalize(string screen)
    {
        var lines = screen.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd()).ToList();
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return string.Join("\n", lines);
    }
}
