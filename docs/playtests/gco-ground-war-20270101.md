# Ground missions in GCO: play test

For a later update. Checked in the cloud on Dynamic Campaign Mod 1.0.7's own code, for Blue and for Red; never seen on a
screen. Any GCO campaign will do, an old save too. Calm is the pace it was made for.

| # | Do this | You should see |
|---|---|---|
| 1 | New game, run the clock one hour, F11, **Ground** | The page opens without a pause, with a base of yours, a place in reach and your chances. All text fits |
| 2 | The campaign map, zoomed out and then in | Roads: main roads from far, more the closer you look. The map moves as smoothly as with **Roads on the campaign map** at "none" |
| 3 | Click a place on the map | The **Ground** page with that place as **To** |
| 4 | **From** Gdynia by road to the nearest enemy place, two battalions, **Order** | A sign that moves along the road, and the hours the page said |
| 5 | Wait for them to arrive | The clock stops: "You lead the attack". The contact window names the place and your battalions, with no ships in it |
| 6 | Fight it | Your vehicles on land a few kilometres out, his at the place, all of today's types, nothing in the sea or in a hill. The battle ends when the place is taken or your column is gone |
| 7 | After the battle | The place is yours, with its name on the map as a base. Aircraft can be sent there where it has a runway |
| 8 | The same again, but leave it to the commander | A result in the messages, with losses on both sides |
| 9 | **How**: "dropped from the air", **Drop them** "in open country, about 40 km out", to an island or a place behind the front | Transports take hours, the men walk the rest, then the same battle |
| 10 | **Bridges to strike**, **Make it a target**, then a ship or a bomber in reach | The bridge in the strike menu. After the strike it is down on the map, and columns on that road wait or go round |
| 11 | **Straits and canals** | Who hears submarines there, and whose transports may pass |
| 12 | Save with troops on the way, load | The same troops at the same point, the same places, the same bridges down |
| 13 | A week at "regularly" for the enemy | Enemy troops on the way where somebody sees them, an attack on a place of yours now and then, in more than one part of the world |
| 14 | **Forward a day**, then **Forward a week**, with troops of yours on the way | It stops when enemy troops are seen, when a road closes ahead of yours, and for the battle. **Go on to** then takes it to the same hour. In a week your staff leaves these battles to you |
| 15 | A US Career at Souda Bay: Shipyard, **Requests**, ask for a dock landing ship (Whidbey Island or Austin). With her in your group, right-click Tobruk, **Invade** | She is offered at your first rank, and the larger ones one and two promotions later. Her battalions take the port |
| 16 | F11, **Ground**, **From** Tobruk by road to Al-Khadim | About 340 km and 40 hours, and no word that the road is closed. Tobruk's airport, Benghazi and the oil ports are on the list too |
| 17 | Your running campaign, **Supply**, airlift | Sigonella and the other US depots list C-17As and 747-8Fs of Atlas Air, each other nation its own (Japan C-130s and ANA 777s, Greece its C-130H). Order an airlift: the aircraft that take most go first |
| 18 | F11, **Ground**, **How** "dropped from the air" from a US and from a Greek base | "km by air in C-17As" and "in C-130s", with 4,500 and 3,000 km of reach |
| 19 | A division that sails after the update | Fast sealift ships and vehicle carriers in its convoy, and no tanker |
| 20 | F11, **Ground**, **Your divisions**: pick one you have ordered, **Send it to** Souda Bay, **Send it there** | The list says where each is and how long it still takes. Its convoy on the map turns to Souda Bay, and a day or so after it arrives a message says "ready for missions from there" |
| 21 | F11, **Ground**, **Send troops**, after that | It opens on your own base. Souda Bay and its airfield have the division's six battalions, and **How many** goes up to six |
| 22 | **Shipyard**, **Requests**: ask for a division | The answer names the division and its front, and never offers a cargo ship or another nation's division in its place. The list shows the division's own flag |

To judge by playing: whether the clock stops too often or too rarely, whether places are too easy or too hard to take,
whether a place taken is worth the trouble, and whether roads help the map or crowd it.

If something goes wrong: `GroundWar=0` under `[Runtime]` in `plugins/sest_runtime.ini` turns all of it off, or one of
`GroundPace`, `GroundVehicles`, `GroundMissions`, `GroundBattles`, `GroundDivisions`, `GroundGates`, `GroundMap`. Every line in the log that
has to do with it says "ground", "land war pace" or "battles ashore".
