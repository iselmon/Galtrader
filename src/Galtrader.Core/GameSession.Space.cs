namespace Galtrader.Core;

/// <summary>Hyperspace jumps, landing, the scanner, other ships and combat.</summary>
public sealed partial class GameSession
{
    private static string ShipName(int shipType) => Basic.TrimEnd(s(shipType).Name);
    private static string User4(Target tg) => Basic.Fixed(tg.Username, 4);

    // find the next available ship insertion point (def next_ship)
    private int NextShip()
    {
        int l12 = 1;
        while (!(l12 == 200 || t[l12].Ship == 0 || t[l12].Ship == -1)) l12++;
        return l12;
    }

    private void SetUser(Target tg, string user) => tg.Username = Basic.Fixed(user, 4);

    // ==================================================================
    //                 Interplanetary Jump (2300)
    // ==================================================================
    private void Jump()
    {
        if (pr.OnGround == 1) melt = 0;
        if (melt == 3)
        {
            Disp.TextLine("Your ionization reactor is shut down - No jump is possible.");
            return;
        }
        if (scannerOn) Disp.HideScanner();
        Disp.EraseTrade();
        Disp.EraseText();
        Disp.TextLine("Worlds within jump range from " + pt.Name + " are listed above.");
        Disp.TradeLine("World          Distance    Ring   Ray      Zone");
        int pCount = 1;
        for (int i = 1; i <= numplanets; i++)
        {
            var p = planet(i);
            double ra = Atan(p.Xp, p.Yp);
            double r = Math.Sqrt(p.Xp * p.Xp + p.Yp * p.Yp);
            double dd = Math.Sqrt(Math.Pow(p.Xp - pt.Xp, 2) + Math.Pow(p.Yp - pt.Yp, 2));
            if (dd <= pr.Fuel && pt.Name != p.Name)
            {
                if (pCount % 14 == 0)
                {
                    Disp.More();
                    Disp.EraseTrade();
                }
                string a1 = Str(Int(dd)), a2 = Str(Int(r)), a3 = Str(Int(ra));
                Disp.TradeLine(Basic.Fixed(p.Name, 15) + a1 + Basic.Space(12 - a1.Length) + a2 + Basic.Space(8 - a2.Length) +
                               a3 + Basic.Space(8 - a3.Length) + GameData.Zone[p.Zone]);
                pCount++;
            }
        }
        if (pCount == 1)
        {
            // nothing in range: say why instead of leaving the list empty
            if (pr.Fuel < pr.MaxFuel)
                Disp.TradeLine("No worlds within " + Str(pr.Fuel) + " light years - your tanks hold " + Str(pr.MaxFuel) +
                               ".  Buy fuel at the trading center (t, then f).");
            else
                Disp.TradeLine("No worlds within the " + Str(pr.MaxFuel) + " light year range of your " + ShipName(pr.ShipType) +
                               ".  A ship with a longer jump range is needed here (t, then x).");
        }
        Disp.TextLine("");
        int newplanet;
        double d;
        while (true)
        {
            // 2320
            string a = Disp.Input("World to jump to> ");
            if (a == "")
            {
                if (scannerOn)
                {
                    newSmg = true;
                    DescribeVicinity();
                }
                return;
            }
            newplanet = _store.FindPlanetIndex(Basic.Upper(a));
            if (newplanet == 0)
            {
                Disp.Error("Planet name not found.");
                continue;
            }
            // 2330
            var np = planet(newplanet);
            d = Math.Sqrt(Math.Pow(np.Xp - pt.Xp, 2) + Math.Pow(np.Yp - pt.Yp, 2));
            if (Int(d) > pr.Fuel && superUserMode == 0)
            {
                Disp.Error("That world is out of jump range.");
                continue;
            }
            break;
        }
        if (pr.Planet == newplanet) melt = 2;
        Disp.EraseTrade();
        pr.Fuel -= Int(d);
        oldplanet = pr.Planet;
        pr.Planet = newplanet;
        pr.Moves++;
        Disp.TradeLine("===== ENGAGING HYPERSPACE DRIVE =====");
        if (numevents > 0) ProcessEvents();
        Disp.RowPos = 3;
        Disp.ColPos = 1;
        var ship = s(pr.ShipType);
        for (int i = 3; i >= 1; i--)
        {
            Disp.TradeAt("HYPERDRIVE ACTIVATION INITIATING: " + Str(i));
            SleepSeconds(1);
            if (rnd * 100 > ship.Reliability && melt == 2 && pr.OnGround == 0)
            {
                Disp.TradeLine("");
                Disp.TradeLine("IONIZATION REACTOR OVERLOAD - EMERGENCY ABORT SEQUENCE ACTIVATED");
                melt = 1;
            }
        }
        if (melt == 1 && rnd > .5)
        {
            Disp.TradeLine("ABORT PROCESS COMPLETE - REACTOR STABILIZED");
            pr.Planet = oldplanet;
            melt = 3;
        }
        if (melt == 1)
        {
            Disp.TradeLine("REACTOR SHUT DOWN FAILED");
            Disp.Condition("RED");
        }
        Disp.RowPos = 5;
        Disp.ColPos = 1;
        Disp.TradeAt("===== HYPERSPACE DRIVE ENGAGED =====");
        Disp.TradeLine("");
        Disp.TradeLine("");
        pr.Ban = 0;
        pr.OnGround = 0;
        double temp = 100 - pr.TimeOwned / 50 * ship.Reliability;
        if (temp < ship.Reliability) temp = ship.Reliability;
        if ((rnd * 100 > temp || melt == 1) && melt != 3 && superUserMode == 0)
        {
            Disp.TradeLine("MISJUMP - Your ship shakes and jerks wildly before stablizing !!!!");
            Disp.Condition("YEL");
            pr.Planet = (int)(numplanets * rnd) + 1;
        }
        // update names to be displayed on scanner.
        var dest = planet(pr.Planet);
        Disp.PName = dest.Name;
        Disp.Ray = Atan(dest.Xp, dest.Yp);
        Disp.Ring = Math.Sqrt(dest.Xp * dest.Xp + dest.Yp * dest.Yp);
        PlanetGet(name(pr.Planet));
        Disp.TradeLine("Jump completed - You are orbiting " + pt.Name + ".");
        revived = "";
        ThargoidMessages();
        ZoneMessages();
        DescribePlanet();
        loanReject = false;                 // free to apply again
        pr.Debt += Int(pr.Debt * (pr.Interest / 100));
        if (pr.Due - pr.Moves == 0 && pr.Debt > 0)
            SendMessage(pr.Username, "GBNK", "Complete Loan repayment of " + Str(pr.Debt) + " is due on landing.");
        if (pr.Due - pr.Moves < 0 && pr.Debt > 0)
        {
            SendMessage(pr.Username, "GBNK", "You are OVERDUE on your loan repayment.  Your account has been@turned over to the police for collection.");
            pr.Legal = 2;
        }
        if (pr.Due - pr.Moves < -10 && pr.Debt > 0) pr.Legal = 3;
        pr.RPos = Int(12 * rnd + 5);
        pr.Direction = 1;
        DeletePlayerFromAction();           // delete from last planet
        _log($"{pr.Username} jumped to {pt.Name}");

        // add_to_action:
        bool newAction = AddPlayerToAction();
        if (!newAction)
        {
            // stuff already there - free up action file
            ActionUpdate();
            ActionFree();
            InitEquipment();
            UpdatePrices();
            newSmg = true;
            DescribeVicinity();
            return;
        }

        // first player to arrive here - initialize everything....
        InitPlanetMarket();
        GenerateArrivalShips();
        if (pt.Zone == 1 && !SafeJump) WarZone();
        GalacticFleet();
        if (pr.Rank > 3 && pr.Legal > 2) Commandos();
        if (pr.Rank > 1 && pr.Legal > 2) PoliceTrap();
        ActionPut();
        ActionFree();
        newSmg = true;
        DescribeVicinity();
    }

    // ---- difficulty knobs from galtrader.conf (not in the original game) ----
    /// <summary>True while the trader is still within the configured number of safe jumps.</summary>
    private bool SafeJump => pr.Moves <= _cfg.SafeJumps;
    private double encScale => _cfg.EncounterScale;
    private double thargScale => _cfg.ThargoidScale;
    private double aggrScale => _cfg.AggressionScale;

    // determine ships present on completing jump (2300, after 1900)
    private void GenerateArrivalShips()
    {
        bool safe = SafeJump;
        bool skipAuthorities = (pt.Zone == 2 && rnd > .5) || (pt.Zone == 3 && rnd > .2) || pt.Zone == 4;
        if (!skipAuthorities)
        {
            if (pt.Zone > 4 && pt.Population > 3 && pt.Tech > 3)
            {
                // starbase
                noship++;
                var sb = t[(int)noship];
                sb.Ship = 20;
                sb.SEnergy = s(20).MEnergy;
                sb.SPos = pt.Population;
                sb.SIntent = 0;
                sb.SMissile = 130;
                SetUser(sb, "SB-1");
            }
            for (int i = 1; i <= pt.Law; i++)
            {
                if (rnd > .6)
                {
                    // police ships
                    noship++;
                    var gp = t[(int)noship];
                    gp.Ship = 1;
                    gp.SEnergy = s(1).MEnergy;
                    gp.SPos = Int(15 * rnd + 1);
                    gp.SIntent = 0;
                    gp.SMissile = s(1).MMissile;
                    SetUser(gp, "GP" + Str(noship));
                }
            }
        }
        // 2381
        for (int i = 1; i <= pt.Government; i++)
        {
            double a = rnd;
            bool shipHere = !safe && a > GameConfig.Scaled(.7, encScale);
            if (shipHere)
            {
                // arbitrary ships other than police
                noship++;
                var ts = t[(int)noship];
                ts.Ship = (int)Int(9 * rnd + 2);
                if (ts.Ship == 10) ts.Ship = 19;
                ts.SPos = Int(15 * rnd + 1);
                DetermineNextMove((int)noship);
                ts.SEnergy = s(ts.Ship).MEnergy;
                if (rnd > .97 && pr.Moves > 10) ts.SEnergy += 100;
                ts.SMissile = s(1).MMissile;
                SetUser(ts, "S" + Str(noship) + Str(Int(10 * rnd)));
            }
            if (a > .5)
            {
                // asteroids
                noship++;
                var ts = t[(int)noship];
                ts.Ship = 10;
                ts.SPos = Int(15 * rnd + 1);
                DetermineNextMove((int)noship);
                ts.SEnergy = s(10).MEnergy;
                ts.SMissile = s(10).MMissile;
                SetUser(ts, "-");
            }
            if (shipHere) t[(int)noship].SIntent = 0;
        }
        double aa = rnd;
        double where = 5;
        double b = 0;
        if ((aa > .9 && pt.Zone > 4) || (aa > .3 && pt.Zone == 1) || pt.Zone == 4)
            b = Int((pr.Thargoid / 1.5) * rnd + 1);
        b = safe ? 0 : Int(b * thargScale);
        if (b > 3 && rnd > .78)
        {
            // thargoid mothership
            noship++;
            var ts = t[(int)noship];
            ts.Ship = 21;
            ts.SPos = Int(10 * rnd);
            DetermineNextMove((int)noship);
            ts.SEnergy = s(21).MEnergy;
            ts.SMissile = s(21).MMissile;
            SetUser(ts, "TMS1");
        }
        else
        {
            // thargoid raid
            for (int i = 1; i <= b; i++)
            {
                noship++;
                var ts = t[(int)noship];
                ts.Ship = 9;
                ts.SPos = Int(5 * rnd + where);
                DetermineNextMove((int)noship);
                ts.SEnergy = s(9).MEnergy;
                ts.SMissile = s(9).MMissile;
                SetUser(ts, "TH" + Str(noship));
            }
        }
        if ((pr.Moves > 25 && !safe) || debug == 1)
        {
            if (rnd > GameConfig.Scaled(.965, encScale) || debug == 1)
            {
                // exotic ship encounter
                noship++;
                var ts = t[(int)noship];
                ts.Ship = (int)Int(4 * rnd + 15);
                ts.SPos = Int(7 * rnd + 5);
                DetermineNextMove((int)noship);
                ts.SEnergy = s(ts.Ship).MEnergy;
                ts.SMissile = s(ts.Ship).MMissile;
                SetUser(ts, "S" + Str(noship) + Str(Int(10 * rnd)));
            }
        }
    }

