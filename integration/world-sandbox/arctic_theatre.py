#!/usr/bin/env python3
"""The Arctic in Global Command Operations (GCO): the Northern Sea Route's bases and forces.

    python3 integration/world-sandbox/build_regions.py      (builds GCO with this applied)

GCO is the one dynamic campaign. Until the update after MNO 1.2.3 the Arctic
east of the Kola was a campaign of its own, GCO: Northern Sea Route 2028, cut
from GCO and given fourteen bases and seventeen forces GCO did not have. That
campaign and GCO: Northern Flank 2028 are gone (owner's decision of 22 Dec
2026; the Arctic story is now the standard campaign Northern Watch,
integration/campaign/northern_watch). What they added to the world is kept
here and joins GCO itself:

- fourteen bases on real sites: Severodvinsk, Rogachevo, Nagurskoye, Sabetta,
  Dikson, Tiksi, Temp, Pevek, Anadyr and Provideniya for Russia; Ramsund, the
  Port of Nome, Nome Airport and Eielson for the coalition, with the runway
  headings their charts give;
- the forces that hold them, two task groups at sea per side and two
  submarines on patrol, all of them buyable kit at GCO's prices;
- the route's place names and its civil sea lanes from the Kola to the
  Bering Strait.

Northern Flank added one force of its own, a second Gerald R. Ford group;
GCO already has that carrier, so nothing of it is carried over.

Longitudes are GCO's continuous ones (the Bering Strait is 190-191, Alaska
up to 213). Every base east of the Kola draws its supply by convoy along the
route, from Severomorsk in the west and Provideniya in the east, or on the
islands by airlift from Olenya.
"""
import copy


def _field(unit, heading, lat, lon):
    return {"unit": unit, "heading": heading, "lat": lat, "lon": lon}


