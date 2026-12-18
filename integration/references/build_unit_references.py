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
from collections import defaultdict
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
AUTO = HERE / "units-auto.tsv"
EXTRACTS = HERE / "extracts.json"
SHEET = HERE / "UNIT-REFERENCES.csv"
REVIEW = HERE / "REVIEW.md"
CACHE = Path.home() / ".cache" / "sest-unit-references"  # raw wikitext, outside the repository
UA = "SESTUnitReferences/1.0 (https://github.com/SEST-HOBBY/Seapower-mods; offline game-mod reference sheet)"
GAP = 2.0

VESSEL_KEYS = ("displacement", "length", "beam", "draft", "draught", "speed", "range",
               "complement", "endurance", "test depth")
AIRCRAFT_KEYS = ("length m", "length ft", "span m", "span ft", "rot dia m", "rot dia ft",
                 "empty weight kg", "empty weight lb", "gross weight kg", "gross weight lb",
                 "max takeoff weight kg", "max takeoff weight lb", "fuel capacity",
                 "max speed kmh", "max speed kn", "max speed kts", "max speed mph", "max speed mach",
                 "max speed note", "cruise speed kmh", "cruise speed kn", "cruise speed kts",
                 "range km", "range nmi", "range miles", "combat range km", "combat range nmi",
                 "combat range miles", "ferry range km", "ferry range nmi", "ferry range miles",
                 "endurance", "ceiling m", "ceiling ft", "g limits", "climb rate ms",
                 "eng1 number", "eng1 kn", "eng1 kn-ab", "eng1 lbf", "eng1 lbf-ab", "eng1 kw", "eng1 shp", "eng1 hp")


def units():
    """Curated rows of units.tsv, then the searched rows of units-auto.tsv for every other unit."""
    rows, seen = [], set()
    for path, mapping in ((UNITS, "curated"), (AUTO, "auto")):
        if not path.is_file():
            continue
        for line in path.read_text(encoding="utf-8").splitlines():
            if not line.strip() or line.startswith("#") or line.startswith("unit_id\t"):
                continue
            uid, kind, article, variant = (line.split("\t") + ["", ""])[:4]
            if uid in seen or not article:
                continue
            seen.add(uid)
            rows.append({"unit_id": uid, "kind": kind, "article": article,
                         "variant": variant if mapping == "curated" else "", "mapping": mapping})
    return rows


# ---------------------------------------------------------------- fetch

def http(url):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    for wait in (5, 15, 45, 90, 180):
        try:
            with urllib.request.urlopen(req, timeout=30) as r:
                return r.read().decode("utf-8")
        except urllib.error.HTTPError as e:
            if e.code == 404:
                return ""
            if e.code not in (429, 500, 502, 503, 504):
                raise
        except (urllib.error.URLError, ConnectionError, TimeoutError) as e:
            print(f"{url}: {e}; retrying in {wait} s", flush=True)
        time.sleep(wait)
    raise SystemExit(f"{url}: no answer after five tries")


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


def history(art):
    """(latest revision id, its time) from the plain history page; cached for the day, so a second
    worker filling the cache saves the main run its requests."""
    q = urllib.parse.quote(art.replace(" ", "_"), safe="")
    cached = CACHE / f"history.{q[:150]}.{dt.date.today().isoformat()}.txt"
    if cached.is_file():
        rev, _, stamp = cached.read_text(encoding="utf-8").partition(" ")
        return (int(rev), stamp) if rev.isdigit() else (None, "")
    page = http(f"https://en.wikipedia.org/w/index.php?title={q}&action=history&limit=1")
    time.sleep(GAP)
    rev, stamp = parse_history(page)
    CACHE.mkdir(parents=True, exist_ok=True)
    cached.write_text(f"{rev or '-'} {stamp}", encoding="utf-8")
    return rev, stamp


def parse_history(page):
    rev = re.search(r'data-mw-revid="(\d+)"', page)
    when = re.search(r'mw-changeslist-date"[^>]*>([^<]+)<', page)
    if not rev:
        return None, ""
    stamp = dt.datetime.strptime(when.group(1), "%H:%M, %d %B %Y").isoformat() + "Z" if when else ""
    return int(rev.group(1)), stamp


def raw(art, rev):
    q = urllib.parse.quote(art.replace(" ", "_"), safe="")
    cached = CACHE / f"{q}.{rev}.wiki"
    if cached.is_file():
        return cached.read_text(encoding="utf-8")
    text = http(f"https://en.wikipedia.org/w/index.php?title={q}&action=raw&oldid={rev}")
    time.sleep(GAP)
    CACHE.mkdir(parents=True, exist_ok=True)
    cached.write_text(text, encoding="utf-8")
    return text


