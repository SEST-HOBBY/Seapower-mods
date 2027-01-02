"""GCO's world, brought up to the collection of January 2027.

tools/audit_unit_use.py counted it on MNO 1.2.26: 124 of the 222 mods with a
unit in service in 2028 had nothing in GCO's world when a campaign starts.
Their ships and aircraft could be bought and were never met. The layers that
place forces (the register, fleet_detail.py, arctic_theatre.py,
africa_antarctica.py) were written before those mods came in.

- SWAPS: a borrowed hull or airframe gives way to the real one.
- ADD_TO: units appended to a force the world already has.
- MERCHANTS to AIRWAYS: fishing boats, reefers, airliners and whales.
- NEW_FORCES: new forces at bases the world already has. Most are at bases
  that stood empty.

Nothing else changes. No base, strait, city, region or price is touched, so
the sector and land bakes stay valid, and every warship and aircraft is one its
side can already buy, so no unit is named that the campaign did not name before.
The civil traffic is the exception, and is kept short for that reason.

Realism. A unit sits at its 2028 home port or air base, or at the nearest base
GCO has; where the two differ the line says so. Facts looked up on 2 Jan 2027:
HMS Glasgow's initial operating capability is still set for October 2028, the
month GCO starts (she flooded in the yard on 26 December 2026, and no delay has
been announced: look again before each release), while
the Ministry of Defence now gives the Type 31s only "by the end of this
decade", so HMS Venturer is not placed; Zeeleeuw leaves service in 2026 and
Dolfijn and Bruinvis serve into the 2030s; Zumwalt's home port is San Diego;
Choe Hyon is West Sea Fleet and Kang Kon East Sea Fleet; the KF-21's first
squadron is at Yecheon and operational from the second half of 2027; Poland's
first F-35A squadron is at Lask. Left out on the same check: Iran's Su-35s (not
delivered), and the U-2 (the Air Force wants it gone in 2027). Designs that
were never built, and mods' what-if ships, are not placed.

Balance: Blue starts stronger, so Red gains at least as much here as Blue, on
the campaign's own values (tools/tests/test_new_arrivals.py).
"""
import copy

# force -> {unit spec as it stands: what replaces it}
SWAPS = {
    # Hangzhou after her refit, and her sister Fuzhou.
    "Ningbo Naval Base harbour": {
        "plan_ddg_type956e_early named Hangzhou DDG-136":
            "plan_956e_2019 x2 named Hangzhou (136); Fuzhou (137)"},
    "Gioia del Colle Air Base Eurofighter Typhoon FGR.4 Late": {
        "eu_ef2000_fgr4_late x12": "ita_ef2000_fgr4_late x12"},
    "RNZAF Base Ohakea P-8A Poseidon": {"usn_p8 x4": "rnzaf_p8 x4"},
}

