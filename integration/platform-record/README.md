# Platform record

MNO's published figures for real ships, aircraft and weapons, kept apart from
Sea Power so they can be used with another game. Nothing here is part of a
build: players see no change.

| File | What it is |
|---|---|
| `platforms.json` | One entry per source article, under an id of MNO's own, with its figures and the exact article revision. No Sea Power file, mod or game number is in it. |
| `sea-power-map.json` | Which Sea Power file stands for which platform, how it was matched, which figures do not fit that file, and whose file it is. |
| `platform-ids.tsv` | Gives out the ids. An id means nothing by itself, never changes and is never used again. |
| `wrong-matches.tsv` | Files the reference sheets match to the wrong article, with the reason. They are left out. |
| `build_record.py` | Writes the first three from the sheets in `integration/references`. `--check` compares without writing. |

Another game needs only a map of its own beside `platforms.json`, in the format
of `sea-power-map.json`.

## Limits

- The figures are the ones MNO has a source for: size, weight, speed, ceiling,
  engines, range and warhead. Nation, service years, sensors and weapon fits
  are not in it, because MNO has those only from the game's and mod authors'
  files.
- One entry is one English Wikipedia article, so its figures may describe one
  variant. `does_not_fit` in the map names the cases a review found.
- Most files were matched to an article by name. All names were read through
  once, on 25 Dec 2026, and the wrong ones went into `wrong-matches.tsv`; the
  match of each single file was not checked against its picture or its data.
- `estimates` marks figures for platforms that are unbuilt or whose figures
  are not published.
- The map gives no right to use a mod author's file. Permission for the
  Workshop covers the Workshop.

## Changing it

Correct a figure or a match in `integration/references`, then run

    python3 integration/platform-record/build_record.py

and commit what changes. `tools/tests/test_platform_record.py` fails when the
record and the sheets disagree. If a wrong match is corrected in the sheets,
the script asks for its line in `wrong-matches.tsv` to be removed. If an
article is renamed, edit its name in `platform-ids.tsv` and keep the id.
