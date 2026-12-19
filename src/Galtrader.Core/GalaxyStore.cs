using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Galtrader.Core;

/// <summary>
/// The shared galaxy. In the original every table was an RMS indexed file
/// (gal-planets2.dat, gal-players1.dat, gal-action3.dat, gal-saves2.dat,
/// gal-scores.dat and the per user .OPT files). Here they are in-memory
/// collections guarded by <see cref="Sync"/> and persisted as one JSON file.
/// </summary>
public sealed class GalaxyStore
{
    public readonly object Sync = new();

    public GameConfig Config { get; }

    /// <summary>Planets in creation order; game code indexes them 1..NumPlanets.</summary>
    public List<PlanetInfo> Planets { get; private set; } = new();

    /// <summary>Traders currently in the game, keyed by 4 character trader id.</summary>
    public SortedDictionary<string, PlayerRecord> Players { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Traders in suspended animation.</summary>
    public Dictionary<string, PlayerRecord> Saves { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>What is going on around each planet, keyed by planet name.</summary>
    public Dictionary<string, ActionRecord> Actions { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Hall of fame, slots 1..10.</summary>
    public ScoreEntry[] Scores { get; private set; } = NewScores();

    public Dictionary<string, Account> Accounts { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Saved option toggles per trader (g_option$(2..6) followed by the commander name).</summary>
    public Dictionary<string, string[]> Options { get; private set; } = new(StringComparer.Ordinal);

    public DateTime GalaxyCreated { get; private set; }

    private readonly string _path;
    private bool _dirty;

    public Action<string> Log { get; set; } = _ => { };

    public GalaxyStore(GameConfig config, string path)
    {
        Config = config;
        _path = path;
    }

    private static ScoreEntry[] NewScores()
    {
        var s = new ScoreEntry[GameData.MaxScores + 1];
        for (int i = 0; i < s.Length; i++) s[i] = new ScoreEntry();
        return s;
    }

    /// <summary>
    /// The original stamped records with the high longword of the VMS 64 bit time,
    /// i.e. units of 2^32 * 100ns (about 7.2 minutes). We keep the same unit so the
    /// timelimit / ctrlclimit settings keep their meaning.
    /// </summary>
    public static long NowTicks() => DateTime.UtcNow.Ticks >> 32;

    public int NumPlanets => Planets.Count;

    public PlanetInfo Planet(int index1) => (index1 >= 1 && index1 <= Planets.Count) ? Planets[index1 - 1] : null;

    public int FindPlanetIndex(string name)
    {
        name = Basic.TrimEnd(name);
        for (int i = 0; i < Planets.Count; i++)
            if (Planets[i].Name == name) return i + 1;
        return 0;
    }

    public void MarkDirty() { lock (Sync) _dirty = true; }

    // ------------------------------------------------------------------
    //                      Create New Galaxy (line 2000)
    // ------------------------------------------------------------------
    public void BigBang(Random rnd)
    {
        lock (Sync)
        {
            int numplanets = Config.NumPlanets;
            var planets = new List<PlanetInfo>(numplanets);
            var used = new HashSet<string>();
            int ypPrev = 0;   // pt::yp of the previous record is still in the buffer in the original
            for (int i = 1; i <= numplanets; i++)
            {
                var pt = new PlanetInfo();
                string name;
                int guard = 0;
                do { name = Basic.Upper(PlanetNameGenerator.Generate(rnd)); }
                while (!used.Add(name) && ++guard < 1000);
                pt.Name = name;
                pt.Zone = (int)(10 * rnd.NextDouble() + 1);
                pt.Xp = (int)(60 * rnd.NextDouble() + 1) + (int)(20 * rnd.NextDouble() + 1) - 40;
                if (Math.Sqrt(pt.Xp * pt.Xp + ypPrev * ypPrev) < 5) pt.Zone = 5;
                pt.Population = (int)(10 * rnd.NextDouble() + 1);
                if (pt.Zone == 1) pt.Government = (int)(3 * rnd.NextDouble()) + 8;
                if (pt.Zone == 2) pt.Government = (int)(4 * rnd.NextDouble()) + 5;
                if (pt.Zone == 3) pt.Government = (int)(10 * rnd.NextDouble() + 1);
                else if (pt.Zone == 4) pt.Government = 4;
                else pt.Government = (int)(4 * rnd.NextDouble() + 1);
                pt.Law = (int)(10 * rnd.NextDouble() + 1);
                pt.Trade = (int)(12 * rnd.NextDouble() + 1);
                switch (pt.Zone)
                {
                    case 1: pt.Tech = (int)(5 * rnd.NextDouble() + 3); break;
                    case 2: pt.Tech = (int)(4 * rnd.NextDouble() + 7); break;
                    case 3: pt.Tech = (int)(5 * rnd.NextDouble() + 1); break;
                    case 4: pt.Tech = (int)(2 * rnd.NextDouble() + 9); break;
                    default: pt.Tech = (int)(9 * rnd.NextDouble() + 1); break;
                }
                pt.Yp = (int)(60 * rnd.NextDouble() + 1) + (int)(20 * rnd.NextDouble() + 1) - 40;
                ypPrev = pt.Yp;
                planets.Add(pt);
            }
            Planets = planets;
            EnsureConnectivity(rnd);
            Actions.Clear();
            GalaxyCreated = DateTime.UtcNow;
            _dirty = true;
        }
    }

    // ------------------------------------------------------------------
    //                      Galaxy connectivity
    // ------------------------------------------------------------------

    /// <summary>Jump range of the Cobra every new trader starts with.</summary>
    public const double ConnectRange = 10;

    /// <summary>A relocated world is placed within this distance of another one (Viper/Adder range).</summary>
    public const double ReachRange = 8;

    private static int RollCoordinate(Random rnd) => (int)(60 * rnd.NextDouble() + 1) + (int)(20 * rnd.NextDouble() + 1) - 40;

    public static double Distance(PlanetInfo a, PlanetInfo b) =>
        Math.Sqrt((double)(a.Xp - b.Xp) * (a.Xp - b.Xp) + (double)(a.Yp - b.Yp) * (a.Yp - b.Yp));

    /// <summary>Number of other worlds within the given range of planet index1.</summary>
    public int NeighboursWithin(int index1, double range)
    {
        var p = Planet(index1);
        if (p == null) return 0;
        int n = 0;
        foreach (var q in Planets)
            if (!ReferenceEquals(q, p) && Distance(p, q) <= range) n++;
        return n;
    }

    /// <summary>Connected components of the galaxy graph whose edges are jumps of at most 'range'.</summary>
    private int[] Components(double range)
    {
        int n = Planets.Count;
        var comp = new int[n];
        Array.Fill(comp, -1);
        int next = 0;
        var stack = new Stack<int>();
        for (int s = 0; s < n; s++)
        {
            if (comp[s] != -1) continue;
            comp[s] = next;
            stack.Push(s);
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                for (int j = 0; j < n; j++)
                    if (comp[j] == -1 && Distance(Planets[i], Planets[j]) <= range)
                    {
                        comp[j] = next;
                        stack.Push(j);
                    }
            }
            next++;
        }
        return comp;
    }

    public int ComponentCount(double range) => Planets.Count == 0 ? 0 : Components(range).Max() + 1;

    /// <summary>
    /// The original scattered planets at random, so a world (or a cluster of worlds) could
    /// lie farther from everything else than any ship can jump, stranding whoever started
    /// or misjumped there. Relocate worlds from the smallest isolated cluster until every
    /// world can be reached in Cobra-range hops. Returns the number of worlds moved.
    /// </summary>
    public int EnsureConnectivity(Random rnd)
    {
        lock (Sync)
        {
            int n = Planets.Count;
            if (n < 2) return 0;
            int moved = 0;
            for (int guard = 0; guard < n * 4; guard++)
            {
                var comp = Components(ConnectRange);
                int ncomp = comp.Max() + 1;
                if (ncomp == 1) break;
                var sizes = new int[ncomp];
                foreach (var c in comp) sizes[c]++;
                int small = Array.IndexOf(sizes, sizes.Min());
                int idx = Array.IndexOf(comp, small);
                var p = Planets[idx];
                bool placed = false;
                for (int tries = 0; tries < 20000 && !placed; tries++)
                {
                    int x = RollCoordinate(rnd), y = RollCoordinate(rnd);
                    bool reaches = false, clash = false;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == idx) continue;
                        var q = Planets[j];
                        double d = Math.Sqrt((double)(q.Xp - x) * (q.Xp - x) + (double)(q.Yp - y) * (q.Yp - y));
                        if (d < 1) { clash = true; break; }
                        if (comp[j] != small && d <= ReachRange) reaches = true;
                    }
                    if (reaches && !clash)
                    {
                        p.Xp = x;
                        p.Yp = y;
                        placed = true;
                        moved++;
                    }
                }
                if (!placed) break;
            }
            if (moved > 0) _dirty = true;
            return moved;
        }
    }

    /// <summary>
    /// A starting world for a new trader: random, like the original, but with at least two
    /// other worlds inside a Cobra's jump range so the first jump is always possible.
    /// </summary>
    public int PickStartingPlanet(Random rnd)
    {
        lock (Sync)
        {
            int n = Planets.Count;
            if (n == 0) return 1;
            for (int tries = 0; tries < 200; tries++)
            {
                int idx = (int)(n * rnd.NextDouble() + 1);
                if (NeighboursWithin(idx, ConnectRange) >= 2) return idx;
            }
            int best = 1, bestCount = -1;
            for (int idx = 1; idx <= n; idx++)
            {
                int c = NeighboursWithin(idx, ConnectRange);
                if (c > bestCount) { best = idx; bestCount = c; }
            }
            return best;
        }
    }

    // ------------------------------------------------------------------
    //                          Accounts
    // ------------------------------------------------------------------
    public Account GetAccount(string id)
    {
        lock (Sync) return Accounts.TryGetValue(id, out var a) ? a : null;
    }

    public Account CreateAccount(string id, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var acct = new Account
        {
            Username = id,
            Salt = Convert.ToBase64String(salt),
            Hash = HashPassword(password, salt),
            Created = DateTime.UtcNow,
            LastLogin = DateTime.UtcNow
        };
        lock (Sync)
        {
            Accounts[id] = acct;
            _dirty = true;
        }
        return acct;
    }

    public bool VerifyPassword(Account acct, string password)
    {
        var salt = Convert.FromBase64String(acct.Salt);
        var h = HashPassword(password, salt);
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(h), Encoding.ASCII.GetBytes(acct.Hash));
    }

