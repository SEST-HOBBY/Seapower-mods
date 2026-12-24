"""Africa and Antarctica in GCO: the nations, bases, forces and lanes africa_antarctica.py adds.

The owner asked on 24 Dec 2026 why both were almost empty and chose to fill
them out, African navies included. This holds the shipped GCO to the module,
the module to Dynamic Campaign Mod's rules, and Antarctica to the treaty: no
force is stationed there.
"""
import copy
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
PACK = HERE / "SEST_World_Campaign/dynamic_campaigns"
FIXES = ROOT / "integration/collection-fixes/SEST_Collection_Fixes"
GCO = "sest-world-regions-2028"
sys.path.insert(0, str(HERE))
import africa_antarctica as layer  # noqa: E402
import command_structure  # noqa: E402
import submarines  # noqa: E402

try:
    from global_land_mask import globe
except ImportError:          # the builder skips its water checks the same way
    globe = None


class AfricaAndAntarcticaInGco(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = json.loads((PACK / GCO / "campaign.json").read_text(encoding="utf-8"))
        cls.bases = {b["id"]: b for b in cls.world["bases"]}
        cls.forces = {f["name"]: f for f in cls.world["forces"]}
        cls.side_of = {n: s["id"] for s in cls.world["sides"] for n in s["nations"]}

    def test_every_base_patrol_and_lane_is_in_gco_as_written(self):
        for b in layer.BASES:
            with self.subTest(base=b["id"]):
                self.assertEqual(self.bases[b["id"]], b)
        for f in layer.FORCES:
            with self.subTest(force=f["name"]):
                built = self.forces[f["name"]]
                self.assertEqual({k: built[k] for k in f}, f)
                self.assertEqual(built["side"], self.bases[f["base"]]["side"])
        patrols = {p["force"]: p for p in self.world["patrols"]}
        for p in layer.PATROLS:
            with self.subTest(patrol=p["force"]):
                self.assertEqual(patrols[p["force"]], p)
        lanes = {l["name"]: l for l in self.world["traffic"]["lanes"]}
        for name, weight, points in layer.LANES:
            with self.subTest(lane=name):
                self.assertEqual(lanes[name], {"name": name, "weight": weight, "points": [list(p) for p in points]})
        self.assertTrue({t for t, _la, _lo in layer.LABELS} <= {l["text"] for l in self.world["labels"]})

    def test_counts(self):
        self.assertEqual((len(layer.BASES), len(layer.FORCES), len(layer.PATROLS), len(layer.LANES)),
                         (36, 33, 2, 4))

    def test_the_five_nations_have_a_side_and_every_table_dynamic_campaign_mod_draws_on(self):
        for nation, side in layer.NATION_SIDE.items():
            with self.subTest(nation=nation):
                self.assertEqual(self.side_of[nation], side)
                for section in ("garrisons", "airDefence", "troops"):
                    self.assertTrue(self.world["ground"][section][nation])
                for section in ("merchants", "escorts", "airlifts"):
                    self.assertTrue(self.world["convoys"][section][nation])
                self.assertIn(self.world["convoys"]["escorts"][nation], self.world["values"])
                self.assertIn(self.world["convoys"]["airlifts"][nation], self.world["values"])
                depots = [b for b in layer.BASES if b["nation"] == nation and b.get("depot")]
                self.assertEqual(len(depots), 1, "one home port that is its depot")

    def test_every_unit_of_a_new_nation_says_what_it_stands_for(self):
        for f in layer.FORCES:
            nation = self.bases[f["base"]]["nation"]
            if nation in layer.NATION_SIDE:
                for unit in f["units"]:
                    with self.subTest(force=f["name"], unit=unit):
                        basis, stands_for = layer.STAND_INS[nation][unit.split(" ")[0]]
                        self.assertIn(basis, ("in service", "same class", "closest type"))
                        self.assertTrue(stands_for)

    def test_supply_sides_and_prices(self):
        for b in layer.BASES:
            with self.subTest(base=b["id"]):
                self.assertEqual(self.side_of[b["nation"]], b["side"])
                self.assertTrue(b.get("depot") or b.get("supplyFrom"), "neither a depot nor supplied")
                if "supplyFrom" in b:
                    source = self.bases[b["supplyFrom"]]
                    self.assertEqual(source["side"], b["side"])
                    self.assertTrue(source.get("depot"))
                self.assertEqual("field" in b, b["kind"] == "AirBase")
                if "field" in b:
                    self.assertIn(b["id"], layer.HEADING_SOURCE)
        for f in layer.FORCES:
            for unit in f["units"]:
                with self.subTest(force=f["name"], unit=unit):
                    self.assertIn(unit.split(" ")[0], self.world["values"], "not a priced GCO unit")

    def test_submarines_have_a_mapping(self):
        for f in layer.FORCES:
            nation = self.bases[f["base"]]["nation"]
            for unit in f["units"]:
                uid = unit.split(" ")[0]
                if "_ss_" in uid or "_ssk_" in uid:
                    with self.subTest(nation=nation, unit=uid):
                        self.assertIn((nation, uid), submarines.MAPPINGS)

    def test_no_force_is_stationed_in_antarctica(self):
        for f in self.world["forces"]:
            with self.subTest(force=f["name"]):
                self.assertNotIn(f["base"], layer.ANTARCTIC_AIRFIELDS)
        for bid in layer.ANTARCTIC_AIRFIELDS:
            with self.subTest(base=bid):
                self.assertLess(self.bases[bid]["lat"], -60.0)
                self.assertEqual(self.bases[bid]["kind"], "AirBase")
        with self.assertRaises(ValueError):
            saved = list(layer.FORCES)
            try:
                layer.FORCES.append({"name": "A fighter squadron on the ice", "base": "ant_us_phoenix",
                                     "type": "Air", "units": ["usaf_f-22 x2"]})
                layer.apply(self.without_the_layer())
            finally:
                layer.FORCES[:] = saved

    def test_everything_lies_inside_the_world_and_groups_at_sea_in_a_sea_region(self):
        b = self.world["bounds"]
        points = [(x["lat"], x["lon"]) for x in layer.BASES]
        points += [tuple(f["at"]) for f in layer.FORCES if "at" in f]
        points += [tuple(pt) for p in layer.PATROLS for pt in p["points"]]
        points += [tuple(pt) for _n, _w, pts in layer.LANES for pt in pts]
        for lat, lon in points:
            with self.subTest(point=(lat, lon)):
                self.assertTrue(b["latMin"] <= lat <= b["latMax"] and b["lonMin"] <= lon <= b["lonMax"])
        for f in layer.FORCES:
            if "at" in f:
                with self.subTest(force=f["name"]):
                    self.assertTrue(command_structure.region_of(*f["at"]))

    @unittest.skipIf(globe is None, "global_land_mask not installed")
    def test_harbours_groups_patrols_and_lanes_are_on_water(self):
        for base in layer.BASES:
            if base["kind"] != "AirBase":
                with self.subTest(harbour=base["id"]):
                    self.assertTrue(globe.is_ocean(base["lat"], base["lon"]))
        for f in layer.FORCES:
            if "at" in f:
                with self.subTest(force=f["name"]):
                    self.assertTrue(globe.is_ocean(*f["at"]))
        for p in layer.PATROLS:
            for lat, lon in p["points"]:
                with self.subTest(patrol=p["force"], point=(lat, lon)):
                    self.assertTrue(globe.is_ocean(lat, lon))
        for name, _weight, points in layer.LANES:
            for (lat0, lon0), (lat1, lon1) in zip(points, points[1:]):
                steps = max(2, int(60 * max(abs(lat1 - lat0), abs(lon1 - lon0))))    # about 1 nm
                for i in range(steps + 1):
                    lat, lon = lat0 + (lat1 - lat0) * i / steps, lon0 + (lon1 - lon0) * i / steps
                    if globe.is_land(lat, lon):
                        self.fail(f"{name}: land at {lat:.2f}, {lon:.2f}")

    def without_the_layer(self):
        bare = copy.deepcopy(self.world)
        mine = {b["id"] for b in layer.BASES}
        names = {f["name"] for f in layer.FORCES}
        lanes = {n for n, _w, _p in layer.LANES}
        bare["bases"] = [b for b in bare["bases"] if b["id"] not in mine]
        bare["forces"] = [f for f in bare["forces"] if f["name"] not in names]
        bare["patrols"] = [p for p in bare["patrols"] if p["force"] not in names]
        bare["traffic"]["lanes"] = [l for l in bare["traffic"]["lanes"] if l["name"] not in lanes]
        for side in bare["sides"]:
            side["nations"] = [n for n in side["nations"] if n not in layer.NATION_SIDE]
        return bare

    def test_apply_refuses_a_second_run_and_a_missing_supply_source(self):
        with self.assertRaises(ValueError):
            layer.apply(self.world)
        bare = self.without_the_layer()
        self.assertEqual(len(layer.apply(bare)["bases"]), len(self.world["bases"]))
        bare["bases"] = [b for b in bare["bases"] if b["id"] != "home_fra_toulon"]
        with self.assertRaises(ValueError) as caught:
            layer.apply(bare)
        self.assertIn("home_fra_toulon", str(caught.exception))

    def test_nothing_gco_had_before_is_removed_or_renamed(self):
        """Dynamic Campaign Mod refuses a save that holds a base the campaign no longer has."""
        before = json.loads((ROOT / "docs/releases/1.2.2/update/dynamic_campaigns" / GCO / "campaign.json")
                            .read_text(encoding="utf-8"))
        self.assertTrue({b["id"] for b in before["bases"]} <= set(self.bases))


class FlagsAndNames(unittest.TestCase):
    def test_nigeria_and_kenya_have_a_name_and_a_flag_picture(self):
        names = (FIXES / "language_en/nations.ini").read_text(encoding="utf-8")
        table = (FIXES / "ui/Default/Settings_UI_General.ini").read_text(encoding="utf-8")
        for nation in ("Nigeria", "Kenya"):
            with self.subTest(nation=nation):
                self.assertIn(f"\n{nation}={nation}\n", names)
                line = next(l for l in table.splitlines() if l.startswith(nation + "="))
                self.assertTrue((FIXES / line.split("=", 1)[1].strip()).is_file(), line)

    def test_the_game_names_the_other_three(self):
        vanilla = (ROOT / "mods-source/_vanilla/original/language_en/nations.ini").read_text(encoding="utf-8")
        for nation in ("Algeria", "Morocco", "South_Africa"):
            with self.subTest(nation=nation):
                self.assertIn(f"\n{nation}=", vanilla)


if __name__ == "__main__":
    unittest.main()
