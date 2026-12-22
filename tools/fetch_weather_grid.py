#!/usr/bin/env python3
"""Make a gridded weather data set for an MNO mission area (format
mno-weather-grid/1): weather on a latitude/longitude lattice at regular time
steps, so a mission gets different weather in different places and sees it
change through the hours. The game never goes online: this tool runs
beforehand, and the runtime (integration/beta-feature-parity/runtime/
WeatherGridRules.cs and WeatherGrids.cs, [Runtime] WeatherGrids=1, default
on) only reads the files.

    # A forecast (up to 16 days) on a lattice around a point, saved where the game reads it:
    python3 tools/fetch_weather_grid.py forecast --lat 26.5 --lon 56.3 --name "Strait of Hormuz"
    # The same around a mission's map centre, name from its .ini:
    python3 tools/fetch_weather_grid.py forecast --mission "path/to/SW05.ini" --span-deg 4 --step-deg 0.5 --days 3
    # Historical weather (reanalysis) for a date range, e.g. a real operation:
    python3 tools/fetch_weather_grid.py reanalysis --lat 12.6 --lon 43.3 --start 2024-01-11 --end 2024-01-13
    # Responses saved earlier (offline, no request):
    python3 tools/fetch_weather_grid.py convert --weather saved.json [--marine saved-marine.json] --kind forecast
    # Your own data: a table of measurements, a model's output, a made-up storm.
    python3 tools/fetch_weather_grid.py table --csv data.csv --kind observed --source "HMAS X deck log, Mar 2024" --licence "own data"
    # Scattered measurements (buoys, ship reports, telemetry) put onto a lattice:
    python3 tools/fetch_weather_grid.py table --csv buoys.csv --scattered --lat -10 --lon 132 --kind observed --source "..." --licence "..."
    # Check a file the way the runtime reads it:
    python3 tools/fetch_weather_grid.py --check FILE.json

Output: --out FILE, or by default
%USERPROFILE%\\AppData\\LocalLow\\Triassic Games\\Sea Power\\SEST\\weather-grids\\<name>-<kind>.json
(the folder the runtime lists at each mission start; the file whose lattice
holds the mission's map centre deepest inside it plays).

Every file says what kind of data it holds and where it came from:
  forecast        a weather model's forecast
  reanalysis      a model's reconstruction of past weather from measurements
  climatological  long-term normals for the place and season
  observed        measurements (the --scattered option says how they were gridded)
  synthetic       made up, for a scenario
The in-game forecast repeats the source and the kind.

Fetched data: Open-Meteo (https://open-meteo.com), as tools/fetch_live_weather.py
uses it: the forecast API, the historical archive (ERA5 reanalysis,
Copernicus/ECMWF) and the marine API (wave height). Open-Meteo's data is
CC BY 4.0 and its free API is for non-commercial use (Workshop permissions
and this free tier do not extend to commercial GSCO use). A lattice of
9 x 9 points is 81 locations a request; the tool asks for at most 100 at once.

A table (--csv) has a header line and one row per place and time:
  utc,lat,lon,wind_kt,wind_from_deg[,sea_state][,wave_m][,rain_mmh][,snow][,thunder][,vis_km][,cloud_pct][,gust_kt]
utc reads like 2028-03-10T06:00:00Z. Without --scattered the rows must fill
a regular lattice at regular times. With --scattered they may lie anywhere:
each lattice point takes the inverse-distance-squared mean of the rows of
its time step (wind as a vector), and a step without rows repeats the
nearest step that has some.

Mapping into the game's terms follows fetch_live_weather.py: sea_state is
the Beaufort force of the wind, raised to the force whose wave height the
measured waves reach; rain from 0.2 mm/h; snow when snowfall reaches
0.1 cm/h or a WMO snow code; thunder for WMO codes 95-99; fog under 1 km of
visibility (the runtime reads rain, fog and the eight wind points off the
numbers at each place and time it interpolates).
"""
import argparse
import csv
import datetime as dt
import json
import math
import os
import pathlib
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fetch_live_weather as live  # noqa: E402

