#!/usr/bin/env python3
"""What the GCO ship prices of WorldHullPrices.cs make of real ships.

    python3 integration/world-sandbox/hull_prices.py

Dynamic Campaign Mod (DCM) asks a ship's campaign value less her standard
weapons for the bare hull, at least 1 point, and the weapons on top. The value
(build_dynamic_campaign.py, value_of) follows displacement alone, so the
weapons of a modern ship are worth more than all of her and the hull stands at
1 point. MNO's Runtime asks at least a quarter of the standard weapons for the
hull, at most three times the campaign value, and gives a Career's ship starts
a quarter more points.

The prices themselves are worked out in the game, from each ship's own weapons.
Nothing has to be built when a value or a weapon changes: run this again to see
the table with the campaign's new values, and read new screen prices into
hull-prices-seen.tsv when weapon prices have moved. The three figures below are
the plugin's (tools/tests/test_hull_prices.py compares them).

Why a quarter. The game's own points for a task force split a ship into her
weapons and the rest. For the 533 GCO ships DCM leaves at 1 point (ballistic
missile submarines aside) the rest is about a quarter of the weapons: a quarter
is 6% above it in the middle, with half of the ships within a factor of 1.5.
The displacement value alone is 11% above and within a factor of 1.9. Measured
on 27 December 2026 with the price lists the beta 261216b wrote for MNO 1.2.3.
"""
import csv
import json
import math
from pathlib import Path

HERE = Path(__file__).resolve().parent
CAMPAIGN = HERE / "SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json"
SEEN = HERE / "hull-prices-seen.tsv"

HULL_SHARE = 4      # the hull costs at least this part of the standard weapons: 1/4
VALUE_LIMIT = 3     # and at most this many times the campaign value
START_NUMERATOR = HULL_SHARE + 1


def nearest(number):
    return math.floor(number + 0.5)


def hull(dcm_hull, weapons, value):
    """The hull price in the ship's usual fit."""
    return max(dcm_hull, nearest(min(weapons / HULL_SHARE, VALUE_LIMIT * max(0, value))))


def start_points(points):
    """The points of a Career's ship start."""
    return nearest(points * START_NUMERATOR / HULL_SHARE)


def rows(campaign):
    """[(ship, DCM's price, DCM's hull, new price, new hull)] of the ships read on the screen."""
    lines = [line for line in SEEN.read_text(encoding="utf-8").splitlines() if not line.startswith("#")]
    found = []
    for r in csv.DictReader(lines, delimiter="\t"):
        price, was = int(r["price"]), int(r["hull"])
        now = hull(was, price - was, campaign["values"][r["unit"]])
        found.append((r["ship"], price, was, price - was + now, now))
    return found


def main():
    campaign = json.loads(CAMPAIGN.read_text(encoding="utf-8"))
    points = campaign["careerStarts"]["budget"]
    now = start_points(points)
    print(f"{'':38}{'hull':>12}{'with weapons':>18}{'at the start':>16}")
    print(f"{'':38}{'was    now':>12}{'was    now':>18}{f'{points:,}  {now:,}':>16}")
    for ship, price, was, new, new_hull in rows(campaign):
        print(f"{ship:38}{was:>5}{new_hull:>7}{price:>11,}{new:>7,}{points // price:>9}{now // new:>7}")


if __name__ == "__main__":
    main()