def latest(art):
    """(title, revision id, ISO time, wikitext) of the article's current revision, following redirects.

    Read from the plain history and raw pages: the REST and action APIs answer 429 to shared
    cloud addresses, the ordinary page views do not."""
    for _ in range(3):
        rev, stamp = history(art)
        if rev is None:
            return None
        text = raw(art, rev)
        m = re.match(r"\s*#REDIRECT\s*\[\[([^\]|#]+)", text, flags=re.I)
        if not m:
            return art.replace("_", " "), rev, stamp, text
        art = m.group(1).strip()
    return None


def fetch():
    """Fetch every mapped article not already read today; resumable."""
    today = dt.date.today().isoformat()
    fresh = (dt.date.today() - dt.timedelta(days=2)).isoformat()
    out = json.loads(EXTRACTS.read_text(encoding="utf-8")) if EXTRACTS.is_file() else {}
    kinds = {}
    for u in units():
        kinds.setdefault(u["article"], u["kind"])
    for n, (art, kind) in enumerate(kinds.items()):
        if art in out and out[art].get("retrieved", "") >= fresh:
            continue
        got = latest(art)
        if got is None:
            print(f"{art}: no such article", flush=True)
            continue
        title, rev, stamp, text = got
        q = urllib.parse.quote(title.replace(" ", "_"), safe="")
        out[art] = {"title": title, "revision": rev, "revision_time": stamp, "retrieved": today,
                    "permalink": f"https://en.wikipedia.org/w/index.php?title={q}&oldid={rev}",
                    "fields": fields(text, VESSEL_KEYS if kind == "vessel" else AIRCRAFT_KEYS)}
        print(f"[{n + 1}/{len(kinds)}] {art}: rev {rev}, {len(out[art]['fields'])} fields", flush=True)
        EXTRACTS.write_text(json.dumps(out, indent=1, ensure_ascii=False, sort_keys=True) + "\n", encoding="utf-8")
    EXTRACTS.write_text(json.dumps(out, indent=1, ensure_ascii=False, sort_keys=True) + "\n", encoding="utf-8")


def reparse():
    """Re-read the fields of every fetched article from the cached wikitext; no network."""
    out = json.loads(EXTRACTS.read_text(encoding="utf-8"))
    kinds = {}
    for u in units():
        kinds.setdefault(u["article"], u["kind"])
    for art, a in out.items():
        cached = CACHE / f"{urllib.parse.quote(a['title'].replace(' ', '_'), safe='')}.{a['revision']}.wiki"
        if cached.is_file():
            a["fields"] = fields(cached.read_text(encoding="utf-8"),
                                 VESSEL_KEYS if kinds.get(art) == "vessel" else AIRCRAFT_KEYS)
    EXTRACTS.write_text(json.dumps(out, indent=1, ensure_ascii=False, sort_keys=True) + "\n", encoding="utf-8")


# ---------------------------------------------------------------- map

def search(query):
    """Titles of the first results of an English Wikipedia full-text search (the plain HTML page)."""
    CACHE.mkdir(parents=True, exist_ok=True)
    cached = CACHE / ("search." + re.sub(r"[^a-z0-9]+", "_", query.lower())[:120] + ".txt")
    if cached.is_file():
        return cached.read_text(encoding="utf-8").splitlines()
    page = http("https://en.wikipedia.org/w/index.php?" + urllib.parse.urlencode(
        {"search": query, "title": "Special:Search", "ns0": "1", "fulltext": "1", "limit": "5"}))
    time.sleep(GAP)
    titles = [urllib.parse.unquote(t).replace("_", " ")
              for t in re.findall(r'mw-search-result-heading"><a href="/wiki/([^"]+)"', page)][:5]
    cached.write_text("\n".join(titles), encoding="utf-8")
    return titles


def designations(text):
    """'Type 054A Phase 5' -> {'054a'}, 'J-11BG' -> {'j11bg', 'j11'}: tokens with a digit, and their stems."""
    out = set()
    for w in re.split(r"[\s,/()\[\]]+", text.lower()):
        w = re.sub(r"[^a-z0-9]", "", w)
        if re.search(r"\d", w) and len(w) >= 2:
            out.add(w)
            m = re.match(r"([a-z]*\d+)", w)
            if m:
                out.add(m.group(1))
    return out


def query_of(name):
    name = re.sub(r"\(.*?\)|\[.*?\]|`\d+|\b(Phase|Batch|Block|Blk\.?|Flight|Flt\.?|Mod\.?)\s*[0-9IVX]+[A-Za-z]{0,2}\b", "", name, flags=re.I)
    name = re.sub(r"\bPrj\.\s*", "Project ", name).replace('"', " ")
    name = re.sub(r"\b(Late|Early|MLU|Modernized|Modernised|Upgraded|first batch|second batch)\b", "", name, flags=re.I)
    return re.sub(r"\s+", " ", name).strip(" ,-")