    // add a player to the current action file. Returns true when a new record was
    // created. In both cases channel 3 is left locked for the caller to update/put.
    private bool AddPlayerToAction()
    {
        bool newAction;
        if (ActionGet(name(pr.Planet)))
        {
            newAction = false;
        }
        else
        {
            newAction = true;
            Lock(3);
            act.PlanetName = name(pr.Planet);
            for (int i = 1; i <= GameData.MaxShips; i++) act.T[i] = new Target();
            noship = 0;
        }
        int slot = NextShip();
        if (slot == 200) throw new InvalidOperationException("action record capacity exceeded");
        if (slot > noship) noship = slot;
        pr.ShipNum = slot;
        var me = t[slot];
        SetUser(me, pr.Username);
        me.SEnergy = pr.Energy;
        me.SMissile = pr.Equip[13];
        me.SIntent = 0;
        me.SPos = pr.RPos;
        me.Player = 2;
        me.Others1 = 0;
        me.Others2 = 0;
        me.Ship = pr.ShipType;
        me.Special = 0;
        // cargo carried: cargo(1) is # of item, cargo(2) is amount
        me.Cargo1 = 0;
        me.Cargo2 = 0;
        for (int a1 = 1; a1 <= GameData.NtCargo; a1++)
        {
            if (pr.Cargo[a1] > me.Cargo2)
            {
                me.Cargo1 = a1;
                me.Cargo2 = pr.Cargo[a1];
            }
        }
        // far away thargs appear when someone jumps into a WZ.
        double b = (pt.Zone == 1 && noship < 140 && !SafeJump) ? Int((pr.Thargoid * rnd + 3) * thargScale) : 0;
        double where = Int(50 + 50 * rnd);
        for (int a1 = 1; a1 <= b; a1++)
        {
            if (noship < 150)
            {
                noship++;
                var ts = t[(int)noship];
                ts.Ship = 9;
                ts.SPos = Int(5 * rnd + where);
                DetermineNextMove((int)noship);
                ts.SEnergy = s(9).MEnergy;
                ts.SMissile = s(9).MMissile;
                SetUser(ts, "TH" + Str(noship));
            }
        }
        return newAction;
    }

    private void DeletePlayerFromAction()
    {
        if (oldplanet < 1 || !ActionGet(name(oldplanet)))
        {
            ActionFree();
            return;      // action record has disappeared
        }
        bool keep = false;    // set keep if someone else there
        for (int i = 1; i <= GameData.MaxShips; i++)
        {
            if (t[i].Player != 0 && !Basic.StrEq(t[i].Username, pr.Username)) keep = true;
            if (Basic.StrEq(t[i].Username, pr.Username) && (t[i].Player == 1 || t[i].Player == 2))
            {
                t[i].Ship = -1;
                t[i].SIntent = -1;
                SetUser(t[i], "GONE");
                t[i].Player = 0;
            }
        }
        if (keep) ActionUpdate();          // save action record (other player present)
        else ActionDelete();               // trash action record
        ActionFree();
    }

    // -------------------- Police Trap (4000) -----------------------------
    private void PoliceTrap()
    {
        if (pt.Law > 6 && rnd > .8 && pr.Moves > 10) Commandos();
        if (pr.Legal == 4 && rnd < .95) return;
        if (pr.Legal == 5 && rnd < .85) return;
        int a = (int)Int(10 * rnd + 8);
        for (int i = (int)noship + 1; i <= noship + a && i <= GameData.MaxShips; i++)
        {
            t[i].Ship = 1;
            t[i].SEnergy = s(1).MEnergy;
            t[i].SMissile = s(1).MMissile;
            t[i].SPos = Int(rnd * 5 + 2);
            t[i].SIntent = 0;
            SetUser(t[i], "GP" + Str(i));
        }
        noship = Math.Min(noship + a, GameData.MaxShips);
    }

    // ---------------- Galactic Commando ships (4030) --------------------
    private void Commandos()
    {
        double b = Int(20 * rnd + 5);
        int a = rnd > .3 ? 1 : (rnd > .5 ? 2 : 3);
        for (int i = 1; i <= a && noship < GameData.MaxShips; i++)
        {
            noship++;
            var ts = t[(int)noship];
            ts.Ship = 18;
            ts.SEnergy = s(18).MEnergy;
            ts.SMissile = s(18).MMissile;
            ts.SPos = b + Int(5 * rnd - 2);
            ts.SIntent = 0;
            SetUser(ts, "GC" + Str(noship));
        }
    }

    // ---------------------- war zone (4500) ------------------------------
    private void WarZone()
    {
        double fighters = Int((Int(pr.Moves / 8 * rnd + 4) + Int(5 * rnd)) * encScale);
        double fightpos = Int(5 * rnd + 5);
        if (fighters > 40) fighters = 40;
        for (int i = 1; i <= fighters && noship < GameData.MaxShips; i++)
        {
            noship++;
            var ts = t[(int)noship];
            ts.SPos = Int(3 * rnd - 1) + fightpos;
            DetermineNextMove((int)noship);
            ts.Ship = rnd > .5 ? 4 : 7;
            ts.SEnergy = s(ts.Ship).MEnergy;
            ts.SMissile = s(ts.Ship).MMissile;
            SetUser(ts, "S" + Str(noship) + Str(Int(10 * rnd)));
        }
    }

    // -------------------- Galactic Fleet ----------------------
    private void GalacticFleet()
    {
        if (pt.Zone == 4 || (pt.Zone == 2 && rnd > .2)) return;
        if (rnd > .3) return;
        double fleetsize = Int(pr.Moves / 10 * rnd + 1);
        double fleetpos = Int(10 * rnd + 5);
        if (fleetsize > 30) fleetsize = 30;
        for (int i = 11; i <= 10 + fleetsize && noship < GameData.MaxShips; i++)
        {
            noship++;
            var ts = t[(int)noship];
            ts.Ship = i < 14 ? i : (int)Int(3 * rnd + 11);
            ts.SPos = Int(3 * rnd - 1) + fleetpos;
            DetermineNextMove((int)noship);
            ts.SEnergy = s(ts.Ship).MEnergy;
            ts.SMissile = s(ts.Ship).MMissile;
            SetUser(ts, "GF" + Str(noship));
        }
    }

    // ==================================================================
    //                      land on planet (2400)
    // ==================================================================
    private void Land()
    {
        jumpFlag = 0;
        if (pr.OnGround == 1)
        {
            Disp.Error("You're already on the planetary surface.");
            return;
        }
        if (ActionGet(name(pr.Planet)))
        {
            t[pr.ShipNum].Player = 1;
            ActionUpdate();
        }
        ActionFree();
        if (gOption[4] == "ON")
        {
            Disp.TextLine("===== Landing Computer activated =====");
            Disp.LandingComputer("ON ");
        }
        // 50% chance of you having the initiative if landing in manual.
        if (gOption[4] == "OFF" && rnd > .5) UpdateShips();

        // main landing loop - iterate until ground is reached
        while (pr.RPos > 0 && pr.OnGround == 0 && jumpFlag == 0)
        {
            if (gOption[4] == "OFF")
            {
                Disp.TextLine("MANUAL landing mode active.");
                Disp.LandingComputer("OFF");
                ManualMode();
                continue;
            }
            UpdateShips();                          // update surrounding ships
            if (PlayerGet(pr.Username))             // check for comlink messages
            {
                PlayerFree();
                if (HasMessage(op)) PrintMessages();
            }
            PlayerFree();
            ShowStatus();
            // switch off landing comp if near something of significance
            if (nearImportant == 1) SwitchToManual();
            bool have = ActionGet(name(pr.Planet));
            pr.RPos -= pr.Speed;
            if (pr.RPos < 0) pr.RPos = 0;
            if (have) ActionUpdate();
            ActionFree();
        }
        // check if player aborted landing sequence by doing a combat jump
        if (jumpFlag == 1) return;
        // make sure player is on ground
        if (ActionGet(name(pr.Planet)))
        {
            t[pr.ShipNum].SPos = 0;
            ActionUpdate();
        }
        ActionFree();
        Disp.EraseTrade();
        Disp.HideScanner();
        scannerOn = false;
        Disp.TradeLine("===== Landing completed successfully =====");
        if (pr.Cargo[2] + pr.Cargo[7] != 0 && rnd > .7 && pr.Legal == 1) pr.Legal = 2;
        // update trading computer, if installed
        if (pr.Equip[23] == 1)
        {
            int n = tracomp[pr.Planet, GameData.NtCargo + 3];
            for (int i = 1; i <= GameData.NtCargo; i++)
            {
                tracomp[pr.Planet, i] = (int)(tracomp[pr.Planet, i] * n + c[i].PPrice);
                if (n != 0) tracomp[pr.Planet, i] = (int)Int(tracomp[pr.Planet, i] / (double)(n + 1));
            }
            tracomp[pr.Planet, GameData.NtCargo + 3] = n + 1;
            StoreTradeComputer(pr.Planet);
        }
        pr.TimeOwned++;
        double a = (pr.MaxFuel - pr.Fuel) * fuelprice + 10;
        melt = 0;
        ecmStatus = 0;
        string port = (int)Int((pt.Tech + pt.Population) / 2.0) switch
        {
            1 or 2 => "You land in a blackened, muddy clearing with wooden huts surrounding it.",
            3 or 4 => "You land at a small pre-fab spaceport with minimal facilities.",
            5 or 6 => "You arrive at a modest, but well-maintained spaceport.",
            7 or 8 => "You land at an extensive, up-to-date spacecenter.",
            _ => "You land in a gleaming modern spaceport/trading center on " + pt.Name + "."
        };
        Disp.TradeLine(port);
        if (pt.Tech < 3 && pr.Energy < pr.MaxEnergy && rnd > .4)
        {
            Disp.TradeLine("The energy recharging unit is out of service - Energy not recharged.");
        }
        else if (pr.Energy < pr.MaxEnergy)
        {
            Disp.TradeLine("You recharge your energy unit to maximum capacity.");
            pr.Energy = pr.MaxEnergy;
        }
        if (gOption[5] == "ON" && a <= pr.Credits)
        {
            pr.Fuel = pr.MaxFuel;
            pr.Credits -= a;
            Disp.TradeLine("Refueling performed. Cost: " + Str(a) + " Credits.");
        }
        if (gOption[6] == "ON")
        {
            a = (pr.MaxMissile - pr.Equip[13]) * 50 + 10;
            if (a > pr.Credits || a == 10)
            {
                Disp.TradeLine("No missiles purchased.");
            }
            else
            {
                pr.Credits -= a;
                Disp.TradeLine(Str((a - 10) / 50) + " Missiles purchased. Cost:" + Str(a) + " credits.");
                pr.Equip[13] = pr.MaxMissile;
            }
        }
        pr.OnGround = 1;
        Disp.Condition("GRE");
        ShowStatus();
        _log($"{pr.Username} landed on {pt.Name}");
    }

