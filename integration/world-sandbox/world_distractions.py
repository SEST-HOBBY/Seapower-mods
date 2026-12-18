"""Enemy feints and demonstrations for Global Command Operations (GCO).

Owner, 16 Dec 2026: "can we add more complexity to missions in terms of
events and in mission changes". In a Dynamic Campaign Mod (DCM) campaign the
side the computer plays already raids along its trunk lanes; DCM's
"enemyDistractions" list adds the other two kinds of weekly move its AI makes
to pull the player's ships away from where the real blow falls:

  feint          a landing force sails for one of the player's bases and turns
                 back short of it ("target": a base the player holds)
  demonstration  a capital-ship group shows itself near the player's coast
                 for about two days ("point": [lat, lon] at sea)

Each entry names the side that makes the move ("side"); only the side the
computer plays uses its entries, so the list carries moves for both sides and
GCO's Blue/Red choice picks which half is live. DCM decides when, how many
and with what: one distraction a week at most, 24-48 h of warning, composed
from that side's own lift ships (campaign.json "ground"."lift") and escorts,
and refused on the day when it cannot be done (no group in reach, target
lost). Nothing here adds units, bases or orders.

DCM's rules, checked here so a refusal is a build error, not a load note
(DynamicCampaignMod.Core.Data.EnemyLandingPlaces.Refusal and
Core.AI.EnemyLandings.Places, DCM 1.0.4 and 1.0.5):
  - a feint has a "target" only, a base the other side holds at the start;
    "from" lists the side's own ports it should sail from first
  - a demonstration has a "point" only, inside the bounds, within 200 NM of a
    base the other side holds (EnemyLandings.SeenFrom), and the side needs a
    capital-ship group
  - a nation other than the US or the Soviet Union sails only within 1000 NM
    of its own harbours (HomeWaters.Allows), so every point and target is
    within that reach of a port of the side's nation that will make the move
  - "homeland" is for small landings only and is never set here

Places and routes are scenario choices for 2028, drawn from the published
pattern of such moves (PLA amphibious exercises opposite Taiwan and transits
of the Miyako Strait; US freedom-of-navigation transits of the Taiwan Strait,
the Paracels and the Strait of Hormuz; Russian and NATO presence in the
Barents and Baltic). No claim is made about any real operation plan.
"""
import math

# side: the side that MAKES the move; the other side is the defender.
DISTRACTIONS = [
    # The computer plays Red (the player is Blue).
    dict(side="red", kind="feint", name="Taiwan north-west coast",
         target="home_twn_hsinchu", nation="China", **{"from": ["chn_zhejiang_ningbo_naval_base"]}),
    dict(side="red", kind="feint", name="Okinawa",
         target="jpn_okinawa_naha", nation="China", **{"from": ["chn_zhejiang_ningbo_naval_base"]}),
    dict(side="red", kind="feint", name="Luzon",
         target="home_phl_subic", nation="China", **{"from": ["home_chn_zhanjiang", "chn_hainan_yulin_naval_base"]}),
    dict(side="red", kind="demonstration", name="East of Taiwan", point=[23.8, 122.6], nation="China"),
    dict(side="red", kind="demonstration", name="Miyako Strait", point=[24.9, 125.8], nation="China"),
    dict(side="red", kind="demonstration", name="Gulf of Aden", point=[12.3, 45.5], nation="China"),
    dict(side="red", kind="demonstration", name="Off western Norway", point=[61.5, 2.5], nation="Russia"),
    dict(side="red", kind="demonstration", name="South of Crete", point=[34.4, 25.2], nation="Russia"),
    dict(side="red", kind="demonstration", name="Central Gulf", point=[26.6, 52.6], nation="Iran"),
    # The computer plays Blue (the player is Red).
    dict(side="blue", kind="feint", name="Woody Island",
         target="home_chn_woody_island", nation="US", **{"from": ["home_phl_subic"]}),
    dict(side="blue", kind="feint", name="Mischief Reef",
         target="home_chn_mischief", nation="US", **{"from": ["home_phl_subic"]}),
    dict(side="blue", kind="demonstration", name="Taiwan Strait transit", point=[24.3, 119.7], nation="US"),
    dict(side="blue", kind="demonstration", name="Paracels transit", point=[16.2, 111.6], nation="US"),
    dict(side="blue", kind="demonstration", name="Off Vladivostok", point=[41.9, 132.3], nation="US"),
    dict(side="blue", kind="demonstration", name="Barents Sea", point=[71.0, 36.0], nation="US"),
    dict(side="blue", kind="demonstration", name="Southern Baltic", point=[55.3, 18.3], nation="US"),
    dict(side="blue", kind="demonstration", name="Hormuz transit", point=[26.4, 56.6], nation="US"),
]

