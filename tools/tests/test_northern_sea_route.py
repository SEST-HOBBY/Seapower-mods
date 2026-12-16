"""GCO: Northern Sea Route 2028 is GCO cut to 62-85N, 15-215E, plus the Arctic GCO lacks.

integration/world-sandbox/build_northern_sea_route.py builds it from GCO's
generated campaign.json every time build_regions.py runs. These tests hold it
to that: the shipped files are the builder's output byte for byte, GCO's buy
list, prices and forces inside come through unchanged, and what it adds (the
Arctic bases and their forces, supply, yards, sea regions, fleets, Career
starts, lanes and airways) meets Dynamic Campaign Mod's own rules and the land
mask. The race against the freeze it describes is SEST's sea ice model's
(tools/sea_ice_model.py), and the dates in its texts are held to it.
"""
import datetime
import json
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(ROOT / "tools"))
import build_dynamic_campaign as adapter  # noqa: E402
import build_northern_sea_route as nsr  # noqa: E402
import command_structure as cs  # noqa: E402
import sea_ice_model  # noqa: E402

PACK = HERE / "SEST_World_Campaign/dynamic_campaigns"
DIST = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns"
GCO = "sest-world-regions-2028/campaign.json"
CAMPAIGN = nsr.FOLDER + "/campaign.json"
COPIED = ("start", "sides", "fogOfWar", "enemyAirlifts", "ai", "invasions", "ranks", "airWings",
          "replenishment", "tankers", "territories", "values", "catalogue", "ground", "convoys", "spyShips")


def load(folder, rel):
    return json.loads((folder / rel).read_text(encoding="utf-8"))


def ice(lat, lon, day):
    return sea_ice_model.concentration(lat, lon if lon <= 180 else lon - 360, datetime.date.fromisoformat(day))


