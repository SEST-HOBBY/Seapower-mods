# Nuclear weapons, 26 December 2026

Owner, 26 December: "I want Nuke stuff icbm"; for GCO, on a card: "Locked until
the war escalates". Rules: "Nuclear weapons in GCO" and "Nuclear blasts in
battle" in `integration/beta-feature-parity/README.md`, yields in
`integration/nuclear-weapons/REVIEW.md`.

Tested in the cloud on Dynamic Campaign Mod 1.0.7 with its own campaign
simulation, stand-in units and an all-sea map. Nothing below has been seen in the
game. Both game versions need the first and the last part.

## 1. One battle

Copy `MNO nuclear blast check.ini` into the MNO item's `missions` folder for the
test and take it out afterwards. Passed on both game versions on 26 December with
DF-41 (Topol-M and Trident not fired); since then the depot moved from the sea to
the shore, the ships with it, the KJ-500 left and the targets are identified at
the start, which has not been loaded.

1. It opens; you hold DF-41, Topol-M, DF-26B (nuclear) and an Ohio.
2. Fire one DF-41 at the fuel depot. A mushroom cloud, not an ordinary explosion.
   The destroyers lie 1.5, 2.0, 2.5 and 4.0 nm off it, the blast reaches 2.4 nm:
   the nearest is hit hardest, the next less, the last two not at all.
3. The same after a restart with Topol-M (3.8 nm) and the Ohio's Trident (eight
   warheads, a cloud for each).
4. Frame rate at the explosion, and a freeze if any.
5. A nuclear missile shot down in flight: no mushroom cloud.
6. Log: "Nuclear blast installed: 37 nuclear rounds"; no "Nuclear blast stopped".

## 1b. RS-28 Sarmat (Workshop 3859980738)

Its own mission "[RS-28 Sarmat] Uzhur RVSN Cold-Launch ICBM Proving Grounds" has
the silos and targets. With MNO:

1. The silo is in the Mission Editor under Russia as "RS-28 Sarmat Silo".
2. Fire at the inland depot and at one ship: Anchorchain's 500 kt cloud at each.
   Its author's own cloud calls effects no installed mod has; seen without MNO it
   should show little or nothing.
3. The flight, stages and warhead work; frame rate at launch and at the explosion
   (its missile model file is 123 MB).
4. No red errors naming rs28 or nuclear_500kt_surface.
5. After action report: "RS-28 Sarmat Silo", not "MISSING TEXT" (seen on
   26 December; corrected since, not seen again in the game).

## 2. GCO, new campaign, Theatre Commander, Blue

1. Orders menu of a ballistic missile submarine at sea, under Strike: "Nuclear strike
   (locked)", grey, the tip says when it opens. Nothing nuclear for a Tomahawk
   ship.
2. F11, Overview: NUCLEAR WEAPONS, ours locked, the enemy's locked.
3. A B-52, B-1B or Tu-160 has no nuclear loadout in the strike window.
4. Advance a week: no nuclear launch by either side.
5. Release: only a long war or a changed save gets there. In a copy of a save set
   the player's war will to 250 (of 1000) and load it: an alert within an hour of
   campaign time, and "Nuclear strike on base" in the menu.
6. Fire two at a Russian or Chinese air base. The report: runways out 720 h, most
   aircraft lost. Score -400, neutral countries -40, war will -60 for us.
7. About three hours later: an early warning, then two missiles arrive.
8. Save, load: still released, the count kept.
9. A GCO save made before this opens, all locked.
10. Log: "GCO nuclear rules installed"; no "GCO nuclear rules stopped".

## 3. Beside another campaign

Dynamic Campaign Mod's own 1985 campaign after a GCO session: its nuclear
loadouts and strikes are as its author made them.

## Missiles ashore in GCO (for 1.2.15, not seen in the game)

Theatre Commander, Blue with the United States.

1. F11 on the campaign map has a sixth button, Nuclear, on one row with the
   others. Three American sites with 10 of 10 left, "Minuteman III" and not a
   file name; six enemy sites without a count; "Locked".
2. Set the player's war will to 250 in a copy of a save and load it. Within an
   hour of campaign time the alert names F11, Nuclear.
3. The page now has From, Country, Base, Missiles and Launch. The arrows change
   them; any change puts Launch back to Safe.
4. Fire two from Minot at a Chinese base: right arrow twice on Launch. The map
   shows them flying west over the Pacific for about half an hour of campaign
   time; the panel says "Launched by Minot silos".
5. The base is out for a month, the costs are those of a submarine's strike.
6. About three hours later the enemy answers, from Russia or China.
7. Save, load: Minot still has 8 of 10.
8. A career begun before 1.2.15 has the sites too.
9. Log: "GCO land-based missiles installed: 9 sites".

## First use by rank, and strikes on missile sites (for the update after 1.2.15, not seen in the game)

1. Career below admiral: F11, Nuclear names the rank and has no arrows.
2. Career as admiral (the rank with the whole theatre): one message says so. F11,
   Nuclear has "Release": right arrow arms, again releases, left stands down.
   Afterwards the order rows are there; the enemy's side stays locked.
3. A destroyer or submarine with land-attack missiles in reach of a site (Chifeng
   is about 350 nm from the Yellow Sea): its strike menu lists "Chifeng mobile
   launchers (missile site)". Fire 24: the map shows them with their arrival time.
4. Fight a battle meanwhile: afterwards they have flown on by the time it took.
5. The strike's report: stamp "n LAUNCHERS DESTROYED", LAUNCHERS "n of 12" and
   LAUNCHES "OUT .. H" beside each other, nothing cut off. The message opens it.
6. F11, Nuclear: Chifeng "n destroyed by us | out of action until ...".
7. An aircraft with a strike loadout has the site in its Strike menu, flies there
   and releases on its own.
8. Save and load with a strike in flight: it still arrives.
9. Log: "GCO missile site strikes installed: the sites can be struck like a base".
