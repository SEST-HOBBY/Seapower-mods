# Campaign strikes inside GCO battles: play test

Seen in the game on 1 January 2027: 24 friendly and 12 enemy missiles flew into one battle, 9 were shot down, and both closing messages were right.

State: built and tested outside the game (109 checks against Dynamic Campaign
Mod 1.0.7 and the members of game builds 261116 and 261216b). Not yet run in
the game. Switch: `BattleSalvos=1` in `plugins/sest_runtime.ini` (`0` = off).

## What it does

A strike on the campaign map (yours or the enemy's) whose line to its target
comes within `BattleSalvosNm` (120) nautical miles of a battle you fight is put
into that battle as real missiles, where and when the campaign has them. At most
`BattleSalvosMax` (36) missiles per battle; the rest of a bigger strike stays on
the campaign map. Nuclear and ballistic missiles stay on the map.

When you leave the battle the strike on the map is cut by what happened:
missiles shot down are gone, missiles that reached a target standing in the
battle are spent there, the others fly on and Dynamic Campaign Mod settles them
at the target as before. One campaign message says what happened.

## Steps

1. GCO, any campaign at war. Order a stand-off strike (for example JASSM-ER from
   200 nm or more) at an enemy base. Note the "over it about hh:mmZ" time.
2. Before that time, start a battle within about 100 nm of the strike's line,
   best against the target base itself.
3. In the battle, look along the strike's line. Expected: the missiles appear at
   the right minute (at once if they were already inside), in rows of six, with
   one alert line such as "24 AGM-158B-2 of Eagle 7 crossing the area for Ningbo Naval Base." for your own strikes.
4. Watch them: do they fly to the target, are they engaged by the enemy's
   defences, do they hit?
5. Leave the battle. Expected: one message on the campaign map, for example
   "Eagle 7's 24 AGM-158B-2 flew through the battle: 5 lost on the way, 19
   reached Ningbo Naval Base."
6. If missiles were left over, run the clock until the strike arrives. Expected:
   Dynamic Campaign Mod's arrival message counts only the missiles left.
7. The same with an enemy strike on one of your bases, if the campaign gives one.

## What to look for

- A hitch when the missiles appear (six are placed per quarter second).
- Missiles that circle, climb away or fall into the sea instead of flying on.
- The F11 cost window: the strike's missiles should not be counted as launched
  a second time.
- Save inside the battle and load it again: the missiles should be there once,
  not twice.
- `BepInEx/LogOutput.log`: lines starting "campaign missiles in battles".

## Known limits

- A strike that hits its base inside the battle does no damage to the base's
  stocks and runways beyond the units destroyed in the battle.
- A strike spent entirely inside a battle may not be credited to an Admiralty
  strike order.
