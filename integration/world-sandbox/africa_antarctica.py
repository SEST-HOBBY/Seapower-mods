#!/usr/bin/env python3
"""Africa and Antarctica in Global Command Operations (GCO).

    python3 integration/world-sandbox/build_regions.py      (builds GCO with this applied)

Until this layer GCO held 20 of its 232 bases in Africa, all on the northern
and eastern edge (Egypt, Djibouti, Russia's detachments in Libya and the
Sahel, Reunion), none on the Atlantic coast and none on the mainland south of
Bangui; Antarctica had Wilkins Aerodrome and two map labels. The owner asked
why (24 Dec 2026) and chose to fill both out, African navies included.

WHAT IS REAL AND WHAT IS ASSUMED

Every base is a real site at its public position. Three things are design
assumptions, as everywhere in GCO (its description says so):

- Sides. The engine has two sides and no neutrals. Morocco, Nigeria and Kenya
  join the coalition (Morocco and Kenya are major non-NATO allies of the
  United States). Algeria, armed almost wholly from Russia, joins Red. South
  Africa is non-aligned; it is placed with Red because it exercises at sea
  with Russia and China (Mosi) and because a Red navy at the Cape gives the
  Cape route something to fight over. NATION_SIDE is the one place to change.
- Stand-in units. The collection has no ships or aircraft of these five
  nations, so each force uses the type a nation really operates where the
  collection has it under another flag, and the closest type where it does
  not. STAND_INS says which is which, unit by unit.
- Port Sudan. Russia and Sudan agreed a naval logistics point there in 2025
  and it has not opened; here it has.

ANTARCTICA

The Antarctic Treaty (Article I) forbids military bases and manoeuvres and
allows military people and equipment in support of science. So the continent
gets the logistics airfields of nations already in GCO and nothing else: no
force is stationed at any of them. The campaign opens on 1 October, when the
sea ice is at its widest, so they are air bases, not ports. Two sub-Antarctic
harbours north of the treaty area (South Georgia, Kerguelen) are ordinary
territory and are added as ports.

Longitudes are GCO's continuous ones; everything here lies between 100 W and
180 E, so they read as on a chart. Runway headings are the main runway's
number times ten (HEADING_SOURCE says where each came from).

Existing saves: bases, forces and nations are only added, never removed or
renamed, which is what Dynamic Campaign Mod's save check needs.
"""
import copy

NATION_SIDE = {"Morocco": "blue", "Nigeria": "blue", "Kenya": "blue",
               "Algeria": "red", "South_Africa": "red"}

# What each new nation's units stand for. basis: "in service" (the nation
# operates this type), "same class" (this class under another navy's flag),
# "closest type" (nothing nearer in the collection).
STAND_INS = {
    "Algeria": {
        "wp_ss_improved_kilo": ("in service", "Project 636 Kilo"),
        "wp_ss_kilo": ("in service", "Project 877EKM Kilo"),
        "plan_type_056a": ("same class", "El Moutassadi (Type 056 corvette, delivered 2023)"),
        "wp_mrk_nanuchka": ("in service", "Rais Hamidou class (Nanuchka II)"),
        "alg_su-30mka": ("in service", "Su-30MKA"),
        "wp_mi-24vp": ("closest type", "Mi-24 Mk III Superhind"),
    },
    "Morocco": {
        "fr_ffg_aquitaine_asw": ("same class", "Mohammed VI (FREMM, anti-submarine)"),
        "ae_ffg_descubierta": ("same class", "Lieutenant Colonel Errhamani (Descubierta class)"),
        "fr_ffg_lafayette_version_opv": ("closest type", "Floreal class"),
        "usaf_f-16cm-bl52d": ("closest type", "F-16C Block 52+"),
        "usaf_f-5e": ("in service", "F-5E Tiger II"),
    },
    "South_Africa": {
        "san_valour": ("in service", "Valour class (MEKO A-200SAN)"),
        "san_ss_heroine": ("in service", "Heroine class (Type 209/1400mod)"),
        "san_ipv_warrior": ("in service", "Warrior class (inshore patrol vessels)"),
        "san_drakensberg": ("in service", "SAS Drakensberg (supply ship)"),
        "saaf_gripen_c": ("in service", "JAS 39C Gripen, 2 Squadron"),
        "usaf_c-130": ("in service", "C-130BZ Hercules"),
    },
    "Nigeria": {
        "phl_ff_hamilton": ("same class", "NNS Thunder and NNS Okpabana (Hamilton-class cutters)"),
        "paf_jf-17_blk_ii": ("in service", "JF-17 Thunder"),
    },
    "Kenya": {
        "rn_opv_river_batch2": ("closest type", "KNS Jasiri (offshore patrol vessel)"),
        "usaf_f-5e": ("in service", "F-5E Tiger II"),
    },
}

