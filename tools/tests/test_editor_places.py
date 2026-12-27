"""MNO's lists of places for the mission editor's map (integration/editor-places).

The lists are generated: from the GCO campaigns as the pack ships them (the two
regional ones, which it no longer does, as last published), from places.json,
and from world.json (Natural Earth). These tests hold them to that source,
to the form the editor's city loader reads, and to the rule MNO Runtime uses
to tell a list of places from the game's other lists (EditorDefaultsRules,
whose own test runs in the review suite on the same game files). The names of
the seas on MNO's map layer (seas.json, build_seas.py) are checked here too.
"""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration/editor-places"))
import build_places  # noqa: E402
import build_seas  # noqa: E402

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

    def test_the_bases_are_the_campaigns_of_the_pack(self):
        self.assertTrue((build_places.BUILT / build_places.CAMPAIGNS[0]).is_file(), "GCO is read as built here, not as last published")
        seen = {}
        for campaign in build_places.CAMPAIGNS:
            for base in json.loads(build_places.campaign_file(campaign))["bases"]:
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
        world = json.loads(build_places.campaign_file(build_places.CAMPAIGNS[0]))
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
                     "Strait of Gibraltar", "Bosporus", "Panama Canal", "Kiel Canal", "Corinth Canal", "Kanmon Strait", "Bering Strait", "Denmark Strait", "Cape of Good Hope"):
            self.assertIn(must, {p["name"] for p in data["points"]})


class Seas(unittest.TestCase):
    def test_the_layers_names_are_a_fresh_build(self):
        self.assertEqual(build_seas.OUTPUT.read_text(encoding="utf-8"), build_seas.render(), "Run: python3 integration/editor-places/build_seas.py")

    def test_every_sea_is_named_once_and_no_point_is_a_sea(self):
        seas = json.loads(build_seas.DATA.read_text(encoding="utf-8"))["seas"]
        names = [s["name"] for s in seas]
        self.assertEqual(len(names), len(set(names)))
        self.assertGreater(len(names), 80)
        points = json.loads((build_places.HERE / "places.json").read_text(encoding="utf-8"))["points"]
        self.assertFalse(set(names) & {p["name"] for p in points})
        for sea in seas:
            self.assertTrue(-90 <= sea["lat"] <= 90 and -180 <= sea["lon"] <= 180 and 0 <= sea["rank"] <= 4, sea)

    def test_a_sea_that_gco_names_lies_where_gco_has_it(self):
        labels = {s["text"]: s for s in json.loads(build_seas.CAMPAIGN.read_text(encoding="utf-8"))["labels"]}
        shared = [s for s in json.loads(build_seas.DATA.read_text(encoding="utf-8"))["seas"] if s["name"] in labels]
        self.assertGreater(len(shared), 10)
        for sea in shared:
            self.assertAlmostEqual(sea["lat"], labels[sea["name"]]["lat"], places=3, msg=sea["name"])
            self.assertAlmostEqual((sea["lon"] - labels[sea["name"]]["lon"] + 180) % 360 - 180, 0, places=3, msg=sea["name"])


