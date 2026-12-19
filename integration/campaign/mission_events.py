"""In-mission events: the situation changes while the player is in it.

WHY THIS EXISTS

The owner, 16 Dec 2026: "can we add more complexity to missions in terms of
events and in mission changes / reinforcements". Before this module the 62
missions of the five campaigns changed under the player in one way only:
units held back to a fixed minute (enter=). Nothing answered what the player
did, the weather never moved, nobody arrived to help, a neutral was always a
neutral and every enemy the brief named was always there.

An event is one stock trigger, so everything here is something the game's
own mission files already do (the keys are read by SceneCreator and written
by SaveLoadManager in 0.9.3; each kind below names a stock mission or the
key it reads):

  when      what sets it off - a minute, the player's units entering a
            circle (UnitsInTheArea; AreaDisplaySide=None hides the circle, as
            Dynamic Campaign Mod's battles do), units destroyed, units
            detected or classified by either side
  release   a station held back with held="<event>" switches on (Disabled=True
            and Action_SetEnabledStatus=True: the RNZAF A-4Gs that check in
            at +30 minutes in Pacific Strike Task Force 04 Sunda Strait,
            and Pacific Strike 02's bombers on the other side)
  chance    the released enemy group exists only on that share of plays
            (SpawnChance, 0..1: Northern Vigil, Trollfjorden). SceneCreator
            rolls a formation once, on its leader, so a chance group is one
            formation or one unit. Its report waits until the player's
            sensors find it (UnitDetected with no units fails for good), so
            a group that did not sail is never announced
  transfer  a neutral changes sides (Action_UnitTransferToTaskforce:
            Caron at Grenada 1983's Trigger4)
  retreat   a broken group runs for home (formation disbanded, flank speed,
            a route out: the shape Dynamic Campaign Mod's battles write)
  reveal    units go on the player's plot for a while
            (Action_UnitRevealToTaskforce, Action_UnitRevealTime), or with
            to="red" on the enemy's: a satellite pass or a seabed array
            that gives the player's ships away. level='' is a bare contact
            (the game's "Comms" detection, no class), Classify a class
  weather   sea state, rain, thunderstorm, cloud, fog (Action_SetSeaState,
            SetRain, SetThunderstorm, SetClouds, SetFog: Hormuz's Trigger7)
  sets      a campaign variable, so a later mission or the Situation screen
            can follow what happened (Action_VariableSet)
  intel     the command-net line that tells the player (Action_Taskforce1_Intel)

Pacing tools (19 Dec 2026, for missions that unfold as they are played; the
design notes are in the Claude Doc "Desert Storm-style missions for MNO",
which studied how other campaigns pace a mission - nothing here is taken from
another mod). Each is a key the game's own loader reads (SceneCreator,
0.9.3-261216b) and Triassic's missions already write:

  start     when=start(): the stock OnMissionStart condition (Pacific Strike
            Task Force 08 Defense of North Borneo switches a ship's systems
            off this way)
  sensors   named units' sensors off and barred from switching on, or allowed
            and switched on (Action_EnableDisableSensorSystems=Disable|Enable:
            Hunt for Belgrano, North Borneo). Radar bait is a SAM site shut
            down at start and switched on by a tripwire
  launch    named shooters fire at named targets (Action_Units are the
            shooters, Action_TargetUnits the targets, Action_AttackAmmunition,
            Action_AttackSalvo: Hunt for Belgrano Trigger6). The game fires
            only at a target its side already holds a contact on, and only a
            round the shooter carries that fits the target
  voice     the game's own spoken cue for the player (Action_Taskforce1_
            VoiceMessage: Breakthrough); the player's nation's voice, English
            where that nation has none
  timer     an on-screen countdown to a minute event's time, or its removal
            (Action_MissionTimer: Carriers at War - Britain (1982))
  after     this event waits for another: shipped Disabled=True, then the
            other event enables AND reactivates it, so a minute here counts
            from the moment the other fired (Condition.Reactivate restarts a
            Time condition at now + Condition_Time; enabling alone does not -
            Carriers at War's "thirty minutes after the carrier loss")
  repeat    a minute event fires again every that many minutes (Repeatable=
            True: the game reactivates its conditions after each firing, as
            Hormuz's repeated air strike does)
  stops     switches named events off (Action_DisableTriggers), so a repeat
            ends when, say, its launcher is destroyed

Units by difficulty (a unit key, not an event): difficulty=("Veteran",)
writes SpawnDifficulty=Veteran, the key Pacific Strike Task Force 03, 05 and
10 put on the launchers and SAMs that only a harder campaign meets
(SceneCreator.CheckCampaignSpawnDifficulty: the unit is placed only when the
campaign's TaskForceDifficultyPreset is one of the listed names). With no
preset - a campaign mission played from the Scenarios menu - such a unit is
never placed, so difficulty units are only ever EXTRA enemy: the mission is
whole without them. Checked at build time (check_difficulty):
- red units only, names from the campaign's presets, never all of them;
- a station is all one difficulty (one formation, one answer);
- not combined with held=, slot=, join=, spawn_if= or the anchor (enter= is
  fine: its timed switch-on, like any action, moves only the units that
  exist - SceneCreator fills Action_Units from the units it placed);
- named by no result, and in an event's when= only by a detected or
  classified tripwire that names difficulty stations alone (the stock
  condition fails for good when none of its units exists, so a pair that
  did not sail is never announced). Event actions may name it.

A trigger has ONE Action_Units list, so an event that moves more than one
set of units writes its first unit action on the event's own trigger and
each further one on a trigger of its own, shipped Disabled=True and enabled
by the event: Condition_Time counts from mission start, so it fires in the
tick it is enabled (the discoveries block in build_pack.py relies on the same
reading).

Rules that keep an event honest, checked at build time:
- a station is held whole, by one event, and released whole by it - one
  formation per station is how build_pack groups units, and half a
  formation switched off is no formation;
- the release waits at least OPENING_QUIET_MIN minutes (the player's
  preparation time), and check_opening() measures the group as a raid
  from where it joins;
- a held unit's station is used by nothing but events: a victory, an
  objective or a fatal loss that counted a group which may never sail (or
  not on this play) would be a mission that cannot be won or lost;
- blue held units are allied reinforcements the mission scripts, never a
  purchased slot, a granted unit or the player's own hull.

GSCO: the event model (condition, actions, chance) is host-neutral data;
only render() writes Sea Power's trigger keys.
"""
import math

