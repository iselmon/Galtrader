using System.Net;
using System.Net.Sockets;
using Galtrader.Core;

namespace Galtrader.Server;

/// <summary>
/// Hosts the shared galaxy and runs one GameSession per TCP connection.
/// Usage: Galtrader.Server [--config galtrader.conf] [--port 6417] [--data dir] [--bang]
/// </summary>
public static class Program
{
    private static readonly object LogLock = new();
    private static string _logPath;
    private static GalaxyStore _store;
    private static SessionRegistry _registry;
    private static TcpListener _listener;
    private static volatile bool _stopping;

    public static int Main(string[] args)
    {
        string configPath = null, dataDir = null;
        int? port = null;
        bool bang = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--config" when i + 1 < args.Length: configPath = args[++i]; break;
                case "--port" when i + 1 < args.Length: port = int.Parse(args[++i]); break;
                case "--data" when i + 1 < args.Length: dataDir = args[++i]; break;
                case "--bang": bang = true; break;
                case "-h":
                case "--help":
                    Console.WriteLine("Galtrader.Server [--config galtrader.conf] [--port N] [--data dir] [--bang]");
                    return 0;
            }
        }
        configPath ??= FindConfig();
        var cfg = GameConfig.Load(configPath);
        if (port.HasValue) cfg.TelnetPort = port.Value;
        string baseDir = dataDir ?? ResolveBaseDir(cfg, configPath);
        Directory.CreateDirectory(baseDir);
        cfg.BaseDir = baseDir;
        _logPath = Path.IsPathRooted(cfg.LogFile) ? cfg.LogFile : Path.Combine(baseDir, cfg.LogFile);

        Log($"Galactic Trader v. {GameData.Version} server starting (security {cfg.Security}, config {Path.GetFullPath(configPath)})");
        Log($"Difficulty: {cfg.DifficultySummary()}");
        _store = GalaxyStore.Load(cfg, Path.Combine(baseDir, "galaxy.json"));
        _store.Log = Log;
        int parked = _store.ParkOrphanedPlayers();
        if (parked > 0) Log($"{parked} trader(s) from the previous run were placed in suspended animation.");
        if (_store.NumPlanets == 0 || bang)
        {
            Log("Please wait while I set off the Big Bang...");
            _store.BigBang(new Random());
            _store.Save();
            Log($"Galaxy created with {_store.NumPlanets} planets.");
        }
        else
        {
            Log($"Galaxy loaded: {_store.NumPlanets} planets, {_store.Saves.Count} suspended trader(s), {_store.Accounts.Count} account(s).");
            int moved = _store.EnsureConnectivity(new Random());
            if (moved > 0)
            {
                _store.Save();
                Log($"{moved} isolated world(s) were moved into jump range of the rest of the galaxy.");
            }
        }
        _registry = new SessionRegistry();

        _listener = TcpListener.Create(cfg.TelnetPort);
        try
        {
            _listener.Start();
        }
        catch (SocketException ex)
        {
            Log($"Cannot listen on port {cfg.TelnetPort}: {ex.Message}");
            return 1;
        }
        Log($"Listening on TCP port {cfg.TelnetPort}.  Connect with Galtrader.Client or: telnet localhost {cfg.TelnetPort}");

        var acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "accept" };
        acceptThread.Start();
        var saveThread = new Thread(() => AutoSaveLoop(cfg.SaveIntervalSeconds)) { IsBackground = true, Name = "autosave" };
        saveThread.Start();

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            _stopping = true;
        };

        AdminConsole();

        Log("Shutting down...");
        _stopping = true;
        try { _listener.Stop(); } catch { }
        _store.Save();
        Log("Galaxy saved.  Goodbye.");
        return 0;
    }

    private static string FindConfig()
    {
        foreach (var candidate in new[]
                 {
                     "galtrader.conf",
                     Path.Combine(AppContext.BaseDirectory, "galtrader.conf"),
                     Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "galtrader.conf")
                 })
        {
            if (File.Exists(candidate)) return Path.GetFullPath(candidate);
        }
        return "galtrader.conf";
    }

    private static string ResolveBaseDir(GameConfig cfg, string configPath)
    {
        string dir = cfg.BaseDir;
        if (string.IsNullOrWhiteSpace(dir) || dir == ".") dir = "data";
        if (Path.IsPathRooted(dir)) return dir;
        // the shipped conf used a unix home path; fall back to a data folder next to the config
        if (dir.StartsWith('/')) dir = "data";
        string configDir = Path.GetDirectoryName(Path.GetFullPath(configPath)) ?? ".";
        return Path.GetFullPath(Path.Combine(configDir, dir));
    }

    private static void AcceptLoop()
    {
        while (!_stopping)
        {
            TcpClient client;
            try
            {
                client = _listener.AcceptTcpClient();
            }
            catch (Exception) when (_stopping)
            {
                return;
            }
            catch (Exception ex)
            {
                Log("accept failed: " + ex.Message);
                Thread.Sleep(500);
                continue;
            }
            var thread = new Thread(() => RunSession(client)) { IsBackground = true, Name = "session" };
            thread.Start();
        }
    }

    private static void RunSession(TcpClient client)
    {
        using var term = new TcpTerminal(client);
        Log($"connection from {term.RemoteName}");
        GameSession session = null;
        try
        {
            term.Negotiate();
            session = new GameSession(_store, term, _registry, Log);
            session.Run();
        }
        catch (DisconnectedException) { }
        catch (Exception ex)
        {
            Log($"session {term.RemoteName} crashed: {ex}");
        }
        finally
        {
            _store.SaveIfDirty();
            Log($"connection {term.RemoteName} closed" + (session != null && !string.IsNullOrEmpty(session.Username) ? $" ({session.Username})" : ""));
        }
    }

    private static void AutoSaveLoop(int intervalSeconds)
    {
        while (!_stopping)
        {
            Thread.Sleep(intervalSeconds * 1000);
            try { _store.SaveIfDirty(); }
            catch (Exception ex) { Log("autosave failed: " + ex.Message); }
        }
    }

    private static void AdminConsole()
    {
        if (Console.IsInputRedirected)
        {
            while (!_stopping) Thread.Sleep(250);
            return;
        }
        Console.WriteLine("Server console - type 'help' for commands.");
        while (!_stopping)
        {
            Console.Write("GALSERVER> ");
            string line;
            try { line = Console.ReadLine(); }
            catch (Exception) { line = null; }
            if (line == null)
            {
                Thread.Sleep(250);
                continue;
            }
            var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            switch (parts[0].ToLowerInvariant())
            {
                case "help":
                case "?":
                    Console.WriteLine("  who       connected sessions");
                    Console.WriteLine("  players   traders currently in the game");
                    Console.WriteLine("  saves     traders in suspended animation");
                    Console.WriteLine("  scores    hall of fame");
                    Console.WriteLine("  planets   list the galaxy");
                    Console.WriteLine("  save      write galaxy.json now");
                    Console.WriteLine("  bang      destroy and recreate the galaxy (only when nobody is playing)");
                    Console.WriteLine("  unlock ID clear a CTRL-C lockout on a suspended trader");
                    Console.WriteLine("  quit      save and stop the server");
                    break;
                case "who":
                    foreach (var s in _registry.Sessions)
                        Console.WriteLine($"  {s.RemoteName,-24} {s.Username,-5} {s.PersonalName,-14} in game: {s.InGame}  since {s.Started.ToLocalTime():HH:mm:ss}");
                    if (_registry.Count == 0) Console.WriteLine("  nobody connected");
                    break;
                case "players":
                    lock (_store.Sync)
                    {
                        foreach (var kv in _store.Players)
                            Console.WriteLine($"  {kv.Key} {kv.Value.PersonalName,-14} planet {_store.Planet(kv.Value.Planet)?.Name,-10} credits {kv.Value.Credits,10:0} score {kv.Value.Score,8:0} legal {GameData.Legal[Math.Clamp(kv.Value.Legal, 1, 5)]}");
                        if (_store.Players.Count == 0) Console.WriteLine("  no traders in the game");
                    }
                    break;
                case "saves":
                    lock (_store.Sync)
                    {
                        foreach (var kv in _store.Saves)
                            Console.WriteLine($"  {kv.Key} {kv.Value.PersonalName,-14} planet {_store.Planet(kv.Value.Planet)?.Name,-10} credits {kv.Value.Credits,10:0} {(kv.Value.Date1 == 11 ? "LOCKED (CTRL-C)" : "")}");
                        if (_store.Saves.Count == 0) Console.WriteLine("  no suspended traders");
                    }
                    break;
                case "scores":
                    lock (_store.Sync)
                    {
                        for (int i = 1; i <= GameData.MaxScores; i++)
                        {
                            var e = _store.Scores[i];
                            if (e.Name.Trim().Length > 0)
                                Console.WriteLine($"  {i,2}. {e.Name,-10} {e.Score,8} {e.Rank,-12} kills {e.Ships,4:0} assets {e.Money,10:0}");
                        }
                    }
                    break;
                case "planets":
                    lock (_store.Sync)
                    {
                        for (int i = 1; i <= _store.NumPlanets; i++)
                        {
                            var p = _store.Planet(i);
                            Console.WriteLine($"  {i,3} {p.Name,-10} zone {GameData.Zone[p.Zone],-12} tech {p.Tech,2} pop {p.Population,2} law {p.Law,2} gov {p.Government,2} trade {p.Trade,2} at ({p.Xp},{p.Yp})");
                        }
                    }
                    break;
                case "save":
                    _store.Save();
                    Console.WriteLine("  saved.");
                    break;
                case "bang":
                    lock (_store.Sync)
                    {
                        if (_store.Players.Count > 0 || _registry.Count > 0)
                        {
                            Console.WriteLine("  traders are in the game - the Big Bang must wait until they leave.");
                            break;
                        }
                        Console.Write("  Previous Galaxy Saved.  Do you want to keep it (y/n) ");
                        var ans = Console.ReadLine();
                        if (ans != null && ans.Trim().Equals("n", StringComparison.OrdinalIgnoreCase))
                        {
                            Console.WriteLine("  Please wait while I set off the Big Bang...");
                            _store.BigBang(new Random());
                            _store.Save();
                            Console.WriteLine($"  galaxy recreated with {_store.NumPlanets} planets.");
                        }
                    }
                    break;
                case "unlock" when parts.Length > 1:
                    lock (_store.Sync)
                    {
                        var id = parts[1].ToUpperInvariant();
                        if (_store.Saves.TryGetValue(id, out var rec))
                        {
                            rec.Date1 = 0;
                            _store.MarkDirty();
                            Console.WriteLine($"  {id} unlocked.");
                        }
                        else Console.WriteLine("  no such suspended trader.");
                    }
                    break;
                case "quit":
                case "exit":
                case "shutdown":
                    _stopping = true;
                    break;
                default:
                    Console.WriteLine("  unknown command - try 'help'");
                    break;
            }
        }
    }

    public static void Log(string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}";
        lock (LogLock)
        {
            Console.WriteLine(line);
            try
            {
                if (_logPath != null) File.AppendAllText(_logPath, line + Environment.NewLine);
            }
            catch { }
        }
    }
}
