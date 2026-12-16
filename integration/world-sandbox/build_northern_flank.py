#!/usr/bin/env python3
"""GCO: Northern Flank 2028, a regional campaign cut from Global Command Operations.

    python3 integration/world-sandbox/build_regions.py      (builds GCO, then this)

Global Command Operations (GCO) is one war across the world. Northern Flank
is the same war inside 50-81N and 35W-60E: the North Atlantic approaches, the
Greenland Sea and the GIUK gap, the Norwegian and Barents Seas, the North Sea
and the Baltic, on a map Dynamic Campaign Mod draws at the scale of its own
Atlantic campaigns.

It is cut from GCO's generated campaign.json every time GCO is built and is
never edited by hand, so GCO's forces, buy list, prices, ranks, convoys,
ground forces and texts flow through unchanged (owner, 29 Nov 2026: the buy
list is every blue and red unit, at GCO's standard credit values). What it
adds is only what a smaller map needs:

- the bases, forces and patrols inside the bounds, with each base whose
  supply depot lies outside re-pointed to the nearest depot of its side
  inside;
- a yard in the theatre for every nation of both sides, so a ship bought
  for any of them is delivered to a naval depot here. Without one, Dynamic
  Campaign Mod 1.0.5's Shipyards.YardFor falls back to the side's first
  depot, which for red is Olenya, an air base;
- five sea regions, five fleets and seven Career starts of its own (four
  of them GCO's, taken from its generated campaign by id);
- its own sea lanes, airways and map labels: GCO's run outside the bounds;
- one force GCO does not have: a US carrier strike group in the Norwegian
  Sea.

Its id is not GCO's, so a GCO save never opens it, and SEST's GCO-only
runtime features (WorldBattleBriefing, WorldSideChoice, WorldOpeningBriefing)
leave it alone: its battles have Dynamic Campaign Mod's own text briefings.

Everything placed here is a scenario choice, as in GCO.
"""
import copy
import json
import math
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import command_structure as cs  # noqa: E402

CAMPAIGN_ID = "sest.world_sandbox_2028.northern_flank"
FOLDER = "sest-gco-northern-flank-2028"
NAME = "GCO: Northern Flank 2028"
# GCO's world weather beside the campaign (world_climate.py, read by runtime/WorldClimate.cs),
# under an id of its own so its weather model is its own.
CLIMATE_ID = "sest-world-northern-flank"
REGIONS_FILE = "sea_regions_northern_flank.json"
VALIDATOR = HERE / "check_dynamic_campaign.py"
BOUNDS = (50.0, 81.0, -35.0, 60.0)          # south, north, west, east
# The scale of Dynamic Campaign Mod's own Atlantic campaigns.
VIEW = {"lat": 64.0, "lon": 12.0, "pixelsPerDegree": 22.0}

# id: (name, [(south, north, west, east), ...]). They do not overlap, and
# every water point inside the bounds falls in exactly one of them except the
# lakes in INLAND (command_structure.check proves both on the land mask).
REGIONS = {
    "greenland_giuk": ("Greenland Sea and GIUK Gap", [(60, 81, -35, -6)]),
    "northeast_atlantic": ("North Atlantic Approaches", [(50, 60, -35, -6)]),
    "norwegian_barents": ("Norwegian, Barents and White Seas", [(66, 81, -6, 60), (63, 66, 32, 45)]),
    "north_sea": ("North Sea and Norwegian Coast", [(50, 66, -6, 10.5), (61, 66, 10.5, 15)]),
    "baltic": ("Baltic Sea and Gulf of Bothnia", [(50, 61, 10.5, 32), (61, 66, 15, 32)]),
}

# Water no fleet can reach: (name, south, north, west, east). None: the land
# mask has no lake outside the regions here, checked down to a 0.25-degree
# grid (tools/tests/test_northern_flank.py runs it at 0.5).
INLAND = []

