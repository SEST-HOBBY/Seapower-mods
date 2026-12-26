# GCO with the player's own Red and Blue: hand-over and play test

Not run in the game, not on Steam. Needs a Runtime build (new version number),
then the usual receipt, manifest and release records; until then
`test_workshop_128 ... build_receipt_describes_this_checkout` fails on this
branch because the Runtime's sources are ahead of the 1.2.8 build. No campaign
file, ini or other item file changes.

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
