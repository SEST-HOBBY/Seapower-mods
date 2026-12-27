# Modern Naval Operations 1.2.14

An update of Workshop item 3849057685, over the published 1.2.13: 81 files are written, 23 of them new, and 3 are removed; the item then has 7,101 files. MNO Loader stays 1.2.4, so Keel asks no question. Nine Required Items leave (owner, 27 Dec: "Clean up outdated and required items list for both the pack and collection.", and "Drop all four now" for the four tools MNO replaces), so the item asks for 213 (212 mods and MNO Loader) and the collection holds 214:

| Leaves | Why | What takes its place |
|---|---|---|
| Anchor Chain (3380210757) | its page sends players to Keel | R.A.T.S. Keel (3835527459) |
| Combat Cost Tracker (3807187341) | the same tracker and price lists come with another Required Item | Euromod Anchorchain Expansion Pack (3784474738) |
| MORE SU-24M VARIANTS (3716049886) | merged by its author | THE REDFOR MOD (3732654992) |
| Royal Navy Type 23 [OLD] (3378409795) | marked [OLD] by its author | Euromod - Modern British Navy (3599752717) |
| Royal Navy Lynx [OLD] (3373356293) | marked [OLD] by its author | MNO's own Wildcat (`integration/world-sandbox/own_royal_navy.py`) and Euromod's Lynx |
| Contact Log (3819427362) | MNO has its own | contacts window, Ctrl+F6 (`ContactsWindow.cs`) |
| Coordinated Strike Tool (3806686336) | MNO has its own | strike planner, Ctrl+F8 (`StrikePlanner.cs`) |
| Better TacMap (3768036424) | MNO has its own | map layers (`MapTools.cs`) |
| Group Manager (3818251045) | MNO has its own | Formation Manager layout and aircraft groups on the map (`AircraftGrouping.cs`) |

The four unit ids that would have gone with them (`rn_type23`, `rn_type23_refit`, `rn_lynx`, `wp_su-24sm3`) stay as old-save aliases, and `rn_wildcat` keeps its id, so campaigns in progress load. MNO's own windows stand aside while the old tool runs, so a player can keep one. The load order has 214 entries in the same order as before; the paste-in profile in LOAD-ORDER.txt is now called "MNO recommended order", like the one the Mod Manager offers.

Published on Steam 27 December 2026, 14:27 UTC, through the game's own uploader. The uploader could not measure ger_ffg_f126_ffbnw and rnn_ddg_zeven, because their authors' files name a model part that is not there; both keep their earlier sizes. It measured `ammunition/usn_aim-9x.ini` again, so the live file is the one 1.2.13 already had and not the repository's copy; the measured sizes are the only difference. Required Items (213) and the collection (214) were compared with `data/mod-list.tsv` on the public pages afterwards: the same.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.13 item with the changed files laid over it.

## What is in it

| Part | Source |
|---|---|
| GCO: amphibious landings for every navy, transports for airlifts at every depot | PR 126, `WorldLift.cs` |
| F11 combat costs without a known tracker, and as a window to click on; aircraft groups on the map | PR 127, `F11CombatCosts.cs`, `CostBoard*.cs`, `AircraftGrouping.cs` |
| Mod Profiles show MNO's version and mark outdated profiles; the mod list with what each mod is for | PR 128, `LoadOrderOffer*.cs`, `tools/make_mod_list.py` |
| MNO Gallery from the campaign's Encyclopedia entry, the menus and Ctrl+F1 | PR 129, `GalleryLink.cs` |
| GCO: unit lists sorted by year, name and price; 364 missing years | PR 130, `WorldUnitLists.cs` |
| F-47 Aurora for 2028, F-47A Talon and F/A-38A Specter hidden, F/A-47 Aurora for carriers (what-if) | PR 131, `integration/modern-aircraft/review_f47.py`, `integration/world-sandbox/own_us_navy.py` |
| GCO land war: reinforcements on their days, four ports, the player's next division, the Land war page | PR 132, `WorldLandWar.cs`, `LandWarRules.cs` |
| Ten canals and straits open in GCO and in battles | PR 133, `Straits*.cs`, `CanalRoutes.cs`, `integration/world-sandbox/shipping_canals.py` |
| Runway damage in the battle report and on the campaign map | PR 134, `BaseDamage*.cs` |
| GCO: missiles from pallets at their own speed and count, missiles in flight move on by a battle's time | `PalletStrikes*.cs`, `SalvosFlyOn.cs` |
| Shipyard and Land war lines beside Expanded Ground Forces 2.7.4 | `WorldShipyard.cs`, `LandWarRules.cs` |

The Runtime is 1.26.0. No author's file, model or texture is copied: the F/A-47 is an alias of the F-47 mod's own unit.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the plugin list and the campaign read-me, worked out on the published ones.

    python3 docs/releases/1.2.14/rebuild.py --check
    python3 docs/releases/1.2.14/rebuild.py --plugins BUILT_PLUGINS --out NEW_FOLDER
    python3 docs/releases/1.2.14/rebuild.py --item-list FILE

`build-receipt.json` names the sources and the three plugins as built (.NET SDK 8.0.428, MNO Loader 1.2.4). The same tool chain rebuilt 1.2.13's three plugins byte for byte first.


The from-scratch build of commit 92e35cc4c in a second checkout gave the committed output byte for byte.

## Play test

27 December 2026, 215 mods, without the nine that left, both game versions, with the files listed here. This was a short start check: the owner does the longer play test after publication.

On the stable Public Beta (261216b):

| Checked | Result |
|---|---|
| Start | 112 code mods run, none fails; canals, pallet strikes, missiles in flight and base damage report themselves installed |
| A Northern Watch campaign saved with 1.2.13 | Opens |
| A GCO career saved with 1.2.13 (own choice of nations) | Opens; nothing was saved |
| F11 on the campaign map, without Combat Cost Tracker | The new window draws, with prices |
| MNO Gallery entry | In Campaigns and in a campaign's top bar. In the main menu it appears only after another screen has been opened |

On the default version (261116):

| Checked | Result |
|---|---|
| Start | 108 code mods run; the same five authors' parts fail as with 1.2.13 (four of JMSDF Fleet, MV-22 Deck Operations) |

Not played before publication: everything else in the table above, among it a canal in a battle, a landing, an airlift, a runway put out, missiles from pallets, the F/A-47, MNO's Wildcat with Sea Venom and Martlet, and the four windows and layers that replace the authors' tools.