    // 2450: Switch off landing computer - something interesting nearby
    private void SwitchToManual()
    {
        Disp.TextLine("===== Ship detected nearby - Switching to manual =====");
        Disp.Condition("YEL");
        Disp.LandingComputer("OFF");
        ManualMode();
        ecmStatus = 0;
        pr.Direction = 1;
        if (jumpFlag == 1) return;          // combat jump
        if (pr.RPos != 0)
        {
            Disp.LandingComputer("ON ");
            Disp.Condition("GRE");
            Disp.TextLine("===== No ships in immediate vicinity - Reactivating landing computer =====");
        }
        else
        {
            Disp.TextLine("===== Surface reached - activating landing computer =====");
        }
    }

    // ==================================================================
    //              describe ships in vicinity (3000)
    // ==================================================================
    private void DescribeVicinity()
    {
        if (newSmg)
        {
            DamageReportLine();
            Disp.LandingComputer(" ");
            Disp.More();
            Disp.EraseScanner();
            Disp.ShowScanner();
            Disp.UnpastePlanet();
            scannerOn = true;
        }
        Disp.BeginUpdate();
        nearest = 50;
        ShowStatus();
        string pad = new string(' ', 38);
        Disp.EraseScanner();
        for (int i = 1; i <= noship; i++)
        {
            var ts = t[i];
            if (ts.Ship == -1 || ts.Player == 2) continue;
            double d = Math.Abs(ts.SPos - pr.RPos);
            int e = Basic.Sgn((pr.RPos - ts.SPos) * pr.Direction);
            string b = Str(i) + ": " + ShipName(ts.Ship) + " (" + User4(ts) + ") ";
            string cc = e == -1 ? "-" : e == 1 ? "+" : " ";
            if (d < nearest) nearest = d;
            if (debug == 0 && Basic.StrEq(ts.Username, pr.Username)) continue;
            if (d < pr.ScanRange)
            {
                b = b + Basic.Left(pad, 40 - b.Length) + cc + Str(d * 2000) + " km";
                if (ts.SIntent == 3 || ts.SIntent == 2 || ts.SIntent == 8 || ts.SIntent == 6) b += "  *";
                if (ts.SIntent == 9 || ts.SIntent < -1) b += "  Ab";
                if (ts.Special == 1 && rnd < 1 - 1 / (d + 1)) continue;
                Disp.ScannerLine(b);
            }
        }
        if (nearest >= pr.ScanRange)
            Disp.ScannerLine("Ship(s) further than " + Str((pr.ScanRange - 1) * 2000) + " km detected.");
        Disp.EndUpdate();
        newSmg = false;
    }

    // -------------------- damage report -----------------------
    private void DamageReportLine()
    {
        double a = pr.MaxEnergy > 0 ? pr.Energy / pr.MaxEnergy : 0;
        string dmg = "ENERGY FAILING";
        if (a > .2) dmg = "ENERGY LOW.";
        if (a > .4) dmg = "Major energy loss.";
        if (a > .7) dmg = "Minor energy loss.";
        if (a == 1) dmg = "Ship undamaged.";
        Disp.DamageReport(dmg);
    }

    // ==================================================================
    //           Determine Other Ships Next Move (3100)
    // ==================================================================
    private void DetermineNextMove(int shipno)
    {
        var ts = t[shipno];
        if (ts.SIntent == 9 || ts.SIntent < -1 || ts.Player != 0) return;
        if (ts.Ship == 1 || ts.Ship == 18)
        {
            if (pr.Lsj == 0 || rnd > .9) PoliceAction(ts);
        }
        if (ts.Ship > 10 && ts.Ship < 14) FleetAction(ts);
        if (ts.Ship == 4 || ts.Ship == 7 || ts.Ship == 8 || ts.Ship == 17 || ts.Ship == 19 || ts.Ship == 16) PirateAction(ts);
        // (the original assigned t(shipno)::others(1)=shipnum here, but 'shipnum' was an
        //  undeclared zero variable, so the statement had no effect)
        if (ts.Ship == 9 || ts.Ship == 21) ts.SIntent = 2;
        if (ts.Ship == 2 || ts.Ship == 3 || ts.Ship == 6) TraderAction(ts);
        if (ts.Ship == 5 || ts.Ship == 15) ScoutAction(ts);
        if (ts.Ship == 10) ts.SIntent = 0;
        if (ts.SIntent == 3 || ts.SIntent == 2)
        {
            if (ts.SIntent == 2 && ts.SEnergy < s(ts.Ship).MEnergy / 3 && rnd > .6 && ts.Ship != 1 && ts.Ship != 9)
                ts.SIntent = 6;        // wimp out
            if (pr.Moves >= 5)
            {
                // missile actions
                if (pr.Legal == 5 && ts.Ship == 1 && rnd > .8) { ts.SIntent = 8; return; }
                if ((ts.Ship == 2 || ts.Ship == 8) && rnd > .8) { ts.SIntent = 8; return; }
                if (ts.Ship == 9 && pr.Moves > 20 && rnd > .85) { ts.SIntent = 8; return; }
                if ((ts.Ship == 4 || ts.Ship == 7) && rnd > .9) { ts.SIntent = 8; return; }
                if (ts.Ship == 3 && rnd > .5) ts.SIntent = 8;
            }
        }
    }

    private void PoliceAction(Target ts)
    {
        if ((ts.SIntent == 12 || ts.SIntent == 7) && pr.Legal == 2) return;
        if (ts.SIntent == 15 || ts.SIntent == 7) return;
        if (pr.Legal <= 2) ts.SIntent = pr.Legal - 1;
        else ts.SIntent = 2;
    }

    // The attack probabilities below are the original ones scaled by pirate_aggression.
    private void PirateAction(Target ts)
    {
        if (ts.SIntent == 0 && rnd > GameConfig.Scaled(.4, aggrScale)) ts.SIntent = 3;
        else if (rnd > GameConfig.Scaled(.4, aggrScale)) ts.SIntent = 2;
        if (ts.SIntent == 0) ts.SIntent = rnd > .5 ? 6 : 4;
    }

    private void TraderAction(Target ts)
    {
        // if ship is not a transport then there is chance it will sit and attack
        if (ts.SIntent == 0 && ts.Ship != 3 && rnd > GameConfig.Scaled(.3, aggrScale)) ts.SIntent = 3;
        if (ts.SIntent == 0 && rnd > .5) ts.SIntent = 4;
        if (ts.SIntent == 0 && rnd > .5) ts.SIntent = 5;
    }

    private void ScoutAction(Target ts)
    {
        if (ts.SIntent == 0) ts.SIntent = rnd > GameConfig.Scaled(.4, aggrScale) ? 2 : 5;
    }

    private void FleetAction(Target ts)
    {
        if (ts.SIntent == 0) ts.SIntent = rnd > .5 ? 4 : 5;
        if (pr.Legal == 5) ts.SIntent = 2;
    }

