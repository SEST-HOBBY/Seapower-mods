#!/usr/bin/env python3
"""tools/fetch_weather_grid.py: gridded weather data sets for MNO missions
(format mno-weather-grid/1, read by runtime/WeatherGridRules.cs).

Offline: weather_grid_openmeteo_weather.json and _marine.json are Open-Meteo's
own answers for a 3 x 3 lattice around 10S 132E (one forecast day, fetched
22 Dec 2026, cut down to the variables the tool reads), so the mapping into
the game's terms is checked without a request. The committed sample
weather_grid_sample.json is this tool's output for them; the managed
WeatherGridTests parse the same bytes with the runtime's own reader, so the
two sides are checked against one file (regenerate with
    python3 tools/tests/test_fetch_weather_grid.py --write-sample).
    python3 -m unittest discover -s tools/tests -p 'test_fetch_weather_grid.py' -v
"""
import datetime as dt
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import fetch_weather_grid as g  # noqa: E402

HERE = Path(__file__).resolve().parent
SAMPLE_PATH = HERE / "weather_grid_sample.json"
RETRIEVED = dt.datetime(2026, 12, 22, 9, 37, tzinfo=dt.timezone.utc)


def saved():
    return (json.loads((HERE / "weather_grid_openmeteo_weather.json").read_text(encoding="utf-8")),
            json.loads((HERE / "weather_grid_openmeteo_marine.json").read_text(encoding="utf-8")))


def sample():
    w, m = saved()
    lat0, lon0, rows, cols = g.lattice(-10, 132, 2.0, 1.0)
    start, step, steps, fields = g.from_responses(w, m, rows, cols)
    return g.document("forecast", "Open-Meteo forecast + marine waves", g.LICENCE, "Arafura Sea", lat0, lon0, 1.0, 1.0, rows, cols, start, step, steps, fields, RETRIEVED)


def response(hours, start="2026-12-18T00:00"):
    t0 = dt.datetime.strptime(start, "%Y-%m-%dT%H:%M")
    keys = ["wind_speed_10m", "wind_direction_10m", "wind_gusts_10m", "precipitation", "snowfall", "weather_code", "cloud_cover", "visibility"]
    hourly = {"time": [(t0 + dt.timedelta(hours=i)).strftime("%Y-%m-%dT%H:%M") for i in range(len(hours))]}
    for k in keys:
        hourly[k] = [h.get(k) for h in hours]
    return {"hourly_units": {"time": "iso8601", "wind_speed_10m": "kn", "wind_gusts_10m": "kn"}, "hourly": hourly}


CALM = {"wind_speed_10m": 6, "wind_direction_10m": 90, "precipitation": 0, "snowfall": 0, "weather_code": 1, "cloud_cover": 20, "visibility": 24000}
STORM = {"wind_speed_10m": 38, "wind_direction_10m": 200, "wind_gusts_10m": 55, "precipitation": 14.5, "snowfall": 0, "weather_code": 95, "cloud_cover": 100, "visibility": 3000}
SNOW = {"wind_speed_10m": 20, "wind_direction_10m": 350, "precipitation": 1.2, "snowfall": 0.9, "weather_code": 73, "cloud_cover": 100, "visibility": 800}
FOG = {"wind_speed_10m": 3, "wind_direction_10m": 0, "precipitation": 0, "snowfall": 0, "weather_code": 45, "cloud_cover": 100, "visibility": 5000}
DRY_THUNDER = {"wind_speed_10m": 12, "wind_direction_10m": 180, "precipitation": 0, "snowfall": 0, "weather_code": 95, "cloud_cover": 80, "visibility": 20000}


class Lattice(unittest.TestCase):
    def test_lattice_around_a_centre(self):
        self.assertEqual(g.lattice(-10, 132, 4.0, 0.5), (-12.0, 130.0, 9, 9))
        self.assertEqual(g.lattice(26.5, 56.3, 2.0, 1.0), (25.5, 55.3, 3, 3))
        lat0, lon0, rows, cols = g.lattice(0, 179.5, 2.0, 0.5)
        self.assertEqual((lon0, rows, cols), (178.5, 5, 5))
        self.assertEqual(g.node(lat0, lon0, 0.5, 0.5, 0, 4), (-1.0, -179.5))   # across the date line
        lat0, _, rows, _ = g.lattice(89.5, 0, 4.0, 0.5)
        self.assertLessEqual(lat0 + (rows - 1) * 0.5, 90.0)


