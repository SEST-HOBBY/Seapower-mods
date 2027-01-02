# Modern Naval Operations 1.2.27

State on 2 January 2027: **published at 11:36 UTC** through the game, on the owner's word of 10:18 UTC ("And it should go on Steam. And everything updated online."). The upload folder matched the item list, 7,601 of 7,601 files. Description, change note, Known issues, READ FIRST, mod list and collection text were read back from the public pages and match. Any further Steam update needs a new word from the owner.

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

## Run in the game before publishing (beta 261216b, 255 entries)

Passed:

- clean start; GCO CAMPAIGN on the main menu the first time, again, and after leaving a campaign; New game and Load, also of a career from 1.2.26;
- F11 Ground: Country, From and How, an order accepted;
- an own aircraft loadout: its window readable, a name with spaces typed while the game stayed paused, launched at once without an error;
- a battle off Jask with 22 civilian ships: 33 to 35 frames a second at x1, about 30 at x3 (1.2.26 had 38 to 42 off Crete);
- mission editor, Burke Flight I of U.S. Navy 2027: the Saved loadouts line shows, SM-2 and SM-6 are offered in the Tomahawk cells;
- the battle for Al Abraq: the defenders stand and shoot, the battle runs to its end, report DEFEAT (all eight of our vehicles lost, none of them led by hand).

Found and repaired before publishing:

- Two sunk tankers counted as enemy capital ships and brought a Navy Cross and a unit citation (`Medals.cs`). The repair is tested against Dynamic Campaign Mod's own classes, **not seen in the game**.
- After a minute at Al Abraq the game said that no enemy remains and offered to end the battle (`WorldAttack.cs`). Seen repaired in the game.

Not tried in the game: a VICTORY at a place taken, a newspaper's front page, the speed of the Powered JDAM, the default game version.

## For a later update

- Dynamic Campaign Mod's war will counts a sunk tanker as a capital ship too.
- A drop "15 km out" on tiny Siri Island; "West Germany" in F11 Ground's list of countries.
- Eight vehicles against a garrison with a 2S19 lose in three minutes when left to themselves: look at the balance.

More to look at: `docs/playtests/repairs-after-1-2-26-20270102.md`, `land-units-20270102.md`, `sea-traffic-20270102.md` and `loadouts-20270101.md`.
