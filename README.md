# Galactic Trader v4.55 for .NET

A port of **Gal-Trader** (Galactic Trader v4.55, Stephan Meier, Cornell University,
1987-1991) from VAX BASIC / OpenVMS to a Visual Studio solution. The game logic is
reproduced routine-for-routine, the SMG$ screen layout is recreated with an ANSI
renderer, and the shared RMS files that made the original multiuser are replaced by
an in-memory galaxy served over a simple TCP/IP service.

```
Galtrader.sln
├── src/Galtrader.Core      game logic, data tables, SMG-style display layer
├── src/Galtrader.Server    TCP service: hosts the galaxy, one game session per connection
├── src/Galtrader.Client    thin console terminal that connects to the server
├── src/Galtrader.ClientGui graphical client (Avalonia) for Windows, Linux and macOS
├── tests/Galtrader.Tests   xUnit smoke tests driven through a scripted terminal
├── doc/UserManual.md       player and operator manual
└── galtrader.conf          server configuration (same keys as the original)
```

Requirements: .NET 9 SDK (Visual Studio 2022 17.12 or later, or `dotnet` CLI).

New to the game? Read the [User Manual](doc/UserManual.md): it covers logging in, every
menu and command, trading, the bank, combat, the ComLink, running a server and
troubleshooting.

## Running

Run the commands below from the folder containing `Galtrader.sln`.

1. Start the server (it creates the galaxy on first run and listens on port 6417):

   ```bash
   dotnet run --project src/Galtrader.Server
   ```

   The server console accepts `who`, `players`, `saves`, `scores`, `planets`, `save`,
   `bang` (new galaxy), `unlock ID` and `quit`.

2. Start one client per player, on the same or another machine. The graphical client:

   ```bash
   dotnet run --project src/Galtrader.ClientGui -- localhost:6417
   ```

   or the console client:

   ```bash
   dotnet run --project src/Galtrader.Client -- localhost:6417
   ```

   Any telnet client works as well (`telnet localhost 6417`); the server switches it to
   character mode and falls back to ASCII borders. The screen is 80x24; use CTRL-W to
   repaint if the terminal gets garbled.

3. At the `Trader ID` prompt enter a 3 or 4 letter ID (3 letters get an `X` appended,
   exactly like the original did with VMS usernames). The first login registers the ID
   with a password; that replaces the VMS account check of the original.

### Linux, macOS and standalone builds

The code is portable .NET, so the same solution runs on Linux and macOS. With the .NET 9
SDK installed you can run it exactly as above (`dotnet run --project src/Galtrader.Server`).

To hand out binaries that need no .NET installation, publish self-contained single-file
packages. From Windows:

```powershell
.\publish.ps1 win-x64 linux-x64 osx-arm64 osx-x64
```

From Linux or macOS:

```bash
./publish.sh linux-x64 linux-arm64 osx-arm64 osx-x64
```

Each package lands in `publish/<runtime>/` with `Galtrader.Server`, `Galtrader.Client`,
`Galtrader.ClientGui` (on macOS wrapped as `Galactic Trader.app`), `galtrader.conf` and
this README (about 68 MB per executable, 95 MB for the graphical client). Supported
runtime identifiers: `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`,
`osx-arm64`.
Visual Studio users can instead right-click a project, choose Publish and pick the
`win-x64`, `linux-x64`, `osx-arm64` or `osx-x64` profile under `Properties/PublishProfiles`.

On the Linux machine:

```bash
chmod +x Galtrader.Server Galtrader.Client Galtrader.ClientGui
./Galtrader.Server              # or: ./Galtrader.Server --port 6417 --data /var/lib/galtrader
./Galtrader.ClientGui host:6417 # graphical client (needs a desktop session)
./Galtrader.Client host:6417    # console client
```

Any Linux terminal emulator works for the console client (80x24 or larger, UTF-8). The
graphical client needs an X11 or Wayland desktop with the usual `libX11`, `libICE`,
`libSM` and `fontconfig` libraries. The server needs only an open TCP port; players on
Windows, Linux or macOS can share one galaxy.

### Graphical client