class Mapping(unittest.TestCase):
    def test_one_point_in_the_games_terms(self):
        s = g.point_series(response([CALM, STORM, SNOW, FOG, DRY_THUNDER]), {"hourly": {"time": ["2026-12-18T00:00", "2026-12-18T01:00"], "wave_height": [0.4, 6.2]}})
        calm, storm, snow, fog, dry = (s[f"2026-12-18T0{i}:00:00Z"] for i in range(5))
        self.assertEqual((calm["sea_state"], calm["rain_mmh"], calm["thunder"], calm["vis_km"], calm["wave_m"]), (2, 0.0, 0.0, 24.0, 0.4))
        # 38 kt is force 8; 6.2 m of sea is force 8 too.
        self.assertEqual((storm["sea_state"], storm["rain_mmh"], storm["thunder"], storm["snow"], storm["gust_kt"]), (8, 14.5, 1.0, 0.0, 55.0))
        self.assertEqual((snow["snow"], snow["rain_mmh"]), (1.0, 0.0))      # snow is not rain for a radar
        self.assertLess(snow["vis_km"], 1.0)
        self.assertEqual(fog["vis_km"], 0.5)                               # a fog code under a clear visibility figure
        self.assertEqual((dry["thunder"], dry["rain_mmh"]), (1.0, 0.5))    # a thunderstorm rains where it stands
        self.assertIsNone(snow["wave_m"])

    def test_wind_must_be_knots(self):
        r = response([CALM])
        r["hourly_units"]["wind_speed_10m"] = "km/h"
        with self.assertRaises(ValueError):
            g.point_series(r)

    def test_build_keeps_the_hours_every_point_has(self):
        a = g.point_series(response([CALM, STORM, CALM, CALM]))
        b = g.point_series(response([CALM, CALM, {"wind_speed_10m": None, "wind_direction_10m": None}, CALM]))
        start, step, steps, fields = g.build([a, b, a, b], 2, 2)
        self.assertEqual((start, step, steps), ("2026-12-18T00:00:00Z", 60, 2))   # the run stops at the first gap
        self.assertEqual(fields["sea_state"], [2, 2, 2, 2, 8, 2, 8, 2])            # step, then row, then column
        self.assertEqual(fields["thunder"], [0, 0, 0, 0, 1, 0, 1, 0])
        self.assertNotIn("wave_m", fields)                                        # no point has waves: left out
        with self.assertRaises(ValueError):
            g.build([a, b, a], 2, 2)


