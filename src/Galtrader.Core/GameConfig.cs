using System.Globalization;

namespace Galtrader.Core;

public enum SecurityLevel { Low = 0, Medium = 1, High = 2 }

/// <summary>galtrader.conf settings ("key : value" lines, '#' comments).</summary>
public sealed class GameConfig
{
    public bool Debug { get; set; } = false;
    public string BaseDir { get; set; } = ".";
    public string LogFile { get; set; } = "galtrader.log";
    public int TelnetPort { get; set; } = 6417;
    public string AdminPassword { get; set; } = "";
    public SecurityLevel Security { get; set; } = SecurityLevel.Low;
    public int NumPlanets { get; set; } = 100;
    public string SuperUserMode { get; set; } = "10203040";   // must be 8 chars
    public string PoliceMode { get; set; } = "54321";         // must be 5 chars
    public string OverrideMode { get; set; } = "xxxyyy";
    public int MaxPlayers { get; set; } = 16;
    public double StartMoney { get; set; } = 200150;
    public int TimeLimit { get; set; } = 15;          // ticks of ~7 minutes before a silent player is expired
    public int CtrlCLimit { get; set; } = 1000;       // ticks a CTRL-C'd save stays locked
    public int EcmCost { get; set; } = 2;
    public int LsjCost { get; set; } = 4;
    public int CloakCost { get; set; } = 3;
    public int LockWaitSeconds { get; set; } = 60;
    public int SaveIntervalSeconds { get; set; } = 15;

    // ---- difficulty (not in the original game) ----
    /// <summary>Preset name: easy, normal, hard or custom. Explicit keys override the preset.</summary>
    public string Difficulty { get; set; } = "normal";
    /// <summary>Percent scale on the chance that pirates, traders and exotic ships appear and on war-zone fighter numbers (100 = original).</summary>
    public int EncounterRate { get; set; } = 100;
    /// <summary>Percent scale on the number of Thargoids generated (100 = original, 0 = none).</summary>
    public int ThargoidRate { get; set; } = 100;
    /// <summary>Percent scale on the chance that a pirate, trader or scout decides to attack rather than ignore or avoid you (100 = original).</summary>
    public int PirateAggression { get; set; } = 100;
    /// <summary>Number of jumps at the start of a new game during which no hostile ships are generated at arrival.</summary>
    public int SafeJumps { get; set; } = 0;

    /// <summary>Multipliers derived from the percentages, clamped to a sane range.</summary>
    public double EncounterScale => Math.Clamp(EncounterRate, 0, 500) / 100.0;
    public double ThargoidScale => Math.Clamp(ThargoidRate, 0, 500) / 100.0;
    public double AggressionScale => Math.Clamp(PirateAggression, 0, 500) / 100.0;

    /// <summary>
    /// Turns a probability of the form "rnd &gt; threshold" into the threshold for the same
    /// event with its chance multiplied by <paramref name="scale"/>; the result never drops
    /// below 0 (always) or exceeds 1 (never).
    /// </summary>
    public static double Scaled(double baseThreshold, double scale)
        => 1 - Math.Clamp((1 - baseThreshold) * scale, 0, 1);

    /// <summary>Applies the named preset to the four difficulty numbers. Returns false for an unknown name.</summary>
    public bool ApplyDifficultyPreset(string name)
    {
        switch (name.Trim().ToLowerInvariant())
        {
            case "easy":
                Difficulty = "easy"; EncounterRate = 60; ThargoidRate = 50; PirateAggression = 60; SafeJumps = 5; return true;
            case "normal":
                Difficulty = "normal"; EncounterRate = 100; ThargoidRate = 100; PirateAggression = 100; SafeJumps = 0; return true;
            case "hard":
                Difficulty = "hard"; EncounterRate = 150; ThargoidRate = 150; PirateAggression = 130; SafeJumps = 0; return true;
            case "custom":
                Difficulty = "custom"; return true;
            default:
                return false;
        }
    }