ADD_TO = {
    # --- Blue ---------------------------------------------------------------
    "LHD-8 Makin Island amphibious ready group": [
        "usn_lpd_san_antonio named USS Somerset", "usn_lsd_whidbey_island named USS Comstock LSD-45"],
    "Naval Base San Diego harbour": [
        "usn_ddg-1000_cps named DDG-1000 Zumwalt", "usn_asv_saronic_corsair x4"],
    "Submarine Squadrons 4 and 12": ["usn_ssn_virginia_block5 named SSN 802 Oklahoma"],
    "HMNB Portsmouth harbour": ["rn_ffg_type26_asw named (F88) HMS Glasgow"],
    "Brest Naval Base harbour": ["fr_fdi_amiral_ronarc'h x2 named Amiral Ronarc'h D660; Amiral Louzeau D661"],
    "Ferrol Naval Base harbour": ["ae_ffg_bonifaz named F111 Bonifaz"],
    "Den Helder Naval Base harbour": [
        "rnn_lpd_johan named Johan de Witt L-801", "rnn_ao_den_helder named Den Helder A834"],
    "Frederikshavn Naval Base harbour": [
        "hdms_absalon x2 named F341 Absalon; F342 Esbern Snare"],
    "JMSDF Kure District harbour": ["jmsdf_lst_osumi x2 named Ōsumi LST-4001; Shimokita LST-4002"],
    "Jinhae Naval Base harbour": [
        "ko_ddh-971 x2 named Gwanggaeto the Great DDH-971; Eulji Mundeok DDH-972", "ko_pkg-711 x4"],
    "Sattahip Naval Base harbour": [
        "tha_fs_khamronsin x2 named HTMS Kamronsin 531; HTMS Thayanchon 532"],
    # --- Red ----------------------------------------------------------------
    # East Sea Fleet: the four 052Cs of Zhoushan and the modernised 956EMs.
    "Ningbo Naval Base harbour": [
        "plan_type_052c x4 named Changchun (150); Zhengzhou (151); Jinan (152); Xi'an (153)",
        "plan_956em_2026 x2 named Taizhou (138); Ningbo (139)"],
    # South Sea Fleet's older destroyers.
    "Zhanjiang (Southern Theater Navy) harbour": [
        "plan_type_052b_2019 x2 named Guangzhou (168); Wuhan (169)",
        "plan_type_051b_2017 named Shenzhen (167)"],
    "Yulin Naval Base harbour": ["plan_type_052c x2 named Lanzhou (170); Haikou (171)"],
    # North Sea Fleet; the pair's own port is Lushun, next to Dalian.
    "Dalian Shipyard harbour": ["plan_type_051c x2 named Shenyang (115); Shijiazhuang (116)"],
    "Nampo (West Sea Fleet) harbour": ["kpn_ddg_choe_hyon named (51) Choe Hyon"],
    "Bandar Abbas Naval Base harbour": [
        "irgcn_ptg_zolfaghar x4", "irgcn_ptt_peykaap x4"],
    "Bushehr Naval Base harbour": ["irgcn_ptg_bavar_late x4", "irgcn_ptg_zolfaghar x2"],
    "Baltiysk (Baltic Fleet) submarines": [
        "wp_ss_lada x2 named B-586 Kronshtadt; B-587 Velikiye Luki"],
}

