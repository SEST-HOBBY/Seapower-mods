"""GCO: Northern Flank 2028 is GCO cut to 50-81N, 35W-60E, plus only what a smaller map needs.

integration/world-sandbox/build_northern_flank.py builds it from GCO's
generated campaign.json every time build_regions.py runs. These tests hold it
to that: the shipped files are the builder's output byte for byte, GCO's buy
list, prices and forces come through unchanged, and what it adds (supply
depots, yards, sea regions, fleets, Career starts, lanes and airways) meets
Dynamic Campaign Mod's own rules and the land mask.
"""
import json
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
sys.path.insert(0, str(HERE))
import build_dynamic_campaign as adapter  # noqa: E402
import build_northern_flank as nf  # noqa: E402
import command_structure as cs  # noqa: E402

PACK = HERE / "SEST_World_Campaign/dynamic_campaigns"
DIST = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns"
GCO = "sest-world-regions-2028/campaign.json"
CAMPAIGN = nf.FOLDER + "/campaign.json"
# Copied whole from GCO: the owner's standard prices and full buy list among them.
COPIED = ("start", "sides", "fogOfWar", "enemyAirlifts", "ai", "invasions", "ranks", "airWings",
          "replenishment", "tankers", "territories", "values", "catalogue", "ground", "convoys", "spyShips")


def load(folder, rel):
    return json.loads((folder / rel).read_text(encoding="utf-8"))


