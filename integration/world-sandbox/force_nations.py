#!/usr/bin/env python3
"""The nation of every ship group whose ships are another navy's hulls.

Dynamic Campaign Mod (1.0.7) takes a ship's nation from its unit file, not from
the base it sails from (Sim/Flags.cs, OfShip), and a group's from most of its
ships. So a navy the collection has no hulls for sailed as its donor: Morocco's
Floreals, on a French La Fayette, had a French captain, Israel's and Norway's
submarines a German one, and the Kilos of India and Iran, which register the
Soviet Union, the first nation of their side (the US and China).

A force may say its own nation ("nation" on the force, one of its side's
nations), and DCM then uses it for the commander, the flag in battle, the crew
and the report. This layer gives a surface force its base's nation when any of
its ships registers another. A real visitor keeps its own flag: VISITORS.

Two things follow, both wanted. An unnamed ship is no longer given a name of
the donor's navy (Indonesia's Type 054As had Chinese ships' names); it is
called by its class. And a Career officer of the nation is offered the class.

Russia needs nothing here. Its older ships register Soviet, which the runtime
reads as Russia (beta-feature-parity/runtime/WorldRussianNavy.cs); a nation on
their force would cost them their own names and hull numbers.
"""
from __future__ import annotations

import sys

import hull_name_match

sys.path.insert(0, str(hull_name_match.ROOT / "integration" / "common"))
import nation_stubs  # noqa: E402

# Forces of other navies at a host's base.
VISITORS = {
    "Standing NATO Maritime Group 1",
    "Astute-class submarine, Barents Sea",
    "Combined Task Force 152",
    "UAE Navy Gulf patrol",
}


def registered(uid):
    """The nation a unit's file registers for the class, with SEST Collection
    Fixes' stubs; "" when it names none."""
    return (nation_stubs.nation(f"vessels/{uid}_variants.ini", "Default")
            or hull_name_match.variants(uid)[1] or "")


def foreign(force, nation):
    """The units of a force that register another nation than the given one."""
    own = {nation, "Soviet"} if nation == "Russia" else {nation}
    uids = [hull_name_match.SPEC.match(u).group("uid") for u in force.get("units", [])]
    return [u for u in uids if registered(u) and registered(u) not in own]


def apply(campaign):
    bases = {b["id"]: b for b in campaign["bases"]}
    sides = {s["id"]: s["nations"] for s in campaign["sides"]}
    surface = [f for f in campaign["forces"] if f["type"] == "Surface"]
    missing = VISITORS - {f["name"] for f in surface}
    if missing:
        raise ValueError(f"force_nations.VISITORS names no force: {sorted(missing)}")
    for force in surface:
        nation = bases[force["base"]]["nation"]
        if force["name"] in VISITORS or force.get("nation") or not foreign(force, nation):
            continue
        if nation not in sides[force["side"]]:
            raise ValueError(f"{force['name']}: {nation} is not a nation of side {force['side']}")
        force["nation"] = nation
    return campaign