# Per-nation unit lists Dynamic Campaign Mod draws on (GCO's ground and
# convoys tables). Land units: what the army fields where the collection has
# it, else the closest type.
NATION_UNITS = {
    "Algeria": {"garrisons": ["wp_spa_2s3", "wp_bm-30_mlrs"], "airDefence": ["wp_sam_site_sa_20b", "wp_sam_site_sa-17"],
                "troops": ["wp_mbt_t-72a", "wp_ifv_bmp-2"],
                "escorts": "plan_type_056a", "airlifts": "wp_il-76md"},
    "Morocco": {"garrisons": ["usa_spa_m109a2", "fr_spa_caesar"],
                # Its FD-2000B batteries are the HQ-9 sold abroad.
                "airDefence": ["pla_sam_site_hq-9be", "usa_aaa_vulcan"],
                "troops": ["usa_mbt_m1a1hc", "usa_mbt_m60", "usa_apc_m113"],
                "escorts": "ae_ffg_descubierta", "airlifts": "usaf_c-130"},
    "South_Africa": {"garrisons": ["usa_spa_m109a2"], "airDefence": ["nato_aaa_gdf"],
                     "troops": ["rn_mbt_mk13", "uk_ifv_fv510"],
                     "escorts": "san_valour", "airlifts": "usaf_c-130"},
    "Nigeria": {"garrisons": ["wp_mlrs_bm-21"], "airDefence": ["fr_sam_roland_launcher"],
                "troops": ["wp_mbt_t-72a", "wp_mbt_t-55"],
                "escorts": "phl_ff_hamilton", "airlifts": "usaf_c-130"},
    "Kenya": {"garrisons": ["usa_spa_m109a2"], "airDefence": ["nato_aaa_gdf"],
              "troops": ["rn_mbt_mk13", "usa_apc_m113"],
              "escorts": "rn_opv_river_batch2", "airlifts": "usaf_c-130"},
}
MERCHANTS = {"blue": ["civ_ms_sealift_pacific", "civ_ms_c8", "civ_ms_roro_a"],
             "red": ["civ_ms_bulk", "civ_ms_freighter_a"]}

# Where each runway heading comes from: "wikipedia" = the airport page's
# runway number, read 24 Dec 2026; "memory" = not checked against a chart.
HEADING_SOURCE = {
    "afr_dza_tamanrasset": "wikipedia", "afr_mar_meknes": "wikipedia", "afr_zaf_makhado": "wikipedia",
    "afr_zaf_waterkloof": "wikipedia", "afr_nga_makurdi": "wikipedia", "afr_ken_laikipia": "wikipedia",
    "afr_us_manda_bay": "wikipedia", "afr_uk_ascension": "wikipedia", "afr_esp_gando": "wikipedia",
    "afr_fra_dzaoudzi": "wikipedia", "afr_tur_mogadishu": "wikipedia", "afr_rus_maaten_al_sarra": "wikipedia",
    "afr_rus_ouagadougou": "wikipedia", "ant_us_phoenix": "wikipedia", "ant_chl_marsh": "wikipedia",
    "ant_uk_rothera": "wikipedia", "ant_rus_novo": "wikipedia",
    "afr_dza_oum_el_bouaghi": "memory", "afr_mar_ben_guerir": "memory", "afr_ind_agalega": "memory",
    "afr_egy_berenice_air": "memory", "ant_nor_troll": "memory", "ant_chn_zhongshan": "memory",
}


def _field(unit, heading, lat, lon):
    return {"unit": unit, "heading": heading, "lat": lat, "lon": lon}


def _home_port(bid, name, nation, lat, lon):
    return {"id": bid, "name": name, "side": NATION_SIDE[nation], "nation": nation, "kind": "NavalBase",
            "lat": lat, "lon": lon, "income": 6, "homeland": True, "depot": True, "production": 1,
            "convoys": 10}