# (id, name, navy, side, base, depot, [regions]): navy ids from Dynamic
# Campaign Mod's own commander book (tools/tests/test_world_commander_book.py).
FLEETS = [
    ("royal_navy", "Royal Navy Fleet", "rn", "blue", "home_uk_portsmouth", "home_uk_portsmouth",
     ["greenland_giuk", "northeast_atlantic", "north_sea"]),
    ("royal_norwegian_navy", "Royal Norwegian Navy", "rnon", "blue", "home_nor_haakonsvern",
     "home_nor_haakonsvern", ["norwegian_barents"]),
    ("german_navy", "German Navy", "bundesmarine", "blue", "home_deu_wilhelmshaven", "home_deu_wilhelmshaven",
     ["baltic"]),
    ("northern_fleet", "Northern Fleet", "soviet", "red", "home_rus_severomorsk", "home_rus_severomorsk",
     ["norwegian_barents", "greenland_giuk", "northeast_atlantic"]),
    ("baltic_fleet", "Baltic Fleet", "soviet", "red", "home_rus_baltiysk", "home_rus_baltiysk",
     ["north_sea", "baltic"]),
]

# GCO's own Career starts that lie inside the bounds, taken by id.
GCO_STARTS = ("gco_us_kola", "gco_uk_giuk", "gco_ru_bear_gap", "gco_ru_north_channel")

# Starts of its own, shaped as command_structure.CAREER_STARTS. Plain ASCII
# names: the game's map font is not checked for other letters.
STARTS = [
    ("nf_no_vestfjorden", "Vestfjorden, off Bodo", ["Norway"], "tf", "easy", 67.6, 13.9,
     cs._hold("Hold Vestfjorden",
              "Vestfjorden leads to Narvik's ore port and to Evenes, where Norway's P-8 Poseidons fly from. "
              "Take station within 30 nm of the marked point and keep a ship there for 12 hours in all within "
              "2 days. Expect Northern Fleet submarines in the approaches and bombers from the Kola.",
              68.05, 15.0, 30, 12, 2)),
    ("nf_de_fehmarn", "Fehmarn Belt", ["Germany"], "tf", "medium", 54.6, 11.3,
     cs._hold("Hold the Bornholm Gap",
              "The Baltic Fleet's way west from Baltiysk, and NATO's way east to the Baltic states, runs between "
              "Bornholm and the Swedish coast. Take station within 30 nm of the marked point and keep a ship there "
              "for 12 hours in all within 2 days. Expect Su-30SMs from Chkalovsk and corvettes with Kalibr "
              "missiles.", 55.25, 14.45, 30, 12, 2)),
    ("nf_ru_gdansk", "Gdansk Bay, west of Baltiysk", ["Russia"], "tf", "medium", 54.9, 19.6,
     cs._hold("Hold the waters east of Gotland",
              "Gotland and NATO's ships out of Karlskrona can close the central Baltic to the fleet. Take station "
              "within 40 nm of the marked point east of Gotland and keep a ship there for 18 hours in all within "
              "3 days. Expect Gripens from Ronneby, Visby corvettes and German submarines.",
              57.3, 19.6, 40, 18, 3)),
]

# Forces GCO does not have; key order as GCO's forces.
EXTRA_FORCES = [
    {"name": "CVN-78 Gerald R. Ford carrier strike group", "side": "blue", "base": "home_uk_portsmouth",
     "type": "Surface", "at": [67.5, 6.0],
     "units": ["usn_cvn_ford", "usn_ddg_burke_f2a_099_late x2", "usn_take_lewis_clark"], "cargo": "full"},
]

# Where a nation with no yard inside the bounds takes delivery.
THEATRE_YARD = {"blue": "home_uk_portsmouth", "red": "home_rus_severomorsk"}

LABELS = [("North Atlantic", 55.0, -25.0), ("GIUK Gap", 62.8, -12.0), ("Greenland Sea", 75.0, -5.0),
          ("Norwegian Sea", 68.0, 3.0), ("Barents Sea", 73.0, 40.0), ("North Sea", 56.0, 3.0),
          ("Baltic Sea", 56.0, 18.5)]

