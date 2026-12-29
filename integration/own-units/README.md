# SEST Own Units

MNO's own versions of small Workshop units that stand on the game's own models. Each keeps the id
that missions, campaigns and saves already use, and is an `#!alias` of a unit the game ships plus the
few keys that differ. The layout and the model stay the game's, so later changes of the game reach
these units by themselves. Nothing is taken from the Workshop files they replace.

| Unit | Stands on | In place of |
|---|---|---|
| `airbase_us` Modern US Air Base | `is_airbase_reykjavik` | Modern US Airbase (3592460366) |
| `pla_airbase_modern` Modern Chinese Air Base | `wp_airbase_1` | Modern Chinese Airbase (Large) (3631042692) |
| `wp_airbase_modern` Modern Russian Air Base | `wp_airbase_1` | Modern Russian Airbase (Large) (3629269283) |
| `wp_S-500_40n6_tel`, `wp_S-500_77n6_tel` launchers | `wp_sa-10_tel` | S-500 (3496055699) |
| `wp_91n6_bigbird`, `wp_96l6` radars | `wp_sa-10_flaplid` | S-500 (3496055699) |
| `wp_77n6` round | `wp_sa-21b` of Euromod's main pack | S-500 (3496055699) |

What changes for the player:

- The air groups are aircraft of the 2020s that MNO already uses, each with a squadron that exists.
- Weapon stock on the three bases is worked out by the game from the aircraft present, so every
  loadout can be picked. The game's older bases count three weapon types only.
- The S-500 launchers are guided by a 91N6 radar (`mno_91n6e`) or the game's 36H6 within 20 nautical
  miles. Range, ceiling and target numbers of both radars are the published ones, named in
  `build_pack.py`. The 77N6's range is not published and is that of the round it stands on.

The four Workshop items stay on MNO's Required Items list until the units have been played on both
versions of the game. MNO's files load above them, so these units are the ones in use either way.

Not yet moved: `SEST_RAAF_Bases` still clones the US air base's text for its own bases.

    python3 integration/own-units/build_pack.py
    python3 -m unittest tools/tests/test_own_units.py