    // ==================================================================
    //                       Manual Mode (3200)
    // ==================================================================
    private void ManualMode()
    {
        while (true)
        {
            pr.Dodge = 0;
            DescribeVicinity();
            if (PlayerGet(pr.Username))
            {
                PlayerFree();
                if (HasMessage(op)) PrintMessages();
            }
            PlayerFree();
            if (numevents > 0) ProcessEvents();          // process events
            menumode = "manual";

            string[] cmds;
            while (true)
            {
                // 3215
                string a;
                do { a = Disp.Input("ACTION> "); } while (a.Length > 19);
                cmds = a.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (cmds.Length == 0) cmds = new[] { "" };
                actionMove = 0; actionFree = 0; actionCombat = 0;
                foreach (var cmd in cmds)
                    foreach (var (c0, cost) in GameData.ActionCost)
                        if (cmd == c0)
                            switch (cost)
                            {
                                case 'm': actionMove++; break;
                                case 'f': actionFree++; break;
                                case 'c': actionCombat++; break;
                            }
                if (actionMove + actionFree + actionCombat == 0)
                {
                    Disp.Error("Invalid command sequence. Enter '?' for help.");
                    continue;
                }
                // check that requested moves are legal
                bool oops = pr.Equip[22] == 1
                    ? actionCombat > 2 || actionMove > 1
                    : actionCombat + actionMove > 1;
                if (oops)
                {
                    Disp.TextLine("You aren't allowed that combination of moves in a turn.");
                    continue;
                }
                break;
            }

            // main move processing loop
            foreach (var cmd in cmds)
            {
                jumpFlag = 0;
                switch (cmd)
                {
                    case "j":
                    {
                        Disp.TextLine("WARNING:  Re-activation of the Ionization reactor is unpredictable.");
                        string a = Disp.Input("PROCEED> (Y/N)");
                        if (a.Equals("n", StringComparison.OrdinalIgnoreCase))
                        {
                            actionMove--;
                        }
                        else
                        {
                            Disp.TextLine("IONIZATION CONTROL RODS REMOVED - ION GENERATION RESUMING.");
                            UpdateShips();
                            double rel = s(pr.ShipType).Reliability;
                            if (rnd > .4 + .4 * rel / 100)
                            {
                                Disp.TextLine("REACTOR STABILITY ALERT: CAN'T ACHIEVE ION EQUILBRIUM.");
                                if (rnd > .3 + .4 * rel / 100)
                                {
                                    Disp.TextLine("SCRAMING! REACTOR STABILIZED - JUMP ABORTED.");
                                }
                                else
                                {
                                    Disp.TextLine("SCRAM FAILURE!  IONIZATION CHAMBER OVERLOAD!");
                                    Disp.TextLine("BBOOOOMMMMMMM!!!!!  You've been VAPORIZED.");
                                    SleepSeconds(1);
                                    throw new GameOverException();
                                }
                            }
                            else
                            {
                                Disp.TextLine("RE-IONIZATION ACHEIVED");
                                jumpFlag = 1;
                            }
                        }
                        break;
                    }
                    case "?":
                    case "help":
                        Help();
                        break;
                    case "re":
                        DescribeVicinity();
                        break;
                    case "ah":
                        AheadSlow();
                        break;
                    case "ab":
                        EscapeCapsule();
                        if (pr.OnGround == 1) return;
                        break;
                    case "a":
                    case "+":
                        AheadFull();
                        break;
                    case "c":
                        Status();
                        break;
                    case "t":
                    case "st":
                    case "-":
                        pr.Direction *= -1;
                        Disp.TextLine("You fire your maneouver rockets and swing through a tight semicircle.");
                        break;
                    case "o":
                        Options();
                        break;
                    case "m":
                        FireMissiles();
                        break;
                    case "r":
                    case "f":
                        LaserFire(cmd);
                        break;
                    case "b":
                        Broadcast();
                        break;
                    case "d":
                        pr.Dodge = 1;
                        break;
                    case "e":
                        EnergyBomb();
                        break;
                    case "s":
                        Send();
                        break;
                    case "bo":
                        Board();
                        break;
                    case "fl":
                        Disp.TextLine("Cargo hold flushed - All cargo except gold discarded.");
                        for (int k = 1; k <= 9; k++) pr.Cargo[k] = 0;
                        pr.TotCargo = pr.Cargo[10];
                        break;
                    case "sa":
                        SandBlaster();
                        break;
                    case "cl":
                        if (pr.Equip[21] == 0)
                        {
                            Disp.Error("Your ship is not fitted with a cloak.");
                            actionCombat--;
                        }
                        else
                        {
                            pr.Cloak = pr.Cloak == 1 ? 0 : 1;
                            ShowStatus();
                        }
                        break;
                    case "ls":
                        if (pr.Equip[20] == 0)
                        {
                            Disp.Error("Your ship is not fitted with a LSJ.");
                            actionCombat--;
                        }
                        else
                        {
                            pr.Lsj = pr.Lsj == 1 ? 0 : 1;
                            ShowStatus();
                        }
                        break;
                    case "ec":
                        if (pr.Equip[19] == 0)
                        {
                            Disp.Error("Your ship is not fitted with ECM.");
                            actionCombat--;
                        }
                        else
                        {
                            ecmStatus = ecmStatus == 1 ? 0 : 1;
                            ShowStatus();
                        }
                        break;
                    default:
                        Disp.Error("Invalid command - Enter '?' for help");
                        break;
                }
                if (jumpFlag == 1) return;
            }
            if (actionMove + actionCombat == 0) continue;
            UpdateShips();
            if (pr.RPos < 0) pr.RPos = 0;
            if (gOption[4] == "OFF" && pr.RPos != 0) continue;
            if (nearImportant == 0 || pr.RPos == 0) return;
        }
    }

    // 3231: ahead full
    private void AheadFull()
    {
        pr.RPos -= pr.Speed * pr.Direction;
        string cls = pr.Speed switch
        {
            .75 => "C",
            1 => "B",
            1.25 => "A",
            1.5 => "A ultra",
            _ => ""
        };
        Disp.TextLine("Your Delison class " + cls + " drive puts out maximum power.");
    }

    // 3240: ahead slow
    private void AheadSlow()
    {
        while (true)
        {
            double a = Val(Disp.Input("Enter distance to advance> "));
            if (a == 0) return;
            if (a / 2000 > pr.Speed)
            {
                Disp.Error("Your drive can't go fast enough.");
                continue;
            }
            if (a < 0) continue;
            a = Int(a / 500) / 4;
            pr.RPos -= a * pr.Direction;
            Disp.TextLine("You advance " + Str(a * 2000) + " km.");
            if (pr.RPos < 0) pr.RPos = 0;
            return;
        }
    }

    // ==================================================================
    //          Update Ships and Calculate Nearest (3300)
    // ==================================================================
    private void UpdateShips()
    {
        CheckMissileHit();                 // check for missile hit
        nearest = 50;
        nearImportant = 0;
        double d = 50;
        if (!ActionGet(name(pr.Planet)))
        {
            ActionFree();
            return;
        }
        pr.Energy = t[pr.ShipNum].SEnergy;
        if (pr.Cloak == 1 && pr.Energy > _cfg.CloakCost)
        {
            pr.Energy -= _cfg.CloakCost;
        }
        else if (pr.Cloak == 1)
        {
            Disp.TextLine("Insufficient energy for Cloaking device - Deactivating.");
            pr.Cloak = 0;
        }
        if (pr.Lsj == 1 && pr.Energy > _cfg.LsjCost)
        {
            pr.Energy -= _cfg.LsjCost;
        }
        else if (pr.Lsj == 1)
        {
            Disp.TextLine("Insufficient energy for LSJ - Deactivating.");
            pr.Lsj = 0;
        }
        t[pr.ShipNum].Special = pr.Cloak;
        if (ecmStatus == 1 && pr.Energy > _cfg.EcmCost)
        {
            pr.Energy -= _cfg.EcmCost;
        }
        else if (ecmStatus == 1)
        {
            Disp.TextLine("Insufficient energy for ECM - switching to standby mode.");
            ecmStatus = 0;
        }
        for (int i = 1; i <= noship; i++)
        {
            var ts = t[i];
            if (ts.Ship == -1 || i == pr.ShipNum) continue;
            if (ts.SPos > 0 || ts.Player != 0) d = Math.Abs(ts.SPos - pr.RPos);
            if (d < nearest) nearest = d;
            if (d <= pr.ScanRange)
            {
                if (ts.Ship == 1 && (gOption[2] == "OFF" || pr.Legal != 1)) nearImportant = 1;
                if (ts.Ship == 10 && gOption[3] == "OFF") nearImportant = 1;
                if (ts.Ship != 1 && ts.Ship != 10 && ts.Ship != -1 && ts.Player != 2) nearImportant = 1;
            }
            if (ts.Player == 0)
            {
                // don't determine action for human players
                if (ts.Others2 == pr.ShipNum && ts.Ship != 14 && rnd > .7)
                    (ts.Others1, ts.Others2) = (ts.Others2, ts.Others1);
                bool me = false;
                if (ts.Others1 == pr.ShipNum || ts.Others1 == 0)
                {
                    // if ship is responding to player or free - can change sintent
                    DetermineNextMove(i);
                    me = true;
                }
                if (me)
                {
                    if (ts.SIntent == 6 && ts.SPos > 0) RunAway(i);
                    if (ts.SIntent == 7) PoliceBoarding(i);
                    if (ts.SIntent == 4 && ts.SPos > 0)
                    {
                        ts.SPos -= s(ts.Ship).MDrive;
                        if (ts.SPos < 0) ts.SPos = 0;
                    }
                    if (ts.SIntent == 5) ts.SPos += s(ts.Ship).MDrive;
                    if (ts.SIntent == 15) ts.SIntent = 7;
                    if ((ts.SIntent == 1 || ts.SIntent == 12) && d < 3) PoliceWarning(i);
                    if (ts.SIntent == 3 && d < 3) AttackPlayer(i, d);
                    if (ts.SIntent == 2) MoveAttackPlayer(i, d);
                    if (ts.SIntent == 8 && d < 3 && ts.SMissile > 0) EnemyMissileFire(i, d);
                }
                if (!me && ts.Others1 == -1)
                {
                    ts.Others1 = ts.Others2;
                    if (ts.Others2 == -1) ts.Others1 = 0;
                }
                // responsible for moving missiles that you fired at non-players
                // others(1) is target, others(2) is sender
                // sintent=11 for just fired, 10 for missile tracking active
                int tgt = (int)Math.Clamp(ts.Others1, 0, GameData.MaxShips);
                if (t[tgt].Player == 0)
                {
                    if (ts.SIntent == 10 && ts.Others2 == pr.ShipNum) UpdateMissile(i);
                    if (ts.SIntent == 11 && ts.Others2 == pr.ShipNum) ts.SIntent = 10;
                }
                // also responsible for moving missiles targeted at oneself
                if (ts.Others1 == pr.ShipNum)
                {
                    if (ts.SIntent == 10) UpdateMissile(i);
                    if (ts.SIntent == 11) ts.SIntent = 10;
                }
            }
        }
        t[pr.ShipNum].SEnergy = pr.Energy;
        t[pr.ShipNum].SPos = pr.RPos;
        ActionUpdate();
        ActionFree();
    }