CLOUDS = ("Clear", "Scattered", "Scattered_1", "Scattered_2", "Broken",
          "Broken_2", "Broken_3", "Overcast")
WHEN_KINDS = ("minute", "area", "destroyed", "classified", "detected", "start")
UNIT_ACTIONS = ("release", "transfer", "retreat", "reveal", "sensors", "launch")
OTHER_ACTIONS = ("weather", "sets", "intel", "voice", "timer", "stops")
KEYS = {"name", "when", "not_before", "release", "chance", "transfer", "retreat",
        "reveal", "weather", "sets", "intel", "sensors", "launch", "voice", "timer",
        "after", "repeat", "stops"}
SIDES = {"blue": "Taskforce1", "red": "Taskforce2", "neutral": "Neutral"}
# The player's cues stock missions play (Breakthrough, Carriers at War); the
# clips are the game's own, so nothing new is recorded or shipped.
VOICES = ("NewIntelReceived", "NewTaskReceived", "ObjectiveComplete",
          "MissionComplete", "MissionFail")
# What a repeating event may do each time: fire, show, switch, tell. A side
# change, a release or a withdrawal happens once.
REPEATABLE = {"launch", "reveal", "sensors", "intel", "voice"}


def E(name, when, **kw):
    """One event. `when` is a dict; see WHEN_KINDS and the module docstring."""
    return dict(name=name, when=when, **kw)


def minute(m):
    return dict(kind="minute", minute=m)


def area(units, at, radius, min_units=1, side="blue"):
    return dict(kind="area", units=units, at=at, radius=radius,
                min_units=min_units, side=side)


def destroyed(units, min_units=1):
    return dict(kind="destroyed", units=units, min_units=min_units)


def classified(units, by="blue", min_units=1):
    return dict(kind="classified", units=units, by=by, min_units=min_units)


def detected(units, by="blue", min_units=1):
    return dict(kind="detected", units=units, by=by, min_units=min_units)


def start():
    """The moment the mission starts (stock OnMissionStart)."""
    return dict(kind="start")


def like(mission, ref, station, **kw):
    """A unit for a held station, copied from one the mission already places
    (`ref` = "station#n", counted from 1): the same file, mod, flag, variant,
    loadout and orders, so a second boat is the first boat's sister and not a
    guess at her. What belongs to the original's own place in the plan is
    left behind - when it enters, a bought slot, a join, a spawn condition,
    its scripted shots - and `kw` sets the rest (name, held, route, ...)."""
    st, _, n = ref.partition("#")
    same = [u for u in mission["units"] if u["station"] == st]
    if not same or not 1 <= int(n or 1) <= len(same):
        raise SystemExit(f"{mission['key']}: like({ref!r}) - no such unit")
    unit = {k: v for k, v in same[int(n or 1) - 1].items()
            if k not in ("enter", "slot", "join", "spawn_if", "attacks", "contact", "name")}
    unit["station"] = station
    unit.update(kw)
    return unit


