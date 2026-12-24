# Galactic Trader v4.55 — User Manual

*Galactic Trader* ("Gal-Trader") is a multiuser space trading and combat game written by
Stephan Meier at Cornell University between 1987 and 1991 for VAX BASIC on OpenVMS. This
edition is a faithful port to .NET. The rules, prices, screens and messages are those of
the original; only the plumbing (terminal handling, shared data files, user accounts) was
replaced so that the game runs as a TCP/IP service on Windows, Linux and macOS.

You start on a small world with 200,150 credits and a trading permit. Buy a ship, carry
cargo between worlds, borrow from the Galactic Bank, upgrade your equipment, fight or
avoid pirates, Thargoids and the police, and retire with a place in the Hall of Fame.
Other traders connected to the same server share the galaxy with you: you can meet them
in orbit, trade messages over the ComLink, wire them credits or shoot at them.

---

## Contents

1. [Getting started](#1-getting-started)
2. [Logging in](#2-logging-in)
3. [Your first minutes](#3-your-first-minutes)
4. [The screen](#4-the-screen)
5. [Main menu](#5-main-menu)
6. [Trading](#6-trading)
7. [The Galactic Bank](#7-the-galactic-bank)
8. [Worlds](#8-worlds)
9. [Jumping](#9-jumping)
10. [Landing](#10-landing)
11. [Manual flight and combat](#11-manual-flight-and-combat)
12. [Ships you will meet](#12-ships-you-will-meet)
13. [Legal status and the police](#13-legal-status-and-the-police)
14. [Score and rank](#14-score-and-rank)
15. [The ComLink](#15-the-comlink)
16. [Options](#16-options)
17. [Suspending, retiring and dying](#17-suspending-retiring-and-dying)
18. [Playing with others](#18-playing-with-others)
19. [Running a server](#19-running-a-server)
20. [Troubleshooting](#20-troubleshooting)
21. [Quick reference](#21-quick-reference)

---

## 1. Getting started

The game has three programs:

| Program | Role |
| --- | --- |
| `Galtrader.Server` | Hosts the galaxy. Listens on a TCP port (6417 by default) and runs one game session per connection. Keeps everything in `data/galaxy.json`. |
| `Galtrader.ClientGui` | The graphical client: a window with the 80x24 game screen, a server box, Connect and Disconnect buttons, text size buttons and Paste. Runs on Windows, Linux and macOS. On macOS it is packaged as `Galactic Trader.app`. |
| `Galtrader.Client` | A small console terminal that connects to a server and shows the game. Any telnet client works too. |

Both clients show exactly the same game; pick whichever you prefer. Everything in this
manual applies to both unless it says otherwise.

### Requirements

* For the graphical client: Windows 10 or later, macOS 11 or later, or a Linux desktop
  (X11 or Wayland with XWayland; the usual desktop libraries `libX11`, `libICE`, `libSM`
  and `fontconfig` must be present, which they are on any normal desktop installation).
* For the console client: a terminal window of at least 80 columns by 24 rows. The game
  draws a fixed 80x24 screen; a larger window is fine, a smaller one will scroll.
  Windows Terminal, the classic Windows console, or any Linux/macOS terminal emulator
  works; the client enables ANSI processing itself.
* To build from source: the .NET 9 SDK (Visual Studio 2022 17.12 or later, or the
  `dotnet` command line). Published packages (see below) need nothing installed.

### Starting from source

From the folder containing `Galtrader.sln`:

```
dotnet run --project src/Galtrader.Server
```

The first start takes a few seconds while the server "sets off the Big Bang" and creates
100 worlds. It then prints `Listening on TCP port 6417`. In another window (or on another
machine) start a client:

```
dotnet run --project src/Galtrader.ClientGui -- localhost:6417
```

or, for the console client, `dotnet run --project src/Galtrader.Client -- localhost:6417`.
Replace `localhost` with the server's host name or IP address to play over a network.
If you omit the argument the client connects to `localhost:6417`.

### The graphical client

`Galtrader.ClientGui` opens a window and connects to the address given on the command
line, or to `localhost:6417` if none was given. The toolbar has:

| Control | Effect |
| --- | --- |
| Server box | The `host:port` to connect to. Press RETURN in the box or click **Connect**. The port may be left out; 6417 is assumed. |
| Connect / Disconnect | Start or end the connection. After a disconnect, or if the server could not be reached, correct the address and connect again without restarting the program. |
| A- / A+ | Smaller or larger text. The window follows the text size. CTRL and minus, CTRL and plus and CTRL-0 do the same from the keyboard (Command on macOS). |
| Paste | Types the text on the clipboard into the game, one keystroke at a time. Handy for a ComLink message. |

The status text on the right shows what the connection is doing. Click in the black
game area if your typing does not arrive; the cursor is a filled block when the game
area has the keyboard and a hollow box when it does not. The keys in the next section
work the same way in both clients, including CTRL-C, which is the game's emergency exit
and not "copy".

### Starting from a published package

`publish.ps1` (Windows) and `publish.sh` (Linux/macOS) create self-contained folders under
`publish/<runtime>/` that contain `Galtrader.Server`, `Galtrader.Client`, `galtrader.conf`
and the README. Copy such a folder anywhere and run the executables directly:

```
Galtrader.Server.exe                 # Windows
./Galtrader.Server                   # Linux (chmod +x first) / macOS (see below)
Galtrader.ClientGui.exe myserver:6417   # graphical client (Windows; ./Galtrader.ClientGui on Linux)
Galtrader.Client.exe myserver:6417      # console client
```

The graphical client can also be started by double-clicking it; it then connects to
`localhost:6417`, and you can type another address in its Server box.

On a Mac, use the `osx-arm64` package for Apple silicon or `osx-x64` for an Intel Mac.
Before the first start, open Terminal in the package folder and run `sh macos-setup.sh`
once. It makes the two programs executable, removes the quarantine flag that macOS puts
on downloaded files and applies the ad-hoc code signature that macOS requires. Then
start the server and client as on Linux:

```
sh macos-setup.sh
./Galtrader.Server
open "Galactic Trader.app"
```

`Galactic Trader.app` is the graphical client; it can also be dragged to the
Applications folder or the Dock once the setup script has run. The console client is
started with `./Galtrader.Client localhost:6417`. If macOS still reports that the
developer cannot be verified, open System Settings, Privacy & Security, and choose Open
Anyway.

### Using telnet instead of the client

```
telnet localhost 6417
```

The server switches a telnet client into character mode automatically. Box borders are
drawn with plain ASCII characters in this mode (the custom client gets proper line
drawing). If the screen ever gets garbled press **CTRL-W** to repaint it.

### Keys

| Key | Effect |
| --- | --- |
| RETURN | Enter a command or answer a prompt. Many prompts accept an empty RETURN as "cancel" or "default". |
| BACKSPACE / DEL | Delete the last character typed. |
| CTRL-W or CTRL-L | Repaint the whole screen. |
| CTRL and plus / minus / 0 | Graphical client only: larger, smaller, default text size. |
| CTRL-C | Emergency exit: your game is suspended at once and the save is locked for a while (see [CTRL-C](#ctrl-c)). Use `su` instead whenever you can. |
| Any key at `--More--` | Continue. |

Commands may be typed in upper or lower case.

---

## 2. Logging in

```
Galactic Trader v. 4.55  -  Multiuser TCP/IP edition
(c) Copyright 1989,1990,1991 by Stephan Meier.  All rights reserved.

Trader ID (3 or 4 letters/digits)>
```

Your **trader ID** is your identity in the galaxy. It is 3 or 4 letters or digits; a
3-character ID gets an `X` appended (the original did the same with short VMS usernames,
so `BOB` becomes `BOBX`). Other players see this ID on their scanners, in the police
report and as the sender of your ComLink messages. The IDs `GPHQ`, `GBNK`, `GONE`,
`SB-1`, `TMS1` and `0000` are reserved for the Galactic Police, the Bank and the game's
own ships.

* **First time with an ID**: the server asks `Register it? (y/n)`, then for a password
  (RETURN for none) and a confirmation. Nothing is echoed while you type a password.
* **Returning**: enter the password you registered. Five failures end the connection.
* **Already connected**: one ID can be logged in only once at a time.

After the login the server looks for your trader:

* **No trader yet**: a new career begins (next section).
* **In suspended animation**: `Successful revival from suspended animation.` You continue
  exactly where you suspended, on the surface of the same world. If you set a game
  password with the override mechanism you are asked for it; three wrong answers offer to
  delete the saved game.
* **Still "in the game"** (for example after a crash of your terminal): `Already in Game.
  Enter N for a newgame, S to SU current game.` Answer `S` to suspend the stranded trader
  so you can revive it next time, or `N` to abandon it and start over.

### CTRL-C

CTRL-C suspends your game immediately, wherever you are, but marks the save as locked.
While it is locked (about `ctrlclimit` ticks, 1000 by default) you cannot revive it:

```
Your save file is locked due to use of CTRL-C.  Note that
CTRL-C is *NOT* to be abused.
```

The lock expires by itself, or the server operator can clear it with the console command
`unlock ID`. A dropped network connection parks your trader the same way, but without the
lock.

---

## 3. Your first minutes

A new career opens with the title screen and credits, then:

```
Enter your name, Commander>
```

This is your **personal name** (up to 13 characters) shown in the status report, the
police report and the Hall of Fame. Next comes the letter from the government of your
home world granting your Trading Permit, and a reminder that the 200,000 credits you have
amassed are enough for a used Cobra class trader at list price.

You are then taken straight to the **used ship dealer** (see [Changing ship](#changing-ship)).
Pick a ship by number. The dealer names a price and invites an offer; you can haggle a
little, but a new trader with nothing to trade in has little leverage. Answer `y` to
`Buy it? (y/n)` and the ship is yours. You cannot leave the dealer without a ship
("Are you planning on trading in a bathtub or what?!?").

A sensible first session:

1. `p` to read about your world, `t` then `p` to see what it sells cheaply.
2. Buy a cargo that sells for more elsewhere. Food, textiles and minerals are safe
   choices; agricultural worlds sell food cheaply, industrial worlds want it.
3. `t` then `f` to fill your fuel tanks. Fuel is measured in light years.
4. `q` to leave the trading center, `j` to jump to a nearby world, `l` to land, sell.
5. Save up for a **Trading Computer** (cheap, remembers prices on every world you visit, even between sessions),
   an **Escape Capsule** (insurance against losing everything) and a better laser.

---

## 4. The screen

```
Pos: 0      Dir: 1    Energy: 100  Missiles: 3     Fuel: 10     Credits: 150        <- status line
┌──────────────────────────────────────────────────────────────────────────────┐
│                                                                              │
│  Trading window: menus, price lists, planet lists, reports (14 lines)        │
│                                                                              │
│                                              ┌── Planet Info ─────────────┐  │
│                                              │ Data on: ...               │  │
│                                              └────────────────────────────┘  │
└──────────────────────────────────────────────────────────────────────────────┘
Text window: narrative messages and results of your actions (5 lines)

MAIN>                                                        <- input line
                                                             <- error line (rings the bell)
```

* **Status line** (top, reverse video): your position above the planet (`Pos`, in units
  of 2000 km, 0 = on the surface), direction of travel (`Dir` 1 = towards the planet,
  -1 = away), energy, missiles, fuel (light years) and credits.
* **Trading window**: the bordered area where lists and menus appear. Long lists pause
  with `--More--`.
* **Planet Info**: a smaller bordered window pasted over the right side of the trading
  window when you ask about a world.
* **Text window**: five scrolling lines under the box for story text and the outcome of
  your commands.
* **Input line** with the prompt (`MAIN>`, `TRADE>`, `ACTION>` and so on).
* **Error line**: short complaints such as `Invalid Command - Enter '?' for help`,
  accompanied by the terminal bell.

When you are in space near a world the trading window is replaced by the **Scanner
Display** and the **Control panel**; see [Manual flight](#11-manual-flight-and-combat).

Everything is drawn once and only changed cells are sent to your terminal, so the game is
comfortable even over a slow link.

---

## 5. Main menu

The `MAIN>` prompt is the hub of the game. `?` or `help` lists the commands.

| Command | Where | What it does |
| --- | --- | --- |
| `b` | anywhere | **Broadcast** a message to every trader in the galaxy (optionally on a channel). |
| `ba` | on the ground | Visit the **Galactic Bank**. |
| `c` | anywhere | **Check status**: cargo, equipment, rank, legal status, ship data. |
| `j` | anywhere | **Jump** to another world through hyperspace. |
| `l` | in orbit | **Land** on the world you are orbiting. |
| `o` | anywhere | **Options**: toggle landing computer, automatic purchases, etc. |
| `p` | anywhere | **Planet** information about the current world. |
| `q` | anywhere | **Quit**: retire from trading for good (asks for confirmation). |
| `s` | anywhere | **Send** a ComLink message to one trader. |
| `su` | on the ground | **Suspend** your game and leave; revive it next time you log in. |
| `t` | on the ground | Visit the **trading center**. |
| `tu` | anywhere | **Tune** your two ComLink channels. |
| `w` | anywhere | **Who**: ask the Galactic Police for their report on all free traders. |

Commands that need you on the ground answer `You have to land to ...` when you are in
orbit. Incoming ComLink messages are shown whenever you reach a prompt.

### Check status (`c`)

The first page lists the cargo in your hold. After `--More--` you get:

```
----- Commander Tux ------
Rank:               Rookie
Kills:              0
Legal Status:       clean

------- Ship Status -------
Type:               Cobra Class free trader
Empty Cargo Space:  200 units
Jump Range:         10 light years
Maneuver Speed:     2000 km/s
Comlink1, Comlink2: 0, 0

Equipment mounted
 - Front Pulse Laser
```

### Who (`w`)

```
Galactic Police Status Report as of 14:32:07 GST
Trader ID       Commander       Legal Status     Rank       Kills      Planet
TUXX            Tux             clean            Rookie     0          EQUIPIT
BOBX            Bob             offender         Dangerous  7          ZARIBA
```

Only traders with a clean record receive the report. Anyone else is told to
`Surrender to the nearest Galactic Police ship immediately.`

---

## 6. Trading

`t` on the surface of a world opens the `TRADE>` menu. If the world is in turmoil the
trading center may be `closed by government order`; come back after a jump.

| Command | What it does |
| --- | --- |
| `p` | **Prices**: the official rates and the quantity each item is available in. |
| `b` | **Buy** cargo. |
| `s` | **Sell** cargo from your hold. |
| `f` | Buy **fuel**. |
| `e` | Buy **equipment** for your ship. |
| `u` | **Use** your trading computer (if fitted). |
| `x` | E**x**change your ship at the used ship dealer. |
| `c` | Check status. |
| `q` or RETURN | Leave the trading center. |

### Commodities

| # | Item | Unit | Base price | Notes |
| --- | --- | --- | --- | --- |
| 1 | food | tonne | 2 | Cheap on agricultural worlds. |
| 2 | slaves (*) | head | 20 | Illegal. |
| 3 | textiles | tonne | 8 | |
| 4 | minerals | tonne | 15 | Also mined from asteroids. |
| 5 | alloys | tonne | 20 | Needs tech level 4+ to be produced. |
| 6 | luxuries | tonne | 200 | |
| 7 | narcotics (*) | kilo | 150 | Illegal and risky. |
| 8 | computers | unit | 100 | Produced from tech level 8. |
| 9 | machinery | unit | 60 | Produced from tech level 7. |
| 10 | gold | kilo | 80 | Kept when you flush your hold or abandon ship. |

Prices differ from world to world according to trade class, technology and population,
and move with supply: if a world is flooded with an item (by you or by other traders) its
price drops towards half the base value and recovers slowly. Items marked `(*)` are
illegal; carrying them risks your legal status when you land and when the police board
you.

**Buying**: `Item to purchase>` then `Amount to purchase>`. The game tells you how many
you can afford and how much room you have (`Empty Cargo Space` in the status report).

**Selling**: `Item to sell>` then `Quantity to sell>`. You get the local price times the
quantity. Every sale pushes the local price down a little.

### Fuel (`f`)

Fuel is sold per light year and your tank holds your ship's jump range (10 LY for a
Cobra). A jump costs as many light years as the distance to the destination. The price
is between 1 and 5 credits per light year and is lowest on high-tech worlds. Option 4 in the [Options](#16-options) menu refuels
automatically whenever you land.

### Equipment (`e`)

The list shows what the local dealer stocks and at what price. Not every item is sold on
every world; high-tech worlds carry more. Buy by item number.

| # | Item | Typical used value | What it does |
| --- | --- | --- | --- |
| 1 / 2 | Front / Rear Pulse Laser | 300 | The basic weapon. Front fires with `f`, rear with `r`. |
| 3 / 4 | Front / Rear Beam Laser | 600 | Stronger. |
| 5 / 6 | Front / Rear Military Laser | 1200 / 1100 | Stronger still. Needs a hull with a military mount. |
| 7 | Escape Capsule | 400 | Lets you `ab`andon ship and includes ship destruction insurance. |
| 8 | Large Cargo hold | 300 | More cargo space. |
| 9 | Energy Bomb | 50 | Destroys everything in the vicinity, including you if you are unlucky. |
| 10 | Rear Mining Laser | 330 | Fire at asteroids to recover minerals or gold. |
| 11 | Energy Unit | 400 | Larger energy banks. |
| 12 | Extra Missile Rack | 100 | Room for more missiles. |
| 13 | Missile | 5 each (50 to buy) | Homing Demon Mark II missiles, fired with `m`. |
| 14 | Front Excimer Laser | 2300 | Very powerful; needs an Excimer mount. |
| 15 | Multi-Fire Racks | 3100 | Fire several missiles in one turn. |
| 16 | Long Range Scanner | 2900 | See ships farther away. |
| 17 | Front X-Ray Laser | 5300 | The heaviest laser. |
| 18 | Energy Bomb Shield | 1130 | Survive somebody else's energy bomb. |
| 19 | ECM System | 1540 | Destroys incoming missiles while on (`ec`). Costs 2 energy per turn. |
| 20 | LSJ System | 2300 | Makes you hard to track; police mostly ignore you while it is on (`ls`). 4 energy per turn. |
| 21 | Cloaking Device | 3600 | Makes you invisible to the others (`cl`). 3 energy per turn. |
| 22 | Fire-Control Comp. | 7500 | Allows two combat actions per turn instead of one. |
| 23 | Trading Computer | 60 | Records prices on every world you land on. |
| 24 | Sand Blaster | 750 | Lays a sand cloud that soaks up laser fire (`sa`). |

Only one laser fits at the front and one at the rear. Buying a better one gives you a
rebate for the old one. Small hulls cannot carry the heavier lasers (`You can't fit that
laser on a ...`). Missiles are bought in quantity (`Number of missiles to purchase>`) up
to the capacity of your racks. Equipment lost in combat (`... DESTROYED!`) is simply gone.

### The trading computer (`u`)

Once fitted, the computer updates its records every time you land. It keeps a running
average of the prices it has seen on each world, with the number of landings that went
into it shown as "Samples". Prices on a world are regenerated around each commodity's
base price whenever a world is visited afresh, so the figures are estimates. The table
is saved with your trader when you suspend, disconnect or are parked by a server
shutdown, and is restored when you are revived. It survives changing ship; it is only
lost when you die or retire. Its `QUERY COMPUTER>` menu:

| Command | What it does |
| --- | --- |
| `pl` | List the worlds the computer has data on. |
| `p` | Estimated prices for a world you name. |
| `i` | Prices for one commodity on all known worlds, with the best place to buy and the best place to sell. |
| `q` | Back to the trade menu. |

### Changing ship (`x`)

The dealer first values your current ship and its optional equipment (equipment from item
7 upwards counts; lasers do not), then lists the hulls for sale locally:

```
Ship                                  Cost    Energy  Cargo   Laser   Missiles
2  Cobra Class free trader            200000  100     200     Pulse   3
3  Python class transport             200000  95      350     Pulse   2
```

* **Cost** is the dealer's list price; what you pay is the list price minus your trade-in
  and equipment value.
* **Energy** is the size of your shields/life support; running out of energy kills you.
* **Cargo** is the hold size, **Laser** the heaviest laser class the hull can mount,
  **Missiles** the standard rack size.

Enter a ship number, then an offer at `Your Offer> (0 to abort)`. The dealer either
accepts, counters, or loses interest if you insult him. Haggling works better when you
have something to trade in. Damage on your old ship costs a surcharge; cargo that does not
fit in the new hold has to be sold first (excess gold is dumped). After the purchase your
lasers move over if the new hull can mount them.

Ships for sale (not every world stocks every hull; some are rare):

| Ship | List price | Energy | Cargo | Laser mount | Missiles | Range (LY) | Speed (km/s) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Cobra Class free trader | 200,000 | 100 | 200 | Pulse | 3 | 10 | 2000 |
| Python class transport | 200,000 | 95 | 350 | Pulse | 2 | 12 | 1500 |
| Adder class fighter | 200,500 | 50 | 50 | Beam | 4 | 8 | 2500 |
| Ophidion class scout ship | 204,000 | 110 | 100 | Beam | 4 | 15 | 3000 |
| Asp class luxury yacht | 205,000 | 120 | 150 | Beam | 3 | 10 | 2000 |
| Krait class fighter | 199,950 | 30 | 50 | Military | 4 | 7 | 2500 |
| Fer de Lance | 400,000 | 150 | 130 | Military | 4 | 12 | 2500 |
| Boa Class Bounty Hunter | 225,000 | 135 | 400 | Beam | 3 | 12 | 2500 |
| Viper class GalPol ship | 200,000 | 70 | 50 | Beam | 3 | 8 | 2000 |
| Imperial Destroyer | 450,000 | 200 | 170 | Military | 5 | 12 | 2000 |
| Imperial Cruiser | 1,200,000 | 300 | 400 | Excimer | 6 | 13 | 2500 |
| Exploration ship | 2,200,000 | 340 | 200 | Excimer | 8 | 14 | 3000 |
| Yugo class Rescue ship | 195,000 | 15 | 8 | Pulse | 1 | 5 | 1500 |

The Yugo is what you get when you are revived without a ship; dealers are reluctant to
take it in trade. The ship's **reliability** (not shown) governs how often it misjumps and
falls with age.

---

## 7. The Galactic Bank

`ba` on the ground. Not every world has a branch (`Banking facilities not available on
...`), and a branch can be temporarily closed.

```
Welcome to the local branch of the Galactic Bank.

1) Request a Loan.
2) Repay a Loan.
3) ComLink credits transfer.
Select option (0 to exit.)
```

* **Loans** are granted only to clean traders without an existing debt, and only for
  amounts up to roughly twice your current credits. Interest of 20 to 29 percent is added
  on every jump, and `The principal and interest are due after 5 jumps.` The bank
  (`GBNK`) sends a ComLink reminder when the loan falls due. An unpaid loan turns your
  account over to the police (you become a `mild offender`, and the police fine you double
  the debt when they board you); more than ten jumps overdue makes you an `offender`.
  Only one application per world visit: a rejected or approved request cannot be repeated
  until you have jumped.
* **Repay** any amount up to the debt.
* **Transfer** credits to another trader who is in the game. You need at least five jumps
  behind you, cannot send more than your credits minus your debt, and amounts above
  1,000,000 need Federation approval (which you will not get). The bank keeps 10% as
  transaction charges. The recipient gets a `GALACTIC BANK TRANSACTION NOTICE` at their
  next prompt.

---

## 8. Worlds

`p` opens the Planet Info window:

```
Data on:         EQUIPIT

Classification:  Federation
Galactic Coords. Ring:38 Ray:73
Population:      6 Billion
Government:
  Representative Democracy.
Law Level:
  Energy weapons prohibited
Trade Class:
  Industrial
Technical Level:
  Nuclear Age
```

* **Classification (zone)**: `Federation` worlds are policed and safe. `Independent`
  worlds have little police. `Unclassified` worlds are unknown territory; `War Zone`
  worlds are full of fleet ships that shoot at outlaws; on `Alien` worlds your permit is
  not recognised and Thargoids are at home. The police send a warning over the ComLink
  when you jump into a dangerous zone.
* **Ring and Ray**: polar coordinates of the world in the galaxy (distance from the centre
  and angle). The jump list shows the same numbers.
* **Population** sets how much a market can absorb before prices fall.
* **Trade class** and **technical level** decide what is cheap, what is produced and what
  the spaceport can offer. Low-tech worlds have primitive spaceports whose recharging
  units may be out of order and sell little equipment; high-tech worlds have everything.

---

## 9. Jumping

`j` lists the worlds within your current fuel range:

```
World          Distance    Ring   Ray      Zone
ZARIBA         4           41     70       Federation
ONSOR          9           36     82       Independent
```

Enter the world's name at `World to jump to>` (RETURN cancels). The jump burns one light
year of fuel per light year of distance. If no world is listed the screen tells you why:
buy fuel (`t`, then `f`) or buy a ship with a longer range (`t`, then `x`).

```
===== ENGAGING HYPERSPACE DRIVE =====
HYPERDRIVE ACTIVATION INITIATING: 3 ... 2 ... 1
===== HYPERSPACE DRIVE ENGAGED =====
Jump completed - You are orbiting ZARIBA.
```

Things that can go wrong:

* **Misjump** (`Your ship shakes and jerks wildly`): you arrive at a random world. The
  chance depends on the reliability of your ship and grows as it ages.
* **Reactor overload**: when you jump from space with a shut-down ionization reactor
  (after a combat jump, see below) the abort sequence may or may not stabilise it.
* **Thargoids**: the longer your career, the more Thargoid activity the police report on
  arrival.

After the jump you are in **orbit** somewhere between 10,000 and 32,000 km above the
world (`Pos` 5 to 16 on the status line), the Planet Info window opens and the bank adds
the interest to any loan. Each jump also counts
as one move for loan deadlines and Thargoid warnings.

---

## 10. Landing

`l` from orbit. With the **Landing Computer** on (option 3, the default) the ship descends
automatically and you only take the controls if something significant shows up on the
scanner (`===== Ship detected nearby - Switching to manual =====`). Options 1 and 2 let
the computer ignore police ships and asteroids, so routine landings are not interrupted.
With the landing computer off you fly every step yourself.

On the ground:

```
===== Landing completed successfully =====
You arrive at a modest, but well-maintained spaceport.
You recharge your energy unit to maximum capacity.
Refueling performed. Cost: 70 Credits.
```

* Energy is recharged for free (except on very primitive worlds, where the recharging
  unit is sometimes out of service).
* If option 4 or 5 is on, fuel and missiles are bought automatically (each purchase has a
  10-credit service charge).
* Landing with slaves or narcotics aboard can get you noticed: a clean trader becomes a
  `mild offender` with 30% probability.
* The trading computer, if fitted, records the local prices.

---

## 11. Manual flight and combat

Whenever a ship is near you in space, or when you land without the landing computer, the
game switches to the `ACTION>` prompt and shows the scanner:

```
┌─ Scanner Display ───────────────────────────────────────┐ ┌─ Control ────────┐
│1: Viper class GalPol ship (GP1 )       +24000 km        │ │CONDTION:    GRE  │
│2: Cobra Class free trader (BOBX)       -6000 km  *      │ │LANDING COMP: OFF │
│3: Adder class fighter (S3 7)           +2000 km  *      │ │DAMAGE REPORT:    │
│4: Asteroid (-   )                      -40000 km        │ │Ship undamaged.   │
│                                                         │ │                  │
│                                                         │ │PLANET: ZARIBA    │
│                                                         │ │RING:   41        │
│                                                         │ │RAY:    70        │
│                                                         │ │CLOAK:  OFF       │
│                                                         │ │LSJ:    OFF       │
│                                                         │ │ECM:    OFF       │
└─────────────────────────────────────────────────────────┘ └──────────────────┘
```

Each scanner line shows the ship's **target number** (use it when firing), its type, the
four-letter ID in brackets, the distance in km with `+` for ships between you and the
planet or `-` for ships behind you, `*` when the ship intends to attack you and `Ab` when
it has been abandoned. Players appear with their trader ID; computer ships carry labels
such as `GP1` (police), `TH2` (Thargoid), `TMS1` (Thargoid Mothership), `SB-1` (Starbase)
and `S3 7` (other ships). Ships beyond your scanner range only produce
`Ship(s) further than ... km detected.`; a Long Range Scanner extends the range. Space is
one-dimensional: everyone sits on the line between orbit and the surface (position 0),
and a ship is "directly above you" when it has the same position.

The Control panel shows the alert **condition** (`GRE`, `YEL`, `RED`), the landing
computer state, a damage report derived from your remaining energy
(`Ship undamaged.`, `Minor energy loss.`, `Major energy loss.`, `ENERGY LOW.`,
`ENERGY FAILING`), the world and its coordinates, and whether cloak, LSJ and ECM are on.

### Turns

Every `ACTION>` line is one turn. Afterwards every other ship moves, fires or flees, and
the scanner is redrawn. You may put **several commands on one line** (`d f`, `a m`) within
these limits:

* Commands are **move** actions, **combat** actions or **free** actions.
* Without a Fire-Control Computer you get **one** move or combat action per turn.
* With a Fire-Control Computer you get up to **two combat actions and one move** per turn.
* Free actions (status, planet info, messages, options, redisplay, help) are unlimited.

### Commands

| Command | Type | What it does |
| --- | --- | --- |
| `a` or `+` | move | **Ahead full**: advance in your direction at your drive's top speed. |
| `ah` | move | **Ahead slow**: advance a distance you choose. |
| `t`, `st` or `-` | move | **Turn**: stop and swing the ship through 180 degrees. |
| `d` | move | **Dodge**: evasive action that makes you harder to hit this turn. |
| `j` | move | **Combat jump**: restart the ionization reactor and jump away. Risky: the reactor may refuse, or explode and vaporise you. |
| `bo` | move | **Board** an abandoned ship (`Ab` on the scanner) or dock at a Federation Starbase directly above you. |
| `fl` | move | **Flush** the cargo hold: dump everything except gold (handy when the police close in). |
| `ab` | move | **Abandon ship** in your escape capsule. |
| `f` | combat | Fire the **forward** laser at a target you choose. |
| `r` | combat | Fire the **rear** laser (or the mining laser at an asteroid). |
| `m` | combat | Fire a **missile**; with Multi-Fire Racks several at once. |
| `e` | combat | Detonate an **energy bomb**. |
| `sa` | combat | Discharge the **sand blaster**. |
| `ec` | combat | Toggle **ECM**. |
| `cl` | combat | Toggle the **cloaking device**. |
| `ls` | combat | Toggle the **LSJ system**. |
| `c` | free | Check status. |
| `o` | free | Options. |
| `s`, `b` | free | Send or broadcast a ComLink message. |
| `re` | free | Redisplay the scanner. |
| `?` or `help` | free | Command list. |

### Weapons and defence

* **Lasers** have a range. Pick the target number at `Number of target ship>`; `0` aborts.
  Hits show as `a red flash on ... hull`; a destroyed ship `becomes a huge fireball`.
  Firing the laser costs energy, and firing with your last energy switches off life
  support. The atmosphere disperses laser fire near the surface. You cannot target a sand
  cloud.
* **Missiles** need a target lock (`Target ship>`). They fly towards the target over the
  following turns and can be shot down by the target's ECM. A hit does massive damage.
  Other players see `INCOMING MISSILE detected from ...` on their screens.
* **Incoming missiles**: turn ECM on (`ec`) and it will try to destroy them
  (`ECM frequency lock on achieved - Missile DESTROYED.`). Dodging also helps.
* **Energy bomb**: after `PROCEED? (Y/N)` everything nearby is vaporised and you gain a
  tenth of the normal score for each ship. Without an Energy Bomb Shield the blast can
  turn on you; using one anywhere except an Unclassified or Alien world makes you an
  `outlaw`, and using it against a Federation Starbase is a very bad idea.
* **Cloak, LSJ, ECM** drain energy every turn they are on (3, 4 and 2 units by default)
  and switch themselves off when the energy runs low. The cloak hides you from other
  ships; the LSJ keeps most police off your back.
* **Sand blaster** lays a `Sand Cloud` that appears on the scanner and absorbs laser fire.

### Energy and damage

Energy is shield, hull and life support in one. Laser hits, missile hits and your own
weapons and systems consume it; the damage report on the Control panel tracks it. At zero
you are dead. Some hits also destroy a piece of equipment, spill cargo into space or
knock out missiles. Energy is restored when you land (or dock at a starbase).

### Boarding, salvage and starbases

* A ship whose crew abandoned it shows `Ab` on the scanner. Move to the same position and
  `bo`ard it to loot the cargo hold and sometimes find working equipment to install.
  Fire may have consumed the hold. Wrecks break up when you uncouple.
* A **Federation Starbase** can be boarded when it is directly above you and not on
  alert: for a fee it recharges your energy and replenishes missiles
  (`Service Fee: CR 1000`). Anyone with a record is first offered a clean one; the price
  starts at about 1,000 credits for a mild offender and rises steeply with each level, and
  if you cannot or will not pay you are thrown off the base.
* **Asteroids** can be shot with a Rear Mining Laser to yield minerals or, with luck,
  gold.

### Abandoning ship

`ab` works only with an Escape Capsule. You lose the ship and everything in it except your
gold and your credits. Insurance pays the replacement cost of the hull (not the
equipment) and you choose a new ship at the dealer, unless the loss happened in a war
zone, by nuclear hazard or sabotage, in which case clause C.4 of your policy applies and
you pay yourself. Escaping over an Alien world is fatal.

---

## 12. Ships you will meet

| Ship | Behaviour |
| --- | --- |
| Viper class GalPol ship, GalPol Commando ship | The **police**. They board traders to look for slaves and narcotics and collect fines, warn offenders and hunt fugitives and outlaws. Commandos are launched from starbases. |
| Adder, Krait, Fer de Lance, Boa, Heavy Battle Carrier | **Pirates** and bounty hunters. They attack when they think they can win and run when they cannot. |
| Cobra, Python, Asp | Fellow **traders**, usually harmless unless provoked. |
| Ophidion, Exploration ship | **Scouts**; curious but rarely aggressive. |
| Thargoid ship, Thargoid Mothership | **Aliens**. Always hostile, never retreat. Motherships launch fighters. |
| Imperial Destroyer, Cruiser, Battlestar | The **Galactic Fleet**. Patrols war zones; hostile to outlaws. Shooting at them makes you an outlaw instantly. |
| Federation Starbase | Huge and well armed. Dock to recharge or clear your record. |
| Death Star | Avoid. |
| Asteroid | Mine it, or steer around it. |
| Yugo class Rescue ship | What you fly when you have nothing else. |

Destroying a ship adds its energy rating to your score (and one to your kills), so bigger
prey is worth more. Other players appear with their trader ID and fight with the same
rules as you; see [Playing with others](#18-playing-with-others).

---

## 13. Legal status and the police

Your record has five levels: **clean**, **mild offender**, **offender**, **fugitive**,
**outlaw**.

| You become ... | when |
| --- | --- |
| mild offender | you land with slaves or narcotics aboard and get noticed, or a loan falls due unpaid (the bank turns your account over to the police). |
| offender | a loan is more than ten jumps overdue, or you refuse a police boarding request. |
| fugitive | you fire a laser or missile at a police ship, or at any ship that was not attacking you. |
| outlaw | you fire at a Galactic Fleet ship (Destroyer, Cruiser, Battlestar) or any other capital ship that was not attacking you, or detonate an energy bomb anywhere except an Unclassified or Alien world. |

Consequences:

* Anyone with a record is refused the police report (`w`) and gets the attention of
  every police ship they meet. Fugitives and outlaws are attacked on sight by the police,
  and fleet ships in war zones hunt outlaws.
* A police ship that catches up with a mild offender sends a ComLink demand to surrender
  the cargo. Reply with a message starting with `a` to accept boarding (your record is
  cleared once they are done) or `r` to refuse (you become an offender and they attack).
* When a Viper **boards** you, slaves are confiscated, narcotics destroyed, overdue loans
  fined double and a fine is charged for known offences. Afterwards a mild offender is
  clean again.
* A Federation Starbase will sell you a clean record for a price that grows steeply with
  your record.
* Carrying illegal goods is only a problem if you get caught. Flushing the hold (`fl`)
  before the police arrive is a time-honoured tradition.

---

## 14. Score and rank

Your **score** is the sum of the energy ratings of the ships you destroyed (a Cobra is
worth 100, a Thargoid 250, a Mothership 850). Your **rank** follows your score:

| Rank | Points | Rank | Points |
| --- | --- | --- | --- |
| Rookie | 0 | ELITE | 12,000 |
| Novice | 250 | MASTER | 30,000 |
| Average | 800 | SUPREME | 60,000 |
| Dangerous | 2,000 | ULTIMATE | 150,000 |
| Deadly | 5,000 | GAL GOD | 500,000 |

When your career ends the game shows ships destroyed, final score, final rank and final
assets (credits plus the value of your ship and cargo). If your score beats one of the ten
entries in the **Galactic Hall of Fame** you take its place. The hall of fame lists
commander, score, rank, kills and assets and is kept by the server across galaxies.

---

## 15. The ComLink

Every trader has a ComLink. Messages are delivered the next time the recipient reaches a
prompt and appear in the text window as `SSSS: text`, where `SSSS` is the sender's trader
ID (`GPHQ` for the police, `GBNK` for the bank).

* **Send** (`s`): `SEND TO>` a trader ID (the last recipient is offered as the default),
  then `MESSAGE>`. The recipient must be in the game. In space you can also address a
  computer-controlled ship on your scanner by its label; some of them answer.
* **Broadcast** (`b`): `CHANNEL (RETURN for public)>` then `MESSAGE>`. A public
  broadcast reaches everyone; a channel number from 1 to 99 reaches only traders who have
  tuned one of their two ComLink channels to it.
* **Tune** (`tu`): set `Channel 1` and `Channel 2` (RETURN keeps the current value).
  Your settings appear in the status report.
* Sending `who` to `GPHQ` is the same as the `w` command. Anything else sent to `GPHQ`
  earns `Insufficient authorization - Get lost.` and, for repeat offenders, a worse legal
  status. The `%%` and `@` characters are reserved by the protocol and cannot be sent.

The ComLink also carries **event notices** from other players at the same world: laser
and missile attacks (`LASER ATTACK!  Attacking ship: BOBX.`), energy bomb launches,
abandon-ship notices and bank transfers.

---

## 16. Options

`o` from the main menu or in manual flight:

```
             Toggle Controls

1) Ignore Police on Landing          OFF
2) Ignore Asteroids on Landing       OFF
3) Landing Computer                  ON
4) Automatic Fuel Purchase           OFF
5) Automatic Missile Purchase        OFF
6) Save Options settings
```

Enter a number to toggle it; RETURN leaves the menu. Options 1 and 2 stop the landing
computer from handing control to you for police ships or asteroids. Option 3 turns the
landing computer itself off. Options 4 and 5 fill your tanks and racks when you land, as
long as you can afford it. Option 6 saves the settings on the server under your trader ID,
so they are restored at your next login.

---

## 17. Suspending, retiring and dying

* **Suspend** (`su`, on the ground): `Entering suspended animation... Suspension
  completed.` Your trader is stored on the server and the connection closes. Log in with
  the same ID to be revived on the same world with ship, cargo, credits and debt intact.
  Everyone else sees `XXXX has entered suspended animation.` Traders left in space by a
  dropped connection are parked the same way.
* **Retire** (`q`): after `REALLY QUIT? (Y/N)` the game ends with the final tally and the
  Hall of Fame, and the police announce your retirement to everyone. This is permanent;
  the trader ID can start a new career afterwards.
* **Dying**: running out of energy, a reactor explosion, an energy bomb, a Thargoid
  capture after abandoning ship. `REST IN PEACE COMMANDER ...`, then the final tally and
  the Hall of Fame (`even death is a small price to pay for 1st place`).
* A trader that stays suspended with a loan running may find the debt has grown, and a
  trader suspended with negative energy has `DIED in suspended animation`.

Stale traders who left the game without suspending expire after `timelimit` minutes
(15 by default) and are removed from the galaxy by the other players' sessions.

---

## 18. Playing with others

All connections to one server share one galaxy: the same worlds, the same markets, the
same Hall of Fame.

* Traders at the same world share its market. Selling a hold full of food drops the food
  price for everyone who lands after you.
* Traders in orbit or on approach to the same world see each other on the **scanner**
  with their trader IDs, can message each other and can fight. Lasers, missiles and
  energy bombs against another player are reported on both screens; a missile hit
  `shakes` the victim's ship. Attacking a player has the same legal consequences as
  attacking a computer trader.
* The bank's **ComLink credits transfer** moves money between players.
* **Broadcasts** and channel chatter reach every connected trader; private `send` needs
  the target to be in the game (not suspended).
* The `w` report lists everyone in the game, their legal status, rank, kills and world.
* The server operator can see who is connected and can create a fresh galaxy with `bang`
  when nobody is playing. A new galaxy keeps the Hall of Fame and registered IDs.

---

## 19. Running a server

### Command line

```
Galtrader.Server [--config galtrader.conf] [--port N] [--data dir] [--bang]
```

| Option | Meaning |
| --- | --- |
| `--config file` | Configuration file to use. By default the server looks for `galtrader.conf` next to the executable and in the parent folders. |
| `--port N` | Listen on port N instead of the configured `telnet_port`. |
| `--data dir` | Folder for `galaxy.json` and the log instead of the configured `base_dir`. |
| `--bang` | Destroy the stored galaxy and create a new one at start-up. |

### Console commands

While running, the server reads commands at its own `GALSERVER>` prompt:

| Command | What it does |
| --- | --- |
| `who` | Connected sessions: remote address, trader ID, name, in game or not, since when. |
| `players` | Traders currently in the game with world, credits, score and legal status. |
| `saves` | Traders in suspended animation; `LOCKED (CTRL-C)` marks a lockout. |
| `scores` | The Hall of Fame. |
| `planets` | All worlds with zone, tech, population, law, government, trade class and coordinates. |
| `save` | Write `galaxy.json` now. |
| `bang` | Recreate the galaxy. Refused while anyone is playing; asks for confirmation. |
| `unlock ID` | Clear a CTRL-C lockout on a suspended trader. |
| `quit` | Save and stop the server. |

Players are also parked automatically when the server stops; on the next start they are
told they were revived from suspended animation.

### galtrader.conf

The file uses the original `key : value` format.

| Key | Default | Meaning |
| --- | --- | --- |
| `telnet_port` | 6417 | TCP port to listen on. |
| `base_dir` | data | Where `galaxy.json`, the log and crash dumps live (relative to the conf file). |
| `log_file` | galtrader.log | Log file name inside `base_dir`. |
| `security_level` | low | `low`: super user mode, override password and debug toggle available. `medium`: super user mode only. `high`: none. |
| `numplanets` | 100 | Worlds created by the Big Bang (up to 200). |
| `superusermode`, `policemode`, `overridemode` | | Secret phrases for testing modes, sent to `GPHQ` or typed at the override prompt. Change them before letting strangers in. |
| `maxplayers` | 16 | Maximum traders in the game at once. |
| `startmoney` | 200150 | Credits a new trader starts with. |
| `timelimit` | 15 | Minutes after which an idle trader is considered gone. |
| `ctrlclimit` | 1000 | Duration of the CTRL-C lockout, in VMS-style ticks. |
| `ECM_COST`, `LSJ_COST`, `CLOAK_COST` | 2, 4, 3 | Energy per turn while the system is on. |
| `lock_wait_seconds` | 60 | How long a session waits for a busy record before giving up. |
| `save_interval_seconds` | 15 | Autosave interval for `galaxy.json`. |
| `difficulty` | normal | Preset: `easy`, `normal` (the original game) or `hard`. See below. |
| `encounter_rate` | 100 | Percent of the original chance that pirates, traders and exotic ships are waiting when you arrive, and of the size of war-zone battles. |
| `thargoid_rate` | 100 | Percent of the original number of Thargoids. `0` removes them. |
| `pirate_aggression` | 100 | Percent of the original chance that a pirate, trader or scout decides to attack you rather than ignore or avoid you. |
| `safe_jumps` | 0 | A new trader's first N jumps meet no hostile ships. Police, starbases and asteroids still appear. |

### Difficulty

The original game has no difficulty setting. This port adds one, chosen by the server
operator in `galtrader.conf`; it applies to every trader and is read when the server
starts, so restart the server after changing it. The startup log shows the values in
effect.

| Preset | `encounter_rate` | `thargoid_rate` | `pirate_aggression` | `safe_jumps` |
| --- | --- | --- | --- | --- |
| `easy` | 60 | 50 | 60 | 5 |
| `normal` | 100 | 100 | 100 | 0 |
| `hard` | 150 | 150 | 130 | 0 |

Give any of the four keys after `difficulty` to override that part of the preset. The
percentages run from 0 to 500. For a quiet trading game try:

```
difficulty : easy
thargoid_rate : 0
safe_jumps : 10
```

What the settings do not change: police and starbases (your legal status decides how
they treat you), asteroids, the Galactic Fleet, the loan rules, prices and the
hazards of landing. Thargoid warning messages still arrive on schedule even when
`thargoid_rate` is 0.

### Data files

`data/galaxy.json` holds the worlds, traders in the game, suspended traders, Hall of
Fame, registered IDs (passwords are stored as salted hashes) and saved option toggles. It
is written atomically every `save_interval_seconds` when something changed and at
shutdown; copy it to back up a galaxy. `data/galtrader.log` records logins, purchases,
jumps, landings, kills, game overs and errors.

When loading a galaxy saved by an older version the server checks that every world can
be reached from every other world within Cobra range (10 light years) and moves isolated
worlds into range, logging how many it moved.

### Firewall and remote play

Open the TCP port (6417 by default) on the server machine. The protocol is plain TCP with
telnet negotiation and ANSI output; no encryption is involved, so run it on a trusted
network or behind an SSH tunnel.

---

## 20. Troubleshooting

| Symptom | What to do |
| --- | --- |
| `Cannot connect to host:port` | The server is not running, or the port is blocked. Start `Galtrader.Server` first, check `--port`, open the firewall. |
| The screen is garbled or half drawn | Press CTRL-W (or CTRL-L). Make sure the window is at least 80x24. |
| Boxes are drawn with `+`, `-` and `|` | You are using telnet; the custom client draws real lines. |
| `That trader is already connected from another terminal.` | Your previous connection is still alive on the server. Wait a moment or ask the operator to check `who`. |
| `Your save file is locked due to use of CTRL-C.` | Wait for the lockout to expire or ask the operator for `unlock ID`. |
| `No worlds within ... light years` on the jump screen | Buy fuel (`t`, `f`). If your tanks are full you need a ship with a longer range (`t`, `x`). |
| `You have to land to trade.` | You are in orbit; use `l` first. |
| `You're already on the planetary surface.` | You cannot land twice; `j` to leave. |
| `Trading computer not fitted.` | Buy one with `t`, `e` (item 23). |
| `The trading center is closed by government order.` | The world is in turmoil; jump away and come back later. |
| Messages appear in the middle of what I was typing | ComLink messages are delivered at every prompt; finish or RETURN and read the text window. |
| The server says `Cannot listen on port` | Another program uses the port; pick another with `--port` or in `galtrader.conf`. |
| The graphical client shows `Cannot connect to ...` | Same causes as the first row. Fix the address in the Server box and click Connect. |
| Typing does nothing in the graphical client | Click inside the black game area to give it the keyboard; the cursor becomes a filled block. |
| The graphical client does not start on Linux | Install the desktop libraries `libx11-6`, `libice6`, `libsm6` and `fontconfig` (names from Debian/Ubuntu), or run it from a desktop session rather than a bare console or SSH. |
| Pirates and Thargoids kill me every few jumps | Ask the server operator to set `difficulty : easy`, or `thargoid_rate` and `safe_jumps`, in `galtrader.conf` (section 19). Stay clean, fit an escape capsule and prefer high-law worlds in zone 5 or above. |

---

## 21. Quick reference

```
MAIN>    b broadcast   ba bank      c status     j jump     l land     o options
         p planet      q quit       s send       su suspend t trade    tu tune   w who

TRADE>   b buy  s sell  p prices  f fuel  e equipment  u computer  x exchange ship  q quit
COMP>    pl planets  p prices of a planet  i item across planets  q quit

ACTION>  move:    a/+ ahead full   ah ahead slow   t/st/- turn   d dodge   j combat jump
                  bo board         fl flush hold   ab abandon ship
         combat:  f forward laser  r rear laser    m missile     e energy bomb
                  sa sand          ec ECM          cl cloak      ls LSJ
         free:    c status  o options  s send  b broadcast  re redisplay  ? help
         One move or combat action per turn; with a Fire-Control Computer
         two combat actions plus one move.  Several commands fit on one line.

Keys:    CTRL-W / CTRL-L repaint      CTRL-C emergency suspend (locks the save)
```

Galactic Trader v4.55 is (c) 1989, 1990, 1991 by Stephan Meier. Original credits: Elias
Michaelides, Cam Haugen, Ben Lee, Mike Ahn, Hyung Paek and Sunil William Savkar.
