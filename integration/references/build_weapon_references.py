#!/usr/bin/env python3
"""Published figures for the missiles and torpedoes MNO's units carry, next to the game's.

The weapon half of build_unit_references.py, and it shares that script's
fetching, caching and pacing. Which weapons: every ammunition file of Type
Missile or Torpedo that a unit placed by MNO's missions, campaigns or the GCO
world campaign names in its assembled unit file, weighted by how often those
units are placed.

    python3 integration/references/build_weapon_references.py map
        searches an English Wikipedia article for each weapon from its in-game
        designation and name (language_en/ammunition_names.ini) and writes
        weapons-auto.tsv. A row is kept only when the article title shares the
        designation or the name; check the article column before trusting a row.
    python3 integration/references/build_weapon_references.py fetch
        reads the {{Infobox weapon}} fields of each mapped article into
        weapon-extracts.json (revision-pinned).
    python3 integration/references/build_weapon_references.py
        offline: writes WEAPON-REFERENCES.csv and WEAPON-REVIEW.md.

Compared: maximum launch range (`MaxLaunchRange`, nmi) with the published
range, top speed (`MaxVelocity`, kn) with the published speed, and launch mass
(`[General] Mass`, kg) with the published weight. The game's `Power` is an
abstract warhead strength, so it is compared with the published warhead weight
only through the base game's own Power-to-warhead relation. Nothing here
changes a game file.
"""
import csv
import datetime as dt
import json
import math
import re
import sys
from collections import Counter
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(ROOT / "integration"))
import build_unit_references as bur  # noqa: E402
import consistency_audit as ca  # noqa: E402
from common.effective_ini import effective  # noqa: E402

AUTO = HERE / "weapons-auto.tsv"
EXTRACTS = HERE / "weapon-extracts.json"
SHEET = HERE / "WEAPON-REFERENCES.csv"
REVIEW = HERE / "WEAPON-REVIEW.md"
KEYS = ("range", "vehicle_range", "max_range", "speed", "weight", "filling_weight", "warhead_weight", "engine")
TOLERANCE = {"range_km": 0.25, "speed_kn": 0.15, "mass_kg": 0.15, "warhead_kg": 0.35}
NOTE = {
    "range_km": "published ranges mix launch modes and export versions; the game's is the maximum launch range",
    "speed_kn": "published speeds are often a Mach number at altitude",
    "mass_kg": "launch mass; a booster or canister may be counted or not",
    "warhead_kg": "the game's Power converted to a warhead mass through the base game's own relation",
}


def ammo_names():
    out = {}
    for base in [ca.DIST] + [ca.MODS / t for t in ca.load_order()] + [ca.VANILLA]:
        f = base / "language_en" / "ammunition_names.ini"
        if not f.is_file():
            continue
        for line in f.read_text(encoding="utf-8", errors="replace").splitlines():
            m = re.match(r"\s*([^#\[=\s][^=]*)=(.*)", line)
            if m:
                parts = (m.group(2).split(",") + ["", ""])[:2]
                out.setdefault(m.group(1).strip().lower(), " ".join(p.strip() for p in parts if p.strip()))
    return out


def ammo_files():
    out = {}
    for base in [ca.DIST] + [ca.MODS / t for t in ca.load_order()] + [ca.VANILLA]:
        d = base / "ammunition"
        if d.is_dir():
            for f in d.glob("*.ini"):
                out.setdefault(f.stem.lower(), f.name)
    return out


def weapons():
    """[{ammo id, file, type, uses, name}] for missiles and torpedoes on placed units, most used first."""
    rows = ca.collect()
    use = ca.usage({r["unit_id"] for r in rows})
    files = ammo_files()
    weight = Counter()
    tok = re.compile(r"[A-Za-z0-9_\-\.]+")
    for (kind, uid), (owner, fname) in ca.unit_files().items():
        if not use.get(uid):
            continue
        e = effective(f"{kind}/{fname}")
        if not e:
            continue
        seen = set()
        for f in e.files:
            for t in tok.findall(Path(f).read_text(encoding="utf-8", errors="replace")):
                tl = t.lower()
                if tl in files and tl not in seen:
                    seen.add(tl)
                    weight[tl] += use[uid]
    names = ammo_names()
    out = []
    for aid, w in weight.most_common():
        e = effective(f"ammunition/{files[aid]}")
        typ = (e.get("General", "Type") or "").strip() if e else ""
        if typ not in ("Missile", "Torpedo"):
            continue
        out.append({"ammo_id": aid, "file": files[aid], "type": typ, "uses": w, "name": names.get(aid, "")})
    return out


