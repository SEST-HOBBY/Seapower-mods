#!/usr/bin/env python3
"""Generate the single modernised world from the original and regional expansion.

The original campaign ID and save files remain untouched. All new places,
activities, access permissions and quantities are explicitly scenario choices.
"""
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
PACK = HERE / "SEST_World_Campaign" / "dynamic_campaigns"
ORIGINAL = PACK.parent / "legacy_campaigns" / "sest-world-sandbox" / "campaign.json"
SPEC = HERE / "regions-2028.json"
VALIDATOR = HERE / "check_dynamic_campaign.py"
OLD = "ch_ffg_jvh"
NEW = "ch_ffg_jacob_van_heemskerck"


def build(base, cfg):
    """The variant as a dict: the original plus the spec, nothing else."""
    c = cfg["campaign"]
    new = json.loads(json.dumps(base))
    if base["id"] == c["id"]:
        raise ValueError("A region variant may not reuse the original campaign id")
    new["id"], new["name"], new["description"] = c["id"], c["name"], c["description"]
    used_bases = {b["id"] for b in new["bases"]}
    used_forces = {f["name"] for f in new["forces"]}
    original_bases, original_forces = len(new["bases"]), len(new["forces"])
    depots = {b["id"] for b in base["bases"] if b.get("depot")}
    for site in cfg["sites"]:
        b = site["base"]
        if b["id"] in used_bases:
            raise ValueError("duplicate regional base: " + b["id"])
        if b.get("supplyFrom") not in depots:
            raise ValueError("invalid regional supply depot: " + b["id"])
        used_bases.add(b["id"])
        new["bases"].append(b)
        for force in site["forces"]:
            f = dict(force, base=b["id"], side=b["side"])
            if f["name"] in used_forces:
                raise ValueError("duplicate regional force: " + f["name"])
            used_forces.add(f["name"])
            new["forces"].append(f)
    for force in cfg.get("otherForces", []):
        if force["name"] in used_forces or force["base"] not in used_bases:
            raise ValueError("invalid additional force: " + force["name"])
        used_forces.add(force["name"])
        new["forces"].append(force)
    for patrol in cfg.get("patrols", []):
        if patrol["force"] not in used_forces:
            raise ValueError("patrol without force: " + patrol["force"])
        new["patrols"].append(patrol)
    # Regional supply ships join the replenishment table; the original's own
    # figures are never changed, and a cargo force must carry one of them.
    for unit, load in sorted(cfg.get("replenishment", {}).items()):
        if unit in new["replenishment"] and new["replenishment"][unit] != load:
            raise ValueError("regional replenishment would change the original's " + unit)
        new["replenishment"][unit] = load
    for f in new["forces"]:
        if f.get("cargo") and not any(u.split()[0] in new["replenishment"] for u in f["units"]):
            raise ValueError("cargo force without a replenishment ship: " + f["name"])
    # The base campaign was repaired on the same source branch; retain this
    # guard so an older Workshop capture cannot silently reintroduce a blocker.
    if OLD in new["values"]:
        new["values"][NEW] = new["values"].pop(OLD)
    for row in new["catalogue"]:
        if row["unit"] == OLD:
            row["unit"] = NEW
    buy = [r["unit"] for r in new["catalogue"]]
    if OLD in buy or OLD in new["values"] or buy.count(NEW) != 1:
        raise ValueError("Chilean frigate migration missing or duplicated")
    if len(new["bases"]) != original_bases + len(cfg["sites"]):
        raise ValueError("incorrect base count")
    if len(new["forces"]) != original_forces + sum(len(s["forces"]) for s in cfg["sites"]) + len(cfg.get("otherForces", [])):
        raise ValueError("incorrect force count")
    return new


def render(campaign):
    """build_dynamic_campaign.py's serialisation, so both campaigns rebuild byte for byte."""
    return json.dumps(campaign, indent=2, ensure_ascii=True) + "\n"


