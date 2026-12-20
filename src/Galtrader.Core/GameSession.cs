using System.Text;

namespace Galtrader.Core;

/// <summary>
/// One player's game: the port of gal_trader4.bas. The original was one process per
/// player talking to shared RMS files; here it is one object per connection talking
/// to the shared <see cref="GalaxyStore"/>. Line numbers / labels of the original
/// are noted on each routine.
/// </summary>
public sealed partial class GameSession
{
    private const int TRUE = 1, FALSE = 0;

    private readonly GalaxyStore _store;
    private readonly GameConfig _cfg;
    private readonly ITerminal _term;
    private readonly SessionRegistry _registry;
    private readonly Action<string> _log;
    private readonly Random _rnd = new();

    public Display Disp { get; }

    /// <summary>Skip the real-time pauses (tests).</summary>
    public bool FastMode { get; set; }

    // ------------------------- record buffers -------------------------
    private PlayerRecord pr = new();            // your info
    private PlayerRecord op = new();            // other player buffer (playermap)
    private PlanetInfo pt = new();              // static stats on current planet (planetmap)
    private readonly ActionRecord act = new();  // actionmap: planetaction, noship, t(), c()

    private Target[] t => act.T;
    private CargoMarket[] c => act.C;
    private double noship { get => act.NoShip; set => act.NoShip = value; }

    // equipment / ship sales state on the current planet (per session, like the original)
    private readonly double[] eprice = new double[GameData.NtEquip + 1];
    private readonly bool[] soldHere = new bool[GameData.NtShips + 1];
    private readonly double[] negCost = new double[GameData.NtShips + 1];
    private readonly int[] temperature = new int[GameData.NtShips + 1];
    private double fuelprice, factor;

    // ------------------------- game state -------------------------
    private int melt;
    private bool scannerOn, newSmg;
    private string revived = "";
    private string menumode = "none";
    private int policeMode, superUserMode, debug, ecmStatus;
    private string lastRecipient = "";
    private readonly string[] gOption = new string[7];
    private int numevents;
    private readonly GameEvent[] ev = new GameEvent[GameData.MaxEvents + 1];
    private readonly int[,] tracomp = new int[GameData.MaxPlanets + 1, GameData.NtCargo + 4];
    private readonly int[] exist = new int[GameData.MaxShips + 1];
    private int quit;
    private bool loanReject;
    private int nearImportant;
    private double nearest;
    private int jumpFlag;
    private int actionMove, actionFree, actionCombat;
    private int mine;
    private double damage;
    private int oldplanet;
    private bool fakeId;

    // ------------------------- lock bookkeeping -------------------------
    private readonly bool[] held = new bool[5];
    private string curPlayerKey, curActionKey;

    public string Username => pr.Username;
    public string PersonalName => pr.PersonalName;
    public PlanetInfo CurrentPlanet => pt;
    public double Fuel => pr.Fuel;
    public bool InGame { get; private set; }
    public string RemoteName => _term.RemoteName;
    public DateTime Started { get; } = DateTime.UtcNow;

    public GameSession(GalaxyStore store, ITerminal term, SessionRegistry registry, Action<string> log)
    {
        _store = store;
        _cfg = store.Config;
        _term = term;
        _registry = registry;
        _log = log ?? (_ => { });
        Disp = new Display(term);
        Disp.OnIdle = IdlePoll;
        Disp.BeforeBlockingRead = FreeAll;     // never hold record locks while waiting for a key
        for (int i = 0; i < ev.Length; i++) ev[i] = new GameEvent();
        registry.Add(this);
    }

    private double rnd => _rnd.NextDouble();
    private static double Int(double v) => Math.Floor(v);
    private static string Str(double v) => Basic.Str(v);
    private static ShipStats s(int n) => GameData.Ship(n);
    private int numplanets => _store.NumPlanets;
    private string name(int planet) => _store.Planet(planet)?.Name ?? "";
    private PlanetInfo planet(int i) => _store.Planet(i);

    private double Val(string str)
    {
        if (Basic.TryVal(str, out var v)) return v;
        Disp.TextLine("Numeric input expected - Re-enter.");
        return 0;
    }

    private void SleepSeconds(int seconds)
    {
        if (!FastMode) Thread.Sleep(seconds * 1000);
    }

    // ==================================================================
    //                    record channel emulation
    // ==================================================================
    private void Lock(int ch)
    {
        if (held[ch]) return;
        if (!Monitor.TryEnter(_store.Sync, TimeSpan.FromSeconds(_cfg.LockWaitSeconds)))
            throw new LockTimeoutException();
        held[ch] = true;
    }

    private void Free(int ch)
    {
        if (!held[ch]) return;
        held[ch] = false;
        Monitor.Exit(_store.Sync);
    }

    private void FreeAll()
    {
        for (int ch = 0; ch < held.Length; ch++) Free(ch);
    }