def _home(bid, name, nation, kind, lat, lon, supply, heading=None, field="airfield_small_1"):
    base = {"id": bid, "name": name, "side": NATION_SIDE[nation], "nation": nation, "kind": kind,
            "lat": lat, "lon": lon, "income": 1, "homeland": True}
    if kind == "AirBase":
        base["field"] = _field(field, heading, lat, lon)
    base["supplyFrom"] = supply
    return base


def _outpost(bid, name, side, nation, kind, lat, lon, supply, heading=None, field="airfield_small_1"):
    """A base away from home, as the southern access bases are: no income, a quarter of the stocks."""
    base = {"id": bid, "name": name, "side": side, "nation": nation, "kind": kind, "lat": lat, "lon": lon,
            "income": 0, "startShare": 0.25, "supplyFrom": supply}
    if kind == "AirBase":
        base["field"] = _field(field, heading, lat, lon)
    return base


BASES = [
    # --- Algeria (Red) ---------------------------------------------------------
    _home_port("afr_dza_mers_el_kebir", "Mers El Kebir Naval Base", "Algeria", 35.741, -0.7),
    _home("afr_dza_oum_el_bouaghi", "Oum El Bouaghi Air Base", "Algeria", "AirBase", 35.879, 7.27,
          "afr_dza_mers_el_kebir", 120, "wp_airbase_1"),
    _home("afr_dza_tamanrasset", "Tamanrasset Air Base", "Algeria", "AirBase", 22.811, 5.451,
          "afr_dza_mers_el_kebir", 20),
    # --- Morocco (Blue) --------------------------------------------------------
    _home_port("afr_mar_ksar_sghir", "Ksar Sghir Naval Base", "Morocco", 35.853, -5.56),
    _home("afr_mar_casablanca", "Casablanca Naval Base", "Morocco", "NavalBase", 33.624, -7.61,
          "afr_mar_ksar_sghir"),
    _home("afr_mar_ben_guerir", "Ben Guerir Air Base", "Morocco", "AirBase", 32.131, -7.911,
          "afr_mar_ksar_sghir", 180, "nato_small_airbase"),
    _home("afr_mar_meknes", "Meknes Air Base (Bassatine)", "Morocco", "AirBase", 33.879, -5.515,
          "afr_mar_ksar_sghir", 90, "nato_small_airbase"),
    # --- South Africa (Red) ----------------------------------------------------
    _home_port("afr_zaf_simons_town", "Naval Base Simon's Town", "South_Africa", -34.182, 18.435),
    _home("afr_zaf_durban", "Naval Base Durban (Salisbury Island)", "South_Africa", "NavalBase", -29.877,
          31.03, "afr_zaf_simons_town"),
    _home("afr_zaf_makhado", "Air Force Base Makhado", "South_Africa", "AirBase", -23.16, 29.697,
          "afr_zaf_simons_town", 100, "nato_small_airbase"),
    _home("afr_zaf_waterkloof", "Air Force Base Waterkloof", "South_Africa", "AirBase", -25.83, 28.2225,
          "afr_zaf_simons_town", 10, "nato_small_airbase"),
    # --- Nigeria (Blue) --------------------------------------------------------
    _home_port("afr_nga_lagos", "Western Naval Command (Lagos)", "Nigeria", 6.404, 3.421),
    _home("afr_nga_makurdi", "Makurdi Air Base", "Nigeria", "AirBase", 7.7028, 8.6125, "afr_nga_lagos", 50),
    # --- Kenya (Blue) ----------------------------------------------------------
    _home_port("afr_ken_mombasa", "Mtongwe Naval Base (Mombasa)", "Kenya", -4.071, 39.652),
    _home("afr_ken_laikipia", "Laikipia Air Base", "Kenya", "AirBase", 0.0308, 37.0253, "afr_ken_mombasa", 20),
    # --- The coalition's real footprint ----------------------------------------
    _outpost("afr_us_manda_bay", "Camp Simba (Manda Bay)", "blue", "US", "AirBase", -2.238, 40.91,
             "me_bahrain_nsa_bahrain", 160),
    _outpost("afr_uk_ascension", "RAF Ascension Island (Wideawake)", "blue", "UK", "AirBase", -7.9694,
             -14.3939, "satl_falklands_mare_harbour", 130, "nato_small_airbase"),
    _outpost("afr_esp_las_palmas", "Las Palmas Naval Base", "blue", "Spain", "NavalBase", 28.14, -15.42,
             "home_esp_ferrol"),
    _outpost("afr_esp_gando", "Gando Air Base (Gran Canaria)", "blue", "Spain", "AirBase", 27.9319,
             -15.3867, "home_esp_ferrol", 30, "nato_small_airbase"),
    _outpost("afr_fra_mayotte", "Dzaoudzi Naval Base (Mayotte)", "blue", "France", "Port", -12.78, 45.26,
             "home_fra_toulon"),
    _outpost("afr_fra_dzaoudzi", "Dzaoudzi-Pamandzi Airport (Mayotte)", "blue", "France", "AirBase",
             -12.8047, 45.2811, "home_fra_toulon", 160),
    _outpost("afr_ind_agalega", "Agalega Airfield", "blue", "India", "AirBase", -10.373, 56.61,
             "home_ind_mumbai", 140),
    _outpost("afr_tur_mogadishu", "Camp TURKSOM (Mogadishu)", "blue", "Turkey", "AirBase", 2.0136, 45.3047,
             "home_tur_golcuk", 50),
    _outpost("afr_egy_berenice", "Berenice Naval Base", "blue", "Egypt", "NavalBase", 23.957, 35.502,
             "home_egy_alexandria"),
    _outpost("afr_egy_berenice_air", "Berenice Air Base (Ras Banas)", "blue", "Egypt", "AirBase", 23.989,
             35.466, "home_egy_alexandria", 50),
    # --- Russia in Africa ------------------------------------------------------
    _outpost("afr_rus_maaten_al_sarra", "Maaten al-Sarra Russian Expeditionary Detachment", "red", "Russia",
             "AirBase", 21.6889, 21.8306, "home_rus_novorossiysk", 10),
    _outpost("afr_rus_ouagadougou", "Ouagadougou Air Detachment", "red", "Russia", "AirBase", 12.3531,
             -1.5122, "home_rus_novorossiysk", 40),
    _outpost("afr_rus_port_sudan", "Port Sudan Russian Logistics Point", "red", "Russia", "Port", 19.614,
             37.228, "home_rus_novorossiysk"),
    # --- Sub-Antarctic harbours (north of the treaty area) ----------------------
    _outpost("ant_uk_king_edward_point", "King Edward Point (South Georgia)", "blue", "UK", "Port",
             -54.283, -36.494, "satl_falklands_mare_harbour"),
    _outpost("ant_fra_kerguelen", "Port-aux-Francais (Kerguelen)", "blue", "France", "Port", -49.359,
             70.225, "home_fra_toulon"),
    # --- Antarctic logistics airfields: no force is stationed at any -------------
    _outpost("ant_us_phoenix", "McMurdo Station (Phoenix Airfield)", "blue", "US", "AirBase", -77.824,
             166.754, "wpac_guam_naval_base_apra_harbor", 150),
    _outpost("ant_uk_rothera", "Rothera Air Facility", "blue", "UK", "AirBase", -67.565, -68.144,
             "satl_falklands_mare_harbour", 180),
    _outpost("ant_chl_marsh", "Teniente Marsh Airfield (King George Island)", "blue", "Chile", "AirBase",
             -62.183, -58.955, "home_chl_punta_arenas", 110),
    _outpost("ant_nor_troll", "Troll Airfield", "blue", "Norway", "AirBase", -71.957, 2.453,
             "home_nor_haakonsvern", 120),
    _outpost("ant_rus_novo", "Novolazarevskaya Airfield", "red", "Russia", "AirBase", -70.846, 11.846,
             "home_rus_severomorsk", 100),
    _outpost("ant_chn_zhongshan", "Zhongshan Ice Airfield", "red", "China", "AirBase", -69.399, 76.372,
             "home_chn_zhanjiang", 120),
]

