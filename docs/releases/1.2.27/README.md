# Modern Naval Operations 1.2.27

State on 2 January 2027: **built, not published, not yet run in the game.** Nothing goes to Steam without the owner's word.

An update of Workshop item 3849057685 over 1.2.26, asked for as a hotfix and widened by the owner the same day ("Add as much as possible"). The Required Items (253 besides MNO Loader) and the load order of 255 entries do not change. MNO Loader stays 1.2.8. The numbers of files are in `update.json` and in `tools/tests/test_workshop_1227.py`.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| Five repairs from the play test of 1.2.26: own aircraft loadouts, defenders in the hills, Forward a day and a week, saved ship loadouts, SM-2 and SM-6 in Tomahawk cells | PR 218 |
| Stealth counts in strikes on the map; clearer loss reports | PR 217 |
| Land units of every nation, sea traffic in busy waters | PR 216 |
| A 777 freighter in GCO's airlift | PR 215 |
| GCO CAMPAIGN on the main menu | PR 219 |
| Speeds of the Powered JDAM, GBU-53 and GBU-54; warheads of 22 weapons | PR 220 |
| Medals that have to be earned (`MedalsEarned`), newspapers for both sides and names that fit 2028 (`WorldPress`) | this branch |
| Armies with a front of their own are not shipped to another one; taking a place counts as a victory | this branch |
| F11, Ground picks a country first; the window of "Own..." is readable; names without working notes | this branch |
| Runtime 1.38.0, MNO Ground War 1.1.0; the other two plugins are built with them because they pin the Runtime's hash | this branch |

## Left out

- PR 221, the encyclopedia's one-page PDF, came after the plugins were tested.
- No warning yet when a carrier has none of the weapons of an own loadout.
- The dark gap over Arctic Canada on the campaign globe.
- Russian Submarines' renamed round `wp_ss-n-27a_sub_mw`: MNO's correction for it still does nothing.
- US battalions fight with the BGM-71C and the M109A2, the closest units in the collection.
- Raw weapon names in the ship weapon list, and eight named ships without a hull.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the four plugins (.NET SDK 8.0.428).

    python3 docs/releases/1.2.27/rebuild.py --check
    python3 docs/releases/1.2.27/rebuild.py --item-list FILE

## To see in the game

`docs/playtests/repairs-after-1-2-26-20270102.md`, `land-units-20270102.md`, `sea-traffic-20270102.md` and `loadouts-20270101.md`. Besides those: the GCO button on the main menu (the first time, after Back, and after leaving a campaign), a newspaper's front page, F11 Ground's "Country" line, and the frame rate of a battle in a busy sea lane (1.2.26 ran at 38 to 42 frames a second off Crete).