def _list(v):
    return [v] if isinstance(v, str) else list(v or [])


def _fail(mission, text):
    raise SystemExit(f"{mission['key']}: event {text}")


def check(mission, quiet_min):
    """Validate the spec before placement. Returns {event name: event}."""
    events = mission.get("events", [])
    by_name = {}
    for ev in events:
        name = ev.get("name")
        if not isinstance(name, str) or not name.isidentifier() or not name[0].isupper():
            _fail(mission, f"name {name!r} must be a CamelCase identifier")
        if name in by_name:
            _fail(mission, f"{name} is defined twice")
        unknown = set(ev) - KEYS
        if unknown:
            _fail(mission, f"{name} has unknown keys {sorted(unknown)}")
        when = ev.get("when") or {}
        if when.get("kind") not in WHEN_KINDS:
            _fail(mission, f"{name}: when.kind must be one of {WHEN_KINDS}")
        if when["kind"] == "minute":
            m = when.get("minute")
            if isinstance(m, bool) or not isinstance(m, (int, float)) or not 0 < m < mission["minutes"]:
                _fail(mission, f"{name}: minute {m!r} is outside the {mission['minutes']}-minute plan")
        elif when["kind"] == "start":
            if set(when) - {"kind"}:
                _fail(mission, f"{name}: start() takes nothing")
        elif not _list(when.get("units")):
            _fail(mission, f"{name}: when names no units")
        if when["kind"] == "area":
            if not (isinstance(when.get("at"), (tuple, list)) and len(when["at"]) == 2):
                _fail(mission, f"{name}: an area needs at=(lat, lon)")
            if not 0 < when.get("radius", 0) <= 200:
                _fail(mission, f"{name}: area radius must be 0-200 NM")
            if when.get("side", "blue") not in ("blue", "red"):
                _fail(mission, f"{name}: area side is blue or red")
        if when["kind"] in ("classified", "detected") and when.get("by", "blue") not in ("blue", "red"):
            _fail(mission, f"{name}: by is blue or red")
        nb = ev.get("not_before")
        if nb is not None and (isinstance(nb, bool) or not isinstance(nb, (int, float))
                               or not 0 <= nb < mission["minutes"]):
            _fail(mission, f"{name}: not_before {nb!r} is outside the plan")
        if not any(ev.get(k) for k in UNIT_ACTIONS + OTHER_ACTIONS):
            _fail(mission, f"{name} does nothing")
        _check_tools(mission, name, ev)
        chance = ev.get("chance")
        if chance is not None:
            if isinstance(chance, bool) or not isinstance(chance, (int, float)) or not 0 < chance < 1:
                _fail(mission, f"{name}: chance is a share between 0 and 1, not {chance!r}")
            if not ev.get("release"):
                _fail(mission, f"{name}: chance applies to released units; it releases none")
            if not ev.get("intel"):
                _fail(mission, f"{name}: a chance group is reported when found - give it intel")
        if ev.get("weather"):
            w = ev["weather"]
            bad = set(w) - {"sea", "rain", "storm", "clouds", "fog"}
            if bad:
                _fail(mission, f"{name}: unknown weather {sorted(bad)}")
            if "sea" in w and (isinstance(w["sea"], bool) or w["sea"] not in range(0, 13)):
                _fail(mission, f"{name}: sea state 0-12")
            if "clouds" in w and w["clouds"] not in CLOUDS:
                _fail(mission, f"{name}: clouds {w['clouds']!r} is not one of {CLOUDS}")
            for flag in ("rain", "storm", "fog"):
                if flag in w and not isinstance(w[flag], bool):
                    _fail(mission, f"{name}: weather {flag} is True or False")
        if ev.get("transfer"):
            t = ev["transfer"]
            if t.get("to") not in SIDES or not _list(t.get("units")):
                _fail(mission, f"{name}: transfer=dict(units=..., to=blue|red|neutral)")
        if ev.get("retreat"):
            r = ev["retreat"]
            if not _list(r.get("units")) or not r.get("to"):
                _fail(mission, f"{name}: retreat=dict(units=..., to=[(lat, lon), ...])")
        if ev.get("reveal"):
            r = ev["reveal"]
            if (not isinstance(r, dict) or set(r) - {"units", "level", "seconds", "to"}
                    or not _list(r.get("units"))
                    or r.get("level", "Classify") not in ("", "Classify", "Identify")
                    or r.get("to", "blue") not in ("blue", "red")):
                _fail(mission, f"{name}: reveal=dict(units=..., level=''|Classify|Identify, "
                               "seconds=, to=blue|red)")
            if r.get("to", "blue") == "red" and _station_sides(mission, r["units"]) - {"blue"}:
                _fail(mission, f"{name}: a reveal to the enemy shows the player's side "
                               "to it, not its own units")
        if ev.get("sets") and not str(ev["sets"]).isidentifier():
            _fail(mission, f"{name}: sets names a campaign variable")
        if ev.get("sets") and ev["sets"] not in mission.get("declares", []):
            mission.setdefault("declares", []).append(ev["sets"])
        by_name[name] = ev

    _check_links(mission, by_name)

    # Held stations and the events that release them.
    anchor = (mission.get("anchor") or "").partition("#")[0]
    held = {}
    for u in mission["units"]:
        if u.get("held") is None:
            continue
        ev = by_name.get(u["held"])
        where = f"{u['type']} at {u['station']}"
        if ev is None:
            _fail(mission, f"{u['held']!r} holds {where}, and no event has that name")
        if u["station"] not in _list(ev.get("release")):
            _fail(mission, f"{ev['name']} does not release {where}, which it holds")
        if u.get("enter") is not None or u.get("slot") or u.get("join") or u["station"] == anchor:
            _fail(mission, f"{where}: held= cannot combine with enter=, slot=, join= or the anchor")
        if u["side"] not in ("red", "blue"):
            _fail(mission, f"{where}: only combat-side units are held")
        if ev.get("chance") is not None and u["side"] != "red":
            _fail(mission, f"{where}: a chance group is an enemy that may not sail; "
                           "allied help either comes or is not written")
        held.setdefault(u["station"], set()).add(u["held"])
    for st, names in held.items():
        loose = [u["type"] for u in mission["units"] if u["station"] == st and u.get("held") is None]
        if loose or len(names) > 1:
            _fail(mission, f"station {st!r} is held whole by one event "
                           f"(held by {sorted(names)}, not held: {loose})")
    for ev in events:
        for ref in _list(ev.get("release")):
            if "#" in ref:
                _fail(mission, f"{ev['name']} releases {ref!r}: a station is released whole")
            if ref not in held:
                _fail(mission, f"{ev['name']} releases {ref!r}, which holds no unit (held=)")
        if ev.get("chance") is not None and len(_list(ev["release"])) != 1:
            _fail(mission, f"{ev['name']}: a chance group is one station (one roll)")
        if ev.get("release"):
            if ev["when"]["kind"] == "minute":
                if ev["when"]["minute"] < quiet_min:
                    _fail(mission, f"{ev['name']} releases units before minute {quiet_min}, "
                                   "the player's preparation time")
            elif ev.get("not_before") is None or ev["not_before"] < quiet_min:
                ev["not_before"] = quiet_min           # a tripwire waits out the quiet
    # A held station feeds nothing but events.
    rest = {k: v for k, v in mission.items()
            if k not in ("units", "stations", "events", "brief", "forces", "intent",
                         "intro", "win", "lose") and not k.startswith("_")}
    text = repr(rest)
    for st in held:
        for quote in ("'", '"'):
            if f"{quote}{st}{quote}" in text or f"{quote}{st}#" in text:
                _fail(mission, f"held station {st!r} is named outside events; a group "
                               "that may never sail cannot be part of a result")
    mission["_events"] = by_name
    mission["_held_stations"] = {st: next(iter(n)) for st, n in held.items()}
    return by_name


