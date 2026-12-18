#!/usr/bin/env python3
"""Fetch real-world weather for an MNO mission area into the runtime's cache
(format mno-live-weather/1). The game never goes online: this tool runs
beforehand, and the runtime (integration/beta-feature-parity/runtime/
MetocLive.cs, [Runtime] LiveWeather=1, default on) only reads the files.

    # A forecast (up to 16 days) for a point, saved where the game reads it:
    python3 tools/fetch_live_weather.py forecast --lat 26.5 --lon 56.3 --name "Strait of Hormuz"
    # The same for a mission, centre and name from its .ini:
    python3 tools/fetch_live_weather.py forecast --mission "path/to/SW05.ini"
    # Historical weather (reanalysis) for a date range, e.g. a real operation:
    python3 tools/fetch_live_weather.py reanalysis --lat 12.6 --lon 43.3 --start 2024-01-11 --end 2024-01-13
    # Convert responses saved earlier (offline, no request):
    python3 tools/fetch_live_weather.py convert --weather saved.json [--marine saved-marine.json] --lat .. --lon ..
    # Check a cache file the way the runtime reads it:
    python3 tools/fetch_live_weather.py --check FILE.json

Output: --out FILE, or by default
%USERPROFILE%\\AppData\\LocalLow\\Triassic Games\\Sea Power\\SEST\\live-weather\\<name>-<kind>.json
(the folder MetocService reads at each mission start).

Source: Open-Meteo (https://open-meteo.com): the forecast API (blend of
national weather services' models), the historical archive (ERA5 /
ERA5-Land reanalysis, Copernicus/ECMWF) and the marine API (wave height).
Open-Meteo's data is CC BY 4.0 and its free API is for non-commercial use;
every file records source, kind and licence, and the in-game forecast names
the source (Workshop permissions and this free tier do not extend to
commercial GSCO use).

Mapping into the game's terms is done here, once, so the runtime only
validates:
  sea_state  the game's 0-12 scale is the Beaufort scale (its own knots per
             step, CloudsManager.GetWindSpeedInKnots, are Beaufort mid-points):
             the Beaufort force of the 10 m wind, raised to the force whose
             probable wave height the measured significant wave height
             reaches (swell counts for ship motion and deck operations);
  wind_from  eight points from the direction the wind blows from;
  rain/snow  precipitation >= 0.2 mm/h (snow when snowfall >= 0.1 cm/h or a
             WMO snow code), thunder for WMO codes 95-99, fog for codes 45/48
             or visibility under 1 km;
  clouds     total cover in eight steps of the game's cover names (Clear ...
             Overcast); precipitation or thunder lifts it to at least Broken
             (the game skips weather under a clear sky).
The numbers (wind_kt, gust_kt, wave_m, vis_km) are kept for the forecast text.
"""
import argparse
import datetime as dt
import json
import math
import os
import pathlib
import re
import sys
import urllib.error
import urllib.parse
import urllib.request

FORMAT = "mno-live-weather/1"
LICENCE = "CC BY 4.0 (Open-Meteo.com); free API tier: non-commercial use"
POINTS = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"]
CLOUDS = ["Clear", "Scattered", "Scattered_1", "Scattered_2", "Broken", "Broken_2", "Broken_3", "Overcast"]
# Upper bounds (percent) of each cover step.
CLOUD_STEPS = [10, 25, 40, 50, 65, 80, 90, 100]
# Beaufort: lowest knots of forces 1..12 (WMO).
BEAUFORT_KT = [1, 4, 7, 11, 17, 22, 28, 34, 41, 48, 56, 64]
# Beaufort probable wave height, open sea (WMO), metres, forces 0..12.
BEAUFORT_WAVE_M = [0.0, 0.1, 0.2, 0.6, 1.0, 2.0, 3.0, 4.0, 5.5, 7.0, 9.0, 11.5, 14.0]
SNOW_CODES = {71, 73, 75, 77, 85, 86}
THUNDER_CODES = {95, 96, 99}
FOG_CODES = {45, 48}
MAX_HOURS = 768
HOURLY = ["wind_speed_10m", "wind_direction_10m", "wind_gusts_10m", "precipitation", "snowfall", "weather_code", "cloud_cover", "visibility"]
ENDPOINTS = {
    "forecast": "https://api.open-meteo.com/v1/forecast",
    "reanalysis": "https://archive-api.open-meteo.com/v1/archive",
    "marine": "https://marine-api.open-meteo.com/v1/marine",
}