NEW_FORCES = [
    # --- Blue at sea and in harbour -----------------------------------------
    dict(name="HMS Prince of Wales carrier strike group", base="home_uk_portsmouth",
         type="Surface", at=[48.6, -9.5], cargo="full",
         units=["rn_cv_queen_elizabeth named (R09) HMS Prince of Wales",
                "rn_ddg_type45_26 named (D34) HMS Diamond",
                "rn_ff_type23 named (F83) HMS St Albans",
                "rn_aor_tide named A136 RFA Tidespring"]),
    dict(name="ITS Cavour carrier group", base="home_ita_taranto", type="Surface",
         at=[38.2, 18.6],
         units=["ita_cvh_cavour", "ita_ddg_orizzonte_18 named (D 554) Caio Duilio",
                "ita_ffg_fremm_asw named (F 594) Alpino"]),
    dict(name="ITS Trieste amphibious ship", base="home_ita_taranto", type="Surface",
         units=["ita_lhd_trieste named (L 9890) Trieste"]),
    dict(name="Den Helder Submarine Service", base="home_nld_den_helder", type="Surface",
         units=["nl_ss_walrus_iup x2 named S808 Dolfijn; S810 Bruinvis"]),
    dict(name="HMAS Choules", base="south_garden_island", type="Surface",
         units=["ran_lsd_choules named L100 HMAS Choules"]),
    dict(name="Visakhapatnam (Eastern Naval Command) frigates", base="home_ind_vizag",
         type="Surface",
         units=["ins_ffg_shivalik x3 named (F47) Shivalik; (F48) Satpura; (F49) Sahyadri"]),
    dict(name="Valparaiso frigate", base="access_valparaiso", type="Surface",
         units=["ch_ffg_type22b2_barak named (FF-19) Almirante Williams"]),
    # The Gulf navies have no base of their own in GCO. Qatar's ships sail with
    # Combined Task Force 152, run from Bahrain (Qatar took command in Sep 2025);
    # the Emirates' patrol their own coast and only call at Bahrain. Both are
    # force_nations.VISITORS, so they keep their own flag.
    dict(name="Combined Task Force 152", base="me_bahrain_nsa_bahrain", type="Surface",
         at=[26.4, 51.9],
         units=["qen_ffl_al_zubarah x2 named Al Zubarah F101; Damsah F102"],
         patrol=[[26.4, 51.9], [27.2, 51.5], [26.9, 52.6]]),
    dict(name="UAE Navy Gulf patrol", base="me_bahrain_nsa_bahrain", type="Surface",
         at=[25.0, 53.9],
         units=["uaen_ffl_bani_yas named Bani Yas P110",
                "uaen_fsg_baynunah x2 named Baynunah P171; Al Hesen P172",
                "uaen_fsg_falaj3 named Altaf P163"],
         patrol=[[25.0, 53.9], [25.5, 54.6], [25.2, 53.2]]),
    # --- Blue in the air ----------------------------------------------------
    dict(name="NAS North Island MQ-25A Stingray", base="usp_coronado_nas_north_island",
         type="Air", units=["usn_mq-25a x4"]),   # their own field is Point Mugu
    dict(name="Andersen Air Force Base B-21 Raider detachment", base="wpac_guam_andersen_afb",
         type="Air", units=["usaf_b-21_raider x2"]),
    dict(name="Marine Rotational Force Darwin MV-22B", base="ops_aus_darwin", type="Air",
         units=["mv22b_osprey x6"]),
    dict(name="RAF Marham F-35B Lightning", base="ops_uk_marham", type="Air",
         units=["raf_f-35b x6"]),
    dict(name="Landivisiau Rafale M", base="ops_fra_landivisiau", type="Air",
         units=["fr_rafale_m_l x8"]),
    dict(name="Amendola F-35A", base="ops_ita_amendola", type="Air", units=["ita_f-35a x4"]),
    dict(name="Evenes Air Station F-35A", base="hn_evenes_air_station", type="Air",
         units=["nor_f-35a x4"]),       # the quick reaction alert; the wing is at Orland
    dict(name="Karup Air Base F-35A", base="home_dnk_karup", type="Air",
         units=["dnk_f-35a x4"]),       # Skrydstrup
    dict(name="Eindhoven Air Base F-35A", base="home_nld_eindhoven", type="Air",
         units=["nld_f-35a x4"]),       # Volkel
    dict(name="Lask Air Base F-35A Husarz", base="home_pol_lask", type="Air",
         units=["pol_f-35a x4"]),
    dict(name="Torrejon Air Base EF-18M", base="home_esp_torrejon", type="Air",
         units=["spa_f-18m x6"]),
    dict(name="F 17 Ronneby JAS 39E Gripen", base="home_swe_ronneby", type="Air",
         units=["mr_gripen_jas39e x4"]),
    dict(name="Ramat David Air Base F-16I Sufa", base="home_isr_ramat_david", type="Air",
         units=["idaf_f-16i_sufa x6"]),  # Hatzerim and Ramon
    dict(name="Misawa Air Base F-35A (JASDF)", base="ops_usa_misawa", type="Air",
         units=["jasdf_f-35a x6"]),
    dict(name="Naha F-15JSI (JASDF)", base="jpn_okinawa_naha", type="Air",
         units=["jasdf_f-15jsi x4"]),
    dict(name="Iwakuni Air Base F-2A (JASDF)", base="ops_jpn_iwakuni", type="Air",
         units=["jp_f-2a_late x6"]),    # Tsuiki
    dict(name="Atsugi EC-2 stand-off jammer (JASDF)", base="jpn_atsugi_naf", type="Air",
         units=["jasdf_ec-2"]),         # Iruma
    dict(name="Pohang KF-21 Boramae (ROKAF)", base="home_kor_pohang", type="Air",
         units=["rok_kf21 x6"]),        # Yecheon
    dict(name="Pohang F-15K Slam Eagle (ROKAF)", base="home_kor_pohang", type="Air",
         units=["rok_f15k x6"]),        # Daegu
    dict(name="Pohang P-3C Orion (ROK Navy)", base="home_kor_pohang", type="Air",
         units=["rok_p-3c x2"]),
    dict(name="INS Utkrosh Su-30MKI detachment", base="ops_ind_utkrosh", type="Air",
         units=["ind_su-30mki x4"]),    # the squadron is at Thanjavur
    # --- Red at sea and in harbour ------------------------------------------
    dict(name="Kang Kon (East Sea Fleet)", base="home_prk_sinpo", type="Surface",
         units=["kpn_ddg_choe_hyon named (52) Kang Kon"]),
    # --- Red in the air -----------------------------------------------------
    dict(name="Lingshui Airbase J-15D", base="chn_hainan_lingshui_airbase", type="Air",
         units=["plan_j-15d x4"]),
    dict(name="Lingshui Airbase Y-9JZ", base="chn_hainan_lingshui_airbase", type="Air",
         units=["plaaf_y-9jz x2"]),
    dict(name="Zhangzhou Air Base Y-9LG", base="ops_chn_zhangzhou", type="Air",
         units=["plaaf_y-9lg x2"]),
    dict(name="Ledong WZ-10", base="ops_chn_ledong", type="Air", units=["plaaf_wz-10 x3"]),
    dict(name="Anshan WZ-7", base="ops_chn_anshan", type="Air", units=["plaaf_wz-7_r7 x3"]),
    dict(name="Wuhu Air Base J-16", base="home_chn_wuhu", type="Air", units=["plaaf_j-16 x12"]),
    dict(name="Cangxian Air Base J-20A", base="ops_chn_cangxian", type="Air",
         units=["plaaf_j-20a x12"]),
    dict(name="Anshan Air Base J-20A", base="ops_chn_anshan", type="Air",
         units=["plaaf_j-20a x12"]),    # the 1st Air Brigade
    dict(name="Longtian Air Base J-20A", base="home_chn_longtian", type="Air",
         units=["plaaf_j-20a x12"]),    # Wuyishan
    dict(name="Suixi Air Base J-16", base="ops_chn_suixi", type="Air", units=["plaaf_j-16 x12"]),
    dict(name="Dingxin J-16 test and training group", base="ops_chn_dingxin", type="Air",
         units=["plaaf_j-16 x8"]),
    dict(name="Knevichi Airfield Su-35S", base="ops_rus_knevichi", type="Air",
         units=["wp_su-35s x12"]),      # Tsentralnaya Uglovaya, next door
    dict(name="Kamenny Ruchey Su-57", base="ops_rus_mongokhto", type="Air",
         units=["wp_su-57 x8"]),        # Dzyomgi, Komsomolsk
    dict(name="Chkalovsk MiG-31K", base="home_rus_chkalovsk", type="Air",
         units=["wp_mig-31k x4"]),
    dict(name="Pskov Mi-28N", base="reg_rus_pskov", type="Air",
         units=["sov_mi28n x6"]),       # Ostrov
    dict(name="Shaykovka A-50U", base="ops_rus_shaykovka", type="Air",
         units=["wp_a-50u"]),           # Ivanovo
    dict(name="Oum El Bouaghi Air Base Su-35", base="afr_dza_oum_el_bouaghi", type="Air",
         units=["alg_su-35 x6"]),
    dict(name="Da Nang Su-30MK2", base="ops_vnm_da_nang", type="Air", units=["vn_su-30mk2 x8"]),
    dict(name="Hasanuddin Su-30MK2", base="ops_idn_hasanuddin", type="Air",
         units=["idn_su-30mk2 x8"]),
]

