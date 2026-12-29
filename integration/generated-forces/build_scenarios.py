#!/usr/bin/env python3
"""Build the generated-forces scenarios.

A scenario here fixes a sea area and a task and nothing else. Each force is a
handful of the game's own Dynamic Unit Generation slots, and the game fills
them afresh at every start (the scenario plays differently every time). What
this builder adds is the list each slot may draw from: the units of a force
group, a side and a year, read from every installed mod by forces.py.

Two things keep the lists current without anyone editing a mission:

  * every slot also carries DynamicGenerationMnoForce / ...MnoNations, and
    MNO Runtime works the list out again from the units loaded at that
    moment, so a mod's new ship joins in on the day its author publishes it;
  * the list written here is the floor: what a player without MNO Runtime,
    or with the setting off, draws from. It is capped (scenarios.json "cap")
    so a mission file stays readable.

    python3 integration/generated-forces/build_scenarios.py            # build
    python3 integration/generated-forces/build_scenarios.py --check    # built files are current
    python3 integration/generated-forces/build_scenarios.py --layout   # sea room of every theatre

The missions are written to missions/<folder>/ beside this file; the release
places that folder in the item's missions/ folder. Game facts behind the
layout are in forces.py's heading and the README.
"""
import argparse
import json
import math
import sys
from collections import OrderedDict
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
sys.path.append(str(ROOT / "integration" / "campaign"))     # coast.py

import forces  # noqa: E402

SCENARIOS = HERE / "scenarios.json"
FORMAT = "mno-generated-scenarios/1"
GEO = HERE / "geo"
OUT = HERE / "missions"
REPORT = HERE / "build-report.json"
SIDES = OrderedDict((("blue", "Taskforce1"), ("red", "Taskforce2"), ("neutral", "Neutral")))
PLURAL = {"Vessel": "Vessels", "Submarine": "Submarines", "Aircraft": "Aircraft", "Helicopter": "Helicopters"}
COMPASS = ("north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west")
PREP = ("AIRCRAFT AND UNIT PREPARATION|Choose Start preparation to close this message. Keep the simulation paused; "
        "select your ships on the map or in Formation Manager. Open each Flight Deck window and assign aircraft and "
        "loadouts. Set weapon status and individual sensor switches using the normal unit controls. When flight-deck "
        "timings are enabled, the native preparation phase finishes queued aircraft preparation at the first unpause. "
        "Review air-defence orders before unpausing; the operation clock and enemy action then begin.|Start preparation")
DRAW = ("Neither force is fixed: every start draws both afresh from the ships, submarines and aircraft in service "
        "in {year}, from every mod you have installed.")

# What each objective says. {red} is the opposing side's adjective, {where}
# the compass word of the bearing it comes from, {hours} the time allowed.
TEXT = {
    "sink_ships": {
        "brief": "{PLACE}, {year}. A {red} surface group is at sea to the {where} and closing on your force. "
                 "Find it and sink every ship in it within {hours} hours, and keep your own ships afloat.",
        "task": "Sink every {red} surface ship", "force": "Keep your own force afloat",
        "won": "The {red} group is sunk and the sea is yours.",
        "lost": "Your force is lost and the {red} group holds the sea.",
        "late": "{hours} hours have passed and {red} ships are still at sea. The group has slipped away.",
    },
    "convoy": {
        "brief": "{PLACE}, {year}. A convoy is yours to bring across to the circle marked on the map. {red} "
                 "surface raiders are at sea to the {where}, and a submarine may be waiting on the route. Bring at "
                 "least two of the merchant ships in within {hours} hours.",
        "task": "Bring at least two merchant ships into the marked circle", "force": "Lose no more than one merchant ship",
        "won": "The convoy is in. The masters are asking who their escort was.",
        "lost": "Two merchant ships are lost and the rest have turned back.",
        "late": "{hours} hours have passed and the convoy is still short of its destination.",
    },
    "barrier": {
        "brief": "{PLACE}, {year}. {red} submarines are coming through from the {where}, bound for the circle "
                 "marked on the map behind you. Hold the line for {hours} hours: sink them, or keep every one of "
                 "them out of the circle until the time is up.",
        "task": "Let no {red} submarine reach the marked circle", "force": "Keep your own force afloat",
        "won": "The barrier held. No submarine came through.",
        "lost": "A {red} submarine is through the barrier and into open water.",
        "late": "",
    },
    "raid": {
        "brief": "{PLACE}, {year}. {red} strike aircraft are inbound from the {where} for the ship your force is "
                 "built around. The raid will be over inside {minutes} minutes. Keep her afloat.",
        "task": "Keep the ship at the centre of your force afloat", "force": "Keep your own force afloat",
        "won": "The raid is beaten off and the ship at the centre of your force is untouched.",
        "lost": "The ship your force was built around is lost.",
        "late": "",
    },
}


