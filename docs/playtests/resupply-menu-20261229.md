# Resupply at sea from the right-click menu: what to look at in the game

Owner, 29 December 2026: rearming should work like refuelling an aircraft, from the ship that is empty.
Checked against the code of [CT] UNREP 0.2.20 and 0.2.24 and both game builds.
Run in the game on 30 December 2026: see the end.

1. A group with a supply ship (Kaiser) that follows in the formation, and a destroyer that has fired a few rounds.
   Right-click the destroyer, "Resupply at sea": the Kaiser is listed with its distance and what it gives.
2. Pick it. The alert says the destroyer goes alongside; the Kaiser leaves the formation and keeps course at 8 knots or less.
3. Right-click the destroyer again: the entry shows the state (Rendezvous, Taking station, Transferring) and "Cancel this resupply".
4. When it is done: an alert, the destroyer goes back to its place, the Kaiser too, both at their old speed.
5. The same with a Kaiser that is stopped: it gets under way and stops again afterwards.
6. Give the Kaiser a waypoint during a visit: it follows your order afterwards and does not rejoin.
7. The same entry on the tactical map and on the ship in the 3D view.
8. A full ship: the Kaiser says "nothing this ship needs". Without [CT] UNREP: no entry at all.
9. A supply ship with land close ahead: it sails straight on while others are alongside, so see how the game steers it.

## Run on 30 December 2026 (game beta 261216b, "MNO Test B - supply and F-35A")

A Spruance that had fired two Harpoons and 15 to 20 shells, a Kaiser 0.5 nm away.

- Points 1 to 3: the entry, the alert, the state line and "Cancel this resupply" are there. The Spruance turned, came up astern and lay alongside
  (0.06 nm) after about 15 minutes at 4 to 12 knots.
- First build: both ships circled and never met. The game leaves the rudder over on a ship without a waypoint that has dodged another
  (`SteadyHelm.cs`), and the two dodged each other (the supply ship no longer dodges its receiver).
- Second build: alongside, but fuel first, at 20 kg a second for hours. Ammunition goes first now.
- Third build: Sea Sparrow 24 to 32, ASROC 24 to 27, Mk 46 16 to 22 and shells 1,181 to 1,200 within ten minutes; then the close-in gun's
  2,000 rounds at seven a minute, hours, with the two Harpoons behind them. Few rounds go ahead of many now (`ResupplyRules.Order`).
- Cancel during the transfer: the Spruance turned away to its earlier course.
- Fourth build: both Harpoons first, aboard after about two minutes, then ASROC, Mk 46, Sea Sparrow and shells within six and chaff within 20;
  the close-in gun's belts last. Not caught on screen: the message that the missiles and torpedoes are aboard and the rest follows.