def beaufort(kt):
    force = 0
    for i, low in enumerate(BEAUFORT_KT):
        if kt >= low - 0.5:
            force = i + 1
    return force


def wave_force(m):
    force = 0
    for i, h in enumerate(BEAUFORT_WAVE_M):
        if m >= h:
            force = i
    return force


def sea_state(wind_kt, wave_m=None):
    s = beaufort(wind_kt)
    if wave_m is not None:
        s = max(s, wave_force(wave_m))
    return min(12, s)


def point(deg):
    return POINTS[int(math.floor(((deg % 360) + 22.5) / 45)) % 8]


def cover(percent, wet):
    i = 0
    while i < len(CLOUD_STEPS) - 1 and percent > CLOUD_STEPS[i]:
        i += 1
    if wet:
        i = max(i, CLOUDS.index("Broken"))
    return CLOUDS[i]


def _num(series, i):
    if series is None or i >= len(series):
        return None
    v = series[i]
    return None if v is None else float(v)


def hours_from(weather, marine=None):
    """The game-terms hours of an Open-Meteo hourly response (and optional
    marine response on the same times). Times must be GMT (timezone=GMT)."""
    h = weather.get("hourly") or {}
    times = h.get("time") or []
    if not times:
        raise ValueError("the response has no hourly times")
    units = weather.get("hourly_units") or {}
    for key, unit in (("wind_speed_10m", "kn"), ("wind_gusts_10m", "kn")):
        if key in units and units[key] != unit:
            raise ValueError(f"{key} is in {units[key]}, not knots: request wind_speed_unit=kn")
    waves = {}
    if marine:
        mh = marine.get("hourly") or {}
        for t, v in zip(mh.get("time") or [], mh.get("wave_height") or []):
            if v is not None:
                waves[t] = float(v)
    out = []
    for i, t in enumerate(times):
        wind = _num(h.get("wind_speed_10m"), i)
        direction = _num(h.get("wind_direction_10m"), i)
        if wind is None or direction is None:
            continue  # the model has no value for this hour (end of range)
        gust = _num(h.get("wind_gusts_10m"), i)
        precip = _num(h.get("precipitation"), i) or 0.0
        snowfall = _num(h.get("snowfall"), i) or 0.0
        code = _num(h.get("weather_code"), i)
        code = None if code is None else int(code)
        cloud = _num(h.get("cloud_cover"), i)
        vis = _num(h.get("visibility"), i)
        wave = waves.get(t)
        thunder = code in THUNDER_CODES
        wet = precip >= 0.2 or thunder
        snow = wet and (snowfall >= 0.1 or code in SNOW_CODES)
        rain = wet and not snow
        fog = code in FOG_CODES or (vis is not None and vis < 1000)
        hour = {
            "utc": _utc(t),
            "sea_state": sea_state(wind, wave),
            "wind_from": point(direction),
            "wind_kt": round(wind, 1),
            "rain": rain,
            "snow": snow,
            "thunder": thunder,
            "fog": fog,
            "clouds": cover(cloud if cloud is not None else (100 if wet else 0), wet),
        }
        if gust is not None:
            hour["gust_kt"] = round(gust, 1)
        if wave is not None:
            hour["wave_m"] = round(wave, 2)
        if vis is not None:
            hour["vis_km"] = round(min(vis / 1000.0, 100.0), 2)
        out.append(hour)
    # One hour apart, at most 32 days: the runtime's rules.
    run = []
    for hour in out:
        if run and _parse(hour["utc"]) != _parse(run[-1]["utc"]) + dt.timedelta(hours=1):
            break
        run.append(hour)
    return run[:MAX_HOURS]


def _utc(t):
    # Open-Meteo iso8601 times in GMT: "2026-12-17T06:00"
    stamp = dt.datetime.strptime(t, "%Y-%m-%dT%H:%M")
    return stamp.strftime("%Y-%m-%dT%H:%M:%SZ")