    // move_attack_player: attack routine
    private void MoveAttackPlayer(int i, double d)
    {
        var ts = t[i];
        if (t[pr.ShipNum].Special == 1)         // player has cloak up
        {
            if (rnd < 1 - 1 / (1 + d))           // if detect fails, move randomly
            {
                ts.SPos += Int(3 * rnd - 1) * s(ts.Ship).MDrive;
                if (ts.SPos < 0) ts.SPos = 0;
                return;
            }
        }
        if (d < s(ts.Ship).MDrive) ts.SPos = pr.RPos;
        else if (ts.SPos > pr.RPos) ts.SPos -= s(ts.Ship).MDrive;
        else if (ts.SPos < pr.RPos) ts.SPos += s(ts.Ship).MDrive;
        if (ts.Ship == 14 || ts.Ship == -1) return;
        if (Math.Abs(ts.SPos - pr.RPos) >= 3) return;

        if (ts.Ship == 20)
        {
            // starbase attack - launch defenders
            if (ts.SMissile > 100)
            {
                for (int a1 = 1; a1 <= 15; a1++)
                {
                    Disp.TextLine("Commando launched from Starbase  (" + User4(ts) + ")    Range: " + Str(d * 2000) + " km");
                    int l1 = NextShip();
                    if (l1 > noship) noship++;
                    var nt = t[l1];
                    nt.Ship = 18;
                    nt.SPos = ts.SPos;
                    nt.SEnergy = s(nt.Ship).MEnergy;
                    nt.SMissile = s(nt.Ship).MMissile;
                    nt.SIntent = 2;
                    nt.Others1 = pr.ShipNum;
                    nt.Others2 = 0;
                    nt.Player = 0;
                    SetUser(nt, Basic.Left(User4(ts), 2) + "C" + Str(a1));
                }
                ts.SMissile -= 15;
            }
            else if (ts.SMissile > 0)
            {
                for (int k = 1; k <= 10; k++) EnemyMissileFire(i, d);
            }
        }
        if (ts.Ship != 17 && ts.Ship != 16)
        {
            if (ts.Ship == 21 && rnd > .4 && ts.SMissile > 0)
            {
                Disp.TextLine("Thargoid launched from Mothership  (" + User4(ts) + ")    Range: " + Str(d * 2000) + " km");
                int l1 = NextShip();
                if (l1 > noship) noship++;
                ts.SMissile -= 1;                 // 1 less thargoid
                var nt = t[l1];
                nt.Ship = 9;
                nt.SPos = ts.SPos;
                nt.SEnergy = s(nt.Ship).MEnergy;
                nt.SMissile = s(nt.Ship).MMissile;
                nt.SIntent = 2;
                nt.Others1 = pr.ShipNum;
                nt.Others2 = i;
                nt.Player = 0;
                SetUser(nt, Basic.Left(User4(ts), 3) + "T");
            }
            else if (ts.Ship == 15 && ts.SEnergy < 150 && rnd > .7)
            {
                LaunchEbomb(i);
            }
            else
            {
                AttackPlayer(i, d);
            }
        }
        else
        {
            // death star or battle platform attack
            if (rnd > .6 && ts.SMissile > 0)
            {
                // launch a Krait or Adder attack
                Disp.TextLine("Fighter launched from " + ShipName(ts.Ship) + " (" + User4(ts) + ")    Range: " + Str(d * 2000) + " km");
                int l1 = NextShip();
                if (l1 > noship) noship++;
                ts.SMissile -= 1;                 // 1 less ship to launch
                var nt = t[l1];
                nt.Ship = rnd > .5 ? 7 : 4;
                nt.SPos = ts.SPos;
                nt.SEnergy = s(nt.Ship).MEnergy;
                nt.SMissile = s(nt.Ship).MMissile;
                nt.SIntent = 2;
                nt.Others1 = pr.ShipNum;
                nt.Others2 = i;
                nt.Player = 0;
                SetUser(nt, Basic.Left(User4(ts), 3) + "F");
            }
            else if (ts.Ship == 16)
            {
                if (rnd > .4) AttackPlayer(i, d);
                else if (ts.SMissile > 0)
                    for (int k = 1; k <= 3; k++) EnemyMissileFire(i, d);
            }
            else
            {
                if (ts.SMissile > 0)
                    for (int k = 1; k <= 3; k++) EnemyMissileFire(i, d);
                else if (rnd > .8)
                    LaunchEbomb(i);
            }
        }
    }

    // launch_ebomb: an NPC sets off an energy bomb
    private void LaunchEbomb(int bomber)
    {
        for (int ii = 1; ii <= noship; ii++)
        {
            var ts = t[ii];
            if (ts.Ship == -1 || ts.Ship == 20 || ts.Ship == 17) continue;
            if (ii == bomber) continue;
            if (Math.Abs(ts.SPos - t[bomber].SPos) < 4)
            {
                if (ts.Player == 0)
                {
                    Disp.TextLine(ShipName(ts.Ship) + " VAPORIZED.");
                    ts.Ship = -1;
                    ts.SEnergy = -1;
                    ts.SIntent = -1;
                }
                else if (ts.Player == 1)
                {
                    SendMessage(Basic.TrimEnd(ts.Username), Basic.TrimEnd(t[bomber].Username), "%%eb");
                }
            }
        }
    }

    // ---------------------- attack_player ----------------------------
    private void AttackPlayer(int i, double d)
    {
        var ts = t[i];
        Disp.Condition("RED");
        Disp.TextLine("LASER ATTACK!  Ship: " + ShipName(ts.Ship) + " (" + User4(ts) + ")    Range: " + Str(d * 2000) + " Km");
        double slaser = s(ts.Ship).SLaser;
        double hit = ((3 - d) + slaser) / 2 + ((3 - d) + slaser) * rnd / 2;
        damage = 0;
        hit -= pr.Dodge;
        if (hit > 2.4) damage = Int(10 * slaser * rnd + slaser * 3);
        ApplyLaserDamage();
    }

    // 3369: apply laser damage to the player (also used for laser events from other players)
    private void ApplyLaserDamage()
    {
        for (int ii = 1; ii <= noship; ii++)
            if (t[ii].SPos == pr.RPos && t[ii].Ship == 22) damage *= .66;
        string a = "";
        if (damage == 0) a = "The laser beam skims past your ship, missing by a narrow margin";
        else if (damage < 10) a = "You feel your ship shudder as it takes relatively minor damage.";
        if (damage < 20 && damage > 9) a = "MAJOR LASER BURN! Your ship shakes wildly prior to stabilizing.";
        if (damage > 19) a = "DIRECT HIT! You black out momentarily as your ship spins madly.";
        Disp.TextLine(a);
        if (damage > 25 && rnd > .9)
        {
            EquipmentDestroyed();
            pr.Energy -= Int(0.7 * damage);
        }
        else
        {
            pr.Energy -= damage;
        }
        ShowStatus();
        DamageReportLine();
        if (pr.Energy < 0) throw new GameOverException();
    }

    // -------------------- Police Boarding (3380) --------------------
    private void PoliceBoarding(int i)
    {
        var ts = t[i];
        ts.SIntent = 0;
        ts.SPos = pr.RPos;
        Disp.TextLine("The Viper docks and two galpol toughs board your ship.");
        if (pr.Cargo[2] != 0)
        {
            Disp.TextLine("They confiscate all your slaves and lecture you on the evils of ");
            Disp.TextLine("selling sentient beings.");
        }
        if (pr.Cargo[7] != 0)
        {
            Disp.TextLine("An electronic 'sniffer' tracks down your cargo of narcotics which the two");
            Disp.TextLine("galpol agents proceed to destroy.");
        }
        if (pr.Cargo[2] == 0 && pr.Cargo[7] == 0)
        {
            Disp.TextLine("Well, we haven't caught you red handed but we know of your illicit dealing.");
            Disp.TextLine("You'll be fined accordingly.");
        }
        double a = 0;
        if (pr.Debt > 0 && pr.Due < pr.Moves)
        {
            Disp.TextLine("You are fined " + Str(pr.Debt * 2) + " for an overdue loan.");
            a = pr.Debt * 2;
            pr.Debt = 0;
        }
        a += Int(pr.Cargo[2] * 80 + pr.Cargo[7] * 190 * (rnd + 0.5));
        if (a != 0) Disp.TextLine("You are fined - " + Str(a) + " credits.");
        else Disp.TextLine("No fine this time.  Next time we won't be so nice to you, SCUM.");
        pr.TotCargo -= pr.Cargo[2] + pr.Cargo[7];
        pr.Cargo[2] = 0;
        pr.Cargo[7] = 0;
        pr.Credits -= a;
        if (pr.Legal == 2) pr.Legal = 1;
        ShowStatus();
    }

    // --------------------- police warning (3390) -----------------------
    private void PoliceWarning(int i)
    {
        var ts = t[i];
        string m = "Surrender your cargo immediately and consider yourself under arrest." +
                   "@Please accept or refuse boarding.  Reply IMMEDIATELY or risk attack";
        SendMessage(pr.Username, Basic.TrimEnd(ts.Username), m);
        if (ts.SIntent == 12)
        {
            if (rnd > .5)
            {
                ts.SIntent = 2;
                if (rnd > .8) pr.Legal = 3;
            }
        }
        if (ts.SIntent == 1) ts.SIntent = 12;
    }

    // ------------------------- run away (3420) ---------------------------
    private void RunAway(int i)
    {
        var ts = t[i];
        if (ts.SPos > pr.RPos) ts.SPos += 1;
        else ts.SPos -= 1;
        if (Math.Abs(ts.SPos - pr.RPos) < 3) AttackPlayer(i, Math.Abs(ts.SPos - pr.RPos));
    }

    // ---------------------- enemy missile fire (3440) ---------------------
    private void EnemyMissileFire(int i, double d)
    {
        var ts = t[i];
        if (ts.SMissile > 0) ts.SMissile -= 1;
        Disp.TextLine("INCOMING MISSILE detected from " + ShipName(ts.Ship) + " (" + User4(ts) + ")  Range: " + Str(d * 2000) + "km");
        Disp.Condition("RED");
        // firer of missile now goes back to regular attack
        if (ts.Player == 0) ts.SIntent = 2;
        int l1 = NextShip();
        if (l1 > noship) noship++;
        var m = t[l1];
        m.Ship = 14;
        m.SPos = ts.SPos;
        m.SEnergy = s(14).MEnergy;
        m.SIntent = 11;
        m.Others1 = pr.ShipNum;
        m.Others2 = i;
        m.Player = 0;
        SetUser(m, Basic.Left(User4(ts), 3) + "M");
        m.Special = 0;
    }

    // ------------------- Update Missiles (3480) --------------------------
    private void UpdateMissile(int i)
    {
        var ts = t[i];
        if (ecmStatus == 1 && rnd > .4)
        {
            Disp.TextLine("ECM frequency lock on achieved - Missile DESTROYED.");
            ts.Ship = -1;
            ts.SIntent = -1;
        }
        int tg = (int)Math.Clamp(ts.Others1, 0, GameData.MaxShips);
        if (Math.Abs(ts.SPos - t[tg].SPos) < 1) ts.SPos = t[tg].SPos;
        if (ts.SPos > t[tg].SPos) ts.SPos -= 1;
        else if (ts.SPos < t[tg].SPos) ts.SPos += 1;
        if (ts.SPos == 0)
        {
            ts.Ship = -1;
            ts.SIntent = -1;
            if (Math.Abs(ts.SPos - pr.RPos) < pr.ScanRange) Disp.TextLine("The missile burns up in the atmosphere.");
        }
        ActionUpdate();
        CheckMissileHit();                  // check for missile hit
        ActionGet(name(pr.Planet));         // need to have a current record
    }

