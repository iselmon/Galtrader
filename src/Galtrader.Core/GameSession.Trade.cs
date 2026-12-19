namespace Galtrader.Core;

/// <summary>Planets, markets, the bank, the trading center and the ship dealer.</summary>
public sealed partial class GameSession
{
    // ------------------- correct atan function (degrees) ------------------
    private static double Atan(double x, double y)
    {
        double angle;
        if (x != 0)
        {
            angle = Math.Atan(Math.Abs(y) / Math.Abs(x)) * 180.0 / Math.PI;
            if (Basic.Sgn(x) + Basic.Sgn(y) == 0) angle = angle + 2 * (90 - angle);
            if (Basic.Sgn(y) == -1 || (Basic.Sgn(y) == 0 && Basic.Sgn(x) == -1)) angle += 180;
        }
        else
        {
            angle = Basic.Sgn(y) == 1 ? 90 : 270;
        }
        return angle;
    }

    private static string Trade20(int i) => Basic.Fixed(GameData.Cargo[i].Trade, 20);
    private static string Unit(int i) => GameData.Cargo[i].Unit;
    private static string TradeName(int i) => GameData.Cargo[i].Trade;
    private static string EquipName(int i) => GameData.Equipment[i].Name;

    // ------------------------- init_equipment -------------------------
    private void InitEquipment()
    {
        factor = 1 - (pt.Tech * 2) / 100.0 + (10 - pt.Population) / 20.0;
        fuelprice = Int(5 - pt.Tech / 2.0 + Int(2 * rnd));
        for (int i = 1; i <= GameData.NtEquip; i++) eprice[i] = -1;
        if (pt.Tech > 8)
        {
            eprice[16] = Int(15000 * factor + 2000 * rnd);
            eprice[23] = Int(6000 * factor + 1000 * rnd);
            eprice[14] = Int(60000 * factor + 6000 * rnd);
            eprice[18] = Int(18000 * factor + 3000 * rnd);
        }
        if (pt.Tech == 10)
        {
            eprice[19] = Int(40000 * factor + 2000 * rnd);
            eprice[15] = Int(70000 * factor + 5000 * rnd);
            if (rnd > .98) eprice[22] = Int(50000 * factor + 5000 * rnd);
        }
        if (pt.Tech > 7)
        {
            eprice[5] = Int(8000 * factor + 1000 * rnd);
            eprice[6] = Int(8000 * factor + 1000 * rnd);
            eprice[9] = Int(5000 * factor + 500 * rnd);
            eprice[12] = 800 * factor;
            eprice[24] = Int(4000 * factor + 1000 * rnd);
        }
        if (pt.Tech > 3)
        {
            eprice[3] = Int(4000 * factor + 500 * rnd);
            eprice[4] = Int(4000 * factor + 500 * rnd);
            eprice[7] = Int(2000 * factor + 200 * rnd) + Int(1500 + 1000 * rnd) * pr.Escapes;
            eprice[11] = Int(5000 * factor + 200 * rnd);
        }
        eprice[1] = Int(500 * factor + 100 * rnd);
        eprice[2] = Int(500 * factor + 100 * rnd);
        eprice[8] = Int(800 * factor + 200 * rnd);
        eprice[10] = Int(700 * factor + 100 * rnd);
        eprice[13] = 50;
        double shipsale = pt.Tech + pt.Population;
        for (int i = 1; i <= GameData.NtShips; i++)
        {
            soldHere[i] = false;
            if (shipsale * rnd * rnd >= s(i).Rarity && s(i).Rarity < 9) soldHere[i] = true;
            if (i == 9 && pt.Zone != 4) soldHere[i] = false;
            if (pt.Zone == 1 && i == 12 && rnd > .5) soldHere[i] = true;
            negCost[i] = s(i).Cost;
            temperature[i] = -1;
        }
    }

