"""Regional variant regression tests. Requires built pack and its dependencies."""
import importlib.util
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns"
DIST = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns"
SPEC = ROOT / "integration/world-sandbox/regions-2028.json"

# The 2028 order-of-battle layer (fleet_detail.py) runs after this one: it
# appends units to existing forces (ADD_TO) and adds forces and patrols of
# its own (NEW_FORCES). Its own promises are in test_fleet_detail.py; here
# it is counted, so this file still holds the regional layer to its own.
sys.path.insert(0, str(SPEC.parent))
import fleet_detail  # noqa: E402

DETAIL_FORCES = len(fleet_detail.NEW_FORCES)
DETAIL_PATROLS = sum(bool(s.get("patrol")) for s in fleet_detail.NEW_FORCES)
import arctic_theatre  # noqa: E402
ARCTIC_BASES, ARCTIC_FORCES, ARCTIC_PATROLS = (len(arctic_theatre.BASES), len(arctic_theatre.FORCES),
                                               len(arctic_theatre.PATROLS))
ARCTIC_CARGO = sum(bool(f.get("cargo")) for f in arctic_theatre.FORCES)
import africa_antarctica  # noqa: E402
import own_aircraft  # noqa: E402
AFRICA_BASES, AFRICA_FORCES, AFRICA_PATROLS = (len(africa_antarctica.BASES), len(africa_antarctica.FORCES),
                                               len(africa_antarctica.PATROLS))
DETAIL_CARGO = sum(bool(s.get("cargo")) for s in fleet_detail.NEW_FORCES)


def without_detail(force):
    """The force as the regional layer left it, before ADD_TO's tail and the
    nation of a group of borrowed hulls (force_nations.py)."""
    force = {k: v for k, v in force.items() if k != "nation"}
    tail = fleet_detail.ADD_TO.get(force["name"], [])
    if tail and force["units"][-len(tail):] == tail:
        return dict(force, units=force["units"][:-len(tail)])
    return force
ORIGINAL = "../legacy_campaigns/sest-world-sandbox/campaign.json"
VARIANT = "sest-world-regions-2028/campaign.json"