def world(original, cfg, resolves=None):
    """The finished GCO world: every layer in the order of the published file."""
    new = build(original, cfg)
    from modern_world import modernise
    new = modernise(new)
    # 2028 order-of-battle detail: the new mod units in the existing fleets.
    import fleet_detail
    new = fleet_detail.apply(new, resolves=resolves) if resolves else fleet_detail.apply(new)
    # DCM's own enemy feints and demonstrations, and its cable-tap recon
    # order (16 Dec 2026); the cable for each side is in sest-cable-taps.json.
    # They only set keys, and come first because the published file has their
    # keys before the land keys of 1.2.2.
    import world_distractions
    import world_cable_taps
    new = world_cable_taps.apply(world_distractions.apply(new))
    # MNO 1.2.2: the southern bases, lanes and labels, the base helicopter
    # forces that left, DCM's land keys. MNO 1.2.3: no purchase-list unit the
    # default public game build lacks.
    import southern_access
    new = southern_access.leave_out(southern_access.apply(new))
    # The Arctic east of the Kola: the bases, forces and lanes the Northern Sea
    # Route campaign held until GCO became the one dynamic campaign.
    import arctic_theatre
    new = arctic_theatre.apply(new)
    # Africa and Antarctica: five African navies, the real foreign footprint
    # round the continent, its sea lanes, and the Antarctic logistics airfields.
    import africa_antarctica
    new = africa_antarctica.apply(new)
    # The Bosporus and the Dardanelles as passages for ships, and the Caspian's name.
    import turkish_straits
    new = turkish_straits.apply(new)
    # The Suez, Panama, Kiel and Corinth canals, and four straits and harbour ways
    # that were land on the route planner's map.
    import shipping_canals
    new = shipping_canals.apply(new)
    # What the collection gained since those layers: ships and aircraft that could
    # be bought and were nowhere in the world.
    import new_arrivals
    new = new_arrivals.apply(new, resolves)
    # The other trade routes, more airways, and civil ships that can appear.
    import sea_traffic
    new = sea_traffic.apply(new, resolves)
    # Named ships spelled the way the game's own hull list spells them, so each
    # gets its hull number; the names with no hull are declared stand-ins.
    import hull_name_match
    new = hull_name_match.apply(new)[0]
    # A group of borrowed hulls says whose it is, so its commander, flag and crew
    # are its own navy's and not the hull donor's.
    import force_nations
    new = force_nations.apply(new)
    # Real ground forces at the bases (garrisons, air defence, troops), and the
    # land war: its fronts, countries and divisions (land-warfare/README.md).
    sys.path.insert(0, str(ROOT / "integration" / "land-warfare"))
    import land_warfare
    land_warfare.apply(new)
    land_warfare.apply_land(new)
    new = new_arrivals.apply_after_land(new, resolves)
    # The troops every amphibious ship carries, and each nation's airlift transport.
    import landings_airlift
    landings_airlift.apply(new)
    # Missile batteries a player can buy for a base.
    import coastal_batteries
    coastal_batteries.apply(new)
    return new


# Notes the register's own rows carry in a name ("unnamed in R01" is a source
# of the register). A player reads these names, so the notes come off here, in
# the shipped campaign only; the register and its conversion keep them. A
# patrol names its force, so every string is changed alike.
WORKING_NOTES = ((" - report naming", ""), (" (unnamed in R01)", ""))


def without_working_notes(value):
    if isinstance(value, dict):
        return {key: without_working_notes(v) for key, v in value.items()}
    if isinstance(value, list):
        return [without_working_notes(v) for v in value]
    if isinstance(value, str):
        for note, instead in WORKING_NOTES:
            value = value.replace(note, instead)
    return value


def main():
    cfg = json.loads(SPEC.read_text(encoding="utf-8"))
    from modern_world import operations_manifest
    sys.path.insert(0, str(ROOT / "integration" / "campaign"))
    import build_pack as bp
    import southern_access
    import world_cable_taps
    new = world(json.loads(ORIGINAL.read_text(encoding="utf-8")), cfg,
                resolves=lambda uid: bp.unit_file(uid)[1] is not None)
    new = without_working_notes(new)
    # Shipyard service years for the SEST runtime (WorldShipyard.cs). DCM's
    # catalogue has no date field, so campaign.json is not changed by them.
    import service_years
    service_years.write(new)
    # The sourced years of the units without a ServiceDate (WorldUnitLists.cs).
    import unit_dates
    unit_dates.write()
    output = PACK / cfg["campaign"]["folder"] / "campaign.json"
    output.parent.mkdir(parents=True, exist_ok=True)
    # The published campaign.json ends without a line break (the 1.2.2 kit wrote
    # it so); tools/tests/test_southern_access.py holds this file to those bytes.
    output.write_text(render(new).rstrip("\n"), encoding="utf-8")
    (output.parent / "sest_operations.json").write_text(
        render(southern_access.operations(operations_manifest(new))), encoding="utf-8")
    # The cable a player of each side may tap, for the SEST runtime (WorldCableTap.cs).
    world_cable_taps.write(output.parent, new)
    # World weather for the SEST runtime (WorldClimate.cs); campaign.json is not changed.
    import world_climate
    world_climate.write(output.parent)
    # The tutorial's lessons for the SEST runtime (WorldTutorial.cs); campaign.json is not changed.
    import world_tutorial
    world_tutorial.write(output.parent, new, lambda uid: bp.unit_file(uid)[1] is not None)
    # Dynamic Campaign Mod 1.0.4 reads "seaRegions" from beside the campaign folders.
    import command_structure
    (PACK / command_structure.REGIONS_FILE).write_text(render(command_structure.regions_file()), encoding="utf-8")
    # Dynamic Campaign Mod's baked sector map. Without it a Career has no fleet
    # or sector commanders; the bake is committed, checked here against the
    # bounds and regions just written (sector_map.py, sector-bake/README.md).
    import sector_map
    sector_map.install(output.parent)
    # Dynamic Campaign Mod's baked land grid, held to the bases, land nations
    # and cities just written the same way (land_map.py, land-bake/README.md).
    import land_map
    land_map.install(output.parent)
    # Remove only our superseded generated menu entry. Never touch player saves.
    old_entry = PACK / "sest-world-sandbox" / "campaign.json"
    if old_entry.exists():
        old_entry.unlink()
        if not any(old_entry.parent.iterdir()):
            old_entry.parent.rmdir()
    # The same validator used by the base campaign must also accept the variant.
    result = subprocess.run([sys.executable, str(VALIDATOR), str(output)],
                            capture_output=True, text=True)
    if result.returncode:
        raise ValueError(result.stdout + result.stderr)
    print(f"modernised worldwide campaign: {len(new['bases'])} bases; {len(new['forces'])} forces; "
          f"{len(new['patrols'])} patrols; {len(new['catalogue'])} buy entries")


if __name__ == "__main__":
    main()
