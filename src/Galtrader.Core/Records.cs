namespace Galtrader.Core;

/// <summary>planetinfo_type - static statistics on a planet (gal-planets2.dat).</summary>
public sealed class PlanetInfo
{
    public string Name { get; set; } = "";   // pname, stored trimmed; 15 char field originally
    public int Zone { get; set; }
    public int Law { get; set; }
    public int Population { get; set; }
    public int Tech { get; set; }
    public int Xp { get; set; }
    public int Yp { get; set; }
    public int Government { get; set; }
    public int Trade { get; set; }
}

/// <summary>score_type - hall of fame entry (gal-scores.dat).</summary>
public sealed class ScoreEntry
{
    public string Name { get; set; } = "";   // 10 chars
    public double Ships { get; set; }
    public int Score { get; set; }
    public string Rank { get; set; } = "";   // 12 chars
    public double Legal { get; set; }
    public double Money { get; set; }

    public ScoreEntry Clone() => (ScoreEntry)MemberwiseClone();
}

/// <summary>cargo_type runtime part - per planet market state, shared through the action record.</summary>
public sealed class CargoMarket
{
    public double QTrade { get; set; }
    public double PPrice { get; set; }
    public double BPrice { get; set; }
    public CargoMarket Clone() => (CargoMarket)MemberwiseClone();
}

/// <summary>targets_type - one ship slot in a planet's action record.</summary>
public sealed class Target
{
    public string Username { get; set; } = "";   // 4 chars
    public double Others1 { get; set; }          // ship this one is responding to (0 = free)
    public double Others2 { get; set; }          // previous target / missile sender
    public int SIntent { get; set; }
    public double SPos { get; set; }
    public int Special { get; set; }             // 1 = cloaked
    public double SEnergy { get; set; }
    public double Cargo1 { get; set; }           // primary cargo item
    public double Cargo2 { get; set; }           // amount
    public double SMissile { get; set; }
    public int Player { get; set; }              // 0 npc, 1 human in action, 2 human just arrived
    public int Ship { get; set; }                // ship type, 0 empty slot, -1 destroyed
    public double STarget { get; set; }

    public Target Clone() => (Target)MemberwiseClone();
}

/// <summary>actionmap - everything that happens around one planet (gal-action3.dat).</summary>
public sealed class ActionRecord
{
    public string PlanetName { get; set; } = "";
    public double NoShip { get; set; }
    public Target[] T { get; set; } = NewTargets();
    public CargoMarket[] C { get; set; } = NewMarket();

    public static Target[] NewTargets()
    {
        var t = new Target[GameData.MaxShips + 1];
        for (int i = 0; i < t.Length; i++) t[i] = new Target();
        return t;
    }

    public static CargoMarket[] NewMarket()
    {
        var c = new CargoMarket[GameData.NtCargo + 1];
        for (int i = 0; i < c.Length; i++) c[i] = new CargoMarket();
        return c;
    }

    public void CopyFrom(ActionRecord src)
    {
        PlanetName = src.PlanetName;
        NoShip = src.NoShip;
        for (int i = 0; i < T.Length; i++) T[i] = src.T[i].Clone();
        for (int i = 0; i < C.Length; i++) C[i] = src.C[i].Clone();
    }

    public ActionRecord Clone()
    {
        var r = new ActionRecord();
        r.CopyFrom(this);
        return r;
    }
}

/// <summary>player_type - a trader (gal-players1.dat / gal-saves2.dat).</summary>
public sealed class PlayerRecord
{
    public double Score { get; set; }
    public double Moves { get; set; }
    public double Credits { get; set; }
    public int Legal { get; set; }
    public double Date0 { get; set; }
    public double Date1 { get; set; }          // 11 = CTRL-C lockout
    public double Hash { get; set; }
    public double Interest { get; set; }
    public string Username { get; set; } = "";  // 4 chars
    public double Due { get; set; }
    public double PMode { get; set; }
    public int Rank { get; set; }
    public int Planet { get; set; }
    public double Kills { get; set; }
    public double[] Equip { get; set; } = new double[GameData.NtEquip + 1];
    public long Timestamp { get; set; }        // "ticks" (see GalaxyStore.NowTicks)
    public double Chan1 { get; set; }
    public double Chan2 { get; set; }
    public double Escapes { get; set; }
    public double Debt { get; set; }
    public double MaxEnergy { get; set; }
    public double RPos { get; set; }
    public double Direction { get; set; }
    public double TimeOwned { get; set; }
    public double FShield { get; set; }
    public double ScanRange { get; set; }
    public int ShipType { get; set; }
    public double Fuel { get; set; }
    public double Thargoid { get; set; }
    public int ShipNum { get; set; }
    public int Lsj { get; set; }
    public double Energy { get; set; }
    public string PersonalName { get; set; } = "";   // 13 chars
    public double MaxFuel { get; set; }
    public double MaxCargo { get; set; }
    public double Ban { get; set; }
    public double MaxMissile { get; set; }
    public double TotCargo { get; set; }
    public string Message { get; set; } = "";        // incoming comlink buffer
    public double[] Cargo { get; set; } = new double[GameData.NtCargo + 1];
    public int OnGround { get; set; }
    public double Dodge { get; set; }
    public double Speed { get; set; }
    public double RandomKey { get; set; }
    public int Cloak { get; set; }

    /// <summary>
    /// Trading computer memory, keyed by world name. Each row holds the sample count in
    /// element 0 and the averaged price of commodities 1..NtCargo. Not in the original,
    /// which kept the table in session memory only; here it is saved with the trader.
    /// </summary>
    public Dictionary<string, int[]> TradeData { get; set; } = new(StringComparer.Ordinal);

    public PlayerRecord Clone()
    {
        var p = (PlayerRecord)MemberwiseClone();
        p.Equip = (double[])Equip.Clone();
        p.Cargo = (double[])Cargo.Clone();
        p.TradeData = new Dictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var kv in TradeData) p.TradeData[kv.Key] = (int[])kv.Value.Clone();
        return p;
    }
}

/// <summary>event_type - decoded "%%" comlink event.</summary>
public sealed class GameEvent
{
    public double P1;
    public string Source = "";
    public string Dest = "";
    public string Event = "";
}

/// <summary>Login account for the TCP service (replaces the VMS username check).</summary>
public sealed class Account
{
    public string Username { get; set; } = "";
    public string Salt { get; set; } = "";
    public string Hash { get; set; } = "";
    public DateTime Created { get; set; }
    public DateTime LastLogin { get; set; }
}