MAKER = re.compile(r"\b(Fairchild|Republic|Grumman|Sukhoi|Mikoyan|Tupolev|Ilyushin|Dassault|Northrop|McDonnell|Boeing|"
                   r"Lockheed|Chengdu|Shenyang|Xi'an|Kawasaki|Mitsubishi|Saab|Panavia|Eurofighter)\b")
NOT_WEAPON = re.compile(r"-class|class |destroyer|frigate|corvette|aircraft carrier|\(ship\)|^(USS|HMS|INS|JS|ROKS) |"
                        r"\btank\b|championship|pistol|rifle", re.I)


# NATO reporting codes the game's Soviet and Russian weapons are often named by -> the English
# Wikipedia article of the weapon (searching 'AA-10C' finds nothing useful).
NATO = {
    "AA-2": "K-13 (missile)", "AA-6": "Bisnovat R-40", "AA-7": "Vympel R-23", "AA-8": "Molniya R-60",
    "AA-9": "Vympel R-33", "AA-10": "Vympel R-27", "AA-11": "Vympel R-73", "AA-12": "Vympel R-77",
    "AA-13": "Vympel R-37", "AS-4": "Kh-22", "AS-6": "KSR-5", "AS-7": "Kh-23 Grom", "AS-9": "Kh-28",
    "AS-10": "Kh-25", "AS-11": "Kh-58", "AS-12": "Kh-25", "AS-13": "Kh-59", "AS-14": "Kh-29", "AS-15": "Kh-55",
    "AS-16": "Kh-15", "AS-17": "Kh-31", "AS-18": "Kh-59", "AS-20": "Kh-35", "AS-23": "Kh-101",
    "SS-N-2": "P-15 Termit", "SS-N-3": "P-5 Pyatyorka", "SS-N-7": "P-70 Ametist", "SS-N-9": "P-120 Malakhit",
    "SS-N-12": "P-500 Bazalt", "SS-N-14": "Metel Anti-Ship Complex", "SS-N-19": "P-700 Granit",
    "SS-N-22": "P-270 Moskit", "SS-N-25": "Kh-35", "SS-N-26": "P-800 Oniks", "SS-N-27": "3M-54 Kalibr",
    "SS-N-30": "3M-54 Kalibr", "SS-N-33": "3M22 Zircon", "SA-N-3": "M-11 Shtorm", "SA-N-4": "9K33 Osa",
    "SA-N-6": "S-300 missile system", "SA-N-7": "Buk missile system", "SA-N-9": "Tor missile system",
    "SA-N-12": "Buk missile system", "SA-N-20": "S-300 missile system",
}


