# Unfired weapons and the Z-20 rotor search (IdleWeapons, ModRepeats)

For a large battle, best the saved "GCO battle 30 Dec 0214Z (lag)":

1. The log has "unfired weapons: called once in 32 steps while they are on their launchers (IdleWeapons=1)", and after
   the battle has run a few seconds "unfired weapons: about N left alone in each step of this battle" (N about 2,300).
2. Frames a second at 1x and 10x against the same battle with IdleWeapons=0 and ModRepeats=0. Before: 14 to 15 at 1x,
   4 to 6 at 10x.
3. Weapons still work: an air-to-air missile, a ship's missile from a vertical cell, a bomb and a torpedo each leave the
   launcher, fly and hit as before; multi-stage and cluster weapons still separate.
4. A Z-20 taking off still shows its spinning rotor discs (at the latest 35 seconds after it appears).

Expected from the profile of 30 Dec: about 10 ms a fixed step less at most (measured with the profiler on, which adds to it), about 4 ms a frame less, and
no pause of 46 to 184 ms every second. Not yet timed in the game.

IdleWeapons=0 or ModRepeats=0 in sest_runtime.ini turn them off.

## Run on 30 December 2026 (game beta 261216b, final compiler's build, the saved battle, a fresh game each time)

| | fix off | fix on |
|---|---|---|
| normal speed, steps a second | 15.0, 15.3 | 16.2, 15.8 |
| ten times speed, mission seconds a second | 1.38, 1.24, 1.35 | 1.55, 1.45, 1.58 |

The log had both lines, 2,288 weapons left alone. Weapons with the fix on, in two test missions: Harpoon, RIM-162 and
RIM-66 from destroyers, YJ-12B and C-602 from land launchers, AIM-120 from a Super Hornet, HQ-16 from a frigate, Mk 48
from a submarine, Mk 54 from an MH-60R, LT-2 from a JH-7A, GBU-75 and GBU-24 from Super Hornets, rockets: launched, flew and hit.
Point 4: two Z-20Js in flight show their spinning main and tail rotor discs (final build).

At normal speed the game runs at most one step of 33 ms a frame, so it keeps real time only from 30 frames a second on.

One error in the log of a loading mission, "Key already in the list" under `MissileSimulator.BuildFlyoutForTarget`, is not from this fix: it also came
in the profiling run before the fix was built. Euromod's MultiStageMissiles hooks that method, and the game calls it from several threads at once.