FORMAT = "mno-weather-grid/1"
KINDS = ["forecast", "reanalysis", "climatological", "observed", "synthetic"]
LICENCE = live.LICENCE
MAX_SIDE, MAX_STEPS, MAX_VALUES = 400, 2000, 250000
REQUIRED = ["sea_state", "wind_kt", "wind_from_deg"]
OPTIONAL = ["rain_mmh", "snow", "thunder", "vis_km", "cloud_pct", "wave_m", "gust_kt"]
# Optional fields that may hold null where the source has no value (waves over land).
MAY_BE_NULL = {"vis_km", "cloud_pct", "wave_m", "gust_kt"}
LIMITS = {"sea_state": (0, 12), "wind_kt": (0, 250), "wind_from_deg": (0, 360), "rain_mmh": (0, 500), "snow": (0, 1), "thunder": (0, 1),
          "vis_km": (0, 200), "cloud_pct": (0, 100), "wave_m": (0, 30), "gust_kt": (0, 300)}
DECIMALS = {"sea_state": 0, "wind_kt": 1, "wind_from_deg": 0, "rain_mmh": 2, "snow": 0, "thunder": 0, "vis_km": 2, "cloud_pct": 0, "wave_m": 2, "gust_kt": 1}
CHUNK = 100


def lattice(lat, lon, span_deg, step_deg):
    """Rows (south to north) and columns (west to east) around a centre."""
    half = max(1, int(round(span_deg / 2.0 / step_deg)))
    lat0 = lat - half * step_deg
    lat0 = max(-90.0, min(90.0 - 2 * half * step_deg, lat0))
    lon0 = ((lon - half * step_deg + 180.0) % 360.0) - 180.0
    side = 2 * half + 1
    return round(lat0, 4), round(lon0, 4), side, side


def node(lat0, lon0, step_lat, step_lon, r, c):
    lon = lon0 + c * step_lon
    return round(lat0 + r * step_lat, 4), round(((lon + 180.0) % 360.0) - 180.0, 4)


def _value(series, i):
    if series is None or i >= len(series):
        return None
    v = series[i]
    return None if v is None else float(v)


def point_series(weather, marine=None):
    """One location's Open-Meteo hourly response (and optional marine
    response) as {time: values}. Times must be GMT, wind in knots."""
    h = weather.get("hourly") or {}
    times = h.get("time") or []
    units = weather.get("hourly_units") or {}
    for key in ("wind_speed_10m", "wind_gusts_10m"):
        if key in units and units[key] != "kn":
            raise ValueError(f"{key} is in {units[key]}, not knots: request wind_speed_unit=kn")
    waves = {}
    if marine:
        mh = marine.get("hourly") or {}
        for t, v in zip(mh.get("time") or [], mh.get("wave_height") or []):
            if v is not None:
                waves[t] = float(v)
    out = {}
    for i, t in enumerate(times):
        wind = _value(h.get("wind_speed_10m"), i)
        direction = _value(h.get("wind_direction_10m"), i)
        if wind is None or direction is None:
            continue
        precip = _value(h.get("precipitation"), i) or 0.0
        snowfall = _value(h.get("snowfall"), i) or 0.0
        code = _value(h.get("weather_code"), i)
        code = None if code is None else int(code)
        vis = _value(h.get("visibility"), i)
        wave = waves.get(t)
        thunder = code in live.THUNDER_CODES
        wet = precip >= 0.2 or thunder
        snow = wet and (snowfall >= 0.1 or code in live.SNOW_CODES)
        if vis is not None:
            vis_km = min(vis / 1000.0, 100.0)
            if code in live.FOG_CODES:
                vis_km = min(vis_km, 0.5)
        else:
            vis_km = 0.5 if code in live.FOG_CODES else None
        out[live._utc(t)] = {
            "sea_state": live.sea_state(wind, wave),
            "wind_kt": wind,
            "wind_from_deg": direction % 360.0,
            # A thunderstorm with no measurable rain in the hour still rains where it stands.
            "rain_mmh": 0.0 if snow or not wet else max(precip, 0.5),
            "snow": 1.0 if snow else 0.0,
            "thunder": 1.0 if thunder else 0.0,
            "vis_km": vis_km,
            "cloud_pct": _value(h.get("cloud_cover"), i),
            "wave_m": wave,
            "gust_kt": _value(h.get("wind_gusts_10m"), i),
        }
    return out


