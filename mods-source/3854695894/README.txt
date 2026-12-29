US Army Long Range Fires - Sea Power mod
========================================
New land units (Mission Editor, US):
  usa_typhon_tel          Typhon launcher (Mk70 PDS), 4 x Mk41 cells, Tomahawk Blk Va / SM-6 loadouts
  usa_dark_eagle_tel      Dark Eagle launcher (LRHW), 2 rounds
  usa_ifpc_launcher       IFPC Inc 2 Enduring Shield, 18 x AIM-9X
  usa_lrf_boc             Battery Operations Center (command post, no weapons)
  usa_typhon_battery      Typhon Battery as one unit: BOC + 4 Typhon + 1 IFPC (own battery loadouts)
  usa_dark_eagle_battery  Dark Eagle Battery as one unit: BOC + 4 Dark Eagle + 1 IFPC
Preset groups (Mission Editor > Load Group): Typhon / Dark Eagle battery (BOC + 4), with 2 IFPC, IFPC platoon.
New ammunition: usa_lrhw (LRHW, 3 stages), usa_ifpc_aim9x (ground-launched AIM-9X Block II).

The launchers have no radar. They fire on targets that other units share (E-2D, ships, aircraft).

REQUIREMENTS
  - "Euromod - Main Pack"                   Workshop 3629144864  (Tomahawk Blk Va, SM-6)
  - "Euromod - Anchorchain Expansion Pack"  Workshop 3784474738  (Multi-Stage Missiles plug-in: LRHW staging)
  - "US Naval Aviation"                     Workshop 3737267013  (AIM-9X for the IFPC round)
OPTIONAL
  - CecMod                                  Workshop 3835062590  (cec_profiles.ini: launch on networked tracks;
                                                                  the battery units are CEC gateways for stealth cues)
  - Combat Cost Tracker                     Workshop 3807187341  (inline prices on usa_lrhw and usa_ifpc_aim9x)

Uploading to the Workshop: start Sea Power > Mods > select "US Army Long Range Fires" > Upload to Steam Workshop,
then add the required mods as "Required items" on the Workshop page.

Build scripts (Blender models, ini generators) live outside this folder in <Sea Power>\LRF_dev_tools and are
not part of the upload. Edit the generators there rather than the generated inis.