    private static string HashPassword(string password, byte[] salt)
    {
        var bytes = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password ?? ""), salt, 50_000, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(bytes);
    }

    // ------------------------------------------------------------------
    //                         Persistence
    // ------------------------------------------------------------------
    private sealed class GalaxyFile
    {
        public DateTime GalaxyCreated { get; set; }
        public List<PlanetInfo> Planets { get; set; } = new();
        public Dictionary<string, PlayerRecord> Players { get; set; } = new();
        public Dictionary<string, PlayerRecord> Saves { get; set; } = new();
        public List<ScoreEntry> Scores { get; set; } = new();
        public Dictionary<string, Account> Accounts { get; set; } = new();
        public Dictionary<string, string[]> Options { get; set; } = new();
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        IncludeFields = false
    };

    public static GalaxyStore Load(GameConfig config, string path)
    {
        var store = new GalaxyStore(config, path);
        if (File.Exists(path))
        {
            var file = JsonSerializer.Deserialize<GalaxyFile>(File.ReadAllText(path), JsonOpts) ?? new GalaxyFile();
            store.GalaxyCreated = file.GalaxyCreated;
            store.Planets = file.Planets ?? new List<PlanetInfo>();
            store.Players = new SortedDictionary<string, PlayerRecord>(file.Players ?? new(), StringComparer.Ordinal);
            store.Saves = new Dictionary<string, PlayerRecord>(file.Saves ?? new(), StringComparer.Ordinal);
            store.Scores = NewScores();
            if (file.Scores != null)
                for (int i = 0; i < file.Scores.Count && i < GameData.MaxScores; i++)
                    store.Scores[i + 1] = file.Scores[i];
            store.Accounts = new Dictionary<string, Account>(file.Accounts ?? new(), StringComparer.Ordinal);
            store.Options = new Dictionary<string, string[]>(file.Options ?? new(), StringComparer.Ordinal);
        }
        return store;
    }

    /// <summary>
    /// Players who were still "in game" when the server last stopped have no session
    /// any more; the original would expire them through checktime. We park them in
    /// suspended animation so they can come back.
    /// </summary>
    public int ParkOrphanedPlayers()
    {
        lock (Sync)
        {
            int n = 0;
            foreach (var kv in Players)
            {
                var p = kv.Value.Clone();
                p.Message = "";
                Saves[kv.Key] = p;
                n++;
            }
            Players.Clear();
            Actions.Clear();
            if (n > 0) _dirty = true;
            return n;
        }
    }

    public void SaveIfDirty()
    {
        lock (Sync)
        {
            if (!_dirty) return;
            Save();
        }
    }

    public void Save()
    {
        lock (Sync)
        {
            var file = new GalaxyFile
            {
                GalaxyCreated = GalaxyCreated,
                Planets = Planets,
                Players = new Dictionary<string, PlayerRecord>(Players),
                Saves = Saves,
                Scores = Scores.Skip(1).ToList(),
                Accounts = Accounts,
                Options = Options
            };
            var dir = Path.GetDirectoryName(Path.GetFullPath(_path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(file, JsonOpts));
            File.Move(tmp, _path, true);
            _dirty = false;
        }
    }
}
