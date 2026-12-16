#!/usr/bin/env python3
"""GCO: Northern Sea Route 2028, a regional campaign cut from Global Command Operations.

    python3 integration/world-sandbox/build_regions.py      (builds GCO, then this)

Global Command Operations (GCO) is one war across the world. Northern Sea
Route is the same war inside 62-85N and 15E-145W (215 in the campaign's
continuous longitude): the Barents and White Seas, the Kara, Laptev, East
Siberian and Chukchi Seas, the Bering Strait and the north of the Bering Sea,
along the route Russian shipping takes between the Kola and the Pacific.

It starts on GCO's date, 1 October 2028, with the route clear of ice, and is
a race against the freeze. SEST's sea ice model (runtime/SeaIceModel.cs, its
Python twin tools/sea_ice_model.py: NSIDC's 2016-2025 median edge) closes the
Vilkitsky Strait and the Laptev Sea around 20 October, the East Siberian Sea
and Pevek by 1 November and the Kara Sea in November; the Kara Gate, the
Barents Sea and the Bering Strait stay open into December. On the campaign
map runtime/CampaignIce.cs caps a surface group in heavy pack (60 % and
more) at a crawl, as no hull in the game has an ice class yet; submarines
pass under. Every Arctic base east of the Kola draws its supply by convoy
along the route (from Severomorsk in the west, from Provideniya in the
east) or, on the islands, by airlift from Olenya, so what is not delivered
before the freeze must come by air.

Like GCO: Northern Flank 2028 (build_northern_flank.py) it is cut from GCO's
generated campaign.json every time GCO is built and never edited by hand:
GCO's forces, buy list, prices, ranks, convoys and texts flow through. What
it adds is what the Arctic needs and GCO does not have:

- fourteen bases on real sites: Severodvinsk, Rogachevo, Nagurskoye,
  Sabetta, Dikson, Tiksi, Temp, Pevek, Anadyr and Provideniya for Russia;
  Ramsund, the Port of Nome, Nome Airport and Eielson for the coalition,
  with the runway headings their charts give;
- the forces that hold them, two task groups at sea per side and two
  submarines on patrol, all of them buyable kit at GCO's prices;
- five sea regions, four fleets and ten Career starts (two of them GCO's);
- twelve sea lanes along the route, proved wet on the land mask, an
  airway, and map labels.

Its id is not GCO's. SEST's GCO presentation (the side choice, the opening
brief, the shipyard rows, the battle photo cards) applies to it through
runtime/GcoCampaigns.cs, as to Northern Flank.

Everything placed here is a scenario choice, as in GCO: which side holds a
base, what is based there in October 2028, the Port of Nome and Provideniya
as forward depots, and F-22s dispersed to Eielson.
"""
import copy
import json
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_northern_flank as nf  # noqa: E402  shared cut helpers
import command_structure as cs  # noqa: E402

GCO_ID = "sest.world_sandbox_2028.regional"      # the campaign every regional cut is built from
CAMPAIGN_ID = "sest.world_sandbox_2028.northern_sea_route"
FOLDER = "sest-gco-northern-sea-route-2028"
NAME = "GCO: Northern Sea Route 2028"
# GCO's world weather beside the campaign (world_climate.py, read by runtime/WorldClimate.cs),
# under an id of its own so its weather model is its own.
CLIMATE_ID = "sest-world-northern-sea-route"
REGIONS_FILE = "sea_regions_northern_sea_route.json"
VALIDATOR = HERE / "check_dynamic_campaign.py"
BOUNDS = (62.0, 85.0, 15.0, 215.0)          # south, north, west, east (continuous longitude)
# Dynamic Campaign Mod draws the game's globe: centred on the Laptev Sea, the
# route from the Kola to the Bering Strait spans some 44 degrees of arc,
# about Northern Flank's width.
VIEW = {"lat": 76.0, "lon": 110.0, "pixelsPerDegree": 18.0}

