"""MNO's lists of places for the mission editor's map (integration/editor-places).

The lists are generated: from the GCO campaigns as the newest release record
publishes them, and from places.json. These tests hold them to that source,
to the form the editor's city loader reads, and to the rule MNO Runtime uses
to tell a list of places from the game's other lists (EditorDefaultsRules,
whose own test runs in the review suite on the same game files).
"""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration/editor-places"))
import build_places  # noqa: E402

# The game's lists of places in 0.9.3-261216 (EditorDefaultsTests.GamePlaceLists).
GAME_LISTS = ["asia_ports", "britishisles_cities", "cities", "middleeast_cities", "oceania_cities", "soviet_cities_west",
              "soviet_ports_east", "us_cities_atlantic", "us_cities_gulf", "us_cities_pacific"]


class Lists(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.lists = build_places.gather()
        cls.files = build_places.build()

    def test_the_committed_lists_are_a_fresh_build(self):
        for name, body in self.files.items():
            with self.subTest(list=name):
                self.assertEqual((build_places.OUT / name).read_bytes(), body.encode("ascii"),
                                 "Run: python3 integration/editor-places/build_places.py")
        self.assertEqual(sorted(p.name for p in build_places.OUT.glob("*")), sorted(self.files))

    def test_the_bases_are_the_published_campaigns(self):
        newest = max(v for f in build_places.RELEASES.iterdir() for v in [build_places.version(f)] if v)
        seen = {}
        for campaign in build_places.CAMPAIGNS:
            raw, release = build_places.published(campaign)
            self.assertEqual(tuple(int(x) for x in release.split(".")), newest, "the newest release record")
            for base in json.loads(raw)["bases"]:
                seen[base["name"].strip()] = base
        shipped = {p[0]: p for key in ("naval-bases", "air-bases") for p in self.lists[key][1]}
        self.assertEqual(set(shipped), set(seen))
        for name, (_, lat, lon, nation, marker) in shipped.items():
            base = seen[name]
            self.assertEqual(marker, "Airport" if base["kind"] == "AirBase" else "Port", name)
            self.assertAlmostEqual(lat, base["lat"], places=3, msg=name)
            self.assertAlmostEqual((lon - base["lon"] + 180) % 360 - 180, 0, places=3, msg=name)
            self.assertTrue(-180 <= lon <= 180, name)
        self.assertEqual({n for n, *_ in self.lists["air-bases"][1]}, {n for n, b in seen.items() if b["kind"] == "AirBase"})

    def test_a_city_the_game_already_shows_is_left_out(self):
        game = [(n.lower(), lat, lon) for rows in build_places.game_places().values() for n, lat, lon in rows]
        for name, lat, lon, _, _ in self.lists["cities"][1]:
            self.assertNotIn(name.lower(), {n for n, _, _ in game})
            self.assertFalse(any(build_places.km(lat, lon, a, o) < build_places.SAME_PLACE_KM for _, a, o in game), name)
        world = json.loads(build_places.published(build_places.CAMPAIGNS[0])[0])
        kept = {n for n, *_ in self.lists["cities"][1]}
        dropped = {c["name"] for c in world["keyCities"]} - kept
        self.assertIn("Sydney", dropped)            # oceania_cities
        self.assertIn("Tokyo", dropped)             # asia_ports
        self.assertTrue(kept, "some key cities are on no game list")

    def test_every_list_is_one_the_editor_reads(self):
        names = {}
        for name, body in self.files.items():
            lines = body.split("\n")
            self.assertTrue(build_places.is_place_list(lines), name)
            self.assertTrue(body.isascii() and "\r" not in body and "\t" not in body, name)
            for place, keys in build_places.sections(lines):
                lat, lon = (float(x) for x in keys["location"].split(","))
                self.assertTrue(-90 <= lat <= 90 and -180 <= lon <= 180, place)
                self.assertTrue(keys["nation"], place)
                self.assertIn(keys.get("showas", "City"), ("City", "Port", "Airport"), place)
                self.assertNotIn(place.lower(), names, f"{place} is in {name} and {names.get(place.lower())}")
                names[place.lower()] = name
        self.assertNotIn("game.ini", self.files, "'game' is the setting's name for the game's own lists")

    def test_the_built_pack_ships_these_lists(self):
        # The campaign pack's builder copies them beside the Runtime
        # (write_runtime_fixes), and the consolidated pack takes them from there.
        for pack in ("integration/campaign/SEST_Campaign", "integration/dist/SEST_Integration"):
            folder = ROOT / pack / "plugins" / "editor-places"
            if not (ROOT / pack).is_dir():
                self.skipTest(f"{pack} not built")
            shipped = {f.name: f.read_bytes() for f in folder.glob("*")}
            self.assertEqual(shipped, {name: body.encode("utf-8") for name, body in self.files.items()}, pack)

    def test_points_have_a_source(self):
        data = json.loads((build_places.HERE / "places.json").read_text(encoding="utf-8"))
        self.assertEqual(data["format"], build_places.FORMAT)
        self.assertGreaterEqual(len(data["points"]), 60)
        for point in data["points"]:
            self.assertTrue(point["source"].startswith(("Wikipedia: ", "Natural Earth: ")), point["name"])
        for must in ("Strait of Hormuz", "Bab-el-Mandeb Strait", "Suez Canal", "Strait of Malacca", "Taiwan Strait", "Luzon Strait",
                     "Strait of Gibraltar", "Bosporus", "Panama Canal", "Bering Strait", "Denmark Strait", "Cape of Good Hope"):
            self.assertIn(must, {p["name"] for p in data["points"]})


class Rule(unittest.TestCase):
    def test_the_games_lists_of_places(self):
        self.assertEqual(sorted(build_places.game_places()), GAME_LISTS)

    def test_what_is_not_a_list_of_places(self):
        ok = ["[Sydney]", "Location=-33.87, 151.2", "Nation=Australia", "", "[Darwin] // north", "location = -12.46, 130.84", "nation=Australia", "ShowAs=Port,Airport"]
        self.assertTrue(build_places.is_place_list(ok))
        self.assertTrue(build_places.is_place_list(["[-----Europe-----]"] + ok))
        self.assertTrue(build_places.is_place_list(ok + ["#Type=Port", "; LandUnit=x", "// Role=Civil"]))
        for bad in (["[sp_1]", "Location=1,2"],                                     # a route point: no Nation
                    ["[Port Norfolk]", "Location=36.9,-76.3", "Nation=US", "Type=Port"],   # a port definition
                    ["[Sydney]", "Nation=Australia"],                             # no Location
                    ["Location=1,2", "Nation=US"], [], ["[Only a heading]"], ["[Broken", "Location=1,2", "Nation=US"]):
            self.assertFalse(build_places.is_place_list(bad), bad)

    def test_longitudes_past_180(self):
        self.assertAlmostEqual(build_places.east(242.785), -117.215)
        self.assertAlmostEqual(build_places.east(-117.215), -117.215)
        self.assertAlmostEqual(build_places.east(180.0), -180.0)
        self.assertAlmostEqual(build_places.east(179.5), 179.5)


if __name__ == "__main__":
    unittest.main()