def _station_sides(mission, spec):
    """The sides of the units a station ref (or list of refs) names."""
    sides = set()
    for ref in _list(spec):
        st = ref.partition("#")[0]
        here = {u["side"] for u in mission["units"] if u["station"] == st}
        if not here:
            _fail(mission, f"names station {st!r}, which places nothing")
        sides |= here
    return sides


def _check_tools(mission, name, ev):
    """The pacing keys, one event at a time."""
    kind = ev["when"]["kind"]
    if kind == "start" and (ev.get("release") or ev.get("chance") is not None):
        _fail(mission, f"{name}: nothing is released at the start; place it, or hold it "
                       "for a later event")
    if ev.get("sensors") is not None:
        sn = ev["sensors"]
        if (not isinstance(sn, dict) or set(sn) - {"units", "on"} or not _list(sn.get("units"))
                or not isinstance(sn.get("on"), bool)):
            _fail(mission, f"{name}: sensors=dict(units=..., on=True|False)")
    if ev.get("launch") is not None:
        ln = ev["launch"]
        if (not isinstance(ln, dict) or set(ln) - {"shooters", "targets", "ammunition", "salvo"}
                or not _list(ln.get("shooters")) or not _list(ln.get("targets"))):
            _fail(mission, f"{name}: launch=dict(shooters=..., targets=..., "
                           "ammunition=..., salvo=n)")
        salvo = ln.get("salvo", 1)
        if isinstance(salvo, bool) or not isinstance(salvo, int) or not 1 <= salvo <= 8:
            _fail(mission, f"{name}: salvo is 1-8 rounds per shooter and target")
        ammo = ln.get("ammunition")
        if ammo is not None and (not isinstance(ammo, str) or not ammo.strip()):
            _fail(mission, f"{name}: ammunition names a round file, or is left out")
        shooters = _station_sides(mission, ln["shooters"])
        targets = _station_sides(mission, ln["targets"])
        if len(shooters) != 1 or shooters & targets or "neutral" in shooters | targets:
            _fail(mission, f"{name}: a launch is one side's shooters at the other side's "
                           f"units (shooters {sorted(shooters)}, targets {sorted(targets)})")
    if ev.get("voice") is not None and ev["voice"] not in VOICES:
        _fail(mission, f"{name}: voice is one of the game's cues {VOICES}")
    if ev.get("timer") is not None:
        tm = ev["timer"]
        shown = isinstance(tm, dict) and set(tm) == {"show", "to", "label"}
        hidden = isinstance(tm, dict) and set(tm) == {"hide"}
        if not (shown or hidden):
            _fail(mission, f"{name}: timer=dict(show=id, to=<minute event>, label=text) "
                           "or dict(hide=id)")
        tid = tm.get("show") or tm.get("hide")
        if not isinstance(tid, str) or not tid.isidentifier():
            _fail(mission, f"{name}: a timer id is an identifier, not {tid!r}")
        if shown and (not isinstance(tm["label"], str) or not tm["label"].strip()
                      or len(tm["label"]) > 40):
            _fail(mission, f"{name}: a timer label is short words on the screen (1-40)")
    if ev.get("repeat") is not None:
        if ev["repeat"] is not True:
            _fail(mission, f"{name}: repeat=True or left out")
        if kind != "minute":
            _fail(mission, f"{name}: only a minute event repeats (every that many minutes)")
        if ev["when"]["minute"] < 2:
            _fail(mission, f"{name}: a repeat under two minutes is a stream, not an event")
        once = {k for k in KEYS - {"name", "when", "repeat", "after"} if ev.get(k)} - REPEATABLE
        if once:
            _fail(mission, f"{name}: {sorted(once)} happen once; a repeat may only "
                           f"{sorted(REPEATABLE)}")
    if ev.get("after") is not None:
        if ev.get("release") or ev.get("chance") is not None:
            _fail(mission, f"{name}: a follow-on event releases nothing; hold the group for "
                           "a tripwire of its own")
        if ev.get("not_before") is not None:
            _fail(mission, f"{name}: a follow-on event's time counts from the event it "
                           "follows, so not_before means nothing")
    if ev.get("stops") is not None and (not _list(ev["stops"])
                                        or not all(isinstance(x, str) for x in _list(ev["stops"]))):
        _fail(mission, f"{name}: stops names events")