# Families whose marks share one article; searching 'RGM-109M MST' finds nothing.
FAMILIES = [(re.compile(rx, re.I), art) for rx, art in (
    (r"\b[RUB]GM-?109|Tomahawk|TLAM", "Tomahawk (missile)"), (r"\b[RAU]GM-?84|Harpoon", "Harpoon (missile)"),
    (r"\bRIM-?66|SM-2MR|SM-1MR", "RIM-66 Standard"), (r"\bRIM-?67|SM-2ER Block I\b|SM-1ER", "RIM-67 Standard"),
    (r"\bRIM-?156|SM-2ER", "RIM-156 Standard ER"), (r"\b[RA]IM-?174|SM-6", "RIM-174 Standard ERAM"),
    (r"\bR-77\b|AA-12", "R-77"), (r"\bRIM-?161|\bSM-3(?!\d)", "RIM-161 Standard Missile 3"), (r"\bRIM-?162|ESSM", "RIM-162 ESSM"),
    (r"\bRIM-?116|\bRAM\b", "RIM-116 Rolling Airframe Missile"), (r"\bAIM-?120|AMRAAM", "AIM-120 AMRAAM"),
    (r"\bAIM-?9|Sidewinder", "AIM-9 Sidewinder"), (r"\b[AR]IM-?7|Sparrow", "AIM-7 Sparrow"),
    (r"\bAIM-?54|Phoenix", "AIM-54 Phoenix"), (r"\bAIM-?260|JATM", "AIM-260 JATM"), (r"\bAIM-?424", "AIM-424 LRAAM"),
    (r"\bAGM-?88|HARM\b|AARGM", "AGM-88 HARM"), (r"\bAGM-?158C|LRASM", "AGM-158C LRASM"),
    (r"\bAGM-?158|JASSM", "AGM-158 JASSM"), (r"\bAGM-?114|Hellfire", "AGM-114 Hellfire"),
    (r"\bAGM-?65|Maverick", "AGM-65 Maverick"), (r"\bAGM-?183|ARRW", "AGM-183 ARRW"),
    (r"\bAGM-?154|JSOW", "AGM-154 Joint Standoff Weapon"), (r"\bGBU-?53|StormBreaker", "GBU-53/B StormBreaker"),
    (r"\bMk[.\- ]?48\b|Mark 48", "Mark 48 torpedo"), (r"\bMk[.\- ]?46\b|Mark 46|NEARTIP", "Mark 46 torpedo"),
    (r"\bMk[.\- ]?54\b|Mark 54", "Mark 54 lightweight torpedo"), (r"\bMk[.\- ]?50\b|Mark 50", "Mark 50 torpedo"),
    (r"\bNSM\b|Naval Strike", "Naval Strike Missile"), (r"\bJSM\b|Joint Strike Missile", "Joint Strike Missile"),
    (r"MU ?90", "MU90 Impact"), (r"Exocet|\b[AMS]M-?\.?(38|39|40)\b", "Exocet"), (r"\bAster\b", "Aster (missile family)"),
    (r"SCALP|Storm Shadow|Black Shaheen", "Storm Shadow"), (r"Taurus|KEPD", "Taurus KEPD 350"),
    (r"\bMeteor\b", "Meteor (missile)"), (r"Kalibr|3M-?54|3M-?14", "3M-54 Kalibr"), (r"\bYJ-?18", "YJ-18"),
    (r"\bYJ-?12", "YJ-12"), (r"\bYJ-?8[23]|C-80[23]", "C-802"), (r"\bH?HQ-?9", "HQ-9"), (r"\bHQ-?16", "HQ-16"),
    (r"\bPL-?15", "PL-15"), (r"\bPL-?10", "PL-10 (missile)"), (r"\bPL-?12", "PL-12"), (r"\bYu-?6\b", "Yu-6 torpedo"),
    (r"BrahMos", "BrahMos"), (r"Spearfish", "Spearfish torpedo"), (r"Sting ?Ray", "Sting Ray (torpedo)"),
    (r"\bCAMM\b|Sea Ceptor", "CAMM (missile family)"), (r"Haeseong|SSM-700K", "SSM-700K Haeseong"),
    (r"Bulava|RSM-56", "RSM-56 Bulava"), (r"Trident II|UGM-?133|D5\b", "UGM-133 Trident II"),
    (r"Trident I\b|UGM-?96|C4\b", "UGM-96 Trident I"), (r"\bM51\b", "M51 (missile)"), (r"\bJL-?2\b", "JL-2"),
    (r"\bJL-?3\b", "JL-3"), (r"\bDF-?21", "DF-21"), (r"\bDF-?26", "DF-26"), (r"\bKD-?88", "KD-88"),
    (r"\bYJ-?91|Kh-31", "Kh-31"), (r"\bASMP", "ASMP"), (r"\bType 89\b", "Type 89 torpedo"),
)]


def family(text):
    return next((art for rx, art in FAMILIES if rx.search(text)), "")


def nato(text):
    """The article for a NATO code written with its hyphen ('AA-10C', 'SS-N-12'), else ''.
    The hyphen keeps the French AS.12 (an AS12 in ids) out of the Soviet AS-12."""
    m = re.search(r"\b(AA|AS|SS-N|SA-N)-(\d+)", text, flags=re.I)
    return NATO.get(f"{m.group(1).upper()}-{m.group(2)}", "") if m else ""


WEAPON_WORD = re.compile(r"missile|torpedo|rocket|bomb|munition|weapon|interceptor|\bSAM\b", re.I)


def stem(query):
    """'RIM-162H ESSM' -> 'RIM-162 ESSM': Wikipedia's search splits a variant letter off badly."""
    return " ".join(re.sub(r"^([A-Za-z]+-?\d+)[A-Za-z][A-Za-z0-9\-]*$", r"\1", w) for w in query.split())


