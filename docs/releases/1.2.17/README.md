# Modern Naval Operations 1.2.17

An update of Workshop item 3849057685, over the published 1.2.16 with hotfix 2: 228 files are written, 142 of them new, and 10 are removed; the item then has 7,510 files. The three SEST plugins are built anew (Runtime 1.28.3), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items (214), the collection (215) and the load order stay as they are.

Candidate of 29 December 2026. NOT published: publishing waits for the owner's word.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.16 item (hotfix 2) with these files laid over it and the removed ones taken out.

## What is in it

| What | Source |
|---|---|
| Seven partner F-35As (Germany, Norway, Netherlands, Poland, Denmark, Italy, Japan) stand on `raaf_f-35a_blk4` of Euromod's Royal Australian Navy mod (3820759806), with every loadout rewritten for its places. Loadout keys are unchanged, so saved careers keep theirs. A player's report of 28 December | PR 157, `integration/world-sandbox/own_aircraft_europe.py`, `own_pacific.py` |
| Names of MNO's own rounds, derived from the packs instead of a copy of 30 November | PR 157, `integration/edition/refresh_names.py` |
| MNO's own modern US, Chinese and Russian air bases and S-500, aliases of the game's units with the same ids | PR 152, `integration/own-units` |
| Modern Hellenic Air Force R0.44: C-130H, C-27J, EMB-145H Erieye and AS 332C1 in GCO, with F11 prices | PR 156 |
| Four mod updates of 27 to 29 December: Royal Navy Expansion (3491248180), THE REDFOR MOD (3732654992), Russian Submarines and German Navy (3575847216), with F11 prices, and the 949AM on Russia's GCO purchase list | PR 158, `docs/playtests/four-mod-updates-20261229.md` |
| Cargo pools for 512 mod weapons, which [CT] UNREP 0.2.20 lacked on the default game version; no ballistic missile is handed over or reloaded at sea | PR 159, `integration/common/unrep_rounds.py` |
| "Show ranges" in the right-click menu of own units and identified contacts (owner, 29 December: "it doesn't seem to show the contact ranges for the unit's weapons or sensors"). The entries had left with Better TacMap in 1.2.14 | PR 161, `integration/beta-feature-parity/runtime/RangeMenu.cs` |
| F11 in a mission: its own title, and the campaign's costs so far on each side's card. The original tracker's window no longer flashes while a mission loads or closes (owner, 29 December: "Combat Costs flashes with its old original mod UI. I don't like this.") | PR 160, `integration/beta-feature-parity/runtime/CampaignSoFar.cs` |
| 109 small files with the measured hull sizes. In 1.2.16 eighteen Spanish and German hulls had lost theirs on the beta with their whole-file copies. The 118 copies still in the item stay until the sizes have been seen in the game | branch `claude/project-thread-y16x4u`, `integration/replenishment/measured-sizes.json` |
| Sea ice on the battle's tactical map: the fill is drawn as outlines in short paths, as on the mission editor's map. At 81.5N the heaviest band was not drawn; the length of its path is the likely cause, not a proven one | `integration/beta-feature-parity/runtime/SeaIceMap.cs`, `EditorMapRules.cs` |
| 27 nuclear rounds name one of the game's own explosion classes. The game reads it only when the Expansion Pack's picture is missing | `integration/nuclear-weapons/build_pack.py` |

Removed: the seven `aircraft_overwrite/<nation>_f-35a_SEST_stat.ini`. They corrected the aircraft the partners stood on before.

Euromod's Anchorchain Expansion Pack (3784474738) was gone from Steam on 29 December 2026. It stays in the lists; no mission, base or GCO unit of MNO needs a unit from it. It also carries Combat Cost Tracker, which draws F11: a player without the pack needs the standalone one (3807187341, retired from the Required Items in 1.2.14 because the pack has it).

The four Workshop items the own units stand in for (3592460366, 3631042692, 3629269283, 3496055699) stay Required Items until the units have been played.

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `update/` holds the campaign read-me, worked out on the published one.

    python3 docs/releases/1.2.17/rebuild.py --check
    python3 docs/releases/1.2.17/rebuild.py --item-list FILE

`build-receipt.json` names the sources and references of the three plugins.

## Checks

Outside the game: the review tests (89 passed, 0 failed), this release's own test, and the repository checks on the packs. Two of the repository checks fail for reasons that are older than 1.2.17: `test_powershell_scripts` in the build machine's own setup, and the strict release-consistency check, which also fails on `feature/mno-r16`. The packs were not rebuilt from scratch in one run after the last merge; the parts that changed were.

In the game, 29 December 2026, one start on the public beta (0.9.3-261216b) with these files over the installed item:

- 215 of 217 mod folders ran, SEST Runtime 1.28.3 started, one mission was left for another without an error in the log.
- 81.5N in March: the heaviest ice is filled on the tactical map, close up and zoomed out (log: every band's patches drawn).
- "Show ranges" on an own frigate: Farthest weapons, Radar reach, Each weapon, Each sensor and Hide are there; Farthest weapons draws its rings and Hide clears them.
- F11: new title; weapons fired, ships lost and stores lost aboard were counted. The original tracker's window was in none of the pictures taken while a mission loaded and closed.
- German F-35As: Intercept260 shows six AIM-260 and two AIM-9X, Malice424 two AIM-260 and two AIM-424, with names.
- [CT] UNREP takes over the USNS Henry J. Kaiser's supplies from MNO's own system (log).

Not seen in the game: a finished supply transfer, the campaign's costs on the F11 cards, the hull sizes (Sonar Test was not in the main menu), the other partners' F-35As and the look of any F-35A, MNO's own air bases and S-500, the new Hellenic, British, Russian and German units, the stand-in explosions, and the default game version (0.9.3-261116).