def _check_links(mission, by_name):
    """after=, stops= and timer to= name events of this mission; a chain of
    afters ends in an event that is not waiting itself."""
    for name, ev in by_name.items():
        parent = ev.get("after")
        if parent is not None:
            if parent not in by_name or parent == name:
                _fail(mission, f"{name}: after={parent!r} names no other event")
            seen, at = {name}, parent
            while at is not None:
                if at in seen:
                    _fail(mission, f"{name}: after= goes round in a circle")
                seen.add(at)
                at = by_name[at].get("after")
        for other in _list(ev.get("stops")):
            if other not in by_name or other == name:
                _fail(mission, f"{name}: stops {other!r}, which is no other event")
        tm = ev.get("timer") or {}
        if tm.get("show"):
            to = by_name.get(tm["to"])
            if to is None or to["when"]["kind"] != "minute":
                _fail(mission, f"{name}: a timer counts down to a minute event; "
                               f"{tm['to']!r} is not one")
    shown = {}
    for name, ev in by_name.items():
        tm = ev.get("timer") or {}
        if tm.get("show"):
            shown.setdefault(tm["show"], name)
    for name, ev in by_name.items():
        tm = ev.get("timer") or {}
        if tm.get("hide") and tm["hide"] not in shown:
            _fail(mission, f"{name}: hides timer {tm['hide']!r}, which no event shows")


