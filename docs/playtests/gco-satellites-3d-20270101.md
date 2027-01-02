# GCO satellites round the globe: play test

For MNO 1.2.26 and 1.2.27. The update after them has a new view: [its own test](gco-satellites-revamp.md).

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
| 11a | Give that group a long route, and look again | The list says **along its route**, strips and times change, and a small ring on the route shows where the group is at each look. Let the clock run to one of them: the group is at the ring |
| 12 | Let the clock run some hours | Blue brackets and words (**6 ships, camera 03:01Z**) round enemy groups our satellites found; red ones at the places where the enemy saw those you command. Both stay where the look was, fade, and are gone after six hours. Words at the ten nearest |
| 13 | **Passes** and **Ships** in the bar off | The strips go; the brackets go |
| 14 | Turn **Satellite passes** off, restart the game | It stays off |
| 15 | A war with nuclear weapons released, enemy launch | An amber mark at the launch place with a line from a warning satellite (triangle). Never on ships or cruise missiles, Zircon and Kh-22 included |
| 16 | Enter and leave a battle, then load another campaign | The bar is gone in the battle and back after it, once |

## The first five minutes (the owner's list, 2 January 2027)

| Check | Do this | It passes when |
|---|---|---|
| Frames | **All satellites** and every switch on, turn the globe without stopping, then the fastest clock | No stutter; the orbits stay on the globe while it turns. Write down the frames per second with **Satellite passes** on and off |
| Clicks and overlaps | Intel layers open, the mouse on a satellite over bad weather, drag the slider, click a task force beside the bar | The bar is whole on the screen and covers no other bar; the words can be read; no order is given and the globe does not turn under the slider |
| Brackets | Let a satellite find a moving group, run the clock 2 to 3 hours, then past 6 | The bracket stays at the place of the look, grows fainter, and goes at 6 hours |
| First start | New campaign: **Satellite passes** is on. Turn it off, save, load, and restart the game | It stays off |
| Services and launches | The mouse on a jammed satellite; a signals find beside a camera or radar find; a cruise and a ballistic launch | The words say **service** and how bad it is; **radiates** and no ship count; amber for the ballistic launch only |

To judge by playing: the strength of the faint groups, the place of the bar, and frames per second with everything
shown (compare with **Satellite passes** off).

If something goes wrong: `SpaceView=0` under `[Runtime]` in `plugins/sest_runtime.ini` gives the flat lines back. The
lines with *GCO satellite view* in the log say what happened.