    // ---------------------- Initialize Planet (1900) -------------------
    private void InitPlanetMarket()
    {
        InitEquipment();
        for (int i = 1; i <= 10; i++)
        {
            c[i].PPrice = Int(GameData.Cargo[i].TPrice * (.7 + rnd / 2));
            if (pt.Tech < GameData.Cargo[i].TTech) c[i].QTrade = -1;
            else c[i].QTrade = pt.Population * 10 + Int(50 * rnd);
            if (pt.Zone == 1 && c[i].QTrade != -1) c[i].QTrade = c[i].QTrade * 2 + Int(100 * rnd);
            if (pt.Zone == 4 && c[i].QTrade != -1) c[i].QTrade = c[i].QTrade * 3;
            if (pt.Zone == 2 && c[i].QTrade != -1) c[i].QTrade = c[i].QTrade + Int(30 * rnd);
        }
        if (pt.Trade == 1) c[1].QTrade = c[1].QTrade + 50 + Int(10 * pt.Population * rnd);
        if (pt.Trade == 1) c[9].PPrice = c[9].PPrice + Int(10 * rnd);
        if (pt.Trade == 3) c[9].PPrice = c[9].PPrice - Int(10 * rnd);
        if (pt.Trade == 3) c[9].QTrade = c[9].QTrade + Int(50 * rnd);
        if (pt.Trade == 5) c[6].PPrice = c[6].PPrice + Int(20 * rnd);
        if (pt.Tech > 8) c[8].PPrice = c[8].PPrice - Int(15 * rnd);
        if (pt.Government == 10 || pt.Government == 5) c[7].PPrice = Int(c[7].PPrice / 2);
        if (pt.Population > 7) c[1].PPrice = c[1].PPrice + Int(2 * rnd + 1);
        if (pt.Tech < 5) c[6].PPrice = c[6].PPrice - Int(10 * rnd + 5);
        if (pt.Tech < 5) c[7].PPrice = c[7].PPrice - Int(20 * rnd);
        if (pt.Tech > 8) c[7].PPrice = c[7].PPrice + Int(50 * rnd + 10);
        if (pt.Trade == 10) c[4].PPrice = Int(c[4].PPrice / 2);
        if (pt.Tech > 6) c[5].PPrice = c[5].PPrice + Int(10 * rnd + 6);
        if (pt.Tech < 4) c[3].PPrice = c[3].PPrice - Int(5 * rnd + 1);
        if (pt.Law < 5) c[2].PPrice = c[2].PPrice + Int(10 * rnd + 10);
        if (pt.Trade < 5) c[1].PPrice = c[1].PPrice + Int(2 * rnd);
        if (pt.Trade == 2) c[1].PPrice = c[1].PPrice + Int(2 * rnd);
        if (pt.Trade == 6 && c[2].PPrice > 0) c[2].PPrice = c[2].PPrice - Int(3 * rnd);
        c[10].PPrice = Int(50 * rnd + 50);
        if (c[3].PPrice == 0) c[3].PPrice = 1;
        if (pt.Zone == 1)
        {
            c[8].PPrice = c[8].PPrice * 2 + Int(70 * rnd + 20);
            c[9].PPrice = c[9].PPrice * 3;
            c[6].PPrice = c[6].PPrice - Int(60 * rnd + 50);
        }
        // set base prices to initial current prices
        for (int i = 1; i <= GameData.NtCargo; i++) c[i].BPrice = c[i].PPrice;
        if (pt.Zone == 4) c[7].PPrice = Int(c[7].PPrice / 2);
        if (pt.Zone == 3) c[10].PPrice = c[10].PPrice - Int(10 * rnd + 5);
        // keep every price at least 1 credit so "can afford" arithmetic stays finite
        for (int i = 1; i <= GameData.NtCargo; i++) if (c[i].PPrice < 1) c[i].PPrice = 1;
    }

    // ----------------- Describe Planet (2100) ---------------------
    private void DescribePlanet()
    {
        Disp.BeginUpdate();
        if (scannerOn) Disp.HideScanner();
        Disp.ErasePlanet();
        Disp.PastePlanet();
        Disp.EndUpdate();
        Disp.PlanetLine("Data on:         " + pt.Name);
        double r = Math.Sqrt(pt.Xp * pt.Xp + pt.Yp * pt.Yp);
        double ra = Atan(pt.Xp, pt.Yp);
        Disp.PlanetLine("");
        Disp.PlanetLine("Classification:  " + GameData.Zone[pt.Zone]);
        Disp.PlanetLine("Galactic Coords. Ring:" + Str(Int(r)) + " Ray:" + Str(Int(ra)));
        Disp.PlanetLine("Population:      " + Str(pt.Population) + " Billion");
        Disp.PlanetLine("Government:");
        Disp.PlanetLine("  " + GameData.Government[Math.Clamp(pt.Government, 1, 10)]);
        Disp.PlanetLine("Law Level:");
        Disp.PlanetLine("  " + GameData.Law[Math.Clamp(pt.Law, 1, 11)]);
        Disp.PlanetLine("Trade Class:");
        Disp.PlanetLine("  " + GameData.TradeClass[Math.Clamp(pt.Trade, 1, 12)]);
        Disp.PlanetLine("Technical Level: ");
        Disp.PlanetLine("  " + GameData.TechLevel[Math.Clamp(pt.Tech, 1, 10)]);
        if (scannerOn)
        {
            newSmg = true;
            DescribeVicinity();
            Disp.UnpastePlanet();
        }
    }

    // ------------------------- update_prices -------------------------
    private void UpdatePrices()
    {
        if (ActionGet(name(pr.Planet)))
        {
            double tp = 75 * (3 + pt.Population);
            for (int i = 1; i <= GameData.NtCargo; i++)
            {
                if (c[i].QTrade > tp)
                    c[i].PPrice = Int(c[i].BPrice / 2 + Math.Exp(-(c[i].QTrade - tp) / (2 * tp)) * c[i].BPrice / 2);
                else
                    c[i].PPrice = c[i].BPrice;
                if (c[i].PPrice < 1) c[i].PPrice = 1;
            }
            ActionUpdate();
        }
        ActionFree();
    }