ANTARCTIC_AIRFIELDS = ("ant_us_phoenix", "ant_uk_rothera", "ant_chl_marsh", "ant_nor_troll", "ant_rus_novo",
                       "ant_chn_zhongshan")


# South Africa's own ships and aircraft (Boon's mods): unit -> (the type whose GCO
# price it takes, nation).
OWN_UNITS = {
    "san_valour": ("ran_ffh_anzac", "South_Africa"),
    "san_ss_heroine": ("ch_ss_thomson_mlu", "South_Africa"),
    "saaf_gripen_c": ("mr_gripen_jas39c", "South_Africa"),
    "san_ipv_warrior": ("rn_opv_river_batch2", "South_Africa"),
    "san_drakensberg": ("rfn_aor_pashin", "South_Africa"),
}


def _force(name, base, kind, units, at=None, cargo=None):
    force = {"name": name, "base": base, "type": kind, "units": units}
    if at:
        force["at"] = at
    if cargo:
        force["cargo"] = cargo
    return force


# The forces that hold them; the side is the base's. Quantities are an
# illustrative peacetime presence, not an order of battle.
FORCES = [
    # Algeria
    _force("Mers El Kebir Naval Base harbour", "afr_dza_mers_el_kebir", "Surface",
           ["plan_type_056a named El Moutassadi (940)",
            "wp_mrk_nanuchka x2 named Rais Hamidou (801); Salah Rais (802)"]),
    _force("Mers El Kebir Naval Base submarines", "afr_dza_mers_el_kebir", "Surface",
           ["wp_ss_improved_kilo named Messali El Hadj (021)",
            "wp_ss_kilo x2 named Rais Hadj Mubarek (012); El Hadj Slimane (013)"]),
    _force("Algerian Kilo, Alboran Sea", "afr_dza_mers_el_kebir", "Surface",
           ["wp_ss_improved_kilo named Akram Pacha (022)"], at=[36.3, -1.6]),
    _force("Oum El Bouaghi Air Base Su-30MKA", "afr_dza_oum_el_bouaghi", "Air", ["alg_su-30mka x12"]),
    _force("Tamanrasset Air Base Mi-24 Superhind", "afr_dza_tamanrasset", "Air", ["wp_mi-24vp x4"]),
    # Morocco
    _force("Ksar Sghir Naval Base harbour", "afr_mar_ksar_sghir", "Surface",
           ["fr_ffg_aquitaine_asw named Mohammed VI (701)",
            "ae_ffg_descubierta named Lieutenant Colonel Errhamani (501)"]),
    _force("Casablanca Naval Base harbour", "afr_mar_casablanca", "Surface",
           ["fr_ffg_lafayette_version_opv x2 named Mohammed V (611); Hassan II (612)"]),
    _force("Ben Guerir Air Base F-16C Block 52+", "afr_mar_ben_guerir", "Air", ["usaf_f-16cm-bl52d x12"]),
    _force("Meknes Air Base F-5E Tiger II", "afr_mar_meknes", "Air", ["usaf_f-5e x8"]),
    # South Africa
    _force("Naval Base Simon's Town harbour", "afr_zaf_simons_town", "Surface",
           ["san_valour x2 named SAS Amatola F145; SAS Spioenkop F147",
            "san_drakensberg named SAS Drakensberg A301"]),
    _force("Naval Base Simon's Town submarines", "afr_zaf_simons_town", "Surface",
           ["san_ss_heroine named SAS Manthatisi S101"]),
    _force("South African Cape patrol", "afr_zaf_simons_town", "Surface",
           ["san_valour named SAS Mendi F148"], at=[-35.3, 18.9]),
    _force("Naval Base Durban harbour", "afr_zaf_durban", "Surface",
           ["san_valour named SAS Isandlwana F146",
            "san_ipv_warrior x2 named SAS King Sekhukhune I P1571; SAS King Shaka Zulu P1572"]),
    _force("Air Force Base Makhado Gripen C", "afr_zaf_makhado", "Air", ["saaf_gripen_c x10"]),
    _force("Air Force Base Waterkloof C-130BZ", "afr_zaf_waterkloof", "Air", ["usaf_c-130 x2"]),
    # Nigeria
    _force("Western Naval Command (Lagos) harbour", "afr_nga_lagos", "Surface",
           ["phl_ff_hamilton x2 named NNS Thunder (F90); NNS Okpabana (F93)"]),
    _force("Makurdi Air Base JF-17 Thunder", "afr_nga_makurdi", "Air", ["paf_jf-17_blk_ii x3"]),
    # Kenya
    _force("Mtongwe Naval Base (Mombasa) harbour", "afr_ken_mombasa", "Surface",
           ["rn_opv_river_batch2 named KNS Jasiri (P3124)"]),
    _force("Laikipia Air Base F-5E Tiger II", "afr_ken_laikipia", "Air", ["usaf_f-5e x8"]),
    # The coalition's footprint
    _force("Camp Simba (Manda Bay) MQ-9A", "afr_us_manda_bay", "Air", ["usaf_mq-9a x2"]),
    _force("RAF Ascension Island A400M Atlas", "afr_uk_ascension", "Air", ["uk_a400m_airdroop-para"]),
    _force("RAF Ascension Island Voyager", "afr_uk_ascension", "Air", ["uk_a330_mrtt"]),
    _force("Las Palmas Naval Base harbour", "afr_esp_las_palmas", "Surface",
           ["ae_opv_meteoro x2 named P42 Rayo; P44 Tornado"]),
    _force("Gando Air Base Eurofighter", "afr_esp_gando", "Air", ["spa_ef2000 x8"]),
    _force("Le Port (Reunion) frigates", "south_reunion", "Surface",
           ["fr_ffg_lafayette_version_opv x2 named Floreal (F730); Nivose (F732)"]),
    _force("Agalega Airfield P-8I Neptune", "afr_ind_agalega", "Air", ["usn_p8"]),
    _force("Camp TURKSOM (Mogadishu) A400M", "afr_tur_mogadishu", "Air", ["tur_a400m_airdroop-para"]),
    _force("Berenice Naval Base harbour", "afr_egy_berenice", "Surface",
           ["fr_lhd_mistral named Anwar El Sadat (L1020)", "fr_ffg_aquitaine_asw named Tahya Misr (FFG-1001)"]),
    _force("Berenice Air Base Rafale EM", "afr_egy_berenice_air", "Air", ["exp_rafale_c_l x6"]),
    # Russia
    _force("Maaten al-Sarra Mi-24", "afr_rus_maaten_al_sarra", "Air", ["wp_mi-24vp x2"]),
    _force("Maaten al-Sarra Il-76MD", "afr_rus_maaten_al_sarra", "Air", ["wp_il-76md"]),
    _force("Ouagadougou Mi-8", "afr_rus_ouagadougou", "Air", ["wp_mi-8tv x2"]),
    _force("Russian Red Sea detachment", "afr_rus_port_sudan", "Surface", ["rfn_cvt_20380_3-6"]),
]