class Document(unittest.TestCase):
    def test_sample_is_the_tools_output_for_the_saved_answers(self):
        self.assertEqual(g.dumps(sample()), SAMPLE_PATH.read_text(encoding="utf-8"), "regenerate with --write-sample")

    def test_sample_passes_the_runtimes_rules(self):
        doc = sample()
        self.assertEqual(g.check(doc), [])
        self.assertEqual((doc["rows"], doc["cols"], doc["steps"], doc["lat0"], doc["lon0"]), (3, 3, 24, -11.0, 131.0))
        self.assertEqual(len(doc["fields"]["wind_kt"]), 3 * 3 * 24)
        self.assertGreater(len(set(doc["fields"]["sea_state"])), 1)      # it differs over place and time
        self.assertEqual(json.loads(g.dumps(doc)), doc)

    def test_check_refuses_what_the_runtime_refuses(self):
        def broken(change):
            doc = sample()
            change(doc)
            return g.check(doc)
        self.assertTrue(broken(lambda d: d.update(format="mno-weather-grid/2")))
        self.assertTrue(broken(lambda d: d.update(kind="model")))
        self.assertTrue(broken(lambda d: d.update(source=" ")))
        self.assertTrue(broken(lambda d: d.update(rows=1)))
        self.assertTrue(broken(lambda d: d.update(steps=25)))
        self.assertTrue(broken(lambda d: d.update(rows=400, cols=400)))
        self.assertTrue(broken(lambda d: d["fields"].pop("wind_kt")))
        self.assertTrue(broken(lambda d: d["fields"]["sea_state"].__setitem__(3, 13)))
        self.assertTrue(broken(lambda d: d["fields"]["sea_state"].__setitem__(3, None)))
        self.assertEqual(broken(lambda d: d["fields"]["wave_m"].__setitem__(3, None)), [])   # no waves over land
        self.assertTrue(broken(lambda d: d.update(start_utc="22 Dec")))

    def test_write_and_check_cli(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / "grid.json"
            g.write(sample(), out)
            self.assertEqual(g.main(["--check", str(out)]), 0)
            out.write_text(out.read_text().replace('"forecast"', '"guess"'))
            self.assertEqual(g.main(["--check", str(out)]), 1)

    def test_convert_from_saved_answers(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / "grid.json"
            self.assertEqual(g.main(["convert", "--weather", str(HERE / "weather_grid_openmeteo_weather.json"), "--marine", str(HERE / "weather_grid_openmeteo_marine.json"),
                                     "--lat", "-10", "--lon", "132", "--span-deg", "2", "--step-deg", "1", "--name", "Arafura Sea", "--out", str(out)]), 0)
            doc = json.loads(out.read_text())
            self.assertEqual(doc["fields"], sample()["fields"])
            self.assertEqual((doc["kind"], doc["source"]), ("forecast", "Open-Meteo forecast + marine waves"))

    def test_fetch_asks_in_chunks_and_goes_on_without_waves(self):
        asked = []

        def get(url, params):
            n = len(params["latitude"].split(","))
            asked.append((url.rsplit("/", 1)[-1], n))
            if "marine" in url:
                raise SystemExit("no marine data")
            return [response([CALM, CALM]) for _ in range(n)] if n > 1 else response([CALM, CALM])
        points = [(0.0, float(i)) for i in range(121)]
        w, m = g.fetch("forecast", points, days=1, get=get)
        self.assertEqual((len(w), m), (121, None))
        self.assertEqual(asked, [("forecast", 100), ("marine", 100), ("forecast", 21)])


class Tables(unittest.TestCase):
    def table(self, tmp, rows, header="utc,lat,lon,wind_kt,wind_from_deg,wave_m,rain_mmh,thunder,vis_km"):
        p = Path(tmp) / "t.csv"
        p.write_text(header + "\n" + "\n".join(rows) + "\n", encoding="utf-8")
        return p

    def test_a_regular_table(self):
        with tempfile.TemporaryDirectory() as tmp:
            rows = []
            for h in range(3):
                for lat in (10.0, 10.5):
                    for lon in (50.0, 50.5, 51.0):
                        storm = lon == 50.0 + 0.5 * h
                        rows.append(f"2028-03-10T0{6 + h}:00:00Z,{lat},{lon},{30 if storm else 8},{180 if storm else 45},{4.5 if storm else 0.5},{20 if storm else 0},{1 if storm else 0},{2 if storm else 25}")
            out = Path(tmp) / "g.json"
            self.assertEqual(g.main(["table", "--csv", str(self.table(tmp, rows)), "--kind", "synthetic", "--source", "Exercise storm", "--licence", "own work", "--out", str(out)]), 0)
            doc = json.loads(out.read_text())
            self.assertEqual((doc["kind"], doc["source"], doc["licence"], doc["rows"], doc["cols"], doc["steps"], doc["dlat"], doc["dlon"], doc["step_minutes"]),
                             ("synthetic", "Exercise storm", "own work", 2, 3, 3, 0.5, 0.5, 60.0))
            # The storm moves one column east each hour; its sea state comes from wind and waves (30 kt: force 7).
            self.assertEqual(doc["fields"]["thunder"], [1, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1])
            self.assertEqual(doc["fields"]["sea_state"][:3], [7, 3, 3])
            self.assertEqual(g.check(doc), [])

    def test_a_table_with_a_hole_is_refused(self):
        with tempfile.TemporaryDirectory() as tmp:
            rows = ["2028-03-10T06:00:00Z,10,50,8,45,,,,", "2028-03-10T06:00:00Z,10,51,8,45,,,,", "2028-03-10T06:00:00Z,11,50,8,45,,,,"]
            with self.assertRaises(SystemExit):
                g.main(["table", "--csv", str(self.table(tmp, rows)), "--kind", "observed", "--source", "s", "--licence", "l", "--out", str(Path(tmp) / "g.json")])

    def test_scattered_measurements_onto_a_lattice(self):
        with tempfile.TemporaryDirectory() as tmp:
            rows = [
                "2028-03-10T06:05:00Z,-11.0,131.0,30,180,4.0,12,1,3",    # a storm in the south-west
                "2028-03-10T05:58:00Z,-9.0,133.0,6,0,0.4,0,0,25",        # fair in the north-east
                "2028-03-10T08:02:00Z,-11.0,131.0,10,90,1.0,0,0,20",     # two hours on the storm has gone
                "2028-03-10T08:00:00Z,-9.0,133.0,8,90,0.5,0,0,25",
            ]
            out = Path(tmp) / "g.json"
            self.assertEqual(g.main(["table", "--csv", str(self.table(tmp, rows)), "--scattered", "--lat", "-10", "--lon", "132", "--span-deg", "2", "--step-deg", "1",
                                     "--kind", "observed", "--source", "Two buoys", "--licence", "own data", "--out", str(out)]), 0)
            doc = json.loads(out.read_text())
            self.assertEqual(g.check(doc), [])
            self.assertEqual((doc["kind"], doc["rows"], doc["cols"], doc["steps"], doc["start_utc"]), ("observed", 3, 3, 3, "2028-03-10T06:00:00Z"))
            self.assertIn("gridded from 4 rows by inverse distance", doc["source"])
            f = doc["fields"]
            n = 9
            # 06:00: the south-west corner has the buoy's storm, the north-east corner its fair weather.
            self.assertEqual((f["thunder"][0], f["thunder"][8]), (1, 0))
            self.assertGreater(f["wind_kt"][0], 29)
            self.assertLess(f["wind_kt"][8], 7)
            self.assertGreater(f["rain_mmh"][0], 11)
            self.assertTrue(6 < f["wind_kt"][4] < 30)                   # the mid point lies between the two
            # 07:00 has no rows and is as near 06:00 as 08:00: it repeats the earlier.
            self.assertEqual(f["wind_kt"][n:2 * n], f["wind_kt"][:n])
            # 08:00: the storm has gone.
            self.assertEqual(f["thunder"][2 * n:], [0] * n)
            self.assertLess(f["wind_kt"][2 * n], 11)


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--write-sample":
        SAMPLE_PATH.write_text(g.dumps(sample()), encoding="utf-8")
        print(f"wrote {SAMPLE_PATH}")
    else:
        unittest.main()