    // ----------------------- Status (2200) -------------------------
    private void Status()
    {
        Disp.EraseTrade();
        if (scannerOn) Disp.HideScanner();
        Disp.TradeLine("----- Commander " + Basic.TrimEnd(pr.PersonalName) + " ------");
        Disp.TradeLine("");
        Disp.TradeLine("Rank:               " + GameData.RankName[Math.Clamp(pr.Rank, 1, GameData.NtRank)]);
        Disp.TradeLine("Kills:              " + Str(pr.Kills));
        Disp.TradeLine("Legal Status:       " + GameData.Legal[Math.Clamp(pr.Legal, 1, GameData.NtLegal)]);
        Disp.TradeLine("");
        Disp.TradeLine("------- Ship Status -------");
        Disp.TradeLine("Type:               " + s(pr.ShipType).Name);
        Disp.TradeLine("Empty Cargo Space:  " + Str(pr.MaxCargo) + " units");
        Disp.TradeLine("Jump Range:         " + Str(pr.MaxFuel) + " light years");
        Disp.TradeLine("Maneuver Speed:    " + Str(pr.Speed * 2000) + " km/s");
        Disp.TradeLine("Comlink1, Comlink2: " + Str(pr.Chan1) + ", " + Str(pr.Chan2));
        Disp.TradeLine("");
        if (pr.TotCargo != 0)
        {
            Disp.ColPos = 48;
            Disp.RowPos = 1;
            Disp.TradeAt("Cargo carried  Amount");
            int n = 0;
            for (int i = 1; i <= GameData.NtCargo; i++)
            {
                if (pr.Cargo[i] != 0)
                {
                    n++;
                    string a = Basic.Fixed(TradeName(i), 13) + "  " + Str(pr.Cargo[i]) + " " + Unit(i) + "s";
                    Disp.RowPos = n + 2;
                    Disp.TradeAt(a);
                }
            }
        }
        Disp.More();
        Disp.EraseTrade();
        Disp.TradeLine("Equipment mounted");
        Disp.TradeLine("");
        for (int i = 1; i <= GameData.NtEquip; i++)
            if (i != 13 && pr.Equip[i] >= 1) Disp.TradeLine(" - " + EquipName(i));
        if (scannerOn)
        {
            newSmg = true;
            DescribeVicinity();
        }
    }

    // ------------------------- Bank (1800) ---------------------------
    private void Bank()
    {
        if (scannerOn) Disp.HideScanner();
        Disp.EraseTrade();
        if (pt.Tech < 3)
        {
            Disp.TextLine("Banking facilities not available on " + pt.Name + ".");
            return;
        }
        if (revived == "OK")
        {
            Disp.TextLine("The Bank is temporarily closed for restructuring.");
            return;
        }
        Disp.EraseTrade();
        Disp.TradeLine("Welcome to the local branch of the Galactic Bank.");
        Disp.TradeLine("");
        Disp.TradeLine("1) Request a Loan.");
        Disp.TradeLine("2) Repay a Loan.");
        Disp.TradeLine("3) ComLink credits transfer.");
        Disp.TextLine("Select option (0 to exit.)");
        while (true)
        {
            // 1810
            double option = Val(Disp.Input("OPTION> "));
            switch ((int)option)
            {
                case 1:
                {
                    if (loanReject)
                    {
                        Disp.TextLine("You've already been rejected.  Get Out!");
                        continue;
                    }
                    double a = Val(Disp.Input("Enter amount to borrow> "));
                    if (a <= 0)
                    {
                        Disp.Error("Cancelled.");
                        continue;
                    }
                    bool reject = a + Int(a / 2 * rnd) > pr.Credits * 2 || pr.Legal != 1 || pr.Escapes > 50 || pr.Debt > 0;
                    if (reject)
                    {
                        Disp.TextLine("We regret to inform you that we cannot approve your loan.");
                        loanReject = true;
                        continue;
                    }
                    pr.Interest = 20 + Int(10 * rnd);
                    Disp.TextLine("Congratulations - Your loan request has been approved.");
                    Disp.TextLine("You are hereby loaned " + Str(a) + " credits at a per jump interest");
                    Disp.TextLine("rate of " + Str(pr.Interest) + "%.  The principal and interest are");
                    Disp.TextLine("due after 5 jumps.");
                    pr.Due = pr.Moves + 5;
                    pr.Credits += a;
                    ShowStatus();
                    pr.Debt = a;
                    loanReject = true;
                    continue;
                }
                case 2:
                {
                    Disp.TextLine("You owe " + Str(pr.Debt) + " due in " + Str(pr.Due - pr.Moves) + " jumps.");
                    double a = Val(Disp.Input("Enter amount to repay> "));
                    if (a <= 0 || pr.Credits - a < 0)
                    {
                        Disp.Error("Cancelled.");
                        continue;
                    }
                    pr.Credits -= a;
                    ShowStatus();
                    pr.Debt -= a;
                    Disp.TextLine("Thank you for your payment.");
                    if (pr.Debt < 0) pr.Debt = 0;
                    continue;
                }
                case 3:
                {
                    if (pr.Moves < 5 && superUserMode == 0)
                    {
                        Disp.TextLine("As a new trader, you are not authorized to transfer credits.");
                        continue;
                    }
                    string u = Basic.Upper(Disp.Input("Enter beneficiary of transfer> "));
                    if (u == "") continue;
                    if (!ValidId(u)) continue;
                    double a = Val(Disp.Input("Enter amount to be sent> "));
                    if (a < 0 || a > pr.Credits - pr.Debt)
                    {
                        Disp.Error("Invalid amount.");
                        continue;
                    }
                    if (a > 1000000)
                    {
                        Disp.Error("Credit Transaction cannot be performed without Federation approval.");
                        continue;
                    }
                    pr.Credits -= a;
                    if (PlayerGet(pr.Username))
                    {
                        op.Credits = pr.Credits;
                        PlayerUpdate();
                    }
                    PlayerFree();
                    ShowStatus();
                    string m = "%%mo" + Fixed4(u) + Str(Int(a * 9 / 10)) + ".";
                    Disp.TextLine("Sending... Transaction charges: " + Str(Int(a * 1 / 10)));
                    SendMessage(u, pr.Username, m);
                    continue;
                }
                case 0:
                    // 1850
                    if (scannerOn)
                    {
                        newSmg = true;
                        DescribeVicinity();
                    }
                    return;
                default:
                    continue;
            }
        }
    }

