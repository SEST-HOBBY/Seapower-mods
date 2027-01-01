"""Global Command Operations reaches 89N and its sea regions tile the new band.

The owner opened GCO's north bound from 81N to 89N on 29 Nov 2026. Dynamic
Campaign Mod 1.0.4 makes every sea region a sector of one fleet per side, so
water that no region covers has no fleet, and water two regions cover is
refused. These tests read the shipped files (the campaign, SEST's operations
file and sea_regions_world.json), not the generator's tables, and then check
that the generator's tables say the same.
"""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
PACKS = {
    "pack": HERE / "SEST_World_Campaign/dynamic_campaigns",
    "dist": ROOT / "integration/dist/SEST_Integration/dynamic_campaigns",
}
CAMPAIGN = "sest-world-regions-2028"
OLD_NORTH, NORTH, SOUTH, WEST, EAST = 81.0, 89.0, -79.0, -100.0, 258.0
ARCTIC = ["canadian_arctic", "greenland_sea", "norwegian_barents", "siberian_arctic", "bering"]

sys.path.insert(0, str(HERE))
import command_structure  # noqa: E402


def inside(polygon, lat, lon):
    """Even-odd rule on a planar [lat, lon] polygon, as DCM reads regions."""
    hit = False
    for (lat1, lon1), (lat2, lon2) in zip(polygon, polygon[1:] + polygon[:1]):
        if (lon1 > lon) != (lon2 > lon) and lat < lat1 + (lon - lon1) * (lat2 - lat1) / (lon2 - lon1):
            hit = not hit
    return hit