# The Arctic bases, on real sites (key order as GCO's other bases). Runway headings
# are the charts' (true for Eielson and Nome, the runway's number otherwise).
BASES = [
    # Russia, west: convoys from Severomorsk, the island air bases by airlift from Olenya.
    {"id": "rus_nsr_severodvinsk", "name": "Severodvinsk (Sevmash)", "side": "red", "nation": "Russia",
     "kind": "NavalBase", "lat": 64.62, "lon": 39.75, "income": 3, "homeland": True,
     "supplyFrom": "home_rus_severomorsk"},
    {"id": "rus_nsr_rogachevo", "name": "Rogachevo Air Base (Novaya Zemlya)", "side": "red", "nation": "Russia",
     "kind": "AirBase", "lat": 71.61667, "lon": 52.47833, "income": 1, "homeland": True,
     "field": _field("airfield_small_1", 160, 71.61667, 52.47833), "supplyFrom": "hn_kola_olenya_airbase"},
    {"id": "rus_nsr_nagurskoye", "name": "Nagurskoye Air Base (Franz Josef Land)", "side": "red",
     "nation": "Russia", "kind": "AirBase", "lat": 80.79861, "lon": 47.47972, "income": 1, "homeland": True,
     "field": _field("airfield_small_1", 140, 80.79861, 47.47972), "supplyFrom": "hn_kola_olenya_airbase"},
    {"id": "rus_nsr_sabetta", "name": "Sabetta (Yamal LNG)", "side": "red", "nation": "Russia", "kind": "Port",
     "lat": 71.27, "lon": 72.2, "income": 2, "homeland": True, "supplyFrom": "home_rus_severomorsk"},
    {"id": "rus_nsr_dikson", "name": "Dikson", "side": "red", "nation": "Russia", "kind": "Port",
     "lat": 73.52, "lon": 80.45, "income": 1, "homeland": True, "supplyFrom": "home_rus_severomorsk"},
    {"id": "rus_nsr_tiksi", "name": "Tiksi Air Base", "side": "red", "nation": "Russia", "kind": "AirBase",
     "lat": 71.6975, "lon": 128.90278, "income": 1, "homeland": True,
     "field": _field("wp_airbase_2", 30, 71.6975, 128.90278), "supplyFrom": "home_rus_severomorsk"},
    # The land mask puts the airfield's charted point just offshore; the field sits on the coast beside it.
    {"id": "rus_nsr_temp", "name": "Temp Air Base (Kotelny Island)", "side": "red", "nation": "Russia",
     "kind": "AirBase", "lat": 75.755, "lon": 137.65, "income": 1, "homeland": True,
     "field": _field("airfield_small_1", 110, 75.755, 137.65), "supplyFrom": "home_rus_severomorsk"},
    # Russia, east: the Pacific Fleet's forward depot at Provideniya supplies Chukotka.
    {"id": "rus_nsr_provideniya", "name": "Provideniya Bay", "side": "red", "nation": "Russia",
     "kind": "NavalBase", "lat": 64.42, "lon": 186.78, "income": 3, "homeland": True, "depot": True,
     "production": 1, "convoys": 10},
    {"id": "rus_nsr_pevek", "name": "Pevek", "side": "red", "nation": "Russia", "kind": "Port",
     "lat": 69.74, "lon": 170.3, "income": 1, "homeland": True, "supplyFrom": "rus_nsr_provideniya"},
    {"id": "rus_nsr_anadyr", "name": "Anadyr (Ugolny) Air Base", "side": "red", "nation": "Russia",
     "kind": "AirBase", "lat": 64.735, "lon": 177.74167, "income": 1, "homeland": True,
     "field": _field("wp_airbase_1", 10, 64.735, 177.74167), "supplyFrom": "rus_nsr_provideniya"},
    # The coalition: Norway's northern logistics base (serviced for allied ships) and Alaska.
    {"id": "nor_nsr_ramsund", "name": "Ramsund Naval Station", "side": "blue", "nation": "Norway",
     "kind": "NavalBase", "lat": 68.47, "lon": 16.5, "income": 3, "homeland": True, "depot": True,
     "production": 1, "convoys": 10},
    {"id": "us_nsr_nome", "name": "Port of Nome", "side": "blue", "nation": "US", "kind": "NavalBase",
     "lat": 64.495, "lon": 194.57, "income": 3, "homeland": True, "depot": True, "production": 1,
     "convoys": 10},
    {"id": "us_nsr_nome_air", "name": "Nome Airport", "side": "blue", "nation": "US", "kind": "AirBase",
     "lat": 64.51256, "lon": 194.55561, "income": 1, "homeland": True,
     "field": _field("airfield_small_1", 42, 64.51256, 194.55561), "supplyFrom": "us_nsr_nome",
     "port": "us_nsr_nome", "colocated": True},
    {"id": "us_nsr_eielson", "name": "Eielson Air Force Base", "side": "blue", "nation": "US",
     "kind": "AirBase", "lat": 64.66564, "lon": 212.89857, "income": 3, "homeland": True,
     "field": _field("nato_small_airbase", 159, 64.66564, 212.89857), "depot": True, "production": 1,
     "airlifts": 2},
]

