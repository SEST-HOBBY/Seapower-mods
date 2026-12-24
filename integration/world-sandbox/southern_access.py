"""The southern bases and the other changes MNO 1.2.2 made to the GCO world.

MNO 1.2.2 was published from a kit, and its changes to Global Command
Operations reached the repository only as positional edits to the built file
(docs/releases/1.2.2/campaign-edits.json). This layer holds the same changes by
name, in sest-southern-access.json, so build_regions.py writes the world that
is on Steam: 22 bases around the southern oceans, seven map labels, four
traffic lanes, one line of intent for each side, Dynamic Campaign Mod's land
keys, and the base helicopter forces that left.

leave_out() is the 1.2.3 step: a purchase-list unit the default public game
build does not have is left out, because Dynamic Campaign Mod refuses the whole
campaign when the game lacks one.

Both functions change the world in place, stop on anything they do not find,
and return the world.
"""
import json
from pathlib import Path

DATA = Path(__file__).resolve().parent / "sest-southern-access.json"
LAND_KEYS = ("keyCities", "landGridOrigin", "landNations", "landWar", "divisionTemplates")


def data():
    return json.loads(DATA.read_text(encoding="utf-8"))


def uses(node, unit, path=""):
    """Every place the world still names the unit, as key or inside a value."""
    if isinstance(node, dict):
        for key, value in node.items():
            if unit in key:
                yield f"{path}/{key}"
            yield from uses(value, unit, f"{path}/{key}")
    elif isinstance(node, list):
        for index, value in enumerate(node):
            yield from uses(value, unit, f"{path}/{index}")
    elif isinstance(node, str) and unit in node:
        yield path


def apply(world, spec=None):
    """The 1.2.2 changes, on the world as the 1.2 builder steps leave it."""
    spec = spec or data()
    world["description"] = spec["description"]
    held = {base["id"] for base in world["bases"]}
    for base in spec["bases"]:
        if base["id"] in held:
            raise ValueError(f"southern access: the world already has a base {base['id']}")
    world["bases"] += spec["bases"]
    world["labels"] += spec["labels"]
    for name in spec["forces_removed"]:
        found = [i for i, force in enumerate(world["forces"]) if force["name"] == name]
        if len(found) != 1:
            raise ValueError(f"southern access: expected one force named {name!r}, found {len(found)}")
        del world["forces"][found[0]]
    for name, units in spec["units_removed"].items():
        found = [force for force in world["forces"] if force["name"] == name]
        if len(found) != 1:
            raise ValueError(f"southern access: expected one force named {name!r}, found {len(found)}")
        for unit in units:
            found[0]["units"].remove(unit)   # ValueError when the entry is gone
    for side in ("blue", "red"):
        intent = world["story"]["opening"][side]["intent"]
        at = [i for i, line in enumerate(intent) if line.startswith(spec["intent"]["before"])]
        if len(at) != 1:
            raise ValueError(f"southern access: no one line of {side} intent to put the land line before")
        intent[at[0]:at[0]] = spec["intent"][side]
    world["traffic"]["lanes"] += spec["lanes"]
    for key in LAND_KEYS:
        world[key] = spec["land"][key]
    return world


def leave_out(world, spec=None):
    """Take the units the default public game build lacks out of the purchase list."""
    spec = spec or data()
    for unit in spec["default_build_lacks"]:
        entries = [i for i, entry in enumerate(world["catalogue"]) if entry["unit"] == unit]
        if len(entries) != 1 or unit not in world["values"]:
            raise ValueError(f"{unit}: expected one catalogue entry and one value")
        del world["catalogue"][entries[0]]
        del world["values"][unit]
        left = list(uses(world, unit))
        if left:
            raise ValueError(f"{unit} is still used at {left[0]}: replace it there first")
    return world


def operations(manifest):
    """The operations manifest with the 1.2.2 geography lines, as published.

    "southern_spec" keeps the file name the 1.2.2 kit wrote; that kit's
    southern-access.json never reached the repository, and
    sest-southern-access.json here holds what it changed.
    """
    geography = manifest["geography"]
    validation = geography.pop("terrain_validation")
    geography["added_airfields"] = 50
    geography["added_southern_ports"] = 12
    geography["southern_spec"] = "southern-access.json"
    geography["terrain_validation"] = validation
    return manifest
