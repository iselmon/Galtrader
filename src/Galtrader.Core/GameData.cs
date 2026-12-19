namespace Galtrader.Core;

public sealed class ShipStats
{
    public string Name = "";
    public double MEnergy, SLaser, MLaser, MCargo, MMissile, Rarity, Cost, MDrive, MFuel, Reliability, Resale;

    public ShipStats() { }

    public ShipStats(string name, double menergy, double slaser, double mlaser, double mcargo, double mmissile,
        double rarity, double cost, double mdrive, double mfuel, double reliability, double resale)
    {
        Name = name; MEnergy = menergy; SLaser = slaser; MLaser = mlaser; MCargo = mcargo; MMissile = mmissile;
        Rarity = rarity; Cost = cost; MDrive = mdrive; MFuel = mfuel; Reliability = reliability; Resale = resale;
    }
}

public sealed class EquipInfo
{
    public string Name;
    public int UsedPrice;
    public EquipInfo(string name, int usedPrice) { Name = name; UsedPrice = usedPrice; }
}

public sealed class CargoInfo
{
    public string Trade;      // 20 char field in the original
    public double TPrice;
    public double TTech;
    public string Unit;
    public CargoInfo(string trade, double tprice, double ttech, string unit) { Trade = trade; TPrice = tprice; TTech = ttech; Unit = unit; }
}

/// <summary>All the DATA statements of gal_trader4.bas, 1-based like the original arrays.</summary>
public static class GameData
{
    public const int NtEquip = 24;
    public const int NtCargo = 10;
    public const int NtShips = 23;
    public const int MaxShips = 200;
    public const int MaxScores = 10;
    public const int NtRank = 10;
    public const int NtLegal = 5;
    public const int BufSize = 2000;
    public const int MaxEvents = 20;
    public const int MaxPlanets = 200;
    public const string Version = "4.55";

    // s1$ - governments (1..10)
    public static readonly string[] Government =
    {
        "", "Company/Corporation.", "Participating Democracy.", "Representative Democracy.",
        "Impersonal Bureaucracy", "Communist State", "Feudal Technocracy", "Religious Dictatorship",
        "Balkanization", "No Government Structure", "Total Anarchy"
    };

    // s2$ - law levels (1..11)
    public static readonly string[] Law =
    {
        "", "No prohibitions", "Explosives prohibited", "Energy weapons prohibited",
        "Military weapons prohibited", "Light assault weapons prohibited", "Concealable weapons prohibited",
        "All firearms prohibited", "Shotguns prohibited", "Long bladed weapons controlled",
        "Lethal weapons outlawed", "All weapons outlawed"
    };

    // s3$ - trade classes (1..12)
    public static readonly string[] TradeClass =
    {
        "", "Agricultural", "Non-Agricultural", "Industrial", "Non-Industrial", "Rich", "Poor",
        "Water World", "Desert World", "Vacuum World", "Asteroid Belt", "Ice-capped", "Subsector Capital"
    };

    // s4$ - tech levels (1..10)
    public static readonly string[] TechLevel =
    {
        "", "Stone Age", "Bronze Age", "Middle Age", "Pre Industrial", "Early Industrial (Steam Age)",
        "Middle Industrial", "Nuclear Age", "Computer Age", "Space Age", "Galactic Age"
    };

    // s0$ - zone classifications (1..10)
    public static readonly string[] Zone =
    {
        "", "War Zone", "Independent", "Unclassified", "Alien", "Federation",
        "Federation", "Federation", "Federation", "Federation", "Federation"
    };

    // e(i)::ename, usedeprice  (1..24)
    public static readonly EquipInfo[] Equipment =
    {
        null,
        new("Front Pulse Laser", 300), new("Rear Pulse Laser", 300), new("Front Beam Laser", 600),
        new("Rear Beam Laser", 600), new("Front Military Laser", 1200), new("Rear Military Laser", 1100),
        new("Escape Capsule", 400), new("Large Cargo hold", 300), new("Energy Bomb", 50),
        new("Rear Mining Laser", 330), new("Energy Unit", 400), new("Extra Missile Rack", 100),
        new("Missile", 5), new("Front Excimer Laser", 2300), new("Multi-Fire Racks", 3100),
        new("Long Range Scanner", 2900), new("Front X-Ray Laser", 5300), new("Energy Bomb Shield", 1130),
        new("ECM System", 1540), new("LSJ System", 2300), new("Cloaking Device", 3600),
        new("Fire-Control Comp.", 7500), new("Trading Computer", 60), new("Sand Blaster", 750)
    };

    // c(i)::trade, tprice, ttech, unit  (1..10)
    public static readonly CargoInfo[] Cargo =
    {
        null,
        new("food", 2, 1, "tonne"), new("slaves (*)", 20, 1, "head"), new("textiles", 8, 2, "tonne"),
        new("minerals", 15, 1, "tonne"), new("alloys", 20, 4, "tonne"), new("luxuries", 200, 1, "tonne"),
        new("narcotics (*)", 150, 1, "kilo"), new("computers", 100, 8, "unit"), new("machinery", 60, 7, "unit"),
        new("gold", 80, 1, "kilo")
    };

    // legal$(1..5)
    public static readonly string[] Legal = { "", "clean", "mild offender", "offender", "fugitive", "outlaw" };