`Galtrader.ClientGui` is an [Avalonia](https://avaloniaui.net/) application: one code
base that runs natively on Windows, Linux and macOS. It contains a small VT100 emulator
(`Galtrader.Core/Terminal/AnsiScreen.cs`, shared with the tests) that interprets the
same byte stream the console client prints, so both clients show identical screens. The
window has a server box with Connect/Disconnect, text size buttons (also CTRL plus/minus),
a Paste button that types the clipboard into the game, and a status line. Keys are
identical to the console client; CTRL-C is still the game's emergency exit.

### macOS

Use `osx-arm64` for Apple silicon (M1 and later) and `osx-x64` for Intel Macs. A package
built on Windows or Linux arrives without the execute bit, with the quarantine flag that
macOS puts on downloads, and without a code signature, which macOS requires on Apple
silicon. `macos-setup.sh`, copied into every macOS package, fixes all three with an
ad-hoc signature. In Terminal, in the package folder:

```bash
sh macos-setup.sh
./Galtrader.Server
open "Galactic Trader.app"          # graphical client
./Galtrader.Client localhost:6417   # console client
```

If Gatekeeper still shows "cannot be opened because the developer cannot be verified",
open System Settings > Privacy & Security and click Open Anyway, or run the two
commands the script uses by hand: `xattr -d com.apple.quarantine Galtrader.Server` and
`codesign --force --sign - Galtrader.Server`. Packages published on the Mac itself
(`./publish.sh osx-arm64`) are signed ad hoc by the .NET SDK and need no preparation.
Terminal.app and iTerm2 both work for the client; set the window to at least 80x24.

Game state lives in `data/galaxy.json` next to `galtrader.conf` (planets, traders in
game, suspended games, hall of fame, accounts, saved option toggles). It is written
every 15 seconds when changed and on shutdown.

## What the port keeps

* All menus and commands: MAIN (b, ba, c, j, l, o, p, q, s, su, t, tu, w, ?), TRADE
  (b, c, e, f, p, s, u, x, q), the trading computer (i, p, pl, q) and manual flight
  (a, ah, ab, bo, b, c, cl, d, e, ec, f, fl, j, ls, m, o, r, re, s, sa, t) including
  multi-command turns and the fire-control computer rule.
* The economy: planet generation, market prices and quantities, price decay with
  oversupply, equipment and fuel pricing, the used ship dealer with haggling and
  trade-in valuation, the bank (loans, interest, repayment, credit transfers).
* Space: hyperspace jumps with misjumps and reactor melt-downs, the scanner and control
  panel, landing computer, police, pirates, traders, Thargoids and motherships, fleets,
  starbases and their commandos, Death Stars, asteroids and mining, missiles and ECM,
  lasers, sand clouds, cloaking, LSJ, energy bombs, escape capsules, boarding wrecks,
  salvage and found equipment, legal status and police boarding, ranks, the hall of fame.
* Multiuser play exactly as the original did it: traders at the same planet share one
  "action record", comlink messages (`send`, `broadcast` with channels, `tune`), the
  `%%` event protocol for player-versus-player lasers, missiles, energy bombs, bank
  transfers and abandon-ship notices, the `who` police report, suspended animation and
  revival, CTRL-C auto-suspend with lockout, stale-player expiry, police mode and super
  user mode (controlled by `security_level`).
* The display: status bar, bordered trading window, text window, `--More--` paging,
  the reverse-video Scanner Display with the Control panel, the Planet Info window, the
  error line with bell, the title and hall of fame screens.

## Deliberate differences

* Identity: trader ID plus password instead of the VMS username / SYS$LOGIN check.
* Galaxy creation happens on the server (first start or the `bang` console command)
  instead of being offered to the first player to log in.
* The original scattered worlds at random, so a world could lie farther from every
  other world than a ship can jump, stranding anyone who started or misjumped there.
  The server now moves such worlds into range (at creation and when loading an older
  galaxy), new traders start on a world with at least two neighbours within Cobra
  range, and the jump screen says why when nothing is in range.
* A dropped connection parks the trader in suspended animation immediately (the
  original relied on the other players' `checktime` expiry, which still exists).
* Comlink messages are delivered while a trader waits at a prompt, not only when the
  main loop polls; the original required pressing RETURN first.
* Commands are accepted in either case. `st`, `-` (turn), `+` (ahead full) and
  `help` are accepted as aliases listed in the newer help files.
* The newer `help/*` texts are used; the manual help names the `(t)urn` command.
* Record locks are never held while waiting for input, so nobody is blocked by another
  player's `--More--`.
* A handful of source bugs were corrected where the intent was unambiguous: the
  `exist()` array is really cleared before missile targeting, laser damage uses the
  damage value when equipment is destroyed (`damange` typo), Thargoids never "wimp
  out" (`t(ship)` typo), the ship dealer fits the right laser for Excimer/X-ray ships,
  the first-in primary cargo is the largest stack, the found-equipment scanner
  extends the scan range like a purchased one, and the Adder's garbled DATA entry
  (rarity 200500, cost -500, so it was never for sale) reads rarity 5 and cost 200,500.
  Planet names are unique per galaxy.
* The trading computer's price table is saved with the trader and restored on revival
  from suspended animation. The original kept it in program memory, so it was lost at
  every logout.

## Configuration

`galtrader.conf` uses the original `key : value` format. Relevant keys: `telnet_port`,
`base_dir`, `log_file`, `security_level` (low/medium/high), `numplanets`,
`superusermode`, `policemode`, `overridemode`, `maxplayers`, `startmoney`, `timelimit`,
`ctrlclimit`, `ECM_COST`, `LSJ_COST`, `CLOAK_COST`, `lock_wait_seconds`,
`save_interval_seconds`. Command line: `--config file`, `--port N`, `--data dir`,
`--bang`.

### Difficulty

The original game has no difficulty setting; this port adds one to `galtrader.conf`.
`difficulty : easy | normal | hard` picks a preset (`normal` is the original game), and
four optional keys override it: `encounter_rate` (chance of pirates, traders and exotic
ships waiting at a world, and the size of war-zone battles), `thargoid_rate` (number of
Thargoids, 0 removes them), `pirate_aggression` (chance that a pirate, trader or scout
chooses to attack you) and `safe_jumps` (no hostile ships for a new trader's first N
jumps). The rates are percentages of the original values, 0 to 500. Settings are
server-wide and read at start-up; the server logs the effective values. Police,
starbases, asteroids, the Galactic Fleet, the loan rules and prices are unaffected.

## Tests

```bash
dotnet test
```

The tests drive complete sessions (new trader, buy a ship, jump, land or fight, retire;
suspend and revive; two traders exchanging comlink messages; disconnect handling)
through a scripted terminal and check the rendered screens. Set `GT_DUMP_SCREENS` to
a file path to capture every 80x24 screen the bot sees.
