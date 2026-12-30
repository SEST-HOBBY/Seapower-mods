# Modern Naval Operations 1.2.19

State on 30 December 2026: **test build, not on Steam and not run in the game.** Publishing needs the owner's word.

An update of Workshop item 3849057685, over the published 1.2.18: 12 files are written, none is new and none is removed; the item keeps 7,395 files. The three SEST plugins are built anew (Runtime 1.30.0), and MNO Loader stays 1.2.5, so Keel asks no question. Required Items, the collection and the load order stay as they are.

Never publish this folder, the update files or the development tree as a whole Workshop item. The publishing copy is the installed 1.2.18 item with these files laid over it.

## What is in it

| What | Source |
|---|---|
| Strike planner (Ctrl+F8) made anew (owner, 30 December: "I didn't see a clear way to add my ship or aircraft from my list"; choice on the card: "Also fly aircraft into range"). Own ships and aircraft from a list or by right-click, several targets in one plan with a timeline, aircraft in the air that are out of range fly to a launch point and fire on time. Aircraft on deck are listed; the player launches them. Added units leave the list for the plan, and a plan starts at once or at a set time for its first order or its hit (owner, 30 December: "can you remove it from the menu so that you can just quickly add them", "timed attacks for future times"). `StrikePlanner=0` turns it off | PR 167, `integration/beta-feature-parity/runtime/StrikePlanner.cs`, `StrikePlannerView.cs`, `StrikePanel.cs`, `StrikeMenu.cs`, `StrikeRules.cs` |
| A slow battle's clock keeps closer to real time at normal speed (owner, 30 December: "each second is about 2 real seconds"): below 30 frames a second a frame may make two steps. On by the coordinator's choice; the owner has not decided on it. `ClockCatchUp=0` turns it off | `integration/beta-feature-parity/runtime/ClockCatchUp.cs`, `docs/playtests/clock-catch-up-20261230.md` |
| Formation Manager can be stretched sideways (owner, 30 December: "It'll only stretch down or up"): the game stops the window at a width of 400; MNO's layout and the stock one may now be as wide as the game's picture | `integration/beta-feature-parity/ui/FormationBoard.cs`, `FormationBoardRules.cs`, `FormationUiMode.cs` |
| See-through button on every window with a title bar (owner, 30 December: "implement the same transparency to solid percentage feature on the formation manager to all other windows") | `integration/beta-feature-parity/ui/WindowFade.cs`, `WindowFadePainter.cs`, `WindowFadeRules.cs` |
| Several missiles in flight retargeted at once from the tactical map (owner, 30 December: "is there a way to group select or highlight an area"). `SalvoSelect=0` turns it off | `integration/beta-feature-parity/runtime/SalvoSelect.cs`, `SalvoSelectRules.cs` |
| Map and Formation Manager select together, in MNO's layout (owner, 30 December: "when selecting target on the map or a formation on the map, the formation manager should update and highlight", "and vice versa") | `integration/beta-feature-parity/ui/FormationBoard.cs`, `FormationBoardRules.cs`, `FormationBoardView.cs` |
| F11's Compact and Details views in a mission are clearly different (owner, 30 December: "not different at all, really") | PR 168, `integration/beta-feature-parity/runtime/CostBoard.cs`, `CostBoardRules.cs`, `CostWindowState.cs`, `NativeCombatSurface.cs` |
| F11 on the GCO map has the look of the mission's cost window on all six pages (asked for by the owner on 30 December, handed in by the combat costs thread) | PR 168, `integration/beta-feature-parity/runtime/PageBoard.cs`, `PageBoardRules.cs`, `WorldOperations.cs` |
| BASES list in the campaign's bottom bar, a second click opens a chosen base, tutorial texts to match (owner, 30 December: "Going to sudo bay in lesson 2 of the guide should be an easier experience"). `BaseList=0` turns it off | `integration/beta-feature-parity/runtime/BaseList.cs`, `BaseListRules.cs`, `integration/world-sandbox/sest-tutorial.json` |

## Files

`update.json` (format 4) names the files with their SHA-256 and the bytes they replace. `build-receipt.json` names the sources and references of the three plugins; two builds gave the same bytes, and the same tools rebuilt 1.2.18's published plugins byte for byte.

    python3 docs/releases/1.2.19/rebuild.py --check
    python3 docs/releases/1.2.19/rebuild.py --item-list FILE

## Checks

Outside the game, on the sources of these plugins: the review tests, 97 of 98 passed (Dynamic Campaign Mod 1.0.7, game 261216b). The one left, `resupply-menu`, could not run because [CT] UNREP's file was not at hand; its code is the same as in 1.2.18, where it passed. The strike planner's own tests also checked the game's members on the default version 261116. This release's own test passes.

Not run: anything in the game.
