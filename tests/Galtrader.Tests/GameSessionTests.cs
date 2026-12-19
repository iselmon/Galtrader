using Galtrader.Core;
using Xunit;

namespace Galtrader.Tests;

public class GameSessionTests
{
    private static GalaxyStore NewStore(int seed = 42)
    {
        var cfg = new GameConfig { NumPlanets = 40, LockWaitSeconds = 5, MaxPlayers = 16 };
        var store = new GalaxyStore(cfg, Path.Combine(Path.GetTempPath(), "gt-test-" + Guid.NewGuid() + ".json"));
        store.BigBang(new Random(seed));
        return store;
    }

    /// <summary>Answers prompts the way a player would, from a script of MAIN> commands.</summary>
    private sealed class Bot
    {
        private readonly GameSession _s;
        private readonly Queue<string> _mainCommands;
        private readonly GalaxyStore _store;
        public int ManualTurns;

        public Bot(GameSession s, GalaxyStore store, IEnumerable<string> mainCommands)
        {
            _s = s;
            _store = store;
            _mainCommands = new Queue<string>(mainCommands);
        }

        /// <summary>Set GT_DUMP_SCREENS=path to append every screen (as seen at each prompt) to a file.</summary>
        private void DumpScreen(string prompt)
        {
            var path = Environment.GetEnvironmentVariable("GT_DUMP_SCREENS");
            if (string.IsNullOrEmpty(path)) return;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"----- {_s.Username} at prompt [{prompt}] -----");
            sb.Append(_s.Disp.ScreenText());
            lock (typeof(Bot)) File.AppendAllText(path, sb.ToString());
        }

