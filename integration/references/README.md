# Unit references

Published figures for MNO's most-used units, next to the values the game
actually loads. Started 17 Dec 2026 for MNO 1.1.

| File | What it is |
|---|---|
| `units.tsv` | the units checked: unit id, kind, English Wikipedia article, the variant the article's figures describe |
| `build_unit_references.py` | `fetch` downloads each article's current revision and keeps only its specification fields; with no argument it compares them with the game offline |
| `extracts.json` | the kept fields, with the revision id, revision time and permanent link of every article |
| `UNIT-REFERENCES.csv` | one row per unit and figure: game value, the file that sets it, published value, difference, flag, source link |
| `REVIEW.md` | the rows that differ by more than the tolerance, with a reading of each |

## How the game values are read

`integration/common/effective_ini.py` assembles each unit the way Sea Power
0.9.3 does (all `#!extend` files first, first value wins, across every mod in
load order), so the game value is the one a player gets, and the `game_file`
column names the file that sets it. That file is often an author's mod, not
ours: a difference there is a note for the author or for a SEST override, not
a bug in MNO.

## What the figures mean

* **Speed.** Ships: the largest published speed against
  `[Physics] MaxForwardVelocity`. Aircraft: the game key is
  `MaxSpeedAtSeaLevel`; most articles give the maximum at altitude, so a jet
  that is fast at altitude and slower at sea level shows a large difference
  that is correct. Where the article gives a sea-level figure (the F-35's
  700 kn) that one is used.
* **Range.** The game's `SpeedAndRange_Cruise` range is a clean,
  internal-fuel cruise range, and since 0.9.3 it also sets the engine bypass
  the flight model solves for (see `integration/modern-aircraft/README`).
  Articles mix ferry, combat-radius and internal-fuel ranges, so range has the
  widest tolerance and every range row needs reading before acting on it.
* **Displacement.** The largest published figure, normally full load (or
  submerged for a submarine), against `[Physics] Displacement`.

## Sources and licence

Wikipedia is used as the index to the primary sources (navy fact files,
maker brochures, Jane's) that each article cites; the permanent link in every
row opens the exact text the comparison used. Only figures are stored here;
the articles stay on Wikipedia under CC BY-SA 4.0. Wikimedia's REST and action
APIs refuse shared cloud addresses (HTTP 429), so `fetch` reads the plain
history and raw pages, one request every three seconds, and caches the raw
wikitext outside the repository (`~/.cache/sest-unit-references`).

Nothing in this folder changes a game file. A value is changed only after a
person has read the row, the cited source and the mod that sets it.
