# GCO with the player's own Red and Blue: hand-over and play test

Run once in the game (26 Dec, beta, DCM 1.0.7, e2eda3614): the list, a small war
(US and China against India and Iran), three days, save and load worked. The fixes
of that run are in "After the first run" below and have not been seen in the game.
Not on Steam. Needs a Runtime build (new version number),
then the usual receipt, manifest and release records; until then
`test_workshop_128 ... build_receipt_describes_this_checkout` fails on this
branch because the Runtime's sources are ahead of the 1.2.8 build. The only
item files that change are `gco_commanders/manifest.json` and its read-me
(built in `integration/world-sandbox/SEST_World_Campaign`; the copy in
`integration/dist/SEST_Integration` still has to follow).

What it is: `integration/beta-feature-parity/README.md`, "The player's own Red
and Blue". Sources: `runtime/WorldSidesRules.cs`, `WorldSideChoice.cs`,
`GcoCampaigns.cs`, `WorldCableTap.cs`, `WorldOperations.cs`, `RuntimeFixesMod.cs`.

Tested in the cloud on Dynamic Campaign Mod 1.0.7: review suite 50/50; 388
line-ups loaded by its reader and checks. Its campaign simulation, with
stand-in unit data and an all-sea map, also started and ran on GCO and on six
other line-ups, as Theatre Commander or in a Career, for one game hour to four
game days each without a fault. That run is not in the repository.

## In the game (nothing below has been seen yet)

1. New GCO campaign, Campaign step: "Choose nations" stands under the COMMAND
   row. Open it: 43 nations, readable, the column scrolls, nothing overlaps.
2. Click a nation three times: Blue, Red, neutral, and back. The two strength
   lines follow. "All neutral" gives a reason and no "Use these sides" button.
3. China to Blue, India to Red, Japan neutral, "Use these sides": the page comes
   back on the Campaign step, flags and side names follow, mode and difficulty
   are kept, and Back still leads to the campaign menu.
4. COMMAND: RED, then a Career: India is offered, Japan and China are not.
5. Start it. On the map: Japan has only a name with "(neutral)"; the US ships of
   Yokosuka are still there (Japan is neutral, not hostile, so its hosted bases
   stay open). Run a few days, fight one battle, save.
6. Back to the menu, GCO again: the page shows GCO's own sides and offers "Your
   saves: China blue, India red +1". Open it, load the save, play on.
7. GCO's own old saves are still listed and load.
8. Japan to Red: US forces of Yokosuka, Kadena and Misawa start from other bases.
9. Log: "GCO nation choice: start page rebuilt as sest.world_sandbox_2028.sides...";
   a note about land cells baked from an older campaign.json is expected.

## After the first run (to look at again)

1. The saves button of a war with most nations neutral reads "China, United
   States against India, Iran".
2. A nation keeps its blue, red or grey while the mouse is over it; only its
   edge turns white. A log line "GCO nation buttons keep the game's own button
   look" means the new look could not be read.
3. The help line above the list wraps inside the column.
4. F11: no line runs off the right edge at any window size, also after resizing
   and in a pop-out, in the mission's compact panel and in the campaign.
5. India as a Career: Officer step and Recap say "Indian Navy", an Indian name,
   no US portrait. Officer step: "This navy has no portraits yet." Iran the same
   with "Islamic Republic of Iran Navy". Theatre Commander: more navies to pick.
6. "Story war_breaks_out: no paper for side ..." in the log is expected.
