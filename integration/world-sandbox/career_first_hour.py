"""The first hour of a GCO career: a candidate for the update after 1.2.3.

Not part of any published file. `apply(world)` returns a changed copy of a GCO
definition; nothing calls it for a release until it has been played.

WHY. A player who started a US Navy career in MNO 1.2.3 found that the start
points bought very little, and that his first battle was lost in minutes. Two
things lie behind that, and both are in the campaign's data.

1. PRICES ON TWO SCALES. Dynamic Campaign Mod 1.0.6 prices a ship in the Task
   Force Builder and at the yards as

       max(1, value + fit - standard weapons) + weapons carried

   where `value` is the unit's entry in the campaign's `values` table, `fit` is
   what the game charges for this loadout over its "Default", and each round is
   priced from the game's own point value for it (beta 261216b), scaled so that
   the standard weapons come to half of the ship's value, but never below a
   quarter and never above five quarters of the game's figure. MNO's `values`
   for modern missile ships are far below a quarter of what the game asks for
   their weapons. The hull then drops to 1 point and the price is the weapons
   alone: a Burke that `values` gives as 233 to 245 costs 498 to 1,940 on the
   screen, and the battle report still counts her loss as 233 to 245. The
   campaign mod's own log of a GCO session on the 1.2.3 Steam version says it:
   392 classes with magazines, "standard weapons worth ... their price or more
   in 284".

   `ship_values` raises a ship's value to the game's own price for her where
   that is higher (GAME_POINTS, read from the game's cache on 23 December 2026
   with MNO 1.2.3 and its 228 Required Items). Then value, builder price, yard
   price and loss value are one number wherever the game's price covers the
   weapons floor. It is never lowered: carriers, amphibious ships and
   auxiliaries, which the game prices without their air wing or cargo, keep
   MNO's value. Ballistic missile submarines keep MNO's value too, because the
   game prices a nuclear warhead in the hundreds of thousands and an
   unmodelled ballistic missile at nothing. Aircraft are not touched: they are
   bought at `values` without a weapons floor, and moving them to the game's
   scale (an F-15EX at 1,252 against 46) is a re-pricing of the air war with
   base income, which is a decision of its own.

   What this does not do: a ship whose magazine is so large that a quarter of
   its weapons still exceeds the game's price for the whole ship (the Ohio
   SSGN: 1,499 against 2,224 on the screen) stays floored. Which classes
   remain is in the campaign mod's log after a session with the candidate
   file ("their price or more in N", and the list after "standard weapons
   worth their price or more"); they need their screen price read on the PC.

2. THE DEFAULT POST. The career screen offers a navy's posts in file order and
   the first one is selected. For the US Navy that was the Luzon Strait, where
   a Chinese carrier group finds a new Captain within six hours (played twice
   from the Steam version on 23 December). `quiet_post_first` moves each
   navy's quietest task force post to the front: lowest difficulty, then
   fewest enemy sea forces within 400 nm at the campaign's start, then
   farthest from the nearest one. No post is removed or changed, except that
   the Luzon Strait post is labelled hard.

START_POINTS follows from (1): the player was told that 3,500 points buy four
modern destroyers. At the game's prices the two forces that were bought and
fought with 3,500 points cost 4,928 and 5,277, so the candidate gives 5,300.
"""
import copy
import csv
import math
from pathlib import Path

HERE = Path(__file__).resolve().parent
GAME_POINTS = HERE / "game-point-values-261216b.csv"

START_POINTS = 5300
# The two forces bought with 3,500 points and fought on 23 December 2026 (docs/releases/1.2.3/README.md).
PLAYED_FORCES = {
    "four Flight IIA destroyers, 2000 to 2005 fits": ["usn_ddg_arleigh_burke_flight2a_2003"] * 4,
    "three destroyers with 2019 to 2025 fits": ["usn_ddg_arleigh_burke_flight3_2023",
                                               "usn_ddg_arleigh_burke_flight1_2025",
                                               "usn_ddg_arleigh_burke_flight2a_2019"],
}