# The forces that hold them; key order as GCO's other forces.
FORCES = [
    {"name": "Severodvinsk (Sevmash) boats on trials", "side": "red", "base": "rus_nsr_severodvinsk",
     "type": "Surface", "units": ["wp_ssgn_yasen_m", "wp_ssbn_borei_a",
                                  "wp_ssgn_belgorod named K-329 Belgorod"]},
    {"name": "Rogachevo MiG-31BM", "side": "red", "base": "rus_nsr_rogachevo", "type": "Air",
     "units": ["wp_mig-31bm x4"]},
    {"name": "Nagurskoye MiG-31BM", "side": "red", "base": "rus_nsr_nagurskoye", "type": "Air",
     "units": ["wp_mig-31bm x2"]},
    {"name": "Tiksi Il-38N", "side": "red", "base": "rus_nsr_tiksi", "type": "Air", "units": ["wp_il-38N x2"]},
    {"name": "Temp MiG-31BM", "side": "red", "base": "rus_nsr_temp", "type": "Air", "units": ["wp_mig-31bm x2"]},
    {"name": "Anadyr MiG-31BM", "side": "red", "base": "rus_nsr_anadyr", "type": "Air",
     "units": ["wp_mig-31bm x4"]},
    {"name": "Anadyr Tu-95MS", "side": "red", "base": "rus_nsr_anadyr", "type": "Air", "units": ["wp_tu95ms x2"]},
    {"name": "Provideniya Bay (Pacific Fleet detachment)", "side": "red", "base": "rus_nsr_provideniya",
     "type": "Surface", "units": ["rfn_cvt_20380_7-12 x2", "wp_ss_improved_kilo"]},
    {"name": "Northern Fleet Arctic group", "side": "red", "base": "home_rus_severomorsk", "type": "Surface",
     "at": [73.6, 73.0], "units": ["wp_bpk_udaloy_98", "rfn_ffg_22350_5-8", "rfn_cvt_20380_3-6"]},
    {"name": "Ramsund Naval Station harbour", "side": "blue", "base": "nor_nsr_ramsund", "type": "Surface",
     "units": ["knm_cor_skjold x2"]},
    {"name": "Standing NATO Maritime Group 1", "side": "blue", "base": "nor_nsr_ramsund", "type": "Surface",
     "at": [71.6, 24.0], "units": ["usn_ddg_burke_f1_051_late", "rn_ff_type23_mlu", "hdms_iver_huitfeldt_mlu",
                                   "rn_aor_tide"], "cargo": "full"},
    {"name": "Astute-class submarine, Barents Sea", "side": "blue", "base": "nor_nsr_ramsund", "type": "Surface",
     "at": [73.5, 36.0], "units": ["rn_ssn_astute"]},
    {"name": "Bering Strait task group", "side": "blue", "base": "us_nsr_nome", "type": "Surface",
     "at": [64.9, 191.5], "units": ["usn_ddg_burke_f2a_100_late", "usn_ddg_burke_f2a_108_late",
                                    "usn_tao_kaiser"], "cargo": "full"},
    {"name": "Seawolf-class submarine, Chukchi Sea", "side": "blue", "base": "us_nsr_nome", "type": "Surface",
     "at": [71.0, 186.0], "units": ["usn_ssn_seawolf_2027"]},
    {"name": "Nome Airport P-8A Poseidon", "side": "blue", "base": "us_nsr_nome_air", "type": "Air",
     "units": ["usn_p8_2027 x2"]},
    {"name": "Eielson Air Force Base F-22A", "side": "blue", "base": "us_nsr_eielson", "type": "Air",
     "units": ["usaf_f-22 x6"]},
    {"name": "Eielson Air Force Base KC-135R", "side": "blue", "base": "us_nsr_eielson", "type": "Air",
     "units": ["usaf_stratotanker x2"]},
]

# Patrols for the groups at sea: 35 nm rings on water (build_dynamic_campaign.water_ring
# round each "at", rounded); submarines hold theirs.
PATROLS = [
    {"force": "Northern Fleet Arctic group",
     "points": [[73.941, 75.341], [73.117, 75.27], [73.117, 72.432], [73.941, 72.361]]},
    {"force": "Standing NATO Maritime Group 1",
     "points": [[72.162, 24.493], [71.441, 25.769], [71.036, 23.536], [71.742, 22.202]]},
    {"force": "Astute-class submarine, Barents Sea", "hold": True,
     "points": [[73.907, 37.487], [73.083, 37.417], [73.083, 34.583], [73.907, 34.513]]},
    {"force": "Bering Strait task group",
     "points": [[65.483, 191.5], [64.894, 192.874], [64.317, 191.5], [64.894, 190.126]]},
    {"force": "Seawolf-class submarine, Chukchi Sea", "hold": True,
     "points": [[71.583, 186.0], [70.991, 187.79], [70.417, 186.0], [70.991, 184.21]]},
]

LABELS = [("Barents Sea", 73.0, 38.0), ("White Sea", 65.8, 37.5), ("Kara Sea", 75.5, 72.0),
          ("Laptev Sea", 76.0, 124.0), ("East Siberian Sea", 73.5, 160.0), ("Chukchi Sea", 70.5, 192.0),
          ("Bering Strait", 65.2, 189.5), ("Novaya Zemlya", 74.0, 56.0), ("Franz Josef Land", 81.3, 55.0),
          ("Severnaya Zemlya", 79.3, 97.0), ("New Siberian Islands", 75.3, 145.0),
          ("Wrangel Island", 71.3, 180.5), ("Svalbard", 78.5, 18.5), ("Kara Gate", 69.9, 58.5),
          ("Vilkitsky Strait", 78.3, 106.5)]

