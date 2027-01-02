# F11 on the GCO map, five pages: play test

For the update after MNO 1.2.27. Checked in the cloud on Dynamic Campaign Mod 1.0.7's own code and drawn
outside the game; never seen in the game itself. Older play test pages name the old pages (Overview, Service,
Land war, Nuclear, Space, Ground) and the arrows.

| # | Do this | You should see |
|---|---|---|
| 1 | Load a GCO save from before this update, press F11 | **Situation**, with "The rules of this campaign" first under Needs you. No text cut off or overlapping |
| 2 | Let the clock run a little | One message: the rules can be set until a date three days on |
| 3 | F11, **Campaign**, Rules of this campaign | Eight settings you can change, and "Fix them now" |
| 4 | Forward a week | It stops about twelve hours before that date with the last reminder |
| 5 | After the date, or after "Fix them now" | The eight have a lock and no buttons. Pace, Battles, who fights for a place and Roads can still be changed |
| 6 | Save, load, F11, Campaign | Still fixed |
| 7 | F11, **Orders**, Send troops to a place, click the From list | The list opens under it. Type part of a name or a country: only what fits is left. The map does not react to what you type |
| 8 | Turn the mouse wheel over the open list, then beside it | The list turns, then the page |
| 9 | Hold the mouse over a grey way to go | The window's last line says why it cannot be had |
| 10 | Send them | Back to the list of orders, with the answer on top and the troops under "Under way"; "Call them back" works there |
| 11 | As a captain in a Career, Orders | Orders above your rank stand under "Not yours yet" with whose they are |
| 12 | Satellite look at a place, and "Look at it" on an action zone of Situation | Each opens on a page of its own; Back returns |
| 13 | The left bar of the map, shut and open | **War Room** over Victory and, in a Career, **Fly Out** under Fleet: rows like the others, with an icon, red under the mouse, a tooltip of two lines. No small grey boxes under Economy |
| 13a | Click **War Room**, then again; then F11, and close with the window's X | The window opens on Situation and closes. The row is orange while the window is open, whichever way it was opened or closed |
| 13b | **Fly Out** | The menu opens beside the bar; the row is orange while it is open |
| 14 | F11 in a battle | As before |
| 15 | The tutorial campaign | The F11 steps are ticked when you open Costs and Campaign; no rules to fix |

To judge by playing: whether three days are the right time, and whether anything you used often is now too far away.

If something goes wrong: `WorldRulesFixed=0` under `[Runtime]` in `plugins/sest_runtime.ini` leaves the settings free.
