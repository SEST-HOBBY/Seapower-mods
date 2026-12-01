# Licensing and attribution: Modern Naval Operations (MNO) / SEST

This repository holds original code and tooling, original campaign content, compatibility overrides of
other authors' Workshop mods, and third-party imagery. Each part is under its own terms.

## 1. Original code and tooling: MIT License

All original scripts, build and verification tooling, C# plugins and runtime bridges, SETUP, and
technical documentation created for this repository are licensed under the MIT License (see
[`LICENSE-MIT`](LICENSE-MIT)), unless a file or folder states otherwise.

Files that came from other projects keep their own notices. For example, the Anchor Chain fork in
`integration/beta-anchorchain/` keeps its MIT notice (`integration/beta-anchorchain/LICENSE.md`).

## 2. Original missions, campaigns and artwork: CC BY-NC-ND 4.0

Original SEST/MNO missions, campaign configurations, briefings and original UI artwork are
copyright (c) 2026 SocRefleX27 / SEST-DEV and licensed under the
[Creative Commons Attribution-NonCommercial-NoDerivatives 4.0 International License](https://creativecommons.org/licenses/by-nc-nd/4.0/)
(CC BY-NC-ND 4.0).

You may share them unchanged, with credit, for non-commercial purposes. You may not publish modified
versions. Fixes and suggestions are welcome as issues or pull requests to this repository. For any
other use, ask SEST-DEV for permission.

## 3. Upstream Workshop mod overrides

This pack includes modified configuration files (for example hull, sensor, weapon, squadron and
replenishment overrides) only to resolve load-order and gameplay compatibility across the required
collection.

- The underlying upstream files remain the property of their authors and are subject to their terms.
  Neither licence above applies to them.
- Original authors are credited in `CREDITS.txt`.
- The Workshop items listed in `REQUIRED-MODS.txt` remain required. This pack redistributes no
  third-party DLLs or standalone mods. The one third-party 3D model it carries is Greene's RAAF F-35A
  (model and textures), kept because its Workshop item was removed; it remains Greene's and is
  credited in `CREDITS.txt`. The Anchor Chain fork DLL is covered by section 1.
- On Sea Power 0.9.3 Build 261130, SEST's loader checks some required mods' DLLs by SHA-256 and writes
  adapted copies of them to a private cache on the player's own PC, and SEST's runtime hooks some of
  them. Those copies are not distributed, the original Workshop files are not changed, and they remain
  their authors' work under their terms.
- `mods-source/` is a reference mirror of exported Workshop mod files by many authors, and
  `data/game-reference/` holds files exported from the installed game for comparison. Both are
  excluded from both licences above.

## 4. Third-party imagery (Gallery and briefings)

Photographs from Wikimedia Commons, government archives and other sources remain under their own
licences (for example Public Domain, CC0, CC BY, CC BY-SA or the Open Government Licence). This
includes the photos in `SEST_Gallery` and the cropped and resized briefing photos in `gco_briefing/`
(packed in `banners.bin`). Section 2 does not apply to them: each photo, and each crop of it, stays
under its own licence, and a crop of a CC BY-SA photo is shared under that CC BY-SA licence. Author,
licence, source and the changes made are recorded per image in `Gallery/PHOTO_CREDITS.txt` and
`gco_briefing/GCO-BRIEFING-CREDITS.txt`. Coastlines on the briefing charts are from Natural Earth
(public domain).

## 5. Non-affiliation

This is a free, non-commercial community mod project for *Sea Power: Naval Combat in the Missile Age*.
It is not affiliated with, endorsed by or sponsored by Triassic Games or MicroProse, and it includes no
base game binaries or proprietary game assets.
