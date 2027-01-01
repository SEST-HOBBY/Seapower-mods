# Play test: aircraft that have fired (FlightStores)

Seen in the game on 1 January 2027: a Rafale pair and a P-8A came into a battle with what they had left.

Owner's report, 1 January 2027: aircraft coming back from a missile launch had new missiles.
The campaign had them down as empty; the battle's file gave them their whole loadout again.
Not run in the game yet.

1. In GCO, send a flight with missiles against a base and let it launch. Its line should say that
   it is returning.
2. Let time run until a battle starts near it, and fight that battle. The flight comes in with no
   missiles. Its guns, chaff and drop tanks are there.
3. Fire part of a flight's missiles in a battle and end it. In the next battle the flight has the
   rest, shared between its aircraft.
4. A flight that has not fired has its whole loadout.
5. Let the empty flight land. It is in maintenance for its turnaround time, and the next launch
   takes its missiles from the base's stock.

`Player.log` has one line for each aircraft that is not full:
`[SEST Runtime] weapons left aboard: Hawk 7 aircraft 1 (...) comes into the battle with usaf_rd_box158c6,0`.

A battle that is already loaded, or a save made inside one, keeps what it had. To look at the file:
`DynamicCampaignMod/campaigns/<campaign>/battles/battle_<number>.ini`, the sections
`[Taskforce1AircraftN_WeaponSystemN]` with `LoadedAmmunitions=`.
