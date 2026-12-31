# Modern Naval Operations (MNO)

The source of **Modern Naval Operations (MNO)**, a modernisation and integration mod for
**Sea Power: Naval Combat in the Missile Age**: custom loadouts, upgrade variants,
cross-mod fixes, corrected unit and weapon figures, campaigns and missions, built over
**213 Workshop mods** and shipped as one Workshop item.

**Published on Steam · MNO 1.2.21** · [Release record](docs/releases/1.2.21/README.md) · [What changed](docs/releases/1.2.21/STEAM-CHANGE-NOTE.txt) · **Built, not yet published · MNO 1.2.22** · [Release record](docs/releases/1.2.22/README.md) · [Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685)

- **Standard** uses 215 entries including MNO Loader, MNO and 213 Workshop items. [Required Mods](https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790) covers the standard setup.
- **Land warfare** in Global Command Operations comes with two Required Items: [Expanded Ground Forces](https://steamcommunity.com/sharedfiles/filedetails/?id=3847479552) (buy divisions and send them to a front) and [Construction Extension](https://steamcommunity.com/sharedfiles/filedetails/?id=3849094699) (build bases, power plants and defences). Start a new campaign to use them.
- **Campaigns**: Global Command Operations, the world campaign for Dynamic Campaign Mod (275 bases, 390 forces, 67 patrols) and six Task Force campaigns: Southern Watch, Southern Reach / Tasman Shield, Red Line, Sulu Line, Makran Line and Northern Watch.
- **Offline encyclopedia** opens from the installed mod folder via `Open MNO Encyclopedia.cmd` or `Gallery/gallery.html`. No local server or Python is needed.
- **Weather data sets**: missions can play weather by place and time from a file made with `tools/fetch_weather_grid.py`. [Guide](docs/mno/WEATHER-DATA-SETS.md).
- **Steam texts as published**: [docs/releases/1.2.21/STEAM-PAGES.md](docs/releases/1.2.21/STEAM-PAGES.md). **Building the plugins**: [BUILD-FROM-SOURCE.md](BUILD-FROM-SOURCE.md).

The load order is the one players are given in `integration/edition/overrides/LOAD-ORDER.txt`:
**MNO Loader at the very top, MNO directly below it, then every other mod.** MNO's unit and
campaign files are whole-file replacements, so anything above it wins instead; MNO Loader
has no data files and must sit above MNO, or Keel reports load-order warnings. SEST's code
(Runtime Fixes, Contacts Fix, Identify Data Paths) loads through Keel and MNO Loader; no
SETUP step is needed. The retired *SEST Integration Pack* item (3812461539) is never
updated again.

The supported Windows game builds use Sea Power 0.9.3 and Keel 0.9.0 or later (1.2.15 was checked with 0.10.0). The default public
build is 261116 and the stable public beta is 261216b. A few features need the
beta's game code (weather along each line of sight, the topographic map on planning maps,
F11 totals, UI Follow-up) and stay off on 261116. Every SEST plugin checks the game build
it runs on, so on an unreviewed build the data and campaigns load while SEST's code holds
back what it cannot do.

## Downloads and current status

- [Modern Naval Operations — Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3849057685)
- [MNO Loader — companion item](https://steamcommunity.com/sharedfiles/filedetails/?id=3857664985)
- [Required Mods collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3812390790)
- [Player manual](docs/mno/manual/MNO-MANUAL.md) · [Current feature overview](docs/FEATURES.md) · [Mod list](docs/MOD-LIST.md) · [Playtest guide](docs/play-test-guide.md) · [Load order and paste-in profile](integration/edition/overrides/LOAD-ORDER.txt)

**Default branch** · `feature/mno-r16`. Each MNO version since 1.2.3 is an update laid over the published item before it. The newest folder in [docs/releases](docs/releases) is the current record; its `rebuild.py` rebuilds every changed file from this repository and checks it byte for byte. A clean canonical build alone will miss the published overlay.

**Other optional integrations** · AAR Keel, True Squadron KC-10A and Reefwatch remain separate compatibility work. Pacific 2027 commander portraits are already implemented in 1.2 when its campaign assembly is loaded; Extras is an upstream Required Item for playing the full Pacific 2027 campaign, but not a portrait-file dependency in MNO. See [Pacific 2027: portrait-only testing vs. the full campaign](docs/mno/PACIFIC-2027-PORTRAITS.md). Ghost Shark XXL remains experimental and requires a verified matching XL/bridge version.

## Development

[Release records](docs/releases) · [Playtest guide](docs/play-test-guide.md)

Run `python3 docs/releases/<version>/rebuild.py --check` to compare a release's update files with what this checkout builds; it holds for the newest release until the next change.

The mod list and the load order players get are written by two scripts. Edit `LOAD-ORDER.txt`, `data/mod-list.tsv` and `data/mod-list-changes.tsv`, or raise the version in `_info.ini`, then run `python3 tools/make_load_order_profile.py` and `python3 tools/make_mod_list.py`.

The [previous developer reference](https://github.com/SEST-HOBBY/Seapower-mods/blob/8f4bbde9f4512559476cf40144d2950d989f112c/README.md#build-and-developer-reference) retains the repository layout, commands, campaign background and pack development instructions. It describes the older build. For the current release, start with the newest record in [docs/releases](docs/releases).

[Licence and permissions](LICENSE.md)
