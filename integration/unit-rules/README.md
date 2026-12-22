# MNO unit rules

What a unit should be able to do, said in terms of the unit's own data, and
applied to whatever is installed. This is the base of the self-maintaining MNO
the owner asked for on 19 Dec 2026: MNO's upgrades reach every unit and add-on
in any scenario, without the owner reporting each mod update, and without MNO
overriding authors' updates wholesale.

## Why

MNO used to reach a unit by copying the author's whole file and changing a few
lines in the copy. The copy wins over the author's file for good, so the
author's next update never reaches the game until MNO is rebuilt and
republished, and a hull MNO never copied (a new mod's) gets nothing. In 1.1.1,
539 unit files were such copies; 431 came from SEST Replenishment, and 305 of
those differed from the author's file in one key only
(`ReloadableWithoutMagazine=True` on a launcher).

## How

A rule (`rules.json`, format `mno-unit-rules/1`) names a unit folder, a scope,
the sections it looks at, what a section must have and lack, and the keys it
sets. It only ever adds a key the unit leaves unset: an author's own setting,
even `False`, stays theirs, and so does every key the rule does not name.

The same rules are applied two ways:

| Where | What | Reach |
| --- | --- | --- |
| `unit_rules.py patches <pack>` (build time) | one small `#!extend` patch per unit, only the rule's keys | every captured mod; the floor for a game build MNO's code does not run on |
| MNO Runtime `UnitRules` (load time, `UnitRules=1`) | the game's merged data, as each unit is read | every unit on the player's PC, including mods MNO has never seen |

`unit_rules.py csharp` compiles `rules.json` into
`integration/beta-feature-parity/runtime/UnitRulesData.g.cs`;
`tools/tests/test_unit_rules.py` fails when the two differ.

The merge model in `unit_rules.py` follows `SeaPower.IniHandler.open` (read
for the loadout merge, 261216): patches first and top of the Mod Manager list
first, the first value of a key wins, an `#!alias` file reads its target as
shipped (a patch must name the alias path), prepends fill what is left.

## Rules

`reload-at-sea`: a ship launcher with ammunition, no magazine and no reload
setting of its own can be reloaded alongside a supply ship. Hulls of any mod
and any era; the game's own ships keep the developers' calibration.

Reach on the captured mods (22 Dec 2026, with MNO's other packs installed):
519 hulls, 3,031 launchers. Since December 2026 this rule is how SEST
Replenishment carries the reload setting: 507 hulls get a patch
(`vessels_overwrite/<hull>_Reload_SEST.ini`, 2,947 launchers, 51 mods and two
MNO packs) and 12 hulls the pack ships whole for another reason (its supply
ships, hulls with a repair) carry the same 84 launchers in the copy. The 326
hull copies MNO shipped for this one key are gone from the build, so those
authors' updates reach the player again. MNO 1.2.3 itself removed 187 of them
and kept 139: a copy in the published item also carries hull sizes the game
measured at upload, and for those 139 the author's file has none or other
ones (SEST Replenishment's README, "Known gaps").

Against the copies it replaced: every launcher they flagged still reloads.
The rule's first form stopped at hulls out of service before 1990, which took
the setting from five hulls the copies had given it (Dédalo and Dédalo late,
Pizarro, Descubierta, Makut Rajakumarn); the project owner asked on 22 Dec
2026 why an older ship should not reload, and nothing in the game says it
should not, so the line went. That reaches those five and 18 more older hulls
of seven mods (48 launchers in all). A rule can still name a year
(`scope.in_service_from`); none shipped today does.
Reached for the first time: 144 hulls of mods the copies never covered (French
Navy, Italian Navy, REDFOR, Anduril, Taiwan, Brazil and others) and six hulls
of MNO's own packs whose builders never set the flag. In
`tools/check_reloadable.py` the rounds a supply ship can hand over go from 652
to 678 of 702, and the 13 still on a bare tube are all on the game's own ships.

The rule is worked out on what the game reads with MNO's other packs on top
of the mods, so a hull another MNO pack ships whole is patched only where that
copy leaves a launcher bare.

`deck-lists-add-up` (load time only): a flight deck takes every aircraft type
any ticked mod's list for that hull names. The game keeps the highest patch's
`AircraftSupported` whole, so SEST Cross-Deck's lists froze each author's list
at MNO's build; this keeps the game's list and appends what another list on
the hull adds, so an author's later types come through. A deck with no list
(takes anything) stays open. No change on today's mods (MNO's lists are
current); it acts only after an author's update. A build-time patch could only
freeze the list again, so `patches` writes none for it.

## Commands

    python3 integration/unit-rules/unit_rules.py reach            # what each rule reaches, by mod
    python3 integration/unit-rules/unit_rules.py patches <pack>   # write the #!extend patches
    python3 integration/unit-rules/unit_rules.py csharp [--check] # MNO Runtime's copy of the rules
    python3 -m unittest discover -s tools/tests -p 'test_unit_rules.py' -v

## Next

- SEST Replenishment's 15 supplier copies (a tuned `[SupplySystem1]` on an
  author's hull) as patches, and the other packs' whole copies the same way.
- Conditions test which keys a section has, not their values; a value test
  (for example a land unit's type) is a small extension when a rule needs it.
- Cross-Deck's families are fixed aircraft ids; matching a family by what an
  aircraft is (its airframe) would follow renamed and new ids.
- The Workshop watch follows renamed units by fingerprint.

GSCO (owner's 30 Nov directive): the rule file is versioned, deterministic
data with no Sea Power code in it; only `unit_rules.py` and the Runtime know
the game.