# Patrols for the two groups at sea: 35 nm rings on water (build_dynamic_campaign.water_ring
# round each "at", rounded). The submarine holds hers.
PATROLS = [
    {"force": "Algerian Kilo, Alboran Sea", "hold": True,
     "points": [[36.883, -1.6], [36.298, -0.877], [35.717, -1.6], [36.298, -2.323]]},
    {"force": "South African Cape patrol",
     "points": [[-34.717, 18.9], [-35.298, 19.614], [-35.883, 18.9], [-35.298, 18.186]]},
]

LABELS = [("Cape of Good Hope", -36.0, 18.5), ("Gulf of Aden", 12.5, 48.0), ("Canary Islands", 29.5, -17.5),
          ("Ascension Island", -7.2, -14.4), ("South Georgia", -55.3, -36.5), ("Kerguelen", -50.3, 69.5),
          ("Weddell Sea", -72.0, -45.0), ("Ross Sea", -75.5, 178.0)]

# Civil sea lanes round Africa. Every leg is water on the land mask at 1 nm
# steps (tools/tests/test_africa_antarctica.py checks it).
LANES = [
    ("West Africa: Strait of Gibraltar to Dakar", 2,
     [(35.9, -6.3), (33.5, -9.5), (28.6, -13.2), (24.0, -17.0), (20.5, -18.2), (15.0, -18.2)]),
    ("Gulf of Guinea: Dakar to Lagos", 2,
     [(15.0, -18.2), (9.0, -15.5), (4.0, -9.0), (4.0, -3.0), (5.6, 2.5), (6.2, 3.4)]),
    ("Gulf of Guinea to the Cape", 2,
     [(5.6, 2.5), (0.0, 5.0), (-8.0, 11.5), (-17.0, 10.5), (-28.0, 14.0), (-34.5, 17.5), (-36.0, 20.0)]),
    ("East Africa: Mozambique Channel to Mombasa and the Gulf of Aden", 2,
     [(-9.0, 42.0), (-4.2, 40.0), (1.5, 46.5), (7.0, 51.0), (12.2, 52.0), (12.5, 50.5)]),
]