DIFFICULTY = {"easy": 0, "medium": 1, "hard": 2}
SEA_FORCE_NM = 400
RELABEL = {
    # Played twice at Captain's rank: a carrier group reaches the post within six hours.
    "gco_us_luzon_strait": "hard",
}


def game_points(path=GAME_POINTS):
    """unit -> (type, the game's price of the unit in its standard loadout, the game's value of its weapons)."""
    with open(path, encoding="utf-8", newline="") as handle:
        return {row["unit"]: (row["type"], int(row["game_cost"]), int(row["game_weapons_value"]))
                for row in csv.DictReader(handle)}


def keeps_own_value(unit):
    """Ballistic missile submarines: the game's price for them says nothing (see the module text)."""
    return "_ssbn_" in unit


def ship_values(world, points=None):
    """The `values` table with every ship at the game's own price where that is higher.

    Returns (values, raised) where raised maps unit -> (old value, new value)."""
    points = game_points() if points is None else points
    values = dict(world["values"])
    raised = {}
    for entry in world["catalogue"]:
        unit = entry["unit"]
        if entry.get("aircraft") or entry.get("ground") or keeps_own_value(unit):
            continue
        if unit not in points:
            raise ValueError(f"{unit}: no game price recorded; read the game's point list again")
        price = points[unit][1]
        if price > values[unit]:
            raised[unit] = (values[unit], price)
            values[unit] = price
    return values, raised


def _nm(a, b):
    lat1, lon1, lat2, lon2 = map(math.radians, (a[0], a[1], b[0], b[1]))
    h = math.sin((lat2 - lat1) / 2) ** 2 + math.cos(lat1) * math.cos(lat2) * math.sin((lon2 - lon1) / 2) ** 2
    return 3440.065 * 2 * math.asin(min(1.0, math.sqrt(h)))


def enemy_sea_forces(world, start):
    """Distances in nm, nearest first, from a post to every enemy force that is not an air unit.

    A force in port counts at its base."""
    bases = {base["id"]: base for base in world["bases"]}
    side = next(s["id"] for s in world["sides"] if start["nations"][0] in s["nations"])
    if "lat" in start:
        here = (start["lat"], start["lon"])
    else:
        here = (bases[start["base"]]["lat"], bases[start["base"]]["lon"])
    found = []
    for force in world["forces"]:
        if force["side"] == side or force.get("type") == "Air":
            continue
        if force.get("at"):
            there = tuple(force["at"])
        elif force.get("base") in bases:
            there = (bases[force["base"]]["lat"], bases[force["base"]]["lon"])
        else:
            continue
        found.append(_nm(here, there))
    return sorted(found)


def quiet_rank(world, start):
    """Sort key of a task force post: the lower, the quieter."""
    distances = enemy_sea_forces(world, start)
    near = sum(1 for d in distances if d <= SEA_FORCE_NM)
    return (DIFFICULTY[start["difficulty"]], near, -(distances[0] if distances else 1e9))


def quiet_post_first(world):
    """The career starts with each navy's quietest task force post first in that navy's list.

    Returns (starts, moved) where moved maps nation -> (old first post, new first post)."""
    starts = [dict(s, difficulty=RELABEL.get(s["id"], s["difficulty"])) for s in world["careerStarts"]["starts"]]
    moved = {}
    for nation in sorted({s["nations"][0] for s in starts}):
        own = [i for i, s in enumerate(starts) if s["nations"][0] == nation]
        posts = [i for i in own if starts[i]["kind"] == "tf"]
        if not posts:
            continue
        best = min(posts, key=lambda i: (quiet_rank(world, starts[i]), i))
        if best != own[0]:
            moved[nation] = (starts[own[0]]["id"], starts[best]["id"])
            starts.insert(own[0], starts.pop(best))
    return starts, moved


