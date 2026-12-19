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

    public static GameConfig Load(string path)
    {
        var cfg = new GameConfig();
        if (!File.Exists(path)) return cfg;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            var key = line.Substring(0, colon).Trim().ToLowerInvariant();
            var val = line.Substring(colon + 1).Trim();
            cfg.Apply(key, val);
        }
        return cfg;
    }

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
        }
    }
}
