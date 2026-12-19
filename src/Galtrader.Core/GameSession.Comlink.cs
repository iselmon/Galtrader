namespace Galtrader.Core;

/// <summary>ComLink: messages between traders, events, broadcasts, the police report.</summary>
public sealed partial class GameSession
{
    // valid_id: true for GPHQ or a trader currently in the game
    private bool ValidId(string x)
    {
        if (x == "GPHQ") return true;
        bool ok = PlayerFind(x);
        PlayerFree();
        if (!ok) Disp.Error("The trader id " + x + " is invalid.");
        return ok;
    }

    private static string Fixed4(string user) => Basic.Fixed(user ?? "", 4);

    // ------------------------------------------------------------
    //                         Send (1000)
    // ------------------------------------------------------------
    private void Send()
    {
        string sender = pr.Username;
        while (true)
        {
            string u = lastRecipient == ""
                ? Disp.Input("SEND TO> ")
                : Disp.Input("SEND TO (" + lastRecipient + ") ");
            u = Basic.Upper(u);
            if (u == "" && lastRecipient != "") u = lastRecipient;
            bool valid = false;
            if (pr.OnGround == 0)
                for (int i = 1; i <= noship; i++)
                    if (u == Basic.TrimEnd(t[i].Username) && t[i].Player == 0) { valid = true; break; }
            if (!valid && !ValidId(u)) return;
            // send_valid:
            lastRecipient = u;
            string m = Disp.LongInput("MESSAGE> ");
            if (m == "") return;
            if (superUserMode == 0 && (m.Contains("%%") || m.Contains('@')))
            {
                Disp.Error("Control Characters not allowed.");
                continue;
            }
            if (u == "GPHQ")
            {
                if (m.StartsWith("who"))
                {
                    GalacticReport();
                    return;
                }
                if (m.StartsWith(_cfg.PoliceMode))
                {
                    // police mode for Public Safety
                    policeMode = 1;
                }
                else if (_cfg.Security != SecurityLevel.High)
                {
                    // Super user mode for "testing"
                    if (m.StartsWith(_cfg.SuperUserMode))
                    {
                        pr.PMode = m.Length > 9 ? Val(Basic.Mid(m, 10, 5)) : 0;
                        superUserMode = 1;
                        UpdatePlayerChannels();
                        _log($"{pr.Username} entered super user mode (pmode {pr.PMode})");
                    }
                    else
                    {
                        policeMode = 0;
                        superUserMode = 0;
                        pr.PMode = 0;
                        UpdatePlayerChannels();
                    }
                }
                sender = "GPHQ";
                u = pr.Username;
                m = "Insufficient authorization - Get lost.";
            }
            if (pr.OnGround == 0)
            {
                for (int i = 1; i <= noship; i++)
                {
                    if (u == Basic.TrimEnd(t[i].Username) && t[i].Player == 0)
                    {
                        ComputerReply(i, ref u, ref m, ref sender);
                        if (u == "") return;
                    }
                }
            }
            m = " " + m;
            SendMessage(u, sender, m);
            return;
        }
    }

    // send_message: append m to u's incoming comlink buffer
    private void SendMessage(string u, string sender, string m)
    {
        if (PlayerGet(u))
        {
            string add = Fixed4(sender) + ":" + m + "@";
            if (op.Message.Length + add.Length <= GameData.BufSize)
            {
                op.Message += add;
                PlayerUpdate();
            }
            PlayerFree();
        }
        else
        {
            Disp.Error("The trader id " + u + " is invalid.");
            PlayerFree();
        }
    }

    // ------------------------------------------------------------
    //                       Broadcast (1100)
    // ------------------------------------------------------------
    private void Broadcast()
    {
        double chan;
        while (true)
        {
            string ms = Disp.LongInput("CHANNEL (RETURN for public)> ");
            chan = Val(ms);
            if (chan < 0 || chan > 99 || chan != Int(chan))
            {
                Disp.Error("Invalid channel Number.");
                continue;
            }
            break;
        }
        string m = Disp.LongInput(chan != 0 ? "MESSAGE[" + Str(chan) + "]> " : "MESSAGE> ");
        string sender = policeMode == 1 ? "GPHQ" : pr.Username;
        if (m == "") return;
        if (superUserMode == 0 && (m.Contains("%%") || m.Contains('@')))
        {
            Disp.Error("Control Characters not allowed.");
            return;
        }
        BroadcastMessage(chan, sender, m);
    }

