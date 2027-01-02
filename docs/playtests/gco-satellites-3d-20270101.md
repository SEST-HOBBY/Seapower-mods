# GCO satellites round the globe: play test

For the update after MNO 1.2.25. Checked in the cloud against the game's own globe projection and Dynamic
Campaign Mod 1.0.7's own campaign; never seen on a screen. Any GCO campaign works, also a running one.

| # | Do this | You should see |
|---|---|---|
| 1 | GCO, zoom all the way out. **Satellite passes** in the map's Intel layers is on by itself the first time | Blue and red arcs off the edge of the globe in place of the flat lines; words only for passes, the nearest ships and launches; a small bar at the lower left |
| 2 | Turn the globe | The arcs move with it without lagging, and go behind the Earth |
| 3 | Put the mouse on a mark | Whose, how many, how wide they see, and when they come over your group |
| 4 | Let the clock run, fast too | The marks move along their dashes; the shape on the ground moves with them |
| 5 | Select one of your groups | The list in the bar is about that group |
| 6 | Wait for a time in the list (**03:50Z signals**) | An enemy group's shape is over your ships at that time |
| 7 | **Threats only**, then **Off**, then each of the other switches | Only what the switch says; the same choice after a restart |
| 8 | Drag the slider | The satellites move up to 12 hours ahead, the campaign's clock does not |
| 9 | Theatre Commander, clock running | Now and then an amber ring at a blue group, then for three seconds an amber line to the ground |
| 10 | Zoom in on a strait | The shapes on the ground fade out, ships and labels stay readable |
| 11 | Look round your selected group | Strips across it with times, such as **04:12Z camera**: red the enemy's next three, blue our next. They match the list in the bar |
| 12 | Let the clock run some hours | Blue brackets and words (**6 ships, camera 03:01Z**) round enemy groups our satellites found; red ones round those you command that the enemy saw. Words at the ten nearest |
| 13 | **Passes** and **Ships** in the bar off | The strips go; the brackets go |
| 14 | Turn **Satellite passes** off, restart the game | It stays off |
| 15 | A war with nuclear weapons released, enemy launch | An amber mark at the launch place with a line from a warning satellite (triangle). Never on ships or cruise missiles |
| 16 | Enter and leave a battle, then load another campaign | The bar is gone in the battle and back after it, once |

To judge by playing: the strength of the faint groups, the place of the bar, and frames per second with everything
shown (compare with **Satellite passes** off).

If something goes wrong: `SpaceView=0` under `[Runtime]` in `plugins/sest_runtime.ini` gives the flat lines back. The
lines with *GCO satellite view* in the log say what happened.