def check_difficulty(mission, presets):
    """Units placed only on some of the campaign's difficulty presets
    (difficulty=, SpawnDifficulty). See the module docstring for the rules.
    Returns {station: (preset, ...)}."""
    presets = list(presets)
    anchor = (mission.get("anchor") or "").partition("#")[0]
    by_station = {}
    for u in mission["units"]:
        if u.get("difficulty") is None:
            continue
        where = f"{u['type']} at {u['station']}"
        d = u["difficulty"]
        names = [d] if isinstance(d, str) else list(d) if isinstance(d, (tuple, list)) else None
        if (not names or len(set(names)) != len(names)
                or any(n not in presets for n in names)):
            raise SystemExit(f"{mission['key']}: {where}: difficulty names presets of "
                             f"the campaign {presets}, not {d!r}")
        if len(names) == len(presets):
            raise SystemExit(f"{mission['key']}: {where}: on every difficulty is on every "
                             "play - drop difficulty=")
        if u["side"] != "red":
            raise SystemExit(f"{mission['key']}: {where}: only enemy units come by "
                             "difficulty; the player's help either comes or is not written")
        if (u.get("held") is not None or u.get("slot") or u.get("join") or u.get("spawn_if")
                or u["station"] == anchor):
            raise SystemExit(f"{mission['key']}: {where}: difficulty= cannot combine with "
                             "held=, slot=, join=, spawn_if= or the anchor")
        names = tuple(sorted(names, key=presets.index))
        if by_station.setdefault(u["station"], names) != names:
            raise SystemExit(f"{mission['key']}: station {u['station']!r} mixes difficulties; "
                             "a formation is there or it is not")
        u["difficulty"] = names
    for st in by_station:
        loose = [u["type"] for u in mission["units"]
                 if u["station"] == st and u.get("difficulty") is None]
        if loose:
            raise SystemExit(f"{mission['key']}: station {st!r} is placed by difficulty "
                             f"whole (not by difficulty: {loose})")
    if not by_station:
        return by_station

    def named(spec):
        return {r.partition("#")[0] for r in _list(spec)} & set(by_station)

    for ev in mission.get("events", []):
        when = ev["when"]
        hit = named(when.get("units"))
        if hit:
            rest = {r.partition("#")[0] for r in _list(when["units"])} - set(by_station)
            if when["kind"] not in ("detected", "classified") or rest:
                _fail(mission, f"{ev['name']}: names {sorted(hit)}, which is there only on "
                               "some difficulties; only a detected or classified tripwire on "
                               "difficulty stations alone may name it")
        # An action may name it: SceneCreator fills Action_Units only with
        # the units that exist, so on an easier play the line moves nothing.
    rest = {k: v for k, v in mission.items()
            if k not in ("units", "stations", "events", "brief", "forces", "intent",
                         "intro", "win", "lose") and not k.startswith("_")}
    text = repr(rest)
    for st in by_station:
        for quote in ("'", '"'):
            if f"{quote}{st}{quote}" in text or f"{quote}{st}#" in text:
                raise SystemExit(f"{mission['key']}: station {st!r} is there only on some "
                                 "difficulties and is named outside events; the mission must "
                                 "be whole without it")
    mission["_difficulty_stations"] = by_station
    return by_station


def joins_from(ev):
    """The earliest minute an event's units can be in the mission."""
    return ev["when"]["minute"] if ev["when"]["kind"] == "minute" else ev["not_before"]


def moves(tag):
    return ("rotary" if "Helicopter" in tag else "fixed" if "Aircraft" in tag
            else "land" if "LandUnit" in tag else "afloat")


def place(mission, placed, members):
    """After build_pack.place(): switch held units off, give a chance group
    its SpawnChance, and record when each held unit can join."""
    keys_of = {tag: keys for entries in placed.values() for tag, keys, *_ in entries}
    held, joins = {}, {}
    for st, name in mission.get("_held_stations", {}).items():
        ev = mission["_events"][name]
        tags = members.get(st, [])
        if not tags:
            _fail(mission, f"{name}: held station {st!r} places nothing")
        if ev.get("chance") is not None and len({moves(t) for t in tags}) > 1:
            _fail(mission, f"{name}: a chance group is one formation, and {st!r} "
                           "mixes ships and aircraft (each formation rolls on its own)")
        for tag in tags:
            keys_of[tag]["Disabled"] = "True"
            if ev.get("chance") is not None:
                keys_of[tag]["SpawnChance"] = f"{ev['chance']:g}"
            held[tag] = name
            joins[tag] = joins_from(ev)
    mission["_held"] = held
    mission["_held_joins"] = joins


def texts(mission):
    """(where, text) for build_pack.message_texts()."""
    return [(f"events[{ev['name']}].intel", ev["intel"])
            for ev in mission.get("events", []) if ev.get("intel")]


def language(mission, ini_text):
    out = []
    for ev in mission.get("events", []):
        if ev.get("intel"):
            out.append(f"Event{ev['name']}Intel={ini_text(ev['intel'])}")
        if (ev.get("timer") or {}).get("show"):
            out.append(f"Event{ev['name']}TimerLabel={ini_text(ev['timer']['label'])}")
    return out