def load(path=SCENARIOS):
    data = json.loads(Path(path).read_text(encoding="utf-8"), object_pairs_hook=OrderedDict)
    if data.get("format") != FORMAT:
        raise SystemExit(f"{path}: format {data.get('format')!r}, expected {FORMAT!r}")
    for kind in data["types"]:
        if kind["objective"] not in TEXT:
            raise SystemExit(f"{path}: {kind['name']}: no objective {kind['objective']!r}")
        for slot in kind["slots"]:
            for place in [slot["at"]] + list(slot.get("to", ())):
                if place not in data["layout"]["points"] and place not in data["layout"]["zones"]:
                    raise SystemExit(f"{path}: {kind['name']}: {slot['id']}: no point or zone {place!r}")
            if set(slot["count"]) != set(data["sizes"]):
                raise SystemExit(f"{path}: {kind['name']}: {slot['id']}: count needs one entry for each size")
    for theatre in data["theatres"]:
        if len(theatre["sizes"]) != len(data["types"]):
            raise SystemExit(f"{path}: {theatre['name']}: sizes needs one entry for each mission type")
    return data


# ------------------------------------------------------------------ geometry
#
# The game's mission plane counts one minute of longitude as a mile at every
# latitude (Utils.RelNMFromGeoPos, both builds), so a layout in "miles" is a
# layout in minutes of arc, and it is the same size in play in the Norwegian
# Sea as in the Coral Sea. Land is where it really is, so the coast check
# works in latitude and longitude and measures true miles, which is the
# stricter of the two at high latitude.

def plane(theatre, along, across):
    """[x east, z north] in the mission's plane for a layout position."""
    scale, bearing = float(theatre.get("scale", 1.0)), math.radians(theatre["axis"])
    a, c = along * scale, across * scale
    return (a * math.sin(bearing) + c * math.cos(bearing), a * math.cos(bearing) - c * math.sin(bearing))


def geo(theatre, xz):
    return (theatre["centre"][0] + xz[1] / 60.0, theatre["centre"][1] + xz[0] / 60.0)


def point(data, theatre, name):
    return plane(theatre, *data["layout"]["points"][name])


def corners(data, theatre, name):
    along, across, half_length, half_width = data["layout"]["zones"][name]
    return [plane(theatre, along + i * half_length, across + j * half_width)
            for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]


def centre_of(data, theatre, name):
    if name in data["layout"]["points"]:
        return point(data, theatre, name)
    return plane(theatre, *data["layout"]["zones"][name][:2])


def heading(a, b):
    """Compass bearing in the mission's plane from a to b, whole degrees."""
    return int(round(math.degrees(math.atan2(b[0] - a[0], b[1] - a[1])))) % 360


def used_places(data, kind):
    """The points and zones one mission type really uses."""
    out = []
    for slot in kind["slots"]:
        for place in [slot["at"]] + list(slot.get("to", ())):
            if place not in out:
                out.append(place)
    for extra in {"convoy": ["convoy_to"], "barrier": ["barrier_exit"]}.get(kind["objective"], []):
        if extra not in out:
            out.append(extra)
    return out