# What a vessel's type code is called in article titles: the word added to its search, and the
# group that decides which titles can describe it (a destroyer is never a battleship article).
TYPE_GROUPS = {
    "submarine": ("submarine", "SS SSK SSN SSBN SSGN SSG SSHN SSA SSP SSB", ),
    "carrier": ("aircraft carrier", "CV CVN CVL CVS CVM CVH CVA TAVKR"),
    "amphibious": ("amphibious ship", "LHD LHA LPH LPD LSD LST LSM LC BDK LSH LSL LPA APA LKA"),
    "destroyer": ("destroyer", "DDG DD DDH DDL EM BPK DLG"),
    "cruiser": ("cruiser", "CG CGN CGH RKR TARKR KR CL CLG"),
    "frigate": ("frigate", "FFG FF FFH DE SKR FRIGATE PF"),
    "corvette": ("corvette", "FS FSG MPK MRK"),
    "fast attack": ("missile boat", "PTG PTM FAC PCG PFG"),
    "patrol": ("patrol vessel", "PT PB FPC FAB PG PKR OPV"),
    "littoral": ("littoral combat ship", "LCS"),
    "battleship": ("battleship", "BB BBG"),
    "auxiliary": ("replenishment ship", "AOE AOR AO T-AO T-AOE AE"),
    "cargo": ("cargo ship", "AKL T-AKE T-AKR"),
    "mine warfare": ("minesweeper", "MSC MSO MCM"),
}
TYPE_GROUP = {code: group for group, (_, codes) in TYPE_GROUPS.items() for code in codes.split()}
SHIP_TITLE = re.compile(r"class|ship|frigate|destroyer|corvette|cruiser|battleship|carrier|submarine|vessel|boat|cutter"
                        r"|oiler|tanker|minesweeper|minehunter|dock|craft|landing|^(USS|HMS|USNS|ROKS|INS|HMAS|HMCS|HMNZS|JS"
                        r"|TCG|HNLMS|HDMS|HNoMS|HSwMS|BRP|PNS|KRI|HTMS|ARA|BNS|IRIS|ITS|ESPS|FGS|NRP|SPS|ORP|HS|RSS|KD"
                        r"|ROCS|Project|Type) ", re.I)


def title_ok(kind, typ, title):
    """False for an article that cannot describe a unit of this kind and type code."""
    t = title.lower()
    if kind == "aircraft":
        return not SHIP_TITLE.search(title) or bool(re.search(r"aircraft|helicopter|\d", t))
    if not SHIP_TITLE.search(title):
        return False  # 'Tarlac City', 'Hangzhou railway station', 'Antonio Vivaldi'
    group = TYPE_GROUP.get(typ, "")
    if group == "submarine":
        return "submarine" in t
    if "submarine" in t and group:
        return False
    if "battleship" in t and group != "battleship":
        return False
    if "battlecruiser" in t and group not in ("cruiser", "battleship"):
        return False  # Kirov is a battlecruiser on Wikipedia; a Kongo DDG is not
    if "aircraft carrier" in t and group not in ("carrier", "amphibious", ""):
        return False
    if re.search(r"destroyer|cruiser", t) and group in ("corvette", "fast attack", "patrol", "auxiliary", "cargo",
                                                        "mine warfare", "littoral", "amphibious"):
        return False  # 'River-class destroyer' for a River-class OPV
    return True


def related_prefix(a, b):
    """'mh60r' and 'sh60' share a letter of their prefixes; 'a10c' and 'j10' do not (A-10 is no J-10)."""
    pa, pb = re.match(r"[a-z]*", a).group(0), re.match(r"[a-z]*", b).group(0)
    return not pa or not pb or bool(set(pa) & set(pb))


# British mark numbers ('AH.1', 'HAS.31B', 'HMA.8', 'Mk.50A', 'MK88A') name a mark, not a designation
MARK = re.compile(r"\b(?:(?:AH|HAS|HMA|HM|HC|HU|HAR|HT|AEW|ASaC|FRS|FA|GR|FGR|FG|MRA|MR|PR|S|T)\.\s?\d+[A-Z]?"
                  r"|M[Kk]\.?\s?\d+[A-Z]?(?:/[A-Z0-9]+)?)(?=\W|$)")


def extends(a, b):
    """'mh60r' extends 'mh60'; 'sh60' does not extend 'sh6' (another number, not a variant letter)."""
    return a.startswith(b) and not a[len(b):len(b) + 1].isdigit()


