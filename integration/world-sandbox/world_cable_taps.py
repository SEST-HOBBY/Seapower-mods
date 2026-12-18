"""The cable-tap intelligence order for Global Command Operations (GCO).

Owner, 16 Dec 2026: "it seems unrealistic to know the full enemy picture at
the start of the campaign. maybe recon mission or just progress unlocks
clearer picture after intel from sat etc". GCO already runs Dynamic Campaign
Mod's fog of war ("fogOfWar": true: contacts, satellite passes, SIGINT and
HUMINT reports). DCM also has a recon order of its own that it offers only
when the campaign names a cable ("cableTap"): from 36 h into the war, at most
three times and ten days apart, the Admiralty asks for a submarine to hold a
30 NM ring at the cable for 24 h. While the tap is live (7 days) the player
gets a "Cable tap" report a day on the enemy's groups at sea, base activity,
commanders and intentions, and a warning whenever the enemy sends a group
after one of the player's. No points or renown: the intelligence is the
reward (DynamicCampaignMod.Core.Sim.Admiralty.OfferCableTap/CableTapOrder,
Core.Intel.IntelReports.TapProduct, DCM 1.0.4 and 1.0.5).

DCM holds one cable per campaign, offered to whichever side the player
takes; GCO lets the player take either side, so one cable would be the
player's own half the time. This writes:

  campaign.json "cableTap"   the cable a Blue player taps (Blue is DCM's
                             default side), so the order is right without
                             SEST's runtime too
  sest-cable-taps.json       beside campaign.json: the cable for each side
                             the player may take. SEST's runtime
                             (integration/beta-feature-parity/runtime/
                             WorldCableTap.cs) puts the player's side's entry
                             into the loaded campaign each time DCM builds its
                             Admiralty, and takes the order away for a side
                             the file does not name.

Both cables are scenario choices for 2028, placed at sea on the route a
military link between the two named places would take. No claim is made
about any real cable, its route or its traffic.
"""
import json

FILE_NAME = "sest-cable-taps.json"
FORMAT = "1"

# Keyed by the side the PLAYER takes; the cable is the other side's.
TAPS = {
    "blue": {
        "name": "Hainan-Paracels",
        "sea": "South China Sea",
        "story": ("The fibre from Hainan to Woody Island carries the Southern Theater Navy's traffic "
                  "between Yulin and its Paracels garrison. A tap on it, laid unseen, reads that "
                  "traffic for a week."),
        "lat": 17.55,
        "lon": 110.95,
    },
    "red": {
        "name": "Okinawa-Guam",
        "sea": "Philippine Sea",
        "story": ("The fibre from Okinawa to Guam carries the US fleet's traffic between the Ryukyus "
                  "and its Marianas bases. A tap on it, laid unseen east of Okinawa, reads that "
                  "traffic for a week."),
        "lat": 25.6,
        "lon": 129.3,
    },
}
DEFAULT_SIDE = "blue"
KEYS = ("name", "sea", "story", "lat", "lon")
RING_NM = 30.0  # Admiralty.CableTapOrder AreaNm


def check(campaign, taps=None):
    """Every reason the entries would be wrong for this campaign; [] when clean."""
    taps = TAPS if taps is None else taps
    errors = []
    sides = [s["id"] for s in campaign["sides"]]
    bounds = campaign["bounds"]
    for side in sides:
        if side not in taps:
            errors.append(f"no cable for a {side} player")
    for side, t in taps.items():
        where = f"{side} player's cable"
        if side not in sides:
            errors.append(f"{where}: unknown side")
            continue
        if sorted(t) != sorted(KEYS):
            errors.append(f"{where}: keys must be {', '.join(KEYS)}")
            continue
        for k in ("name", "sea"):
            if not (isinstance(t[k], str) and 1 <= len(t[k]) <= 40 and t[k].isascii()):
                errors.append(f"{where}: {k} must be 1-40 ASCII characters")
        if not (isinstance(t["story"], str) and 1 <= len(t["story"]) <= 400 and t["story"].isascii()):
            errors.append(f"{where}: story must be 1-400 ASCII characters")
        lat, lon = t["lat"], t["lon"]
        if not (bounds["latMin"] <= lat <= bounds["latMax"] and bounds["lonMin"] <= lon <= bounds["lonMax"]):
            errors.append(f"{where}: outside the bounds")
            continue
        try:
            from global_land_mask import globe
            if not globe.is_ocean(lat, ((lon + 180) % 360) - 180):
                errors.append(f"{where}: on land")
        except ImportError:
            pass
        # The cable is the other side's: nearer the enemy's bases than the
        # player's own, and none of the player's bases inside the ring.
        import world_distractions as wd
        enemy = min(wd.nm((lat, lon), (b["lat"], b["lon"])) for b in campaign["bases"] if b["side"] != side)
        own = min(wd.nm((lat, lon), (b["lat"], b["lon"])) for b in campaign["bases"] if b["side"] == side)
        if not enemy < own:
            errors.append(f"{where}: nearer the player's own bases ({own:.0f} NM) than the enemy's ({enemy:.0f} NM)")
        if own <= RING_NM:
            errors.append(f"{where}: a {side} base lies inside the {RING_NM:.0f} NM ring")
    return errors


def apply(campaign):
    """The campaign with DCM's "cableTap" for a Blue player; raises on any fault."""
    errors = check(campaign)
    if errors:
        raise ValueError("cable taps:\n  " + "\n  ".join(errors))
    campaign["cableTap"] = dict(TAPS[DEFAULT_SIDE])
    return campaign


def document(campaign):
    return {
        "format": FORMAT,
        "campaign": campaign["id"],
        "note": ("Global Command Operations: the cable each side's player may tap, read by SEST's runtime "
                 "(WorldCableTap.cs). Built by integration/world-sandbox/world_cable_taps.py; edit there."),
        "taps": {side: dict(TAPS[side]) for side in sorted(TAPS)},
    }


def render(doc):
    return json.dumps(doc, indent=1, ensure_ascii=True) + "\n"


def write(folder, campaign):
    (folder / FILE_NAME).write_text(render(document(campaign)), encoding="utf-8")
