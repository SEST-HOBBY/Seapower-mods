# GCO satellites, the new view: play test

For the update after MNO 1.2.27. Checked in the cloud against the game's own globe projection and Dynamic Campaign
Mod 1.0.7's own campaign; the panel was laid out with NoesisGUI 4.0.1, without the game's colours. Never seen in the
game. Any GCO campaign works, also a running one. It takes the place of
[the test of the first view](gco-satellites-3d-20270101.md), whose slider, bar and list are gone.

| # | Do this | You should see |
|---|---|---|
| 1 | Open a GCO campaign | A panel at the lower left, on **Threats to me**: a line of twelve hours with a mark for every enemy look at your group, in three rows. On the map one red strip with soft ends, with the satellite's kind and the time |
| 2 | Select another of your groups, then give it a long route | The title names it and says **along its route**; the marks move; a small ring, **You are here at ...**, lies on the route where the strip comes over it |
| 3 | Click another mark | A white frame round it, and its strip on the map in place of the first. The satellite of that look has its way to the strip drawn |
| 4 | Drag along the line | A yellow line follows the mouse, the satellites fly to that hour, **The map shows ...** in yellow. The campaign's clock does not move and the globe does not turn. **Back to now** ends it |
| 5 | Read the green part of the line | **unseen if silent for ...**: between its ends no radar and no camera comes over the group. Run the clock through it: the enemy does not see the group unless it radiates |
| 6 | **My coverage**, then select an enemy contact | Blue instead of red: our strip over the contact, rings round what our satellites found, and a card beside the contact with the next looks and when the pictures are with you |
| 7 | Press the button on the card | **A satellite is turned to it: pictures at ...**; F11, Orders lists the same look and has one less left today. At that time the message about it comes |
| 8 | Select an aircraft or a submarine, then an enemy base | No card for the first two; a card for the base |
| 9 | Let the clock run some hours | The rings empty, a sixth each hour, and go after six. Under each: **6 ships**, **camera, 48 min**. A ring stays where the look was, also when the ships sail on |
| 10 | **All**, zoomed out | Every orbit with its satellite: a long antenna across for radar, a tube with two wings for a camera, a cross for signals. No strip until you click a mark |
| 11 | **Radar**, **Camera** and **Signals** at the rows; **Timeline**, **Strip**, **Ships** above | Each takes its own part away and brings it back. With a row off, the green part stays the same |
| 12 | **Off**, restart the game | Only the row of buttons is left; after the restart too |
| 13 | A player who had the first view | It opens on **Threats to me** once. **Satellite passes** stays as he had it |
| 14 | A war with an enemy ballistic launch | An amber mark and, only then, the warning satellites as small triangles |
| 15 | Enter and leave a battle, load another campaign | The panel and the card are gone in the battle and there after it, once |
| 16 | Turn the globe without stopping, then the fastest clock, each with **All** and with **Satellite passes** off | No difference to see. Write down the frames per second of both |

To judge by playing: the size and place of the panel, whether the card covers something you need, and how strong the
strip is over land and sea.

If something goes wrong: `SpaceView=0` under `[Runtime]` in `plugins/sest_runtime.ini` gives Dynamic Campaign Mod's flat
lines back. The lines with *GCO satellite view* in the log say what happened.