    // s(-1..23): index with Ship(n); -1 and 0 are blank records.
    private static readonly ShipStats[] ShipTable =
    {
        new(), // -1
        new(), // 0
        new("Viper class GalPol ship", 70, 2, 3, 50, 3, 9, 200000, 1, 8, 85, 70),
        new("Cobra Class free trader", 100, 1, 5, 200, 3, 0, 200000, 1, 10, 95, 85),
        new("Python class transport", 95, 1, 2, 350, 2, 3, 200000, .75, 12, 95, 80),
        // The original DATA line read "...,4,200500,-500,..." with rarity and cost garbled, so the
        // Adder could never be sold (rarity >= 9) and would have cost -500. Corrected to the evident
        // intent: rarity 5 (like the Asp), list price 200,500.
        new("Adder class fighter", 50, 2, 5, 50, 4, 5, 200500, 1.25, 8, 90, 65),
        new("Ophidion class scout ship", 110, 2, 4, 100, 4, 7, 204000, 1.5, 15, 95, 90),
        new("Asp class luxury yacht", 120, 2, 4, 150, 3, 5, 205000, 1, 10, 83, 70),
        new("Krait class fighter", 30, 3, 5, 50, 4, 6, 199950, 1.25, 7, 80, 70),
        new("Fer de Lance", 150, 3, 5, 130, 4, 7, 400000, 1.25, 12, 95, 90),
        new("Thargoid ship", 250, 3, 5, 100, 4, 8.5, 500000, 1, 10, 80, 90),
        new("Asteroid", 5, 0, 0, 0, 0, 9, 0, 0, 0, 0, 0),
        new("Imperial Destroyer", 200, 3, 5, 170, 5, 8, 450000, 1, 12, 80, 70),
        new("Imperial Cruiser", 300, 4, 5, 400, 6, 8.8, 1200000, 1.25, 13, 80, 70),
        new("Imperial Battlestar", 420, 5, 5, 1000, 9, 8.95, 5200000, 1.25, 14, 80, 70),
        new("Missile", 5, 0, 0, 0, 0, 9, 0, 1.5, 0, 0, 0),
        new("Exploration ship", 340, 4, 5, 200, 8, 8.9, 2200000, 1.5, 14, 99, 93),
        new("Heavy Battle Carrier", 650, 2, 3, 100, 3, 8.7, 1700000, .75, 10, 82, 80),
        new("Death Star", 3000, 5, 20, 500, 20, 9, 9200000, .75, 15, 65, 50),
        new("GalPol Commando ship", 230, 3, 6, 200, 6, 9, 500000, 1, 11, 80, 85),
        new("Boa Class Bounty Hunter", 135, 2, 5, 400, 3, 4, 225000, 1.25, 12, 55, 55),
        new("Federation Starbase", 50000, 7, 50, 10000, 5, 9, 10200000, 0, 0, 90, 50),
        new("Thargoid Mothership", 850, 6, 20, 1000, 6, 9, 6000000, 1, 10, 98, 92),
        new("Sand Cloud", 1000, 0, 0, 0, 0, 9, 0, 0, 0, 0, 0),
        new("Yugo class Rescue ship", 15, 1, 1, 8, 1, 6, 195000, .75, 5, 80, 35)
    };

    /// <summary>s(n) for n in -1..23. Out of range values map to the blank record.</summary>
    public static ShipStats Ship(int n)
    {
        if (n < -1 || n > NtShips) return ShipTable[1];
        return ShipTable[n + 1];
    }

    // rank$(i), points(i)  (1..10)
    public static readonly string[] RankName =
    {
        "", "Rookie", "Novice", "Average", "Dangerous", "Deadly", "ELITE", "MASTER", "SUPREME", "ULTIMATE", "GAL GOD"
    };
    public static readonly double[] RankPoints = { 0, 0, 250, 800, 2000, 5000, 12000, 30000, 60000, 150000, 500000 };

    // action_cost$(i,1), action_cost$(i,2): m=move, c=combat, f=free
    public static readonly (string Cmd, char Cost)[] ActionCost =
    {
        ("j", 'm'), ("re", 'f'), ("ah", 'm'), ("ab", 'm'), ("a", 'm'), ("c", 'f'), ("t", 'm'),
        ("o", 'f'), ("m", 'c'), ("r", 'c'), ("f", 'c'), ("bo", 'm'), ("d", 'm'), ("e", 'c'), ("s", 'f'),
        ("b", 'f'), ("fl", 'm'), ("sa", 'c'), ("ec", 'c'), ("?", 'f'), ("cl", 'c'), ("ls", 'c'),
        // aliases documented in the newer help files
        ("st", 'm'), ("-", 'm'), ("+", 'm'), ("help", 'f')
    };

    public const int ShipViper = 1, ShipCobra = 2, ShipPython = 3, ShipAdder = 4, ShipOphidion = 5, ShipAsp = 6,
        ShipKrait = 7, ShipFerDeLance = 8, ShipThargoid = 9, ShipAsteroid = 10, ShipDestroyer = 11,
        ShipCruiser = 12, ShipBattlestar = 13, ShipMissile = 14, ShipExploration = 15, ShipCarrier = 16,
        ShipDeathStar = 17, ShipCommando = 18, ShipBoa = 19, ShipStarbase = 20, ShipMothership = 21,
        ShipSandCloud = 22, ShipYugo = 23;
}
