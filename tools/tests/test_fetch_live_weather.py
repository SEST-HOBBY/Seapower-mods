#!/usr/bin/env python3
"""tools/fetch_live_weather.py: real-world weather into MNO's offline cache
(format mno-live-weather/1, read by runtime/MetocLive.cs).

Offline: Open-Meteo responses are built here in the API's own shape, so the
mapping into the game's terms is checked without a request. The committed
sample live_weather_sample.json is this tool's output for SAMPLE below; the
managed MetocTests parse the same bytes with the runtime's own reader, so the
two sides are checked against one file (regenerate with
    python3 tools/tests/test_fetch_live_weather.py --write-sample).
    python3 -m unittest discover -s tools/tests -p 'test_fetch_live_weather.py' -v
"""
import datetime as dt
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import fetch_live_weather as f  # noqa: E402

SAMPLE_PATH = Path(__file__).resolve().parent / "live_weather_sample.json"
RETRIEVED = dt.datetime(2026, 12, 17, 22, 0, tzinfo=dt.timezone.utc)


def response(hours, start="2026-12-18T00:00"):
    """An Open-Meteo hourly response (timezone=GMT, wind_speed_unit=kn)."""
    t0 = dt.datetime.strptime(start, "%Y-%m-%dT%H:%M")
    keys = ["wind_speed_10m", "wind_direction_10m", "wind_gusts_10m", "precipitation", "snowfall", "weather_code", "cloud_cover", "visibility"]
    hourly = {"time": [(t0 + dt.timedelta(hours=i)).strftime("%Y-%m-%dT%H:%M") for i in range(len(hours))]}
    for k in keys:
        hourly[k] = [h.get(k) for h in hours]
    return {"latitude": 26.5, "longitude": 56.25, "timezone": "GMT",
            "hourly_units": {"time": "iso8601", "wind_speed_10m": "kn", "wind_gusts_10m": "kn"}, "hourly": hourly}


def marine(waves, start="2026-12-18T00:00"):
    t0 = dt.datetime.strptime(start, "%Y-%m-%dT%H:%M")
    return {"hourly": {"time": [(t0 + dt.timedelta(hours=i)).strftime("%Y-%m-%dT%H:%M") for i in range(len(waves))], "wave_height": waves}}


def H(kt, deg, gust=None, precip=0.0, snow=0.0, code=0, cloud=20, vis=24000):
    return {"wind_speed_10m": kt, "wind_direction_10m": deg, "wind_gusts_10m": gust, "precipitation": precip,
            "snowfall": snow, "weather_code": code, "cloud_cover": cloud, "visibility": vis}


# A front through the Strait of Hormuz over 30 hours: a calm night, the
# shamal building from the north-west with rain and a thunderstorm, then fog.
SAMPLE = [H(6, 120, 9)] * 6 + [H(12, 300, 18, cloud=55)] * 6 + [H(18, 315, 27, precip=1.2, code=61, cloud=85)] * 6 + \
         [H(27, 320, 41, precip=6.0, code=95, cloud=98)] * 6 + [H(9, 330, 12, code=45, cloud=100, vis=600)] * 6
SAMPLE_WAVES = [0.3] * 6 + [0.8] * 6 + [1.6] * 6 + [3.1] * 6 + [1.4] * 6


def sample_doc():
    hours = f.hours_from(response(SAMPLE), marine(SAMPLE_WAVES))
    return f.document("forecast", "Open-Meteo forecast + marine waves (test sample)", 26.5, 56.25, 150.0, "Strait of Hormuz", hours, RETRIEVED)