# id: (name, [(south, north, west, east), ...]). Together they tile the
# bounds edge to edge, so every water point (and every lake) lies in exactly
# one of them; command_structure.check proves it on the land mask.
REGIONS = {
    "barents_white": ("Barents, Pechora and White Seas", [(62, 85, 15, 58), (62, 72, 58, 61)]),
    "kara": ("Kara Sea", [(72, 85, 58, 105), (62, 72, 61, 105)]),
    "laptev": ("Laptev Sea", [(62, 85, 105, 142)]),
    "east_siberian": ("East Siberian Sea", [(62, 85, 142, 180)]),
    "chukchi_bering": ("Chukchi Sea and Bering Strait", [(62, 85, 180, 215)]),
}
INLAND = []

# (id, name, navy, side, base, depot, [regions]): navy ids from Dynamic
# Campaign Mod's own commander book (tools/tests/test_world_commander_book.py).
FLEETS = [
    ("royal_norwegian_navy", "Royal Norwegian Navy", "rnon", "blue", "nor_nsr_ramsund", "nor_nsr_ramsund",
     ["barents_white", "kara"]),
    ("us_3rd_fleet", "US 3rd Fleet", "usn", "blue", "us_nsr_nome", "us_nsr_nome",
     ["laptev", "east_siberian", "chukchi_bering"]),
    ("northern_fleet", "Northern Fleet", "soviet", "red", "home_rus_severomorsk", "home_rus_severomorsk",
     ["barents_white", "kara", "laptev", "east_siberian"]),
    ("pacific_fleet", "Pacific Fleet", "soviet", "red", "rus_nsr_provideniya", "rus_nsr_provideniya",
     ["chukchi_bering"]),
]

# GCO's own Career starts that lie inside the bounds, taken by id.
GCO_STARTS = ("gco_us_kola", "gco_ru_bear_gap")

# Starts of its own, shaped as command_structure.CAREER_STARTS. Plain ASCII.
STARTS = [
    ("nsr_no_varanger", "Off Hammerfest", ["Norway"], "tf", "medium", 70.6, 21.0,
     cs._hold("Watch the Varanger approaches",
              "Every Northern Fleet group bound for the Norwegian Sea, and every convoy for the Northern Sea Route, "
              "passes north of Vardo within reach of the Kola's radars. Take station within 30 nm of the marked "
              "point and keep a ship there for 12 hours in all within 2 days. Expect MiG-31s and Su-33s from the "
              "Kola and submarines out of Gadzhiyevo.", 70.55, 31.6, 30, 12, 2)),
    ("nsr_uk_kara_gate", "Barents Sea, north of the Kola", ["UK"], "sub", "hard", 72.5, 30.0,
     cs._hold("Watch the Kara Gate",
              "Convoys for Dikson, Sabetta and the Laptev Sea leave the Barents Sea through the Kara Gate, between "
              "Novaya Zemlya and Vaygach. Take the boat within 30 nm of the strait's western approach and keep it "
              "there for 18 hours in all within 5 days. Expect MiG-31s from Rogachevo and the fleet's corvettes; "
              "the Kara Gate stays clear of ice into December.", 70.3, 56.5, 30, 18, 5)),
    ("nsr_us_bering", "Norton Sound, off Nome", ["US"], "tf", "easy", 64.0, 193.0,
     cs._hold("Hold the Bering Strait",
              "The Pacific Fleet's way into the Arctic, and Russia's supply for Pevek and Chukotka, runs through "
              "the Bering Strait past the Diomedes. Take station within 25 nm of the marked point and keep a ship "
              "there for 12 hours in all within 2 days. Expect MiG-31s and Tu-95s from Anadyr.",
              65.9, 190.6, 25, 12, 2)),
    ("nsr_us_long_strait", "Chukchi Sea, off Point Hope", ["US"], "sub", "hard", 68.0, 192.5,
     cs._hold("Watch the Long Strait",
              "Ships on the Northern Sea Route pass between Wrangel Island and the Chukotka coast. Take the boat "
              "within 30 nm of the marked point and keep it there for 18 hours in all within 4 days. The strait "
              "is shallow, and from late October heavy pack closes it: what you cannot pass under, you cannot "
              "pass.", 70.2, 177.5, 30, 18, 4)),
    ("nsr_ru_kara_gate", "Barents Sea, east of the Kola", ["Russia"], "tf", "easy", 69.8, 40.0,
     cs._hold("Hold the Kara Gate",
              "The route's western gate must stay open for the convoys to Dikson and Sabetta. Take station within "
              "30 nm of the Kara Gate and keep a ship there for 12 hours in all within 3 days. Expect NATO "
              "submarines in the Barents Sea and P-8s from Evenes.", 70.42, 57.85, 30, 12, 3)),
    ("nsr_ru_vilkitsky", "Kara Sea, off Dikson", ["Russia"], "tf", "medium", 73.8, 79.0,
     cs._hold("Hold the Vilkitsky Strait",
              "The Vilkitsky Strait between Cape Chelyuskin and Severnaya Zemlya is the route's narrowest point "
              "and the first to freeze. Take station within 30 nm of it and keep a ship there for 12 hours in all "
              "within 4 days, before the pack closes it around 20 October.", 77.85, 104.3, 30, 12, 4)),
    ("nsr_ru_bering", "Bering Sea, off Provideniya", ["Russia"], "tf", "medium", 64.2, 187.5,
     cs._hold("Close the Bering Strait",
              "Close the Bering Strait to the coalition. Take station within 25 nm of the marked point and keep a "
              "ship there for 18 hours in all within 2 days. Expect the US 3rd Fleet out of Nome, P-8s and F-22s "
              "from Alaska.", 66.0, 190.3, 25, 18, 2)),
    ("nsr_ru_north_cape", "Barents Sea, off the Kola Inlet", ["Russia"], "sub", "hard", 70.3, 34.5,
     cs._intercept("Find the NATO group off the North Cape",
                   "A NATO task group with a replenishment ship is believed to be working north of the North Cape, "
                   "covering the approaches to the Barents Sea. Find it and engage it within 3 days. Expect P-8s "
                   "from Evenes and a submarine screening the group.", 71.6, 24.0, 60, 3)),
]


