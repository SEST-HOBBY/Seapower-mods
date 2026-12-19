# Pacific 2027: GCO commander portraits versus the full campaign

**MNO 1.2 — optional integration, reviewed 20 December 2026.**

The Pacific 2027 commander portraits are contained in the main campaign item's own `portraits/` directory. The MNO GCO portrait reader does not use files from Pacific 2027 Extras. Both Workshop items remain optional for the standard MNO profile.

| Item | GCO portrait test only | Playing the full Pacific 2027 campaign |
|---|---|---|
| [Pacific 2027 - Dynamic Campaign (3820272150)](https://steamcommunity.com/sharedfiles/filedetails/?id=3820272150) | Subscribe and enable at the bottom of the MNO profile. Its campaign DLL must load. | Subscribe and enable, following the author's instructions. |
| [Pacific 2027 Extras (3855294021)](https://steamcommunity.com/sharedfiles/filedetails/?id=3855294021) | Not a portrait-file dependency. Steam may download it as an upstream Required Item. For the isolated GCO test, leave it disabled. | Required by the campaign author; follow the full [Required Items and installation instructions](https://steamcommunity.com/sharedfiles/filedetails/?id=3820272150). |
| Dynamic Campaign Mod and Keel | Keep the standard MNO dependencies enabled. | Required by the campaign author. |

**Downloading is not enabling.** Steam lists Extras among the main campaign's Required Items; it may offer or download it when subscribing to the campaign. MNO neither changes that Workshop dependency nor requires Extras for its own portrait import. Do not unsubscribe from a dependency needed by another profile or your existing campaign saves.

## Test on MNO's GCO only

1. Load the standard MNO 1.2 Mod Profile. It switches off unlisted items. Keep the published MNO Loader first, MNO second and Keel/DCM enabled.
2. Tick the main Pacific 2027 campaign (3820272150) at the bottom. For a disposable **GCO portrait-only test**, keep Extras (3855294021) disabled. Accept, restart, and check the completed Keel report. This combination is **not yet accepted for gameplay**; if Keel cannot start the fork without its dependencies, stop.
3. In a new GCO career, check the commander picker. The existing MNO setting `WorldCommandersPacific2027=1` under `[Runtime]` enables the import; it is already on by default. A previous capture identified 58 eligible portraits across eight navies, including seven US faces. Actual counts depend on the installed files and successful import.
4. Check Player.log for messages from the commander importer reporting whether the Pacific 2027 assembly loaded and how many portraits were imported. If the fork does not load, no external portraits are added. Return to your standard MNO profile before using established saves.
5. Do not launch the author's Pacific 2027 campaigns with Extras or any other required content missing or switched off. The author's complete campaign has not been validated in the MNO optional profile.

## Separate portrait-only download (proposed, not implemented)

A future author-approved portrait-only package or permission to read the subscribed campaign's portrait assets without loading its DLL could remove the dependency on the campaign runtime. This would avoid requiring Extras for portrait-only players. The recorded permission currently covers displaying the portraits while Pacific 2027 is loaded, read from the author's files in place. MNO does not redistribute these images or alter the author's Workshop dependencies. Contact the author for clarification before changing that arrangement.

Credits: TofuFallingFromSky, author of Pacific 2027; Bungalow, author of Dynamic Campaign Mod. The portraits remain their author's work.
