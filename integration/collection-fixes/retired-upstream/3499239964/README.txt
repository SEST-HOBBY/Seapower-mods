Retired upstream: E-7A Wedgetail
Workshop 3499239964, by Pog Frog. Marked [DEPRECATED] by its author.

MNO 1.2 no longer requires this item (owner's choice, 19 Dec 2026: "Swap both
in 1.2"). MNO's E7A_Wedgetail unit, which its missions and campaigns name, is
now Euromod - Modern Royal Australian Navy's raaf_e-7a (3820759806; see
integration/raaf-wedgetail/build_patch.py).

The item's systems/sensors.ini was a copy of the game's whole file from before
0.9.0. Sitting high in MNO's load order it held about 220 of the game's sensors
at old values until SEST Collection Fixes took them back (owner, 30 Nov 2026).
Other mods lower in the order still carry some of that same old text (the
KC-135 item's copy, P-750 Meteorit-A, the French helicopter package, RADF's
Type 293Q), so with the item gone they would take those sensors back.
systems/sensors.ini here keeps the item's game sections as the reference that
lets the builder hold them at the game's text, plus its [SPQ-9B]: Euromod -
Modern US Navy's Flight IIA and III Burkes mount SPQ-9B and no other mod
defines it, so MNO now supplies it unchanged (MISSING_SENSORS).

Nothing here is loaded by the game: it is build input, copied section by
section from mods-source/3499239964 as exported on the owner's PC.
