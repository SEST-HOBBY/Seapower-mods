# Eight new mods: hand-over and play test (26 December 2026)

For the update after 1.2.9. Built and checked outside the game. Nothing here has
run in the game.

## What joined

| Workshop id | Mod | In MNO |
| --- | --- | --- |
| 3857585294 | Euromod - Turkiye Navy | Istanbul class at Golcuk |
| 3855121987 | Euromod - Singapore Navy | Singapore is a new Blue nation: Changi and Paya Lebar |
| 3842577610 | Modern Hellenic Navy (two DLLs) | Salamis: Kimon, Hydra, Roussen, Machitis, Jason, Type 214, Okeanos |
| 3863050647 | Modern Hellenic Air Force | Tanagra: Mirage 2000-5 and Rafale; Araxos: F-16V |
| 3854695894 | US Army Long Range Fires | Typhon and IFPC for sale at bases; Dark Eagle for the mission editor, land attack only |
| 3862390939 | South Korean Land Unit Pack | South Korea's garrisons, air defence and troops; KM-SAM and K239 for sale |
| 3862178424 | F-47 | on GCO's purchase list |
| 3862627016 | Whales & Dolphins (one DLL) | not placed; for players' own missions |

Required Items go from 214 to 222: add all eight on the Steam page and to the
collection. Everything they require was already there.

## For whoever makes the release

- Build the Runtime again: `WorldSidesRules.cs` (Singapore at the end of `Order`),
  `WorldShipyardYears.cs` and `GeneratedForcesData.g.cs` changed. Then run
  `tests/WorldSidesTests.cs` and `tests/WorldOperationsTests.cs` (271 bases).
- `campaign.json` and the three `land_*.bin` belong together: the land grid was
  baked again (hash `3b541a0084b06ea3`). `sectors.bin` is unchanged.
- The texts still say 1.2.4 in their titles and in the profile name
  `MNO 1.2.4`; its list now has 223 entries, so give the profile a new name.
- `test_workshop_129.py` fails until the next release record replaces it.
- Merging with nuclear weapons or commander faces: rebuild with `build_all.py`
  instead of merging `integration/dist` by hand.

## To try in the game

Both game versions unless noted.

1. Start with the eight mods on. Keel's report: do the Hellenic Navy and whales
   DLLs load, with no new error in the log?
2. New GCO campaign: no line "baked from an older campaign.json"; Singapore is in
   **Choose nations**; its commander page opens.
3. Open a GCO save from 1.2.9: it still loads (saved line-ups are found by the
   order of the nations).
4. Career starts: South China Sea off the Singapore Strait, Sea of Crete, and
   Black Sea off the Bosporus. Orders and first contact appear.
5. Base page, Defences, at a US base: Typhon says "anti-ship missile, 50 nm"
   (Dynamic Campaign Mod's figure for a battery whose rounds it cannot read; the
   Tomahawk reaches further in the battle), IFPC "short range, 6 nm", and Dark
   Eagle is not listed. Buy one, wait three days, fight
   near the base: the battery is there, has its model and name, and fires once a
   ship or aircraft holds the target. The same at a Chinese and a Russian base
   when playing Red. These ids are aliases of the authors' units; this is the
   least certain part.
6. Mission editor: Independence class (all eight ships named, radar NS100, the
   gun fires to both sides), Istanbul class (Istanbul, Izmir, Izmit under
   Turkey), F-47 with its name.
7. A ship's Tomahawks still need a supply ship that carries them.
8. Whales in a mission: they are heard on sonar and nothing stutters.

9. Dark Eagle in the mission editor: it fires at a land target more than 50 nm
   away and hits it, and refuses a ship. Before the fix of 26 December it refused
   everything ("Target too far").
10. Typhon at a fixed land target more than 50 nm away. The game's code holds a
    Tomahawk with a datalink and no land seeker to the launcher's radar horizon,
    so this may be refused; against ships it has a seeker and fires.

## Stand-ins and guesses

- Singapore: the USAF F-15E stands for the F-15SG, the Greek Type 214 for the
  Invincible class (names are shown on the map, the hull is Greek).
- Izmir and Izmit are taken as in service from 2027.
- Combat costs of the new ships and aircraft are comparisons with priced units
  of the same kind, not published prices.
- Not changed: the Independence class's sonar, and the Istanbul class's weapons
  (its author says they are not accurate yet).