# At a base the land war adds (land-warfare/theatres.json), so placed after it.
AFTER_LAND = [
    dict(name="Su'ao Naval Base harbour", base="home_twn_suao", type="Surface",
         units=["roc_ddg_keelung_class x2 named DDG-1801 Kee Lung; DDG-1802 Su Ao",
                "roc_ptg_kuanghua6_preview x4 named FACG-61; FACG-62; FACG-63; FACG-64"]),
]

# Civil traffic. DCM picks a fishing boat by the nation of the coast, so the
# South-East Asian boats fish off their own countries. Whales and dolphins are
# drawn anywhere at sea, so only species met in most oceans are here (no
# narwhals off Java). One unit missing from the game stops the whole campaign:
# these are a few of each pack, not all of them.
MERCHANTS = ["cct_bulker_183", "cct_reefer_145", "cct_reefer_167", "cct_reefer_185",
             "civ_cmx_bahia", "civ_cmx_nord", "civ_cmx_notredame"]
FISHING = {
    "China": ["civ_cn_jigger_64"], "Japan": ["civ_jp_jigger_64"],
    "South_Korea": ["civ_kr_jigger_64", "civ_fv_sterntrawler_b"],
    "Indonesia": ["civ_id_fishing_1", "civ_id_fishing_3", "civ_id_fallnet_61"],
    "Philippines": ["civ_ph_fishing_1", "civ_ph_fishing_3"],
    "Thailand": ["civ_th_fishing_1", "civ_th_fishing_3", "civ_th_fallnet_61"],
    "Vietnam": ["civ_vn_fishing_1", "civ_vn_fishing_3", "civ_vn_fallnet_61"],
}
MARINE_LIFE = ["bio_sperm_whale", "bio_orca", "bio_common_minke_whale", "bio_sei_whale",
               "bio_bottlenose_dolphin_pod", "bio_common_dolphin_pod"]