class Mapping(unittest.TestCase):
    def test_beaufort_force_is_the_game_sea_state(self):
        # The game's own knots per sea state are Beaufort mid-points; each maps back to its force.
        game_knots = [0, 2, 5, 8.5, 13.5, 19, 24.5, 30.5, 37, 44, 51.5, 59.5, 64]
        for force, kt in enumerate(game_knots):
            self.assertEqual(f.beaufort(kt), force, kt)
        self.assertEqual(f.beaufort(0.4), 0)
        self.assertEqual(f.beaufort(3.4), 1)
        self.assertEqual(f.beaufort(3.6), 2)
        self.assertEqual(f.beaufort(120), 12)

    def test_waves_raise_the_sea_state(self):
        self.assertEqual(f.sea_state(6, 0.7), 3)    # wind force 2, waves of force 3
        self.assertEqual(f.sea_state(6, None), 2)
        self.assertEqual(f.sea_state(27, 3.1), 6)   # both force 6
        self.assertEqual(f.sea_state(9, 4.2), 7)    # long swell after the front
        self.assertEqual(f.sea_state(70, 20), 12)

    def test_eight_points_from_where_the_wind_blows(self):
        for deg, p in [(0, "N"), (22.4, "N"), (22.5, "NE"), (90, "E"), (180, "S"), (247, "SW"), (300, "NW"), (337.4, "NW"), (337.5, "N"), (359.9, "N"), (-45, "NW")]:
            self.assertEqual(f.point(deg), p, deg)

    def test_cloud_steps_and_wet_sky(self):
        self.assertEqual([f.cover(p, False) for p in (0, 10, 11, 30, 45, 60, 75, 88, 95)],
                         ["Clear", "Clear", "Scattered", "Scattered_1", "Scattered_2", "Broken", "Broken_2", "Broken_3", "Overcast"])
        self.assertEqual(f.cover(5, True), "Broken", "rain under a clear sky would be skipped by the game")
        self.assertEqual(f.CLOUDS, ["Clear", "Scattered", "Scattered_1", "Scattered_2", "Broken", "Broken_2", "Broken_3", "Overcast"],
                         "the runtime's LocalWeatherPolicy.CloudCovers")

    def test_flags(self):
        hours = f.hours_from(response([H(10, 0, precip=0.1, code=51), H(10, 0, precip=0.5, code=61), H(10, 0, precip=2, snow=1.4, code=73),
                                       H(10, 0, precip=3, code=96), H(10, 0, code=48, vis=5000), H(10, 0, vis=800), H(10, 0, code=3)]))
        flags = [(h["rain"], h["snow"], h["thunder"], h["fog"]) for h in hours]
        self.assertEqual(flags, [(False, False, False, False), (True, False, False, False), (False, True, False, False),
                                 (True, False, True, False), (False, False, False, True), (False, False, False, True), (False, False, False, False)])

    def test_units_and_gaps(self):
        r = response([H(10, 0)] * 3)
        r["hourly_units"]["wind_speed_10m"] = "km/h"
        with self.assertRaises(ValueError):
            f.hours_from(r)
        r = response([H(10, 0), H(None, None), H(10, 0)])
        self.assertEqual(len(f.hours_from(r)), 1, "an hour without a value ends the run: the runtime wants one-hour steps")
        r = response([H(10, 0)] * 900)
        self.assertEqual(len(f.hours_from(r)), f.MAX_HOURS)


class Document(unittest.TestCase):
    def test_sample_passes_the_runtime_rules(self):
        doc = sample_doc()
        self.assertEqual(f.check(doc), [])
        self.assertEqual(len(doc["hours"]), 30)
        h = doc["hours"]
        self.assertEqual((h[0]["sea_state"], h[0]["wind_from"], h[0]["clouds"]), (2, "SE", "Scattered"))
        self.assertEqual((h[18]["sea_state"], h[18]["wind_from"], h[18]["thunder"], h[18]["rain"]), (6, "NW", True, True))
        self.assertEqual((h[24]["fog"], h[24]["vis_km"], h[24]["clouds"]), (True, 0.6, "Overcast"))
        self.assertEqual(doc["retrieved_utc"], "2026-12-17T22:00:00Z")

    def test_committed_sample_is_current(self):
        self.assertEqual(json.loads(SAMPLE_PATH.read_text(encoding="utf-8")), sample_doc(),
                         "regenerate: python3 tools/tests/test_fetch_live_weather.py --write-sample")

    def test_check_finds_what_the_runtime_rejects(self):
        doc = sample_doc()
        bad = json.loads(json.dumps(doc))
        bad["hours"][3]["utc"] = bad["hours"][5]["utc"]
        self.assertTrue(any("one hour" in p for p in f.check(bad)))
        bad = json.loads(json.dumps(doc))
        bad["radius_nm"] = 5000
        self.assertIn("radius_nm", f.check(bad))
        bad = json.loads(json.dumps(doc))
        del bad["licence"]
        self.assertTrue(f.check(bad))

    def test_write_refuses_a_bad_document(self):
        doc = sample_doc()
        doc["kind"] = "guess"
        with tempfile.TemporaryDirectory() as d, self.assertRaises(SystemExit):
            f.write(doc, Path(d) / "x.json")

    def test_mission_centre(self):
        with tempfile.TemporaryDirectory() as d:
            p = Path(d) / "m.ini"
            p.write_text("\ufeff[Language_en]\nName=<b>SW05</b> Contacts\n[Environment]\nMapCenterLatitude=26.55\nMapCenterLongitude=56.40\n", encoding="utf-8")
            self.assertEqual(f.mission_centre(p), (26.55, 56.40, "SW05 Contacts"))

    def test_convert_offline(self):
        with tempfile.TemporaryDirectory() as d:
            w, m, out = Path(d) / "w.json", Path(d) / "m.json", Path(d) / "out" / "x.json"
            w.write_text(json.dumps(response(SAMPLE)))
            m.write_text(json.dumps(marine(SAMPLE_WAVES)))
            self.assertEqual(f.main(["convert", "--weather", str(w), "--marine", str(m), "--lat", "26.5", "--lon", "56.25", "--name", "Hormuz", "--out", str(out)]), 0)
            doc = json.loads(out.read_text())
            self.assertEqual(f.check(doc), [])
            self.assertEqual(doc["source"], "Open-Meteo forecast + marine waves")
            self.assertEqual(f.main(["--check", str(out)]), 0)


if __name__ == "__main__":
    if "--write-sample" in sys.argv:
        SAMPLE_PATH.write_text(json.dumps(sample_doc(), indent=1) + "\n", encoding="utf-8")
        print(SAMPLE_PATH)
    else:
        unittest.main()
