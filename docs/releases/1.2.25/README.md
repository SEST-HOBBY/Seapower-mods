# Modern Naval Operations 1.2.25

State on 1 January 2027: **published** to Workshop item 3849057685 at 22:20 UTC through the game's uploader, on the owner's choice of 21:53 UTC ("Yes, upload it and post the texts"). It was played in a Calm campaign before that. See *Published* at the end.

An update of Workshop item 3849057685 over 1.2.24 with its hotfixes 1 and 2. It writes 50 files (36 of them new) and removes 14. Required Items, load order (249 entries) and MNO Loader (1.2.8) stay as they are. No unit file changes except 25 loadout lists; 14 reload patches for ships Turkish Navy Mod took away leave, 11 for its new ones join.

Hotfix 1 of 1.2.24 (18 `vessels_overwrite/*_Catalog_SEST.ini` files and SEST Menu Background 1.4.1) must be under it: without it the game stops on the loading screen with the full mod list. It was published on 1 January 2027, 11:38 UTC. About 4,022 of the 4,032 unit classes were used; 1.2.25 takes 75 loadout names off and leaves about 85 free.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| GCO satellites for 2028, ground stations, the steps of a war in orbit (F11, Space) | PR 203, commit 39e25a6b2 |
| Calm pace (a row on GCO's first page), the situation board (F11, Situation), battles of about 15 a side with an aim | PR 203, commits 84f004860, afbd0b40d and 0333340d7 |
| The rest of 1.2.24 hotfix 2 (Turkish Navy Mod's new ships in GCO): reload patches and the Gallery's list, and the new names for old saves in the Runtime itself instead of `sest_runtime.ini` | this branch |
| `Gallery/specs.js`: the 18 loadout names 1.2.24 hotfix 1 took off leave the Gallery too | this branch |
| 75 Battle Flag loadouts off 25 Arleigh Burkes of U.S. Navy 2027, for room under the 4,032 unit classes; the Runtime reads GCO saves that hold them with the plain fits (owner, 1 January 13:38 UTC: "build it in") | PR 205, commit 00d3790c4 |
| Runtime 1.36.0; ContactsFix and IdentifyDataPaths are built again because they pin its hash | this branch |

Choices that are not the owner's and can be changed: Calm is offered beside the old pace and is not chosen by itself (`WorldCalmChosen=0`); commanders may lose aircraft, never knowingly a ship; 15 ships and aircraft a side; the satellite numbers and what each rank sees; the enemy does not have to find our ships at first (`WorldSpaceEnemyLooks=0`). Satellites come to campaigns already begun, the calm pace does not.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins (.NET SDK 8.0.428; the same tools rebuilt 1.2.24's published plugins byte for byte before this build).

    python3 docs/releases/1.2.25/rebuild.py --check
    python3 docs/releases/1.2.25/rebuild.py --item-list FILE

## Checks outside the game

- Review tests on the plugins' sources (Dynamic Campaign Mod 1.0.7, game 261216b): 112 groups passed, 0 failed. `builder-nuclear-real` did not run: it needs the Construction Extension's own folder.
- The owner's Kadena career of 31 December, loaded with everything on: 177 groups, 137 flights, every base open.
- The same save replayed for three campaign hours with stand-in units: the clock stops for 12 contacts as now and for 1 in Calm.

## In the game, 1 January 2027

On the owner's PC (beta 261216b, Keel 0.10.0, Dynamic Campaign Mod 1.0.7), about a quarter of an hour, with test saves put aside afterwards. The plugins were those before the four review fixes of 0333340d7:

- 130 code mods run, 3 with errors, all three from Republic of China Armed Forces as on 1.2.24.
- The Pace row switches between "As now" and "Calm" and is remembered. A new campaign in Calm starts at Luzon Strait; F11 shows Situation and Space with their contents; fast forward runs and stops at a decision.
- With the four review fixes: a Career in Calm starts off Fujairah, the situation board names a coming fight, Space shows both sides, fast forward stops at a decision.
- The final build, with the Battle Flag loadouts off: the game starts, no `[SEST Catalog]` warning, a Flight I and a Flight IIA Burke of 2027 offer Default, AA, MST and ASW only, and a Career with one of them starts. No battle was played.

Play test of the final build, same evening, in the owner's own GCO campaign on Calm (Rear Admiral, Task Group 20 off Bandar Abbas), everything put back afterwards:

- Battle 1, Zumwalt group and two Mirages against a submarine and the coast: 44 frames a second at x1 to x3, 17 to 26 at x10, where the clock reaches about x5.9. A P-3F shot down, no losses.
- Battle 2, "Win the surface action", ten own ships and submarines, four Mirages and a base against eight ships and the coast's defences, 21 neutrals: 41 frames a second at x1, 31 at x2, 9 to 16 at x10, where the clock reaches x4.3 to x5.2. Single frames up to 2 seconds. Most of a frame is GameMain.Update, 20 ms of it the game's fixed step. None of the 24 anti-ship missiles fired at us hit; four enemy ships and a SAM site lost, none of ours.
- The battle report, F11 and the save agree on the ships lost; saved, loaded and run on, they stay lost and the costs stay the same.
- Calm: 21 hours of campaign stopped twice, for a battle of the player's own group after 11.2 hours and for a staff decision.
- Situation: a fight marked "yours" stops the clock when it comes. Space: a look ordered at Bandar Abbas came in two hours later with three groups at sea.
- A Flight IIA Burke (DDG-117) with MST in a mission: all 96 cells full, 32 Tomahawks aft; the Default ship beside it has 12.

Seen and not repaired: the Space page keeps "pictures in about 2 hours" after they came in; the Situation page writes names in lower case; the F11 window at 25 % see-through is hard to read over the map.

## To see in the game

`docs/playtests/gco-calm-20270101.md` and `docs/playtests/gco-satellites-20270101.md`. Not measured yet: a battle with the full 15 a side. Battles with many missiles over a crowded base were 4 to 8 frames a second in 1.2.24.

## Published, 1 January 2027

Uploaded at 22:20 UTC through the game from the checked copy (7,596 files). The game answered `k_EResultOK` for item 3849057685; Steam lists 938.844 MB. While it uploads, the game rewrites the `InputHash` line in the `[Measured]` block of some ammunition files, as in every release; nothing else in the copy changed.

**Before the upload.** Ten Required Items had been updated since the build, among them Euromod - Main Pack and Modern US Navy. `tools/workshop_watch.py check` on the PC's copies: every unit MNO names is still defined. The game was then started once with those updates on the public beta (0.9.3-261216b): main menu reached, no `[SEST Catalog]` warning about the unit-class limit, no new error lines in Player.log, 130 mods running. Keel lists the same three Republic of China plugins as before. Not tried with those updates: starting a campaign or a battle.

**Page texts.** Posted from `STEAM-PAGES.md`: the description, the Known issues topic, READ FIRST, the mod list and the collection text. They and the change note were read back from the public pages without a login and match word for word. Steam showed its "awaiting analysis" note on the item and the collection right after the edits; a few minutes later both opened without a login and without the note.