def pick(query, titles, ok=lambda t: True):
    """The first result that is not a list and shares a designation (or, with none, a word) with the query."""
    titles = [t for t in titles if ok(t)]
    want = designations(MARK.sub(" ", query))  # 'Scout AH.1' is no Bell AH-1
    words = {w for w in re.findall(r"[a-z]{4,}", query.lower())} - {"class", "type", "late", "early"} - GENERIC
    for rank, t in enumerate(titles):
        if t.lower().startswith(("list of", "lists of")) or "(disambiguation)" in t.lower():
            continue
        have = designations(t)
        cores = {re.sub(r"\D", "", w) for w in want if len(re.sub(r"\D", "", w)) >= 2}
        if rank == 0 and any(re.sub(r"\D", "", w) == re.sub(r"\D", "", h) and re.sub(r"\D", "", w) in cores
                             and related_prefix(w, h) for w in want for h in have):
            return t  # top result, same number (MH-60R -> Sikorsky SH-60 Seahawk)
        if want and (want & have or any(extends(w, h) or extends(h, w) for w in want for h in have
                                         if min(len(w), len(h)) >= 3)):
            return t
        if not want and words & set(re.findall(r"[a-z]{4,}", t.lower())):
            return t
    # a name with a project number but a class name in the title: 'Prj.955 "Borei"' -> Borei-class submarine
    names = {w for w in re.findall(r"[a-z]{5,}", query.lower())} - GENERIC
    for t in titles[:2]:
        if not t.lower().startswith(("list of", "lists of")) and names & set(re.findall(r"[a-z]{5,}", t.lower())):
            return t
    return ""


GENERIC = {"class", "frigate", "destroyer", "corvette", "cruiser", "carrier", "submarine", "aircraft", "helicopter",
           "fighter", "bomber", "tanker", "transport", "patrol", "landing", "missile", "early", "fictional", "modernized",
           "variant", "navy", "naval", "royal", "force", "ship", "boat", "vessel", "craft", "attack", "strike", "guided",
           "replenishment", "amphibious", "assault", "escort", "auxiliary", "training", "trainer", "light", "heavy"}


# Names the search cannot resolve: Soviet project numbers, NATO and export names, marks of a family
# whose article carries the family name. Matched on the unit's in-game name before any search.
PRJ = r"(?:Proje[ck]t|Prj\.?|pr\.?)\s*"  # "Project 941", "Projekt 12411", "Prj.941"
KNOWN = [(re.compile(rx, re.I), art) for rx, art in (
    (r"fictional|hypothetical", "-"),  # no article describes an invented ship; the real one of that name misleads
    (PRJ + r"667BDRM|Delta IV", "Delta-class submarine"), (PRJ + r"941\b|Typhoon-class", "Typhoon-class submarine"),
    (PRJ + r"949A?\b|Oscar", "Oscar-class submarine"), (PRJ + r"661\b|Papa-class", "Soviet submarine K-222"),
    (PRJ + r"971|Shchuka-B", "Akula-class submarine"), (PRJ + r"685\b|Plavnik", "Soviet submarine K-278 Komsomolets"),
    (PRJ + r"945|Barrakuda|Kondor", "Sierra-class submarine"), (PRJ + r"671", "Victor-class submarine"),
    (PRJ + r"677\b|\bLada\b", "Lada-class submarine"), (PRJ + r"955|Borei|Borey", "Borei-class submarine"),
    (PRJ + r"885|Yasen", "Yasen-class submarine"), (PRJ + r"1124|Grisha|Albatros", "Grisha-class corvette"),
    (PRJ + r"1241|Tarantul|Molniya", "Tarantul-class corvette"), (PRJ + r"1135[0-5]?\b|Krivak", "Krivak-class frigate"),
    (PRJ + r"61(M|MP|E|ME)?\b|Kashin|Sderzhanny", "Kashin-class destroyer"),
    (PRJ + r"20380|Steregushchiy|Soobrazitelnyy", "Steregushchiy-class corvette"),
    (r"Sovremenn|Type 956|" + PRJ + r"956", "Sovremenny-class destroyer"),
    (r"\bAlligator|" + PRJ + r"1171", "Alligator-class landing ship"),
    (r"\bOsa\b", "Osa-class missile boat"), (r"\bP4-class", "P 4-class torpedo boat"),
    (r"\bP6-class", "P 6-class torpedo boat"), (r"\bZhuk\b", "Zhuk-class patrol boat"),
    (r"Ka-27RLD|Ka-31", "Kamov Ka-31"), (r"\bKa-2[78]", "Kamov Ka-27"), (r"\bMi-8", "Mil Mi-8"),
    (r"MiG-29K", "Mikoyan MiG-29K"), (r"MiG-29", "Mikoyan MiG-29"), (r"\bZ-9", "Harbin Z-9"),
    (r"Sea Lynx|Super Lynx|\bLynx\b", "Westland Lynx"), (r"Merlin HM|MCH-101|\b[AE]W ?101", "AgustaWestland AW101"),
    (r"\b(AB|Bell)[- ]?212", "Bell 212"), (r"KC-30|KC-330|A330 MRTT", "Airbus A330 MRTT"),
    (r"Eurofighter|Typhoon FGR|EF2000|C\.16 Typhoon", "Eurofighter Typhoon"), (r"\bB-52", "Boeing B-52 Stratofortress"),
    (r"\bAH-64", "Boeing AH-64 Apache"), (r"Alvaro de Bazan|Álvaro de Bazán", "Álvaro de Bazán-class frigate"),
    (r"\bF123\b|Brandenburg-class", "Brandenburg-class frigate"), (r"Mash[uū]+-class", "Mashū-class replenishment ship"),
    (r"Hy[uū]+ga", "Hyūga-class helicopter destroyer"), (r"Unry[uū]|S[oō]ry[uū]", "Sōryū-class submarine"),
    (r"Sn[oø]gg", "Snøgg-class torpedo boat"), (r"Type 004", "Type 004 aircraft carrier"),
    (r"\bLuda\b|Type 051\b", "Type 051 destroyer"), (r"Type 033\b|Romeo", "Romeo-class submarine"),
    (r"Perry", "Oliver Hazard Perry-class frigate"), (r"Tide-class", "Tide-class tanker"),
    (r"Kongō-class|Kongo-class", "Kongō-class destroyer"), (r"Andrea Doria class|Orizzonte", "Horizon-class frigate"),
    (r"River-class", "River-class offshore patrol vessel"), (r"Galicia", "Galicia-class landing platform dock"),
    (r"Bergamini class \((GP|ASW)\)|FREMM", "FREMM multipurpose frigate"), (r"Bergamini", "Bergamini-class frigate"),
    (r"\bKirov\b|\b1144\b|Orlan", "Kirov-class battlecruiser"), (r"\bA-50", "Beriev A-50"), (r"Okean", "-"), (r"^Akizuki-class", "Akizuki-class destroyer (2010)"),
    (r"^EC-2$", "Kawasaki C-2"), (r"\bSu-24", "Sukhoi Su-24"), (r"Mirage 2000|\bM2K", "Dassault Mirage 2000"), (r"\bJ-15", "Shenyang J-15"), (r"\b[FT]A-50\b", "KAI T-50 Golden Eagle"),
    (r"\bE?F-18[AB]?\b|^C\.15\b", "McDonnell Douglas F/A-18 Hornet"), (r"\bScout AH", "Westland Scout"), (r"\bWasp HAS", "Westland Wasp"),
    (r"Apache AH|\bAH MK 1\b", "AgustaWestland Apache"), (r"\bSH-14", "Westland Lynx"),
    (r"Sea King (HAS|HC|HU|HAR|AEW|ASaC|Mk)", "Westland Sea King"), (r"Wessex", "Westland Wessex"),
    # no article describes these units: leave them unmatched rather than take a wrong one
    (r"^M21-class|^SH-6$", "-"),
    (r"^Marconi-class$|^Archimede-class$", "-"),
    (r"^WZ-10$", "-"),  # a jet drone in the game, not the Z-10 helicopter (whose PLA designation is also WZ-10)
    (r"UH-15|EC725|H225M|Super Cougar", "Eurocopter EC725"),  # Italian nuclear submarines that were never built
)]


