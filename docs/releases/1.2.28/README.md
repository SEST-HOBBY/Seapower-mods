# Modern Naval Operations 1.2.28

State on 2 January 2027: **built, not yet played in the game, not on Steam.** The owner's word of 11:52 UTC covers the test on the PC and, if it passes, the update on Steam with its page texts.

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

## To try in the game before publishing

- `docs/playtests/gco-f11-five-pages-20270102.md`, with a career from 1.2.27
- `docs/playtests/gco-satellites-revamp.md`
- `docs/playtests/time-warp-20270102.md`, with the saved battle of 30 December
- LOADOUTS: an aircraft loadout, then on a flight deck; a ship loadout, then in the mission editor
- `docs/playtests/encyclopedia-pdf-20270102.md`
- `docs/playtests/encyclopedia-loadouts-20270102.md`, with `EncyclopediaLoadouts=1`; the switch ships as 1 only if this works
- a clean start, and a career from 1.2.27 that loads