    // ------------------------ Trade (2500) --------------------------
    private void Trade()
    {
        if (pr.OnGround != 1)
        {
            Disp.Error("You have to be on the surface to trade.");
            return;
        }
        Disp.EraseTrade();
        while (true)
        {
            string a = Disp.Input("TRADE> ").ToLowerInvariant();
            menumode = "trade";
            switch (a)
            {
                case "q":
                case "":
                    return;
                case "?":
                case "help": Help(); break;
                case "x": SelectShip(); break;
                case "f": BuyFuel(); break;
                case "e": EquipShip(); break;
                case "p": SeeRates(); break;
                case "b": BuyCargo(); break;
                case "s": SellCargo(); break;
                case "c": Status(); break;
                case "u":
                    if (pr.Equip[23] != 1) Disp.Error("Trading computer not fitted.");
                    else TradingComputer();
                    break;
                default:
                    Disp.Error("Invalid Command - Enter '?' for help");
                    break;
            }
        }
    }

    // ---------------------- Use Trading Computer (2530) -------------------
    private void TradingComputer()
    {
        menumode = "comp";
        while (true)
        {
            string a = Disp.Input("QUERY COMPUTER> ").ToLowerInvariant();
            switch (a)
            {
                case "?":
                case "help":
                    Help();
                    break;
                case "pl":
                    Disp.EraseTrade();
                    Disp.TradeLine("Trade data is available on the following planets.");
                    for (int i = 1; i <= numplanets; i++)
                        if (tracomp[i, 1] != 0) Disp.TradeLine(name(i));
                    break;
                case "p":
                {
                    string pn = Basic.Upper(Disp.Input("PLANET> "));
                    int idx = 0;
                    for (int i = 1; i <= numplanets; i++)
                        if (name(i) == pn && tracomp[i, 1] != 0) { idx = i; break; }
                    if (idx == 0)
                    {
                        Disp.Error("No data available on " + pn + ".");
                        break;
                    }
                    Disp.EraseTrade();
                    Disp.TradeLine("Trading Data on " + name(idx) + ":");
                    Disp.TradeLine("Item                estimated Price     Samples");
                    for (int j = 1; j <= GameData.NtCargo; j++)
                    {
                        string a1 = Str(tracomp[idx, j]);
                        string a2 = Str(tracomp[idx, GameData.NtCargo + 3]);
                        Disp.TradeLine(Trade20(j) + a1 + Basic.Space(20 - a1.Length) + a2);
                    }
                    break;
                }
                case "i":
                {
                    Disp.TextLine("Enter Number of item on which you want trading information.");
                    int item;
                    while (true)
                    {
                        double v = Val(Disp.Input("ITEM> "));
                        if (v == 0) return;
                        if (v < 1 || v > GameData.NtCargo || v != Int(v))
                        {
                            Disp.Error("Invalid item number.");
                            continue;
                        }
                        item = (int)v;
                        break;
                    }
                    Disp.EraseTrade();
                    int pmax = 0, pmin = 10000;
                    string psell = "", pbuy = "";
                    Disp.TradeLine("Planet              " + TradeName(item) + " price.");
                    for (int i = 1; i <= numplanets; i++)
                    {
                        if (tracomp[i, item] != 0)
                        {
                            Disp.TradeLine(Basic.Fixed(name(i), 20) + Str(tracomp[i, item]));
                            if (tracomp[i, item] > pmax) { pmax = tracomp[i, item]; psell = name(i); }
                            if (tracomp[i, item] < pmin) { pmin = tracomp[i, item]; pbuy = name(i); }
                        }
                    }
                    Disp.TradeLine("The best place to buy " + TradeName(item) + " is " + pbuy + " (price = " + Str(pmin) + ")");
                    Disp.TradeLine("and the best place to sell is " + psell + " (price = " + Str(pmax) + ")");
                    break;
                }
                case "":
                case "q":
                    return;
                default:
                    Disp.Error("Invalid command - Enter '?' for help.");
                    break;
            }
        }
    }

    // ------------------------- buy fuel (2550) -------------------------
    private void BuyFuel()
    {
        while (true)
        {
            Disp.EraseTrade();
            Disp.TradeLine("Fuel is selling at " + Str(fuelprice) + " credits/lightyear.");
            Disp.TradeLine("How much do you want to purchase (max " + Str(pr.MaxFuel - pr.Fuel) + ")");
            bool restart = false;
            while (true)
            {
                double a = Val(Disp.Input("FUEL> "));
                if (a < 0) { restart = true; break; }
                if (a == 0) return;
                if (a + pr.Fuel > pr.MaxFuel)
                {
                    Disp.Error("Your tanks won't hold that much.");
                    continue;
                }
                if (pr.Credits - fuelprice * a < 0)
                {
                    Disp.Error("You don't have enough money for that!");
                    continue;
                }
                pr.Credits -= fuelprice * a;
                ShowStatus();
                pr.Fuel += a;
                ShowStatus();
                Disp.TradeLine("You buy " + Str(a) + " lightyears of fuel.");
                return;
            }
            if (!restart) return;
        }
    }