def layout_problems(data, theatre, coast):
    """Every place a ship or submarine uses that is ashore or too near it."""
    clear = float(theatre.get("clear_of_land_nm", data["clear_of_land_nm"]))
    wet = set()
    for kind in data["types"]:
        for slot in kind["slots"]:
            if slot["kind"] in ("Vessel", "Submarine"):
                wet.update([slot["at"]] + list(slot.get("to", ())))
        wet.update({"convoy": ["convoy_to"], "barrier": ["barrier_exit"]}.get(kind["objective"], []))
    out = []
    for name in sorted(wet):
        if name in data["layout"]["zones"]:
            ring = corners(data, theatre, name)
            spots = ring + [((ring[i][0] + ring[(i + 1) % 4][0]) / 2, (ring[i][1] + ring[(i + 1) % 4][1]) / 2)
                            for i in range(4)] + [centre_of(data, theatre, name)]
        else:
            spots = [point(data, theatre, name)]
        worst = None
        for spot in spots:
            lat, lon = geo(theatre, spot)
            ashore, miles = coast.check(lat, lon)
            miles = 0.0 if ashore else miles
            worst = miles if worst is None else min(worst, miles)
        if worst < clear:
            out.append(f"{theatre['name']}: {name} is {worst:.1f} NM from land (needs {clear:g})")
    return out


# --------------------------------------------------------------------- slots

class Slot:
    """One generation slot of one mission, with what it may draw."""

    def __init__(self, spec, low, high, groups, nations, pairs, floor):
        self.spec, self.low, self.high = spec, low, high
        self.groups, self.nations, self.pairs, self.floor = groups, nations, pairs, floor
        self.seed = ""
        self.section = ""

    @property
    def types(self):
        return len({unit.name for unit, _ in self.pairs})


def side_nations(rules, theatre, which):
    if which == "any":
        return []
    out = []
    for name in theatre[which]:
        for nation in forces.side(rules, name):
            if nation not in out:
                out.append(nation)
    return out


def plan(data, rules, units, theatre, kind, size):
    """(slots, reason): the slots of one mission, or why it cannot be built."""
    slots = []
    for spec in kind["slots"]:
        low, high = spec["count"][size]
        if high <= 0:
            continue
        groups = theatre.get("force", {}).get(f"{kind['name']}/{spec['id']}", spec["force"])
        nations = side_nations(rules, theatre, spec["nations"])
        pairs = forces.eligible(rules, units, spec["kind"], groups, nations, data["year"], spec.get("loadout", ""))
        if not pairs:
            if spec.get("optional"):
                continue
            wanted = " or ".join(groups) + (f" with the {spec['loadout']} loadout" if spec.get("loadout") else "")
            return None, f"{spec['id']}: no {wanted} in service in {data['year']} for " \
                         f"{', '.join(theatre[spec['nations']]) if spec['nations'] != 'any' else 'any nation'}"
        salt = f"{theatre['name']}|{kind['name']}|{spec['id']}"
        names = theatre[spec["nations"]] if spec["nations"] != "any" else []
        floor = forces.shared(rules, pairs, names, data["cap"]["types"], data["cap"]["variants"], salt)
        slots.append(Slot(spec, low, high, groups, nations, pairs, floor))
        slots[-1].seed = salt
    counters = {}
    for slot in slots:
        key = (slot.spec["side"], slot.spec["kind"])
        counters[key] = counters.get(key, 0) + 1
        slot.section = f"{SIDES[slot.spec['side']]}{slot.spec['kind']}{counters[key]}"
    return slots, None


def unique(slot, slots):
    """Whether a slot may forbid drawing a type twice. The game shares that
    memory between every slot of a mission, so it is safe only while the
    list holds twice what this slot and every slot whose list overlaps it
    can draw together."""
    own = {unit.name for unit, _ in slot.floor}
    drawn = sum(s.high for s in slots if s.spec["kind"] == slot.spec["kind"]
                and own & {unit.name for unit, _ in s.floor})
    return slot.high > 1 and len(own) >= 2 * drawn


def flag(slot):
    """The nation name most of a slot's units carry."""
    seen = {}
    for _, variant in slot.pairs:
        if variant.nation:
            seen[variant.nation] = seen.get(variant.nation, 0) + 1
    return max(sorted(seen), key=lambda n: seen[n]) if seen else ""


# ------------------------------------------------------------------- mission

def fmt(value):
    text = f"{value:.2f}"
    return "0.00" if text == "-0.00" else text


def position(xz, height):
    return f"{fmt(xz[0])},{height},{fmt(xz[1])}"


