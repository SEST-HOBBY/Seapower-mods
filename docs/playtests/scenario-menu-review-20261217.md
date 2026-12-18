# Scenarios menu review, 17 Dec 2026 (MNO 1.1)

Every campaign mission ships twice: under `campaigns/<slug>/missions/` for the
campaign and under `missions/<folder>/` so it is listed in the Scenarios menu.
The owner asked that each one play as a normal mission when someone drops into
it from there. This review read the game's own loader (Sea Power 0.9.3 build
261216, `Seapower-Scripts.dll` adc9a567) for what a mission gets from a
running campaign and nowhere else, and checked all 84 Scenarios copies
against it.

## What the campaign supplies and the Scenarios menu does not

- **The bought force.** `SceneCreator` builds it only when a `LinearCampaign`
  has a `playedMission`; a Scenarios copy carries no `[File]
  LinearCampaignSavePath`, so every `Taskforce1` section loads as written.
  Covered since 15 Nov by the Scenario task group (`STANDALONE_ESCORTS`).
- **The campaign's variables.** `ReadCampaignVariables` reads the campaign
  state first and the mission's own `[CampaignVariables]` second, keeping the
  campaign's value where it has one. From the Scenarios menu only the
  mission's section exists. `CheckVariableCondition` returns false for a
  variable defined nowhere, so `SpawnByVariableAND=X,IsFalse` and `X,IsTrue`
  both fail.
- **Air tasking.** The campaign swaps each placeholder (`TaskForceModeAirTasking
  Role/Slot`) for the aircraft and fit the player tasks, or drops it. From the
  Scenarios menu the placeholder flies as written.
- `CampaignTag` and `SpawnDifficulty` are tested only inside a campaign. No
  SEST mission writes either.

## Findings and fixes

| # | Problem in the Scenarios copy | Copies | Fix (`integration/campaign/build_pack.py`) |
|---|---|---|---|
| 1 | Consequence units missing: a reader never declared the variable it spawns against, so every unit gated on "it did not happen" was absent (SW12 without the Fujian group, Second Ring without the defences Open Door left standing, TS11 without either priority's element) | 15 | Every mission declares each variable it reads, `False` ("did not happen"). The campaign keeps its own value where the writer was flown |
| 2 | The escort copied the anchor's hull: two FFH 152 HMAS Warramunga, two Jose Rizal, two Tipu Sultan | 38 | `variants=` order of real hulls per campaign; the escort takes the first no blue unit sails. Antonio Luna FFG-151 is named by `names=` (the mod's names file has no `Variant2=`) |
| 3 | Escorts sailed at weapons Free beside a lead at Hold or Tight (Ayungin's "fire on nothing", the Tight identification missions) | 28 | Escorts carry the lead's `weapons`, `radars` and `skill` |
| 4 | Weapons Free ("one ship of your choosing", `max_units=1`) got a second Anzac | 1 | A window's `max_units` caps the task group, the anchor counted |
| 5 | Strike placeholders flew fighter fits: SW05's "Maritime Strike" F-35As carried AIM-120 only, TS09/TS11's Super Hornets MurderHornetCAP | 3 (8 aircraft) | `standalone_fits`: a placeholder with no declared fit whose automatic fit its row does not offer takes the row's first offered fit, anti-ship first on a strike row. Declared fits (TS11's MALD-N) stay |

Each Scenarios copy that plays differently from the campaign now says how, in
its description and in a **SCENARIO PLAY** section of the briefing after
FORCES, for example: "Played from the Scenarios menu there is no force
allocation: FFH 152 HMAS Warramunga leads alone. The air tasking is filled for
you: 1 MH-60R RAN (Ship's Flight), 2 F-35A (Maritime Strike)." A mission that
reads an earlier result adds "Results carried from earlier operations count as
not achieved."

### Campaign effect of fix 1

Only where the writer was an optional or alternative operation the player did
not fly, and now as each mission's own design note says:

- Sulu Line 05: the spotter drone is there unless The Okean (03A) was taken.
- Sulu Line 06: the drone yard's survivors are there unless The Drone Yard
  (05A) struck it.
- Southern Watch O10: the S-350 cover stands unless Second Ring brought the
  ring down.
- Tasman Shield 11: "Whichever optional priority was not held, that element is
  here" - the element of the priority not flown now appears.

O3 and O4's bonuses (`IsTrue`) are unchanged: still only after those
operations succeed.

## Gates

- `integration/campaign/test_build_pack.py` class `StandalonePlay` (8 tests):
  escort hulls, the cap, the stance, Weapons Free's fits, every placeholder's
  fit on its row, every read variable declared `False` in both copies, the
  SCENARIO PLAY note only in the Scenarios copy.
- `bp.standalone_extra` allows a placeholder's `LoadoutVariant` to differ;
  the test suite allows the briefing pages to differ by the SCENARIO PLAY
  block only.
- `tools/check_campaign_coverage.py` skips `sest_intel.ini` (CampaignIntel's
  sidecar), which had stopped it since the 1.0 intel merge.

## In-game check (PC)

From **Scenarios**, with the game's own campaign state untouched:

1. **Southern Watch 05 - Weapons Free**: Warramunga alone; two F-35A with JSM.
2. **Southern Watch 12 - The First Ship Through**: the Fujian group is at sea.
3. **Sulu Line 03 - Ayungin**: Jose Rizal, Antonio Luna and Conrado Yap, all at
   weapons Hold; nobody fires on the cutters.
4. **Tasman Shield 11 - Approaches**: both the northern (Type 056A and Nan Hai
   27) and southern (Type 054A) elements present.
5. Any briefing above: SCENARIO PLAY section after FORCES.
