# Complete SEST combat costs — private playtest, 24 October 2026

The owner's request is complete pricing coverage, including estimates. The final catalog prices every resolved collection and vanilla weapon, vessel, aircraft and land-platform reference in both price modes. It preserves Claude's checked prices through commit `374634bc`; the remaining fields use explicit SEST comparisons or replacement models. Coverage is not a claim that every figure has an independently verified procurement source.

| Kind | References | Historical known | Current known |
|---|---:|---:|---:|
| Weapons, expendables, pods and tanks | 2,170 | 2,170 | 2,170 |
| Surface vessels and submarines | 937 | 937 | 937 |
| Aircraft and helicopters | 756 | 756 | 756 |
| Land vehicles and installations | 502 | 502 | 502 |
| Total | 4,365 | 4,365 | 4,365 |

This is the resolved reference inventory, including vanilla, collection content and explicitly non-procured helpers. It is not a count of unique real-world designs or physical objects in a mission. New Workshop or game exports require another rebuild and coverage check.

## Where to inspect prices

- `cost-list.csv` and `cost-list.md`: all references, both USD values, categories, field methods and provenance.
- `coverage.json`: machine-readable coverage, extensions, model choices and receipts.
- `backlog-resolution.md`: installed prices for all 377 unique references in the original 381-row attachment. Four references appeared twice in that attachment.
- `integration/combat-costs/coverage-policy.json`: versioned models, sources, CPI assumptions and sensitivity bands.
- `integration/combat-costs/mappings.json`: Claude's checked mappings and researched estimates, retained as the conservative first stage. Its `land` list (24 Oct 2026, 15 checked land prices) is the land catalog's first stage too; the models only fill a field it leaves blank, and a checked current-only price gets a CPI backcast rather than an unrelated model figure.
- `not-yet-confirmed.md` and `integration/combat-costs/research.json`: original research decisions. Filling a gap with a model does not confirm a rejected or unchecked candidate.

## Pricing rules

Every previously usable selected price, including an explicit zero, is preserved. Existing author blanks and invalid values receive a labelled SEST estimate under the owner's later request. A per-field override is emitted only where an inline blank would otherwise mask the new price. There is no global switch forcing every author value to SEST's value.

Tracker 0.7.1 precedence is reproduced: `Override<Field>`, then the entry's `OverrideInline`, then `[Costs] OverrideInline`, then false. A missing preferred key falls back; a present blank or invalid value does not. Current prices never silently borrow historical values. Original reference years are retained for copied or checked prices. A model's historical value is a rounded CPI backcast to its configured service year where available; absent a year, it is explicitly a 2026 replacement proxy. The CPI 334.4 used for 2026 is a Q2-based estimate, not a completed annual observation. Sparse historical CPI anchors are interpolated.

The 92 models are broad gameplay material-replacement estimates. Typical sensitivity is half to twice the central estimate, and a quarter to four times for designated future/fictional designs. These bands are not statistical confidence intervals. Models are rounded to three significant digits and should not be read as invoice precision. Sonobuoy and launcher hardware models use indexed primary Navy/DoD budget excerpts as comparators; those figures are not item-specific contract confirmations for every exported variant. All model sources and limitations are in the policy.

A fitted platform excludes separately charged ammunition, embarked aircraft, removable pods, carried fuel and cargo. A pod estimate covers hardware; its rounds are separate. Drop tanks price the tank hardware, not fuel consumption. Visual/control effects, ejected people and transfer/spawn processes have explicit included/non-procured dispositions; personnel are never monetized. Physical equipment such as land-based infantry hardware has its own material estimate. No campaign acquisition points, flight-deck ammunition points or `ammo_prices.csv` scores are treated as USD.

## In the game

