# Modern Naval Operations 1.2.28

State on 2 January 2027: **published on Steam** at 14:06 UTC through the game, on the owner's word of 11:52 UTC, after the test below. All page texts are posted and were read back from the public pages.

An update of Workshop item 3849057685 over 1.2.27. The Required Items (253 besides MNO Loader) and the load order of 255 entries do not change. MNO Loader stays 1.2.8. The numbers of files are in `update.json` and in `tools/tests/test_workshop_1228.py`.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with these files laid over it. An installed copy that holds `Gallery/my-loadouts.js` is no base for an upload: that file is the player's.

## What is in it

| What | Source |
|---|---|
| The main menu's ENCYCLOPEDIA reads LOADOUT EDITOR (owner, 2 January 2027; `EncyclopediaMenuLabel`) | this branch |
| LOADOUTS on the main menu: own aircraft loadouts, saved loadouts of ships and submarines (`LoadoutsMenuButton`) | branch of PR 219, after it |
| A unit of the MNO Gallery on one printed page, with the player's own loadouts | PR 221 |
| Loadouts picked on the aircraft itself in the Encyclopedia (`EncyclopediaLoadouts`, on since it worked in the game on 2 January 2027) | PR 222 |
| Smoother time compression from 4x to 10x, contact classes worked out once, GCO planning rounds without a vain search (`WarpSteps`, `ContactClasses`, `WorldPlanning`) | PR 224 |
| The satellite view with one look at a time, a 12-hour timeline and orders from the map | PR 225 |
| F11 in five pages, named War Room on the map's left bar, eight rules of a campaign fixed after three days (`WorldRulesFixed`) | PR 226 |
| The Ghost Bat's round is named "GBU-75/B JDAM-LR, Maritime Strike" | PR 220, last two commits |
| Runtime 1.39.0; the other three plugins are built with it because they pin its hash | this branch |

Where the pieces met: the satellite view's words name F11's new pages (Orders, Campaign), and the loadout builder in the Encyclopedia uses the one typing switch of `ToolUi`.

The Gallery page had stayed as 1.2.2 shipped it. This update brings it level with the repository: the one-page sheet, a "Strategic / Ballistic" group and even steps in the Weapon Ranges chart, and the header picture `Gallery/horizon-1920.jpg`. 1.2.2 left that picture out for want of a source and a licence; both are in `Gallery/VISUAL_CREDITS.txt` now (drawn by `integration/gallery/make_masthead.py`, CC0).

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the four plugins (.NET SDK 8.0.428).

    python3 docs/releases/1.2.28/rebuild.py --check
    python3 docs/releases/1.2.28/rebuild.py --item-list FILE

## Played before publishing

On the PC, 2 January 2027, beta 261216b, 133 mods, Keel 0.10.0.

- Every MNO plugin starts, no MNO error in the log. Three plugins of "Republic of China Armed Forces" refuse themselves on this build, as before.
- LOADOUTS page: 911 aircraft; loadouts for an aircraft and a ship saved.
- LOADOUT EDITOR (the Encyclopedia): builder opens, the model carries what is picked, a click on a number opens its row. With the 3D view on a second monitor the numbers stay away. They keep off the Encyclopedia's window.
- The saved big battle: 10x gives about 2.3 mission seconds a real second (1.5 before), 20x about 2.8.
- An own loadout launched from a carrier right after it was saved.
- A Career saved on 1.2.27: the War Room's five pages, "Fix them now", Send troops, the left bar's rows, the satellite timeline, and Forward a day, about 7 campaign hours in 45 seconds. It stopped for the battle for Al Abraq.

Repaired on the way: numbers over the map and over the Encyclopedia's window; unreadable names of choices that are off ("By road") in the War Room, tested in code, not seen again in the game.

Not tried: a saved ship loadout in the mission editor, the fixed rules after saving and loading, the Gallery's print page on the PC (seen in Chromium only), the default game version, Forward a day with Dynamic Campaign Mod's own "important battle" stop off, the Powered JDAM's speed.

Found, for a later update: a Career player whose stage reads "Force Commander" still sees orders locked as belonging to the "Force Commander".

## The play test lists

- `docs/playtests/gco-f11-five-pages-20270102.md`, with a career from 1.2.27
- `docs/playtests/gco-satellites-revamp.md`
- `docs/playtests/time-warp-20270102.md`, with the saved battle of 30 December
- LOADOUTS: an aircraft loadout, then on a flight deck; a ship loadout, then in the mission editor
- `docs/playtests/encyclopedia-pdf-20270102.md`
- `docs/playtests/encyclopedia-loadouts-20270102.md`
- a clean start, and a career from 1.2.27 that loads

## Hotfix 1

State: built and tested outside the game on 2 January 2027, **not played**. The owner asked for the bundle at 14:19 UTC and, when asked whether it should go to Steam after a short test on the PC, answered "no test post" (14:20 UTC).

Seven files, none new, the item stays 7,602 files: the four plugins (Runtime 1.39.1), `plugins/sest_runtime.ini` and two text files. `update.json` and `build-receipt.json` describe 1.2.28 with the hotfix; the bytes of 14:06 UTC are in commit 279cc9188. Required Items, load order and MNO Loader 1.2.8 stay.

| What | Switch | Running campaigns | Source |
|---|---|---|---|
| The main menu says ENCYCLOPEDIA again (owner, 14:19 UTC) | the switch `EncyclopediaMenuLabel` is gone | | branch project-thread-8yy5tc |
| The enemy has to find the player's ships ("realism focused") | `WorldSpaceEnemyLooks` | keep what they have | PR 228 |
| Commanders of both sides send help to places they took | `GroundCommanders` | at once | PR 228 |
| Commanders of both sides send troops by rail where it is quicker | `GroundCommandersRail` | from their next mission on | PR 228 |
| Battles for a place: defenders face the attack, a dry way in, at most one anti-aircraft vehicle in four in a drop | only with `GroundBattles` | at once | PR 228 |
| Commanders of the player's side fly the player's own aircraft loadouts; an own strike loadout can be ordered against a base | `OwnLoadoutsForCommanders` | at once | PR 228 |

Left for the next update: commanders who move divisions across the sea (still being simulated), and the button from the LOADOUTS page to the 3D model (never seen in the game).

What to try: `docs/playtests/ai-in-ground-battles-20270102.md`.