    // ------------------------- equip ship (2570) -------------------------
    private void EquipShip()
    {
        Disp.EraseTrade();
        Disp.TradeLine("Item                     Price     Item                     Price");
        Disp.ColPos = 36;
        Disp.RowPos = 2;
        for (int i = 1; i <= GameData.NtEquip; i++)
        {
            if (eprice[i] != -1 || superUserMode == 1)
            {
                string a1 = Str(eprice[i]);
                string a = Str(i) + Basic.Space(3 - Str(i).Length) + Basic.Fixed(EquipName(i), 20) + "  " + a1;
                if (i > 12)
                {
                    Disp.TradeAt(a);
                    Disp.RowPos++;
                }
                else
                {
                    Disp.TradeLine(a);
                }
            }
        }
        Disp.TradeLine("");
        Disp.ColPos = 1;
        Disp.RowPos = 14;
        Disp.TradeAt("Note: The purchase of an escape capsule includes ship destruction insurance.");
        while (true)
        {
            // 2583
            string input = Disp.Input("Item to purchase> ");
            if (input == "") return;
            double av = Val(input);
            if (av == 0) return;
            if (av < 0 || av > GameData.NtEquip || av != Int(av))
            {
                Disp.Error("Invalid item - re-enter");
                continue;
            }
            int a = (int)av;
            var ship = s(pr.ShipType);
            if (superUserMode == 0)
            {
                if (pr.Credits - eprice[a] < 0)
                {
                    Disp.Error("You can't afford that!");
                    continue;
                }
                if (((a == 1 || a == 3 || a == 5) && (a + 1) / 2.0 > ship.MLaser) ||
                    (a == 14 && ship.MLaser < 4) || (a == 17 && ship.MLaser < 5))
                {
                    Disp.TextLine("You can't fit that laser on a " + ship.Name);
                    continue;
                }
                if ((a == 2 || a == 4 || a == 6) && a / 2.0 > ship.MLaser)
                {
                    Disp.TextLine("You can't fit that laser on a " + ship.Name);
                    continue;
                }
                if (eprice[a] == -1)
                {
                    Disp.Error("That is not sold on this world.");
                    continue;
                }
                if (a != 13 && pr.Equip[a] >= 1)
                {
                    Disp.Error("You already have one of those!");
                    continue;
                }
                if (a == 13 && pr.Equip[a] == pr.MaxMissile)
                {
                    Disp.TextLine("Your missile rack is full.");
                    continue;
                }
            }
            // 2590
            if (a == 12) pr.MaxMissile += 3;
            if (a != 13)
            {
                Disp.TextLine("You buy a " + EquipName(a) + " and install it in your ship.");
                pr.Credits -= eprice[a];
                if (a == 16) pr.ScanRange = 4.5;
                ShowStatus();
            }
            if (a == 1 || a == 3 || a == 5 || a == 14 || a == 17)
            {
                double b = (pr.Equip[1] + 4 * pr.Equip[3] + 8 * pr.Equip[5] + pr.Equip[14] * 16 + pr.Equip[17] * 40) * 300;
                Disp.TextLine("You get " + Str(b) + " Credits rebate for trading in your old laser.");
                pr.Credits += b;
                ShowStatus();
                pr.Equip[1] = 0; pr.Equip[3] = 0; pr.Equip[5] = 0; pr.Equip[14] = 0; pr.Equip[17] = 0;
            }
            if (a == 2 || a == 4 || a == 6 || a == 10)
            {
                double b = Int(pr.Equip[2] + 4 * pr.Equip[4] + 8 * pr.Equip[6] + pr.Equip[10] / 2) * 300;
                Disp.TextLine("You get " + Str(b) + " credits rebate for turning in your old laser.");
                pr.Credits += b;
                ShowStatus();
                pr.Equip[2] = 0; pr.Equip[4] = 0; pr.Equip[6] = 0; pr.Equip[10] = 0;
            }
            if (a == 13)
            {
                BuyMissiles(a);
            }
            else
            {
                pr.Equip[a] = pr.Equip[a] + 1;
                if (a == 8) pr.MaxCargo *= 2;
                if (a == 11) pr.MaxEnergy += 100;
            }
        }
    }

    // ------------------------ Buy Missile (2900) -----------------------
    private void BuyMissiles(int a)
    {
        while (true)
        {
            Disp.TextLine("You have room for " + Str(pr.MaxMissile - pr.Equip[a]) + " missiles and can afford " + Str(Int(pr.Credits / 50)) + ".");
            bool restart = false;
            while (true)
            {
                double b = Val(Disp.Input("Number of missiles to purchase> "));
                if (b < 0 || b != Int(b)) { restart = true; break; }
                if (b > pr.MaxMissile - pr.Equip[a])
                {
                    Disp.Error("You don't have room for that many.");
                    continue;
                }
                if (50 * b > pr.Credits)
                {
                    Disp.Error("You can't afford that many.");
                    continue;
                }
                Disp.TextLine("You buy " + Str(b) + " missiles and install them in your ship.");
                pr.Equip[a] += b;
                pr.Credits -= b * 50;
                ShowStatus();
                if (pr.Equip[a] == pr.MaxMissile) Disp.TextLine("Your missile rack is now full.");
                return;
            }
            if (!restart) return;
        }
    }