def known(name):
    return next((art for rx, art in KNOWN if rx.search(name)), "")


def map_units():
    """Search an article for every unit MNO places that units.tsv does not list; writes units-auto.tsv."""
    import consistency_audit as ca  # same folder
    rows = ca.collect()
    use = ca.usage({r["unit_id"] for r in rows})
    curated = {u["unit_id"] for u in units() if u["mapping"] == "curated"}
    todo = sorted((r for r in rows if use.get(r["unit_id"], 0) and r["name"] and r["unit_id"] not in curated
                   and not r["unit_id"].startswith(("civ_", "all_"))), key=lambda r: -use.get(r["unit_id"], 0))
    out = []
    for n, r in enumerate(todo):
        # searches are cached, so a rerun re-picks every unit with the current rules at no network cost
        kind = "aircraft" if r["kind"] == "aircraft" else "vessel"
        q = query_of(r["name"])
        ok = lambda t, kind=kind, typ=r["type"]: title_ok(kind, typ, t)
        word = TYPE_GROUPS.get(TYPE_GROUP.get(r["type"], ""), ("",))[0] if kind == "vessel" else ""
        tries = ([f"{q} {word}"] if word and word.split()[0] not in q.lower() else []) + [q] + \
                [f"{q} {'aircraft' if kind == 'aircraft' else 'ship'}"]
        art, titles = known(r["name"]), []
        for query in ([] if art else tries):
            titles = search(query)
            art = pick(q, titles, ok)
            if art:
                break
        art = "" if art == "-" else art
        out.append([r["unit_id"], kind, art.replace(" ", "_"), q, r["type"], " | ".join(titles[:3])])
        print(f"[{n + 1}/{len(todo)}] {r['unit_id']}: {q!r} -> {art or '-'}", flush=True)
        if n % 20 == 0:
            write_auto(out)
    write_auto(out)