        public string Answer()
        {
            string p = _s.Disp.LastPrompt ?? "";
            DumpScreen(p);
            switch (p)
            {
                case "--More--": return " ";
                case "Enter your name, Commander> ": return "Tester\r";
                case "Ship to purchase> ": return "2\r";                // Cobra
                case "Your Offer> (0 to abort) ": return "200000\r";    // list price
                case "Buy it? (y/n)": return "y\r";
                case "MAIN> ": return _mainCommands.Count > 0 ? _mainCommands.Dequeue() + "\r" : "q\r";
                case "REALLY QUIT? (Y/N) ": return "y\r";
                case "TRADE> ": return "q\r";
                case "World to jump to> ":
                {
                    var cur = _s.CurrentPlanet;
                    foreach (var pl in _store.Planets)
                    {
                        if (pl.Name == cur.Name) continue;
                        double d = Math.Sqrt(Math.Pow(pl.Xp - cur.Xp, 2) + Math.Pow(pl.Yp - cur.Yp, 2));
                        if (d <= _s.Fuel) return pl.Name + "\r";
                    }
                    return "\r";
                }
                case "ACTION> ":
                    ManualTurns++;
                    return ManualTurns < 60 ? "a\r" : "ab\r";
                case "PROCEED> (Y/N)": return "n\r";
                case "ABANDON? (Y/N)": return "n\r";
                case "Number of target ship> ":
                case "Target ship> ": return "0\r";
                case "QUANTITY> ": return "0\r";
                case "FLUSH CARGO HOLD? (Y/N)": return "n\r";
                case "Do you want to install it? (Y/N)": return "n\r";
                case "PAY IT? (Y/N)": return "n\r";
                default:
                    if (p.StartsWith("Item to") || p.StartsWith("Amount") || p == "FUEL> " || p == "OPTION> ") return "0\r";
                    return "\r";
            }
        }
    }

    private static (GameSession session, ScriptedTerminal term) NewSession(GalaxyStore store, SessionRegistry reg, string id, IEnumerable<string> mainCommands)
    {
        var term = new ScriptedTerminal();
        // login dialogue
        term.TypeLine(id);
        term.TypeLine("y");       // register
        term.TypeLine("");        // password
        term.TypeLine("");        // confirm
        var session = new GameSession(store, term, reg, _ => { }) { FastMode = true };
        session.Disp.IdlePollMs = 20;
        var bot = new Bot(session, store, mainCommands);
        term.OnEmpty = () => session.Disp.LastPrompt != null ? bot.Answer() : null;
        return (session, term);
    }

    [Fact]
    public void NewTraderCanBuyAShipLookAroundAndRetire()
    {
        var store = NewStore();
        var reg = new SessionRegistry();
        var (session, term) = NewSession(store, reg, "ABC", new[] { "?", "c", "p", "t", "o", "w", "tu", "ba", "q" });
        session.Run();

        string transcript = session.Disp.TranscriptText;
        Assert.Contains("GALACTIC  TRADER", transcript);
        Assert.Contains("CONGRATULATIONS COMMANDER Tester", transcript);
        Assert.Contains("You buy a used Cobra Class free trader.", transcript);
        Assert.Contains("----- Commander Tester ------", transcript);
        Assert.Contains("Data on:", transcript);
        Assert.Contains("Galactic Police Status Report", transcript);
        Assert.Contains("Toggle Controls", transcript);
        Assert.Contains("You retire.", transcript);
        Assert.Contains("Final Score:", transcript);
        Assert.Contains("GALACTIC TRADER     HALL OF FAME", transcript);
        // a score of 0 never makes the hall of fame (needs score > slot score), so the rookie taunt shows
        Assert.Contains("You SUCK big time!  Play again rookie", transcript);
        Assert.Equal("", store.Scores[1].Name);
        Assert.Empty(store.Players);
        Assert.Contains("\x1b[", term.Output);     // ANSI output was produced
    }

    [Fact]
    public void SuspendAndReviveKeepsTheTrader()
    {
        var store = NewStore();
        var reg = new SessionRegistry();
        var (s1, _) = NewSession(store, reg, "DEF", new[] { "su" });
        s1.Run();
        Assert.Contains("Entering suspended animation...", s1.Disp.TranscriptText);
        Assert.True(store.Saves.ContainsKey("DEFX"));
        Assert.Empty(store.Players);

        // second login: password only (account exists), then revive and retire
        var term = new ScriptedTerminal();
        term.TypeLine("DEF");
        term.TypeLine("");
        var s2 = new GameSession(store, term, reg, _ => { }) { FastMode = true };
        s2.Disp.IdlePollMs = 20;
        var bot = new Bot(s2, store, new[] { "c", "q" });
        term.OnEmpty = () => s2.Disp.LastPrompt != null ? bot.Answer() : null;
        s2.Run();
        Assert.Contains("Successful revival from suspended animation.", term.Output);
        Assert.Contains("----- Commander Tester ------", s2.Disp.TranscriptText);
        Assert.False(store.Saves.ContainsKey("DEFX"));
    }

    [Fact]
    public void JumpAndLandOrDieWithoutCrashing()
    {
        var store = NewStore(5);
        var reg = new SessionRegistry();
        var (session, term) = NewSession(store, reg, "JMP", new[] { "j", "l", "c", "j", "l", "q" });
        session.Run();
        string transcript = session.Disp.TranscriptText;
        Assert.Contains("HYPERSPACE DRIVE ENGAGED", transcript);
        Assert.Contains("Jump completed - You are orbiting", transcript);
        bool landedOrDied = transcript.Contains("Landing completed successfully") ||
                            transcript.Contains("REST IN PEACE") ||
                            transcript.Contains("You retire.");
        Assert.True(landedOrDied, "expected the game to reach a landing or an ending");
        Assert.Empty(store.Players);
    }

    [Fact]
    public void TwoTradersCanExchangeComlinkMessages()
    {
        var store = NewStore(9);
        var reg = new SessionRegistry();

        // trader A waits at the MAIN> prompt
        var termA = new ScriptedTerminal();
        termA.TypeLine("AAA"); termA.TypeLine("y"); termA.TypeLine(""); termA.TypeLine("");
        var a = new GameSession(store, termA, reg, _ => { }) { FastMode = true };
        a.Disp.IdlePollMs = 20;
        var botA = new Bot(a, store, Array.Empty<string>());
        bool aIdle = false;
        termA.OnEmpty = () =>
        {
            if (a.Disp.LastPrompt == "MAIN> " && a.InGame) { aIdle = true; return null; }
            return a.Disp.LastPrompt != null ? botA.Answer() : null;
        };
        var threadA = new Thread(a.Run);
        threadA.Start();
        Assert.True(SpinWait.SpinUntil(() => aIdle, TimeSpan.FromSeconds(20)), "trader A never reached the main prompt");

        // trader B logs in, sends a message to A, broadcasts, and retires
        var termB = new ScriptedTerminal();
        termB.TypeLine("BBB"); termB.TypeLine("y"); termB.TypeLine(""); termB.TypeLine("");
        var b = new GameSession(store, termB, reg, _ => { }) { FastMode = true };
        b.Disp.IdlePollMs = 20;
        var botB = new Bot(b, store, new[] { "s", "b", "q" });
        termB.OnEmpty = () => b.Disp.LastPrompt switch
        {
            "SEND TO> " => "AAAX\r",
            "MESSAGE> " => "hello there commander\r",
            "CHANNEL (RETURN for public)> " => "\r",
            null => null,
            _ => botB.Answer()
        };
        b.Run();
        Assert.Contains("hello there commander", store.Players["AAAX"].Message + a.Disp.TranscriptText);

        Assert.True(SpinWait.SpinUntil(() => a.Disp.TranscriptText.Contains("hello there commander"), TimeSpan.FromSeconds(10)),
            "trader A did not receive the message while idle");
        Assert.Contains("BBBX has just been granted a trading license", a.Disp.TranscriptText);
        Assert.Contains("BBBX has retired", a.Disp.TranscriptText);

        // let A quit
        aIdle = false;
        termA.OnEmpty = () => a.Disp.LastPrompt != null ? botA.Answer() : null;
        Assert.True(threadA.Join(TimeSpan.FromSeconds(20)), "trader A did not finish");
        Assert.Empty(store.Players);
    }

    [Fact]
    public void DisconnectParksTraderInSuspendedAnimation()
    {
        var store = NewStore(3);
        var reg = new SessionRegistry();
        var term = new ScriptedTerminal();
        term.TypeLine("DIS"); term.TypeLine("y"); term.TypeLine(""); term.TypeLine("");
        var s = new GameSession(store, term, reg, _ => { }) { FastMode = true };
        s.Disp.IdlePollMs = 20;
        var bot = new Bot(s, store, Array.Empty<string>());
        term.OnEmpty = () =>
        {
            if (s.Disp.LastPrompt == "MAIN> " && s.InGame) { term.Close(); return null; }
            return s.Disp.LastPrompt != null ? bot.Answer() : null;
        };
        s.Run();
        Assert.True(store.Saves.ContainsKey("DISX"));
        Assert.Empty(store.Players);
        Assert.False(reg.IsOnline("DISX"));
    }
}