    // --------------------------- see rates (2600) ---------------------------
    private void SeeRates()
    {
        Disp.BeginUpdate();
        Disp.EraseTrade();
        Disp.TextLine("The official trade rates on " + pt.Name + " are listed above.");
        Disp.TradeLine("Item                Price          Quantity");
        if (ActionGet(name(pr.Planet))) { }
        ActionFree();
        for (int i = 1; i <= GameData.NtCargo; i++)
        {
            string a1 = Str(c[i].PPrice);
            string a2;
            if (c[i].QTrade == -1) a2 = "Not available";
            else
            {
                a2 = Str(c[i].QTrade);
                a2 = a2 + Basic.Space(5 - a2.Length) + Unit(i) + "s";
            }
            Disp.TradeLine(Str(i) + Basic.Space(3 - Str(i).Length) + Trade20(i) + a1 + Basic.Space(15 - a1.Length) + a2);
        }
        Disp.TradeLine("");
        Disp.TradeLine("Note - the items marked (*) are classified as illegal by the galactic police");
        Disp.EndUpdate();
    }

    // --------------------------- buy cargo (2650) ---------------------------
    private void BuyCargo()
    {
        if (revived == "OK")
        {
            Disp.TextLine("The trading center is closed by government order.");
            return;
        }
        bool showRates = true;
        while (true)
        {
            if (showRates) SeeRates();          // 2657
            showRates = false;
            // 2667
            double av = Val(Disp.Input("Item to purchase> "));
            if (av == 0) return;
            if (av < 0 || av > 10 || av != Int(av))
            {
                Disp.Error("Re-enter");
                continue;
            }
            int a = (int)av;
            if (a == 2) Disp.TextLine("Note that the slave trade is looked down upon by the Galactic Police");
            Disp.TextLine("<Can afford : " + Str(Int(pr.Credits / Math.Max(1, c[a].PPrice))) + " " + Unit(a) + "s of " + TradeName(a) +
                          "  Can carry : " + Str(pr.MaxCargo - pr.TotCargo) + " " + Unit(a) + "s.>");
            if (a == 7) Disp.TextLine("Narcotics are a risky business. Beware...");
            if (c[a].QTrade == -1)
            {
                Disp.Error("That item isn't available.");
                showRates = true;
                continue;
            }
            double q = Val(Disp.Input("Amount to purchase> "));
            if (q == 0) return;
            if (q < 0)
            {
                Disp.Error("Invalid amount - re-enter");
                continue;
            }
            // make sure quantity available has been updated
            bool have = ActionGet(name(pr.Planet));
            if (q > c[a].QTrade)
            {
                Disp.Error("There isn't that much for sale.");
                ActionFree();
                continue;
            }
            if (q * c[a].PPrice > pr.Credits)
            {
                Disp.TextLine("You can only afford up to " + Str(Int(pr.Credits / Math.Max(1, c[a].PPrice))) + " of " + TradeName(a) + ".");
                ActionFree();
                continue;
            }
            if (pr.TotCargo + q > pr.MaxCargo)
            {
                Disp.TextLine("You only have room for " + Str(pr.MaxCargo - pr.TotCargo) + " " + Unit(a) + "s in your hold.");
                ActionFree();
                continue;
            }
            pr.Cargo[a] += q;
            pr.TotCargo += q;
            if (pr.Legal == 1 && (pr.Cargo[2] + pr.Cargo[7]) * rnd > 50 * rnd) pr.Legal = 2;
            c[a].QTrade -= q;
            if (have) ActionUpdate();
            ActionFree();
            pr.Credits -= q * c[a].PPrice;
            ShowStatus();
            showRates = true;
        }
    }

    // --------------------------- sell cargo (2680) ---------------------------
    private void SellCargo()
    {
        if (revived == "OK")
        {
            Disp.TextLine("The trading center is closed by government order.");
            return;
        }
        Disp.TextLine("The traders offer you the above rates per unit of cargo");
        while (true)
        {
            // show_goods:
            Disp.BeginUpdate();
            Disp.EraseTrade();
            Disp.TradeLine("Item                   Price          Quantity in hold");
            for (int i = 1; i <= GameData.NtCargo; i++)
            {
                string a1 = Str(c[i].PPrice);
                string a2 = Str(pr.Cargo[i]);
                if (pr.Cargo[i] != 0)
                    Disp.TradeLine(Str(i) + Basic.Space(3 - Str(i).Length) + Trade20(i) + a1 + Basic.Space(15 - a1.Length) +
                                   a2 + Basic.Space(5 - a2.Length) + Unit(i) + "s");
            }
            Disp.EndUpdate();
            int a;
            while (true)
            {
                // 2691
                double av = Val(Disp.Input("Item to sell> "));
                if (av < 0 || av > 10 || av != Int(av)) continue;
                if (av == 0) return;
                a = (int)av;
                double q = Val(Disp.Input("Quantity to sell> "));
                if (q == 0) return;
                if (q < 0) q = 0;
                if (pr.Cargo[a] < q)
                {
                    Disp.TextLine("You only have " + Str(pr.Cargo[a]) + " " + Unit(a) + " " + TradeName(a) + ".");
                    continue;
                }
                Disp.TextLine("You sell " + Str(q) + " " + Unit(a) + "s of " + TradeName(a) + " and receive " + Str(c[a].PPrice * q) + " credits.");
                if (ActionGet(name(pr.Planet)))
                {
                    c[a].QTrade += q;
                    ActionUpdate();
                }
                else
                {
                    c[a].QTrade += q;
                }
                ActionFree();
                pr.Cargo[a] -= q;
                pr.Credits += c[a].PPrice * q;
                ShowStatus();
                pr.TotCargo -= q;
                break;
            }
            if (pr.TotCargo == 0) return;
        }
    }