# Civil sea lanes: every leg is checked as water (check_dynamic_campaign.py).
LANES = [
    ("Dover Strait to the German Bight", 4,
     [(50.25, -1.0), (50.6, 0.6), (51.05, 1.55), (51.6, 2.3), (52.6, 3.2), (53.7, 5.5), (54.0, 7.6)]),
    ("Skagerrak and the Great Belt", 3,
     [(57.0, 7.0), (57.9, 9.5), (57.95, 10.9), (57.2, 11.4), (56.2, 11.1), (55.6, 11.0), (55.33, 11.05),
      (54.95, 11.0), (54.8, 10.95), (54.65, 10.95), (54.6, 11.1)]),
    ("Southern Baltic", 3,
     [(54.6, 11.1), (54.5, 11.5), (54.75, 12.6), (55.1, 13.5), (54.85, 14.8), (55.2, 16.5), (55.6, 18.5),
      (56.5, 19.8), (57.5, 20.0)]),
    ("Gulf of Finland", 2,
     [(57.5, 20.0), (58.6, 21.3), (59.4, 22.6), (59.6, 24.0), (59.9, 26.0), (60.0, 28.0), (60.0, 28.8)]),
    ("Norwegian coast to the Kola", 2,
     [(60.5, 4.2), (62.5, 4.5), (64.5, 8.5), (67.0, 11.0), (69.0, 14.0), (70.5, 18.5), (71.4, 25.0),
      (71.5, 28.0), (71.0, 31.5), (70.0, 33.4), (69.45, 33.55)]),
    ("North Atlantic to the North Channel", 2,
     [(56.0, -30.0), (56.0, -15.0), (55.9, -9.0), (55.6, -6.6), (55.2, -5.6), (54.3, -5.0)]),
    ("Iceland, the GIUK gap and the North Sea", 1,
     [(63.9, -23.0), (63.0, -20.5), (62.0, -10.0), (60.7, -4.0), (59.5, -1.6), (58.0, 1.0), (56.5, 3.5),
      (54.5, 5.5)]),
]

# Airways between real airports, with airlines that fly them (the civ_a320,
# civ_a330 and civ_a380 squadrons' liveries, language_en/aircraft_names.ini).
AIRWAYS = [
    ("London - Amsterdam - Copenhagen", 2, [(51.47, -0.45), (52.31, 4.76), (55.62, 12.65)],
     ["civ_a320/Squadron5", "civ_a330/Squadron47", "civ_a320/Squadron39"]),
    ("London - Oslo - Bergen", 1, [(51.47, -0.45), (60.19, 11.1), (60.29, 5.22)],
     ["civ_a320/Squadron5", "civ_a320/Squadron54"]),
    ("Copenhagen - Stockholm - Helsinki", 1, [(55.62, 12.65), (59.65, 17.92), (60.32, 24.96)],
     ["civ_a330/Squadron36", "civ_a320/Squadron9"]),
    ("London - Keflavik", 1, [(51.47, -0.45), (63.99, -22.61)],
     ["civ_a330/Squadron76", "civ_a330/Squadron74", "civ_a330/Squadron8"]),
    ("Dublin - North Atlantic tracks", 1, [(53.42, -6.27), (55.0, -15.0), (56.0, -35.0)],
     ["civ_a330/Squadron3", "civ_a330/Squadron2", "civ_a380/Squadron3"]),
    ("St Petersburg - Kaliningrad", 1, [(59.8, 30.26), (54.89, 20.59)], ["civ_a320/Squadron36"]),
]

DESCRIPTION = (
    "October 2028. Global Command Operations' war on NATO's northern flank: the North Atlantic approaches, "
    "the GIUK gap, the Norwegian and Barents Seas, the North Sea and the Baltic.\n\n"
    "Command either coalition's fleets as Theatre Commander, or start a Career as one officer of a navy you "
    "choose. The forces, buy list and prices are GCO's inside 50-81N and 35W-60E, with five fleets of its own "
    "and seven Career starts. F11 shows combat costs.\n\n"
    "A hypothetical scenario: alignments, access and forces are design assumptions. Requires the SEST "
    "collection.")

SITUATION = {
    "blue": [
        "1 October 2028. The confrontation with Russia has reached NATO's northern flank. Northern Fleet "
        "submarines and bombers threaten the Atlantic sea lines, and the Baltic Fleet lies at Baltiysk on the "
        "alliance's doorstep.",
        "Keep the GIUK gap and the Norwegian Sea closed to the Northern Fleet, hold the Baltic approaches and "
        "see the reinforcement shipping through to Europe."],
    "red": [
        "1 October 2028. NATO has gathered its northern fleets. The Northern Fleet must hold its bastion in the "
        "Barents Sea, and the Baltic Fleet the approaches to Kaliningrad and St Petersburg.",
        "Keep NATO out of the Barents Sea, reach the Atlantic sea lines through the GIUK gap and keep the "
        "Baltic open for the fleet."],
}
GUIDE_WAR = ("October 2028. The war at sea on NATO's northern flank, from the GIUK gap to the Baltic. Forces, "
             "access and alignments are hypothetical.")


