# Modern Hellenic Air Force R0.44: hand-over and play test (28 December 2026)

For the next MNO update. Built and checked outside the game.

## What the update brings (3863050647, installed 28 Dec 11:07 UTC)

Since MNO's last capture (26 Dec): C-130H, C-27J, EMB-145H Erieye, AS 332C1 Super
Puma; cameras on the Super Puma, Rafale, F-16 and F-4E; landing gear animations for
distant models; the plugin HafLights.dll 1.7.1. No unit, loadout or round was renamed.

## What MNO needed

- Nothing was broken. MNO's patches on the F-16s and F-4E add refuelling only and
  do not touch the camera lines.
- F11 prices for the four aircraft (`combat-costs/mappings.json`, sources there).
- GCO: all four on the purchase list; two Erieyes and two Super Pumas at Tanagra
  (really at Elefsina: a new base would need the land grid baked again); Greece's
  airlift flies its own C-130H instead of a US KC-130T.
- The light buttons need Keel or Anchor Chain. Keel is a Required Item, so nothing
  is added to the list.

## HafLights.dll

- Beta 0.9.3-261216b: ran through Keel on the owner's PC, 28 Dec 11:20 UTC
  ("Lights button installed", no Keel warning).
- Default 261116: every game member it names exists there; not run.
- SHA-256 bf5d4584957221e1f6509e563ce181c999d5163ab77344c60c1d331faa476d84.
- The pod cameras appear only with the loadout id `StrikePrecision`. A new MNO
  loadout for these aircraft that carries a pod under another id gets no camera.

## Doubtful figure, left as the author has it

The game's own check says the EMB-145H's range (3,300 miles) is too long for its
fuel and engines. It says the same of the GlobalEye and the E-7A.

## For whoever makes the release

`test_workshop_1216.py` fails until the next release record replaces it. Existing GCO
saves keep their forces; the two new squadrons come with a new campaign. No plugin changed.

## To try in the game

1. Mission editor, Greece: place the Super Puma. Its weapons menu has "Navigation,
   beacon and landing lights" and "Search light"; key Z opens the infrared camera.
2. F-16 Viper with StrikePrecision: Z shows the Sniper picture. With another
   loadout: binoculars only.
3. New GCO campaign: Tanagra lists the Erieyes and Super Pumas, and Greece's depot
   sends C-130Hs.
4. F11 after losing one of the four: a price, not "?".