    // broadcast_message: deliver to everyone tuned to the channel (expiring stale traders on the way)
    private void BroadcastMessage(double chan, string sender, string m)
    {
        string u = "0000";
        m = chan != 0 ? "[" + Str(chan) + "] '" + m + "'" : " '" + m + "'";
        try
        {
            for (int j = 1; j <= _cfg.MaxPlayers; j++)
            {
                if (!PlayerGetNext(u)) break;
                u = op.Username;
                if (op.Chan1 == chan || op.Chan2 == chan || chan == 0 || op.PMode > 1)
                {
                    CheckTime();
                    SendMessage(u, sender, m);
                }
                PlayerFree();
            }
        }
        finally
        {
            PlayerFree();
        }
    }

    // ------------------------------------------------------------
    //                    Print Messages (1200)
    // ------------------------------------------------------------
    private void PrintMessages()
    {
        string msg = op.Message ?? "";
        int i = 1;
        while (true)
        {
            int e = msg.IndexOf('@', i - 1) + 1;     // 1-based position of the terminator
            if (e == 0) break;
            if (Basic.Mid(msg, i + 5, 2) == "%%")
            {
                // decode event + enqueue it
                if (numevents < GameData.MaxEvents) numevents++;
                var evt = ev[numevents];
                evt.Event = Basic.Mid(msg, i + 7, 2);
                evt.Source = Basic.Mid(msg, i, 4);
                evt.Dest = "";
                evt.P1 = 0;
                switch (evt.Event)
                {
                    case "mi":
                    case "la":
                    case "mo":
                        evt.Dest = Basic.Mid(msg, i + 9, 4);
                        Basic.TryVal(Basic.Mid(msg, i + 13, e - i - 14), out evt.P1);
                        break;
                }
            }
            else
            {
                Disp.TextLine(Basic.Mid(msg, i, e - i));
            }
            i = e + 1;
        }
        // done_print: clear what we processed from the incoming buffer
        if (PlayerGet(pr.Username))
        {
            if (op.Message.StartsWith(msg, StringComparison.Ordinal)) op.Message = op.Message.Substring(msg.Length);
            else op.Message = "";
            PlayerUpdate();
        }
        PlayerFree();
        op.Message = "";
    }

    // ------------------------------------------------------------
    //                    Galactic Report (1300)
    // ------------------------------------------------------------
    private void GalacticReport()
    {
        if (scannerOn) Disp.HideScanner();
        Disp.EraseTrade();
        if (pr.Legal > 1)
        {
            Disp.TradeLine("Surrender to the nearest Galactic Police ship immediately.");
        }
        else
        {
            string u = "0000";
            Disp.TextLine("Galactic Police Status Report as of " + Basic.TimeOfDay() + " GST");
            Disp.TradeLine("Trader ID       Commander       Legal Status     Rank       Kills      Planet");
            Disp.TradeLine("");
            try
            {
                for (int j = 1; j <= _cfg.MaxPlayers; j++)
                {
                    if (!PlayerGetNext(u)) break;
                    PlayerFree();
                    u = op.Username;
                    string a = Basic.TrimEnd(op.PersonalName);
                    string m = u + Basic.Space(16 - u.Length) + a + Basic.Space(16 - a.Length);
                    a = GameData.Legal[Math.Clamp(op.Legal, 1, GameData.NtLegal)];
                    string b = op.PMode > 100 ? "**GOD**" : GameData.RankName[Math.Clamp(op.Rank, 1, GameData.NtRank)];
                    string cc = Str(op.Kills);
                    m = m + a + Basic.Space(17 - a.Length) + b + Basic.Space(14 - b.Length) + cc + Basic.Space(8 - cc.Length) + name(op.Planet);
                    Disp.TradeLine(m);
                }
            }
            finally
            {
                PlayerFree();
            }
        }
        if (scannerOn)
        {
            newSmg = true;
            DescribeVicinity();
        }
    }

    // ------------------------------------------------------------
    //           Computer Controlled Ship Replies (1400)
    // ------------------------------------------------------------
    private void ComputerReply(int i, ref string u, ref string m, ref string sender)
    {
        sender = Basic.TrimEnd(t[i].Username);
        u = pr.Username;
        if (t[i].Ship != 1)
        {
            if (rnd > .6 && t[i].Ship != 10) m = "Shut up or I'll E-Bomb you.";
            else u = "";
            return;
        }
        if (pr.Legal == 1) m = "ComLink Abuse is a Galactic Offense.";
        if (pr.Legal == 2)
        {
            if (m.StartsWith("a") || m.StartsWith("A"))
            {
                if (menumode == "manual")
                {
                    m = "Good.  I'm glad you've decided to cooperate.  Stand by for boarding.";
                    if (ActionGet(name(pr.Planet)))
                    {
                        t[i].SIntent = 15;
                        ActionUpdate();
                    }
                    ActionFree();
                    pr.Legal = 1;
                }
                else
                {
                    m = "You are not authorized to respond from hyperspace, SCUM.";
                }
            }
            else if (m.StartsWith("r") || m.StartsWith("R"))
            {
                m = "As you like it... You're doomed now.";
                t[i].SIntent = 2;
                pr.Legal = 3;
            }
            else
            {
                m = "Please Accept or Refuse boarding, this is your last chance.";
            }
        }
        if (pr.Legal > 2) m = "It's too late for words now, you're going to PAY with your life..";
    }

