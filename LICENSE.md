# Licensing and attribution: Modern Naval Operations (MNO) / SEST

This repository holds original code and tooling, original campaign content, compatibility overrides of
other authors' Workshop mods, and third-party imagery. Each part is under its own terms.

## 1. Original code, data and tooling: all rights reserved

Copyright (c) 2026-2027 SocRefleX27 / SEST-DEV. All rights reserved.

This covers all original scripts, build and verification tooling, C# plugins and runtime bridges, SETUP,
unit and weapon data, and technical documentation created for this repository, unless a file or folder
states otherwise. The source is public so that it can be read and checked. It is not open source: copying,
changing, sharing or reusing any of it, in another mod or anywhere else, needs SEST-DEV's written
permission first. Ask by opening an issue in this repository.

These uses need no further permission:

- Players may install MNO and MNO Loader from the Steam Workshop and play with them, including the adapted
  files they write on the player's own PC.
- Anyone may read the source here, and build it privately to check it against the Workshop files.
- Triassic Games, MicroProse and Valve may host and distribute MNO and MNO Loader through the Steam
  Workshop, and inspect, build, run and test them, including to check published mods against their source.
- Anyone may publish videos, streams, screenshots and reviews of MNO being played, including monetised
  ones.

Nothing here limits rights the law gives you, or GitHub's own terms for public repositories, which let
GitHub users view and fork a repository on GitHub.

MNO is provided "as is", without warranty of any kind, express or implied. As far as the law allows,
SEST-DEV is not liable for any claim or damage arising from it or its use.

Files that came from other projects keep their own notices. The Anchor Chain code in
`integration/beta-anchorchain/` stays under its MIT notice (`integration/beta-anchorchain/LICENSE.md`).
SEST-DEV's own files and changes in that folder are under this section from this change on.

### Earlier versions stay under MIT

Until January 2027 this section was the MIT License. Any copy published with that notice, in this
repository or on the Steam Workshop (for example MNO 1.2.24 and MNO Loader 1.2.8), stays available under
MIT to anyone who has it; this change does not take that back. The old text is kept in
[`docs/licences/LICENSE-MIT-EARLIER-VERSIONS.txt`](docs/licences/LICENSE-MIT-EARLIER-VERSIONS.txt).
Everything added or changed after it is under the terms above only.

The copyright line inside MNO Loader's two DLLs (`integration/mno-loader/src/*/AssemblyInfo.cs`) still
says MIT, because the source must match the published MNO Loader 1.2.8. It changes with the next MNO
Loader build. Later versions are under this section whatever that line says.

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

The commander portraits `gco_commanders/mno_*.png` are redrawn from photographs of real officers with
OpenAI image generation. The photographers' terms stay on what is theirs. The ones made from CC BY-SA
photographs are adaptations of them and are shared under
[CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/); sections 1 and 2 do not apply to those.
The other redrawn portraits are under section 2. `gco_commanders/GCO-COMMANDERS-READ-ME.txt` lists each
one with its photographer, licence and source, and says which are CC BY-SA 4.0.

## 5. Non-affiliation

This is a free, non-commercial community mod project for *Sea Power: Naval Combat in the Missile Age*.
It is not affiliated with, endorsed by or sponsored by Triassic Games or MicroProse, and it includes no
base game binaries or proprietary game assets.
