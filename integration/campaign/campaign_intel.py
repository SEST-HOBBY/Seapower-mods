"""What the Situation screen knows: a campaign's intelligence picture.

WHY THIS EXISTS

The owner, 16 Dec 2026: "it seems unrealistic to know the full enemy picture
at the start of the campaign. maybe recon mission or just progress unlocks
clearer picture after intel from sat etc". Until then enemy_roster_ini()
listed every enemy unit any mission places and hid nothing, so the first
day's Situation window already named the carrier the last chapter is about.

A campaign that opts in (spec INTEL) says what is known on the first day
and what raises it. Three levels, the game's own three displays:

  hidden  "Unknown combatant / Assessed; identity unknown" (the roster
          entry's Hide tag, DynamicUnitGeneration.ReadTheaterSituation)
  class   the class and hull number, no name ([NationalForces_X]
          ShowOnlyClassName=True, as the stock roster shows the PLAN)
  known   the entry as the roster has it

What raises an entry:
  - a campaign variable a mission writes: a recon task met, a satellite pass
    reported in a mission (mission_events: an event with intel= and sets=),
    a group struck - listed per entry as (level, variable);
  - the player's own sensors: every mission that places an entry that is
    not known writes one trigger per entry, UnitClassified by Taskforce1 of
    those units, setting the entry's seen variable; seen is known;
  - the war itself, read from the campaign state by the runtime: a unit
    destroyed or a confirmed loss is known, one fielded is at least class.

Two halves, so the picture degrades rather than breaks:
  - static: the roster writes Hide on every ship and boat that starts hidden
    (aircraft rows cannot carry tags in the stock format). This holds with
    nothing but the game: the unknowns stay unknown.
  - live: SEST Runtime's CampaignIntel reads sest_intel.ini beside
    campaign.ini and the campaign variables, and sets each Situation row's
    hidden/class flags as the picture clears - on reviewed game builds only.

GSCO: the rules (levels, raises, seen) are host-neutral data; the roster tag,
the trigger and the ini are this host's adapters.
"""
import re

LEVELS = ("hidden", "class", "known")
INI_LEVEL = {"hidden": "Hidden", "class": "Class", "known": "Known"}
FORMAT = 1


def token(text):
    """'plan_cv_type_003' -> 'PlanCvType003'; 'Meridian Maritime Group' -> 'MeridianMaritimeGroup'."""
    return "".join(p[:1].upper() + p[1:] for p in re.split(r"[^A-Za-z0-9]+", text) if p)


def seen_var(prefix, label, uid):
    return f"{prefix}Seen{token(label)}{token(uid)}"


def _fail(title, text):
    raise SystemExit(f"{title}: intel {text}")


def check_spec(intel, title):
    """Validate the authored table. Returns it with rows normalised."""
    prefix = intel.get("prefix")
    if not (isinstance(prefix, str) and prefix.isidentifier()):
        _fail(title, f"prefix {prefix!r} must name a campaign variable prefix")
    rows = []
    seen_keys = set()
    for row in intel.get("rows", []):
        if len(row) != 4:
            _fail(title, f"row {row!r} is (nation label, unit or '*', start, [(level, variable), ...])")
        label, uid, start, raises = row
        if (label, uid) in seen_keys:
            _fail(title, f"{label}|{uid} is listed twice")
        seen_keys.add((label, uid))
        if start not in LEVELS:
            _fail(title, f"{label}|{uid}: start {start!r} is one of {LEVELS}")
        for level, var in raises:
            if level not in LEVELS[1:] or LEVELS.index(level) <= LEVELS.index(start):
                _fail(title, f"{label}|{uid}: {var} raises to {level!r}, which is not above {start!r}")
            if not (isinstance(var, str) and var.isidentifier()):
                _fail(title, f"{label}|{uid}: {var!r} is not a campaign variable")
        rows.append((label, uid, start, list(raises)))
    return dict(prefix=prefix, rows=rows)


def rule(intel, label, uid):
    """(start, raises) for one roster entry; an exact row beats the label's '*'."""
    for want in (uid, "*"):
        for l, u, start, raises in intel["rows"]:
            if l == label and u == want:
                return start, raises
    return "known", []


def seen_triggers(mission, intel, entry_of, placed, trigger, classified_condition):
    """One UnitClassified trigger per entry that is not known at the start:
    the player's sensors putting a class on it is the player knowing it."""
    groups = {}
    for family, rows in placed.items():
        if not family.startswith("Taskforce2"):
            continue
        for tag, keys, *_ in rows:
            entry = entry_of(mission, tag, keys)
            if entry is None:
                continue
            label, uid, _utype = entry
            if rule(intel, label, uid)[0] == "known":
                continue
            groups.setdefault((label, uid), []).append(tag)
    for (label, uid), tags in sorted(groups.items()):
        var = seen_var(intel["prefix"], label, uid)
        trigger(f"Intel: {label} {uid} classified",
                classified_condition(1, tags, 1, "Taskforce1")
                + ["ConditionsCompleted=<Condition1>", f"Action_VariableSet={var},True"])
        declares = mission.setdefault("declares", [])
        if var not in declares:
            declares.append(var)
    return sorted(groups)


def picture(intel, entries, declared, title):
    """The campaign's table over its roster entries: {(label, uid): (start, raises)}
    for every entry that is not known at the start. `entries` maps
    (label, uid) -> unit type; `declared` is every variable a mission writes."""
    used = set()
    table = {}
    for (label, uid), utype in sorted(entries.items()):
        start, raises = rule(intel, label, uid)
        hits = [(l, u) for l, u, *_ in intel["rows"] if l == label and u in (uid, "*")]
        used.update(hits)
        if start == "known":
            continue
        raises = list(raises) + [("known", seen_var(intel["prefix"], label, uid))]
        for _level, var in raises:
            if var not in declared:
                _fail(title, f"{label}|{uid} is raised by {var}, which no mission writes")
        table[(label, uid)] = (start, raises, utype)
    unused = [f"{l}|{u}" for l, u, *_ in intel["rows"] if (l, u) not in used]
    if unused:
        _fail(title, f"rows {unused} match no entry on the enemy roster")
    return table


def hides(table, label, uid):
    """Does the roster tag this ship or boat Hide (the static half)?"""
    got = table.get((label, uid))
    return bool(got and got[0] == "hidden" and got[2] in ("Vessel", "Submarine"))


def intel_ini(title, table):
    L = [f"; SEST {title} - what the Situation screen knows. Generated by",
         "; integration/campaign/build_pack.py (campaign_intel.py) from the campaign's",
         "; INTEL table. SEST Runtime's CampaignIntel reads it on reviewed game builds:",
         "; each entry starts at its level and rises when a listed campaign variable is",
         "; true; destroyed or confirmed losses are known, fielded is at least class.",
         "; Without the runtime the roster's Hide tags keep unknown ships and boats",
         "; unknown. Entries not listed are known.",
         "", "[Intel]", f"Format={FORMAT}", "Default=Known", "", "[Entries]",
         "; Nation|Type=Start;Level:Variable,..."]
    for (label, uid), (start, raises, _utype) in sorted(table.items()):
        L.append(f"{label}|{uid}={INI_LEVEL[start]};"
                 + ",".join(f"{INI_LEVEL[lv]}:{var}" for lv, var in raises))
    return "\n".join(L) + "\n"