class NorthernFlank(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.gco = load(PACK, GCO)
        cls.nf = load(PACK, CAMPAIGN)
        cls.bases = {b["id"]: b for b in cls.nf["bases"]}

    def test_shipped_files_are_the_builder_output_from_shipped_gco(self):
        self.assertEqual(nf.render(nf.build(self.gco)), (PACK / CAMPAIGN).read_text(encoding="utf-8"))
        self.assertEqual(nf.render(nf.regions_file()), (PACK / nf.REGIONS_FILE).read_text(encoding="utf-8"))
        for rel in (CAMPAIGN, nf.REGIONS_FILE):
            self.assertEqual((DIST / rel).read_bytes(), (PACK / rel).read_bytes(), rel)

    def test_identity_is_its_own(self):
        self.assertEqual(self.nf["id"], "sest.world_sandbox_2028.northern_flank")
        self.assertEqual(self.nf["name"], "GCO: Northern Flank 2028")
        self.assertEqual(self.nf["seaRegions"], "sea_regions_northern_flank.json")
        self.assertEqual(self.nf["bounds"], {"latMin": 50.0, "latMax": 81.0, "lonMin": -35.0, "lonMax": 60.0})
        # Not GCO's id, nor under the prefix SEST's GCO battle briefings match
        # (runtime/WorldBattleBriefing.cs): its battles keep DCM's own briefing.
        self.assertFalse(self.nf["id"].startswith(self.gco["id"]))
        self.assertEqual(list(self.nf), list(self.gco))

    def test_gco_buy_list_prices_and_rules_come_through_unchanged(self):
        for key in COPIED:
            self.assertEqual(self.nf[key], self.gco[key], key)
        self.assertEqual(len(self.nf["catalogue"]), len(self.gco["catalogue"]))
        intent = {s: self.gco["story"]["opening"][s]["intent"] for s in ("blue", "red")}
        self.assertEqual({s: self.nf["story"]["opening"][s]["intent"] for s in intent}, intent)

    def test_every_gco_base_force_and_patrol_inside_is_kept_and_nothing_outside(self):
        inside = [b["id"] for b in self.gco["bases"] if nf.inside(b["lat"], b["lon"])]
        self.assertEqual([b["id"] for b in self.nf["bases"]], inside)
        self.assertEqual(len(inside), 34)
        theirs = [f for f in self.gco["forces"] if f["base"] in self.bases]
        self.assertEqual(self.nf["forces"], theirs + nf.EXTRA_FORCES)
        names = {f["name"] for f in self.nf["forces"]}
        self.assertEqual(self.nf["patrols"], [p for p in self.gco["patrols"] if p["force"] in names])
        self.assertEqual(len(self.nf["patrols"]), 5)

    def test_every_base_draws_supply_from_a_depot_of_its_side_inside(self):
        moved = {}
        gco = {b["id"]: b for b in self.gco["bases"]}
        for b in self.nf["bases"]:
            if "supplyFrom" in b:
                depot = self.bases[b["supplyFrom"]]
                self.assertTrue(depot.get("depot"), b["id"])
                self.assertEqual(depot["side"], b["side"], b["id"])
                if b["supplyFrom"] != gco[b["id"]]["supplyFrom"]:
                    moved[b["id"]] = b["supplyFrom"]
        self.assertEqual(moved, {"rus_engels2_airbase": "home_rus_baltiysk",
                                 "ops_usa_lakenheath": "home_uk_portsmouth",
                                 "ops_usa_mildenhall": "home_uk_portsmouth"})

    def test_every_nation_takes_delivery_at_a_naval_depot_here(self):
        # Dynamic Campaign Mod 1.0.5 Shipyards.YardFor: the nation's yards held
        # by its side, else a depot of that nation, else the side's first depot
        # (Olenya, an air base, for red). Every nation has a naval yard here.
        side_of = {n: s["id"] for s in self.nf["sides"] for n in s["nations"]}
        self.assertEqual(set(self.nf["yards"]), set(side_of))

        def naval_depot(bid, side):
            b = self.bases.get(bid)
            return b is not None and b.get("depot") and b["kind"] != "AirBase" and b["side"] == side

        for nation, ids in self.nf["yards"].items():
            for bid in nf._ids(ids):
                self.assertTrue(naval_depot(bid, side_of[nation]), f"{nation}: {bid}")
        cat = {e["unit"]: e for e in self.nf["catalogue"]}
        for unit, ids in self.nf["yardChoices"].items():
            picks = nf._ids(ids)
            self.assertGreaterEqual(len(set(picks)), 2, unit)
            for bid in picks:
                self.assertTrue(naval_depot(bid, cat[unit]["side"]), f"{unit}: {bid}")
        for nation, ids in self.nf["aircraftYards"].items():
            for bid in nf._ids(ids):
                self.assertTrue(naval_depot(bid, side_of[nation]), f"{nation}: {bid}")

    def test_command_structure_meets_dcm_rules_on_a_finer_grid(self):
        cs.check(self.nf, is_water=adapter.is_water, step=0.5, regions=nf.REGIONS, bounds=nf.BOUNDS,
                 inland=nf.INLAND, label="Northern Flank command structure")
        self.assertEqual([f["navy"] for f in self.nf["fleets"]], ["rn", "rnon", "bundesmarine", "soviet", "soviet"])

    def test_career_starts_are_gcos_four_inside_and_three_of_its_own(self):
        starts = self.nf["careerStarts"]["starts"]
        gco = {s["id"]: s for s in self.gco["careerStarts"]["starts"]}
        self.assertEqual(starts[:4], [gco[i] for i in nf.GCO_STARTS])
        self.assertEqual([s["id"] for s in starts[4:]], ["nf_no_vestfjorden", "nf_de_fehmarn", "nf_ru_gdansk"])
        self.assertEqual({k: v for k, v in self.nf["careerStarts"].items() if k != "starts"},
                         {k: v for k, v in self.gco["careerStarts"].items() if k != "starts"})
        held = {(f["side"], r) for f in self.nf["fleets"] for r in f["regions"]}
        side_of = {n: s["id"] for s in self.nf["sides"] for n in s["nations"]}
        for s in starts:
            points = [(s["lat"], s["lon"])] + ([(s["firstOrder"]["lat"], s["firstOrder"]["lon"])]
                                               if "lat" in s["firstOrder"] else [])
            for lat, lon in points:
                regions = cs.region_of(lat, lon, nf.REGIONS)
                self.assertEqual(len(regions), 1, s["id"])
                self.assertIn((side_of[s["nations"][0]], regions[0]), held, s["id"])
            self.assertTrue(s["name"].isascii() and s["firstOrder"]["title"].isascii(), s["id"])

    def test_lanes_airways_and_labels_lie_inside_and_lanes_on_water(self):
        t = self.nf["traffic"]
        self.assertEqual(len(t["lanes"]), 7)
        for lane in t["lanes"]:
            pts = lane["points"]
            self.assertTrue(all(nf.inside(*p) for p in pts), lane["name"])
            if adapter.globe is not None:
                for a, b in zip(pts, pts[1:]):
                    self.assertTrue(adapter.segment_wet(tuple(a), tuple(b), step_nm=3), f"{lane['name']}: {a}-{b}")
        for way in t["airways"]:
            self.assertTrue(all(nf.inside(*p) for p in way["points"]), way["name"])
            self.assertTrue(set(way["airliners"]) <= set(t["airliners"]), way["name"])
        self.assertEqual(set(t["airliners"]), {a for w in t["airways"] for a in w["airliners"]})
        for a in t["airliners"]:
            uid, _, squadron = a.partition("/")
            self.assertIn(squadron, adapter.bp.squadrons(uid), a)
        for label in self.nf["labels"]:
            self.assertTrue(nf.inside(label["lat"], label["lon"]), label["text"])

    def test_the_carrier_group_is_buyable_kit_with_a_supply_ship(self):
        (group,) = nf.EXTRA_FORCES
        self.assertIn(group, self.nf["forces"])
        units = [u.split()[0] for u in group["units"]]
        for uid in units:
            self.assertIn(uid, self.nf["values"])
            self.assertIsNotNone(adapter.bp.unit_file(uid)[1], uid)
        self.assertTrue(any(u in self.nf["replenishment"] for u in units))
        self.assertEqual(cs.region_of(*group["at"], nf.REGIONS), ["norwegian_barents"])

    def test_the_world_weather_sidecar_is_gcos_under_its_own_id(self):
        import world_climate
        rel = nf.FOLDER + "/" + world_climate.FILE_NAME
        shipped = (PACK / rel).read_text(encoding="utf-8")
        self.assertEqual(shipped, world_climate.render(nf.climate()))
        self.assertEqual((DIST / rel).read_bytes(), (PACK / rel).read_bytes())
        doc, world = json.loads(shipped), world_climate.document()
        self.assertEqual(doc["id"], "sest-world-northern-flank")
        self.assertNotEqual(doc["id"], world["id"])
        self.assertEqual({k: v for k, v in doc.items() if k not in ("id", "name")},
                         {k: v for k, v in world.items() if k not in ("id", "name")})
        self.assertEqual(world_climate.check(doc), [])

    def test_the_campaign_checker_passes(self):
        result = subprocess.run([sys.executable, str(HERE / "check_dynamic_campaign.py"), str(PACK / CAMPAIGN)],
                                capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)


if __name__ == "__main__":
    unittest.main()