    private bool AnyHeld() => held.Any(h => h);

    // ---- channel 1: planets (read only) ----
    private bool PlanetGet(string planetName)
    {
        int idx = _store.FindPlanetIndex(planetName);
        if (idx == 0) return false;
        pt = _store.Planet(idx);
        return true;
    }

    // ---- channel 2: players ----
    private bool PlayerGet(string key)
    {
        Lock(2);
        lock (_store.Sync)
        {
            if (_store.Players.TryGetValue(key, out var rec))
            {
                op = rec.Clone();
                curPlayerKey = key;
                return true;
            }
        }
        curPlayerKey = null;
        Free(2);
        return false;
    }

    /// <summary>GET #2, KEY GT key</summary>
    private bool PlayerGetNext(string key)
    {
        Lock(2);
        lock (_store.Sync)
        {
            foreach (var kv in _store.Players)
            {
                if (string.CompareOrdinal(kv.Key, key) > 0)
                {
                    op = kv.Value.Clone();
                    curPlayerKey = kv.Key;
                    return true;
                }
            }
        }
        curPlayerKey = null;
        Free(2);
        return false;
    }

    /// <summary>FIND #2: locate and lock without transferring data.</summary>
    private bool PlayerFind(string key)
    {
        Lock(2);
        lock (_store.Sync)
        {
            if (_store.Players.ContainsKey(key))
            {
                curPlayerKey = key;
                return true;
            }
        }
        curPlayerKey = null;
        Free(2);
        return false;
    }

    private void PlayerUpdate()
    {
        if (curPlayerKey == null) return;
        lock (_store.Sync)
        {
            if (_store.Players.ContainsKey(curPlayerKey))
            {
                var clone = op.Clone();
                clone.Username = curPlayerKey;
                _store.Players[curPlayerKey] = clone;
                _store.MarkDirty();
            }
        }
    }

    private void PlayerPut()
    {
        lock (_store.Sync)
        {
            _store.Players[op.Username] = op.Clone();
            curPlayerKey = op.Username;
            _store.MarkDirty();
        }
    }

    private void PlayerDelete()
    {
        if (curPlayerKey == null) return;
        lock (_store.Sync)
        {
            _store.Players.Remove(curPlayerKey);
            _store.MarkDirty();
        }
        curPlayerKey = null;
    }

    private void PlayerFree() => Free(2);

    // ---- channel 3: action records ----
    private bool ActionGet(string planetName)
    {
        Lock(3);
        lock (_store.Sync)
        {
            if (_store.Actions.TryGetValue(planetName, out var rec))
            {
                act.CopyFrom(rec);
                curActionKey = planetName;
                return true;
            }
        }
        curActionKey = null;
        Free(3);
        return false;
    }

    private void ActionUpdate()
    {
        if (curActionKey == null) return;
        lock (_store.Sync)
        {
            if (_store.Actions.ContainsKey(curActionKey))
                _store.Actions[curActionKey] = act.Clone();
        }
    }

    private void ActionPut()
    {
        lock (_store.Sync)
        {
            _store.Actions[act.PlanetName] = act.Clone();
            curActionKey = act.PlanetName;
        }
    }

    private void ActionDelete()
    {
        if (curActionKey == null) return;
        lock (_store.Sync) _store.Actions.Remove(curActionKey);
        curActionKey = null;
    }

    private void ActionFree() => Free(3);

    // ---- channel 4: suspended games ----
    private bool SaveGet(string key)
    {
        lock (_store.Sync)
        {
            if (_store.Saves.TryGetValue(key, out var rec))
            {
                op = rec.Clone();
                return true;
            }
        }
        return false;
    }

    private void SavePut()
    {
        lock (_store.Sync)
        {
            _store.Saves[op.Username] = op.Clone();
            _store.MarkDirty();
        }
    }

    private void SaveDelete(string key)
    {
        lock (_store.Sync)
        {
            if (_store.Saves.Remove(key)) _store.MarkDirty();
        }
    }

    private static bool HasMessage(PlayerRecord r) => !string.IsNullOrEmpty(r.Message) && r.Message[0] != ' ';

    // ==================================================================
    //                       line mode I/O (pre-SMG)
    // ==================================================================
    private void Print(string text = "")
    {
        _term.Write(text + "\r\n");
        _term.Flush();
    }

    private string InputLine(string prompt, bool echo = true)
    {
        _term.Write(prompt);
        _term.Flush();
        var sb = new StringBuilder();
        while (true)
        {
            int k = _term.ReadKey(60_000);
            if (k == -1) continue;
            if (k == 3) throw new CtrlCException();
            if (k == 13 || k == 10) break;
            if (k == 127 || k == 8)
            {
                if (sb.Length > 0)
                {
                    sb.Length--;
                    if (echo) { _term.Write("\b \b"); _term.Flush(); }
                }
                continue;
            }
            if (k < 32 || k > 126) continue;
            if (sb.Length >= 60) continue;
            sb.Append((char)k);
            if (echo) { _term.Write(((char)k).ToString()); _term.Flush(); }
        }
        _term.Write("\r\n");
        _term.Flush();
        return sb.ToString().Trim();
    }