    // ==================================================================
    //                         Laser Fire (3500)
    // ==================================================================
    private void LaserFire(string cmd)
    {
        double a = 0;
        string dir = "";
        if (cmd == "r")
        {
            a = pr.Equip[2] + pr.Equip[10] + 2 * pr.Equip[4] + 3 * pr.Equip[6];
            dir = "rear";
        }
        if (cmd == "f")
        {
            a = pr.Equip[1] + 2 * pr.Equip[3] + 3 * pr.Equip[5] + 4 * pr.Equip[14] + 5 * pr.Equip[17];
            dir = "front";
        }
        if (a == 0)
        {
            Disp.TextLine("You don't have a " + dir + " laser.");
            actionCombat--;
            return;
        }
        for (int i = 1; i <= GameData.MaxShips; i++) exist[i] = 0;
        for (int i = 1; i <= noship; i++)
        {
            if (t[i].Ship == -1 || Basic.StrEq(t[i].Username, pr.Username)) continue;
            double dd = Math.Abs(t[i].SPos - pr.RPos);
            int e = Basic.Sgn((pr.RPos - t[i].SPos) * pr.Direction);
            exist[i] = 0;
            if (dd < pr.ScanRange && cmd == "f" && (e == 0 || e == 1)) exist[i] = 1;
            if (dd < pr.ScanRange && cmd == "r" && (e == 0 || e == -1)) exist[i] = 1;
        }

        int b;
        while (true)
        {
            // 3540
            double bv = Val(Disp.Input("Number of target ship> "));
            if (bv == 0)
            {
                Disp.TextLine("Laser firing aborted.");
                actionCombat--;
                return;
            }
            if (bv < 0 || bv > noship || bv != Int(bv)) continue;
            b = (int)bv;
            if (exist[b] == 0 || t[b].Player == 2)
            {
                Disp.Error("That object is not in laser range.");
                continue;
            }
            if (t[b].Ship == 22)
            {
                Disp.Error("Can't target a sand cloud.");
                continue;
            }
            break;
        }
        var tb = t[b];
        if (tb.Ship > 10 && tb.Ship < 14 && tb.Player == 0) pr.Legal = 5;
        if ((tb.Ship == 2 || tb.Ship == 3) && rnd > .7 && tb.Player == 0)
        {
            if (ActionGet(name(pr.Planet)))
            {
                t[b].SIntent = 6;
                t[b].Others2 = t[b].Others1;
                t[b].Others1 = pr.ShipNum;
                ActionUpdate();
            }
            ActionFree();
        }
        // 3545
        string bname = ShipName(tb.Ship);
        if (pr.Legal != 5)
        {
            if (tb.Ship == 1)
            {
                pr.Legal = 4;
                t[pr.ShipNum].Others2 = t[pr.ShipNum].Others1;
                t[pr.ShipNum].Others1 = b;
                t[pr.ShipNum].SIntent = 2;
            }
            // 3546: firing on a peaceful ship
            if (tb.Ship != 10 && tb.Ship != 14 &&
                tb.SIntent != 2 && tb.SIntent != 3 && tb.SIntent != 18 && tb.SIntent != 6 && tb.SIntent != 9 && tb.SIntent != -1 &&
                tb.Player == 0)
            {
                pr.Legal = 4 + (tb.Ship > 10 ? 1 : 0);
                t[pr.ShipNum].Others2 = t[pr.ShipNum].Others1;
                t[pr.ShipNum].Others1 = b;
                t[pr.ShipNum].SIntent = 2;
            }
        }
        // 3547
        double d = Math.Abs(tb.SPos - pr.RPos);
        pr.Energy -= a;
        if (ActionGet(name(pr.Planet)))
        {
            t[pr.ShipNum].SEnergy -= a;
            ActionUpdate();
        }
        ActionFree();
        if (pr.Energy < 0)
        {
            Disp.TextLine("Your laser drained your last energy units, shutting off LIFE SUPPORT...");
            throw new GameOverException();
        }
        tb = t[b];
        // 3548
        if (tb.Ship != 10 && tb.SIntent != 9 && tb.SIntent != 6 && tb.Player == 0)
        {
            if (ActionGet(name(pr.Planet)))
            {
                t[b].Others2 = t[b].Others1;
                t[b].Others1 = pr.ShipNum;
                t[b].SIntent = 2;
                ActionUpdate();
            }
            ActionFree();
            tb = t[b];
        }
        // 3549
        mine = 0;
        if (a == 1 && pr.Equip[10] == 1 && tb.Ship == 10 && cmd == "r")
        {
            Disp.TextLine("You fire the mining laser at the asteroid.");
            mine = 1;
        }
        else
        {
            string shot = (int)a switch
            {
                1 => "You send a stream of energy pulses at the " + bname + ".",
                2 => "You fire a continuous high energy beam at the " + bname + ".",
                3 => "You blast the " + bname + " with a precision focused energy beam.",
                4 => "You loose an ultra-coherent beam of UV radiation at the " + bname + ".",
                5 => "Stimulated emission ultra high Q X-rays blast the " + bname + ".",
                _ => "You fire at the " + bname + "."
            };
            Disp.TextLine(shot);
            if (tb.SPos <= 0 && pt.Trade != 9 && pt.Trade != 10)
            {
                Disp.TextLine("Your laser beam disperses harmlessly in the atmosphere.");
                mine = 0;
                return;
            }
        }
        // 3554
        double hit = ((3.3 - d) + a) / 2 + ((3.3 - d) * rnd / 2);
        if (hit > 2.2)
        {
            if (a > 3) a += 1;
            damage = Int((15 * a) * rnd + a * 6 + (a > 3 ? 15 : 0));
        }
        else
        {
            damage = 0;
        }
        for (int ii = 1; ii <= noship; ii++)
            if (t[ii].SPos == pr.RPos && t[ii].Ship == 22) damage = Int(damage * .66);
        if (tb.Player == 1)
            SendToNearby("%%la" + User4(tb) + Str(damage) + ".");
        // 3555
        if (damage == 0)
        {
            Disp.TextLine("Your laser narrowly misses the " + bname + ".");
            mine = 0;
            return;
        }
        int tar = b;
        // 3558: mining
        if (mine == 1)
        {
            if (ActionGet(name(pr.Planet)))
            {
                t[b].Ship = -1;
                t[b].SEnergy = -1;
                ActionUpdate();
            }
            ActionFree();
            double amount = Int(15 * rnd + 5);
            int item = 4;
            if (rnd > .98) item = 10;
            if (item == 4) Disp.TextLine("The asteroid is reduced to " + Str(amount) + " tons of minerals.");
            else Disp.TextLine("You find " + Str(amount) + " kilos of GOLD!");
            TakeCargo(-1, amount, item);
            return;
        }
        // 3559
        if (tb.Ship == 10)
        {
            Disp.TextLine("Your laser hits the asteroid and destroys it totally.");
            if (ActionGet(name(pr.Planet)))
            {
                t[b].Ship = -1;
                t[b].SEnergy = -1;
                ActionUpdate();
            }
            ActionFree();
            return;
        }
        // 3560
        Disp.TextLine("You see a red flash on " + bname + "'s hull indicating you hit.");
        ApplyDamageToTarget(tar);
    }

    // ==================================================================
    //                       Fire Missiles (3600)
    // ==================================================================
    private void FireMissiles()
    {
        if (pr.Equip[13] == 0)
        {
            Disp.Error("You're out of missiles!");
            actionCombat--;
            return;
        }
        Disp.TextLine("Targeting computer engaged - Please select missile target");
        for (int i = 1; i <= GameData.MaxShips; i++) exist[i] = 0;
        for (int i = 1; i <= noship; i++)
        {
            if (t[i].Ship == -1 || Basic.StrEq(t[i].Username, pr.Username)) continue;
            if (Math.Abs(t[i].SPos - pr.RPos) < pr.ScanRange) exist[i] = 1;
        }
        if (pr.Equip[15] == 1)
        {
            MultiFire();
            return;
        }
        SelectAndFireMissile();
    }

    // 3614 .. 3650: pick a target, launch a missile, check for hits
    private void SelectAndFireMissile()
    {
        int a;
        while (true)
        {
            double av = Val(Disp.Input("Target ship> "));
            if (av == 0)
            {
                Disp.TextLine("Firing aborted.");
                actionCombat--;
                return;
            }
            if (av < 1 || av > noship || av != Int(av))
            {
                Disp.Error("Invalid target - re-enter");
                continue;
            }
            a = (int)av;
            if (exist[a] == 0 || t[a].Player == 2)
            {
                Disp.Error("Out of Range");
                continue;
            }
            if (t[a].Ship == 22)
            {
                Disp.TextLine("Target Lock in Failure - Can't enable tracking system.");
                continue;
            }
            break;
        }
        // 3616
        if ((t[a].Ship == 2 || t[a].Ship == 3) && rnd > .7 && t[a].Player == 0)
        {
            // change response to new attacking player
            if (ActionGet(name(pr.Planet)))
            {
                t[a].SIntent = 6;
                t[a].Others2 = t[a].Others1;
                t[a].Others1 = pr.ShipNum;
                ActionUpdate();
            }
            ActionFree();
        }
        // 3617
        var ta = t[a];
        if (pr.Legal < 4)
        {
            if (ta.Ship != 10 && ta.Ship != 14 &&
                (ta.SIntent == 0 || ta.SIntent == 1 || ta.SIntent == 15 || ta.SIntent == 7 || ta.SIntent == 12 ||
                 ta.SIntent == 18 || ta.SIntent == 5 || ta.SIntent == 4) && ta.Player == 0)
                pr.Legal = 4 + (ta.Ship > 10 ? 1 : 0);
        }
        pr.Equip[13] -= 1;
        if (ta.Ship > 10 && ta.Ship < 14 && ta.Player == 0) pr.Legal = 5;
        if (ta.SIntent != 9 && ta.Ship != 10 && ta.SIntent != 6 && ta.Player == 0)
        {
            if (ActionGet(name(pr.Planet)))
            {
                t[a].SIntent = 2;
                t[a].Others2 = t[a].Others1;
                t[a].Others1 = pr.ShipNum;
                ActionUpdate();
            }
            ActionFree();
            ta = t[a];
        }
        Disp.TextLine("Targetcom programmed - Xionite warhead armed   5 4 3 2 1 Ignition!");
        Disp.TextLine("The sleek Demon Mark II missile begins tracking the " + ShipName(ta.Ship));
        if (ta.Player == 1) SendToNearby("%%mi" + User4(ta) + Str(noship) + ".");
        // 3630
        if (ActionGet(name(pr.Planet)))
        {
            int l1 = NextShip();
            if (l1 > noship) noship++;
            var m = t[l1];
            m.Ship = 14;
            m.SPos = pr.RPos;
            m.SEnergy = 5;
            m.SIntent = 11;
            m.Others1 = a;
            m.Others2 = pr.ShipNum;
            m.Player = 0;
            SetUser(m, Basic.Left(pr.Username, 3) + "M");
            ActionUpdate();
        }
        ActionFree();
        // 3650
        CheckMissileHit();
    }