def inside(lat, lon):
    s, n, w, e = BOUNDS
    return s <= lat <= n and w <= lon <= e


def gc_nm(a, b):
    """Great-circle distance in nautical miles between two (lat, lon)."""
    la1, lo1, la2, lo2 = map(math.radians, (a[0], a[1], b[0], b[1]))
    h = math.sin((la2 - la1) / 2) ** 2 + math.cos(la1) * math.cos(la2) * math.sin((lo2 - lo1) / 2) ** 2
    return 2 * 3440.065 * math.asin(math.sqrt(h))


def _ids(text):
    return [i.strip() for i in text.split(",") if i.strip()]


def regions_file():
    return cs.regions_file(REGIONS, name="Northern Flank", comment=(
        "GCO: Northern Flank 2028's sea regions for Dynamic Campaign Mod, the same for both sides; built by "
        "integration/world-sandbox/build_northern_flank.py. Rectangles inside 50-81N, 35W-60E."))


def fleets():
    out = []
    for fid, name, navy, side, base, depot, regions in FLEETS:
        out.append({"id": fid, "name": name, "navy": navy, "side": side, "base": base, "depot": depot,
                    "regions": list(regions)})
    return out


def career_starts(gco):
    theirs = {s["id"]: s for s in gco["careerStarts"]["starts"]}
    missing = [sid for sid in GCO_STARTS if sid not in theirs]
    if missing:
        raise ValueError("GCO no longer has the Career starts " + ", ".join(missing))
    own = [{"id": sid, "name": name, "nations": list(nations), "kind": kind, "difficulty": diff,
            "lat": lat, "lon": lon, "firstOrder": dict(order)}
           for sid, name, nations, kind, diff, lat, lon, order in STARTS]
    return {"budget": gco["careerStarts"]["budget"], "subsMost": gco["careerStarts"]["subsMost"],
            "starts": [copy.deepcopy(theirs[sid]) for sid in GCO_STARTS] + own}


def yards(gco, kept):
    """Every nation of both sides gets yards inside the bounds: GCO's own where
    they lie inside, else the side's theatre yard (THEATRE_YARD)."""
    side_of = {n: s["id"] for s in gco["sides"] for n in s["nations"]}
    nations = list(gco["yards"]) + [n for s in gco["sides"] for n in s["nations"] if n not in gco["yards"]]
    out = {}
    for nation in nations:
        ids = [i for i in _ids(gco["yards"].get(nation, "")) if i in kept]
        out[nation] = ", ".join(ids or [THEATRE_YARD[side_of[nation]]])
    return out


