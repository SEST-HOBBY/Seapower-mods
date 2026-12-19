"""The photos and base charts shipped for Global Command Operations' battle briefings.

integration/world-sandbox/build_battle_briefings.py writes gco_briefing/ into
the world campaign pack, and integration/beta-feature-parity/runtime/
WorldBattleBriefing.cs reads it when Dynamic Campaign Mod writes a battle.
These tests hold the owner's rules on the built files, not on the builder's
intentions: every photograph a battle can show is one build_pack would put on
a hand-built briefing (a printable creator and a licence, shown in the
caption), and every position in the campaign box has a chart to be drawn on.
"""
import hashlib
import json
import math
import re
import struct
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration" / "world-sandbox"))
sys.path.insert(0, str(ROOT / "integration" / "campaign"))
import build_battle_briefings as bb  # noqa: E402

PACK = ROOT / "integration" / "world-sandbox" / "SEST_World_Campaign" / "gco_briefing"
DIST = ROOT / "integration" / "dist" / "SEST_Integration"
HOOK = ROOT / "integration" / "beta-feature-parity" / "runtime" / "WorldBattleBriefing.cs"
MOD = ROOT / "integration" / "beta-feature-parity" / "runtime" / "RuntimeFixesMod.cs"


def load(folder=PACK):
    return json.loads((folder / "manifest.json").read_text(encoding="utf-8"))