def pick(query, titles):
    want = bur.designations(query)
    words = set(re.findall(r"[a-z]{4,}", query.lower())) - {"missile", "torpedo", "block", "late", "early"}

    def plausible(t):
        have = bur.designations(t)
        return (bool(WEAPON_WORD.search(t)) or (bool(words & set(re.findall(r"[a-z]{4,}", t.lower())))
                                                 and not MAKER.search(t))  # 'Thunderbolt-21' is no A-10
                or any(w.startswith(h) or h.startswith(w) for w in want for h in have if min(len(w), len(h)) >= 3))
    titles = [t for t in titles if not NOT_WEAPON.search(t) and plausible(t)]  # not 'Chicken 65' for SET-65
    hit = bur.pick(query, titles)
    if hit:
        return hit
    words = {w for w in re.findall(r"[a-z]{4,}", query.lower())} - {"missile", "torpedo", "block", "mod", "late", "early"}
    for t in titles[:3]:
        if t.lower().startswith(("list of", "lists of")):
            continue
        if words & set(re.findall(r"[a-z]{4,}", t.lower())):
            return t
    return ""


def map_weapons():
    done = {}
    if AUTO.is_file():
        for line in AUTO.read_text(encoding="utf-8").splitlines()[1:]:
            done[line.split("\t")[0]] = line.split("\t")
    out = []
    todo = weapons()
    for n, w in enumerate(todo):
        # searches are cached: a rerun re-picks every weapon with the current rules at no network cost
        q = bur.query_of(w["name"] or w["ammo_id"])
        soviet = w["ammo_id"].startswith(("wp_", "su_", "rfn_", "ru_", "sov_"))
        art, titles = (nato(q) or (nato(w["ammo_id"].replace("_", "-")) if soviet else "")
                       or family(f"{w['name']} {w['ammo_id'].replace('_', '-')}")), []
        for query in ([] if art else dict.fromkeys([q, stem(q), f"{stem(q)} {w['type'].lower()}"])):
            titles = bur.search(query)
            art = pick(q, titles)
            if art:
                break
        out.append([w["ammo_id"], w["type"], str(w["uses"]), art.replace(" ", "_"), q, " | ".join(titles[:3])])
        print(f"[{n + 1}/{len(todo)}] {w['ammo_id']}: {q!r} -> {art or '-'}", flush=True)
        if n % 20 == 0:
            write(out)
    write(out)


def write(out):
    AUTO.write_text("ammo_id\ttype\tuses\tarticle\tquery\tsearch_results\n"
                    + "".join("\t".join(r) + "\n" for r in sorted(out, key=lambda r: -int(r[2]))), encoding="utf-8")


# Weapons whose names cite another missile ("L-SAM ... SM-3 & SM-6 ver.") but are a different missile,
# with no article of their own: left unmatched rather than read against the missile they cite.
UNMATCHED = re.compile(r"^rok_l-sam|^rok_k-sam|type23_asam|hyunmoo_4", re.I)


def mapped():
    rows = []
    for line in AUTO.read_text(encoding="utf-8").splitlines()[1:]:
        p = line.split("\t")
        if len(p) >= 4 and p[3] and not UNMATCHED.search(p[0]):
            rows.append({"ammo_id": p[0], "type": p[1], "uses": int(p[2]), "article": p[3]})
    return rows


def fetch():
    today = dt.date.today().isoformat()
    fresh = (dt.date.today() - dt.timedelta(days=2)).isoformat()
    out = json.loads(EXTRACTS.read_text(encoding="utf-8")) if EXTRACTS.is_file() else {}
    arts = list(dict.fromkeys(r["article"] for r in mapped()))
    for n, art in enumerate(arts):
        if art in out and out[art].get("retrieved", "") >= fresh:
            continue
        got = bur.latest(art)
        if got is None:
            continue
        title, rev, stamp, text = got
        q = bur.urllib.parse.quote(title.replace(" ", "_"), safe="")
        out[art] = {"title": title, "revision": rev, "revision_time": stamp, "retrieved": today,
                    "permalink": f"https://en.wikipedia.org/w/index.php?title={q}&oldid={rev}",
                    "fields": bur.fields(text, KEYS)}
        print(f"[{n + 1}/{len(arts)}] {art}: rev {rev}, {len(out[art]['fields'])} fields", flush=True)
        EXTRACTS.write_text(json.dumps(out, indent=1, ensure_ascii=False, sort_keys=True) + "\n", encoding="utf-8")