def height_of(spec):
    if spec["kind"] == "Submarine":
        return "periscope"
    if spec["kind"] in ("Aircraft", "Helicopter"):
        return str(int(spec.get("height", 8000)))
    return "0"


def words(data, theatre, kind):
    red = theatre["red_adjective"]
    hours = kind["hours"]
    values = {"PLACE": theatre["place"].upper(), "year": data["year"], "red": red,
              "where": COMPASS[int(((theatre["axis"] % 360) + 22.5) // 45) % 8],
              "hours": f"{hours:g}", "minutes": int(round(hours * 60))}
    return {key: text.format(**values) for key, text in TEXT[kind["objective"]].items()}


def render(data, theatre, kind, size, slots):
    """The text of one mission file."""
    name = f"{theatre['name']} - {kind['name']}"
    text = words(data, theatre, kind)
    scale = float(theatre.get("scale", 1.0))
    by_id = {slot.spec["id"]: slot for slot in slots}
    zones = OrderedDict()
    for slot in slots:
        if slot.spec["at"] in data["layout"]["zones"] and slot.spec["at"] not in zones:
            zones[slot.spec["at"]] = f"Zone{len(zones) + 2}_{slot.spec['at'].capitalize()}"
    seconds = int(round(kind["hours"] * 3600))
    brief = text["brief"] + " " + DRAW.format(year=data["year"])

    L = ["[Language_en]", f"Name={name}", f"Description={brief}",
         f"Objective_Task={text['task']}", f"Objective_Force={text['force']}",
         f"Taskforce1StartMessage=<color=yellow>{name}</color>|{brief}",
         f"FlightDeckPrepMessage={PREP}",
         f"Taskforce1VictoryMessage=<color=lime>Operation complete.</color>|{text['won']}",
         f"Taskforce1DefeatMessage=<color=red>Operation failed.</color>|{text['lost']}",
         f"Taskforce2VictoryMessage=<color=lime>Opposing force prevailed.</color>|{text['lost']}",
         f"Taskforce2DefeatMessage=<color=red>Opposing force defeated.</color>|{text['won']}",
         "ForceLostMessage=<color=red>Operation failed.</color>|Your force is lost."]
    if text["late"]:
        L.append(f"TimeoutMessage=<color=red>Operational window closed.</color>|{text['late']}")
    L.append("Zone1Label_en=Deployment Zone")
    for place, zone in zones.items():
        L.append(f"{zone}Label_en={place.capitalize()} start area")
    month, day = theatre["date"]
    hour, minute = theatre["time"]
    L += ["", "[Environment]", f"Date={data['year']},{month},{day}", f"Time={hour},{minute}", "ConvertTimeToLocal=True",
          f"SeaState={theatre['sea_state']}", f"Clouds={theatre['clouds']}", f"WindDirection={theatre['wind']}",
          f"MapCenterLatitude={theatre['centre'][0]:g}", f"MapCenterLongitude={theatre['centre'][1]:g}",
          "LoadBackgroundData=False"]

    blue = next((flag(s) for s in slots if s.spec["side"] == "blue" and s.spec["nations"] != "any"), "")
    red = next((flag(s) for s in slots if s.spec["side"] == "red" and s.spec["nations"] != "any"), "")
    L += ["", "[Mission]", "CampaignMission=False", "Difficulty=2", "PlayerTaskforce=Taskforce1",
          "EnemyTaskforce=Taskforce2", f"Taskforce1_Nation={blue}", f"Taskforce2_Nation={red}"]
    for side in SIDES.values():
        for unit_kind in forces.KINDS:
            n = sum(1 for s in slots if s.section.startswith(side + unit_kind))
            if n:
                L.append(f"NumberOf{side}{PLURAL[unit_kind]}={n}")
    trig = triggers(data, theatre, kind, text, by_id, seconds, scale)
    L.append(f"NumberOfTriggers={len(trig)}")

    for slot in slots:
        spec = slot.spec
        start = centre_of(data, theatre, spec["at"])
        route = [centre_of(data, theatre, p) for p in spec.get("to", ())]
        first_unit, first_variant = slot.floor[0]
        air = spec["kind"] in ("Aircraft", "Helicopter")
        L += ["", f"[{slot.section}]", f"Type={first_unit.name}",
              f"{'SquadronReference' if air else 'VariantReference'}={first_variant.key}"]
        if air and spec.get("loadout"):
            L.append(f"LoadoutVariant={spec['loadout']}")
        L.append("DynamicGenerationSlot=True")
        if slot.high > 1 or slot.low != slot.high:
            L += [f"DynamicGenerationMinUnits={slot.low}", f"DynamicGenerationMaxUnits={slot.high}"]
            if unique(slot, slots):
                L.append("DynamicGenerationDisallowDuplicateType=True")
        L.append("DynamicGenerationAllowedTypes=" + forces.selectors(slot.floor))
        if spec["at"] in zones:
            L.append(f"DynamicGenerationSpawnZone={zones[spec['at']]}")
        if spec.get("group"):
            L.append(f"DynamicGenerationGroupIdentifier={spec['group']}")
        L.append("DynamicGenerationMnoForce=" + "|".join(slot.groups))
        L.append("DynamicGenerationMnoNations=" + (",".join(theatre[spec["nations"]]) if spec["nations"] != "any" else "Any"))
        L.append(f"DynamicGenerationMnoYear={data['year']}")
        quiet = spec["side"] == "neutral" or spec.get("hold_fire")
        L += [f"UnlimitedFuel={'True' if air else 'False'}", f"WeaponStatus={'Hold' if quiet else 'Free'}",
              "RadarsActive=True", "CrewSkill=Trained", "Morale=3",
              f"RelativePositionInNM={position(start, height_of(spec))}"]
        toward = route[0] if route else centre_of(data, theatre, "blue" if spec["side"] != "blue" else "surface")
        L.append(f"Heading={heading(start, toward)}")
        if route:
            L.append(f"Telegraph={4 if air or spec['kind'] == 'Submarine' else 3}")
            legs = [position(p, height_of(spec)) for p in route]
            if spec.get("attack") and spec["attack"] in by_id:
                legs[0] += f"/AttackAtWaypoint,Auto,{by_id[spec['attack']].section},0"
            L.append("Waypoints=" + "|".join(legs))

    lat, lon = geo(theatre, point(data, theatre, slots[0].spec["at"] if slots[0].spec["side"] == "blue" else "blue"))
    L += ["", "[Zones]", f"NumberOfZones={len(zones) + 1}", "Zone1=Zone1"]
    L += [f"Zone{i + 2}={zone}" for i, zone in enumerate(zones.values())]
    L += ["[Zone1]", "Type=Deployment", "Shape=Rectangle", "LabelKey=Zone1Label", "Side=Blue", "Color=Blue",
          f"GeoPoint={lat:.6f},{lon:.6f}", f"WidthNm={fmt(max(6.0, 14 * scale))}", f"HeightNm={fmt(max(6.0, 14 * scale))}",
          "Bearing=0", "BorderColor=Blue", "BorderWidth=1.5", "FillOpacity=0.16", "BorderOpacity=0.5", "FillStyle=Fill",
          "AllowedUnitTypes=Vessel,Submarine,Helicopter,Aircraft,Land", "VisibleIn=CampaignMap,BriefingMap",
          "LockPosition=False"]
    for place, zone in zones.items():
        users = [s for s in slots if s.spec["at"] == place]
        colour = "Red" if users[0].spec["side"] == "red" else "Blue"    # never shown: VisibleIn=None
        kinds = ",".join(k for k in forces.KINDS if any(s.spec["kind"] == k for s in users))
        ring = [geo(theatre, xz) for xz in corners(data, theatre, place)]
        L += [f"[{zone}]", "Type=Spawn", "Shape=Polygon", "LockPosition=False", f"LabelKey={zone}Label",
              f"Side={colour}", f"Color={colour}", f"BorderColor={colour}",
              "BorderWidth=1.5", "FillOpacity=0.16", "BorderOpacity=0.5", "FillStyle=Fill",
              f"AllowedUnitTypes={kinds}", "VisibleIn=None", f"NumberOfGeoPoints={len(ring)}"]
        L += [f"GeoPoint{i + 1}={la:.6f},{lo:.6f}" for i, (la, lo) in enumerate(ring)]

    L += ["", "[Taskforce1_Objectives]", "#ID=CompletedScore,FailedScore,StatusAtMissionEnd",
          "Task=40,-40,Fail,Main", "Force=20,-20,Complete"]
    for i, (title, lines) in enumerate(trig, 1):
        L += ["", f"[Trigger{i}]  #{title}", f"Name={title}"] + lines
    return "\n".join(L) + "\n"


def triggers(data, theatre, kind, text, by_id, seconds, scale):
    """(title, lines) for every trigger, Trigger1 first. Every outcome is
    told by side and kind of unit, or by a generated group's name, because no
    section name but a slot's own is known before the game has drawn."""
    won = ["Action_Taskforce1_Message=Taskforce1VictoryMessage", "Action_Taskforce2_Message=Taskforce2DefeatMessage",
           "Action_Victory=Taskforce1", "Action_ObjectivesCompleted=Task", "Action_EnableTriggers=Trigger1"]
    lost = ["Action_Taskforce1_Message=Taskforce1DefeatMessage", "Action_Taskforce2_Message=Taskforce2VictoryMessage",
            "Action_Victory=Taskforce2", "Action_ObjectivesFailed=Task", "Action_EnableTriggers=Trigger1"]

    def none_left(side, unit_kind):
        return ["Condition_Type=HasNoUnitsOfType", f"Condition_Taskforce={side}", f"Condition_UnitType={unit_kind}"]

    def circle(name, radius):
        return ["Condition_Condition1_Type=UnitsInTheArea",
                f"Condition_Condition1_PositionNM={position(point(data, theatre, name), '0')}",
                f"Condition_Condition1_AreaRadiusNM={fmt(max(4.0, radius * scale))}",
                "Condition_Condition1_AreaDisplaySide=Blue"]

    out = [("Mission exit", ["Disabled=True", "Condition_Type=Time", "Condition_Time=10", "Action_EndMission=True",
                             "Action_EndMissionDelay=0"]),
           ("Start message", ["Condition_Type=Time", "Condition_Time=1", "Action_Taskforce1_Message=Taskforce1StartMessage"]),
           ("Allow initial flight deck prep", ["Condition_Condition1_Type=OnMissionStart", "ConditionsCompleted=<Condition1>",
                                               "Action_PrepareFlightDeck=True",
                                               "Action_Taskforce1_Message=FlightDeckPrepMessage"])]
    goal = kind["objective"]
    if goal == "sink_ships":
        out.append(("Objective met", none_left("Taskforce2", "Vessel") + won))
        out.append(("Deadline", ["Condition_Type=Time", f"Condition_Time={seconds}",
                                 "Action_Taskforce1_Message=TimeoutMessage"] + lost[1:]))
    elif goal == "convoy":
        group = by_id["convoy"].spec["group"]
        out.append(("Objective met", circle("convoy_to", 6) + [
            f"Condition_Condition1_DynamicGenerationGroupIdentifiers={group}", "Condition_Condition1_MinimumUnits=2",
            "ConditionsCompleted=<Condition1>"] + won))
        out.append(("Convoy lost", ["Condition_Condition1_Type=UnitDestroyed",
                                    f"Condition_Condition1_DynamicGenerationGroupIdentifiers={group}",
                                    "Condition_Condition1_MinimumUnits=2", "ConditionsCompleted=<Condition1>"]
                    + lost[:3] + ["Action_ObjectivesFailed=Task,Force", lost[4]]))
        out.append(("Deadline", ["Condition_Type=Time", f"Condition_Time={seconds}",
                                 "Action_Taskforce1_Message=TimeoutMessage"] + lost[1:]))
    elif goal == "barrier":
        out.append(("Barrier broken", circle("barrier_exit", 8) + [
            "Condition_Condition1_Taskforce=Taskforce2", "Condition_Condition1_UnitType=Submarine",
            "ConditionsCompleted=<Condition1>"] + lost))
        out.append(("Objective met", none_left("Taskforce2", "Submarine") + won))
        out.append(("Barrier held", ["Condition_Type=Time", f"Condition_Time={seconds}"] + won))
    elif goal == "raid":
        group = by_id["core"].spec["group"]
        out.append(("Core lost", ["Condition_Condition1_Type=UnitDestroyed",
                                  f"Condition_Condition1_DynamicGenerationGroupIdentifiers={group}",
                                  "Condition_Condition1_MinimumUnits=1", "ConditionsCompleted=<Condition1>"] + lost))
        out.append(("Objective met", none_left("Taskforce2", "Aircraft") + won))
        out.append(("Raid over", ["Condition_Type=Time", f"Condition_Time={seconds}"] + won))
    out.append(("Player force gone", none_left("Taskforce1", "Vessel") + [
        "Action_Taskforce1_Message=ForceLostMessage", "Action_Taskforce2_Message=Taskforce2VictoryMessage",
        "Action_Victory=Taskforce2", "Action_ObjectivesFailed=Task,Force", "Action_EnableTriggers=Trigger1"]))
    return out


# --------------------------------------------------------------------- build

def build(data=None, rules=None, units=None):
    """({relative path: text}, report). Raises SystemExit on a layout fault."""
    import coast as coast_module
    data = data or load()
    rules = rules or forces.load_rules()
    units = units if units is not None else forces.census()
    files, report, problems = OrderedDict(), OrderedDict(), []
    folder = data["folder"]
    files[f"{folder}/_info.ini"] = "\n".join(["[General]", "Type=Scenario", "", "[Language_en]", f"Name={folder}",
                                              f"Description={data['folder_text']}"]) + "\n"
    report["format"], report["year"] = "mno-generated-scenarios-report/1", data["year"]
    report["built"], report["left_out"] = OrderedDict(), OrderedDict()
    for theatre in data["theatres"]:
        problems += layout_problems(data, theatre, coast_module.Coast(GEO / (theatre["coast"] + ".json")))
        for kind, size in zip(data["types"], theatre["sizes"]):
            name = f"{theatre['name']} - {kind['name']}"
            slots, reason = plan(data, rules, units, theatre, kind, size)
            if slots is None:
                report["left_out"][name] = reason
                continue
            files[f"{folder}/{name}.ini"] = render(data, theatre, kind, size, slots)
            report["built"][name] = OrderedDict((("size", size), ("slots", OrderedDict(
                (s.section, OrderedDict((("draws", s.spec["id"]), ("units", [s.low, s.high]),
                                         ("seed", s.seed), ("types_installed", s.types),
                                         ("types_in_file", len({u.name for u, _ in s.floor})))))
                for s in slots))))
    if problems:
        raise SystemExit("layout:\n  " + "\n  ".join(problems))
    return files, report


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--check", action="store_true", help="fail if the built files are not current")
    ap.add_argument("--layout", action="store_true", help="print each theatre's sea room and stop")
    args = ap.parse_args(argv)
    data = load()
    if args.layout:
        import coast as coast_module
        bad = 0
        for theatre in data["theatres"]:
            found = layout_problems(data, theatre, coast_module.Coast(GEO / (theatre["coast"] + ".json")))
            print(f"{theatre['name']}: " + ("clear" if not found else ""))
            for line in found:
                print("  " + line)
            bad += len(found)
        return 1 if bad else 0
    files, report = build(data)
    report_text = json.dumps(report, indent=1, ensure_ascii=False) + "\n"
    if args.check:
        stale = [rel for rel, text in files.items()
                 if not (OUT / rel).is_file() or (OUT / rel).read_text(encoding="utf-8") != text]
        extra = [str(p.relative_to(OUT)) for p in sorted(OUT.rglob("*")) if p.is_file()
                 and str(p.relative_to(OUT)).replace("\\", "/") not in files]
        if not REPORT.is_file() or REPORT.read_text(encoding="utf-8") != report_text:
            stale.append(REPORT.name)
        for rel in stale + extra:
            print(f"not current: {rel}")
        return 1 if stale or extra else 0
    if OUT.is_dir():
        for old in sorted(OUT.rglob("*.ini")):
            if str(old.relative_to(OUT)).replace("\\", "/") not in files:
                old.unlink()
    for rel, text in files.items():
        path = OUT / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8", newline="\n")
    REPORT.write_text(report_text, encoding="utf-8", newline="\n")
    print(f"{len(report['built'])} missions built, {len(report['left_out'])} left out")
    for name, reason in report["left_out"].items():
        print(f"  left out: {name}: {reason}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