def build(gco):
    """Northern Flank as a dict: GCO cut to the bounds plus this file's own parts."""
    if gco["id"] == CAMPAIGN_ID:
        raise ValueError("build from GCO, not from Northern Flank")
    nf = copy.deepcopy(gco)
    s, n, w, e = BOUNDS
    nf.update(id=CAMPAIGN_ID, name=NAME, description=DESCRIPTION)
    nf["bounds"] = {"latMin": s, "latMax": n, "lonMin": w, "lonMax": e}
    nf["view"] = dict(VIEW)

    nf["bases"] = [b for b in nf["bases"] if inside(b["lat"], b["lon"])]
    kept = {b["id"]: b for b in nf["bases"]}
    for b in nf["bases"]:
        if "supplyFrom" in b and b["supplyFrom"] not in kept:
            depots = [d for d in nf["bases"] if d.get("depot") and d["side"] == b["side"]]
            b["supplyFrom"] = min(depots, key=lambda d: (gc_nm((b["lat"], b["lon"]), (d["lat"], d["lon"])),
                                                         d["id"]))["id"]
        if b.get("port") and b["port"] not in kept:
            raise ValueError(f"base {b['id']}'s port {b['port']} is outside the bounds")

    nf["forces"] = [f for f in nf["forces"] if f["base"] in kept]
    for f in nf["forces"]:
        if "at" in f and not inside(*f["at"]):
            raise ValueError(f"force {f['name']} starts outside the bounds")
    names = {f["name"] for f in nf["forces"]}
    for f in EXTRA_FORCES:
        if f["name"] in names or f["base"] not in kept:
            raise ValueError("invalid extra force: " + f["name"])
        nf["forces"].append(copy.deepcopy(f))
    names = {f["name"] for f in nf["forces"]}
    nf["patrols"] = [p for p in nf["patrols"] if p["force"] in names]
    for p in nf["patrols"]:
        if not all(inside(*pt) for pt in p["points"]):
            raise ValueError(f"patrol of {p['force']} leaves the bounds")

    nf["labels"] = [{"text": t, "lat": la, "lon": lo} for t, la, lo in LABELS]
    nf["yards"] = yards(gco, kept)
    choices = {}
    for unit, ids in gco["yardChoices"].items():
        mine = [i for i in _ids(ids) if i in kept]
        if len(mine) >= 2:
            choices[unit] = ", ".join(mine)
    nf["yardChoices"] = choices
    nf["aircraftYards"] = {nation: ", ".join(mine) for nation, ids in gco["aircraftYards"].items()
                           for mine in [[i for i in _ids(ids) if i in kept]] if mine}

    for side, lines in SITUATION.items():
        nf["story"]["opening"][side]["situation"] = list(lines)
    nf["texts"]["guideWar"] = GUIDE_WAR

    traffic = nf["traffic"]
    traffic["lanes"] = [{"name": nm, "weight": wt, "points": [list(p) for p in pts]} for nm, wt, pts in LANES]
    traffic["airways"] = [{"name": nm, "weight": wt, "suspended": False, "points": [list(p) for p in pts],
                           "airliners": list(al)} for nm, wt, pts, al in AIRWAYS]
    traffic["airliners"] = sorted({a for _n, _w, _p, al in AIRWAYS for a in al},
                                  key=lambda a: (a.split("/")[0], int(a.rsplit("Squadron", 1)[1])))

    nf["seaRegions"] = REGIONS_FILE
    nf["fleets"] = fleets()
    nf["careerStarts"] = career_starts(gco)
    import build_dynamic_campaign       # the campaign checker's land mask
    cs.check(nf, is_water=build_dynamic_campaign.is_water, regions=REGIONS, bounds=BOUNDS, inland=INLAND,
             label="Northern Flank command structure")
    return nf


def render(campaign):
    """build_dynamic_campaign.py's serialisation, as GCO's."""
    return json.dumps(campaign, indent=2, ensure_ascii=True) + "\n"


def climate():
    """GCO's world-weather sidecar (world_climate.document()) under this campaign's id and name."""
    import world_climate
    doc = world_climate.document()
    doc.update(id=CLIMATE_ID, name="World weather: Northern Flank")
    errors = world_climate.check(doc)
    if errors:
        raise ValueError("; ".join(errors))
    return doc


def write(gco, pack):
    """Write campaign.json, its world-weather sidecar and the regions file into the
    pack's dynamic_campaigns folder, then run the campaign checker on the result."""
    nf = build(gco)
    output = pack / FOLDER / "campaign.json"
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(render(nf), encoding="utf-8")
    import world_climate
    (output.parent / world_climate.FILE_NAME).write_text(world_climate.render(climate()), encoding="utf-8",
                                                         newline="\n")
    # Dynamic Campaign Mod reads "seaRegions" from beside the campaign folders.
    (pack / REGIONS_FILE).write_text(render(regions_file()), encoding="utf-8")
    result = subprocess.run([sys.executable, str(VALIDATOR), str(output)], capture_output=True, text=True)
    if result.returncode:
        raise ValueError(result.stdout + result.stderr)
    return nf


if __name__ == "__main__":
    import build_regions
    pack = build_regions.PACK
    gco = json.loads((pack / "sest-world-regions-2028" / "campaign.json").read_text(encoding="utf-8"))
    nf = write(gco, pack)
    print(f"{NAME}: {len(nf['bases'])} bases; {len(nf['forces'])} forces; {len(nf['patrols'])} patrols; "
          f"{len(nf['catalogue'])} buy entries; {len(nf['careerStarts']['starts'])} Career starts")