    // 3650: check for missile hit
    private void CheckMissileHit()
    {
        for (int i = 1; i <= noship; i++)
        {
            var ts = t[i];
            if (ts.Ship != 14) continue;
            int tg = (int)Math.Clamp(ts.Others1, 0, GameData.MaxShips);
            if (ts.SPos == t[tg].SPos && (t[tg].Player == 0 || (t[tg].Player == 1 && tg == pr.ShipNum)))
                MissileHit(i);
        }
    }

    // 3680: missile hit
    private void MissileHit(int i)
    {
        if (ActionGet(name(pr.Planet)))
        {
            t[i].Ship = -1;
            t[i].SIntent = -1;
            ActionUpdate();
        }
        ActionFree();
        int tg = (int)Math.Clamp(t[i].Others1, 0, GameData.MaxShips);
        if (t[tg].Ship == -1)
        {
            Disp.TextLine("Target lost - missile self-destructing.");
            return;
        }
        if (tg == pr.ShipNum)
            Disp.TextLine("MISSILE HIT!  The Xionite explosion sends your ship into a spin!");
        else
            Disp.TextLine("You see a blinding flash, as a missile strikes the " + ShipName(t[tg].Ship) + ".");
        damage = Int(50 * rnd) + 50;
        int tar = tg;
        if (tar == pr.ShipNum)
        {
            pr.Energy -= damage;
            ShowStatus();
            DamageReportLine();
            SendToNearby("%%mh");
            if (pr.Energy < 0) throw new GameOverException();
        }
        ApplyDamageToTarget(tar);
    }

    // 3690: apply damage (laser or missile) to target 'tar'
    private void ApplyDamageToTarget(int tar)
    {
        if (!ActionGet(name(pr.Planet)))
        {
            ActionFree();
            return;
        }
        var tt = t[tar];
        tt.SEnergy -= damage;
        if (tt.Ship == 10)
        {
            tt.Ship = -1;
            ActionUpdate();
            ActionFree();
            return;
        }
        if (tt.SEnergy <= 0 && tt.Player == 0 && tt.Ship != -1)
        {
            Disp.TextLine("The " + ShipName(tt.Ship) + " becomes a huge fireball, instantly vaporizing.");
            pr.Score += s(tt.Ship).MEnergy;
            if (tt.Ship != 14) pr.Kills++;
            tt.Ship = -1;
            tt.SIntent = -1;
            ActionUpdate();
            ActionFree();
            return;
        }
        if (tt.Player == 0 && s(tt.Ship).MEnergy != 0)
        {
            if (tt.SEnergy / s(tt.Ship).MEnergy < .27 && rnd > .2 && tt.SIntent != 9 && tt.Ship != 14)
            {
                Disp.TextLine("Escape capsule launch detected from " + ShipName(tt.Ship) + ".");
                tt.SIntent = 9;
            }
        }
        ActionUpdate();
        ActionFree();
    }

    // ------------------ multi-fire missile rack (4300) -------------------
    private void MultiFire()
    {
        double simult = 3;          // default firing is 3 missiles
        if (pr.Equip[13] < 3) simult = pr.Equip[13];
        Disp.TextLine("You can fire up to " + Str(simult) + " missiles - Press return when done.");
        for (int k = 1; k <= simult; k++)
        {
            SelectAndFireMissile();
            if (actionCombat == 0 && k != 1)
            {
                actionCombat = 1;
                return;
            }
        }
    }

    // ------------------------ energy bomb (3700) -------------------------
    private void EnergyBomb()
    {
        if (pr.Equip[9] == 0)
        {
            Disp.Error("Wishful thinking! You don't have one.");
            actionCombat--;
            return;
        }
        Disp.TextLine("The consequences of this action could be unimmaginable:");
        string a = Disp.Input("PROCEED? (Y/N) ");
        if (!a.Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            Disp.TextLine("Abort sequence initiated - disarm countdown in process.");
            return;
        }
        Disp.TextLine("Energy shield created - Antimatter expansion initiated");
        pr.Equip[9] = 0;
        bool have = ActionGet(name(pr.Planet));
        for (int i = 1; i <= noship; i++)
        {
            var ts = t[i];
            if (ts.Ship == -1) continue;
            if (i == pr.ShipNum) continue;
            if (ts.Ship == 20)
            {
                ts.SIntent = 20;
                if (Math.Abs(ts.SPos - pr.RPos) < pr.ScanRange)
                    Disp.TextLine("Energy bomb shield activation detected from Star Base.");
                continue;
            }
            if (Math.Abs(ts.SPos - pr.RPos) < 4)
            {
                Disp.TextLine(ShipName(ts.Ship) + " VAPORIZED.");
                pr.Kills++;
                pr.Score += Int(s(ts.Ship).MEnergy / 10);
                if (ts.Player == 0)
                {
                    ts.Ship = -1;
                    ts.SEnergy = -1;
                    ts.SIntent = -1;
                }
                else if (ts.Player == 1)
                {
                    SendMessage(Basic.TrimEnd(ts.Username), pr.Username, "%%eb");
                }
            }
        }
        if (have) ActionUpdate();
        ActionFree();
        if (pt.Zone != 4 && pt.Zone != 3) pr.Legal = 5;
        if (rnd < .12)
        {
            Disp.TextLine("You sense something is wrong - the matter/anti-matter chain reaction is running wild!! - It's totally out of control!");
            Disp.TextLine(pt.Name + " Vaporized!!!! You just wiped a world off the map.");
            Disp.TextLine("Energy expansion stabilizing - Oh no!  Energy recession is out of control!!!");
            Disp.TextLine("");
            Disp.TextLine("BBBBBBBBOOOOOOOOOMMMMMMMMMMMMMMMM!!!!!!!");
            throw new GameOverException();
        }
        Disp.TextLine("");
        Disp.TextLine("Antimatter field receeding - It worked!!!!");
    }

    // ------------------------ escape capsule (3800) ------------------------
    private void EscapeCapsule()
    {
        if (pr.Equip[7] != 1)
        {
            Disp.TextLine("You'll have to go down with your ship! - You don't have an escape capsule!!!");
            actionMove--;
            return;
        }
        Disp.TextLine("Are you sure you want to abandon ship (You'll lose all except your gold and");
        Disp.TextLine("money, and your replacement ship will have no optional equipment):");
        string a = Disp.Input("ABANDON? (Y/N)");
        if (a.Equals("n", StringComparison.OrdinalIgnoreCase))
        {
            actionMove--;
            return;
        }
        if (ActionGet(name(pr.Planet)))
        {
            t[pr.ShipNum].SIntent = 9;
            t[pr.ShipNum].Player = 0;
            ActionUpdate();
        }
        ActionFree();
        Disp.TextLine("");
        Disp.TextLine("Escape sequence initiated.");
        Disp.TextLine("You are thrown clear of your ship and hurtle towards the planet");
        SendToNearby("%%ab");                          // tell any players in range
        pr.Escapes += Int(pr.TimeOwned / 10);
        Disp.EraseTrade();
        Disp.HideScanner();
        scannerOn = false;
        Disp.TradeLine("Soon you enter the atmosphere, your recovery shutes open, and you float down");
        Disp.TradeLine("and land near the spaceport");
        if (pt.Zone == 4)
        {
            Disp.TradeLine("You are captured by Thargoids and literally ripped apart on the spot.");
            quit = 2;
            throw new GameOverException();
        }
        if (pt.Zone != 1)
        {
            Disp.TradeLine("You spend a month on " + pt.Name + " while you claim insurance on your ship.");
            // 3830
            Disp.TradeLine("The insurance policy will cover replacement cost of your ship.  Note");
            Disp.TradeLine("that equipment is NOT covered.");
            pr.Credits += s(pr.ShipType).Cost;
            ShowStatus();
        }
        else
        {
            Disp.TradeLine("When you try to claim insurance on your ship, the friendly local representative");
            Disp.TradeLine("of the Galactic Insurance Co. smiles and points to clause C.4 of your policy");
            Disp.TradeLine("which reads 'Coverage Limitations and Exclusions. We will not pay for direct or");
            Disp.TradeLine("indirect loss in these cases A) War  B) Nuclear Hazard  C) Sabotage");
            if (pr.Credits > 200000)
            {
                Disp.TradeLine("You'll have to pay for a new ship yourself.");
            }
            else
            {
                Disp.TradeLine("You retire.");
                quit = 1;
                throw new GameOverException();
            }
        }
        // get_new:
        Disp.TradeLine("You can now choose your next ship.");
        Disp.More();
        for (int i = 1; i <= 9; i++) pr.Cargo[i] = 0;     // clear all cargo except gold
        pr.TotCargo = pr.Cargo[10];
        pr.Energy = 0;
        pr.RPos = 0;
        pr.OnGround = 1;
        pr.Lsj = 0; pr.Cloak = 0;
        pr.Legal = 1;
        pr.ShipType = 0;
        SelectShip();
        if (PlayerGet(pr.Username))
        {
            op.Legal = pr.Legal; op.Credits = pr.Credits; op.ShipType = pr.ShipType;
            op.Kills = pr.Kills; op.Score = pr.Score;
            PlayerUpdate();
        }
        PlayerFree();
        mine = 0;
    }