class GcoArcticBound(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.files = {}
        for name, folder in PACKS.items():
            cls.files[name] = (
                json.loads((folder / CAMPAIGN / "campaign.json").read_text(encoding="utf-8")),
                json.loads((folder / CAMPAIGN / "sest_operations.json").read_text(encoding="utf-8")),
                json.loads((folder / "sea_regions_world.json").read_text(encoding="utf-8")),
            )

    def test_the_shipped_gco_runs_from_79s_to_89n(self):
        want = {"latMin": SOUTH, "latMax": NORTH, "lonMin": WEST, "lonMax": EAST}
        for name, (campaign, operations, _regions) in self.files.items():
            with self.subTest(copy=name):
                self.assertEqual(campaign["id"], "sest.world_sandbox_2028.regional")
                self.assertEqual(campaign["bounds"], want)
                self.assertEqual(operations["bounds"], want)
        self.assertEqual(
            (command_structure.LAT_MIN, command_structure.LAT_MAX, command_structure.LON_MIN, command_structure.LON_MAX),
            (SOUTH, NORTH, WEST, EAST))

    def test_every_point_from_81n_to_89n_is_in_exactly_one_sea_region(self):
        # Cell centres of a 0.25 x 0.5 degree grid over the whole new band,
        # tested against the polygons in the shipped file.
        lats = [OLD_NORTH + 0.125 + 0.25 * i for i in range(int((NORTH - OLD_NORTH) / 0.25))]
        lons = [WEST + 0.25 + 0.5 * i for i in range(int((EAST - WEST) / 0.5))]
        self.assertEqual((lats[0], lats[-1], lons[0], lons[-1]), (81.125, 88.875, -99.75, 257.75))
        for name, (_campaign, _operations, regions) in self.files.items():
            areas = [(r["id"], a) for r in regions["regions"] for a in r["areas"]
                     if max(p[0] for p in a) > OLD_NORTH]
            seen = set()
            for lat in lats:
                for lon in lons:
                    owners = [rid for rid, a in areas if inside(a, lat, lon)]
                    if len(owners) != 1:
                        self.fail(f"{name}: {lat}N {lon}E is in {len(owners)} sea regions {owners}")
                    seen.add(owners[0])
            self.assertEqual(seen, set(ARCTIC), name)

    def test_the_band_is_tiled_edge_to_edge_with_no_gap_or_overlap(self):
        # The exact proof the grid cannot give: the rectangles that enter the
        # band all start at or below 81N, all end at 89N, and their
        # longitudes run from the west edge to the east edge end to end.
        band = sorted((w, e, s, n, rid) for rid, (_name, rects) in command_structure.REGIONS.items()
                      for s, n, w, e in rects if n > OLD_NORTH)
        self.assertTrue(all(s <= OLD_NORTH and n == NORTH for _w, _e, s, n, _rid in band), band)
        self.assertEqual(band[0][0], WEST)
        self.assertEqual(band[-1][1], EAST)
        for left, right in zip(band, band[1:]):
            self.assertEqual(left[1], right[0], (left, right))
        self.assertEqual({rid for *_x, rid in band}, set(ARCTIC))
        for lat, lon in [(81.0, -100.0), (85.0, -35.0), (88.999, 257.999), (81.0, 170.0), (87.0, 200.0)]:
            self.assertEqual(len(command_structure.region_of(lat, lon)), 1, (lat, lon))

    def test_no_region_reaches_past_the_bounds_and_the_names_are_plain(self):
        for name, (_campaign, _operations, regions) in self.files.items():
            for region in regions["regions"]:
                for area in region["areas"]:
                    for lat, lon in area:
                        self.assertTrue(SOUTH <= lat <= NORTH and WEST <= lon <= EAST, (name, region["id"], lat, lon))
            names = {r["id"]: r["name"] for r in regions["regions"]}
            self.assertEqual(len(names), 40)
            self.assertEqual({rid: names[rid] for rid in ARCTIC}, {
                "canadian_arctic": "Canadian Arctic and Baffin Bay",
                "greenland_sea": "Greenland Sea and GIUK Gap",
                "norwegian_barents": "Norwegian, Barents and White Seas",
                "siberian_arctic": "Kara, Laptev and East Siberian Seas",
                "bering": "Bering, Chukchi and Beaufort Seas",
            })

    def test_fleets_and_career_starts_are_the_ones_gco_had(self):
        # 15 starts until 16 Dec 2026, when the owner asked for more: 52 at sea
        # and 7 at air bases; Singapore, Greece and Turkey have theirs since 26 Dec 2026,
        # Germany its air base (Nordholz) since 27 Dec 2026, eight naval bases since 1 Jan 2027. The first 15 keep their ids (saves name them).
        first = {"gco_us_luzon_strait", "gco_us_kola", "gco_us_hormuz", "gco_uk_giuk", "gco_fr_crete",
                 "gco_jp_tsushima", "gco_au_lombok", "gco_in_arabian", "gco_ru_bear_gap", "gco_ru_north_channel",
                 "gco_ru_vladivostok", "gco_cn_scarborough", "gco_cn_taiwan", "gco_cn_miyako", "gco_ir_hormuz"}
        for name, (campaign, _operations, regions) in self.files.items():
            with self.subTest(copy=name):
                self.assertEqual(len(campaign["fleets"]), 18)
                starts = campaign["careerStarts"]["starts"]
                self.assertEqual(len(starts), 71)
                self.assertEqual(sum(1 for s in starts if s["kind"] == "air"), 8)
                self.assertEqual(sum(1 for s in starts if "_navbase_" in s["id"]), 8)
                self.assertLessEqual(first, {s["id"] for s in starts})
                ids = {r["id"] for r in regions["regions"]}
                for side in ("blue", "red"):
                    held = [r for f in campaign["fleets"] if f["side"] == side for r in f["regions"]]
                    self.assertEqual(sorted(held), sorted(ids), side)

    def test_both_copies_of_the_three_files_are_the_same(self):
        for rel in (f"{CAMPAIGN}/campaign.json", f"{CAMPAIGN}/sest_operations.json", "sea_regions_world.json"):
            self.assertEqual((PACKS["pack"] / rel).read_bytes(), (PACKS["dist"] / rel).read_bytes(), rel)


if __name__ == "__main__":
    unittest.main()
