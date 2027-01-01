# GCO satellites round the globe: play test

For the update after MNO 1.2.25. Checked in the cloud against the game's own globe projection and Dynamic
Campaign Mod 1.0.7's own campaign; never seen on a screen. Any GCO campaign works, also a running one.

| # | Do this | You should see |
|---|---|---|
| 1 | GCO, the map's Intel layers, **Satellite passes** on, zoom all the way out | Blue and red arcs off the edge of the globe in place of the flat lines; no permanent labels; a small bar at the lower left |
| 2 | Turn the globe | The arcs move with it without lagging, and go behind the Earth |
| 3 | Put the mouse on a mark | Whose, how many, how wide they see, and when they come over your group |
| 4 | Let the clock run, fast too | The marks move along their dashes; the shape on the ground moves with them |
| 5 | Select one of your groups | The list in the bar is about that group |
| 6 | Wait for a time in the list (**03:50Z signals**) | An enemy group's shape is over your ships at that time |
| 7 | **Threats only**, then **Off**, then each of the other switches | Only what the switch says; the same choice after a restart |
| 8 | Drag the slider | The satellites move up to 12 hours ahead, the campaign's clock does not |
| 9 | Theatre Commander, clock running | Now and then an amber ring at a blue group, then for three seconds an amber line to the ground |
| 10 | Zoom in on a strait | The shapes on the ground fade out, ships and labels stay readable |
| 11 | Enter and leave a battle, then load another campaign | The bar is gone in the battle and back after it, once |

To judge by playing: the strength of the faint groups, the place of the bar, and frames per second with everything
shown (compare with **Satellite passes** off).

If something goes wrong: `SpaceView=0` under `[Runtime]` in `plugins/sest_runtime.ini` gives the flat lines back. The
lines with *GCO satellite view* in the log say what happened.