SEEN_NM = 200.0       # EnemyLandings.SeenFrom
HOME_NM = 1000.0      # HomeWaters.Allows
SUPERPOWERS = ("US", "Soviet")  # HomeWaters.Superpower
KINDS = ("feint", "demonstration")


def nm(a, b):
    la1, lo1, la2, lo2 = map(math.radians, (a[0], a[1], b[0], b[1]))
    h = math.sin((la2 - la1) / 2) ** 2 + math.cos(la1) * math.cos(la2) * math.sin((lo2 - lo1) / 2) ** 2
    return 2 * 3440.065 * math.asin(math.sqrt(h))


def _at_sea(lat, lon):
    try:
        from global_land_mask import globe
    except ImportError:  # the builders' own dependency; the check is skipped without it
        return True
    return bool(globe.is_ocean(lat, ((lon + 180) % 360) - 180))


def entries():
    """The campaign.json entries: DCM's own fields only ("nation" is ours)."""
    return [{k: v for k, v in e.items() if k != "nation"} for e in DISTRACTIONS]


def check(campaign, distractions=None):
    """Every reason DCM would refuse an entry, or this file's own rules; [] when clean."""
    rows = DISTRACTIONS if distractions is None else distractions
    errors = []
    sides = [s["id"] for s in campaign["sides"]]
    bases = {b["id"]: b for b in campaign["bases"]}
    bounds = campaign["bounds"]
    lift = campaign.get("ground", {}).get("lift", {})
    seen_names = set()
    for i, e in enumerate(rows):
        where = f"distraction {i + 1} ({e.get('name')})"
        side, kind = e.get("side"), e.get("kind")
        if side not in sides:
            errors.append(f"{where}: unknown side {side!r}")
            continue
        defender = next(s for s in sides if s != side)
        if kind not in KINDS:
            errors.append(f"{where}: kind {kind!r} is not one of {KINDS}")
            continue
        if not e.get("name") or (side, e["name"]) in seen_names:
            errors.append(f"{where}: needs a name of its own")
        seen_names.add((side, e.get("name")))
        if e.get("homeland") or e.get("beach") or e.get("once") or e.get("weekly"):
            errors.append(f"{where}: homeland, beach, once and weekly are not used here")
        nation = e.get("nation")
        side_def = next(s for s in campaign["sides"] if s["id"] == side)
        if nation not in side_def["nations"]:
            errors.append(f"{where}: {nation!r} is not a nation of {side}")
        harbours = [(b["lat"], b["lon"]) for b in campaign["bases"]
                    if b["side"] == side and b.get("nation") == nation and b["kind"] in ("NavalBase", "Port")]
        if kind == "feint":
            t = bases.get(e.get("target"))
            if t is None or "point" in e:
                errors.append(f"{where}: a feint needs a \"target\" base (only)")
                continue
            if t["side"] != defender:
                errors.append(f"{where}: {t['id']} is not {defender}'s at the start")
            at = (t["lat"], t["lon"])
            for port in e.get("from", []):
                p = bases.get(port)
                if p is None or p["side"] != side or p["kind"] == "AirBase":
                    errors.append(f"{where}: \"from\" {port} is no port of {side}'s")
            ships = [u for u, n in lift.items() if n > 0 and any(c["unit"] == u and c["side"] == side for c in campaign["catalogue"])]
            if not ships:
                errors.append(f"{where}: {side} has no lift ship class in the catalogue")
        else:
            p = e.get("point")
            if "target" in e or not (isinstance(p, list) and len(p) == 2):
                errors.append(f"{where}: a demonstration needs a \"point\" [lat, lon] (only)")
                continue
            at = tuple(p)
            if not (bounds["latMin"] <= p[0] <= bounds["latMax"] and bounds["lonMin"] <= p[1] <= bounds["lonMax"]):
                errors.append(f"{where}: point outside the bounds")
            if not _at_sea(*p):
                errors.append(f"{where}: point is on land")
            seen = min((nm(at, (b["lat"], b["lon"])) for b in campaign["bases"] if b["side"] == defender), default=1e9)
            if seen > SEEN_NM:
                errors.append(f"{where}: {seen:.0f} NM from the nearest {defender} base; DCM needs {SEEN_NM:.0f}")
        if nation not in SUPERPOWERS:
            reach = min((nm(at, h) for h in harbours), default=1e9)
            if reach > HOME_NM:
                errors.append(f"{where}: {reach:.0f} NM from {nation}'s nearest harbour; its home waters reach {HOME_NM:.0f}")
    return errors


def apply(campaign):
    """The campaign with its "enemyDistractions"; raises on any refusal."""
    errors = check(campaign)
    if errors:
        raise ValueError("enemy distractions:\n  " + "\n  ".join(errors))
    campaign["enemyDistractions"] = entries()
    return campaign