def to_kn(text, every=False):
    t = bur.expand_convert(text)
    vals = []
    for m in list(re.finditer(r"Mach\s*([\d.]+)", t, flags=re.I)) + list(re.finditer(r"([\d.]+)\s*Mach", t, flags=re.I)):
        try:
            vals.append(float(m.group(1).rstrip(".")) * 661.5)
        except ValueError:
            pass
    vals += [v / 1.852 for v in bur.numbers(t, r"km/h|kph|km per hour")]
    vals += [v for v in bur.numbers(t, r"kn|knots|kt|kts")]
    vals += [v * 0.868976 for v in bur.numbers(t, r"mph")]
    vals += [v * 3600 / 1.852 for v in bur.numbers(t, r"km/s")]
    vals += [v * 3.6 / 1.852 for v in bur.numbers(t, r"m/s") if not re.search(r"\d\s*km/s", t) or v > 50]
    return vals if every else (max(vals) if vals else None)


def to_km(text, every=False):
    t = bur.expand_convert(text)
    vals = bur.numbers(t, r"km|kilometres|kilometers") + [v * 1.852 for v in bur.numbers(t, r"nmi|nautical miles|NM")] \
        + [v * 1.609344 for v in bur.numbers(t, r"mi|miles")] + [v / 1000 for v in bur.numbers(t, r"m|metres|meters")]
    return vals if every else (max(vals) if vals else None)


def to_kg(text, every=False):
    t = bur.expand_convert(text)
    vals = bur.numbers(t, r"kg|kilograms") + [v * 0.453592 for v in bur.numbers(t, r"lb|lbs|pounds")] \
        + [v * 1000 for v in bur.numbers(t, r"t|tonnes|tons")]
    return vals if every else (max(vals) if vals else None)


def first_number(v):
    m = re.match(r"\s*(-?\d+(?:\.\d+)?)", str(v)) if v is not None else None
    return float(m.group(1)) if m else None


def game(aid, fname):
    """(effective file, {figure: (value, file that set it)}) with range in km, speed in kn, mass in kg.

    Torpedoes give speed and range as lists (SpeedSettings, SpeedSettingRanges): the top speed and
    the longest range (at the lowest speed) are compared, as published figures usually quote both."""
    e = effective(f"ammunition/{fname}")
    if not e:
        return None, {}

    def get(key):
        for s in e.order:
            v = e.get(s, key)
            if v is not None:
                return str(v).split("//")[0].strip(), e.set_by(s, key)
        return None, None
    out = {}
    for fig, key, scale in (("range_km", "MaxLaunchRange", 1.852), ("speed_kn", "MaxVelocity", 1.0),
                            ("mass_kg", "Mass", 1.0), ("power", "Power", 1.0)):
        v, src = get(key)
        v = first_number(v)
        out[fig] = (v * scale if v else None, src)
    speeds, src_s = get("SpeedSettings")
    ranges, src_r = get("SpeedSettingRanges")
    if speeds:
        vals = [first_number(x) for x in speeds.split(",") if first_number(x)]
        if vals:
            out["speed_kn"] = (max(vals), src_s)
    if ranges and not out["range_km"][0]:
        vals = [first_number(x) for x in ranges.split(",") if first_number(x)]
        if vals:
            out["range_km"] = (max(vals) * 1.852, src_r)
    return e, out


def power_relation(pairs):
    """Least squares fit of log(warhead kg) on log(Power) over base-game weapons: kg = a * Power^b."""
    pts = [(math.log(p), math.log(w)) for p, w in pairs if p and w and p > 0 and w > 0]
    if len(pts) < 5:
        return None
    mx = sum(x for x, _ in pts) / len(pts)
    my = sum(y for _, y in pts) / len(pts)
    b = sum((x - mx) * (y - my) for x, y in pts) / sum((x - mx) ** 2 for x, _ in pts)
    a = math.exp(my - b * mx)
    return a, b, len(pts)