# Civil sea lanes along the route, from the Kola east. Every leg is water on
# the land mask at 1 nm steps (found by an A* search on it through the route's
# gates, then cut to the fewest straight legs).
LANES = [
    ("Norwegian coast to the Kola", 2,
     [(69.9, 16.0), (71.49, 26.72), (69.87, 33.66), (69.45, 33.55)]),
    ("White Sea: Severodvinsk to the Barents Sea", 1,
     [(64.62, 39.75), (65.73, 39.66), (67.11, 41.64), (69.03, 43.62), (69.1, 43.8)]),
    ("Northern Sea Route: Kola Inlet to the Kara Gate", 2,
     [(69.45, 33.55), (69.67, 45.46), (70.39, 57.42), (70.42, 57.85)]),
    ("Northern Sea Route: Kara Gate to Dikson", 2,
     [(70.42, 57.85), (73.36, 67.38), (73.7, 76.1), (73.52, 80.45)]),
    ("Yamal LNG: Sabetta to the Kara Sea", 2,
     [(71.27, 72.2), (73.02, 73.35), (73.7, 70.5)]),
    ("Northern Sea Route: Dikson to the Vilkitsky Strait", 1,
     [(73.52, 80.45), (76.55, 90.38), (76.48, 97.83), (77.86, 104.21), (77.75, 106.0)]),
    ("Northern Sea Route: Laptev Sea and the Sannikov Strait", 1,
     [(77.75, 106.0), (76.5, 123.86), (74.57, 138.6), (74.6, 140.5)]),
    ("Laptev Sea to Tiksi", 1,
     [(75.0, 132.0), (71.68, 129.62), (71.62, 129.0)]),
    ("Northern Sea Route: East Siberian Sea to Pevek", 1,
     [(74.6, 140.5), (72.8, 153.9), (70.64, 165.21), (69.77, 170.32), (69.74, 170.3)]),
    ("Northern Sea Route: Pevek and the Long Strait to the Bering Strait", 1,
     [(69.74, 170.3), (70.24, 170.537), (69.7, 182.582), (66.63, 190.068), (66.0, 190.4)]),
    ("Bering Strait to the Bering Sea", 2,
     [(66.0, 190.4), (63.4, 187.89), (62.2, 188.0)]),
    ("Bering Strait to Nome", 1,
     [(66.0, 190.4), (64.6, 193.27), (64.45, 194.5)]),
]


def apply(world):
    """GCO with the Arctic bases, forces, patrols, place names and lanes added.

    Raises ValueError when an id or name is already taken, when a supply
    source or home base is missing, or when a force is based with the other
    side: the world must change here, not silently."""
    new = copy.deepcopy(world)
    bases = {b["id"]: b for b in new["bases"]}
    for b in BASES:
        if b["id"] in bases:
            raise ValueError("Arctic base already in GCO: " + b["id"])
        bases[b["id"]] = copy.deepcopy(b)
        new["bases"].append(bases[b["id"]])
    for b in BASES:
        for key in ("supplyFrom", "port"):
            if key in b and b[key] not in bases:
                raise ValueError(f"Arctic base {b['id']}: {key} {b[key]} is not a GCO base")
    names = {f["name"] for f in new["forces"]}
    for f in FORCES:
        if f["name"] in names or f["base"] not in bases or bases[f["base"]]["side"] != f["side"]:
            raise ValueError("invalid Arctic force: " + f["name"])
        names.add(f["name"])
        new["forces"].append(copy.deepcopy(f))
    patrolled = {p["force"] for p in new["patrols"]}
    for p in PATROLS:
        if p["force"] not in names or p["force"] in patrolled:
            raise ValueError("invalid Arctic patrol: " + p["force"])
        patrolled.add(p["force"])
        new["patrols"].append(copy.deepcopy(p))
    labelled = {l["text"] for l in new["labels"]}
    new["labels"] += [{"text": t, "lat": la, "lon": lo} for t, la, lo in LABELS if t not in labelled]
    lanes = {l["name"] for l in new["traffic"]["lanes"]}
    for name, weight, points in LANES:
        if name in lanes:
            raise ValueError("Arctic lane already in GCO: " + name)
        new["traffic"]["lanes"].append({"name": name, "weight": weight, "points": [list(p) for p in points]})
    return new