class NorthernSeaRoute(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.gco = load(PACK, GCO)
        cls.ns = load(PACK, CAMPAIGN)
        cls.bases = {b["id"]: b for b in cls.ns["bases"]}

    def test_shipped_files_are_the_builder_output_from_shipped_gco(self):
        self.assertEqual(nsr.render(nsr.build(self.gco)), (PACK / CAMPAIGN).read_text(encoding="utf-8"))
        self.assertEqual(nsr.render(nsr.regions_file()), (PACK / nsr.REGIONS_FILE).read_text(encoding="utf-8"))
        for rel in (CAMPAIGN, nsr.REGIONS_FILE):
            self.assertEqual((DIST / rel).read_bytes(), (PACK / rel).read_bytes(), rel)

    def test_identity_is_its_own(self):
        self.assertEqual(self.ns["id"], "sest.world_sandbox_2028.northern_sea_route")
        self.assertEqual(self.ns["name"], "GCO: Northern Sea Route 2028")
        self.assertEqual(self.ns["seaRegions"], "sea_regions_northern_sea_route.json")
        self.assertEqual(self.ns["bounds"], {"latMin": 62.0, "latMax": 85.0, "lonMin": 15.0, "lonMax": 215.0})
        self.assertFalse(self.ns["id"].startswith(self.gco["id"]))
        self.assertEqual(self.gco["id"], nsr.GCO_ID)
        self.assertEqual(list(self.ns), list(self.gco))
        with self.assertRaises(ValueError):
            nsr.build(self.ns)

    def test_gco_buy_list_prices_and_rules_come_through_unchanged(self):
        for key in COPIED:
            self.assertEqual(self.ns[key], self.gco[key], key)
        intent = {s: self.gco["story"]["opening"][s]["intent"] for s in ("blue", "red")}
        self.assertEqual({s: self.ns["story"]["opening"][s]["intent"] for s in intent}, intent)

    def test_gco_inside_is_kept_and_the_arctic_bases_are_added(self):
        inside = [b["id"] for b in self.gco["bases"] if nsr.inside(b["lat"], b["lon"])]
        self.assertEqual(len(inside), 7)
        self.assertEqual([b["id"] for b in self.ns["bases"]], inside + [b["id"] for b in nsr.EXTRA_BASES])
        gco_ids = {b["id"] for b in self.gco["bases"]}
        names = [b["name"] for b in self.ns["bases"]]
        self.assertEqual(len(set(names)), len(names))
        for b in nsr.EXTRA_BASES:
            self.assertNotIn(b["id"], gco_ids)
            self.assertTrue(b["name"].isascii() and "," not in b["name"], b["id"])
            self.assertTrue(nsr.inside(b["lat"], b["lon"]), b["id"])
            if "field" in b:
                self.assertEqual(b["kind"], "AirBase")
                self.assertIn(b["field"]["unit"], adapter.STOCK_FIELDS)
                self.assertFalse(adapter.is_water(b["field"]["lat"], b["field"]["lon"]), b["id"])
            else:
                # A harbour anchor on water, so convoys and ships reach it.
                self.assertIn(b["kind"], ("NavalBase", "Port"))
                self.assertTrue(adapter.is_water(b["lat"], b["lon"]), b["id"])
        theirs = [f for f in self.gco["forces"] if f["base"] in self.bases]
        self.assertEqual(self.ns["forces"], theirs + nsr.EXTRA_FORCES)
        names = {f["name"] for f in self.ns["forces"]}
        self.assertEqual(self.ns["patrols"],
                         [p for p in self.gco["patrols"] if p["force"] in names] + nsr.EXTRA_PATROLS)

    def test_supply_runs_along_the_route(self):
        """Every base draws from a depot of its side here; the Arctic bases east of
        the Kola by convoy from Severomorsk or Provideniya, the islands by air."""
        for b in self.ns["bases"]:
            if "supplyFrom" in b:
                depot = self.bases[b["supplyFrom"]]
                self.assertTrue(depot.get("depot"), b["id"])
                self.assertEqual(depot["side"], b["side"], b["id"])
        by_convoy = {b["id"] for b in self.ns["bases"] if b.get("supplyFrom") == "home_rus_severomorsk"}
        self.assertTrue({"rus_nsr_severodvinsk", "rus_nsr_sabetta", "rus_nsr_dikson", "rus_nsr_tiksi",
                         "rus_nsr_temp"} <= by_convoy)
        self.assertEqual({b["id"] for b in self.ns["bases"] if b.get("supplyFrom") == "rus_nsr_provideniya"},
                         {"rus_nsr_pevek", "rus_nsr_anadyr"})
        self.assertEqual(self.bases["rus_nsr_rogachevo"]["supplyFrom"], "hn_kola_olenya_airbase")
        self.assertEqual(self.bases["rus_nsr_nagurskoye"]["supplyFrom"], "hn_kola_olenya_airbase")
        self.assertEqual(self.bases["hn_evenes_air_station"]["supplyFrom"], "nor_nsr_ramsund")
        for depot in ("home_rus_severomorsk", "rus_nsr_provideniya", "nor_nsr_ramsund", "us_nsr_nome"):
            self.assertEqual(self.bases[depot].get("convoys"), 10, depot)

    def test_every_nation_takes_delivery_at_a_naval_depot_here(self):
        side_of = {n: s["id"] for s in self.ns["sides"] for n in s["nations"]}
        self.assertEqual(set(self.ns["yards"]), set(side_of))

        def naval_depot(bid, side):
            b = self.bases.get(bid)
            return b is not None and b.get("depot") and b["kind"] != "AirBase" and b["side"] == side

        for nation, ids in self.ns["yards"].items():
            for bid in [i.strip() for i in ids.split(",")]:
                self.assertTrue(naval_depot(bid, side_of[nation]), f"{nation}: {bid}")
        self.assertEqual(self.ns["yards"]["US"].split(",")[0], "us_nsr_nome")
        for nation, ids in self.ns["aircraftYards"].items():
            for bid in [i.strip() for i in ids.split(",")]:
                self.assertTrue(naval_depot(bid, side_of[nation]), f"{nation}: {bid}")

    def test_command_structure_meets_dcm_rules_on_a_finer_grid(self):
        cs.check(self.ns, is_water=adapter.is_water, step=0.5, regions=nsr.REGIONS, bounds=nsr.BOUNDS,
                 inland=nsr.INLAND, label="Northern Sea Route command structure")
        self.assertEqual([f["navy"] for f in self.ns["fleets"]], ["rnon", "usn", "soviet", "soviet"])

    def test_the_regions_tile_the_bounds(self):
        s, n, w, e = nsr.BOUNDS
        area = sum((rn - rs) * (re - rw) for _name, rects in nsr.REGIONS.values() for rs, rn, rw, re in rects)
        self.assertEqual(area, (n - s) * (e - w))
        for name, _rects in nsr.REGIONS.values():
            self.assertTrue(name.isascii(), name)

    def test_career_starts_are_gcos_two_inside_and_eight_of_its_own(self):
        starts = self.ns["careerStarts"]["starts"]
        gco = {s["id"]: s for s in self.gco["careerStarts"]["starts"]}
        self.assertEqual(starts[:2], [gco[i] for i in nsr.GCO_STARTS])
        self.assertEqual(len(starts), 10)
        side_of = {n: s["id"] for s in self.ns["sides"] for n in s["nations"]}
        sides = [side_of[s["nations"][0]] for s in starts]
        self.assertEqual((sides.count("blue"), sides.count("red")), (5, 5))
        held = {(f["side"], r) for f in self.ns["fleets"] for r in f["regions"]}
        for s in starts:
            points = [(s["lat"], s["lon"])] + ([(s["firstOrder"]["lat"], s["firstOrder"]["lon"])]
                                               if "lat" in s["firstOrder"] else [])
            for lat, lon in points:
                self.assertTrue(adapter.is_water(lat, lon), s["id"])
                regions = cs.region_of(lat, lon, nsr.REGIONS)
                self.assertEqual(len(regions), 1, s["id"])
                self.assertIn((side_of[s["nations"][0]], regions[0]), held, s["id"])
            self.assertTrue(s["name"].isascii() and s["firstOrder"]["title"].isascii(), s["id"])
            self.assertTrue(s["firstOrder"]["briefing"].isascii(), s["id"])

    def test_lanes_airways_and_labels_lie_inside_and_lanes_on_water(self):
        t = self.ns["traffic"]
        self.assertEqual(len(t["lanes"]), 12)
        for lane in t["lanes"]:
            pts = lane["points"]
            self.assertTrue(all(nsr.inside(*p) for p in pts), lane["name"])
            for a, b in zip(pts, pts[1:]):
                self.assertTrue(adapter.segment_wet(tuple(a), tuple(b), step_nm=1), f"{lane['name']}: {a}-{b}")
        for way in t["airways"]:
            self.assertTrue(all(nsr.inside(*p) for p in way["points"]), way["name"])
            self.assertTrue(set(way["airliners"]) <= set(t["airliners"]), way["name"])
        self.assertEqual(set(t["airliners"]), {a for w in t["airways"] for a in w["airliners"]})
        for a in t["airliners"]:
            uid, _, squadron = a.partition("/")
            self.assertIn(squadron, adapter.bp.squadrons(uid), a)
        for label in self.ns["labels"]:
            self.assertTrue(nsr.inside(label["lat"], label["lon"]) and label["text"].isascii(), label["text"])

    def test_the_added_forces_are_buyable_kit_and_start_on_water(self):
        types = {"Surface": ("Vessel", "Submarine"), "Air": ("Aircraft", "Helicopter", "VTOL")}
        for f in nsr.EXTRA_FORCES:
            units = [u.split()[0] for u in f["units"]]
            for uid in units:
                self.assertIn(uid, self.ns["values"], f["name"])
                self.assertIsNotNone(adapter.bp.unit_file(uid)[1], uid)
                self.assertIn(adapter.bp.unit_type(uid), types[f["type"]], uid)
            if f.get("cargo"):
                self.assertTrue(any(u in self.ns["replenishment"] for u in units), f["name"])
            if "at" in f:
                self.assertTrue(adapter.is_water(*f["at"]), f["name"])
        for p in nsr.EXTRA_PATROLS:
            pts = p["points"]
            for a, b in zip(pts, pts[1:] + pts[:1]):
                self.assertTrue(adapter.segment_wet(tuple(a), tuple(b), step_nm=2), p["force"])

    def test_the_freeze_the_texts_describe_is_the_ice_models(self):
        """Clear on 1 October; the Vilkitsky Strait and the Laptev Sea close first
        (around 20 October), the East Siberian Sea and Pevek by 1 November, the
        Kara Sea in November; the Kara Gate and the Bering Strait stay open into
        December."""
        vilkitsky, laptev, ess, pevek = (77.86, 104.21), (76.5, 123.86), (72.8, 153.9), (69.74, 170.3)
        kara, kara_gate, bering = (73.7, 76.1), (70.42, 57.85), (66.0, 190.4)
        for lane in self.ns["traffic"]["lanes"]:
            for lat, lon in lane["points"]:
                self.assertLess(ice(lat, lon, "2028-10-01"), 15, lane["name"])
        for p in (vilkitsky, laptev):
            self.assertLess(ice(*p, "2028-10-15"), 15)
            self.assertGreaterEqual(ice(*p, "2028-10-25"), 60)
        for p in (ess, pevek):
            self.assertLess(ice(*p, "2028-10-20"), 15)
            self.assertGreaterEqual(ice(*p, "2028-11-01"), 60)
        self.assertLess(ice(*kara, "2028-10-25"), 15)
        self.assertGreaterEqual(ice(*kara, "2028-11-30"), 60)
        for p in (kara_gate, bering):
            self.assertLess(ice(*p, "2028-12-01"), 15)
        text = " ".join(self.ns["story"]["opening"]["blue"]["situation"] + [self.ns["description"]])
        for phrase in ("middle of October", "20 October", "Vilkitsky Strait"):
            self.assertIn(phrase, text)

    def test_the_world_weather_sidecar_is_gcos_under_its_own_id(self):
        import world_climate
        rel = nsr.FOLDER + "/" + world_climate.FILE_NAME
        shipped = (PACK / rel).read_text(encoding="utf-8")
        self.assertEqual(shipped, world_climate.render(nsr.climate()))
        self.assertEqual((DIST / rel).read_bytes(), (PACK / rel).read_bytes())
        doc, world = json.loads(shipped), world_climate.document()
        self.assertEqual(doc["id"], "sest-world-northern-sea-route")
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