AIRWAY_AIRLINERS = {
    "Gulf to Singapore": ["civ_a380_800_emirates", "civ_b777_300er_singapore", "civ_b777_300er_qatar"],
    "Mediterranean corridor": ["civ_a330_200_turkish", "civ_a320_lufthansa"],
    "Tokyo to Guam": ["civ_b777_300er_ana", "civ_b737_800_united"],
    "Honolulu to San Diego": ["civ_a330_200_hawaiian", "civ_b737_800_southwest"],
}
# name, weight, points, airliners; longitudes run on past 180 in the Pacific.
AIRWAYS = [
    ("London to New York", 3, [[51.47, -0.45], [52.7, -8.9], [50.0, -50.0], [40.64, -73.78]],
     ["civ_b777_300er_american", "civ_a380_800_british_airways"]),
    ("Singapore to Sydney", 2, [[1.36, 103.99], [-12.4, 130.9], [-33.95, 151.18]],
     ["civ_a380_800_qantas", "civ_b777_300er_singapore"]),
    ("Tokyo to Taipei and Hong Kong", 2.5, [[35.77, 140.39], [31.5, 131.0], [25.08, 121.23], [22.31, 113.92]],
     ["civ_b777_300er_cathay", "civ_b777_300er_jal", "civ_a330_200_eva_air"]),
    ("Gulf to Johannesburg", 1, [[25.25, 55.36], [12.0, 51.5], [-4.0, 40.5], [-26.13, 28.24]],
     ["civ_b777_300er_emirates", "civ_a340_600_south_african"]),
]


def civil(world, resolves=None):
    traffic = world["traffic"]
    named = [*MERCHANTS, *MARINE_LIFE, *sum(FISHING.values(), []), *sum(AIRWAY_AIRLINERS.values(), []),
             *(a for w in AIRWAYS for a in w[3])]
    for uid in named:
        if resolves is not None and not resolves(uid):
            raise ValueError(f"new arrivals: no enabled mod defines {uid}")
    traffic["merchants"] = sorted({*traffic["merchants"], *MERCHANTS})
    traffic["marineLife"] += MARINE_LIFE
    for nation, boats in FISHING.items():
        traffic["fishing"][nation] = traffic["fishing"].get(nation, []) + boats
    traffic["fishing"]["default"] = traffic["fishing"].pop("default")      # last, as it was
    ways = {w["name"]: w for w in traffic["airways"]}
    for name, airliners in AIRWAY_AIRLINERS.items():
        ways[name]["airliners"] += [a + "/Squadron1" for a in airliners]
    for name, weight, points, airliners in AIRWAYS:
        if name in ways:
            raise ValueError(f"new arrivals: airway {name!r} exists already")
        traffic["airways"].append({"name": name, "weight": weight, "suspended": False,
                                   "points": copy.deepcopy(points),
                                   "airliners": [a + "/Squadron1" for a in airliners]})
    traffic["airliners"] = sorted({a for w in traffic["airways"] for a in w["airliners"]})
    return world