class World(unittest.TestCase):
    """The three world lists: capitals, large cities, major ports and major
    airports (world.json, picked by select_world.py from Natural Earth and
    major-ports.txt), less what the game's lists and MNO's other lists
    already show."""

    @classmethod
    def setUpClass(cls):
        cls.lists = build_places.gather()
        cls.data = json.loads((build_places.HERE / "world.json").read_text(encoding="utf-8"))
        cls.game = [(n.lower(), lat, lon) for rows in build_places.game_places().values() for n, lat, lon in rows]
        cls.own = [(n.lower(), lat, lon) for key in ("naval-bases", "air-bases", "cities", "points") for n, lat, lon, _, _ in cls.lists[key][1]]
        cls.towns = cls.game + [(n.lower(), lat, lon) for n, lat, lon, _, _ in cls.lists["cities"][1]]
        cls.every = cls.game + [(n.lower(), lat, lon) for _, places in cls.lists.values() for n, lat, lon, _, _ in places]

    def near(self, lat, lon, places, radius):
        return any(build_places.km(lat, lon, a, o) < radius for _, a, o in places)

    def test_the_source_is_public_domain_and_named(self):
        self.assertEqual(self.data["format"], build_places.WORLD_FORMAT)
        self.assertIn("Natural Earth", self.data["source"])
        self.assertIn("public domain", self.data["source"])
        self.assertIn("major-ports.txt", self.data["source"])
        for key in ("cities", "ports", "airports"):
            self.assertGreater(len(self.data[key]), 100, key)
            for row in self.data[key]:
                self.assertTrue(row["name"].isascii() and row["nation"].isascii(), row)
                self.assertFalse(set(row["name"]) & set("[],;=#"), row)
                self.assertTrue(-90 <= row["lat"] <= 90 and -180 <= row["lon"] <= 180, row)

    def test_every_world_place_is_one_that_was_picked(self):
        for key, source, least in (("world-cities", "cities", 300), ("world-ports", "ports", 40), ("world-airports", "airports", 100)):
            picked = {r["name"]: r for r in self.data[source]}
            self.assertGreater(len(self.lists[key][1]), least, key)
            for name, lat, lon, nation, marker in self.lists[key][1]:
                row = picked[name]
                self.assertEqual((lat, lon, nation), (row["lat"], row["lon"], row["nation"]), name)
                if key != "world-cities":
                    self.assertEqual(marker, "Port" if key == "world-ports" else "Airport", name)

    def test_nothing_already_shown_is_shown_twice(self):
        names = [n for n, _, _ in self.every]
        self.assertEqual(sorted(n for n in set(names) if names.count(n) > 1 and any(n == w.lower() for key in ("world-cities", "world-ports", "world-airports")
                                                                                   for w, *_ in self.lists[key][1])), [])
        for name, lat, lon, _, _ in self.lists["world-cities"][1]:
            self.assertFalse(self.near(lat, lon, self.towns, build_places.WORLD_CITY_KM), name)
        for name, lat, lon, _, _ in self.lists["world-ports"][1]:
            # An airport beside a harbour is another place; anything else within reach marks the harbour already.
            others = self.game + [(n.lower(), a, o) for key, (_, places) in self.lists.items() if key != "world-airports" for n, a, o, _, _ in places if n != name]
            self.assertFalse(self.near(lat, lon, others, build_places.SAME_PLACE_KM), name)
        fields = [(n.lower(), lat, lon) for n, lat, lon, _, _ in self.lists["air-bases"][1]]
        for name, lat, lon, _, _ in self.lists["world-airports"][1]:
            self.assertFalse(self.near(lat, lon, fields, build_places.SAME_PLACE_KM), name)

    def test_every_capital_and_large_city_is_on_the_map(self):
        shown = self.towns + [(n.lower(), lat, lon) for n, lat, lon, _, _ in self.lists["world-cities"][1]]
        names = {n for n, _, _ in self.every}
        capitals = [c for c in self.data["cities"] if c["capital"]]
        self.assertGreater(len(capitals), 180)
        for city in self.data["cities"]:
            self.assertTrue(city["name"].lower() in names or self.near(city["lat"], city["lon"], shown, build_places.WORLD_CITY_KM), city["name"])
        world = {n for n, *_ in self.lists["world-cities"][1]}
        for must in ("Mexico City", "Lima", "Nairobi", "Lagos", "Dhaka", "Bogota", "Ottawa", "Montevideo"):
            self.assertIn(must, world)
        for elsewhere in ("Tokyo", "London", "Sydney", "Moscow", "Buenos Aires", "Cape Town"):       # the game's lists or MNO's key cities
            self.assertNotIn(elsewhere, world)

    def test_a_base_beside_a_city_does_not_hide_the_city(self):
        """Busan has an air base 13 km away and Brussels one at its airport:
        the base is on the map, and so is the city."""
        world = {n for n, *_ in self.lists["world-cities"][1]}
        for city in ("Busan", "Brussels", "Qingdao", "Djibouti"):
            self.assertIn(city, world)
            row = next(c for c in self.data["cities"] if c["name"] == city)
            self.assertTrue(self.near(row["lat"], row["lon"], self.own, build_places.WORLD_CITY_KM), city)

    def test_a_city_with_a_port_beside_it_shows_as_a_port(self):
        marked = {n: m for n, _, _, _, m in self.lists["world-cities"][1]}
        self.assertEqual(marked.get("Montevideo"), "Port")
        self.assertEqual(marked.get("Busan"), "Port")
        self.assertIsNone(marked.get("Mexico City"))

    def test_the_ports_are_the_major_ones(self):
        """The ports come from major-ports.txt, not from Natural Earth's
        ranking, which counts cruise calls: every port named there that
        Natural Earth knows is on the map, under its own marker or the one
        of its city or naval base."""
        select_world = __import__("importlib").import_module("select_world")
        listed = select_world.port_list()
        self.assertGreater(len(listed), 250)
        picked = {p["name"]: p for p in self.data["ports"]}
        self.assertEqual(sorted(set(n for n, *_ in listed) - set(picked)), self.data["not_in_natural_earth"])
        self.assertLess(len(self.data["not_in_natural_earth"]), 15)
        names = {n for n, _, _ in self.every}
        for name, _, nation, _ in listed:
            if name in picked:
                self.assertEqual(picked[name]["nation"], nation, name)
                self.assertTrue(name.lower() in names or self.near(picked[name]["lat"], picked[name]["lon"], self.every, build_places.SAME_PLACE_KM), name)
        ports = {n for n, *_ in self.lists["world-ports"][1]}
        for must in ("Sevastopol", "Savannah", "Constanta", "Gwadar", "Salalah"):
            self.assertIn(must, ports)
        for name in ("Busan", "Shanghai", "Rotterdam", "Singapore", "Algeciras", "Los Angeles", "Santos", "Durban", "Vladivostok", "Norfolk"):
            self.assertIn(name, picked)
        for cruise_stop in ("Saint-Tropez", "Gythion", "Cabo San Lucas", "Fox Bay", "Port Of Memphis"):
            self.assertNotIn(cruise_stop, picked)

    def test_a_port_or_airport_lies_in_its_own_country(self):
        """From the country outline, not the nearest town: Rome's airport is
        30 km from Vatican City and in Italy."""
        nation = {r["name"]: r["nation"] for key in ("ports", "airports") for r in self.data[key]}
        self.assertEqual(nation["Leonardo da Vinci Int'l"], "Italy")
        self.assertEqual(nation["General Abelardo L Rodriguez Int'l"], "Mexico")
        self.assertEqual(nation["Plymouth"], "UK")
        self.assertEqual(nation["Dubai"], "UAE")
        self.assertNotIn("Vatican City", {r["nation"] for key in ("ports", "airports") for r in self.data[key]})
        own = {n for key in ("naval-bases", "air-bases", "cities") for _, _, _, n, _ in self.lists[key][1]}
        world = {r["nation"] for key in ("cities", "ports", "airports") for r in self.data[key]}
        self.assertEqual(sorted(own - world - {"International"}), [])       # one spelling of a nation across MNO's lists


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