def build(series, rows, cols):
    """Point series in row-major order (south-west first) into field arrays
    on the hours every point has, one hour apart from the first."""
    if len(series) != rows * cols:
        raise ValueError(f"{len(series)} locations for a {rows} x {cols} lattice")
    common = None
    for s in series:
        common = set(s) if common is None else common & set(s)
    times = sorted(common or [], key=live._parse)
    run = []
    for t in times:
        if run and live._parse(t) != live._parse(run[-1]) + dt.timedelta(hours=1):
            break
        run.append(t)
    run = run[:max(1, min(MAX_STEPS, MAX_VALUES // (rows * cols)))]
    if not run:
        raise ValueError("the responses share no hours")
    fields = {k: [] for k in REQUIRED + OPTIONAL}
    for t in run:
        for s in series:
            for k in fields:
                fields[k].append(s[t][k])
    return run[0], 60, len(run), tidy(fields)


def tidy(fields):
    """Round, and leave out an optional field no point has a value for; a
    field that may not hold null gets 0 where a value is missing."""
    out = {}
    for k, values in fields.items():
        if all(v is None for v in values):
            if k in REQUIRED:
                raise ValueError(f"no {k} values")
            continue
        d = DECIMALS[k]
        if k not in MAY_BE_NULL:
            values = [0.0 if v is None else v for v in values]
        if k == "vis_km" and any(v is None for v in values):
            # Some hours know only a fog code: clear elsewhere.
            values = [30.0 if v is None else v for v in values]
        out[k] = [None if v is None else (int(round(v)) if d == 0 else round(v, d)) for v in values]
        if k == "wind_from_deg":
            out[k] = [v % 360 for v in out[k]]
    return out


def document(kind, source, licence, name, lat0, lon0, dlat, dlon, rows, cols, start_utc, step_minutes, steps, fields, retrieved=None):
    doc = {
        "format": FORMAT, "kind": kind, "source": source, "licence": licence, "name": name or "",
        "lat0": lat0, "lon0": lon0, "dlat": dlat, "dlon": dlon, "rows": rows, "cols": cols,
        "start_utc": start_utc, "step_minutes": step_minutes, "steps": steps,
    }
    if retrieved is not None:
        doc["retrieved_utc"] = retrieved.strftime("%Y-%m-%dT%H:%M:%SZ")
    doc["fields"] = fields
    return doc


def check(doc):
    """The runtime's rules (WeatherGrid.Parse); a list of problems, empty when the file is accepted."""
    p = []
    req = {"format", "kind", "source", "licence", "lat0", "lon0", "dlat", "dlon", "rows", "cols", "start_utc", "step_minutes", "steps", "fields"}
    missing = req - set(doc)
    if missing:
        return [f"missing {', '.join(sorted(missing))}"]
    if doc["format"] != FORMAT:
        p.append("format")
    if doc["kind"] not in KINDS:
        p.append("kind must be one of " + ", ".join(KINDS))
    if not str(doc["source"]).strip():
        p.append("source must say where the data came from")
    if not isinstance(doc["licence"], str):
        p.append("licence")
    if not (-90 <= doc["lat0"] <= 90 and -180 <= doc["lon0"] <= 180):
        p.append("lat0/lon0")
    if not (0.01 <= doc["dlat"] <= 10 and 0.01 <= doc["dlon"] <= 10):
        p.append("dlat/dlon")
    rows, cols, steps = doc["rows"], doc["cols"], doc["steps"]
    if not (isinstance(rows, int) and isinstance(cols, int) and isinstance(steps, int) and 2 <= rows <= MAX_SIDE and 2 <= cols <= MAX_SIDE and 1 <= steps <= MAX_STEPS):
        return p + ["rows/cols/steps"]
    if doc["lat0"] + doc["dlat"] * (rows - 1) > 90 + 1e-9:
        p.append("the rows run past 90 north")
    if doc["dlon"] * (cols - 1) > 360:
        p.append("the columns run more than once round the globe")
    if not (5 <= doc["step_minutes"] <= 1440):
        p.append("step_minutes")
    n = rows * cols * steps
    if n > MAX_VALUES:
        p.append(f"steps x rows x cols is {n}, more than {MAX_VALUES}")
    try:
        live._parse(doc["start_utc"])
        if "retrieved_utc" in doc:
            live._parse(doc["retrieved_utc"])
    except ValueError:
        p.append("start_utc/retrieved_utc must read like 2026-12-18T06:00:00Z")
    fields = doc["fields"]
    for k in REQUIRED:
        if k not in fields:
            p.append(f"fields.{k} missing")
    for k, values in fields.items():
        if k not in LIMITS:
            continue
        if len(values) != n:
            p.append(f"fields.{k} holds {len(values)} values, the grid needs {n}")
            continue
        lo, hi = LIMITS[k]
        for i, v in enumerate(values):
            if v is None:
                if k not in MAY_BE_NULL:
                    p.append(f"fields.{k} value {i + 1} is null")
                    break
            elif isinstance(v, bool) or not isinstance(v, (int, float)) or not (lo <= v <= hi):
                p.append(f"fields.{k} value {i + 1} must be a number from {lo} to {hi}")
                break
    return p


def dumps(doc):
    """One field a line: readable in a diff, quick to read in the game."""
    head = {k: v for k, v in doc.items() if k != "fields"}
    text = json.dumps(head, indent=1)[:-2] + ',\n "fields": {\n'
    lines = []
    for k, values in doc["fields"].items():
        lines.append('  "' + k + '": ' + json.dumps(values, separators=(",", ":")))
    return text + ",\n".join(lines) + "\n }\n}\n"


def out_for(out, name, kind):
    """--out may name a file or an existing folder; none means the game's folder."""
    default = default_out(name, kind)
    if not out:
        return default
    out = pathlib.Path(out)
    return out / pathlib.Path(default).name if out.is_dir() else out


def default_out(name, kind):
    home = os.environ.get("USERPROFILE") or str(pathlib.Path.home())
    slug = re.sub(r"[^a-z0-9]+", "-", (name or "area").lower()).strip("-") or "area"
    return pathlib.Path(home, "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "weather-grids", f"{slug}-{kind}.json")


def write(doc, out):
    problems = check(doc)
    if problems:
        raise SystemExit("not written, the runtime would reject it: " + "; ".join(problems))
    out = pathlib.Path(out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(dumps(doc), encoding="utf-8")
    end = live._parse(doc["start_utc"]) + dt.timedelta(minutes=doc["step_minutes"] * (doc["steps"] - 1))
    print(f"{out}: {doc['rows']} x {doc['cols']} points every {doc['dlat']} x {doc['dlon']} deg, {doc['steps']} steps of {doc['step_minutes']} min "
          f"{doc['start_utc']} to {end.strftime('%Y-%m-%dT%H:%M:%SZ')}, {doc['kind']}, {doc['source']}")


def fetch(kind, points, days=3, start=None, end=None, get=None):
    """Open-Meteo for every lattice point, at most CHUNK locations a
    request. Returns the weather responses and the marine ones (None when
    the marine API has nothing for the area)."""
    get = get or live._get
    weather, marine = [], []
    waves = True
    for i in range(0, len(points), CHUNK):
        part = points[i:i + CHUNK]
        base = {"latitude": ",".join(f"{la:.4f}" for la, _ in part), "longitude": ",".join(f"{lo:.4f}" for _, lo in part), "timezone": "GMT", "wind_speed_unit": "kn"}
        if kind == "forecast":
            w = get(live.ENDPOINTS["forecast"], dict(base, hourly=",".join(live.HOURLY), forecast_days=days))
            mq = dict(base, hourly="wave_height", forecast_days=min(days, 16))
        else:
            hourly = [v for v in live.HOURLY if v != "visibility"]
            w = get(live.ENDPOINTS["reanalysis"], dict(base, hourly=",".join(hourly), start_date=start, end_date=end))
            mq = dict(base, hourly="wave_height", start_date=start, end_date=end)
        w = w if isinstance(w, list) else [w]
        if len(w) != len(part):
            raise SystemExit(f"Open-Meteo answered {len(w)} locations for {len(part)} asked")
        weather.extend(w)
        if waves:
            try:
                m = get(live.ENDPOINTS["marine"], mq)
                m = m if isinstance(m, list) else [m]
                if len(m) != len(part):
                    raise ValueError("marine locations")
                marine.extend(m)
            except (SystemExit, ValueError) as e:
                print(f"no wave heights (the sea state comes from the wind alone): {e}", file=sys.stderr)
                waves = False
    return weather, (marine if waves else None)


def from_responses(weather, marine, rows, cols):
    if marine is not None and len(marine) != len(weather):
        raise ValueError("the marine responses do not match the weather responses")
    series = [point_series(w, marine[i] if marine else None) for i, w in enumerate(weather)]
    return build(series, rows, cols)


def _spacing(values, what):
    values = sorted(set(values))
    if len(values) < 2:
        raise SystemExit(f"the table needs at least two different {what}")
    step = values[1] - values[0]
    for a, b in zip(values, values[1:]):
        if abs((b - a) - step) > 1e-6 * max(1.0, abs(step)):
            raise SystemExit(f"the table's {what} are not evenly spaced ({a}, {b}); use --scattered for measurements that lie anywhere")
    return values, step


def read_table(path):
    rows = []
    with open(path, newline="", encoding="utf-8-sig") as f:
        reader = csv.DictReader(f)
        names = [n.strip() for n in (reader.fieldnames or [])]
        for need in ("utc", "lat", "lon", "wind_kt", "wind_from_deg"):
            if need not in names:
                raise SystemExit(f"{path}: no {need} column")
        for n, raw in enumerate(reader, start=2):
            row = {(k or "").strip(): (v or "").strip() for k, v in raw.items()}
            try:
                r = {"utc": live._parse(row["utc"]), "lat": float(row["lat"]), "lon": float(row["lon"])}
                for k in REQUIRED + OPTIONAL:
                    if k in row and row[k] != "":
                        r[k] = float(row[k])
            except ValueError as e:
                raise SystemExit(f"{path} line {n}: {e}")
            if "wind_kt" not in r or "wind_from_deg" not in r:
                raise SystemExit(f"{path} line {n}: wind_kt and wind_from_deg are needed in every row")
            rows.append(r)
    if not rows:
        raise SystemExit(f"{path}: no rows")
    return rows


def _fill(r):
    """A row's values, the sea state worked out when the table has none."""
    v = {k: r.get(k) for k in REQUIRED + OPTIONAL}
    if v["sea_state"] is None:
        v["sea_state"] = live.sea_state(v["wind_kt"], v["wave_m"])
    return v


def table_regular(rows):
    lats, dlat = _spacing([r["lat"] for r in rows], "latitudes")
    lons, dlon = _spacing([r["lon"] for r in rows], "longitudes")
    times = sorted(set(r["utc"] for r in rows))
    step = 60.0
    if len(times) > 1:
        step = (times[1] - times[0]).total_seconds() / 60.0
        for a, b in zip(times, times[1:]):
            if abs((b - a).total_seconds() / 60.0 - step) > 1e-6:
                raise SystemExit("the table's times are not evenly spaced; use --scattered")
    at = {(r["utc"], round(r["lat"], 6), round(r["lon"], 6)): r for r in rows}
    fields = {k: [] for k in REQUIRED + OPTIONAL}
    for t in times:
        for la in lats:
            for lo in lons:
                r = at.get((t, round(la, 6), round(lo, 6)))
                if r is None:
                    raise SystemExit(f"the table has no row for {la}, {lo} at {t:%Y-%m-%dT%H:%M:%SZ}; use --scattered for measurements that lie anywhere")
                for k, v in _fill(r).items():
                    fields[k].append(v)
    return lats[0], lons[0], dlat, dlon, len(lats), len(lons), times[0], step, len(times), tidy(fields)


def _nm(lat1, lon1, lat2, lon2):
    r = math.pi / 180
    dlon = ((lon2 - lon1 + 180) % 360) - 180
    x = dlon * math.cos((lat1 + lat2) / 2 * r) * 60
    y = (lat2 - lat1) * 60
    return math.hypot(x, y)


def table_scattered(rows, lat, lon, span_deg, step_deg, step_minutes):
    lat0, lon0, nrows, ncols = lattice(lat, lon, span_deg, step_deg)
    # Steps on the clock's own marks (06:00, 07:00 ...), from the one nearest the first row.
    def mark(t):
        day = dt.datetime(t.year, t.month, t.day)
        return day + dt.timedelta(minutes=round((t - day).total_seconds() / 60.0 / step_minutes) * step_minutes)
    first = mark(min(r["utc"] for r in rows))
    last = mark(max(r["utc"] for r in rows))
    steps = int(round((last - first).total_seconds() / (step_minutes * 60))) + 1
    steps = max(1, min(steps, MAX_STEPS, MAX_VALUES // (nrows * ncols)))
    bins = [[] for _ in range(steps)]
    for r in rows:
        i = int(round((r["utc"] - first).total_seconds() / (step_minutes * 60)))
        if 0 <= i < steps:
            bins[i].append(_fill(dict(r)) | {"lat": r["lat"], "lon": r["lon"]})
    have = [i for i, b in enumerate(bins) if b]
    if not have:
        raise SystemExit("no measurements fall on the lattice's time steps")
    fields = {k: [] for k in REQUIRED + OPTIONAL}
    for s in range(steps):
        obs = bins[min(have, key=lambda i: abs(i - s))]
        for r in range(nrows):
            for c in range(ncols):
                la, lo = node(lat0, lon0, step_deg, step_deg, r, c)
                weights = [1.0 / max(0.25, _nm(la, lo, o["lat"], o["lon"])) ** 2 for o in obs]
                total = sum(weights)
                east = sum(w * o["wind_kt"] * math.sin(math.radians(o["wind_from_deg"])) for w, o in zip(weights, obs)) / total
                north = sum(w * o["wind_kt"] * math.cos(math.radians(o["wind_from_deg"])) for w, o in zip(weights, obs)) / total
                for k in fields:
                    if k == "wind_kt":
                        fields[k].append(math.hypot(east, north))
                    elif k == "wind_from_deg":
                        fields[k].append(math.degrees(math.atan2(east, north)) % 360.0)
                    else:
                        known = [(w, o[k]) for w, o in zip(weights, obs) if o.get(k) is not None]
                        fields[k].append(sum(w * v for w, v in known) / sum(w for w, _ in known) if known else None)
    # Snow and thunder are yes or no at a point: the nearer measurements decide.
    for k in ("snow", "thunder"):
        fields[k] = [None if v is None else (1.0 if v >= 0.5 else 0.0) for v in fields[k]]
    return lat0, lon0, step_deg, step_deg, nrows, ncols, first, step_minutes, steps, tidy(fields)


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--check", metavar="FILE", help="check a data set and exit")
    sub = ap.add_subparsers(dest="mode")
    for mode in ("forecast", "reanalysis", "convert", "table"):
        s = sub.add_parser(mode)
        s.add_argument("--lat", type=float)
        s.add_argument("--lon", type=float)
        s.add_argument("--mission", help="a mission .ini: centre and name from it")
        s.add_argument("--name", default=None)
        s.add_argument("--span-deg", type=float, default=4.0, help="the lattice's width and height in degrees (default 4: 120 nm each way north and south)")
        s.add_argument("--step-deg", type=float, default=0.5, help="degrees between lattice points (default 0.5)")
        s.add_argument("--out")
        if mode == "forecast":
            s.add_argument("--days", type=int, default=3, help="1-16 (default 3)")
        if mode == "reanalysis":
            s.add_argument("--start", required=True, help="YYYY-MM-DD")
            s.add_argument("--end", required=True, help="YYYY-MM-DD (at most 31 days after start)")
        if mode == "convert":
            s.add_argument("--weather", required=True, help="saved Open-Meteo forecast or archive responses for the lattice's points, south-west first, row by row")
            s.add_argument("--marine", help="saved marine responses for the same points and hours")
            s.add_argument("--kind", choices=("forecast", "reanalysis"), default="forecast")
        if mode == "table":
            s.add_argument("--csv", required=True)
            s.add_argument("--kind", choices=KINDS, required=True, help="what the data is")
            s.add_argument("--source", required=True, help="where the data came from (shown in the in-game forecast)")
            s.add_argument("--licence", required=True, help="the data's licence or terms")
            s.add_argument("--scattered", action="store_true", help="rows lie anywhere: put them onto a lattice around --lat/--lon (or --mission)")
            s.add_argument("--step-minutes", type=int, default=60, help="with --scattered: minutes between time steps (default 60)")
    a = ap.parse_args(argv)
    if a.check:
        doc = json.loads(pathlib.Path(a.check).read_text(encoding="utf-8-sig"))
        problems = check(doc)
        print("ok" if not problems else "\n".join(problems))
        return 0 if not problems else 1
    if not a.mode:
        ap.error("forecast, reanalysis, convert, table or --check")
    name = a.name
    lat = lon = None
    if a.mission:
        lat, lon, mname = live.mission_centre(a.mission)
        name = name or mname
    elif a.lat is not None and a.lon is not None:
        lat, lon = a.lat, a.lon
    now = dt.datetime.now(dt.timezone.utc).replace(microsecond=0)

    if a.mode == "table":
        rows = read_table(a.csv)
        if a.scattered:
            if lat is None:
                ap.error("--scattered needs --lat and --lon, or --mission")
            if not 5 <= a.step_minutes <= 1440:
                ap.error("--step-minutes 5 to 1440")
            lat0, lon0, dlat, dlon, nrows, ncols, start, step, steps, fields = table_scattered(rows, lat, lon, a.span_deg, a.step_deg, a.step_minutes)
            source = f"{a.source} (gridded from {len(rows)} rows by inverse distance)"
        else:
            lat0, lon0, dlat, dlon, nrows, ncols, start, step, steps, fields = table_regular(rows)
            source = a.source
        doc = document(a.kind, source, a.licence, name, round(lat0, 4), round(lon0, 4), round(dlat, 4), round(dlon, 4), nrows, ncols,
                       start.strftime("%Y-%m-%dT%H:%M:%SZ"), step, steps, fields, now)
        write(doc, out_for(a.out, name or pathlib.Path(a.csv).stem, a.kind))
        return 0

    if lat is None:
        ap.error("--lat and --lon, or --mission")
    if not (0.05 <= a.step_deg <= 5 and a.step_deg <= a.span_deg <= 60):
        ap.error("--step-deg 0.05 to 5, --span-deg from the step to 60")
    lat0, lon0, nrows, ncols = lattice(lat, lon, a.span_deg, a.step_deg)
    if nrows * ncols > 1000:
        ap.error(f"{nrows} x {ncols} points is more than 1,000 locations: use a larger --step-deg or a smaller --span-deg")
    points = [node(lat0, lon0, a.step_deg, a.step_deg, r, c) for r in range(nrows) for c in range(ncols)]
    if a.mode == "convert":
        w = json.loads(pathlib.Path(a.weather).read_text(encoding="utf-8"))
        m = json.loads(pathlib.Path(a.marine).read_text(encoding="utf-8")) if a.marine else None
        w = w if isinstance(w, list) else [w]
        m = m if m is None or isinstance(m, list) else [m]
        kind = a.kind
    elif a.mode == "forecast":
        if not 1 <= a.days <= 16:
            ap.error("--days 1 to 16")
        w, m = fetch("forecast", points, days=a.days)
        kind = "forecast"
    else:
        s, e = (dt.date.fromisoformat(x) for x in (a.start, a.end))
        if not (0 <= (e - s).days <= 31):
            ap.error("--end 0 to 31 days after --start")
        w, m = fetch("reanalysis", points, start=a.start, end=a.end)
        kind = "reanalysis"
    try:
        start, step, steps, fields = from_responses(w, m, nrows, ncols)
    except ValueError as e:
        raise SystemExit(str(e))
    source = "Open-Meteo " + ("historical weather (ERA5 reanalysis)" if kind == "reanalysis" else "forecast") + (" + marine waves" if m else "")
    doc = document(kind, source, LICENCE, name, lat0, lon0, a.step_deg, a.step_deg, nrows, ncols, start, step, steps, fields, now)
    write(doc, out_for(a.out, name, kind))
    return 0


if __name__ == "__main__":
    sys.exit(main())