class Built(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not (PACK / "manifest.json").is_file():
            raise unittest.SkipTest("gco_briefing is not built in this checkout")
        cls.m = load()
        cls.campaign = json.loads(bb.CAMPAIGN.read_text(encoding="utf-8"))
        cls.banners = (PACK / "banners.bin").read_bytes()
        cls.charts = (PACK / "charts.bin").read_bytes()

    def blob(self, data, entry):
        b = data[entry["at"]:entry["at"] + entry["size"]]
        self.assertEqual(len(b), entry["size"])
        self.assertEqual(hashlib.sha256(b).hexdigest(), entry["sha256"])
        return b


class Photos(Built):
    def setUp(self):
        import build_pack as bp
        self.bp = bp
        self.assets = bp.gallery_assets()
        if not self.assets:
            self.skipTest("no gallery source in this checkout")

    def test_every_banner_is_a_credited_real_photo(self):
        """briefing_photo_ok, photo_credit and the caption format of the
        mission cards (BriefingPhotoCredits.CREDIT), for all of them."""
        credit = re.compile(r"\. Photo: (?P<who>.+?) · (?P<lic>[^·]+?) · cropped$")
        banned = ("supplied by the SEST author", "Credit to be added", "Not recorded", "see PHOTO_CREDITS",
                  "Photo: See source", "Photo: (see source", "Photo: Unknown author ·", "Photo: Unknown author Unknown")
        self.assertGreater(len(self.m["banners"]), 300)
        for asset_id, b in self.m["banners"].items():
            asset = self.assets[asset_id]                       # a gallery photograph, by id
            self.assertTrue(self.bp.briefing_photo_ok(asset), asset_id)
            self.assertIn(asset.get("category"), bb.BANNER_CATEGORIES, asset_id)
            self.assertNotIn(asset_id, self.bp.BANNER_SKIP)
            self.assertNotEqual((asset.get("quality_review") or {}).get("priority"), "P1", asset_id)
            self.assertTrue((ROOT / "integration/gallery/source" / asset["file"]).is_file(), asset_id)
            self.assertTrue(b["creator"].strip() and b["licence"].strip(), asset_id)
            self.assertEqual(b["creator"], self.bp.credit_name(asset))
            self.assertEqual(b["licence"], asset["license"].strip())
            self.assertEqual(b["credit"], asset["label"] + ". " + self.bp.photo_credit(asset).replace(" · resized", " · cropped"))
            found = credit.search(b["credit"])
            self.assertTrue(found, b["credit"])
            self.assertEqual(found["lic"], b["licence"])
            self.assertTrue(found["who"] == b["creator"] or found["who"].endswith("..."), b["credit"])
            for phrase in banned:
                self.assertNotIn(phrase, b["credit"])
            # the runtime's own name rule, and printable in the game's font
            self.assertRegex(asset_id, r"^[A-Za-z0-9_+\-]{1,60}$")
            self.assertTrue(all(ord(c) < 0x250 or 0x2010 <= ord(c) <= 0x2027 for c in b["credit"]), b["credit"])

    def test_every_banner_is_the_cropped_jpeg(self):
        for asset_id, b in self.m["banners"].items():
            jpg = self.blob(self.banners, b)
            self.assertEqual(jpg[:2], b"\xff\xd8", asset_id)
            sof = jpg.index(b"\xff\xc0")                         # baseline, not progressive
            height, width = struct.unpack(">HH", jpg[sof + 5:sof + 9])
            self.assertEqual((width, height), tuple(self.bp.BANNER_SIZE), asset_id)
        self.assertEqual(sum(b["size"] for b in self.m["banners"].values()), len(self.banners))

    def test_units_and_pools_name_listed_banners_through_build_packs_lookup(self):
        units, assets, pools = bb.select_banners(self.campaign)
        self.assertEqual(self.m["units"], {u: hit[0] for u, hit in units.items()})
        self.assertEqual(set(self.m["banners"]), set(assets))
        self.assertEqual(self.m["nationPools"], pools)
        known = {u.lower() for u in bb.unit_ids(self.campaign)}
        cat, prof = self.bp.gallery_catalogue(True), self.bp.profile_pictures(True)
        late = self.bp.gallery_catalogue(True, frozenset({self.bp.REC_EXACT}))
        for unit, asset_id in self.m["units"].items():
            self.assertIn(unit, known)
            hit = cat.get(unit) or prof.get(unit) or late.get(unit)       # recognition()'s order
            self.assertEqual(hit[1]["asset_id"], asset_id, unit)
        nation_of = {c["unit"].lower(): c["nation"] for c in self.campaign["catalogue"]}
        for nation, pool in self.m["nationPools"].items():
            self.assertTrue(pool)
            for asset_id in pool:
                users = {nation_of[u] for u, a in self.m["units"].items() if a == asset_id and u in nation_of}
                self.assertEqual(users, {nation}, f"{asset_id} is in {nation}'s pool but mapped to {users}")
        # the photos a start of the campaign is most likely to show
        for unit in ("ran_ddg_hobart", "usn_cvn_nimitz_2025"):
            self.assertIn(unit, self.m["units"])

    def test_no_unit_is_given_a_photo_of_another_kind_of_thing(self):
        """The gallery mapped the Typhoon-class SSBN to the Eurofighter Typhoon
        (same name, another thing). A unit the gallery files under Submarines
        takes a Submarines photo or none, and a unit the campaign sells as an
        aircraft never shows a hull, nor a hull an aircraft."""
        catalogue = json.loads(re.match(r"window\.CATALOGUE=(.*);\s*$", (
            ROOT / "integration/gallery/source/catalogue.js").read_text(encoding="utf-8"), re.S).group(1))
        filed = {}
        for e in catalogue["entries"]:
            filed.setdefault(e["unit_id"].lower(), set()).add(e["category"])
        flies = {c["unit"].lower(): bool(c.get("aircraft")) for c in self.campaign["catalogue"]}
        for unit, asset_id in self.m["units"].items():
            category = self.assets[asset_id]["category"]
            if unit in filed:
                self.assertIn(category, filed[unit], f"{unit} -> {asset_id}")
            if unit in flies:
                self.assertEqual(flies[unit], self.m["banners"][asset_id]["kind"] == "aircraft", f"{unit} -> {asset_id}")
        # Since 19 Dec 2026 the gallery holds a real Typhoon-class submarine
        # photo: the SSBNs may show it, never the Eurofighter.
        for unit in ("wp_ssbn_typhoon", "wp_ssbn_redoctober"):
            if unit in self.m["units"]:
                self.assertNotEqual(self.m["units"][unit], "typhoon", unit)
                self.assertEqual(self.assets[self.m["units"][unit]]["category"], "Submarines", unit)
        self.assertEqual(self.m["units"]["raf_ef2000_fgr4"], "typhoon")

    def test_credits_file_and_gallery_cover_every_banner(self):
        text = (PACK / "GCO-BRIEFING-CREDITS.txt").read_text(encoding="utf-8")
        gallery = (ROOT / "integration/gallery/source/PHOTO_CREDITS.txt").read_text(encoding="utf-8")
        for asset_id, b in self.m["banners"].items():
            block = re.search(r"^" + re.escape(asset_id) + r" - .*\nCreator: (.+)\nLicence: (.+)\nSource: (\S+)", text, re.M)
            self.assertTrue(block, asset_id)
            self.assertTrue(block[1].startswith(b["creator"]), asset_id)
            self.assertTrue(block[2].startswith(b["licence"]), asset_id)
            self.assertTrue(block[3].startswith("http"), asset_id)
            self.assertRegex(gallery, r"(?m)^" + re.escape(asset_id) + " — ")
        self.assertIn("Natural Earth", text)


class Charts(Built):
    def test_tiles_are_the_builders_and_every_chart_is_a_png_of_the_stated_size(self):
        tiles = bb.all_tiles(self.campaign)
        self.assertEqual([t["id"] for t in tiles], [t["id"] for t in self.m["charts"]["tiles"]])
        self.assertEqual(len({t["id"] for t in tiles}), len(tiles))
        self.assertEqual(self.m["charts"]["pixel"], [bb.PW, bb.PH])
        self.assertEqual(self.m["charts"]["canvas"], [bb.W, bb.H])
        for t in self.m["charts"]["tiles"] + [self.m["charts"]["locator"]]:
            png = self.blob(self.charts, t)
            self.assertEqual(png[:8], b"\x89PNG\r\n\x1a\n")
            size = list(struct.unpack(">II", png[16:24]))
            self.assertEqual(size, self.m["charts"]["locator"]["pixel"] if "pixel" in t else [bb.PW, bb.PH])
            self.assertEqual((size[0] % 4, size[1] % 4), (0, 0))     # the game logs pictures that are not
        total = sum(t["size"] for t in self.m["charts"]["tiles"]) + self.m["charts"]["locator"]["size"]
        self.assertEqual(total, len(self.charts))

    def test_every_position_in_the_campaign_box_has_a_chart_with_room_around_it(self):
        """A 2 x 1 degree grid over the whole box, its edges included: 89N,
        79S, and both sides of the 100W / 258E seam. (The builder's design
        was checked once on a 1 x 0.5 degree grid, 120,983 positions.)"""
        lat_min, lat_max, lon_min, lon_max = bb.campaign_bounds(self.campaign)
        self.assertEqual((lat_min, lat_max, lon_min, lon_max), (-79.0, 89.0, -100.0, 258.0))
        tiles = self.m["charts"]["tiles"]
        worst, n = (99.0, None), 0
        lat = lat_min
        while lat <= lat_max:
            lon = lon_min
            while lon <= lon_max:
                hit = bb.best_tile(tiles, lat, lon)
                self.assertIsNotNone(hit, (lat, lon))
                if hit[1] < worst[0]:
                    worst = (hit[1], (lat, lon, hit[0]["id"]))
                n += 1
                lon += 2.0
            lat += 1.0
        self.assertGreater(n, 30000)
        # 180 nm clear on every side: a battle 100 nm across is whole on its chart
        self.assertGreaterEqual(worst[0], 2.99, worst)
        for lat, lon in ((89.0, 0.0), (89.0, 257.9), (-79.0, -100.0), (0.0, 258.0), (0.0, -100.0), (30.0, 180.0), (30.0, -180.0)):
            tile, margin = bb.best_tile(tiles, lat, lon)
            self.assertGreaterEqual(margin, 2.99, (lat, lon, tile["id"]))
        # the seam is one meridian: both spellings of it land on the same pixel of the same chart
        a, b = bb.best_tile(tiles, 12.0, -100.0), bb.best_tile(tiles, 12.0, 260.0)
        self.assertEqual(a[0]["id"], b[0]["id"])
        for p, q in zip(bb.to_pixel(a[0], 12.0, -100.0), bb.to_pixel(a[0], 12.0, 260.0)):
            self.assertAlmostEqual(p, q, places=6)

    def test_position_to_pixel_and_back(self):
        for t in self.m["charts"]["tiles"]:
            for x, y in ((0, 0), (bb.PW, bb.PH), (bb.PW / 2, bb.PH / 2), (333.0, 1200.5), (2000.25, 17.0)):
                lat, lon = bb.from_pixel(t, x, y)
                self.assertTrue(-90.0 <= lat <= 90.0, (t["id"], lat))
                px, py = bb.to_pixel(t, lat, lon)
                self.assertAlmostEqual(px, x, places=3, msg=t["id"])
                self.assertAlmostEqual(py, y, places=3, msg=t["id"])
            # north is up at the chart's middle, and the scale is the stated one there
            lat, lon = bb.from_pixel(t, bb.PW / 2, bb.PH / 2)
            _, y_north = bb.to_pixel(t, lat + 1.0, lon)
            x_east, _ = bb.to_pixel(t, lat, lon + 1.0)
            per_degree = bb.PH / self.m["charts"]["degreesHigh"]
            self.assertAlmostEqual(bb.PH / 2 - y_north, per_degree, delta=0.01, msg=t["id"])
            # east-west: true on the straight charts at their middle; a pole-centred
            # chart is up to 7.5 % wide at 53 degrees (colatitude / sin colatitude)
            k = math.cos(math.radians(lat))
            self.assertAlmostEqual((x_east - bb.PW / 2) / per_degree, k, delta=0.08 * k + 0.002, msg=t["id"])

    def test_known_places_fall_where_the_coastline_puts_them(self):
        """Not only self-consistent: a town's pixel is land-coloured on its chart."""
        try:
            from PIL import Image
        except ImportError:
            self.skipTest("Pillow is not installed")
        import io
        for name, lat, lon in (("Alice Springs", -23.70, 133.88), ("Madrid", 40.42, -3.70), ("Yakutsk", 62.03, 129.73),
                               ("Denver", 39.74, -104.99 + 360.0), ("Vostok", -78.46, 106.84)):
            tile, _ = bb.best_tile(self.m["charts"]["tiles"], lat, lon)
            img = Image.open(io.BytesIO(self.blob(self.charts, tile))).convert("RGB")
            x, y = bb.to_pixel(tile, lat, lon)
            land = sum(1 for dx in range(-30, 31, 10) for dy in range(-30, 31, 10)
                       if sum(abs(a - b) for a, b in zip(img.getpixel((int(x) + dx, int(y) + dy)), (93, 107, 88))) < 40)
            self.assertGreaterEqual(land, 30, f"{name} on {tile['id']}: {land}/49 land pixels")
            tile, _ = bb.best_tile(self.m["charts"]["tiles"], 0.0, -30.0)   # mid-Atlantic
        img = Image.open(io.BytesIO(self.blob(self.charts, tile))).convert("RGB")
        self.assertEqual(img.getpixel(tuple(int(v) for v in bb.to_pixel(tile, 0.0, -30.0)))[2] > 50, True)


    def test_the_180th_meridian_is_not_drawn_as_a_coast(self):
        """Natural Earth cuts Chukotka in two along 180 degrees. Outlined
        whole, each half drew the cut as a straight coastline through the
        land on every chart of the Bering Strait."""
        try:
            from PIL import Image
        except ImportError:
            self.skipTest("Pillow is not installed")
        import io
        tile, _ = bb.best_tile(self.m["charts"]["tiles"], 67.0, 180.0)
        img = Image.open(io.BytesIO(self.blob(self.charts, tile))).convert("RGB")
        coast, land, lat = 0, 0, 66.0
        while lat <= 68.0:                                   # land from 65.1N to 69.0N on that meridian
            x, y = bb.to_pixel(tile, lat, 180.0)
            for dx in (-4, -3, -2, 2, 3, 4):                 # beside the graticule line drawn on 180
                r, g, b = img.getpixel((int(round(x)) + dx, int(round(y))))
                coast += abs(r - 169) + abs(g - 181) + abs(b - 154) < 40
                land += abs(r - 93) + abs(g - 107) + abs(b - 88) < 40
            lat += 0.05
        self.assertEqual(coast, 0)
        self.assertGreater(land, 200)


class Shipping(Built):
    def test_rebuilding_changes_nothing(self):
        """The committed output is what the builder writes now (it re-renders
        only what its inputs changed, so this is quick on a built tree)."""
        try:
            import PIL  # noqa: F401
            import briefing_maps
            briefing_maps.layers(fetch=False)
        except Exception as exc:
            self.skipTest(f"cannot render here: {exc}")
        before = {f.name: hashlib.sha256(f.read_bytes()).hexdigest() for f in sorted(PACK.iterdir())}
        banners, charts = bb.banner_inputs(bb.select_banners(self.campaign)[1]), bb.chart_inputs(bb.all_tiles(self.campaign))
        self.assertEqual(self.m["inputs"], {"banners": banners, "charts": charts},
                         "gco_briefing is stale: run integration/world-sandbox/build_battle_briefings.py")
        self.assertEqual(sorted(before), ["GCO-BRIEFING-CREDITS.txt", "banners.bin", "charts.bin", "manifest.json"])

    def test_the_consolidated_pack_carries_the_same_folder_outside_assets(self):
        if not (DIST / "gco_briefing").is_dir():
            self.skipTest("dist is not built in this checkout")
        for f in sorted(PACK.iterdir()):
            self.assertEqual((DIST / "gco_briefing" / f.name).read_bytes(), f.read_bytes(), f.name)
        credits = (DIST / "CREDITS.txt").read_text(encoding="utf-8")
        self.assertNotIn("gco_briefing/", credits.split("RAAF F-35A")[1].split("\n\n")[0] if "RAAF F-35A" in credits else "")
        self.assertIn("gco_briefing/GCO-BRIEFING-CREDITS.txt", credits)

    def test_runtime_reads_this_manifest(self):
        hook, mod = HOOK.read_text(encoding="utf-8"), MOD.read_text(encoding="utf-8")
        self.assertIn('Path.Combine(packRoot, "gco_briefing", "manifest.json")', hook)
        self.assertIn(f'if (D(root, "format") != {bb.FORMAT})', hook)
        # The campaigns it styles are GcoCampaigns.cs's (test_gco_campaigns.py); the manifest is GCO's own.
        self.assertIn("if (!GcoCampaigns.Is(id))", hook)
        self.assertIn("if (m.Campaign != GcoCampaigns.World)", hook)
        self.assertEqual(self.m["campaign"], "sest.world_sandbox_2028.regional")
        self.assertIn('World = "sest.world_sandbox_2028.regional"', (HOOK.parent / "GcoCampaigns.cs").read_text(encoding="utf-8"))
        self.assertIn('WorldBattleBriefing.Start(assembly, Policy.TextOption(lines, "WorldBattleBriefing", "1") == "1", fullName', mod)
        for key in ("bannerFile", "bannerPixel", "banners", "units", "nationPools", "charts", "locator", "tiles", "degreesHigh", "canvas", "pixel"):
            self.assertIn(f'"{key}"', hook)


if __name__ == "__main__":
    unittest.main()