    // ==================================================================
    //                              Run
    // ==================================================================
    public void Run()
    {
        bool loggedIn = false;
        try
        {
            try
            {
                loggedIn = Login();
                if (!loggedIn) return;
                Startup();
                MainLoop();
            }
            catch (GameOverException)
            {
                GameOver();
            }
            catch (SuspendException)
            {
                Suspend();
            }
            catch (CtrlCException)
            {
                // global error handler, err=28
                if (InGame)
                {
                    Disp.TextLine("CTRL-C TRAP!  Auto-SUing game.");
                    pr.Date1 = 11;
                    Suspend();
                }
            }
            catch (LockTimeoutException)
            {
                FreeAll();
                if (InGame)
                {
                    Disp.TextLine("A File Lock condition has been detected for 60 seconds.");
                    Disp.TextLine("SUing game and exiting - please wait a while and try again.");
                    Suspend();
                }
            }
            catch (RecordNotFoundException ex)
            {
                FreeAll();
                _log($"[{pr.Username}] {ex.Message}");
                if (InGame) CrashSuspend(ex);
            }
        }
        catch (ProgramExitException) { }
        catch (CtrlCException) { }
        catch (DisconnectedException)
        {
            FreeAll();
            Disp.Mute();
            HandleDisconnect();
        }
        catch (Exception ex)
        {
            FreeAll();
            _log($"[{pr.Username}] FATAL: {ex}");
            try { CrashSuspend(ex); } catch { /* best effort */ }
        }
        finally
        {
            FreeAll();
            if (loggedIn) _registry.Release(pr.Username, this);
            _registry.Remove(this);
            try { Disp.Shutdown("Galactic Trader signing off.  Thank you for playing."); } catch { }
        }
    }