def load_builder():
    spec = importlib.util.spec_from_file_location(
        "build_regions", ROOT / "integration/world-sandbox/build_regions.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def builder_world_before_122(case):
    """The forces of the 1.2 world: the base the 1.2.2 changes were recorded against."""
    return json.loads((ROOT / "docs/releases/1.2.2/base/dynamic_campaigns" / VARIANT).read_bytes())["forces"]


class RegionalExpansionTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.original = json.loads((PACK / ORIGINAL).read_text(encoding="utf-8"))
        cls.variant = json.loads((PACK / VARIANT).read_text(encoding="utf-8"))
        cls.cfg = json.loads(SPEC.read_text(encoding="utf-8"))

    def test_original_is_archived_and_gco_and_its_regional_cuts_are_the_menu_entries(self):
        shipped = json.loads((DIST / VARIANT).read_text(encoding="utf-8"))
        self.assertEqual(self.variant, shipped)
        # The layer of January 2027 has its own test (test_new_arrivals.py).
        import new_arrivals
        world = new_arrivals.take_out(self.variant)
        self.assertEqual(json.loads((DIST / ORIGINAL).read_text(encoding="utf-8")), self.original)
        # GCO is the one dynamic campaign (its two regional cuts left after 1.2.3).
        self.assertEqual(sorted(p.parent.name for p in PACK.glob("*/campaign.json")),
                         ["sest-world-regions-2028"])
        self.assertEqual(self.variant["name"], "Global Command Operations (GCO)")
        self.assertNotEqual(self.original["id"], self.variant["id"])
        self.assertEqual(self.original["id"], "sest.world_sandbox_2028")
        self.assertEqual(self.variant["id"], "sest.world_sandbox_2028.regional")
        # MNO 1.2.2 (southern_access.py): 22 southern bases; the base helicopter
        # forces that left and one unit entry of a force that stays. MNO 1.2.3:
        # no purchase-list unit the default public game build lacks.
        import southern_access
        south = southern_access.data()
        left, lacks = set(south["forces_removed"]), set(south["default_build_lacks"])
        # The land war's harbours (land-warfare/theatres.json); its section has one comment.
        harbours = json.loads((ROOT / "integration/land-warfare/theatres.json").read_text(encoding="utf-8"))["harbours"]
        self.assertEqual(len(self.variant["bases"]),
                         len(self.original["bases"]) + 55 + ARCTIC_BASES + len(south["bases"]) + AFRICA_BASES + len(harbours) - 1)
        self.assertEqual(len(world["forces"]),
                         len(self.original["forces"]) + 26 + DETAIL_FORCES + ARCTIC_FORCES + AFRICA_FORCES - len(left))
        self.assertEqual(len(world["patrols"]), len(self.original["patrols"]) + 5 + DETAIL_PATROLS + ARCTIC_PATROLS
                         + AFRICA_PATROLS)
        # MNO's own aircraft for the nations that joined after the original's purchase list was made.
        joined = {uid: a for uid, a in own_aircraft.OWN.items() if a["nation"] in africa_antarctica.NATION_SIDE}
        # And those nations' own hulls from mods added later (africa_antarctica.OWN_UNITS).
        joined.update({uid: {"nation": nation} for uid, (_, nation) in africa_antarctica.OWN_UNITS.items()})
        self.assertEqual({r["unit"]: r["nation"] for r in self.variant["catalogue"] if r["unit"] in joined},
                         {uid: a["nation"] for uid, a in joined.items()})
        self.assertEqual(len(self.variant["catalogue"]), len(self.original["catalogue"]) - len(lacks) + len(joined))
        kept = []
        for force in self.original["forces"]:
            if force["name"] in left:
                continue
            gone = south["units_removed"].get(force["name"], [])
            kept.append(dict(force, units=[u for u in force["units"] if u not in gone]))
        # The names of its ships are in the game's own spelling since (hull_name_match.py).
        import hull_name_match
        kept = hull_name_match.apply(dict(self.original, forces=kept))[0]["forces"]
        # The register's working notes left the names a player reads (January 2027).
        clean = load_builder().without_working_notes
        kept = clean(kept)
        self.assertEqual([without_detail(f) for f in world["forces"][:len(kept)]], kept,
                         "Combined campaign must retain every original forces entry but those 1.2.2 took out")
        self.assertEqual(world["patrols"][:len(self.original["patrols"])], clean(self.original["patrols"]),
                         "Combined campaign must retain every original patrols entry")
        self.assertEqual({b["id"] for b in self.variant["bases"][:len(self.original["bases"])]},
                         {b["id"] for b in self.original["bases"]})
        self.assertEqual([{k:v for k,v in r.items() if k != "tier"} for r in self.variant["catalogue"]
                          if r["unit"] not in joined],
                         [{k:v for k,v in r.items() if k != "tier"} for r in self.original["catalogue"]
                          if r["unit"] not in lacks])
        # The civil aircraft of the airlift are worth what its other transports are (landings_airlift.py).
        hired = {unit for unit in self.variant["values"] if unit.startswith("civ_")} - set(self.original["values"])
        self.assertEqual({self.variant["values"][unit] for unit in hired}, {46})
        self.assertEqual({unit: value for unit, value in self.variant["values"].items() if unit not in joined and unit not in hired},
                         {unit: value for unit, value in self.original["values"].items() if unit not in lacks})
        self.assertNotIn("ch_ffg_jvh", self.variant["values"])
        bases = {b["id"]: b for b in self.variant["bases"]}
        red_detail = sum(bases[s["base"]]["side"] == "red" for s in fleet_detail.NEW_FORCES)
        red_arctic = sum(f["side"] == "red" for f in arctic_theatre.FORCES)
        red_africa = sum(bases[f["base"]]["side"] == "red" for f in africa_antarctica.FORCES)
        red_left = sum(f["side"] == "red" and f["name"] in left for f in builder_world_before_122(self))
        self.assertEqual(sum(f["side"] == "red" for f in world["forces"]),
                         123 + red_detail + red_arctic + red_africa - red_left)

    def test_shipped_variant_is_exactly_the_spec_rebuilt(self):
        # The JSON is generated, never hand-patched: the same builder and
        # serialisation on the same inputs give the same bytes.
        builder = load_builder()
        # world() is every layer main() applies, in the order of the published
        # file; campaign.json ends without a line break, as published.
        shipped = (PACK / VARIANT).read_text(encoding="utf-8")
        built = builder.world(self.original, self.cfg)
        # The land war of 26 December 2026 comes in with the land grid baked for
        # it (land-bake/README.md); until then its four keys are MNO 1.2.8's.
        import land_map
        old = json.loads(shipped)
        if not land_map.own_countries(old):
            for key in ("landGridOrigin", "landNations", "landWar", "divisionTemplates"):
                built[key] = old[key]
        self.assertEqual(builder.render(built).rstrip("\n"), shipped)

    def test_regional_supply_ships_replenish_without_changing_the_original(self):
        added = self.cfg["replenishment"]
        self.assertEqual(set(added), {"rfn_aor_pashin", "ir_aor_delvar"})
        for unit, load in self.original["replenishment"].items():
            self.assertEqual(self.variant["replenishment"][unit], load)
        for unit, load in added.items():
            self.assertEqual(self.variant["replenishment"][unit], load)
            self.assertNotIn(unit, self.original["replenishment"])
        import new_arrivals
        cargo = [f for f in new_arrivals.take_out(self.variant)["forces"] if f.get("cargo")]
        self.assertEqual(len(cargo), sum(bool(f.get("cargo")) for f in self.original["forces"]) + 4 + DETAIL_CARGO + ARCTIC_CARGO)
        for f in cargo:
            self.assertEqual(f["type"], "Surface")
            self.assertTrue(any(u.split()[0] in self.variant["replenishment"] for u in f["units"]), f["name"])

    def test_regional_patrols_stay_at_sea(self):
        try:
            from global_land_mask import globe
        except ImportError:
            self.skipTest("global_land_mask not installed")
        for patrol in self.cfg["patrols"]:
            points = patrol["points"]
            for a, b in zip(points, points[1:] + points[:1]):
                for i in range(41):
                    lat = a[0] + (b[0] - a[0]) * i / 40
                    lon = a[1] + (b[1] - a[1]) * i / 40
                    self.assertFalse(globe.is_land(lat, ((lon + 180) % 360) - 180),
                                     f"{patrol['force']}: land at {lat:.2f}, {lon:.2f}")

    def test_region_specs_resolve(self):
        names = {b["id"] for b in self.original["bases"]}
        depots = {b["id"] for b in self.original["bases"] if b.get("depot")}
        prices = set(self.original["values"])
        for site in self.cfg["sites"]:
            self.assertNotIn(site["base"]["id"], names)
            self.assertIn(site["base"]["supplyFrom"], depots)
            for f in site["forces"]:
                for unit in f["units"]:
                    self.assertIn(unit.split()[0], prices)
        for f in self.cfg.get("otherForces", []):
            for unit in f["units"]:
                self.assertIn(unit.split()[0], prices)


if __name__ == "__main__":
    unittest.main()