def _field(unit, heading, lat, lon):
    return {"unit": unit, "heading": heading, "lat": lat, "lon": lon}


# Bases GCO does not have, on real sites (key order as GCO's). Runway headings
# are the charts' (true for Eielson and Nome, the runway's number otherwise).
EXTRA_BASES = [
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
     "airlifts": 10},
]

# Forces GCO does not have; key order as GCO's.
EXTRA_FORCES = [
    {"name": "Severodvinsk (Sevmash) boats on trials", "side": "red", "base": "rus_nsr_severodvinsk",
     "type": "Surface", "units": ["wp_ssgn_yasen_m", "wp_ssbn_borei_a"]},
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
EXTRA_PATROLS = [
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

# Where a nation takes delivery: listed nations first, then the side's theatre
# yard. Every one is a naval depot of its side here.
NATION_YARDS = {"US": "us_nsr_nome, nor_nsr_ramsund", "Russia": "home_rus_severomorsk, rus_nsr_provideniya"}
THEATRE_YARD = {"blue": "nor_nsr_ramsund", "red": "rus_nsr_provideniya, home_rus_severomorsk"}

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

# Airways between real airports, with an airline that flies them (the civ_a320
# squadrons' liveries, language_en/aircraft_names.ini: Squadron36 = Aeroflot).
AIRWAYS = [
    ("Murmansk - Arkhangelsk", 1, [(68.78, 32.75), (64.6, 40.72)], ["civ_a320/Squadron36"]),
]

DESCRIPTION = (
    "October 2028. Global Command Operations' war along the Northern Sea Route, from the Kola and the White Sea "
    "through the Kara, Laptev and East Siberian Seas to the Bering Strait, in a race against the freeze.\n\n"
    "Command either coalition's fleets as Theatre Commander, or start a Career as one officer of a navy you "
    "choose. The forces, buy list and prices are GCO's inside 62-85N and 15E-145W, with fourteen Arctic bases, "
    "four fleets and ten Career starts of its own. The route is clear of ice until mid-October; then the pack "
    "closes it from the Vilkitsky Strait east, and a ship without an ice class can barely move in it. F11 shows "
    "combat costs.\n\n"
    "A hypothetical scenario: alignments, access and forces are design assumptions. Requires the SEST "
    "collection.")

SITUATION = {
    "blue": [
        "1 October 2028. The war has reached the Russian Arctic. The Northern Sea Route carries Yamal's gas and "
        "the supply of every Russian base from Novaya Zemlya to Chukotka, and it is clear of ice until about the "
        "middle of October.",
        "Close the route before the ice does: watch the Kara Gate and the Vilkitsky Strait, hold the Barents Sea "
        "and the Bering Strait, and strike the convoys and the air bases that cover them. The pack closes the "
        "Vilkitsky Strait and the Laptev Sea around 20 October, the East Siberian Sea by November and the Kara "
        "Sea in November; a surface ship without an ice class can barely move in it, but submarines pass under."],
    "red": [
        "1 October 2028. NATO has carried the war to the Arctic. The Northern Sea Route is the fleet's way "
        "between the Kola and the Pacific, and its convoys supply every base from Dikson to Pevek. It is clear "
        "of ice until about the middle of October.",
        "See the convoys through before the freeze, keep the Kara Gate and the Vilkitsky Strait open, and keep "
        "NATO out of the Barents Sea and the Bering Strait. The pack closes the Vilkitsky Strait around 20 "
        "October and the East Siberian Sea by November: what is not delivered by then must come by air."],
}
GUIDE_WAR = ("October 2028. The war along the Northern Sea Route, from the Kola to the Bering Strait, against "
             "the freeze. Forces, access and alignments are hypothetical.")


def inside(lat, lon):
    s, n, w, e = BOUNDS
    return s <= lat <= n and w <= lon <= e


def regions_file():
    return cs.regions_file(REGIONS, name="Northern Sea Route", comment=(
        "GCO: Northern Sea Route 2028's sea regions for Dynamic Campaign Mod, the same for both sides; built by "
        "integration/world-sandbox/build_northern_sea_route.py. Rectangles inside 62-85N, 15-215E in the "
        "campaign's continuous longitude."))


def fleets():
    return [{"id": fid, "name": name, "navy": navy, "side": side, "base": base, "depot": depot,
             "regions": list(regions)} for fid, name, navy, side, base, depot, regions in FLEETS]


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


def yards(gco):
    """Every nation of both sides takes delivery at a naval depot here."""
    side_of = {n: s["id"] for s in gco["sides"] for n in s["nations"]}
    nations = list(gco["yards"]) + [n for s in gco["sides"] for n in s["nations"] if n not in gco["yards"]]
    return {nation: NATION_YARDS.get(nation, THEATRE_YARD[side_of[nation]]) for nation in nations}


def build(gco):
    """Northern Sea Route as a dict: GCO cut to the bounds plus this file's own parts."""
    if gco["id"] != GCO_ID:
        raise ValueError("build from GCO, not from a campaign cut from it")
    ns = copy.deepcopy(gco)
    s, n, w, e = BOUNDS
    ns.update(id=CAMPAIGN_ID, name=NAME, description=DESCRIPTION)
    ns["bounds"] = {"latMin": s, "latMax": n, "lonMin": w, "lonMax": e}
    ns["view"] = dict(VIEW)

    ns["bases"] = [b for b in ns["bases"] if inside(b["lat"], b["lon"])]
    ids = {b["id"] for b in ns["bases"]}
    for b in EXTRA_BASES:
        if b["id"] in ids or not inside(b["lat"], b["lon"]):
            raise ValueError("invalid extra base: " + b["id"])
        ids.add(b["id"])
        ns["bases"].append(copy.deepcopy(b))
    kept = {b["id"]: b for b in ns["bases"]}
    for b in ns["bases"]:
        if "supplyFrom" in b and b["supplyFrom"] not in kept:
            depots = [d for d in ns["bases"] if d.get("depot") and d["side"] == b["side"]]
            b["supplyFrom"] = min(depots, key=lambda d: (nf.gc_nm((b["lat"], b["lon"]), (d["lat"], d["lon"])),
                                                         d["id"]))["id"]
        if b.get("port") and b["port"] not in kept:
            raise ValueError(f"base {b['id']}'s port {b['port']} is outside the bounds")

    ns["forces"] = [f for f in ns["forces"] if f["base"] in kept]
    for f in ns["forces"]:
        if "at" in f and not inside(*f["at"]):
            raise ValueError(f"force {f['name']} starts outside the bounds")
    names = {f["name"] for f in ns["forces"]}
    for f in EXTRA_FORCES:
        if f["name"] in names or f["base"] not in kept or kept[f["base"]]["side"] != f["side"]:
            raise ValueError("invalid extra force: " + f["name"])
        names.add(f["name"])
        ns["forces"].append(copy.deepcopy(f))
    ns["patrols"] = [p for p in ns["patrols"] if p["force"] in names]
    for p in EXTRA_PATROLS:
        if p["force"] not in names or any(q["force"] == p["force"] for q in ns["patrols"]):
            raise ValueError("invalid extra patrol: " + p["force"])
        ns["patrols"].append(copy.deepcopy(p))
    for p in ns["patrols"]:
        if not all(inside(*pt) for pt in p["points"]):
            raise ValueError(f"patrol of {p['force']} leaves the bounds")

    ns["labels"] = [{"text": t, "lat": la, "lon": lo} for t, la, lo in LABELS]
    ns["yards"] = yards(gco)
    choices = {}
    for unit, picks in gco["yardChoices"].items():
        mine = [i for i in nf._ids(picks) if i in kept]
        if len(mine) >= 2:
            choices[unit] = ", ".join(mine)
    ns["yardChoices"] = choices
    ns["aircraftYards"] = {nation: ", ".join(mine) for nation, picks in gco["aircraftYards"].items()
                           for mine in [[i for i in nf._ids(picks) if i in kept]] if mine}

    for side, lines in SITUATION.items():
        ns["story"]["opening"][side]["situation"] = list(lines)
    ns["texts"]["guideWar"] = GUIDE_WAR

    traffic = ns["traffic"]
    traffic["lanes"] = [{"name": nm, "weight": wt, "points": [list(p) for p in pts]} for nm, wt, pts in LANES]
    traffic["airways"] = [{"name": nm, "weight": wt, "suspended": False, "points": [list(p) for p in pts],
                           "airliners": list(al)} for nm, wt, pts, al in AIRWAYS]
    traffic["airliners"] = sorted({a for _n, _w, _p, al in AIRWAYS for a in al},
                                  key=lambda a: (a.split("/")[0], int(a.rsplit("Squadron", 1)[1])))

    ns["seaRegions"] = REGIONS_FILE
    ns["fleets"] = fleets()
    ns["careerStarts"] = career_starts(gco)
    import build_dynamic_campaign       # the campaign checker's land mask
    cs.check(ns, is_water=build_dynamic_campaign.is_water, regions=REGIONS, bounds=BOUNDS, inland=INLAND,
             label="Northern Sea Route command structure")
    return ns


render = nf.render


def climate():
    """GCO's world-weather sidecar (world_climate.document()) under this campaign's id and name."""
    import world_climate
    doc = world_climate.document()
    doc.update(id=CLIMATE_ID, name="World weather: Northern Sea Route")
    errors = world_climate.check(doc)
    if errors:
        raise ValueError("; ".join(errors))
    return doc


def write(gco, pack):
    """Write campaign.json, its world-weather sidecar and the regions file into the
    pack's dynamic_campaigns folder, then run the campaign checker on the result."""
    ns = build(gco)
    output = pack / FOLDER / "campaign.json"
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(render(ns), encoding="utf-8")
    import world_climate
    (output.parent / world_climate.FILE_NAME).write_text(world_climate.render(climate()), encoding="utf-8",
                                                         newline="\n")
    # Dynamic Campaign Mod reads "seaRegions" from beside the campaign folders.
    (pack / REGIONS_FILE).write_text(render(regions_file()), encoding="utf-8")
    result = subprocess.run([sys.executable, str(VALIDATOR), str(output)], capture_output=True, text=True)
    if result.returncode:
        raise ValueError(result.stdout + result.stderr)
    return ns


if __name__ == "__main__":
    import build_regions
    pack = build_regions.PACK
    gco = json.loads((pack / "sest-world-regions-2028" / "campaign.json").read_text(encoding="utf-8"))
    ns = write(gco, pack)
    print(f"{NAME}: {len(ns['bases'])} bases; {len(ns['forces'])} forces; {len(ns['patrols'])} patrols; "
          f"{len(ns['catalogue'])} buy entries; {len(ns['careerStarts']['starts'])} Career starts")