    // ------------------------------------------------------------
    //            Send to nearby player ships (5000)
    // ------------------------------------------------------------
    private void SendToNearby(string m)
    {
        for (int i = 1; i <= noship; i++)
        {
            if (t[i].Player == 1 && Math.Abs(t[i].SPos - pr.RPos) < pr.ScanRange)
            {
                string u = Basic.TrimEnd(t[i].Username);
                bool exists = PlayerFind(u);
                PlayerFree();
                if (exists)
                {
                    SendMessage(u, pr.Username, m);
                }
                else
                {
                    Disp.TextLine("The 'ghost' disappears from your scanner.");
                    if (ActionGet(name(pr.Planet)))
                    {
                        t[i].Ship = -1;
                        t[i].SIntent = -1;
                        ActionUpdate();
                    }
                    ActionFree();
                }
            }
        }
    }

    // ------------------------------------------------------------
    //                  Process event queue (5200)
    // ------------------------------------------------------------
    private void ProcessEvents()
    {
        for (int i = 1; i <= numevents; i++)
        {
            var e = ev[i];
            if (Basic.TrimEnd(e.Source) == pr.Username) continue;
            switch (e.Event)
            {
                case "ab":
                    Disp.TextLine(e.Source + " has abandonned ship.");
                    break;
                case "eb":
                    Disp.TextLine("ENERGY BOMB LAUNCH DETECTED FROM " + e.Source + ".");
                    if (pr.Equip[18] == 1)
                    {
                        Disp.TextLine("ENERGY BOMB SHIELD UP - ANTI-MATTER SAFELY DISPERSED.");
                    }
                    else
                    {
                        Disp.TextLine("EVERY ATOM IN YOUR BODY IS CONVERTED TO PURE ENERGY...");
                        numevents = 0;
                        throw new GameOverException();
                    }
                    break;
                case "mi":
                    if (Basic.TrimEnd(e.Dest) == pr.Username)
                        Disp.TextLine("INCOMING MISSILE detected from " + e.Source + ".");
                    else
                        Disp.TextLine(e.Source + " fired a missile at " + e.Dest + ".");
                    break;
                case "la":
                    if (Basic.TrimEnd(e.Dest) == pr.Username)
                    {
                        Disp.TextLine("LASER ATTACK!  Attacking ship: " + e.Source + ".");
                        damage = e.P1;
                        ApplyLaserDamage();          // 3369
                    }
                    else
                    {
                        Disp.TextLine(e.Source + " fired it's laser at " + e.Dest + ".");
                    }
                    break;
                case "mo":
                    Disp.TextLine("--- GALACTIC BANK TRANSACTION NOTICE ----");
                    Disp.TextLine(Str(e.P1) + " credits received from " + e.Source + ".");
                    pr.Credits += e.P1;
                    break;
                case "mh":
                    Disp.TextLine(e.Source + " shakes from the blast of a missile hit.");
                    break;
            }
        }
        numevents = 0;
    }

    // -------------------- Zone messages (4800) --------------------
    private void ZoneMessages()
    {
        if (pr.Legal > 2) return;
        switch (pt.Zone)
        {
            case 1:
                SendMessage(pr.Username, "GPHQ", "WARNING! You are in a War Zone - Proceed at your own risk.");
                break;
            case 3:
                SendMessage(pr.Username, "GPHQ", "ATTENTION: This world is unclassified - proceed with caution.");
                break;
            case 4:
                SendMessage(pr.Username, "GPHQ", "ALERT! Your trading permit is not recognized here - LEAVE AT ONCE.");
                break;
        }
    }

    // ----------------- messages for thargoids (4900) ------------------
    private void ThargoidMessages()
    {
        if (pr.Legal > 2) return;
        pr.Thargoid = Int(pr.Moves / 10);
        string m = (int)pr.Moves switch
        {
            10 => "WARNING: Increased Thargoid presence reported in your area.",
            20 => "ALERT: Thargoid raids believed probable in your area.",
            30 => "EMERGENCY WARNING! Thargoid invasion of this world expected.",
            40 => "CONDITION RED! Thargoid invasion zone. Seek shelter.",
            50 => "FINAL MESSAGE!  Local Thargoid presence has forced temporary@surrender of Gal Pol forces - The situation is out of control.",
            _ => ""
        };
        if (m != "") SendMessage(pr.Username, "GPHQ", m);
    }
}