    public static GameConfig Load(string path)
    {
        var cfg = new GameConfig();
        if (!File.Exists(path)) return cfg;
        return Parse(File.ReadAllLines(path));
    }

    public static GameConfig Parse(IEnumerable<string> lines)
    {
        var cfg = new GameConfig();
        var pairs = new List<(string key, string val)>();
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            var key = line.Substring(0, colon).Trim().ToLowerInvariant();
            var val = line.Substring(colon + 1).Trim();
            pairs.Add((key, val));
        }
        // The difficulty preset supplies defaults; the individual keys override it whatever
        // order they appear in, so apply the preset first.
        foreach (var (key, val) in pairs)
            if (key == "difficulty") cfg.ApplyDifficultyPreset(val);
        foreach (var (key, val) in pairs)
            if (key != "difficulty") cfg.Apply(key, val);
        return cfg;
    }

    private void MarkCustom()
    {
        // an explicit number that differs from the preset makes the effective difficulty "custom"
        var preset = new GameConfig();
        if (!preset.ApplyDifficultyPreset(Difficulty)) { Difficulty = "custom"; return; }
        if (preset.EncounterRate != EncounterRate || preset.ThargoidRate != ThargoidRate ||
            preset.PirateAggression != PirateAggression || preset.SafeJumps != SafeJumps)
            Difficulty = "custom";
    }

    /// <summary>One-line summary for logs and the server console.</summary>
    public string DifficultySummary()
        => $"difficulty {Difficulty} (encounter_rate {EncounterRate}%, thargoid_rate {ThargoidRate}%, pirate_aggression {PirateAggression}%, safe_jumps {SafeJumps})";

    private void Apply(string key, string val)
    {
        int I(int d) => int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : d;
        double D(double d) => double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
        switch (key)
        {
            case "debug": Debug = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); break;
            case "base_dir": BaseDir = val; break;
            case "log_file": LogFile = val; break;
            case "telnet_port": TelnetPort = I(TelnetPort); break;
            case "admin_password": AdminPassword = val; break;
            case "security_level":
                Security = val.ToLowerInvariant() switch
                {
                    "medium" or "1" => SecurityLevel.Medium,
                    "high" or "2" => SecurityLevel.High,
                    _ => SecurityLevel.Low
                };
                break;
            case "numplanets": NumPlanets = Math.Clamp(I(NumPlanets), 10, GameData.MaxPlanets); break;
            case "superusermode": SuperUserMode = val; break;
            case "policemode": PoliceMode = val; break;
            case "overridemode": OverrideMode = val; break;
            case "maxplayers": MaxPlayers = Math.Max(1, I(MaxPlayers)); break;
            case "startmoney": StartMoney = D(StartMoney); break;
            case "timelimit": TimeLimit = I(TimeLimit); break;
            case "ctrlclimit": CtrlCLimit = I(CtrlCLimit); break;
            case "ecm_cost": EcmCost = I(EcmCost); break;
            case "lsj_cost": LsjCost = I(LsjCost); break;
            case "cloak_cost": CloakCost = I(CloakCost); break;
            case "lock_wait_seconds": LockWaitSeconds = I(LockWaitSeconds); break;
            case "save_interval_seconds": SaveIntervalSeconds = Math.Max(1, I(SaveIntervalSeconds)); break;
            case "difficulty": ApplyDifficultyPreset(val); break;
            case "encounter_rate": EncounterRate = Math.Clamp(I(EncounterRate), 0, 500); MarkCustom(); break;
            case "thargoid_rate": ThargoidRate = Math.Clamp(I(ThargoidRate), 0, 500); MarkCustom(); break;
            case "pirate_aggression": PirateAggression = Math.Clamp(I(PirateAggression), 0, 500); MarkCustom(); break;
            case "safe_jumps": SafeJumps = Math.Max(0, I(SafeJumps)); MarkCustom(); break;
        }
    }
}
