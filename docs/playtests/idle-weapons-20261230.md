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
