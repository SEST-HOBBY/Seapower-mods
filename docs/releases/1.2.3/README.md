# Modern Naval Operations 1.2.3 (candidate, not published)

Work in progress on top of the published 1.2.2. Nothing here has been uploaded to Steam, and none of it has run in the game yet.

## GCO campaigns start on the default game version again

All three GCO campaigns of 1.2.2 list `usaf_e-3c` in their purchase list. Sea Power added the E-3C in Build 261204, on the public beta. The default public build (0.9.3 Build 261116) does not have it, and Dynamic Campaign Mod checks every non-ground purchase-list unit when a campaign starts, so on that build every GCO start stops with "this game has no usaf_e-3c". A player reported it on 22 December 2026.

1.2.3 leaves the E-3C out of the three campaigns: one purchase-list entry and one price each. No force, wing, yard or mission used it. The E-3A and E-3G stay on sale at the same tier and price. Players on the beta lose nothing else.

The E-3C is the only unit file the game gained between the 0.9.2 export and the Build 261216 export in `mods-source/_vanilla`, so it is the only base-game unit the default build lacks.

```bash
python3 docs/releases/1.2.3/campaigns.py --check
python3 docs/releases/1.2.3/campaigns.py --out NEW_FOLDER
python3 -m pytest tools/tests/test_workshop_123.py
```

[campaigns.py](campaigns.py) edits the frozen 1.2.2 copies in [../1.2.2/update](../1.2.2/update), not the world builder's output: the builders on the default branch still write the 1.2 world, and a plain build would undo the 1.2.1 and 1.2.2 campaign work. [campaigns.json](campaigns.json) records the SHA-256 of each published 1.2.2 file and of its 1.2.3 result, and the units left out with the reason. A changed base stops the edit, and so does a unit that a force or yard still names.

## Still to do at release

- One GCO career start on the default public build with the three new files, to confirm the fix in the game.
- `WORLD-CAMPAIGN-READ-ME.txt` and the Steam texts give 1,733 buy entries. With this change there are 1,732. The Gallery's GCO prices are regenerated from the campaigns at release.
- When the world builders are brought up to the 1.2.2 campaigns, take `drop_units` into the builder so the purchase list never names a unit the default public build lacks.
- The compiled plugins of this candidate are described in the candidate notes, not here.
