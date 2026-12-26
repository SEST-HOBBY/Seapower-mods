#!/usr/bin/env python3
"""Dynamic Campaign Mod's baked land grid for Global Command Operations.

The mod reads land_cells.bin, land_raster.bin and land_borders.bin beside a
campaign's campaign.json for its land war. Its Campaign Editor writes them on
save. MNO builds campaign.json with Python, so the three files are baked with
the mod's own code (land-bake/README.md) and committed under land-bake/baked.

land_cells.bin stores a hash of the campaign inputs it was baked from: bounds,
landGridOrigin, the straits that are not land links, landNations, every base's
id, kind and position, and the key cities. When campaign.json no longer gives
that hash the mod logs, at every start,

    Land map: the land cells of '...' were baked from an older campaign.json

and goes on with the old grid. From MNO 1.2.2 to 1.2.5 the published item
carried the 1.2.2 grid while bases were added, so that line was in every log.

    python land_map.py check [campaign folder]
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

from sector_map import _fnv, _number

HERE = Path(__file__).resolve().parent
CAMPAIGN = HERE / "SEST_World_Campaign" / "dynamic_campaigns" / "sest-world-regions-2028"
COUNTRIES = HERE / "land-bake" / "countries.json"
BAKED = HERE / "land-bake" / "baked"
FILES = ("land_cells.bin", "land_raster.bin", "land_borders.bin")
MAGIC = b"DCMLAND1"
HEIGHTMAP = "abaf775e0a098ddb"                  # the game's lowres.raw, unchanged since 1.2.2
KINDS = {"navalbase": "NavalBase", "port": "Port", "airbase": "AirBase",
         "0": "NavalBase", "1": "Port", "2": "AirBase"}


def inputs_hash(campaign: dict) -> str:
    """LandMap.CampaignInputsHash (Dynamic Campaign Mod 1.0.6)."""
    b = campaign["bounds"]
    lines = ["format 1 rules 1",
             "cell 25 share 0.2 fill 4 flood 6 snap 3 ports 8 serve 150 terrain 900 1000 700 300",
             "bounds " + " ".join(_number(b[k]) for k in ("latMin", "latMax", "lonMin", "lonMax"))]
    origin = campaign.get("landGridOrigin")
    if origin and len(origin) == 2:
        lines.append(f"origin {_number(origin[0])} {_number(origin[1])}")
    for strait in campaign.get("straits") or []:
        if strait and not strait.get("landLink"):
            lines.append("strait " + " ".join(f"{_number(p[0])},{_number(p[1])}"
                                              for p in strait["points"]))
    nations = campaign.get("landNations") or {}
    for key in sorted(nations, key=lambda k: k.encode("utf-16-be")):      # ordinal order
        lines.append(f"land {key}={nations[key]}")
    for base in campaign["bases"]:
        kind = KINDS[str(base.get("kind", "NavalBase")).lower()]
        lines.append(f"base {base['id']} {kind} {_number(base['lat'])},{_number(base['lon'])}")
    cities = [c for region in (campaign.get("landWar") or {}).get("regions") or []
              for c in region.get("cities") or []] + list(campaign.get("keyCities") or [])
    for city in cities:
        lines.append(f"city {city['name']} {_number(city['lat'])},{_number(city['lon'])}")
    return _fnv(("\n".join(lines) + "\n").encode("utf-8"))


def stored(cells: bytes) -> dict[str, str]:
    """The hashes a land_cells.bin was baked from (its first texts)."""
    if cells[:8] != MAGIC:
        raise ValueError("not a Dynamic Campaign Mod land table")
    at, out = 12, {}                            # magic, then the format as an int
    for name in ("campaign", "countries", "heightmap", "borders", "tool"):
        size = cells[at]                        # one length byte: each is 16 characters
        out[name] = cells[at + 1:at + 1 + size].decode("utf-8")
        at += 1 + size
    return out


def countries_hash(path: Path = COUNTRIES) -> str:
    """LandMap.FnvText of the country list. Dynamic Campaign Mod never compares
    it with the campaign, so a changed border needs this check to be noticed."""
    return _fnv(path.read_text(encoding="utf-8").replace("\r\n", "\n").encode("utf-8"))


def own_countries(campaign: dict, path: Path = COUNTRIES) -> bool:
    """Whether the campaign's lands are those of MNO's own country list."""
    named = {row["name"] for row in _json(path)["countries"]}
    return set(campaign.get("landNations") or {}) == {n for n in named if "(beyond" not in n}


def _json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def check(folder: Path = CAMPAIGN) -> list[str]:
    """Everything wrong with the folder's land grid; empty when it fits."""
    campaign = _json(folder / "campaign.json")
    if not campaign.get("landNations"):
        return []
    missing = [f for f in FILES if not (folder / f).is_file()]
    if missing:
        return [f"{', '.join(missing)} missing: the campaign names land nations, so Dynamic "
                "Campaign Mod needs its land grid (land-bake/README.md)"]
    try:
        made = stored((folder / FILES[0]).read_bytes())
    except ValueError as error:
        return [f"{FILES[0]}: {error}"]
    want = inputs_hash(campaign)
    wrong = []
    if made["campaign"] != want:
        wrong.append(f"{FILES[0]} was baked for other land, bases, cities or straits "
                     f"({made['campaign']}, the campaign gives {want}): bake again")
    if own_countries(campaign) and made["countries"] != countries_hash():
        wrong.append(f"{FILES[0]} was baked with another country list ({made['countries']}, "
                     f"{COUNTRIES.name} gives {countries_hash()}): bake again")
    if made["heightmap"] != HEIGHTMAP:
        wrong.append(f"{FILES[0]} was not baked with the game's heightmap ({made['heightmap']})")
    return wrong


def install(folder: Path = CAMPAIGN) -> list[Path]:
    """Copy the committed bake beside the campaign just built, and refuse a
    bake that no longer fits it. Called by build_regions.py."""
    out = []
    for name in FILES:
        source = BAKED / folder.name / name
        if not source.is_file():
            raise ValueError(f"{source} is missing: bake it (land-bake/README.md)")
        (folder / name).write_bytes(source.read_bytes())
        out.append(folder / name)
    wrong = check(folder)
    if wrong:
        raise ValueError(f"{BAKED / folder.name} does not fit the campaign built into {folder}: "
                         + "; ".join(wrong) + ". Bake again into land-bake/baked "
                         "(land-bake/README.md).")
    return out


def main(argv: list[str]) -> int:
    if len(argv) < 2 or argv[1] != "check":
        print(__doc__)
        return 2
    folder = Path(argv[2]) if len(argv) > 2 else CAMPAIGN
    wrong = check(folder)
    for line in wrong:
        print(line)
    if not wrong:
        print(f"{folder}: land grid fits (campaign hash {inputs_hash(_json(folder / 'campaign.json'))})")
    return 1 if wrong else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