    // ----------------------- select ship (6000) -----------------------
    private void SelectShip()
    {
        if (revived == "OK")
        {
            Disp.TextLine("The ship dealer is closed by government order.");
            return;
        }
        Disp.EraseText();
        Disp.EraseTrade();
        if (pr.Ban == TRUE)
        {
            Disp.TextLine("A security guard throws you out of the building.");
            return;
        }
        if (pr.ShipType == 23 && !soldHere[23] && rnd > .5)
        {
            Disp.TextLine("You'll have to sell that piece of !*?* Yugo elsewhere.");
            pr.Ban = TRUE;
            return;
        }
        int tradein = 0;
        int oldevalue = 0;
        if (pr.ShipType != 0)
        {
            // assess value of old ship
            Disp.TextLine("We access the total value of the options on your ship as shown.");
            for (int i = 7; i <= GameData.NtEquip; i++)
            {
                if (pr.Equip[i] == 1)
                {
                    oldevalue += (int)Int(GameData.Equipment[i].UsedPrice * factor * pr.Equip[i]);
                    Disp.TradeLine(Str(pr.Equip[i]) + " " + EquipName(i) + ": " + Str(Int(GameData.Equipment[i].UsedPrice * factor)));
                }
            }
            Disp.TradeLine("Total equipment value = " + Str(oldevalue));
            Disp.TradeLine("");
            var old = s(pr.ShipType);
            tradein = (int)(old.Cost - Int((pr.TimeOwned * (1 - old.Resale / 100) / 50) * old.Cost) - old.Cost / 500);
            if (tradein < 5000) tradein = 5000;
            Disp.TradeLine("Value of a used " + old.Name + " = " + Str(tradein));
            Disp.More();
            Disp.EraseTrade();
            Disp.EraseText();
        }
        Disp.TextLine("The above ships are for sale at the spaceport on " + pt.Name + ".");
        Disp.TradeLine("Ship" + Basic.Space(34) + "Cost    Energy  Cargo   Laser   Missiles");
        for (int i = 1; i <= GameData.NtShips; i++)
        {
            if (!soldHere[i] && superUserMode == 0) continue;
            string a1 = Str(negCost[i]);
            string a2 = Str(s(i).MEnergy);
            string a3 = Str(s(i).MCargo);
            string a4 = (int)s(i).SLaser switch
            {
                0 => "None", 1 => "Pulse", 2 => "Beam", 3 => "Mil.", 4 => "Excmr", 5 => "X-ray", _ => "Mega"
            };
            string a5 = Str(s(i).MMissile);
            Disp.TradeLine(Str(i) + Basic.Space(3 - Str(i).Length) + Basic.Fixed(s(i).Name, 36) + a1 + Basic.Space(8 - a1.Length) +
                           a2 + Basic.Space(8 - a2.Length) + a3 + Basic.Space(8 - a3.Length) + a4 + Basic.Space(8 - a4.Length) + a5 + Basic.Space(8 - a5.Length));
        }

        while (true)
        {
            // select_ship:
            double bv = Val(Disp.Input("Ship to purchase> "));
            if (bv < 0 || bv > GameData.NtShips || bv != Int(bv)) continue;
            int b = (int)bv;
            if (b == 0 && pr.Energy != 0) return;
            int cost = 0;
            if (superUserMode == 1)
            {
                pr.Credits = 10000000;
                if (b == 0) continue;
                goto buy;
            }
            if (b == 0 && pr.ShipType == 0)
            {
                Disp.TextLine("Are you planning on trading in a bathtub or what?!?");
                continue;
            }
            if (!soldHere[b])
            {
                Disp.Error("Not Available here.");
                continue;
            }

            // ---- haggle with the dealer ----
            int temp;
            if (temperature[b] == -1)
            {
                temp = (int)(100 - s(b).Resale);
                if (tradein == 0) temp = (int)Int(temp / 10.0);
            }
            else
            {
                temp = temperature[b];
            }
            int interested = 1;
            while (interested > 0)
            {
                cost = (int)(negCost[b] - oldevalue - tradein);
                Disp.TextLine("List price : " + Str(negCost[b]));
                Disp.TextLine("Your cost  : " + Str(cost));
                string offerText = Disp.Input("Your Offer> (0 to abort) ");
                double offer = int.TryParse(offerText, out var oi) ? oi : 0;
                double listPrice = negCost[b] == 0 ? -1 : negCost[b];
                double realOffer = offer + oldevalue + tradein;
                if (offer == 0)
                {
                    interested = 0;
                }
                else if (Math.Abs((listPrice - realOffer) / listPrice) * 100 > rnd * 0.3 * temp + 0.1 * temp)
                {
                    Disp.TextLine("That offer is so low you CAN'T be interested.");
                    temp = (int)(temp * 0.5);
                }
                else if (realOffer / listPrice > (listPrice - listPrice * (temp / (10000.0 + Int(3000 * rnd)))) / listPrice)
                {
                    Disp.TextLine("The ship is yours at " + Str(offer) + " credits.");
                    string yn = Disp.Input("Buy it? (y/n)");
                    if (yn.Equals("y", StringComparison.OrdinalIgnoreCase)) interested = -1;
                    temp = (int)(temp * 0.7);
                    negCost[b] = offer + oldevalue + tradein;
                }
                else
                {
                    negCost[b] = Int(negCost[b] - (negCost[b] - realOffer) * temp * (rnd * .8 + .2) / (1 + temp));
                    Disp.TextLine("You can have the ship for " + Str(negCost[b] - oldevalue - tradein) + ".");
                    string yn = Disp.Input("Buy it? (y/n)");
                    if (yn.Equals("y", StringComparison.OrdinalIgnoreCase)) interested = -1;
                    temp = (int)(temp * (0.4 + rnd * 0.3));
                }
            }
            cost = (int)(negCost[b] - oldevalue - tradein);
            temperature[b] = temp;

            if (pr.ShipType == 0 && interested == 0)
            {
                Disp.TextLine("Are you planning on trading in a bathtub or what?!?");
                continue;
            }
            if (interested == 0) return;
            if (pr.TotCargo > s(b).MCargo && pr.Energy == 0)
            {
                pr.TotCargo = s(b).MCargo;
                pr.Cargo[10] = pr.TotCargo;
                Disp.Error("Excess gold dumped.");
            }
            if (pr.TotCargo > s(b).MCargo)
            {
                Disp.TextLine("You'll have to sell some cargo first - there isn't room for it all.");
                return;
            }
            if (s(pr.ShipType).SLaser > 1 && pr.Equip[1] == 1 && rnd > .6)
            {
                Disp.TextLine("Trying to pull a fast one huh! Forget it.");
                double cc = Int(3000 * rnd + 500);
                Disp.TextLine("Surcharge for damage: " + Str(cc) + ".");
                pr.Ban = TRUE;
                if (pr.Credits - cc > 0)
                {
                    pr.Credits -= cc;
                }
                else
                {
                    Disp.TextLine("Kicked out!");
                    return;
                }
            }
            if (pr.Credits - cost < 0)
            {
                Disp.Error("You don't have enough credits.");
                continue;
            }
        buy:
            // 6081
            for (int i = 1; i <= GameData.NtEquip; i++) pr.Equip[i] = 0;
            Disp.TextLine("");
            Disp.TextLine("You buy a used " + s(b).Name + ".");
            if (pr.Fuel > s(b).MFuel) pr.Fuel = s(b).MFuel;
            soldHere[b] = false;
            if (pr.Energy == 0) pr.Fuel = s(b).MFuel;
            pr.TimeOwned = 1;
            pr.Energy = s(b).MEnergy;
            pr.MaxEnergy = pr.Energy;
            pr.Equip[13] = s(b).MMissile - 1;
            int laserEquip = (int)s(b).SLaser switch { 1 => 1, 2 => 3, 3 => 5, 4 => 14, 5 => 17, _ => 0 };
            if (laserEquip != 0) pr.Equip[laserEquip] = 1;
            pr.MaxMissile = s(b).MMissile;
            pr.MaxCargo = s(b).MCargo;
            pr.Credits -= cost;
            pr.Lsj = 0; pr.Cloak = 0;
            ecmStatus = 0;
            pr.Chan1 = 1;
            pr.Chan2 = 2;
            pr.Legal = 1;
            pr.ShipType = b;
            pr.ScanRange = 3;
            pr.MaxFuel = s(b).MFuel;
            pr.Speed = s(b).MDrive;
            ShowStatus();
            _log($"{pr.Username} bought a {s(b).Name} for {cost}");
            return;
        }
    }

