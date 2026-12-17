#!/usr/bin/env python3
"""Published figures for MNO's most-used units, next to the values the game loads.

The reference sheet answers one question per unit and figure: does the unit
the game assembles (every mod layer, as integration/common/effective_ini.py
reads it) match what the navy, air force or maker published? The published
figures come from the infobox and specifications section of each unit's
English Wikipedia article, which cite those primary sources; every row keeps
the article's permanent link (revision id), so a reviewer reads exactly the
text the comparison used.

    python3 integration/references/build_unit_references.py fetch
        reads units.tsv, downloads each article's wikitext (one request every
        few seconds, as Wikimedia asks of automated clients) and keeps only the
        specification fields in extracts.json. Needs the network.

    python3 integration/references/build_unit_references.py
        offline: compares extracts.json with the effective unit files and
        writes UNIT-REFERENCES.csv and REVIEW.md. Nothing in the game files
        changes; a flagged figure is a question for the unit's owner, not a fix.

Only short factual extracts are stored (figures are facts; the article text
stays on Wikipedia under CC BY-SA 4.0, credited by its link).
"""
import csv
import datetime as dt
import json
import re
import sys
import time
import urllib.parse
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "integration"))

UNITS = HERE / "units.tsv"
EXTRACTS = HERE / "extracts.json"
SHEET = HERE / "UNIT-REFERENCES.csv"
REVIEW = HERE / "REVIEW.md"
CACHE = Path.home() / ".cache" / "sest-unit-references"  # raw wikitext, outside the repository
UA = "SESTUnitReferences/1.0 (https://github.com/SEST-HOBBY/Seapower-mods; offline game-mod reference sheet)"
GAP = 3.0

VESSEL_KEYS = ("displacement", "length", "beam", "draft", "draught", "speed", "range",
               "complement", "endurance", "test depth")
AIRCRAFT_KEYS = ("length m", "length ft", "span m", "span ft", "rot dia m", "rot dia ft",
                 "empty weight kg", "empty weight lb", "gross weight kg", "gross weight lb",
                 "max takeoff weight kg", "max takeoff weight lb", "fuel capacity",
                 "max speed kmh", "max speed kn", "max speed kts", "max speed mph", "max speed mach",
                 "max speed note", "cruise speed kmh", "cruise speed kn", "cruise speed kts",
                 "range km", "range nmi", "range miles", "combat range km", "combat range nmi",
                 "combat range miles", "ferry range km", "ferry range nmi", "ferry range miles",
                 "endurance", "ceiling m", "ceiling ft", "g limits", "climb rate ms")


def units():
    rows = []
    for line in UNITS.read_text(encoding="utf-8").splitlines():
        if not line.strip() or line.startswith("#") or line.startswith("unit_id\t"):
            continue
        uid, kind, article, variant = (line.split("\t") + [""])[:4]
        rows.append({"unit_id": uid, "kind": kind, "article": article, "variant": variant})
    return rows


# ---------------------------------------------------------------- fetch

def http(url):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    for wait in (5, 15, 45, 90):
        try:
            with urllib.request.urlopen(req, timeout=30) as r:
                return r.read().decode("utf-8")
        except urllib.error.HTTPError as e:
            if e.code not in (429, 503):
                raise
            time.sleep(wait)
    raise SystemExit(f"{url}: still rate-limited after four tries")


def clean(value):
    value = re.sub(r"<!--.*?-->", "", value, flags=re.S)
    value = re.sub(r"<ref[^>]*/>", "", value)
    value = re.sub(r"<ref[^>]*>.*?</ref>", "", value, flags=re.S)
    value = re.sub(r"\{\{(?:efn|sfn|refn|r|citation needed|cn)\b[^{}]*\}\}", "", value, flags=re.I)
    value = re.sub(r"<br\s*/?>", "; ", value)
    value = re.sub(r"\[\[(?:[^|\]]*\|)?([^\]]*)\]\]", r"\1", value)
    value = re.sub(r"'{2,}", "", value)
    value = value.replace("&nbsp;", " ").replace("&ndash;", "-").replace("&mdash;", "-")
    return re.sub(r"\s+", " ", value).strip(" ;*")


SPEC_TEMPLATES = re.compile(r"^(aircraft specs|infobox ship characteristics|infobox ship class overview"
                            r"|infobox ship|infobox weapon|infobox aircraft)", re.I)