def _parse(s):
    return dt.datetime.strptime(s, "%Y-%m-%dT%H:%M:%SZ")


def document(kind, source, lat, lon, radius_nm, name, hours, retrieved=None):
    retrieved = retrieved or dt.datetime.now(dt.timezone.utc).replace(microsecond=0)
    return {
        "format": FORMAT,
        "kind": kind,
        "source": source,
        "licence": LICENCE,
        "name": name or "",
        "lat": round(lat, 4),
        "lon": round(lon, 4),
        "radius_nm": radius_nm,
        "retrieved_utc": retrieved.strftime("%Y-%m-%dT%H:%M:%SZ"),
        "hours": hours,
    }


def check(doc):
    """The runtime's rules (MetocLive.Parse); a list of problems, empty when the file is accepted."""
    p = []
    req = {"format", "kind", "source", "licence", "lat", "lon", "radius_nm", "retrieved_utc", "hours"}
    missing = req - set(doc)
    if missing:
        return [f"missing {', '.join(sorted(missing))}"]
    if doc["format"] != FORMAT:
        p.append("format")
    if doc["kind"] not in ("forecast", "reanalysis"):
        p.append("kind")
    if not (-90 <= doc["lat"] <= 90 and -180 <= doc["lon"] <= 180):
        p.append("lat/lon")
    if not (1 <= doc["radius_nm"] <= 1000):
        p.append("radius_nm")
    hours = doc["hours"]
    if not (1 <= len(hours) <= MAX_HOURS):
        p.append("hours count")
    last = None
    for i, h in enumerate(hours):
        t = _parse(h["utc"])
        if last is not None and t != last + dt.timedelta(hours=1):
            p.append(f"hour {i} is not one hour after the last")
        last = t
        if not (0 <= h["sea_state"] <= 12) or h["wind_from"] not in POINTS or h["clouds"] not in CLOUDS:
            p.append(f"hour {i} values")
        if not (0 <= h["wind_kt"] <= 200):
            p.append(f"hour {i} wind_kt")
        for k in ("rain", "snow", "thunder", "fog"):
            if not isinstance(h[k], bool):
                p.append(f"hour {i} {k}")
    return p


def _get(url, params):
    q = urllib.parse.urlencode(params)
    req = urllib.request.Request(url + "?" + q, headers={"User-Agent": "mno-live-weather/1"})
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            body = json.loads(r.read().decode("utf-8"))
    except urllib.error.HTTPError as e:
        try:
            reason = json.loads(e.read().decode("utf-8")).get("reason")
        except Exception:
            reason = None
        raise SystemExit(f"Open-Meteo refused the request ({e.code}): {reason or e.reason}")
    if isinstance(body, dict) and body.get("error"):
        raise SystemExit("Open-Meteo: " + str(body.get("reason")))
    return body


def fetch(kind, lat, lon, days=7, start=None, end=None):
    base = {"latitude": f"{lat:.4f}", "longitude": f"{lon:.4f}", "timezone": "GMT", "wind_speed_unit": "kn"}
    if kind == "forecast":
        w = _get(ENDPOINTS["forecast"], dict(base, hourly=",".join(HOURLY), forecast_days=days))
        m = _get(ENDPOINTS["marine"], dict(base, hourly="wave_height", forecast_days=min(days, 16)))
    else:
        hourly = [v for v in HOURLY if v != "visibility"]  # the reanalysis has no visibility
        w = _get(ENDPOINTS["reanalysis"], dict(base, hourly=",".join(hourly), start_date=start, end_date=end))
        m = _get(ENDPOINTS["marine"], dict(base, hourly="wave_height", start_date=start, end_date=end))
    return w, m


def mission_centre(path):
    """MapCenterLatitude/Longitude and the English name from a mission .ini."""
    lat = lon = None
    name = ""
    section = ""
    text = pathlib.Path(path).read_text(encoding="utf-8-sig", errors="replace")
    for line in text.splitlines():
        s = line.strip()
        m = re.match(r"^\[(.+)\]$", s)
        if m:
            section = m.group(1).strip().lower()
            continue
        if "=" not in s or s.startswith(";"):
            continue
        k, v = (x.strip() for x in s.split("=", 1))
        if section == "environment" and k.lower() == "mapcenterlatitude":
            lat = float(v)
        elif section == "environment" and k.lower() == "mapcenterlongitude":
            lon = float(v)
        elif section == "language_en" and k.lower() == "name" and not name:
            name = re.sub(r"<[^>]*>", "", v)
    if lat is None or lon is None:
        raise SystemExit(f"{path}: no [Environment] MapCenterLatitude/MapCenterLongitude")
    return lat, lon, name