def write_auto(out):
    AUTO.write_text("unit_id\tkind\tarticle\tquery\ttype\tsearch_results\n"
                    + "".join("\t".join(r) + "\n" for r in sorted(out)), encoding="utf-8")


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


def numbers(s, units_rx, euro=False):
    """Figures followed by a unit. euro=True reads '3.500 t' as 3,500 t (a dot as thousands separator)."""
    s = expand_convert(s)
    out = []
    for m in re.finditer(NUM + r"\s*(?:" + units_rx + r")\b", s, flags=re.I):
        x = m.group(1)
        out.append(float(x.replace(".", "")) if euro and re.fullmatch(r"\d{1,3}\.\d{3}", x) else float(x.replace(",", "")))
    return out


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
        D = numbers(g("displacement"), r"t|tons|tonnes|long tons|LT|tonnes full load", euro=True)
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
    eng = one("eng1 number")
    if eng:
        out["engines"] = (eng, "engines", g("eng1 number"))
    for fig, kn_key, lbf_key, what in (("thrust_kn", "eng1 kn", "eng1 lbf", "dry"),
                                       ("thrust_ab_kn", "eng1 kn-ab", "eng1 lbf-ab", "afterburner")):
        kn, lbf = one(kn_key), (one(lbf_key) or 0) * 0.00444822
        if kn and lbf and abs(kn - lbf) > 0.05 * max(kn, lbf):
            # the infobox contradicts itself (Super Hornet: 13,000 lbf = 57.8 kN next to 62.3 kN): accept the span
            lo, hi = sorted((kn, lbf))
            out[fig] = (round(kn, 1), f"kN per engine, {what} (the article also gives {lbf:.1f} kN in lbf)",
                        f"{lo:.1f} - {hi:.1f} kN ({g(kn_key)} kN; {g(lbf_key)} lbf)")
        elif kn or lbf:
            out[fig] = (round(kn or lbf, 1), f"kN per engine, {what}", g(kn_key) or g(lbf_key))
    power = one("eng1 kw") or (one("eng1 shp") or one("eng1 hp") or 0) * 0.7457
    if power:
        out["power_kw"] = (round(power), "kW per engine", g("eng1 kw") or g("eng1 shp") or g("eng1 hp"))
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
        thrust, ab, power = (num("Performance", "PerEngineMaxThrust"), num("Performance", "PerEngineMaxAfterburnerThrust"),
                             num("Performance", "PerEngineMaxPower"))
        vals.update({"engines": num("Performance", "EngineCount"), "thrust_kn": thrust / 1000 if thrust else None,
                     "thrust_ab_kn": ab / 1000 if ab else None, "power_kw": power / 1000 if power else None})
        if vals["empty_kg"] and vals["fuel_kg"]:
            vals["empty_plus_fuel_kg"] = round(vals["empty_kg"] + vals["fuel_kg"])
        if rng:
            where["SpeedAndRange_Cruise"] = ("Performance", "SpeedAndRange_Cruise")
    key_of = {"length_m": "Length", "beam_m": "Beam", "displacement_t": "Displacement",
              "max_speed_kn": "MaxForwardVelocity" if u["kind"] == "vessel" else "MaxSpeedAtSeaLevel",
              "ceiling_ft": "Ceiling", "span_m": "WingSpan", "empty_kg": "EmptyMass", "fuel_kg": "MaxFuel",
              "range_km": "SpeedAndRange_Cruise", "empty_plus_fuel_kg": "EmptyMass", "engines": "EngineCount",
              "thrust_kn": "PerEngineMaxThrust", "thrust_ab_kn": "PerEngineMaxAfterburnerThrust",
              "power_kw": "PerEngineMaxPower"}
    return e, vals, {fig: where.get(k) for fig, k in key_of.items()}


def in_published_range(gv, raw, fig):
    """True when the article gives a span ('28.9-39.7 kN', '6,700-7,200 t') and the game value is in it."""
    m = re.search(NUM + r"\s*(?:-|–|to)\s*" + NUM, expand_convert(raw or ""))
    if gv is None or not m or fig in ("engines",):
        return False
    lo, hi = sorted(float(x.replace(",", "")) for x in m.groups())
    tol = TOLERANCE.get(fig, 0)
    return lo > 0 and lo * (1 - tol) <= gv <= hi * (1 + tol)


VARIANT_FIGS = {"length_m": lambda raw: numbers(raw, r"m|metres|meters"),
                "beam_m": lambda raw: numbers(raw, r"m|metres|meters"),
                "displacement_t": lambda raw: numbers(raw, r"t|tons|tonnes|long tons|LT|tonnes full load", euro=True),
                "max_speed_kn": lambda raw: numbers(raw, r"kn|knots|kt")}