def templates(wikitext):
    """(name, body) of every template, nested ones included."""
    stack, out = [], []
    i = 0
    while i < len(wikitext) - 1:
        two = wikitext[i:i + 2]
        if two == "{{":
            stack.append(i)
            i += 2
        elif two == "}}" and stack:
            a = stack.pop()
            body = wikitext[a + 2:i]
            out.append((body.split("|", 1)[0].strip(), body))
            i += 2
        else:
            i += 1
    return out


def params(body):
    """Top-level |name=value pairs of one template body."""
    parts, depth, link, cur = [], 0, 0, []
    i = 0
    while i < len(body):
        two = body[i:i + 2]
        if two == "{{":
            depth += 1; cur.append(two); i += 2; continue  # noqa: E702
        if two == "}}":
            depth -= 1; cur.append(two); i += 2; continue  # noqa: E702
        if two == "[[":
            link += 1; cur.append(two); i += 2; continue  # noqa: E702
        if two == "]]":
            link -= 1; cur.append(two); i += 2; continue  # noqa: E702
        if body[i] == "|" and depth == 0 and link == 0:
            parts.append("".join(cur)); cur = []; i += 1; continue  # noqa: E702
        cur.append(body[i]); i += 1  # noqa: E702
    parts.append("".join(cur))
    out = []
    for part in parts[1:]:
        if "=" in part:
            k, v = part.split("=", 1)
            out.append((k.strip(), v))
    return out


def fields(wikitext, keys):
    """{key: [values]} for infobox / {{Aircraft specs}} parameters named in keys."""
    out = {}
    text = re.sub(r"<!--.*?-->", "", wikitext, flags=re.S)
    for name, body in templates(text):
        if not SPEC_TEMPLATES.match(name):
            continue
        for k, v in params(body):
            key = re.sub(r"^ship\s+", "", k.lower()).strip()
            if key in keys:
                v = clean(v)
                if v:
                    out.setdefault(key, []).append(v)
    return out


def latest(art):
    """(title, revision id, ISO time) of the article's current revision, following one redirect.

    Read from the plain history page: the REST and action APIs answer 429 to shared cloud
    addresses, the ordinary page views do not."""
    q = urllib.parse.quote(art, safe="")
    text = http(f"https://en.wikipedia.org/w/index.php?title={q}&action=raw")
    time.sleep(GAP)
    m = re.match(r"\s*#REDIRECT\s*\[\[([^\]|#]+)", text, flags=re.I)
    if m:
        art = m.group(1).strip().replace(" ", "_")
        q = urllib.parse.quote(art, safe="")
    page = http(f"https://en.wikipedia.org/w/index.php?title={q}&action=history&limit=1")
    time.sleep(GAP)
    rev = re.search(r'data-mw-revid="(\d+)"', page)
    when = re.search(r'mw-changeslist-date"[^>]*>([^<]+)<', page)
    if not rev:
        raise SystemExit(f"{art}: no revision id on the history page")
    stamp = dt.datetime.strptime(when.group(1), "%H:%M, %d %B %Y").isoformat() + "Z" if when else ""
    return art.replace("_", " "), int(rev.group(1)), stamp