def apply(world, prices=True, posts=True):
    """A changed copy of the GCO definition, and a report of what changed."""
    world = copy.deepcopy(world)
    report = {"raised": {}, "moved": {}, "relabelled": {}}
    if prices:
        world["values"], report["raised"] = ship_values(world)
        report["startPoints"] = (world["careerStarts"]["budget"], START_POINTS)
        world["careerStarts"]["budget"] = START_POINTS
    if posts:
        before = {s["id"]: s["difficulty"] for s in world["careerStarts"]["starts"]}
        world["careerStarts"]["starts"], report["moved"] = quiet_post_first(world)
        report["relabelled"] = {s["id"]: (before[s["id"]], s["difficulty"])
                                for s in world["careerStarts"]["starts"] if before[s["id"]] != s["difficulty"]}
    return world, report


def _published():
    """The GCO definition as published in 1.2.3, composed by that release's own rebuild.py."""
    import importlib.util
    import sys
    release = HERE.parents[1] / "docs/releases/1.2.3"
    sys.path.insert(0, str(release))
    try:
        spec = importlib.util.spec_from_file_location("rebuild_123", release / "rebuild.py")
        rebuild = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(rebuild)
        return rebuild.gco()
    finally:
        sys.path.remove(str(release))


def main(argv=None):
    import argparse
    import json
    parser = argparse.ArgumentParser(description="Write the candidate GCO file for a play test, and what it changes.")
    parser.add_argument("--out", type=Path, required=True, help="folder for campaign.json and the two lists")
    parser.add_argument("--no-prices", action="store_true", help="leave the values table and the start points")
    parser.add_argument("--no-posts", action="store_true", help="leave the order of the career posts")
    args = parser.parse_args(argv)
    published = _published()
    world, report = apply(published, prices=not args.no_prices, posts=not args.no_posts)
    args.out.mkdir(parents=True, exist_ok=True)
    (args.out / "campaign.json").write_bytes(json.dumps(world, indent=2).encode())
    points = game_points()
    nation = {entry["unit"]: entry["nation"] for entry in published["catalogue"]}
    with open(args.out / "ship-values.csv", "w", encoding="utf-8", newline="") as handle:
        out = csv.writer(handle, lineterminator="\n")
        out.writerow(["unit", "nation", "value_1.2.3", "game_price", "value_candidate"])
        for entry in sorted(published["catalogue"], key=lambda e: (e["nation"], e["unit"])):
            unit = entry["unit"]
            if not entry.get("aircraft") and not entry.get("ground"):
                out.writerow([unit, nation[unit], published["values"][unit], points[unit][1], world["values"][unit]])
    with open(args.out / "career-posts.csv", "w", encoding="utf-8", newline="") as handle:
        out = csv.writer(handle, lineterminator="\n")
        out.writerow(["navy", "order", "post", "kind", "difficulty", "first_order",
                      "nearest_enemy_sea_force_nm", f"enemy_sea_forces_within_{SEA_FORCE_NM}_nm"])
        seen = {}
        for start in world["careerStarts"]["starts"]:
            navy = start["nations"][0]
            seen[navy] = seen.get(navy, 0) + 1
            distances = enemy_sea_forces(world, start)
            out.writerow([navy, seen[navy], start["id"], start["kind"], start["difficulty"],
                          start["firstOrder"]["kind"], round(distances[0]) if distances else "",
                          sum(1 for d in distances if d <= SEA_FORCE_NM)])
    print(f"ships raised to the game's price: {len(report['raised'])}")
    print(f"start points: {report.get('startPoints')}")
    for navy, (old, new) in sorted(report["moved"].items()):
        print(f"{navy}: first post {old} -> {new}")
    for post, (old, new) in sorted(report["relabelled"].items()):
        print(f"{post}: {old} -> {new}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