def _point(centre, p):
    """A route point as build_pack writes Waypoints: x, alt, z in NM from the
    centre; (lat, lon) is a surface point, (lat, lon, alt) carries the
    altitude in feet (aircraft) or a depth word (submarines)."""
    lat, lon = p[0], p[1]
    alt = p[2] if len(p) > 2 else 0
    return f"{(lon - centre[1]) * 60:.2f},{alt},{(lat - centre[0]) * 60:.2f}"


def _retreat_points(mission, name, units, to):
    """An aircraft told to fly home at altitude 0 flies into the sea, and one
    Action_UnitWaypoints is one altitude for every unit it moves."""
    kinds = {moves(t) for t in units}
    air = kinds & {"fixed", "rotary"}
    if air and kinds - air:
        _fail(mission, f"{name}: a retreat moves aircraft or ships, not both (one route, one altitude)")
    for p in to:
        alt = p[2] if len(p) > 2 else 0
        if air and (isinstance(alt, str) or not alt or alt <= 0):
            _fail(mission, f"{name}: an aircraft retreat point needs (lat, lon, altitude ft)")
        if not air and alt not in (0, None) and not isinstance(alt, str):
            _fail(mission, f"{name}: a ship's retreat point is (lat, lon)")


def render(mission, members, centre, trigger, refs, area_condition,
           destroyed_condition, trigger_marks, stores=None):
    """Write each event as triggers through build_pack's trigger(); the
    other callables are build_pack's own, passed in rather than imported
    (build_pack runs as __main__). `stores(tag)` is the set of rounds a
    placed unit carries, for a launch's ammunition."""
    held_tags = mission.get("_held", {})
    waiting = {}
    for ev in mission.get("events", []):
        if ev.get("after"):
            waiting.setdefault(ev["after"], []).append(f"Event {ev['name']}")
    for ev in mission.get("events", []):
        name = ev["name"]
        when = ev["when"]

        def tags(spec):
            return [t for r in _list(spec) for t in refs(members, r)]

        cond, expr = [], "<Condition1>"
        k = when["kind"]
        if k == "start":
            cond = ["Condition_Condition1_Type=OnMissionStart"]
        elif k == "minute":
            cond = ["Condition_Condition1_Type=Time",
                    f"Condition_Condition1_Time={round(when['minute'] * 60)}"]
        elif k == "area":
            cond = area_condition(1, centre, when["at"], when["radius"], tags(when["units"]),
                                  when.get("min_units", 1),
                                  side="None")
        elif k == "destroyed":
            cond = destroyed_condition(1, tags(when["units"]), when.get("min_units", 1))
        else:
            by = SIDES[when.get("by", "blue")]
            cond = [f"Condition_Condition1_Type={'UnitClassified' if k == 'classified' else 'UnitDetected'}",
                    f"Condition_Condition1_Taskforce={by}",
                    f"Condition_Condition1_Units={','.join(tags(when['units']))}",
                    f"Condition_Condition1_MinimumUnits={when.get('min_units', 1)}"]
        if k != "minute" and ev.get("not_before"):
            cond += ["Condition_Condition2_Type=Time",
                     f"Condition_Condition2_Time={round(ev['not_before'] * 60)}"]
            expr += " AND <Condition2>"
        main = cond + [f"ConditionsCompleted={expr}"]
        if ev.get("after"):
            main.insert(0, "Disabled=True")
        if ev.get("repeat"):
            main.insert(0, "Repeatable=True")
        chance = ev.get("chance")
        if ev.get("intel") and chance is None:
            main.append(f"Action_Taskforce1_Intel=Event{name}Intel")
        if ev.get("voice") and chance is None:
            main.append(f"Action_Taskforce1_VoiceMessage={ev['voice']}")
        tm = ev.get("timer") or {}
        if tm.get("show"):
            main += ["Action_MissionTimer=Show", f"Action_MissionTimerId={tm['show']}",
                     "Action_MissionTimerSide=Taskforce1", "Action_MissionTimerCountUp=False",
                     "Action_MissionTimerSourceTrigger=" + trigger_marks(f"Event {tm['to']}"),
                     "Action_MissionTimerSourceCondition=Condition1",
                     f"Action_MissionTimerLabel=Event{name}TimerLabel"]
        elif tm.get("hide"):
            main += ["Action_MissionTimer=Hide", f"Action_MissionTimerId={tm['hide']}",
                     "Action_MissionTimerSide=Taskforce1"]
        if ev.get("stops"):
            main.append("Action_DisableTriggers=" + trigger_marks(
                *(f"Event {n}" for n in _list(ev["stops"]))))
        w = ev.get("weather") or {}
        if "sea" in w:
            main.append(f"Action_SetSeaState={w['sea']}")
        if "clouds" in w:
            main.append(f"Action_SetClouds={w['clouds']}")
        if "rain" in w:
            main.append(f"Action_SetRain={w['rain']}")
        if "storm" in w:
            main.append(f"Action_SetThunderstorm={w['storm']}")
        if "fog" in w:
            main.append(f"Action_SetFog={w['fog']}")
        if ev.get("sets"):
            main.append(f"Action_VariableSet={ev['sets']},True")

        # Each unit action is a block of lines with its own Action_Units.
        blocks = []
        if ev.get("release"):
            units = tags(ev["release"])
            missing = [t for t in units if t not in held_tags]
            if missing:
                raise SystemExit(f"{mission['key']}: event {name} releases {missing}, "
                                 "which are not held")
            blocks.append(("released", ["Action_SetEnabledStatus=True",
                                        f"Action_Units={','.join(units)}"], units))
        if ev.get("transfer"):
            t = ev["transfer"]
            blocks.append(("changes side", [f"Action_UnitTransferToTaskforce={SIDES[t['to']]}",
                                            f"Action_Units={','.join(tags(t['units']))}"], None))
        if ev.get("retreat"):
            r = ev["retreat"]
            _retreat_points(mission, name, tags(r["units"]), r["to"])
            blocks.append(("withdraws", ["Action_UnitDisbandFormation=True",
                                         f"Action_UnitTelegraph={r.get('speed', 5)}",
                                         "Action_UnitWaypoints=" + "|".join(
                                             _point(centre, p) for p in r["to"]),
                                         f"Action_Units={','.join(tags(r['units']))}"], None))
        if ev.get("reveal"):
            r = ev["reveal"]
            level = r.get("level", "Classify")
            to = SIDES[r.get("to", "blue")]
            blocks.append(("revealed", [f"Action_UnitRevealToTaskforce={to}"
                                        + (f"|{level}" if level else ""),
                                        f"Action_UnitRevealTime={r.get('seconds', -1)}",
                                        f"Action_Units={','.join(tags(r['units']))}"], None))
        if ev.get("sensors"):
            sn = ev["sensors"]
            blocks.append(("sensors", [
                f"Action_EnableDisableSensorSystems={'Enable' if sn['on'] else 'Disable'}",
                f"Action_Units={','.join(tags(sn['units']))}"], None))
        if ev.get("launch"):
            ln = ev["launch"]
            shooters = tags(ln["shooters"])
            ammo = ln.get("ammunition")
            if ammo and stores is not None:
                short = [t for t in shooters if ammo not in stores(t)]
                if short:
                    raise SystemExit(f"{mission['key']}: event {name} fires {ammo!r} from "
                                     f"{short}, which do not carry it")
            lines = [f"Action_Units={','.join(shooters)}",
                     f"Action_TargetUnits={','.join(tags(ln['targets']))}"]
            if ammo:
                lines.append(f"Action_AttackAmmunition={ammo}")
            lines.append(f"Action_AttackSalvo={ln.get('salvo', 1)}")
            blocks.append(("fires", lines, None))

        follow = []
        if blocks:
            main += blocks[0][1]
        trigger(f"Event {name}", main)
        for label, lines, _u in blocks[1:]:
            trigger(f"Event {name}, {label}", ["Disabled=True", "Condition_Type=Time",
                                               "Condition_Time=1"] + lines)
            follow.append(f"Event {name}, {label}")
        if chance is not None:
            released = tags(ev["release"])
            found = ["Disabled=True",
                     "Condition_Type=UnitDetected", "Condition_Taskforce=Taskforce1",
                     f"Condition_Units={','.join(released)}", "Condition_MinimumUnits=1",
                     f"Action_Taskforce1_Intel=Event{name}Intel"]
            if ev.get("voice"):
                found.append(f"Action_Taskforce1_VoiceMessage={ev['voice']}")
            trigger(f"Event {name} found", found)
            follow.append(f"Event {name} found")
        later = waiting.get(name, [])
        if follow or later:
            # Marks, resolved to Trigger{n} once every trigger is written.
            main.append("Action_EnableTriggers=" + trigger_marks(*follow, *later))
        # A follow-up of a repeat has to run again each time, and a follow-on
        # event counts its minute from now: both are reactivated, which
        # restarts a Time condition at now + Condition_Time.
        again = (follow if ev.get("repeat") else []) + later
        if again:
            main.append("Action_ReactivateTriggers=" + trigger_marks(*again))


