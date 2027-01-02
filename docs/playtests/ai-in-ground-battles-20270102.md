# The AI in GCO's ground war: what to try

For the update after 1.2.28. Source only: built and tested against Dynamic Campaign Mod 1.0.7 in the cloud, never run in
the game.

| | Do | You should see |
|---|---|---|
| 1 | Lead a battle for a place, as attacker | The defenders' vehicles face your column as it begins, not the middle of the place |
| 2 | The same with two US battalions "dropped from the air" | Six Bradleys and two Avengers, not four and four. Left alone they can still lose to tanks |
| 3 | A battle for a place at a bay or a harbour | No vehicle of the column stops for good at the water's edge with a dry way beside it |
| 4 | A few weeks with missions "regularly" on both sides, and a place of yours or your side's taken | Now and then "One battalion has arrived at" that place without an order of yours |
| 5 | Begin a new GCO campaign, F11, Campaign | "The enemy and our ships" says "has to find them". A campaign that was already running says what it said before |
| 6 | A few weeks of ground missions | Now and then a mission of either side goes "by rail" |
| 7 | GCO: save an own loadout made from a strike one, arm a flight at a base with it, and order it against an enemy base | The order is offered and taken, as with the author's loadout |
| 8 | Save an own air to air loadout for a fighter of a commander's base, and let the days pass | His patrols there fly it while the base has the missiles |

If something goes wrong: `GroundCommanders=0` in `plugins/sest_runtime.ini` ends the help, `GroundCommandersRail=0`
the trains, `OwnLoadoutsForCommanders=0` the commanders' use of your loadouts, `GroundBattles=0` leaves every
battle for a place to the commanders.
