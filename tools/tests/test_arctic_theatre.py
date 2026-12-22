"""The Arctic in GCO: the bases, forces, patrols and lanes arctic_theatre.py adds.

Until the update after MNO 1.2.3 these belonged to GCO: Northern Sea Route
2028, a campaign cut from GCO. That campaign and GCO: Northern Flank 2028 were
removed (owner, 22 Dec 2026) and what the route added went into GCO itself.
This holds the shipped GCO to the module, the module to DCM's rules, and the
removal to the pack.
"""
import copy
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
PACK = HERE / "SEST_World_Campaign/dynamic_campaigns"
DIST = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns"
GCO = "sest-world-regions-2028"
sys.path.insert(0, str(HERE))
import arctic_theatre  # noqa: E402
import command_structure  # noqa: E402

try:
    from global_land_mask import globe
except ImportError:          # the builder skips its water checks the same way
    globe = None


def wrap(lon):
    return lon - 360.0 if lon > 180.0 else lon


class ArcticInGco(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = json.loads((PACK / GCO / "campaign.json").read_text(encoding="utf-8"))
        cls.bases = {b["id"]: b for b in cls.world["bases"]}
        cls.forces = {f["name"]: f for f in cls.world["forces"]}

    def test_every_base_force_patrol_and_lane_is_in_gco_as_written(self):
        for b in arctic_theatre.BASES:
            with self.subTest(base=b["id"]):
                self.assertEqual(self.bases[b["id"]], b)
        for f in arctic_theatre.FORCES:
            with self.subTest(force=f["name"]):
                self.assertEqual(self.forces[f["name"]], f)
        patrols = {p["force"]: p for p in self.world["patrols"]}
        for p in arctic_theatre.PATROLS:
            with self.subTest(patrol=p["force"]):
                self.assertEqual(patrols[p["force"]], p)
        lanes = {l["name"]: l for l in self.world["traffic"]["lanes"]}
        for name, weight, points in arctic_theatre.LANES:
            with self.subTest(lane=name):
                self.assertEqual(lanes[name], {"name": name, "weight": weight, "points": [list(p) for p in points]})
        labels = {l["text"] for l in self.world["labels"]}
        self.assertTrue({t for t, _la, _lo in arctic_theatre.LABELS} <= labels)

    def test_counts(self):
        self.assertEqual((len(arctic_theatre.BASES), len(arctic_theatre.FORCES),
                          len(arctic_theatre.PATROLS), len(arctic_theatre.LANES)), (14, 17, 5, 12))

    def test_supply_and_sides(self):
        for b in arctic_theatre.BASES:
            with self.subTest(base=b["id"]):
                self.assertTrue(b.get("depot") or b.get("supplyFrom"), "neither a depot nor supplied")
                if "supplyFrom" in b:
                    source = self.bases[b["supplyFrom"]]
                    self.assertEqual(source["side"], b["side"])
                self.assertIn(b["nation"], next(s for s in self.world["sides"] if s["id"] == b["side"])["nations"])
        for f in arctic_theatre.FORCES:
            with self.subTest(force=f["name"]):
                self.assertEqual(self.bases[f["base"]]["side"], f["side"])
                for unit in f["units"]:
                    self.assertIn(unit.split(" x")[0], self.world["values"], "not a priced GCO unit")

    def test_everything_lies_in_a_gco_sea_region_inside_the_world(self):
        b = self.world["bounds"]
        points = [(x["lat"], x["lon"]) for x in arctic_theatre.BASES]
        points += [tuple(f["at"]) for f in arctic_theatre.FORCES if "at" in f]
        points += [tuple(pt) for p in arctic_theatre.PATROLS for pt in p["points"]]
        points += [tuple(pt) for _n, _w, pts in arctic_theatre.LANES for pt in pts]
        for lat, lon in points:
            with self.subTest(point=(lat, lon)):
                self.assertTrue(b["latMin"] <= lat <= b["latMax"] and b["lonMin"] <= lon <= b["lonMax"])
        for f in arctic_theatre.FORCES:
            if "at" in f:
                with self.subTest(force=f["name"]):
                    self.assertTrue(command_structure.region_of(*f["at"]))

    @unittest.skipIf(globe is None, "global_land_mask not installed")
    def test_groups_at_sea_and_their_patrols_are_on_water(self):
        for f in arctic_theatre.FORCES:
            if "at" in f:
                with self.subTest(force=f["name"]):
                    self.assertTrue(globe.is_ocean(f["at"][0], wrap(f["at"][1])))
        for p in arctic_theatre.PATROLS:
            for lat, lon in p["points"]:
                with self.subTest(patrol=p["force"], point=(lat, lon)):
                    self.assertTrue(globe.is_ocean(lat, wrap(lon)))

    def test_apply_refuses_a_second_run_and_a_missing_supply_source(self):
        with self.assertRaises(ValueError):
            arctic_theatre.apply(self.world)
        bare = copy.deepcopy(self.world)
        mine = {b["id"] for b in arctic_theatre.BASES}
        names = {f["name"] for f in arctic_theatre.FORCES}
        lanes = {n for n, _w, _p in arctic_theatre.LANES}
        bare["bases"] = [b for b in bare["bases"] if b["id"] not in mine and b["id"] != "hn_kola_olenya_airbase"]
        bare["forces"] = [f for f in bare["forces"] if f["name"] not in names]
        bare["patrols"] = [p for p in bare["patrols"] if p["force"] not in names]
        bare["traffic"]["lanes"] = [l for l in bare["traffic"]["lanes"] if l["name"] not in lanes]
        with self.assertRaises(ValueError) as caught:
            arctic_theatre.apply(bare)
        self.assertIn("hn_kola_olenya_airbase", str(caught.exception))


class RegionalCutsAreGone(unittest.TestCase):
    def test_gco_is_the_only_campaign_in_the_pack_and_the_edition(self):
        for root in (PACK, DIST):
            with self.subTest(root=root.parent.parent.name):
                self.assertEqual(sorted(p.parent.name for p in root.glob("*/campaign.json")), [GCO])
                self.assertEqual(sorted(p.name for p in root.glob("sea_regions_*.json")), ["sea_regions_world.json"])

    def test_the_builders_are_gone(self):
        self.assertFalse((HERE / "build_northern_flank.py").exists())
        self.assertFalse((HERE / "build_northern_sea_route.py").exists())

    def test_the_read_me_says_so(self):
        text = (PACK.parent / "WORLD-CAMPAIGN-READ-ME.txt").read_text(encoding="utf-8")
        self.assertIn("have been removed", text)
        self.assertNotIn("{", text)


if __name__ == "__main__":
    unittest.main()
