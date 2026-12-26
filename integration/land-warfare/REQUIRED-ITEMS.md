# The two land add-ons as Required Items

Decided by the owner on 26 December 2026, after the play test on both game
versions: Expanded Ground Forces (3847479552) and the DCM Construction Extension
(3849094699) become Required Items in the update after MNO 1.2.10. That is MNO 1.2.11 (`docs/releases/1.2.11`);
everything below is done there.

Done: `data/load-order.tokens.txt` (last two lines), `data/mod-catalog.json`,
`data/workshop-keep.txt`, and the pages generated from them.

To do with that update's record, once 1.2.10's own files are frozen in
`docs/releases/1.2.10/update`, because these carry the version:

| File | Change |
|---|---|
| `integration/edition/overrides/LOAD-ORDER.txt` | rows 222 and 223 at the end, then `tools/make_load_order_profile.py` |
| `integration/edition/overrides/REQUIRED-MODS.txt` | both as `library`; 219 becomes 221 |
| `integration/edition/overrides/SEST-PROFILES.txt` | "OPTIONAL LAND CAMPAIGN" goes |
| `integration/edition/overrides/DISTRIBUTION-SCOPE.txt` | the DCM Land profile sentence goes; name both under the Required Items |
| `integration/edition/overrides/_info.ini` | "Optional GCO land campaign profiles in DCM-ADDONS.txt." goes |
| `DCM-ADDONS.txt`, `DCM-LAND-PROFILES.ini` in the item | taken out: the standard list has both |
| `README.md`, `docs/FEATURES.md`, manual, `docs/play-test-guide.md` | "optional" and the 231-entry profile go |
| `data/workshop-watch.json` | `tools/workshop_watch.py index` |
| Steam | Required Items +2, collection +2, the "subscribe separately" and "optional DCM Land profile" lines of the pages |

Text for the description:

> Land warfare in Global Command Operations: Expanded Ground Forces lets you buy
> divisions and send them to a front, and the DCM Construction Extension lets you
> build bases, power plants and defences. Both are Required Items now. Start a new
> campaign to use them. With Construction a campaign day takes about twice as long
> to run; switch it off in the Mod Manager if that is too slow for you.

Neither add-on's files may be copied into this repository. Construction's licence
forbids any hosting, in whole or in part.