**Since 28 Oct 2026 the pack ships SEST Runtime Fixes 1.5.0**, captured from the owner's PC, where it has run since 27 Oct; its source is not in the repository (`integration/runtime-fixes/README.md`). Its pricing, inventory capture, history and stores carry-over are the code described below, IL-identical, but it replaces the displays. F11 opens SEST's own game-styled windows: in a mission, read-only category totals, quantities and cost details, drawn instead of the tracker's own panel; between Task Force missions, the cumulative totals and every completed mission. They move by the title bar, resize at the edges, remember their placement and, with Pop-Out Windows 1.0.1 and a second monitor, pop out. The task-force debrief shows three rows, `Cost: Mission`, `Cost: Campaign` and `Details (USD)`, with the detail in F11. The paragraphs below on F11 in a mission, F11 in the Task Force menu and the debrief's Combat Cost rows describe 1.2.0, the build before it.

**Campaign so far, in a mission (29 Dec 2026, not released).** In a mission F11 counted that mission only, under the title CUMULATIVE COMBAT COSTS, so in a new campaign it looked like a running total that did not run. The mission window is now titled COMBAT COSTS: THIS MISSION, and each side's card has a second line, `Campaign`: the completed missions of the loaded campaign save plus this one. The card's hint says how many missions are in it. A replayed mission is not added again, because the campaign keeps its first completed result. Global Command Operations battles add this save's recorded battles in the same way. Outside a campaign there is no such line. The window on the campaign map keeps its title and its contents. The completed missions are read once for each battle; if that fails, only this line is left out (`integration/beta-feature-parity/runtime/CampaignSoFar.cs`).

**The tracker's own panel stays hidden (29 Dec 2026, not released).** The tracker takes a mission as running while it still loads and while it closes. MNO's window cannot be drawn then, and until now the tracker's panel showed in its place for a moment. It now stays hidden for as long as F11 is MNO's, with the Expansion Pack's tracker and with the standalone one, and returns only if MNO's window fails.

**F11: original Combat Cost Tracker.** SEST extends the author's weapon, ship and aircraft catalogs without modifying or redistributing its DLL. Chaff, flares, noisemakers, sonobuoys, tanks and pods receive explicit valid categories, so they are no longer silently discarded by the default `Ignore` category. The category list exposes Gun, Decoy, Sonobuoy, Fuel tank, Pod and Other rows; the existing currency, overlay position, hotkey and price-mode settings are retained. A device contributes when the game's expenditure or loss records report it; its mere presence on a unit is not an expenditure.

**F11 in a mission: this mission's costs.** The tracker's own panel, unchanged by SEST's plugin.

**F11 in the Task Force menu: the campaign's costs.** Between missions, F11 opens SEST's campaign panel at the middle of the screen's left edge, in the tracker's style, clear of the mission information on the right; F11 closes it. It shows the completed missions' Player and Enemy totals (weapons, ships, aircraft, land, and stores lost with destroyed units) and one line per completed mission, the latest ten listed. It is information only, with no tabs or buttons, at the owner's request (24 Oct 2026). Tabs, Last games and F10 are retired.

**Stores lost carry through the campaign.** Each completed mission's lost stores and full expenditure are written into the campaign `.sav`. Until 24 Oct 2026 they reached only the game's temporary campaign state, which the game rebuilds from the `.sav` whenever the campaign loads, including when the next mission launches, so the first mission's stores disappeared. A mission completed before the fix takes its stores from SEST's local record of that game (`AppData/LocalLow/Triassic Games/Sea Power/SEST/combat-history-v1.txt`), but only when exactly one completed record of that campaign and mission matches its losses; otherwise they stay `+ ?`. The record is local to this PC and holds raw quantities only; a crash can lose the latest unflushed game.

**Task-force campaign debrief:** additional Combat Cost rows show Player and Enemy weapons, ships, aircraft, land and lost stores, this mission, and completed-campaign totals. It reads the saved native debrief records and reprices their quantities with the currently selected price mode/catalogs. Completed missions count once. Reopening a debrief does not write a save, and replaying a completed mission retains its prior supplemental record. This is a completed-mission material-loss account, not a sum of every failed/retried attempt or a running operating budget. The campaign map's Situation tab is unchanged.

