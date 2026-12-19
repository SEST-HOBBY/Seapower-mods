FAMM and MACE Loadouts - Custom Loadout Editor (CLE) support
=============================================================

WHAT IT IS
----------
This mod includes definition files for the Custom Loadout Editor mod
(Steam Workshop 3606134711, by Lux). With the editor enabled you can build
your own loadouts for the jets below, including this mod's missiles.

The files are in the "loadouts" folder of this mod:

  usaf_f-16cm-bl52d_loadouts.ini   F-16CM Block 52 (F-16C Fighting Falcon mod, 3758320372)
  usn_fa-18e_loadouts.ini          F/A-18E Super Hornet       (US Naval Aviation, 3737267013)
  usn_fa-18f_loadouts.ini          F/A-18F Super Hornet       (US Naval Aviation)
  usn_fa-18e_blk3_loadouts.ini     F/A-18E Block III          (US Naval Aviation)
  usn_fa-18f_blk3_loadouts.ini     F/A-18F Block III          (US Naval Aviation)
  usn_fa-18f_blk3c_loadouts.ini    F/A-18F Block III (CFT)    (US Naval Aviation)
  usn_f-35c_loadouts.ini           F-35C Lightning II         (US Naval Aviation)
  usn_f-35c_blk4_loadouts.ini      F-35C Block 4              (US Naval Aviation)

Missiles offered through the editor:
  AGM-189A Barracuda-500M   F-16CM Block 52, all five Super Hornets, and both
                            F-35Cs (inner and outer wing pylons - editor only,
                            no preset)
  AGM-188A Rusty Dagger     F-16CM Block 52, all five Super Hornets, and both
                            F-35Cs (inner wing pylons - editor only, no preset)
  AHM-XX Blackbeard         Super Hornet Block III jets and both F-35Cs

HOW TO USE
----------
1. Subscribe to and enable the Custom Loadout Editor mod, this mod, and the
   mod that provides the aircraft (F-16C Fighting Falcon and/or US Naval
   Aviation).
2. In the loadout screen, open the custom loadout editor for one of the jets
   above. The Barracuda, Rusty Dagger and Blackbeard appear as options on the
   pylons where this mod's preset loadouts carry them. On the F-35C the
   Rusty Dagger is offered on the inner wing pylons that the external
   Blackbeard loadout uses, and the Barracuda on the inner and outer wing
   pylons.

The files are only read when the Custom Loadout Editor is enabled. Without
it, nothing changes: the normal preset loadouts work as before.

WHAT EACH STATION OFFERS
------------------------
Each station offers every store that the aircraft mod's own preset loadouts
(and this mod's presets) put on that station, at the same position. The
editor does not add any store that the aircraft mod never carries there.

The Barracuda, Rusty Dagger and Blackbeard are fitted to this mod's own
hardpoints, which share the same pylons. Fitted that way, the Barracuda keeps
its FAMM_Link datalink and the Blackbeard keeps its Link-16 guidance. The
Rusty Dagger is pre-programmed (GPS/INS) and needs no datalink.

LIMITATIONS
-----------
- Not tested in game yet. Please report problems on the Workshop page.
- The files were generated from the aircraft mods as they were on
  6 December 2026. If the F-16 or US Naval Aviation mod later adds, removes
  or moves stores or pylons, the editor will not show the changes until
  these files are regenerated.
- The Super Hornet files are built from the US Naval Aviation versions of
  those jets. Mods that replace the Super Hornets, such as "U.S. Navy 2027
  Capabilities" (3606774881), keep the same pylon numbering, so the
  editor still offers our missiles there. However, the list of other stores
  is the US Naval Aviation one, and some pylon models may not line up.
- The F-35C Rusty Dagger and Barracuda positions were set to match the
  Blackbeard on the same pylons. They have not been checked against the F-35C
  model and may need adjusting. On the F-35C the Barracuda uses this mod's
  FAMM_Link datalink, added in sensor slot 13.
- Racks and pylons: each store shows the pylons and racks that the aircraft
  mod's presets show with it on that station. Mixed combinations that no
  preset uses may show a missing rack or a spare pylon.
- Weight and balance limits (maximum take-off weight, asymmetric load) are
  not set for these jets, so the editor does not block heavy or lopsided
  loads.
- Ready-up time is a flat 15 minutes plus 2 minutes per store. Turnaround is
  60 minutes.
- Store icons are picked from the editor's generic icon set and may not match
  the exact weapon.
- There is no top-down aircraft picture for these jets in the editor, so it
  uses its default placeholder.
- If the aircraft mod or another mod ships its own editor file with the same
  name, only one of them is used. Which one depends on the mod load order.
- Only these eight jets are covered. The MC-130J and C-17A pallet loadouts
  are not supported by the editor. Use their preset loadouts.

COMPATIBILITY WITH OTHER LOADOUT MODS
-------------------------------------
Sea Power cannot add to another mod's loadout list, only replace it. This
mod's preset fighter loadouts replace each jet's loadout list with the
aircraft mod's own presets plus ours. If another mod also sets that list,
only one list survives, depending on load order. "U.S. Navy 2027
Capabilities" is one such mod: its Super Hornet loadouts or ours will be
missing.

The Custom Loadout Editor does not use the loadout list. It is therefore the
supported way to get the Barracuda, Rusty Dagger and Blackbeard on a jet
whose list another mod has replaced.

Since 2026-12-06 this mod's datalink sensors use high slot numbers, so they
no longer overwrite other mods' sensors.
