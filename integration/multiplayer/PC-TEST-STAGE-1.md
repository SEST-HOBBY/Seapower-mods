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

1. Copy A (host): start any mission with ships, let it load, press
   Ctrl+Shift+M, press **Host the battle I am in**.
2. Copy B (guest): start `Sea Power.exe` a second time. At the main menu press
   Ctrl+Shift+M, leave the address at `127.0.0.1`, press **Join**.
3. The guest's window counts the parts of the battle as they arrive, then the
   game loads the host's battle.
4. On the host, give a ship a new course and speed. On the guest, the same
   ship should turn and move the same way within about a second.

## What to look at

| Check | Expected |
| --- | --- |
| Guest's window after loading | "In <host>'s battle, seat 1. Units followed: N", N = the host's unit count |
| Ships on the guest's map | Same places and courses as on the host, moving smoothly |
| Host pauses | Guest's ships stop within a second |
| Host uses time compression | Guest's ships keep up |
| Guest quits | Host's window shows one player fewer within 20 seconds |

## Known limits of this build

- Guests give no orders. Weapons, aircraft launched after the join, damage
  and sinkings are not shown on the guest: stages 2 to 4.
- The guest's own game still runs its sensors and weapons locally; what its
  ships appear to shoot at is not real. Only positions are the host's.
- Campaign missions that keep a second save file are not supported yet.
- If Steam refuses a second copy of the game, the test needs a second PC:
  set `Open to the network = true` in
  `BepInEx\config\io.github.sest-hobby.mno-multiplayer.cfg` on the host and
  enter the host's address on the guest.

## Remove

Switch `MNO Multiplayer` off in Mods, delete the folder from StreamingAssets,
and delete `MNO-Multiplayer-Host.sav` and `MNO-Multiplayer-Guest.sav` from the
game's Saves folder.