FLOOR = re.compile(r"in excess of|or over|\bover\b|more than|or more|\d\s*\+|exceed|at least|\bplus\b", re.I)
GAME_KEY = {"length_m": "[General] Length", "beam_m": "[General] Beam", "displacement_t": "[Physics] Displacement",
            "max_speed_kn": "[Physics] MaxForwardVelocity", "ceiling_ft": "Ceiling", "span_m": "WingSpan",
            "empty_kg": "EmptyMass", "fuel_kg": "MaxFuel", "range_km": "SpeedAndRange_Cruise range",
            "empty_plus_fuel_kg": "EmptyMass + MaxFuel", "engines": "EngineCount", "thrust_kn": "PerEngineMaxThrust / 1000",
            "thrust_ab_kn": "PerEngineMaxAfterburnerThrust / 1000", "power_kw": "PerEngineMaxPower / 1000"}
TOLERANCE = {"length_m": 0.05, "beam_m": 0.05, "displacement_t": 0.15, "max_speed_kn": 0.08,
             "ceiling_ft": 0.10, "span_m": 0.05, "empty_kg": 0.10, "fuel_kg": 0.10, "range_km": 0.25,
             "empty_plus_fuel_kg": 0.0, "engines": 0.0, "thrust_kn": 0.15, "thrust_ab_kn": 0.15, "power_kw": 0.15}