    /// <summary>The "FATAL ELECTRONICS ERROR" path of the global error handler.</summary>
    private void CrashSuspend(Exception ex)
    {
        try
        {
            Disp.TextLine("******************************************************");
            Disp.TextLine("*  FATAL ELECTRONICS ERROR - LIFE SUPPORT GONE       *");
            Disp.TextLine("*  CRYOSTAT ACTIVATED - SUSPENDED ANIMATION ACHIEVED *");
            Disp.TextLine("*        ERRORS WRITTEN TO GAL-TRADER.DMP            *");
            Disp.TextLine("******************************************************");
        }
        catch { }
        try
        {
            var dump = Path.Combine(_cfg.BaseDir, "gal-trader.dmp");
            File.AppendAllText(dump,
                $"Gal-Trader v. {GameData.Version} crash log {DateTime.Now}.{Environment.NewLine}" +
                $"Trader = {pr.Username}{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { }
        if (InGame) Suspend();
    }

    /// <summary>The connection dropped: park the trader in suspended animation.</summary>
    private void HandleDisconnect()
    {
        if (!InGame) return;
        try
        {
            lock (_store.Sync)
            {
                if (!_store.Players.ContainsKey(pr.Username)) { InGame = false; return; }
            }
            SuspendCore(pr.Username + " has lost comlink contact and entered suspended animation.", quiet: true);
        }
        catch (Exception ex)
        {
            _log($"[{pr.Username}] disconnect handling failed: {ex.Message}");
        }
    }

    // ==================================================================
    //                              Login
    // ==================================================================
    private static readonly HashSet<string> ReservedIds = new(StringComparer.Ordinal) { "GPHQ", "GBNK", "0000", "GONE", "SB-1", "TMS1" };

    /// <summary>
    /// Replaces the lib$getjpi/SYS$LOGIN identity check of the original with a small
    /// account database: trader id (3-4 characters) plus password.
    /// </summary>
    private bool Login()
    {
        Print();
        Print($"Galactic Trader v. {GameData.Version}  -  Multiuser TCP/IP edition");
        Print("(c) Copyright 1989,1990,1991 by Stephan Meier.  All rights reserved.");
        Print();
        for (int attempt = 0; attempt < 5; attempt++)
        {
            string id = Basic.Upper(InputLine("Trader ID (3 or 4 letters/digits)> "));
            if (id.Length < 3 || id.Length > 4 || !id.All(ch => char.IsAsciiLetterOrDigit(ch)))
            {
                Print("A trader ID is 3 or 4 letters or digits.");
                continue;
            }
            if (id.Length == 3) id += "X";    // as the original did with 3 letter usernames
            if (ReservedIds.Contains(id) || id.StartsWith("GP") || id.StartsWith("TH") || id.StartsWith("GF") || id.StartsWith("GC"))
            {
                Print("That ID is reserved by the Galactic Police.");
                continue;
            }
            var acct = _store.GetAccount(id);
            if (acct == null)
            {
                Print($"No trader with the ID {id} is registered.");
                string yn = Basic.Upper(InputLine("Register it? (y/n) "));
                if (yn != "Y") continue;
                string pw = InputLine("Choose a password (RETURN for none)> ", echo: false);
                string pw2 = InputLine("Confirm password> ", echo: false);
                if (pw != pw2)
                {
                    Print("Passwords do not match.");
                    continue;
                }
                acct = _store.CreateAccount(id, pw);
                Print($"Trader {id} registered.");
            }
            else
            {
                string pw = InputLine("Password> ", echo: false);
                if (!_store.VerifyPassword(acct, pw))
                {
                    Print("User authorization failure - incorrect password.");
                    continue;
                }
                acct.LastLogin = DateTime.UtcNow;
                _store.MarkDirty();
            }
            if (!_registry.TryClaim(id, this))
            {
                Print("That trader is already connected from another terminal.");
                return false;
            }
            pr.Username = id;
            fakeId = false;
            _log($"{_term.RemoteName}: {id} logged in");
            return true;
        }
        Print("Too many attempts.");
        return false;
    }

    private bool ValidOverride()
    {
        if (_cfg.Security != SecurityLevel.Low) return false;
        string a = InputLine("Enter Override Password to proceed> ", echo: false);
        return a == _cfg.OverrideMode;
    }

    // ---------------- trading computer persistence (not in the original) ----------------
    /// <summary>Copies one world's row of the trading computer table into the player record.</summary>
    private void StoreTradeComputer(int planetIdx)
    {
        var row = new int[GameData.NtCargo + 1];
        row[0] = tracomp[planetIdx, GameData.NtCargo + 3];
        for (int i = 1; i <= GameData.NtCargo; i++) row[i] = tracomp[planetIdx, i];
        pr.TradeData[name(planetIdx)] = row;
    }

    /// <summary>Rebuilds the session's trading computer table from the player record (after revival).</summary>
    private void LoadTradeComputer()
    {
        Array.Clear(tracomp);
        for (int p = 1; p <= numplanets; p++)
        {
            if (!pr.TradeData.TryGetValue(name(p), out var row) || row.Length < GameData.NtCargo + 1) continue;
            tracomp[p, GameData.NtCargo + 3] = row[0];
            for (int i = 1; i <= GameData.NtCargo; i++) tracomp[p, i] = row[i];
        }
    }

    // ==================================================================
    //                 Initializations + Start Game (600-611)
    // ==================================================================
    private void Startup()
    {
        // ----------------------- Initializations --------------------------
        melt = 0;
        pr.TimeOwned = 1;
        pr.Chan1 = 1; pr.Chan2 = 2;
        pr.Score = 0; pr.Thargoid = 0; pr.Escapes = 0;
        pr.OnGround = 1; pr.Energy = 0; pr.ShipType = 0;
        pr.Kills = 0; pr.Moves = 0; pr.Credits = _cfg.StartMoney;
        pr.Legal = 1; pr.Rank = 1; pr.ScanRange = 3; pr.ShipNum = 0; policeMode = 0;
        pr.Planet = _store.PickStartingPlanet(_rnd); pr.RPos = 0;   // a world with neighbours in jump range
        pr.Direction = 1;
        pr.Message = ""; menumode = "none";
        pr.Date0 = 0; pr.Date1 = 0; pr.PMode = 0;
        ecmStatus = 0; superUserMode = 0; debug = 0;
        lastRecipient = "";
        gOption[1] = "OFF"; gOption[2] = "OFF"; gOption[3] = "OFF"; gOption[4] = "ON"; gOption[5] = "OFF"; gOption[6] = "OFF";
        numevents = 0;

        // ---------------------------------------------------------------
        //                        Start Game (600)
        // ---------------------------------------------------------------
        bool noSaveFile = !SaveGet(pr.Username);
        if (noSaveFile)
        {
            // check if player is already in game
            if (PlayerGet(pr.Username))
            {
                Print("Already in Game.  Enter N for a newgame, S to SU current game.");
                Print("Note:  Selecting S will result in your game being locked.");
                string sel = Basic.Upper(InputLine("N or S > "));
                if (sel == "N")
                {
                    Print("Starting a new game.");
                    PlayerDelete();
                    PlayerFree();
                }
                else
                {
                    pr = op.Clone();
                    PlayerFree();
                    Print("SUing your game.  See your game manager to get it unlocked.");
                    pr.Date1 = 11;
                    InGame = true;
                    SuspendCore(pr.Username + " has entered suspended animation.", quiet: true);
                    Print("Suspension completed.");
                    throw new ProgramExitException();
                }
            }
            else
            {
                PlayerFree();
            }
        }
        else
        {
            // player has a save file; if also in game - ditch the game
            if (PlayerFind(pr.Username)) PlayerDelete();
            PlayerFree();
            pr = op.Clone();
            LoadTradeComputer();
            Print("Successful revival from suspended animation.");
            if (pr.Energy < 0)
            {
                Print("You have DIED in suspended animation...");
                SaveDelete(pr.Username);
                throw new ProgramExitException();
            }
            if (pr.ShipType == 0)
            {
                Print("No current ship.  Assigning a Yugo...");
                pr.ShipType = 23;
                pr.Energy = s(23).MEnergy;
                pr.Credits -= s(23).Cost;
            }
            bool badPass = false;
            if (pr.Date1 == 11)
            {
                long now = GalaxyStore.NowTicks();
                if (Math.Abs(now - pr.Timestamp) > _cfg.CtrlCLimit)
                {
                    Print("Your CTRL-C lockout has been automatically purged.");
                    pr.Date1 = 0;
                }
                else
                {
                    Print("Your save file is locked due to use of CTRL-C.  Note that");
                    Print("CTRL-C is *NOT* to be abused.  Your game will be automatically");
                    Print("freed in " + (_cfg.CtrlCLimit - (now - pr.Timestamp)) + " ticks.");
                    Print();
                    badPass = true;
                }
            }
            if (!badPass && pr.Date1 != 0)
            {
                Print();
                string a = Basic.Upper(InputLine("You have a password set, Enter password: ", echo: false));
                double p = 0;
                for (int i = 1; i <= a.Length; i++) p += (a[i - 1] + 1) * i;
                if (p != pr.Date1)
                {
                    Print("User authorization failure - incorrect password.");
                    badPass = true;
                }
            }
            if (badPass)
            {
                if (ValidOverride())
                {
                    pr.Date1 = 0;
                }
                else
                {
                    if (!fakeId)
                    {
                        string a = Basic.Upper(InputLine("Do you want to DELETE this saved game?  (y/n)"));
                        if (a == "Y")
                        {
                            SaveDelete(pr.Username);
                            Print("Saved Game DELETED.  Re-run GT to start a new game.");
                        }
                    }
                    throw new ProgramExitException();
                }
            }
            // 611: successful revival from su
            SaveDelete(pr.Username);
            if (pr.Planet < 1 || pr.Planet > numplanets) pr.Planet = (int)(numplanets * rnd + 1);
            if (pr.RPos == 1) { scannerOn = true; newSmg = true; }
            revived = "OK";
        }

        // init_planet:
        PlanetGet(name(pr.Planet));
        InitPlanetMarket();                 // 1900
        RestoreOptions();
        Disp.SetupIo();                     // display(22)
        if (revived != "OK")
        {
            InitialDisplay();               // 7800
            Disp.SetupNormal();             // display(18)
            SelectShip();                   // 6000
        }
        else
        {
            Disp.SetupNormal();
        }
        Disp.EraseTrade();
        op = pr.Clone();
        ShowStatus();                       // 1700
        Timestamp();
        PlayerPut();                        // put #2
        PlayerFree();
        InGame = true;
        string m = revived == "OK"
            ? pr.Username + " has just been revived from suspended animation."
            : pr.Username + " has just been granted a trading license.";
        BroadcastMessage(0, "GPHQ", m);
        _log($"{pr.Username} ({pr.PersonalName.Trim()}) entered the game at {name(pr.Planet)}");
    }

    // ==================================================================
    //                          Main Input Loop (720)
    // ==================================================================
    private void MainLoop()
    {
        while (true)
        {
            if (!PlayerGet(pr.Username)) throw new RecordNotFoundException(pr.Username);
            PlayerFree();
            if (HasMessage(op)) PrintMessages();        // process incoming
            menumode = "main";
            string option;
            while (true)
            {
                option = Disp.Input("MAIN> ").ToLowerInvariant();
                if (option == "")
                    break;                              // do nothing
                bool handled = true;
                switch (option)
                {
                    case "?":
                    case "help":
                        Help();
                        break;
                    case "q":
                        if (Quit())
                        {
                            Disp.TextLine("You retire.");
                            throw new GameOverException();
                        }
                        break;
                    case "su":
                        if (pr.OnGround != 1) Disp.Error("You have to land to suspend.");
                        else { Suspend(); throw new ProgramExitException(); }
                        break;
                    case "ba":
                        if (pr.OnGround != 1) Disp.Error("You have to land to bank.");
                        else Bank();
                        break;
                    case "w": GalacticReport(); break;
                    case "p":
                        DescribePlanet();
                        Disp.More();
                        Disp.UnpastePlanet();
                        break;
                    case "c": Status(); break;
                    case "j": Jump(); break;
                    case "l": Land(); break;
                    case "t": Trade(); break;
                    case "o": Options(); break;
                    case "s": Send(); break;
                    case "b": Broadcast(); break;
                    case "tu": TuneComlink(); break;
                    default:
                        Disp.Error("Invalid Command - Enter '?' for help");
                        handled = false;
                        break;
                }
                if (handled) break;
            }
            for (int i = 1; i <= GameData.NtRank; i++)
                if (pr.Score >= GameData.RankPoints[i]) pr.Rank = i;
            if (!PlayerGet(pr.Username)) throw new RecordNotFoundException(pr.Username);
            Timestamp();
            pr.Timestamp = op.Timestamp;
            op.Legal = pr.Legal; op.Rank = pr.Rank; op.Kills = pr.Kills;
            op.Credits = pr.Credits; op.Planet = pr.Planet; op.Score = pr.Score;
            op.ShipType = pr.ShipType;
            PlayerUpdate();
            PlayerFree();
        }
    }

    // ----------------------- Timestamp ---------------------------
    private void Timestamp() => op.Timestamp = GalaxyStore.NowTicks();

    // ----------------------- Check time --------------------------
    /// <summary>Expire the player held in op if they have not been heard of for too long.</summary>
    private void CheckTime()
    {
        try
        {
            long now = GalaxyStore.NowTicks();
            if (Math.Abs(now - op.Timestamp) > _cfg.TimeLimit && op.Username != pr.Username)
            {
                if (PlayerGet(op.Username))
                {
                    int expiredPlanet = op.Planet;
                    string expiredUser = op.Username;
                    OtherSave();                        // try to save player
                    PlayerDelete();
                    _log($"{expiredUser} expired (no activity) and was parked in suspended animation");
                    if (ActionGet(name(expiredPlanet)))
                    {
                        for (int i = 1; i <= GameData.MaxShips; i++)
                        {
                            if (Basic.StrEq(t[i].Username, expiredUser))
                            {
                                t[i].Ship = -1;
                                t[i].SIntent = -1;
                                t[i].Player = 0;
                                t[i].Username = "t up";
                            }
                        }
                        ActionUpdate();
                    }
                }
            }
        }
        catch (LockTimeoutException) { }
        finally
        {
            PlayerFree();
            ActionFree();
        }
    }

    /// <summary>
    /// Idle hook of the input routine: deliver comlink traffic while the player is
    /// sitting at a prompt and keep the timestamp fresh so a connected player is
    /// not expired as stale.
    /// </summary>
    private bool _inPoll;
    private void IdlePoll()
    {
        if (!InGame || _inPoll || Disp.ScannerDisplayed || AnyHeld()) return;
        _inPoll = true;
        try
        {
            if (PlayerGet(pr.Username))
            {
                if (HasMessage(op))
                {
                    PlayerFree();
                    PrintMessages();
                }
                else
                {
                    long now = GalaxyStore.NowTicks();
                    if (now - op.Timestamp >= 1)
                    {
                        op.Timestamp = now;
                        PlayerUpdate();
                    }
                    PlayerFree();
                }
            }
            PlayerFree();
        }
        catch (LockTimeoutException) { FreeAll(); }
        finally { _inPoll = false; }
    }

    // -------------- Tune comlink radio channels ------------------
    private void TuneComlink()
    {
        while (true)
        {
            string a = Disp.Input("Channel 1 setting (01 to 99) [" + Str(pr.Chan1) + "]> ");
            double v = Val(a);
            if (v < 0 || v > 99 || v != Int(v)) { Disp.Error("Invalid Channel Number"); continue; }
            if (v != 0) pr.Chan1 = v;
            break;
        }
        while (true)
        {
            string a = Disp.Input("Channel 2 setting (01 to 99) [" + Str(pr.Chan2) + "]> ");
            double v = Val(a);
            if (v < 0 || v > 99 || v != Int(v)) { Disp.Error("Invalid Channel Number"); continue; }
            if (v != 0) pr.Chan2 = v;
            break;
        }
        UpdatePlayerChannels();
    }

    // update channels and mode in the player record
    private void UpdatePlayerChannels()
    {
        if (PlayerGet(pr.Username))
        {
            op.Chan1 = pr.Chan1;
            op.Chan2 = pr.Chan2;
            op.PMode = pr.PMode;
            PlayerUpdate();
        }
        PlayerFree();
    }

    // -------------------------- Quit (900) --------------------------
    private bool Quit()
    {
        string p = Disp.Input("REALLY QUIT? (Y/N) ");
        if (p.Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            quit = 1;
            BroadcastMessage(0, "GPHQ", pr.Username + " has retired.");
            return true;
        }
        quit = 0;
        return false;
    }

    // -------------------- Display Status Line (1700) ---------------
    private void ShowStatus()
    {
        Disp.DPos = pr.RPos * 2000;
        Disp.DDir = pr.Direction;
        Disp.DEnergy = pr.Energy;
        Disp.DFuel = pr.Fuel;
        Disp.DMissiles = pr.Equip[13];
        Disp.DCredits = pr.Credits;
        Disp.Cloak = pr.Cloak;
        Disp.Lsj = pr.Lsj;
        Disp.Ecm = ecmStatus;
        Disp.StatusLine();
    }

    // ---------------------- Options (2800) ------------------------
    private void Options()
    {
        while (true)
        {
            Disp.BeginUpdate();
            if (scannerOn) Disp.HideScanner();
            Disp.EraseTrade();
            Disp.TradeLine("             Toggle Controls");
            Disp.TradeLine("");
            Disp.TradeLine("1) Ignore Police on Landing          " + gOption[2]);
            Disp.TradeLine("2) Ignore Asteroids on Landing       " + gOption[3]);
            Disp.TradeLine("3) Landing Computer                  " + gOption[4]);
            Disp.TradeLine("4) Automatic Fuel Purchase           " + gOption[5]);
            Disp.TradeLine("5) Automatic Missile Purchase        " + gOption[6]);
            Disp.TradeLine("6) Save Options settings          ");
            Disp.TradeLine("");
            Disp.TradeLine("");
            Disp.TradeLine("Enter number of feature you want to toggle or return to cancel");
            Disp.EndUpdate();
            string a;
            while (true)
            {
                a = Disp.ReadSingleKey();
                if (a == "0" || a == "\r" || a == "\n" || a == " ")
                {
                    if (scannerOn)
                    {
                        newSmg = true;
                        DescribeVicinity();
                    }
                    return;
                }
                if (string.CompareOrdinal(a, "1") >= 0 && string.CompareOrdinal(a, "7") <= 0) break;
            }
            int n = a[0] - '0';
            switch (n)
            {
                case 7:
                    // Only superusers may use debug mode, and only at low security
                    if (_cfg.Security == SecurityLevel.Low && superUserMode == 1) debug = 1;
                    break;
                case 6:
                    SaveOptions();
                    break;
                default:
                    gOption[n + 1] = gOption[n + 1] == "ON" ? "OFF" : "ON";
                    break;
            }
        }
    }

    // ---------------------------- help ----------------------------
    private void Help()
    {
        if (!HelpText.Sections.TryGetValue(menumode, out var lines))
        {
            Disp.TextLine("An error has occured in HELP.  Check that gal-help.dat is");
            Disp.TextLine("present and up to date.");
            return;
        }
        Disp.EraseBig();
        Disp.PasteBig();
        foreach (var line in lines) Disp.BigLine(line);
        Disp.More();
        Disp.UnpasteBig();
    }

    // -------------------- Restore Menu Options ------------------
    private void RestoreOptions()
    {
        lock (_store.Sync)
        {
            if (_store.Options.TryGetValue(pr.Username, out var saved) && saved != null)
                for (int i = 2; i <= 6 && i - 2 < saved.Length; i++)
                    gOption[i] = saved[i - 2] == "ON" ? "ON" : "OFF";
        }
    }

    // ---------------------- Save Menu Options -------------------
    private void SaveOptions()
    {
        lock (_store.Sync)
        {
            _store.Options[pr.Username] = new[] { gOption[2], gOption[3], gOption[4], gOption[5], gOption[6], pr.PersonalName };
            _store.MarkDirty();
        }
        Disp.TextLine("Current options saved.");
    }

    // ==================================================================
    //              Save current game state (5100) / other_save
    // ==================================================================
    private void Suspend()
    {
        SuspendCore(pr.Username + " has entered suspended animation.", quiet: false);
    }

    private void SuspendCore(string broadcast, bool quiet)
    {
        try
        {
            if (!quiet) Disp.TextLine("Entering suspended animation...");
            FreeAll();
            pr.Message = "";
            op = pr.Clone();
            SavePut();
            BroadcastMessage(0, "GPHQ", broadcast);
            FreeAll();
            oldplanet = pr.Planet;
            DeletePlayerFromAction();
            if (PlayerFind(pr.Username)) PlayerDelete();
            PlayerFree();
            InGame = false;
            if (!quiet) Disp.TextLine("Suspension completed.");
            _log($"{pr.Username} suspended ({broadcast})");
        }
        catch (DisconnectedException) { throw; }
        catch (Exception ex)
        {
            FreeAll();
            _log($"[{pr.Username}] error writing the suspend file: {ex}");
            if (!quiet)
            {
                try
                {
                    Disp.TextLine("Sorry... An error has occured writing the suspend file.");
                    Disp.TextLine("Error is " + ex.Message);
                }
                catch { }
            }
        }
    }

    /// <summary>other_save: dump another (expired) player, held in op, into suspended animation.</summary>
    private void OtherSave()
    {
        op.Date1 = 11;          // set CTRL-C lockout
        op.Message = "";
        SavePut();
    }

    // ==================================================================
    //                         Game Over (8000)
    // ==================================================================
    private void GameOver()
    {
        FreeAll();
        if (quit == 0)
        {
            BroadcastMessage(0, pr.Username, "ARGG!! She's breaking up... I can't hold her...");
            Disp.EraseText();
            Disp.TextLine("Captain, we're breakin' up...ARGH!!!!");
        }
        Disp.More();
        scannerOn = false;
        Disp.EraseIo();
        Disp.EraseBig();
        Disp.PasteBig();
        if (quit == 0 || quit == 2)
        {
            Disp.BigLine("");
            Disp.BigLine("");
            Disp.BigLine("      REST IN PEACE COMMANDER " + Basic.TrimEnd(pr.PersonalName));
        }
        Disp.BigLine("");
        Disp.BigLine("");
        Disp.BigLine("");
        Disp.BigLine("      Ships Destroyed: " + Str(pr.Kills));
        Disp.BigLine("");
        Disp.BigLine("      Final Score:     " + Str(pr.Score));
        Disp.BigLine("");
        Disp.BigLine("      Final Rank:      " + GameData.RankName[Math.Clamp(pr.Rank, 1, GameData.NtRank)]);
        Disp.BigLine("");
        double wealth = pr.Credits - pr.Debt + s(pr.ShipType).Cost;
        Disp.BigLine("      Final Assets:    " + Str(wealth));
        Disp.BigLine("");
        Disp.BigLine("");
        FreeAll();
        oldplanet = pr.Planet;
        DeletePlayerFromAction();
        if (PlayerFind(pr.Username)) PlayerDelete();
        PlayerFree();
        InGame = false;
        menumode = "dead";
        _log($"{pr.Username} game over (quit={quit}) score {pr.Score} kills {pr.Kills}");
        HallOfFame(wealth);
        Disp.More();
    }

    // -------------- Update Hall of Fame (8050 / 8300) --------------
    private void HallOfFame(double wealth)
    {
        lock (_store.Sync)
        {
            var sc = _store.Scores;
            int p = 11;
            for (int i = 10; i >= 1; i--)
                if (pr.Score > sc[i].Score) p = i;
            if (p == 11)
            {
                string a = pr.Rank switch
                {
                    1 => "You SUCK big time!  Play again rookie",
                    2 => "Pretty USELESS peformance!",
                    3 => "Not bad - but not good either - just another average trader.",
                    4 => "Acceptable - but plenty of room for improvement.",
                    5 => "Good fighting!  You had the Thargoids scared for a moment.",
                    _ => "Excellent! Too bad others were better..."
                };
                Disp.BigLine(a);
            }
            else
            {
                for (int i = 9; i >= p; i--) sc[i + 1] = sc[i].Clone();
                sc[p] = new ScoreEntry
                {
                    Name = Basic.Fixed(pr.PersonalName, 10),
                    Rank = GameData.RankName[Math.Clamp(pr.Rank, 1, GameData.NtRank)],
                    Score = (int)pr.Score,
                    Money = wealth,
                    Ships = pr.Kills
                };
                if (p == 1)
                {
                    if (pr.Energy > 0)
                    {
                        Disp.BigLine("WOW... A true master Trader!!");
                        Disp.BigLine("A boring life of gardening and cooking awaits you now...");
                    }
                    else
                    {
                        Disp.BigLine("");
                        Disp.BigLine("Quite Impressive... But don't go thinking you're master of the universe");
                        Disp.BigLine("as you're DEAD.  Still, even death is a small price to pay for 1st place on");
                        Disp.BigLine("the Galactic Hall of Fame.");
                    }
                }
                else
                {
                    Disp.BigLine("Not bad... you ranked " + Str(p) + " out of 10 on the Galactic Hall  of Fame.");
                }
                _store.MarkDirty();
            }
        }
        // 8300: the hall of fame itself
        Disp.More();
        Disp.EraseBig();
        Disp.BigLine("");
        Disp.BigLine("");
        Disp.BigLine("");
        Disp.BigLine("    *********************************************************");
        Disp.BigLine("    *         GALACTIC TRADER     HALL OF FAME              *");
        Disp.BigLine("    *********************************************************");
        Disp.BigLine("");
        Disp.BigLine("Commander     Score        Rank           Kills      Assets");
        Disp.BigLine("-----------------------------------------------------------");
        lock (_store.Sync)
        {
            for (int i = 1; i <= 10; i++)
            {
                var e = _store.Scores[i];
                string a1 = Str(e.Score);
                string a2 = Str(e.Ships);
                if (e.Name.Trim().Length != 0)
                    Disp.BigLine(Basic.Fixed(e.Name, 10) + Basic.Space(5) + a1 + Basic.Space(12 - a1.Length) +
                                 Basic.Fixed(e.Rank, 12) + "   " + a2 + Basic.Space(12 - a2.Length) + Str(e.Money));
            }
        }
        Disp.BigLine("");
    }
}