    // ------------------------ board abandoned ship (3900) ------------------------
    private void Board()
    {
        mine = 0;
        // check if you are right above a ship, if yes ==> board
        bool have = ActionGet(name(pr.Planet));
        int boarded = 0;
        for (int i = 1; i <= noship; i++)
        {
            var ts = t[i];
            if (ts.Ship != -1 && Math.Abs(ts.SPos - pr.RPos) == 0 && (ts.SIntent == 9 || ts.SIntent < -1))
            {
                // big ships allow more than 1 person to board
                Disp.TextLine("You board the badly damaged " + ShipName(ts.Ship) + " and check out the cargo hold.");
                if (ts.SIntent > 0)
                {
                    switch (ts.Ship)
                    {
                        case 20: ts.SIntent = -10; break;
                        case 17: ts.SIntent = -5; break;
                        case 21: ts.SIntent = -3; break;
                        case 13:
                        case 15:
                        case 16: ts.SIntent = -2; break;
                        default:
                            ts.SIntent = -1;
                            pr.Score += s(ts.Ship).MEnergy;
                            pr.Kills++;
                            ts.Ship = -1;
                            ts.SEnergy = -1;
                            break;
                    }
                }
                else if (ts.SIntent < -1)
                {
                    // if more than one person on board, up count by one
                    ts.SIntent += 1;
                    pr.Score += s(ts.Ship).MEnergy;
                    pr.Kills++;
                    if (ts.SIntent == -1)
                    {
                        ts.Ship = -1;
                        ts.SEnergy = -1;
                    }
                }
                boarded = i;
                break;
            }
        }
        if (boarded == 0)
        {
            ActionFree();
            // check if a starbase in docking range
            for (int i = 1; i <= noship; i++)
            {
                if (t[i].Ship == 20 && Math.Abs(t[i].SPos - pr.RPos) < 2)
                {
                    BoardStarbase(i);
                    return;
                }
            }
            Disp.Error("There is no abandoned ship right above you.");
            actionMove--;
            return;
        }
        // 3910
        int shipTypeBoarded = t[boarded].Ship;
        if (have) ActionUpdate();
        ActionFree();
        if (rnd > .8)
        {
            Disp.TextLine("You find that the cargo hold has been totally consumed by intense fire.");
            UncoupleFromWreck(boarded);
            return;
        }
        double b;
        int cc;
        var bt = t[boarded];
        if (bt.Player == 1)
        {
            cc = (int)bt.Cargo1;      // cargo item
            b = bt.Cargo2;            // amount carried
        }
        else
        {
            switch (shipTypeBoarded == -1 ? bt.Ship : shipTypeBoarded)
            {
                case 1:
                    b = Int(10 * rnd + 10);
                    cc = rnd > .5 ? 10 : 5;
                    break;
                case 2:
                case 8:
                case 6:
                    b = Int(50 * rnd + 50);
                    cc = (int)Int(9 * rnd + 1);
                    break;
                case 4:
                case 5:
                case 7:
                    b = Int(20 * rnd + 1);
                    cc = (int)Int(9 * rnd + 1);
                    break;
                case 3:
                    b = Int(200 * rnd + 100);
                    cc = (int)Int(9 * rnd + 1);
                    break;
                case 9:
                    b = Int(50 * rnd + 5);
                    if (rnd > .5) cc = 8;
                    else cc = rnd > .5 ? 2 : 9;
                    break;
                case 11:
                case 15:
                    b = 16; cc = -1; break;
                case 12:
                    b = 14; cc = -1; break;
                case 13:
                    b = 15; cc = -1; break;
                case 16:
                    b = 19; cc = -1; break;
                case 17:
                    if (rnd > .96) { b = 17; cc = -1; }
                    else if (rnd < .70) { b = Int(450 * rnd + 320); cc = 10; }
                    else { b = 20; cc = -1; }
                    break;
                case 18:
                    b = Int(50 * rnd + 1); cc = 10; break;
                case 19:     // boa
                    if (rnd > .95) { b = 21; cc = -1; }
                    else { b = Int(400 * rnd + 5); cc = (int)Int(4 * rnd + 1); }
                    break;
                case 20:     // starbase
                    if (rnd > .5) { b = Int(100 * rnd + 300); cc = 10; }
                    else { b = 21; cc = -1; }
                    break;
                case 21:
                    if (rnd > .50) { b = 22; cc = -1; }
                    else { b = Int(400 * rnd + 100); cc = (int)Int(3 * rnd + 4); }
                    break;
                default:
                    b = Int(100 * rnd + 1);
                    cc = (int)Int(10 * rnd + 1);
                    break;
            }
        }
        // 3930
        if (cc == -1)
        {
            FoundEquipment((int)b, boarded);
            return;
        }
        if (cc < 1 || cc > GameData.NtCargo) cc = 1;
        Disp.TextLine("You find " + Str(b) + " " + Unit(cc) + "s of " + TradeName(cc) + ".");
        string ans = "n";
        if (pr.TotCargo + b > pr.MaxCargo)
        {
            Disp.TextLine("You won't be able to take it all.");
            ans = Disp.Input("FLUSH CARGO HOLD? (Y/N)");
        }
        if (ans.Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            Disp.TextLine("Cargo hold flushed.  All cargo except your gold has been discarded.");
            for (int k = 1; k <= 9; k++) pr.Cargo[k] = 0;
            pr.TotCargo = pr.Cargo[10];
        }
        TakeCargo(boarded, b, cc);
    }

    // 3935 .. 3940: load cargo from a wreck (or from a mined asteroid when boarded = -1)
    private void TakeCargo(int boarded, double b, int cc)
    {
        while (true)
        {
            Disp.TextLine("How much do you want to take?");
            double a = Math.Abs(Val(Disp.Input("QUANTITY> ")));
            if (pr.TotCargo + a > pr.MaxCargo)
            {
                Disp.TextLine("You only have room for " + Str(pr.MaxCargo - pr.TotCargo) + " tonnes.");
                continue;
            }
            if (a > b)
            {
                Disp.Error("There isn't that much here!");
                continue;
            }
            pr.Cargo[cc] += a;
            pr.TotCargo += a;
            Disp.TextLine("You load " + Str(a) + " " + Unit(cc) + "s of " + TradeName(cc) + " into your hold.");
            break;
        }
        // 3940
        if (mine == 0 && boarded > 0) UncoupleFromWreck(boarded);
        mine = 0;
    }

    private void UncoupleFromWreck(int boarded)
    {
        if (t[boarded].Ship == -1)
        {
            Disp.TextLine("You return to your ship.  As you uncouple with the wrecked ship, the strain");
            Disp.TextLine("causes the wreck to break up and disintegrate.");
        }
        else
        {
            Disp.TextLine("While uncoupling, you note that the damaged ship has another docking port.");
        }
    }

    // 3970: board starbase
    private void BoardStarbase(int i)
    {
        if (t[i].SIntent != 0)
        {
            Disp.TextLine("STARBASE DOCKING REQUEST DENIED.");
            return;
        }
        Disp.TextLine("STARBASE DOCKING PROGRAM ACTIVATED - Docking maneouver completed.");
        double clean = Math.Pow(pr.Legal - 1, 4) * 1000;
        clean += Int(clean * rnd);
        if (clean != 0 && pr.Credits > clean)
        {
            Disp.TextLine("For " + Str(clean) + " credits, you can be clean again...");
            string a = Disp.Input("PAY IT? (Y/N)");
            if (!a.Equals("n", StringComparison.OrdinalIgnoreCase))
            {
                pr.Credits -= clean;
                pr.Legal = 1;
                clean = 0;
            }
        }
        if (clean != 0)
        {
            Disp.TextLine("A junior official throws you off the base, mumbling about how");
            Disp.TextLine("he would have you arrested if it wasn't for all the paperwork.");
        }
        else if (pr.Credits < 1000)
        {
            Disp.TextLine("Your credit rating isn't good - thrown out.");
        }
        else
        {
            Disp.TextLine("Energy recharged and Missiles replenished.  Service Fee: CR 1000");
            pr.Energy = pr.MaxEnergy;
            if (ActionGet(name(pr.Planet)))
            {
                t[pr.ShipNum].SEnergy = pr.MaxEnergy;
                ActionUpdate();
            }
            ActionFree();
            pr.Equip[13] = pr.MaxMissile;
            pr.Credits -= 1000;
        }
        // 3975
        Disp.TextLine("DEPARTURE SEQUENCE INITIATED - Successful release from starbase.");
    }

    // found_equipment: a piece of equipment in a wreck
    private void FoundEquipment(int b, int boarded)
    {
        if (b < 1 || b > GameData.NtEquip) b = 16;
        Disp.TextLine("You find a working " + EquipName(b) + ".");
        string a = Disp.Input("Do you want to install it? (Y/N)");
        if (a.Equals("n", StringComparison.OrdinalIgnoreCase))
        {
            UncoupleFromWreck(boarded);
            return;
        }
        var ship = s(pr.ShipType);
        if (b == 14)      // excimer=14 / x-ray=17
        {
            if (ship.MLaser < 4)
            {
                Disp.TextLine("Sorry, your " + ShipName(pr.ShipType) + " just doesn't have a strong enough mount.");
                return;
            }
            pr.Equip[1] = 0; pr.Equip[3] = 0; pr.Equip[5] = 0; pr.Equip[17] = 0;
        }
        if (b == 17)
        {
            if (ship.MLaser < 5)
            {
                Disp.TextLine("Sorry, your " + ShipName(pr.ShipType) + " just doesn't have a strong enough mount.");
                return;
            }
            pr.Equip[1] = 0; pr.Equip[3] = 0; pr.Equip[5] = 0; pr.Equip[14] = 0;
        }
        if (b == 16) pr.ScanRange = 4.5;
        pr.Equip[b] = 1;
        Disp.TextLine("You install the " + EquipName(b) + " in your ship.");
        UncoupleFromWreck(boarded);
    }

    // ---------------------- Sand blaster ------------------------
    private void SandBlaster()
    {
        if (pr.Equip[24] != 1)
        {
            Disp.TextLine("Not Mounted");
            actionCombat--;
            return;
        }
        Disp.TextLine("Sand Discharge initiated:  Millions of tiny particles envelop your ship.");
        if (ActionGet(name(pr.Planet)))
        {
            int l1 = NextShip();
            if (l1 > noship) noship++;
            var sc = t[l1];
            sc.Ship = 22;
            sc.SEnergy = s(22).MEnergy;
            sc.SPos = pr.RPos;
            sc.SIntent = 0;
            sc.Player = 0;
            SetUser(sc, " -  ");
            ActionUpdate();
        }
        ActionFree();
    }

    // -------------------- Equipment Destroyed (4400) ---------------------
    private void EquipmentDestroyed()
    {
        int a = (int)Int(GameData.NtEquip * rnd + 1);
        if (pr.Equip[a] != 1) return;
        Disp.TextLine(EquipName(a) + " DESTROYED!");
        pr.Equip[a] = 0;
        switch (a)
        {
            case 8:
                pr.MaxCargo = s(pr.ShipType).MCargo;
                if (pr.TotCargo > pr.MaxCargo)
                {
                    pr.TotCargo = 0;
                    for (int j = 1; j <= 10; j++)
                    {
                        pr.Cargo[j] = Int(pr.Cargo[j] / 3);
                        pr.TotCargo += pr.Cargo[j];
                    }
                    Disp.TextLine("Some of your cargo has been lost into space.");
                }
                break;
            case 11:
                pr.MaxEnergy = s(pr.ShipType).MEnergy;
                if (pr.Energy > pr.MaxEnergy)
                {
                    pr.Energy = pr.MaxEnergy;
                    Disp.TextLine("Some of your energy has been lost.");
                }
                break;
            case 12:
                pr.MaxMissile = s(pr.ShipType).MMissile;
                if (pr.Equip[13] > pr.MaxMissile)
                {
                    pr.Equip[13] = pr.MaxMissile;
                    Disp.TextLine("Some of your missiles were destroyed.");
                }
                break;
            case 16:
                pr.ScanRange = 2;
                break;
        }
    }
}
