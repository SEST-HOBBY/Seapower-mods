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
setting of its own can be reloaded alongside a supply ship. Hulls in service
in 1990 or later (or undated); the game's own ships keep the developers'
calibration.

Reach on the captured mods (19 Dec 2026): 469 hulls, 2,873 launchers. MNO's
1.2 build flags 353 hulls through copies; the rule reaches 346 of them. The
other 7: two are MNO's own hulls (they keep their own flag) and five left
service before 1990 (Dédalo and Dédalo late, Pizarro, Descubierta, Makut
Rajakumarn), which the rule leaves to their era. 123 hulls MNO never copied
are reached too (French Navy, Modern RAN, RADF and others).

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

## Next (after 1.2 ships)

- SEST Replenishment's 305 flag-only hull copies give way to these patches,
  so authors' updates to those hulls come through (the pack is being changed
  by the UNREP work for 1.2, so not before).
- Cross-Deck's families are fixed aircraft ids; matching a family by what an
  aircraft is (its airframe) would follow renamed and new ids.
- The Workshop watch follows renamed units by fingerprint.

GSCO (owner's 30 Nov directive): the rule file is versioned, deterministic
data with no Sea Power code in it; only `unit_rules.py` and the Runtime know
the game.