def default_out(name, kind):
    home = os.environ.get("USERPROFILE") or str(pathlib.Path.home())
    slug = re.sub(r"[^a-z0-9]+", "-", (name or "area").lower()).strip("-") or "area"
    return pathlib.Path(home, "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "live-weather", f"{slug}-{kind}.json")


def write(doc, out):
    problems = check(doc)
    if problems:
        raise SystemExit("not written, the runtime would reject it: " + "; ".join(problems))
    out = pathlib.Path(out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(doc, indent=1) + "\n", encoding="utf-8")
    h = doc["hours"]
    print(f"{out}: {len(h)} hours {h[0]['utc']} to {h[-1]['utc']}, {doc['kind']}, {doc['source']}")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--check", metavar="FILE", help="check a cache file and exit")
    sub = ap.add_subparsers(dest="mode")
    for mode in ("forecast", "reanalysis", "convert"):
        s = sub.add_parser(mode)
        s.add_argument("--lat", type=float)
        s.add_argument("--lon", type=float)
        s.add_argument("--mission", help="a mission .ini: centre and name from it")
        s.add_argument("--name", default=None)
        s.add_argument("--radius-nm", type=float, default=150.0, help="area the file covers (default 150 nm)")
        s.add_argument("--out")
        if mode == "forecast":
            s.add_argument("--days", type=int, default=7, help="1-16 (default 7)")
        if mode == "reanalysis":
            s.add_argument("--start", required=True, help="YYYY-MM-DD")
            s.add_argument("--end", required=True, help="YYYY-MM-DD (at most 31 days after start)")
        if mode == "convert":
            s.add_argument("--weather", required=True, help="a saved Open-Meteo forecast or archive response")
            s.add_argument("--marine", help="a saved marine response on the same hours")
            s.add_argument("--kind", choices=("forecast", "reanalysis"), default="forecast")
    a = ap.parse_args(argv)
    if a.check:
        doc = json.loads(pathlib.Path(a.check).read_text(encoding="utf-8-sig"))
        problems = check(doc)
        print("ok" if not problems else "\n".join(problems))
        return 0 if not problems else 1
    if not a.mode:
        ap.error("forecast, reanalysis, convert or --check")
    name = a.name
    if a.mission:
        lat, lon, mname = mission_centre(a.mission)
        name = name or mname
    else:
        if a.lat is None or a.lon is None:
            ap.error("--lat and --lon, or --mission")
        lat, lon = a.lat, a.lon
    if a.mode == "convert":
        w = json.loads(pathlib.Path(a.weather).read_text(encoding="utf-8"))
        m = json.loads(pathlib.Path(a.marine).read_text(encoding="utf-8")) if a.marine else None
        kind = a.kind
    elif a.mode == "forecast":
        if not 1 <= a.days <= 16:
            ap.error("--days 1 to 16")
        w, m = fetch("forecast", lat, lon, days=a.days)
        kind = "forecast"
    else:
        s, e = (dt.date.fromisoformat(x) for x in (a.start, a.end))
        if not (0 <= (e - s).days <= 31):
            ap.error("--end 0 to 31 days after --start")
        w, m = fetch("reanalysis", lat, lon, start=a.start, end=a.end)
        kind = "reanalysis"
    source = "Open-Meteo " + ("historical weather (ERA5 reanalysis)" if kind == "reanalysis" else "forecast") + (" + marine waves" if m else "")
    hours = hours_from(w, m)
    if not hours:
        raise SystemExit("the response held no usable hours")
    doc = document(kind, source, lat, lon, a.radius_nm, name, hours)
    write(doc, a.out or default_out(name, kind))
    return 0


if __name__ == "__main__":
    sys.exit(main())
