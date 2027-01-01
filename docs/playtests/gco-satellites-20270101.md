# GCO satellites: play test

For the update after MNO 1.2.24. Checked in the cloud on Dynamic Campaign Mod 1.0.7's own code; never seen
on a screen. A running campaign works too: it begins with full satellite fleets.

| # | Do this | You should see |
|---|---|---|
| 1 | GCO, any start, F11, **Space** | Three cards, six services for each side, the ground stations, no overlapping text |
| 2 | Let six hours pass | At most one satellite message, with a number of groups and a place; no line for each pass |
| 3 | Intelligence window, Satellites | A short list, up to eight passes a side; the tracks on the map run over your own forces |
| 4 | F11, Space, pick a place, press the right arrow on **Look** | "A satellite is being turned to ..."; an answer two or more hours later |
| 5 | Theatre Commander or a sector's command: **Jam** | The enemy's line says "jammed" for 12 hours |
| 6 | A ship with Tomahawks within reach of Sanya: her strike menu | "Sanya receiving station (ground station)" beside the bases; the report's stamp says STATION OUT |
| 7 | Theatre Commander, **Release** (two presses), then **Fire** with an SM-3 ship at sea | A hit or a miss, one SM-3 fewer, the enemy's weapons released, war will down by 12 for the first hit |
| 8 | Switch **The enemy** to "has to find our ships" and go silent | Over a day or two he should send fewer groups straight at you |
| 9 | Save and load | Everything on the page as before |

To judge by playing: whether satellites now show too much as Theatre Commander, whether the enemy is still dangerous when he
has to find you, and whether 60 % is the right moment for shooting satellites down.

If something goes wrong: `WorldSpace=0` under `[Runtime]` in `plugins/sest_runtime.ini`, and the lines with
*GCO satellites* in the log.