def apply(world):
    """GCO with Africa's and Antarctica's nations, bases, forces, patrols, place names and lanes added.

    Raises ValueError when an id or name is already taken, when a supply
    source or home base is missing or on the other side, or when a unit has
    no price: the world must change here, not silently."""
    new = copy.deepcopy(world)
    sides = {s["id"]: s for s in new["sides"]}
    for nation, side in NATION_SIDE.items():
        if any(nation in s["nations"] for s in sides.values()):
            raise ValueError("nation already in GCO: " + nation)
        sides[side]["nations"].append(nation)
        units = NATION_UNITS[nation]
        for section in ("garrisons", "airDefence", "troops"):
            new["ground"][section][nation] = list(units[section])
        new["convoys"]["merchants"][nation] = list(MERCHANTS[side])
        new["convoys"]["escorts"][nation] = units["escorts"]
        new["convoys"]["airlifts"][nation] = units["airlifts"]
    side_of = {n: s["id"] for s in new["sides"] for n in s["nations"]}
    # The world's purchase list was drawn up before these nations joined it: MNO's own
    # aircraft under their flags are added here, at the price of the aircraft they are.
    from own_aircraft import OWN
    rows = {r["unit"]: r for r in new["catalogue"]}
    for uid, a in OWN.items():
        if a["nation"] in NATION_SIDE:
            new["values"][uid] = new["values"][a["base"]]
            new["catalogue"].append(dict(rows[a["base"]], unit=uid, side=NATION_SIDE[a["nation"]], nation=a["nation"]))
    # The nations' own hulls from mods that joined after the purchase list: each at the
    # price of the type that stood in for it before.
    for uid, (like, nation) in OWN_UNITS.items():
        new["values"][uid] = new["values"][like]
        new["catalogue"].append(dict(rows[like], unit=uid, side=NATION_SIDE[nation], nation=nation))
    bases = {b["id"]: b for b in new["bases"]}
    for b in BASES:
        if b["id"] in bases:
            raise ValueError("base already in GCO: " + b["id"])
        if side_of.get(b["nation"]) != b["side"]:
            raise ValueError(f"base {b['id']}: {b['nation']} is not a {b['side']} nation")
        bases[b["id"]] = copy.deepcopy(b)
        new["bases"].append(bases[b["id"]])
    for b in BASES:
        if "supplyFrom" in b:
            source = bases.get(b["supplyFrom"])
            if source is None or source["side"] != b["side"] or not source.get("depot"):
                raise ValueError(f"base {b['id']}: {b['supplyFrom']} is no depot of its side")
    names = {f["name"] for f in new["forces"]}
    for spec in FORCES:
        if spec["name"] in names or spec["base"] not in bases:
            raise ValueError("invalid force: " + spec["name"])
        if spec["base"] in ANTARCTIC_AIRFIELDS:
            raise ValueError("no force is stationed in Antarctica: " + spec["name"])
        for unit in spec["units"]:
            if unit.split(" ")[0] not in new["values"]:
                raise ValueError(f"{spec['name']}: {unit.split(' ')[0]} has no price in GCO")
        names.add(spec["name"])
        force = {"name": spec["name"], "side": bases[spec["base"]]["side"], "base": spec["base"],
                 "type": spec["type"]}
        if "at" in spec:
            force["at"] = list(spec["at"])
        force["units"] = list(spec["units"])
        if "cargo" in spec:
            force["cargo"] = spec["cargo"]
        new["forces"].append(force)
    patrolled = {p["force"] for p in new["patrols"]}
    for p in PATROLS:
        if p["force"] not in names or p["force"] in patrolled:
            raise ValueError("invalid patrol: " + p["force"])
        patrolled.add(p["force"])
        new["patrols"].append(copy.deepcopy(p))
    labelled = {l["text"] for l in new["labels"]}
    new["labels"] += [{"text": t, "lat": la, "lon": lo} for t, la, lo in LABELS if t not in labelled]
    lanes = {l["name"] for l in new["traffic"]["lanes"]}
    for name, weight, points in LANES:
        if name in lanes:
            raise ValueError("lane already in GCO: " + name)
        new["traffic"]["lanes"].append({"name": name, "weight": weight, "points": [list(p) for p in points]})
    return new