def unit(spec):
    return spec.split()[0]


def apply_after_land(world, resolves=None):
    return place(world, AFTER_LAND, resolves)


def apply(world, resolves=None):
    return civil(place(world, NEW_FORCES, resolves, SWAPS, ADD_TO), resolves)


def take_out(world):
    """The world without this layer, for the tests that compare it with an earlier one."""
    import sea_traffic      # the layer on top of this one
    world = sea_traffic.take_out(world)
    new = {f["name"] for f in NEW_FORCES + AFTER_LAND}
    world["forces"] = [f for f in world["forces"] if f["name"] not in new]
    world["patrols"] = [p for p in world["patrols"] if p["force"] not in new]
    forces = {f["name"]: f for f in world["forces"]}
    for name, specs in ADD_TO.items():
        if forces[name]["units"][-len(specs):] != specs:
            raise ValueError(f"new arrivals: {name} does not end with what was added")
        del forces[name]["units"][-len(specs):]
    for name, swaps in SWAPS.items():
        back = {new: old for old, new in swaps.items()}
        forces[name]["units"] = [back.get(u, u) for u in forces[name]["units"]]
    traffic = world["traffic"]
    traffic["merchants"] = [u for u in traffic["merchants"] if u not in MERCHANTS]
    del traffic["marineLife"][-len(MARINE_LIFE):]
    for nation, boats in FISHING.items():
        del traffic["fishing"][nation][-len(boats):]
        if not traffic["fishing"][nation]:
            del traffic["fishing"][nation]
    traffic["airways"] = [w for w in traffic["airways"] if w["name"] not in {a[0] for a in AIRWAYS}]
    for w in traffic["airways"]:
        added = AIRWAY_AIRLINERS.get(w["name"])
        if added:
            del w["airliners"][-len(added):]
    traffic["airliners"] = sorted({a for w in traffic["airways"] for a in w["airliners"]})
    return world


def place(world, new_forces, resolves=None, swapped={}, added={}):
    """A copy of world with the entries given; raises on anything that does not fit."""
    world = copy.deepcopy(world)
    bases = {b["id"]: b for b in world["bases"]}
    forces = {f["name"]: f for f in world["forces"]}
    catalogue = {(r["unit"], r["side"]) for r in world["catalogue"]}

    def check(side, specs, where):
        for uid in map(unit, specs):
            if resolves is not None and not resolves(uid):
                raise ValueError(f"new arrivals: {where}: no enabled mod defines {uid}")
            if (uid, side) not in catalogue or uid not in world["values"]:
                raise ValueError(f"new arrivals: {where}: {side} cannot buy {uid}")

    for name in [*swapped, *added]:
        if name not in forces:
            raise ValueError(f"new arrivals: no force named {name!r}")
    for name, swaps in swapped.items():
        f = forces[name]
        check(f["side"], swaps.values(), name)
        for old, new in swaps.items():
            if f["units"].count(old) != 1:
                raise ValueError(f"new arrivals: {name}: {old!r} is not there once")
            f["units"][f["units"].index(old)] = new
    for name, specs in added.items():
        check(forces[name]["side"], specs, name)
        forces[name]["units"] += specs
    for spec in new_forces:
        name, b = spec["name"], bases.get(spec["base"])
        if name in forces or b is None:
            raise ValueError(f"new arrivals: {name!r} exists already, or its base does not")
        if (b["kind"] == "AirBase") != (spec["type"] == "Air"):
            raise ValueError(f"new arrivals: {name!r} does not suit {b['id']}")
        check(b["side"], spec["units"], name)
        f = {"name": name, "side": b["side"], "base": b["id"], "type": spec["type"]}
        f.update({k: copy.deepcopy(spec[k]) for k in ("at", "units", "cargo") if k in spec})
        world["forces"].append(f)
        forces[name] = f
        if "patrol" in spec:
            world["patrols"].append({"force": name, "points": copy.deepcopy(spec["patrol"])})
    return world