    // -------------------- Initial Display (7800) + Introductory Blurb (7900) ---------------------
    private void InitialDisplay()
    {
        Disp.PasteBig();
        Disp.FlashingTitle("GALACTIC  TRADER");
        Disp.BigLine("");
        Disp.BigLine("");
        Disp.BigLine("                                v. " + GameData.Version);
        Disp.BigLine("");
        Disp.BigLine("                       Written by: Stephan Meier");
        Disp.BigLine("");
        Disp.BigLine("                          Cornell University");
        Disp.BigLine("");
        Disp.BigLine("                             Playtested by:");
        Disp.BigLine("");
        Disp.BigLine("                 Elias Michaelides, Cam Haugen, Ben Lee,");
        Disp.BigLine("               Mike Ahn, Hyung Paek, Sunil William Savkar");
        Disp.BigLine("");
        Disp.BigLine("     (c) Copyright 1989 by Stephan Meier.  All rights reserved.");

        string p = Disp.Input("Enter your name, Commander> ");
        pr.PersonalName = Basic.Left(p, 13);
        Disp.EraseIo();

        // 7900: Introductory Blurb
        Disp.EraseBig();
        Disp.BigLine(" ---------  CONGRATULATIONS COMMANDER " + Basic.TrimEnd(pr.PersonalName) + "  ----------");
        Disp.BigLine("");
        Disp.BigLine("The democratic government of " + name(pr.Planet) + " is pleased to inform you");
        Disp.BigLine("That your request for a Trading Permit has been approved.  You are one of ");
        Disp.BigLine("a select few who will have the opportunity to reap the profits and fame");
        Disp.BigLine("associated with the successful trader.  Please note that your Trading Permit");
        Disp.BigLine("may be revoked at any time for conduct in violation of the Code of Statutes.");
        Disp.BigLine("The following is a noncomprehensive list of offences punishable by the above: ");
        Disp.BigLine("");
        Disp.BigLine("  - Use of Anti-matter weapons against Federation ships.");
        Disp.BigLine("  - Excessive overdue taxes.");
        Disp.BigLine("  - Violation of the spirit of Free and Fair Trade.");
        Disp.BigLine("");
        Disp.BigLine("You have managed to amass the 200,000 credits necessary to purchase");
        Disp.BigLine("get a used Cobra class Trader at list price.");
        Disp.BigLine("On behalf of the government of " + name(pr.Planet) + " we wish you a profitable");
        Disp.BigLine("and rewarding career.");
        Disp.More();
    }
}
