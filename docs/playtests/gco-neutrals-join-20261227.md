# GCO: neutral countries that join the war, 27 December 2026

Owner, 27 December: "Neutral countries that can join the war. So far they only
have attitudes and affect your score." Rules: "Neutral countries that join the
war" in `integration/beta-feature-parity/README.md`.

Tested in the cloud on Dynamic Campaign Mod 1.0.7 with its own simulation and
land map, stand-in units and an all-sea map: India and Russia joined a war of
Japan against China, which ran on, was saved and loaded. Not seen in the game:
the loading screen when a country joins, the new bases on the map, frame rate.

## Quick test (about five minutes)

1. In `sest_runtime.ini` set `WorldNeutralsJoinAt=10`. Countries start up to 20
   towards one side, so some are ready at once. Put it back to 75 afterwards.
2. New GCO campaign, "Choose nations", Japan and Australia Blue, China Red, the
   rest neutral. Theatre Commander.
3. Let a day pass. Messages say which countries are ready to join, on which side
   and from which date. F11, Overview, lists them too.
4. Let three more days pass. The map loads once. It opens paused, with a message
   "... has joined the war on our side with ... bases, ... ships and ...
   aircraft". Its bases are on the map in our colour, its ships are in port and
   can be given orders. The label "<country> (neutral)" is gone.
5. The saves list has "Autosave before ... joins the war".
6. Save, leave to the main menu, load: the country is still in the war. Load the
   autosave: it is neutral again, and joins again a day later.
7. Two more join three days later, never more than two at once.
8. Log: "GCO's neutral countries installed", "... joins the war; the campaign
   opens again with the new bases and forces". No "could not be brought into the
   war".

## In a normal campaign

9. A save from MNO 1.2.14 with neutral countries opens as before.
10. With 75, a country's opinion reaches 60 by showing the flag alone; battles won
    off its coast or neutral ships sunk by the enemy take it further.
11. A country that is ready and falls below 75 again: "... stays out of the war
    after all".