NOTE = {
    ("aircraft", "max_speed_kn"): "published maximum is usually at altitude; the game key is the sea-level maximum",
    ("aircraft", "range_km"): "published range may be ferry or with external fuel; the game's cruise range is clean internal fuel",
    ("aircraft", "empty_plus_fuel_kg"): "empty mass plus full internal fuel; above the maximum take-off weight leaves no payload",
    ("aircraft", "thrust_kn"): "since 0.9.3 thrust against drag sets the computed step speeds",
    ("aircraft", "engines"): "the game multiplies per-engine thrust by this count",
    ("aircraft", "power_kw"): "turboprop power in the game is in watts (PerEngineMaxPower)",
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
            if fig == "power_kw" and gv is None and pv and game.get("thrust_kn") and game.get("power_kw") is None:
                # a turboprop whose power was typed into the thrust key (watts read as newtons)
                row_note = (f"PerEngineMaxPower is not set; PerEngineMaxThrust {game['thrust_kn'] * 1000:g} looks like "
                            f"the power in watts, which the game reads as {game['thrust_kn']:g} kN of jet thrust")
                rows.append({"unit_id": u["unit_id"], "kind": u["kind"], "variant": u["variant"], "mapping": u["mapping"],
                             "article": a["title"], "figure": fig, "game_key": "PerEngineMaxThrust (power typed as thrust)",
                             "game_value": "", "game_file": str(Path(e.set_by(*where["thrust_kn"])).relative_to(ROOT))
                             if where.get("thrust_kn") else "", "published_value": f"{pv:g}", "published_unit": punit,
                             "difference": "", "flag": "check", "note": row_note, "published_text": raw[:240],
                             "source": a["permalink"], "source_revision_time": a["revision_time"], "retrieved": a["retrieved"]})
                flagged.append(rows[-1])
                continue
            if gv is None and fig in ("engines", "thrust_kn", "thrust_ab_kn", "power_kw"):
                continue  # helicopters and some mods describe engines with other keys
            if u["kind"] == "vessel" and fig in ("ceiling_ft", "span_m", "empty_kg", "fuel_kg", "range_km",
                                                 "empty_plus_fuel_kg", "engines", "thrust_kn", "thrust_ab_kn", "power_kw"):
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
            elif in_published_range(gv, raw, fig):
                flag = "ok (within the published range)"
            elif fig == "thrust_kn" and "thrust_ab_kn" not in pub and game.get("thrust_ab_kn") and \
                    abs(game["thrust_ab_kn"] - pv) <= TOLERANCE[fig] * pv:
                # one thrust figure in the infobox, and it is the game's afterburner value (J-11B: 132 kN)
                flag = "ok (the article's one figure is the afterburning thrust)"
            elif u["kind"] == "vessel" and fig in VARIANT_FIGS and \
                    any(abs(gv - x) <= TOLERANCE[fig] * x for x in VARIANT_FIGS[fig](raw)):
                # 'Diesel-electric: 1,900 t *Nuclear: 6,000 t', '2,400 t (surfaced) * 2,600 t (submerged)'
                flag = "ok (matches one of the published figures)"
            elif fig in ("max_speed_kn", "ceiling_ft") and delta > 0 and FLOOR.search(expand_convert(raw)):
                # navies publish warship and submarine speeds as a floor ("in excess of 30 knots", "25+")
                flag = "ok (published as a minimum)"
            else:
                flag = "check" if abs(delta) > TOLERANCE[fig] else "ok"
            src = e.set_by(*where[fig]) if (e and where.get(fig)) else None
            row = {"unit_id": u["unit_id"], "kind": u["kind"], "variant": u["variant"], "mapping": u["mapping"],
                   "article": a["title"], "figure": fig,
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
    # An article about another ship or aircraft (the 1912 Kongo battlecruiser for the Kongo DDG) differs on
    # every size figure at once; a wrong value in the game file differs on one. Two size figures more than
    # 40% off mark the match itself as doubtful, and those rows are read as a mapping question first, unless
    # another size figure agrees (Pohang PCC-756: 1,220 t as published, but a 130 m hull in the game file).
    size = {"length_m", "beam_m", "displacement_t", "span_m", "empty_kg"}
    off, agrees = defaultdict(int), set()
    for r in rows:
        if r["figure"] in size and r["difference"] and abs(float(r["difference"].rstrip("%"))) > 40:
            off[r["unit_id"]] += 1
        if r["figure"] in size and r["flag"].startswith("ok"):
            agrees.add(r["unit_id"])
    for r in rows:
        if r["flag"] == "check" and off[r["unit_id"]] >= 2 and r["mapping"] == "auto" and r["unit_id"] not in agrees:
            r["flag"] = "check mapping"
    flagged = [r for r in rows if r["flag"] == "check"]
    doubtful = sorted({(r["unit_id"], r["article"]) for r in rows if r["flag"] == "check mapping"})
    cols = list(rows[0])
    with SHEET.open("w", encoding="utf-8", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=cols, lineterminator="\n")
        w.writeheader()
        w.writerows(rows)
    write_review(rows, flagged, doubtful)
    print(f"{len(rows)} figures for {len({r['unit_id'] for r in rows})} units; {len(flagged)} to check; "
          f"{len(doubtful)} units matched to a doubtful article")


def owner(path):
    """Who sets a value: a SEST pack, a Workshop mod or the base game."""
    parts = path.split("/")
    if len(parts) > 2 and parts[0] == "integration":
        return f"SEST {parts[1]}"
    if len(parts) > 2 and parts[0] == "mods-source":
        return "base game" if parts[1] == "_vanilla" else f"mod {parts[1]}"
    return path


def write_review(rows, flagged, doubtful=()):
    import consistency_audit as ca  # same folder
    use = ca.usage({r["unit_id"] for r in rows})
    n_units = len({r["unit_id"] for r in rows})
    ok = sum(r["flag"].startswith("ok") for r in rows)
    lines = ["# Unit figures against published sources", "",
             f"{n_units} units that MNO places, {len(rows)} figures: {ok} agree within tolerance, "
             f"{len(flagged)} differ by more than it. Built by build_unit_references.py from extracts.json "
             "(Wikipedia revisions linked per row, which cite the navies' and makers' figures). "
             "Tolerances: dimensions 5%, speed 8%, ceiling and weights 10%, displacement 15%, range 25%; "
             "empty mass plus full fuel must not pass the maximum take-off weight.", "",
             "A difference is a question for the unit's owner, not an error by itself: the game's keys do not "
             "always mean what the published figure means (see the note column), and a mod author may have "
             "chosen a value on purpose. Units in units.tsv were matched to their article by hand (curated); "
             "the others by search (auto, see units-auto.tsv): read the article column before the figure. "
             "Nothing here changes a game file.", ""]
    for title, sel in (("Curated matches", lambda r: r["mapping"] == "curated"),
                       ("Matched by search", lambda r: r["mapping"] != "curated")):
        part = [r for r in flagged if sel(r)]
        lines += [f"## {title}: {len(part)} figures on {len({r['unit_id'] for r in part})} units", "",
                  "| Unit | Placed | Figure | Game | Published | Diff | Set by | Article |", "|---|---|---|---|---|---|---|---|"]
        for r in sorted(part, key=lambda r: (-use.get(r["unit_id"], 0), r["unit_id"], r["figure"])):
            lines.append(f"| {r['unit_id']} | {use.get(r['unit_id'], 0)} | {r['figure']} | {r['game_value']} "
                         f"| {r['published_value']} {r['published_unit'].split(' ')[0]} | {r['difference']} "
                         f"| {owner(r['game_file'])} | [{r['article']}]({r['source']}) |")
        lines.append("")
    if doubtful:
        lines += [f"## Doubtful matches: {len(doubtful)} units", "",
                  "Two or more size figures more than 40% away from the article: most likely the search found "
                  "another ship or aircraft. Their rows are flagged `check mapping` in UNIT-REFERENCES.csv; "
                  "match them by hand in units.tsv before reading their figures.", ""]
        lines += [f"* {uid}: {art}" for uid, art in doubtful]
    REVIEW.write_text("\n".join(lines) + "\n", encoding="utf-8")


if __name__ == "__main__":
    if sys.argv[1:] == ["fetch"]:
        fetch()
    elif sys.argv[1:] == ["reparse"]:
        reparse()
    elif sys.argv[1:] == ["map"]:
        sys.path.insert(0, str(HERE))
        map_units()
    elif not sys.argv[1:]:
        report()
    else:
        sys.exit(__doc__)