def report():
    ex = json.loads(EXTRACTS.read_text(encoding="utf-8"))
    files = ammo_files()
    rows, base_pairs, torp_pairs, cache = [], [], [], {}
    for w in mapped():
        a = ex.get(w["article"])
        if not a or w["ammo_id"] not in files:
            continue
        e, g = game(w["ammo_id"], files[w["ammo_id"]])
        f = a["fields"]
        joined = lambda *ks, f=f: " | ".join(x for k in ks for x in f.get(k, []))  # noqa: E731
        pub = {"range_km": to_km(joined("range", "vehicle_range", "max_range")),
               "speed_kn": to_kn(joined("speed")), "mass_kg": to_kg(joined("weight")),
               "warhead_kg": to_kg(joined("filling_weight", "warhead_weight"))}
        cache[w["ammo_id"]] = (w, a, g, pub, joined)
        src = g.get("power", (None, None))[1]
        if src and "_vanilla" in str(src) and pub["warhead_kg"]:
            (torp_pairs if w["type"] == "Torpedo" else base_pairs).append((g["power"][0], pub["warhead_kg"]))
    # torpedoes sit on a scale of their own in the base game (its Mk 46 carries a third more Power than a
    # missile with the same 44 kg warhead), so each kind is read against its own base-game relation
    rel = power_relation(base_pairs)
    rel_torp = power_relation(torp_pairs) or rel
    flagged = []
    for aid, (w, a, g, pub, joined) in cache.items():
        for fig in ("range_km", "speed_kn", "mass_kg", "warhead_kg"):
            if fig == "warhead_kg":
                r_ = rel_torp if w["type"] == "Torpedo" else rel
                gv = r_[0] * g["power"][0] ** r_[1] if (r_ and g.get("power", (None,))[0]) else None
                src = g.get("power", (None, None))[1]
            else:
                gv, src = g.get(fig, (None, None))
            pv = pub[fig]
            if gv is None and pv is None:
                continue
            delta = (gv - pv) / pv if gv is not None and pv else None
            flag = ("no game value" if gv is None else "no published value" if not pv else
                    "check" if abs(delta) > TOLERANCE[fig] else "ok")
            raw = {"range_km": joined("range", "vehicle_range", "max_range"), "speed_kn": joined("speed"),
                   "mass_kg": joined("weight"), "warhead_kg": joined("filling_weight", "warhead_weight")}[fig]
            if flag == "check" and fig != "warhead_kg":
                every = {"range_km": to_km, "speed_kn": to_kn, "mass_kg": to_kg}[fig](raw, every=True)
                if any(x and abs(gv - x) <= TOLERANCE[fig] * x for x in every):
                    # 'Block IA/B: 3 km/s; Block IIA: 4.5 km/s', 'from 1,300 kg-1,780 kg-2,300 kg'
                    flag = "ok (matches one of the published figures)"
            row = {"ammo_id": aid, "type": w["type"], "uses": w["uses"], "figure": fig,
                   "game_value": "" if gv is None else f"{gv:.0f}", "published_value": "" if pv is None else f"{pv:.0f}",
                   "difference": "" if delta is None else f"{delta:+.0%}", "flag": flag,
                   "game_file": str(Path(src).relative_to(ROOT)) if src else "", "note": NOTE[fig],
                   "published_text": raw[:200], "source": a["permalink"], "article": a["title"]}
            rows.append(row)
            if flag == "check":
                flagged.append(row)
    rows.sort(key=lambda r: (-r["uses"], r["ammo_id"], r["figure"]))
    with SHEET.open("w", encoding="utf-8", newline="") as fh:
        wr = csv.DictWriter(fh, fieldnames=list(rows[0]), lineterminator="\n")
        wr.writeheader()
        wr.writerows(rows)
    ok = sum(r["flag"].startswith("ok") for r in rows)
    lines = ["# Weapon figures against published sources", "",
             f"{len(cache)} missiles and torpedoes carried by units MNO places, {len(rows)} figures: {ok} agree "
             f"within tolerance, {len(flagged)} differ by more. Tolerances: range 25%, speed and mass 15%, "
             "warhead 35%. Articles were matched by search (see weapons-auto.tsv); check the article column first.",
             "", ("Warhead: the game's Power is converted to kilograms with kg = {:.3g} x Power^{:.2f}, fitted on {} "
                  "base-game missiles; torpedoes with kg = {:.3g} x Power^{:.2f} on {} base-game torpedoes."
                  .format(*rel, *rel_torp) if rel else "Warhead: too few base-game pairs to fit Power."), "",
             "| Weapon | Uses | Figure | Game | Published | Diff | Set by | Article |", "|---|---|---|---|---|---|---|---|"]
    for r in sorted(flagged, key=lambda r: (-r["uses"], r["ammo_id"])):
        lines.append(f"| {r['ammo_id']} | {r['uses']} | {r['figure']} | {r['game_value']} | {r['published_value']} "
                     f"| {r['difference']} | {bur.owner(r['game_file'])} | [{r['article']}]({r['source']}) |")
    REVIEW.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"{len(cache)} weapons, {len(rows)} figures, {len(flagged)} to check")


if __name__ == "__main__":
    if sys.argv[1:] == ["map"]:
        map_weapons()
    elif sys.argv[1:] == ["fetch"]:
        fetch()
    elif not sys.argv[1:]:
        report()
    else:
        sys.exit(__doc__)