The new SEST inventory module captures remaining itemized ammunition before a registered platform loss. It independently retains raw expenditure counters, including types omitted by the native saved weapon report. Mid-mission save/load and campaign completion write versioned SEST quantity keys alongside native data; no USD totals are stored. The native loss/weapon records remain authoritative and are not rewritten. Native tracker display failure does not uninstall this separate capture.

`+ ?` means a price or quantity is unavailable. Old saves can be repriced for their existing native records, but missing magazines cannot be reconstructed. Virtual flight-deck stock pools are points rather than item counts; since Runtime 1.10.1 (19 Dec 2026) a lost ship's deck stock is recorded as `deck/<round>` quantities of the rounds its own air group loads (a SupplyCategory count as that many rounds of that category, split by how often the loadouts carry each; the points pool as the loadouts' average points mix, rounded to whole rounds) and shown as "(deck stock, est.)". It stays `+ ?` only where the air group loads nothing that fits. An aircraft lost aboard its ship counts as captured with no stores of its own. See `integration/beta-feature-parity/runtime/DeckStockRules.cs`. Cargo, operating fuel burn, crew, repair costs and damage-short-of-loss are outside the account. These are material limitations, not zero-cost claims. Land costs and registered parked-aircraft losses appear in the campaign panel and the debrief rows; the in-mission panel keeps the author's own scope.

## Runtime and validation

The new module accepts only the previously inspected Sea Power 0.8.7 Build 261021 native assembly hash `eab2297ba92c6013958bdb2cf16d5794a4731330818ce353f89dc2241e16a3bd`. Anchor Chain, Combat Cost Tracker and SEST must be enabled before a full game restart. An unrecognized game build leaves the runtime plugin inactive with a log message; cost data remains installed.

The F11 campaign panel additionally accepts only the captured Combat Cost Tracker **0.7.1** DLL hash `74afa9028fc0c52b93f415263504f51ecf8d056a624feaebcc8053ba5a1c0ac3`. With an unfamiliar tracker the tracker works as before and the panel stays off. No tracker/game DLL is redistributed or edited on disk. Enable `CumulativeCombatCosts=1` in `plugins/sest_runtime.ini` (the default), along with the inventory/debrief options, and restart.

On 24 Oct 2026 the verifier was run on the exact 0.8.7 game DLL (`eab2297b…`), not in comparison mode: 58 method signatures, 15 positional argument orders, 22 fields and 23 properties. The exact tracker contract check passes the 3 methods and 9 fields the panel binds. On the PC on 24 Oct 2026 the owner reported the Task Force panel at the middle of the left edge and the stores carry-over working (card steps 4, 6 and 7, `docs/playtests/campaign-costs-panel-20261024.md`); its other steps were not reported.

1.2.0 was built with `SEST_MONO_PREFIX=<mono-prefix> python3 integration/runtime-fixes/build_plugin.py`, then `python3 tools/build_all.py --from-scratch`; while the shipped DLL is the captured 1.5.0, `build_plugin.py` refuses to replace it. Mocked regressions cover the original corrections and pricing, accepted losses, save/load, replay preservation, the copy into the campaign `.sav`, recovery from the local record, raw-history persistence/repricing, the F11 panel lifecycle and GUI cleanup. See `data/campaign-costs-panel-review-20261024.json` for final checks and the PC result.

## Earlier review

`tracker-review-20261024.md` records the original DLL review. The initial suspected decoy crash was refuted: missing categories defaulted to `Ignore`. The tracker still has a session-wide display-failure shutdown path; the SEST quantity capture is independent; the new views extend the original F11 component. `campaign-costs-design.md` retains the original read-only proposal, with an implementation update explaining the additional quantity capture.
