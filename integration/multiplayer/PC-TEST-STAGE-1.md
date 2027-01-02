# Stage 1 test: two copies of the game on one PC

What this proves: a guest can take a battle from a host across the network,
load it with the full MNO mod list, and see the host's units move.

Nothing in this test changes MNO, its Workshop folder or a save of yours. It
adds one folder to the game and two files to the Saves folder, all named below.

## Install (once)

1. Copy the folder `MNO Multiplayer` (holding `_info.ini`, `MNO.Multiplayer.dll`
   and `MNO.Multiplayer.Core.dll`) into
   `Sea Power\Sea Power_Data\StreamingAssets\`.
2. Start the game. In Mods, switch `MNO Multiplayer` on, anywhere in the order.
   Restart the game.
3. Check `BepInEx\LogOutput.log` for the line
   `MNO Multiplayer 0.1.0 ready, protocol 1`.

## Run

Run on the owner's PC on 31 December 2026: passed (see "Result" below).

1. Put a one-line file `steam_appid.txt` holding `1286220` beside
   `Sea Power.exe`. Without it Steam sends a second start back to the first
   copy. Remove it after the test.
2. Start `Sea Power.exe` twice from its folder. The second copy asks about a
   previous launch that did not finish loading: press Ignore.
3. Copy A (host): start any mission with ships, let it load, press
   Ctrl+Shift+H.
4. Copy B (guest): at the main menu press Ctrl+Shift+J. It joins the address
   in the config file (`127.0.0.1`).
5. The guest's game loads the host's battle and stops at the briefing: press
   Play there.
6. On the host, give a ship a new course and speed. On the guest, the same
   ship should turn and move the same way within about a second.
7. Ctrl+Shift+L leaves. Ctrl+Shift+M shows the state window; its buttons do
   not take clicks in this build, so use the keys. The log
   (`BepInEx\LogOutput.log`, second copy `LogOutput.log.1`) names each step.

## What to look at

| Check | Expected |
| --- | --- |
| Guest's window after loading | "In <host>'s battle, seat 1. Units followed: N", N = the host's unit count |
| Ships on the guest's map | Same places and courses as on the host, moving smoothly |
| Host pauses | Guest's ships stop within a second |
| Host uses time compression | Guest's ships keep up |
| Guest quits | Host's window shows one player fewer within 20 seconds |

## Result, 31 December 2026 (two copies, one PC, Southern Watch 01)

- Mod lists matched (215 mods, same digest); the battle (275 to 387 KB) went
  across in about a second; the guest loaded it at the host's clock time.
- Host log: "Player is in the battle", "Players joined: 1, in the battle: 1".
  Guest log: "In Player's battle, seat 1. Units followed: 15".
- Aircraft on the guest's map sat within 0.1 nm and 2 ft of the host's,
  stood still while the host paused, moved on when it ran, and jumped ahead
  after the host's time compression.
- Not seen: the 3D view, a leave by key inside a battle, a seat freed by a
  leave (only the 20 s timeout was seen).

## Known limits of this build

- Guests give no orders. Weapons, aircraft launched after the join, damage
  and sinkings are not shown on the guest: stages 2 to 4.
- The guest's own game still runs its sensors and weapons locally; what its
  ships appear to shoot at is not real. Only positions are the host's.
- Campaign missions that keep a second save file are not supported yet.
- The guest's clock runs by itself; only unit positions follow the host.
  The guest's contacts and sensor picture are its own.
- For a second PC: set `Open to the network = true` in
  `BepInEx\config\io.github.sest-hobby.mno-multiplayer.cfg` on the host and
  enter the host's address on the guest.

## Remove

Switch `MNO Multiplayer` off in Mods, delete the folder from StreamingAssets,
delete `steam_appid.txt`, and delete `MNO-Multiplayer-Host.sav` and `MNO-Multiplayer-Guest.sav` from the
game's Saves folder.