def fetch():
    today = dt.date.today().isoformat()
    old = json.loads(EXTRACTS.read_text(encoding="utf-8")) if EXTRACTS.is_file() else {}
    out = {}
    for u in units():
        art = u["article"]
        if art in out:
            continue
        title, rev, stamp = latest(art)
        if art in old and old[art]["revision"] == rev and not (CACHE / f"{urllib.parse.quote(title.replace(' ', '_'), safe='')}.{rev}.wiki").is_file():
            out[art] = old[art]
            continue
        q = urllib.parse.quote(title.replace(" ", "_"), safe="")
        cached = CACHE / f"{q}.{rev}.wiki"
        if cached.is_file():
            text = cached.read_text(encoding="utf-8")
        else:
            text = http(f"https://en.wikipedia.org/w/index.php?title={q}&action=raw&oldid={rev}")
            time.sleep(GAP)
            CACHE.mkdir(parents=True, exist_ok=True)
            cached.write_text(text, encoding="utf-8")
        keys = VESSEL_KEYS if u["kind"] == "vessel" else AIRCRAFT_KEYS
        out[art] = {"title": title, "revision": rev, "revision_time": stamp, "retrieved": today,
                    "permalink": f"https://en.wikipedia.org/w/index.php?title={q}&oldid={rev}",
                    "fields": fields(text, keys)}
        print(f"{art}: rev {rev}, {len(out[art]['fields'])} fields", flush=True)
        EXTRACTS.write_text(json.dumps(out, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    EXTRACTS.write_text(json.dumps(out, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")


# ---------------------------------------------------------------- compare

def expand_convert(s):
    """{{convert|170|m|...}} -> '170 m'; {{convert|28|to|30|kn}} -> '28 to 30 kn'."""
    def rep(m):
        parts = [p.strip() for p in m.group(1).split("|")]
        keep = []
        for p in parts:
            if "=" in p:
                break
            keep.append(p)
        if len(keep) >= 4 and keep[1] in ("-", "to", "–", "and", "x", "×"):
            return f"{keep[0]} {keep[1]} {keep[2]} {keep[3]}"
        return " ".join(keep[:2])
    return re.sub(r"\{\{(?:convert|cvt)\|([^{}]*)\}\}", rep, s, flags=re.I)


NUM = r"(\d{1,3}(?:,\d{3})+|\d+(?:\.\d+)?)"


def numbers(s, units_rx):
    s = expand_convert(s)
    return [float(m.group(1).replace(",", "")) for m in re.finditer(NUM + r"\s*(?:" + units_rx + r")\b", s, flags=re.I)]


def first(vals):
    return vals[0] if vals else None


def published(u, f):
    """{figure: (value, unit, raw text)} for one unit."""
    g = lambda k: " | ".join(f.get(k, []))  # noqa: E731
    one = lambda k, rx=r"": first(numbers(g(k), rx))  # noqa: E731
    out = {}
    if u["kind"] == "vessel":
        L = numbers(g("length"), r"m|metres|meters")
        if L:
            out["length_m"] = (max(L), "m", g("length"))
        B = numbers(g("beam"), r"m|metres|meters")
        if B:
            out["beam_m"] = (max(B), "m", g("beam"))
        D = numbers(g("displacement"), r"t|tons|tonnes|long tons|LT|tonnes full load")
        if D:
            out["displacement_t"] = (max(D), "t (largest figure, normally full load or submerged)", g("displacement"))
        S = numbers(g("speed"), r"kn|knots|kt")
        if S:
            out["max_speed_kn"] = (max(S), "kn", g("speed"))
        return out
    speed_text = "; ".join(x for x in (g("max speed kts"), g("max speed kn"), g("max speed kmh"), g("max speed mph"),
                                       g("max speed mach"), g("max speed note")) if x)
    sea = re.search(NUM + r"\s*(?:kn|knots|kt|kts)\b[^;|]{0,40}?sea level", expand_convert(speed_text), flags=re.I)
    if sea:
        out["max_speed_kn"] = (float(sea.group(1).replace(",", "")), "kn at sea level", speed_text)
    else:
        kn = one("max speed kts") or one("max speed kn")
        if kn is None and one("max speed kmh"):
            kn = one("max speed kmh") / 1.852
        if kn is None and one("max speed mph"):
            kn = one("max speed mph") * 0.868976
        if kn:
            out["max_speed_kn"] = (round(kn), "kn (altitude not given)", speed_text)
    ceil = one("ceiling ft") or (one("ceiling m") or 0) * 3.28084
    if ceil:
        out["ceiling_ft"] = (round(ceil), "ft", g("ceiling ft") or g("ceiling m"))
    if not (f.get("rot dia m") or f.get("rot dia ft")):
        span = one("span m") or (one("span ft") or 0) * 0.3048
        if span:
            out["span_m"] = (round(span, 2), "m", g("span m") or g("span ft"))
    empty = one("empty weight kg") or (one("empty weight lb") or 0) * 0.453592
    if empty:
        out["empty_kg"] = (round(empty), "kg", g("empty weight kg") or g("empty weight lb"))
    fuel = numbers(g("fuel capacity"), r"kg")
    fuel_lb = numbers(g("fuel capacity"), r"lb|lbs|pounds")
    if fuel or fuel_lb:
        out["fuel_kg"] = (round(fuel[0] if fuel else fuel_lb[0] * 0.453592), "kg (internal, first figure)", g("fuel capacity"))
    mtow = one("max takeoff weight kg") or (one("max takeoff weight lb") or 0) * 0.453592
    if mtow:
        out["empty_plus_fuel_kg"] = (round(mtow), "kg maximum take-off weight (the sum must stay below it)",
                                     g("max takeoff weight kg") or g("max takeoff weight lb"))
    rng = one("range km") or (one("range nmi") or 0) * 1.852 or (one("range miles") or 0) * 1.609344
    if rng:
        out["range_km"] = (round(rng), "km", g("range km") or g("range nmi") or g("range miles"))
    return out


def game_values(u):
    from common.effective_ini import effective
    for folder in (("aircraft",) if u["kind"] == "aircraft" else ("vessels", "submarines")):
        e = effective(f"{folder}/{u['unit_id']}.ini")
        if e:
            break
    else:
        return None, {}, {}

    where = {}

    def num(sec, key):
        v = e.get(sec, key)
        if v is None:
            for s in e.order:
                v = e.get(s, key)
                if v is not None:
                    sec = s
                    break
        if v is not None:
            where[key] = (sec, key)
        try:
            return float(re.split(r"[ ,\t]", str(v).strip())[0]) if v is not None else None
        except ValueError:
            return None
    vals = {}
    if u["kind"] == "vessel":
        vals = {"length_m": num("General", "Length"), "beam_m": num("General", "Beam"),
                "displacement_t": num("Physics", "Displacement"),
                "max_speed_kn": num("Physics", "MaxForwardVelocity")}
    else:
        rng = None
        cruise = e.get("Performance", "SpeedAndRange_Cruise")
        if cruise and "," in cruise:
            try:
                r = float(cruise.split(",")[1].split()[0])
                rng = r if (e.get("Performance", "RangeUnits") or "").strip().lower().startswith("km") else r * 1.852
            except ValueError:
                pass
        vals = {"max_speed_kn": num("Performance", "MaxSpeedAtSeaLevel"), "ceiling_ft": num("Performance", "Ceiling"),
                "span_m": num("FlightModel", "WingSpan"), "empty_kg": num("FlightModel", "EmptyMass"),
                "fuel_kg": num("FlightModel", "MaxFuel"), "range_km": round(rng) if rng else None}
        if vals["empty_kg"] and vals["fuel_kg"]:
            vals["empty_plus_fuel_kg"] = round(vals["empty_kg"] + vals["fuel_kg"])
        if rng:
            where["SpeedAndRange_Cruise"] = ("Performance", "SpeedAndRange_Cruise")
    key_of = {"length_m": "Length", "beam_m": "Beam", "displacement_t": "Displacement",
              "max_speed_kn": "MaxForwardVelocity" if u["kind"] == "vessel" else "MaxSpeedAtSeaLevel",
              "ceiling_ft": "Ceiling", "span_m": "WingSpan", "empty_kg": "EmptyMass", "fuel_kg": "MaxFuel",
              "range_km": "SpeedAndRange_Cruise", "empty_plus_fuel_kg": "EmptyMass"}
    return e, vals, {fig: where.get(k) for fig, k in key_of.items()}


GAME_KEY = {"length_m": "[General] Length", "beam_m": "[General] Beam", "displacement_t": "[Physics] Displacement",
            "max_speed_kn": "[Physics] MaxForwardVelocity", "ceiling_ft": "Ceiling", "span_m": "WingSpan",
            "empty_kg": "EmptyMass", "fuel_kg": "MaxFuel", "range_km": "SpeedAndRange_Cruise range",
            "empty_plus_fuel_kg": "EmptyMass + MaxFuel"}
TOLERANCE = {"length_m": 0.05, "beam_m": 0.05, "displacement_t": 0.15, "max_speed_kn": 0.08,
             "ceiling_ft": 0.10, "span_m": 0.05, "empty_kg": 0.10, "fuel_kg": 0.10, "range_km": 0.25,
             "empty_plus_fuel_kg": 0.0}
NOTE = {
    ("aircraft", "max_speed_kn"): "published maximum is usually at altitude; the game key is the sea-level maximum",
    ("aircraft", "range_km"): "published range may be ferry or with external fuel; the game's cruise range is clean internal fuel",
    ("aircraft", "empty_plus_fuel_kg"): "empty mass plus full internal fuel; above the maximum take-off weight leaves no payload",
    ("vessel", "displacement_t"): "largest published figure: full load, or submerged where given",
    ("vessel", "max_speed_kn"): "largest published figure: submerged where given; navies often publish only a floor (\"30+ knots\")",
}


def report():
    ex = json.loads(EXTRACTS.read_text(encoding="utf-8"))
    rows, flagged = [], []
    for u in units():
        a = ex.get(u["article"])
        if not a:
            continue
        e, game, where = game_values(u)
        pub = published(u, a["fields"])
        for fig in GAME_KEY:
            if fig not in pub and (fig not in game or game[fig] is None):
                continue
            pv, punit, raw = pub.get(fig, (None, "", ""))
            gv = game.get(fig)
            if u["kind"] == "vessel" and fig in ("ceiling_ft", "span_m", "empty_kg", "fuel_kg", "range_km",
                                                 "empty_plus_fuel_kg"):
                continue
            if u["kind"] == "aircraft" and fig in ("length_m", "beam_m", "displacement_t"):
                continue
            delta = (gv - pv) / pv if (pv and gv is not None) else None
            altitude_speed = u["kind"] == "aircraft" and fig == "max_speed_kn" and "sea level" not in punit
            if gv is None and pv:
                flag = "no game value"
            elif pv is None:
                flag = "no published value"
            elif fig == "empty_plus_fuel_kg":
                flag = "check" if delta > 0 else "ok"
            elif altitude_speed:
                # a maximum published without its altitude is normally the one at altitude:
                # the sea-level key may sit well below it, never above it
                flag = "check" if delta > TOLERANCE[fig] else "ok (sea level below the published maximum)" \
                    if delta < -TOLERANCE[fig] else "ok"
            else:
                flag = "check" if abs(delta) > TOLERANCE[fig] else "ok"
            src = e.set_by(*where[fig]) if (e and where.get(fig)) else None
            row = {"unit_id": u["unit_id"], "kind": u["kind"], "variant": u["variant"], "figure": fig,
                   "game_key": (f"[{where[fig][0]}] {where[fig][1]}" if where.get(fig) and fig != "empty_plus_fuel_kg" else GAME_KEY[fig]),
                   "game_value": "" if gv is None else f"{gv:g}",
                   "game_file": str(Path(src).relative_to(ROOT)) if src else "",
                   "published_value": "" if pv is None else f"{pv:g}", "published_unit": punit,
                   "difference": "" if delta is None else f"{delta:+.0%}", "flag": flag,
                   "note": NOTE.get((u["kind"], fig), ""), "published_text": raw[:240],
                   "source": a["permalink"], "source_revision_time": a["revision_time"],
                   "retrieved": a["retrieved"]}
            rows.append(row)
            if flag == "check":
                flagged.append(row)
    cols = list(rows[0])
    with SHEET.open("w", encoding="utf-8", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=cols, lineterminator="\n")
        w.writeheader()
        w.writerows(rows)
    write_review(rows, flagged)
    print(f"{len(rows)} figures for {len({r['unit_id'] for r in rows})} units; {len(flagged)} to check")


def owner(path):
    """Who sets a value: a SEST pack, a Workshop mod or the base game."""
    parts = path.split("/")
    if len(parts) > 2 and parts[0] == "integration":
        return f"SEST {parts[1]}"
    if len(parts) > 2 and parts[0] == "mods-source":
        return "base game" if parts[1] == "_vanilla" else f"mod {parts[1]}"
    return path


def write_review(rows, flagged):
    n_units = len({r["unit_id"] for r in rows})
    ok = sum(r["flag"].startswith("ok") for r in rows)
    lines = ["# Unit figures against published sources", "",
             f"{n_units} of MNO's most-used units, {len(rows)} figures: {ok} agree within tolerance, "
             f"{len(flagged)} differ by more than it. Built by build_unit_references.py from extracts.json "
             "(Wikipedia revisions linked per row, which cite the navies' and makers' figures). "
             "Tolerances: dimensions 5%, speed 8%, ceiling and weights 10%, displacement 15%, range 25%; "
             "empty mass plus full fuel must not pass the maximum take-off weight.", "",
             "A difference is a question for the unit's owner, not an error by itself: the game's keys do not "
             "always mean what the published figure means (see the note column), and a mod author may have "
             "chosen a value on purpose. Nothing here changes a game file.", "",
             "| Unit | Figure | Game | Published | Diff | Set by | Note |", "|---|---|---|---|---|---|---|"]
    for r in sorted(flagged, key=lambda r: (r["unit_id"], r["figure"])):
        lines.append(f"| {r['unit_id']} | {r['figure']} | {r['game_value']} | {r['published_value']} {r['published_unit'].split(' ')[0]} "
                     f"| {r['difference']} | {owner(r['game_file'])} "
                     f"| {r['note']} — [source]({r['source']}) |")
    REVIEW.write_text("\n".join(lines) + "\n", encoding="utf-8")


if __name__ == "__main__":
    if sys.argv[1:] == ["fetch"]:
        fetch()
    elif not sys.argv[1:]:
        report()
    else:
        sys.exit(__doc__)
