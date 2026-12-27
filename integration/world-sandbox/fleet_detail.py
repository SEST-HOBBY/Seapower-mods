"""GCO's 2028 order-of-battle detail: the new mod units in the existing fleets.

The original world (build_dynamic_campaign.py) places what the world
register names, and the regional and operations layers add places. This
layer adds what the register predates: hulls and squadrons that are in
service in October 2028 and that the collection now carries, mostly from
mods taken in since the register was written (JMSDF Modern Navy v.53, the
RAN and Red Storm Arsenal hulls, Modern PLAN Systems, Russian Submarines,
U.S. Navy 2027, RAN Ghost Shark XL-AUV, MQ-28 Ghost Bat).

What it does, and nothing else:

- ADD_TO: units appended to a force the world already has, by its name;
- NEW_FORCES: new forces at bases the world already has (an empty
  operations airfield is a base like any other), each "at" sea or in
  harbour, with an optional patrol.

It never removes or renames a force, a unit, a base or a patrol, never
changes a price, and adds nothing to the catalogue: every unit here is
already one a side can buy, so its price and tier are the catalogue's.

Realism: each entry is the 2028 home port or air base of the type, or the
nearest base GCO has (the world has no Fleet Base East, Sasebo or
Nyutabaru), and names are given only where the hull is known. A stand-in is
labelled where the collection lacks the type (the PLA Navy's Type 002
Shandong is drawn by the Type 001 hull she copies). Units a mod labels
fictional (Red Storm Arsenal's Tripoli class, Type 001 class and Udaloy III)
are left out: GCO's 2028 is hypothetical, its ships are not. One
exception, by the owner's choice of 16 Dec 2026 (Ghost Bat required for
1.0, with RAAF and US Navy squadrons): the mod's MQ-28N "Sea Bat (VUQ-10)"
is its own notional US Navy variant, placed as an evaluation squadron.

Balance: Blue starts stronger (more nations; 84,089 credits of forces to
Red's 53,945 before this layer). Red gains more here than Blue does, so the
gap narrows; tools/tests/test_fleet_detail.py holds that.

The Northern Flank box (50-81N, 35W-60E): that regional campaign is cut
from GCO's generated campaign every time GCO is built, so whatever this
layer puts inside the box is in both campaigns. Only the entries marked
for it go there: FLANK_TARGETS among ADD_TO, and NEW_FORCES entries with
flank=True (the US squadrons in England and the Russian answer, added for
1.0 on the owner's request of 17 Dec 2026, "1.1 addons in 1.0 please").
Every other entry is kept out, and apply() refuses one that strays in.

Licences: every unit comes from a mod in the load order. Echidna and Ghost
Shark's author is not in the permissions tracker yet (nothing of theirs is
redistributed, only placed); see the thread report of 16 Dec 2026.
"""
import copy

# Northern Flank's box: (south, north, west, east).
NORTHERN_FLANK_BOX = (50.0, 81.0, -35.0, 60.0)

# force name -> unit specs appended to it ("uid", "uid xN", "uid xN named A; B").
ADD_TO = {
    # JMSDF: the Taigei class (SS-513 to SS-517 by 2028) and the last Soryus
    # with lithium batteries, Oryu and Toryu.
    "2nd Submarine Flotilla": [
        "jmsdf_ss_taigei x3 named Taigei SS-513; Hakugei SS-514; Jingei SS-515"],
    "1st Submarine Flotilla": [
        "jmsdf_ss_taigei x2 named Raigei SS-516; Chōgei SS-517",
        "jmsdf_ss_oryu x2 named Ōryū SS-511; Tōryū SS-512"],
    # The first ASEV, due in commission in 2028, and the Kongos' sister ships.
    "JMSDF Kure District harbour": [
        "jmsdf_cg_asev", "jmsdf_ddg_kongo_bmd named Kirishima DDG-174"],
    # US: Virginia Block IV boats at Groton and Pearl Harbor.
    "Submarine Squadrons 4 and 12": ["usn_ssn_virginia_block4 x2"],
    "Submarine Squadrons 1 and 7": ["usn_ssn_virginia_block4"],
    # PLA Navy: more 093B and the first 039C boats in the Eastern Theatre,
    # and the first Type 095 on trials out of Qingdao.
    "Yulin Naval Base submarines": ["plan_ssn_type_093b x2"],
    "Ningbo Naval Base submarines": ["plan_ss_type_039c x2"],
    "Qingdao (Northern Theater Navy) submarines": ["plan_ssn_type_095"],
    "Qingdao (Northern Theater Navy) harbour": ["plan_type_052d_p4 x2"],
    # Qinzhou (555) sails with the Shandong group; Luohe (545) is the North
    # Sea Fleet's, so the South Sea's second 054B here is not named.
    "Zhanjiang (Southern Theater Navy) harbour": ["plan_type_054b_p1"],
    "Zhanjiang (Southern Theater Navy) submarines": ["plan_ss_type_039c x2"],
    # Russian Pacific Fleet: the Yasen-Ms and Borei-As that joined it 2021-23.
    "Vilyuchinsk (Pacific Fleet submarines)": [
        "wp_ssgn_yasen_m x2 named K-573 Novosibirsk; K-571 Krasnoyarsk",
        "wp_ssbn_borei_a x2 named K-552 Knyaz Oleg; K-553 Generalissimus Suvorov"],
        # Black Sea Fleet: the Project 22160 patrol ships.
    "Novorossiysk (Black Sea Fleet) harbour": [
        "wp_pk_bykov x2 named Vasily Bykov 368; Dmitry Rogachev 375"],
    "Russian Eastern Mediterranean detachment": [
        "wp_skr_admiral_grigorovich_rsa named Admiral Essen"],
    # Allies: India's first Project 17A frigates, Korea's newer frigates,
    # the Philippine Navy's Pohang-class transfers.
    "Mumbai (Western Naval Command) harbour": ["ins_ffg_nilgiri x2 named (F33) Nilgiri; (F35) Udaygiri"],
    "Jinhae Naval Base harbour": ["ko_ffg-811 x2"],
    "Subic Bay Naval Base harbour": [
        "pn_ffg-150 named FF-150 BRP Jose Rizal", "ko_pcc-756_pn named PS-39 BRP Conrado Yap"],
    # Inside the Northern Flank box (FLANK_TARGETS): the Northern Fleet's third
    # Project 22350 frigate beside Admiral Gorshkov and Admiral Kasatonov.
    "Severomorsk (Northern Fleet) harbour": ["rfn_ffg_22350_1-4"],
}

# ADD_TO targets inside the Northern Flank box, on purpose (see the docstring).
FLANK_TARGETS = {"Severomorsk (Northern Fleet) harbour"}

# Each new force: name, base, type, units, optional at [lat, lon] and patrol
# points. Air forces sit at air bases; surface forces at naval bases or ports.
NEW_FORCES = [
    # --- Blue: United States -------------------------------------------------
    dict(name="CVN-78 Gerald R. Ford group", base="usa_norfolk_naval_station_norfolk",
         type="Surface", at=[34.5, 19.5],
         units=["usn_cvn_gerald_r_ford named Gerald R. Ford CVN-78",
                "usn_ddg_burke_f1_062_late named DDG-61 Ramage",
                "usn_ddg_burke_f2_075_late named DDG-74 McFaul",
                "usn_ddg_burke_f2a_113 named DDG-116 Thomas Hudner",
                "usn_tao_kaiser named T-AO 203 USNS Laramie"], cargo="full"),
    # A San Diego amphibious ready group on its Western Pacific deployment,
    # off Okinawa with the III MEF. (The collection's usn_lha_tripoli is
    # Red Storm Arsenal's fictional Tripoli class, so the Sasebo ship is not
    # drawn by it; it has no America class.)
    dict(name="LHD-8 Makin Island amphibious ready group",
         base="usp_sandiego_naval_base_san_diego", type="Surface", at=[26.0, 128.5],
         units=["usn_lhd_wasp named LHD-8 Makin Island", "usn_ddg_burke_f2a_113"]),
    dict(name="NAS Oceana F/A-18E Block III", base="ops_usa_oceana", type="Air",
         units=["usn_fa-18e_blk3 x12"]),
    dict(name="NAS Oceana F/A-18F Block III", base="ops_usa_oceana", type="Air",
         units=["usn_fa-18f_blk3c x8"]),
    # The mod's MQ-28N "Sea Bat (VUQ-10)" is a notional US Navy variant (no
    # US Navy MQ-28 order exists); placed on the owner's 16 Dec 2026 choice
    # of US Navy Ghost Bat squadrons, so the force says "evaluation".
    dict(name="NAS Oceana MQ-28N Ghost Bat (evaluation)", base="ops_usa_oceana", type="Air",
         units=["usn_mq-28n x6"]),
    dict(name="NAS Whidbey Island EA-18G Growler", base="ops_usa_whidbey", type="Air",
         units=["usn_ea-18g x6"]),
    dict(name="Kadena Air Base F-15EX Eagle II", base="ops_usa_kadena", type="Air",
         units=["usaf_f-15ex_SEII x12"]),
    dict(name="Kadena Air Base E-3G Sentry", base="ops_usa_kadena", type="Air",
         units=["usaf_e-3g x2"]),
    # The collection's KC-135 (usaf_stratotanker) is the 1957 KC-135A the USAF
    # retired in the 1990s, so the KC-46A stands in for the KC-135R, as in
    # Tasman Shield 11.
    dict(name="Kadena Air Base KC-46A Pegasus", base="ops_usa_kadena", type="Air",
         units=["usaf_kc-46a_boom x4"]),
    dict(name="Misawa Air Base F-16CM", base="ops_usa_misawa", type="Air",
         units=["usaf_f-16cm-bl52d x12"]),
    dict(name="Hickam Airfield F-22A Raptor", base="ops_usa_hickam", type="Air",
         units=["usaf_f-22 x12"]),
    # --- Blue: Australia -------------------------------------------------------
    # The Hobarts are Fleet Base East ships; GCO's only RAN base is Stirling,
    # so the group is at sea off Sydney.
    dict(name="HMAS Hobart task group", base="aus_stirling_hmas_stirling", type="Surface",
         at=[-34.3, 151.6],
         units=["ran_ddg_hobart_alt_late x3 named Hobart DDG 39; Brisbane DDG 41; "
                "Sydney DDG 42",
                "ran_ffh_anzac named Stuart (MH-60R) FFH-153",
                "ran_aor_supply named A195 HMAS Supply"], cargo="full"),
    dict(name="HMAS Canberra amphibious group", base="aus_stirling_hmas_stirling",
         type="Surface", at=[-11.9, 129.6],
         units=["ran_lhd_canberra_late named Canberra (Amphibious) L02",
                "ran_ffh_anzac named Ballarat (MH-60R) FFH-155"]),
    dict(name="Ghost Shark XL-AUV flotilla", base="aus_stirling_hmas_stirling", type="Surface",
         at=[-31.6, 114.9],
         units=["ran_ghost_shark_torpedo2_esm x3 named Ghost Shark GS-01; Ghost Shark GS-03; "
                "Ghost Shark GS-04"],
         patrol=[[-31.6, 114.9], [-32.4, 114.6], [-33.2, 114.7]]),
    dict(name="RAAF Base Amberley F/A-18F Super Hornet", base="ops_aus_amberley", type="Air",
         units=["raaf_fa-18f x12"]),
    dict(name="RAAF Base Amberley EA-18G Growler", base="ops_aus_amberley", type="Air",
         units=["raaf_ea-18g_2026 x6"]),
    dict(name="RAAF Base Amberley MQ-28A Ghost Bat", base="ops_aus_amberley", type="Air",
         units=["raaf_mq-28a x8"]),
    dict(name="RAAF Base Amberley KC-30A", base="ops_aus_amberley", type="Air",
         units=["aus_a330_mrtt x2"]),
    dict(name="RAAF Base Williamtown F-35A", base="ops_aus_williamtown", type="Air",
         units=["raaf_f-35a x16"]),
    dict(name="RAAF Base Williamtown E-7A Wedgetail", base="ops_aus_williamtown", type="Air",
         units=["E7A_Wedgetail x2"]),
    dict(name="RAAF Base Edinburgh P-8A Poseidon", base="ops_aus_edinburgh", type="Air",
         units=["raaf_p8 x6"]),
    # --- Blue: Japan -------------------------------------------------------------
    dict(name="JS Kaga escort flotilla", base="home_jpn_kure", type="Surface", at=[33.2, 133.9],
         units=["jmsdf_cvm_kaga named DDH-184 Kaga",
                "jmsdf_ddg_kongo_bmd named Chōkai DDG-176",
                "jmsdf_dd_akizuki x2 named Akizuki DD-115; Fuyuzuki DD-118"]),
    dict(name="JS Izumo escort flotilla", base="home_jpn_yokosuka", type="Surface",
         at=[34.4, 139.9],
         units=["jmsdf_ddh_izumo named JS Izumo DDH-183",
                "jmsdf_ddg_kongo_bmd named Myōkō DDG-175",
                "jmsdf_dd_akizuki x2 named Teruzuki DD-116; Suzutsuki DD-117",
                "jmsdf_aoe_mashu named Ōmi AOE-426"]),
    dict(name="Mogami-class frigate division", base="home_jpn_kure", type="Surface",
         at=[37.0, 133.5],
         units=["jmsdf_ffg_mogami x4 named Yūbetsu FFM-8; Natori FFM-9; Niyodo FFM-7; Agano FFM-6"],
         patrol=[[37.0, 133.5], [38.6, 135.8], [36.6, 136.4]]),
    dict(name="Iwakuni Air Base F-35B (JASDF)", base="ops_jpn_iwakuni", type="Air",
         units=["jasdf_f-35b x8"]),
    # --- Blue: South Korea ---------------------------------------------------------
    dict(name="Gimhae Air Base F-35A (ROKAF)", base="home_kor_gimhae", type="Air",
         units=["rok_f35a x12"]),

    # --- Red: China ----------------------------------------------------------------
    # The Type 002 Shandong copies Liaoning's Type 001 hull; the collection has
    # no Type 002, so the Liaoning mod's Type 001 draws her (Red Storm
    # Arsenal's plan_cv_liaoning is its fictional Type 001 class, so not it).
    dict(name="PLANS Shandong CV17 group", base="chn_hainan_yulin_naval_base", type="Surface",
         at=[17.2, 112.6],
         units=["plan_cv16_liaoning named PLANS Shandong CV17",
                "plan_type_055_2026 x2 named Dalian (105); Yan'an (106)",
                "plan_type_052d_p4 x2",
                "plan_type_054b_p1 named Qinzhou (555)", "plan_type_054a_p5",
                "plan_aor_type901 named 967 CNS Chaganhu"], cargo="full"),
    dict(name="Eastern Theatre surface action group", base="chn_zhejiang_ningbo_naval_base",
         type="Surface", at=[28.6, 123.4],
         units=["plan_type_055_2026 x2 named Wuxi (104); Zunyi (107)",
                "plan_type_052d_p4 x2", "plan_type_054b_p1",
                "plan_aor_type903a"], cargo="full",
         patrol=[[28.6, 123.4], [27.2, 122.6], [26.0, 121.4]]),
    dict(name="Eastern Theatre amphibious group", base="chn_zhejiang_ningbo_naval_base",
         type="Surface", at=[29.3, 122.9],
         units=["plan_lpd_type_071 x2", "plan_type_054a_p5 x2"]),
    dict(name="South Sea patrol group", base="home_chn_zhanjiang", type="Surface",
         at=[17.4, 111.2],
         units=["plan_type_052d_p4 x2", "plan_type_054a_p5 x2"],
         patrol=[[17.4, 111.2], [16.2, 112.8], [15.6, 111.0]]),
    dict(name="Lingshui Airbase J-35", base="chn_hainan_lingshui_airbase", type="Air",
         units=["plan_j-35 x12"]),
    dict(name="Lingshui Airbase KJ-600", base="chn_hainan_lingshui_airbase", type="Air",
         units=["plan_kj-600 x2"]),
    dict(name="Ledong Naval Air Base H-6J", base="ops_chn_ledong", type="Air",
         units=["plaaf_h-6j x8"]),
    dict(name="Suixi Air Base J-20A", base="ops_chn_suixi", type="Air",
         units=["plaaf_j-20a x12"]),
    dict(name="Zhangzhou Air Base J-16", base="ops_chn_zhangzhou", type="Air",
         units=["plaaf_j-16 x12"]),
    dict(name="Zhangzhou Air Base J-16D", base="ops_chn_zhangzhou", type="Air",
         units=["plaaf_j-16d x4"]),
    dict(name="Anshan Air Base J-16", base="ops_chn_anshan", type="Air",
         units=["plaaf_j-16 x12"]),
    dict(name="Zhangzhou Air Base KJ-500", base="ops_chn_zhangzhou", type="Air",
         units=["plaaf_kj-500 x2"]),
    dict(name="Wugong Air Base H-6N", base="home_chn_wugong", type="Air",
         units=["plaaf_h-6n x6"]),
    dict(name="Cangxian Air Base KJ-500", base="ops_chn_cangxian", type="Air",
         units=["plaaf_kj-500 x2"]),
    # --- Red: Russia (outside the Northern Flank box) -----------------------------------
    dict(name="Pacific Fleet surface action group", base="home_rus_vladivostok", type="Surface",
         at=[41.6, 133.8],
         units=["wp_bpk_udaloy_98 named Admiral Panteleyev BPK-461",
                "rfn_cvt_20380_7-12 x2", "rfn_cvt_20385 named Gremyashchiy 337"],
         patrol=[[41.6, 133.8], [40.2, 135.6], [39.0, 134.0]]),
    dict(name="Knevichi Airfield Su-30SM2", base="ops_rus_knevichi", type="Air",
         units=["wp_su-30sm2 x12"]),
    dict(name="Kamenny Ruchey Tu-22M Backfire", base="ops_rus_mongokhto", type="Air",
         units=["wp_tu-22m2 x8"]),
    dict(name="Kamenny Ruchey Tu-142M Bear-F", base="ops_rus_mongokhto", type="Air",
         units=["wp_tu-142m x2"]),
    dict(name="Yelizovo (Kamchatka) Il-38N", base="home_rus_yelizovo", type="Air",
         units=["wp_il-38N x3"]),
    # --- Red: Iran ------------------------------------------------------------------------
    # The two P-3F Orions left (own_aircraft.py). They live at Shiraz; here they fly
    # from Bandar Abbas, whose air base had no aircraft and whose Career start is
    # told to cover the Hormuz lane (27 Dec 2026).
    dict(name="Bandar Abbas P-3F Orion detachment", base="ops_irn_bandar_abbas_air", type="Air",
         units=["ir_p-3f x2"]),
    # --- Inside the Northern Flank box (flank=True): in GCO and in Northern Flank -------
    # USAF in England: the 48th Fighter Wing's two F-15E squadrons at Lakenheath
    # (the collection has no USAF F-35A, so its 493rd and 495th are not drawn)
    # and the 100th Air Refueling Wing's tankers at Mildenhall (KC-46A for its
    # KC-135Rs, as at Kadena).
    dict(name="RAF Lakenheath F-15E (492nd FS)", base="ops_usa_lakenheath", type="Air",
         units=["usaf_f-15e_SE x12"], flank=True),
    dict(name="RAF Lakenheath F-15E (494th FS)", base="ops_usa_lakenheath", type="Air",
         units=["usaf_f-15e_SE x12"], flank=True),
    dict(name="RAF Mildenhall tankers (351st ARS)", base="ops_usa_mildenhall", type="Air",
         units=["usaf_kc-46a_boom x4"], flank=True),
    # The German Navy's air base, empty until 27 Dec 2026: MFG 3's Poseidons (eight
    # on order, the last due by 2029; own_aircraft.py) and MFG 5's NH90 Sea Tigers.
    dict(name="Nordholz P-8A Poseidon (MFG 3)", base="ops_deu_nordholz", type="Air",
         units=["ger_p-8a x6"], flank=True),
    dict(name="Nordholz NH90 Sea Tiger (MFG 5)", base="ops_deu_nordholz", type="Air",
         units=["de_nh90 x4"], flank=True),
    # Russia's answer: the Northern Fleet's MiG-31BM interceptors at Monchegorsk
    # and the Tu-22M3 regiment at Shaykovka (Tu-22M drawn by the collection's
    # wp_tu-22m2, as at Kamenny Ruchey).
    dict(name="Monchegorsk MiG-31BM", base="ops_rus_monchegorsk", type="Air",
         units=["wp_mig-31bm x12"], flank=True),
    dict(name="Shaykovka Tu-22M Backfire", base="ops_rus_shaykovka", type="Air",
         units=["wp_tu-22m2 x6"], flank=True),
    # And its answer to Nordholz's Poseidons: Northern Fleet Il-38Ns (their own
    # field, Severomorsk-1, is not one of GCO's bases).
    dict(name="Severomorsk-3 (naval aviation) Il-38N", base="home_rus_severomorsk3", type="Air",
         units=["wp_il-38N x2"], flank=True),
]


def _in_box(lat, lon, box=NORTHERN_FLANK_BOX):
    s, n, w, e = box
    lon = (lon + 180) % 360 - 180
    return s <= lat <= n and w <= lon <= e


def _uid(spec):
    return spec.split()[0]


def apply(world, resolves=None):
    """Return a copy of world with this layer added; raise on anything that does not fit.

    resolves(uid) -> bool, when given, is the load-order check: every unit
    must resolve to a file the SEST load order makes the game read.
    """
    world = copy.deepcopy(world)
    bases = {b["id"]: b for b in world["bases"]}
    forces = {f["name"]: f for f in world["forces"]}
    catalogue = {(r["unit"], r["side"]) for r in world["catalogue"]}

    def check_units(side, specs, where):
        for spec in specs:
            uid = _uid(spec)
            if resolves is not None and not resolves(uid):
                raise ValueError(f"{where}: no enabled mod defines {uid}")
            if (uid, side) not in catalogue:
                raise ValueError(f"{where}: {uid} is not in {side}'s catalogue")
            if uid not in world["values"]:
                raise ValueError(f"{where}: {uid} has no value")

    for name, specs in ADD_TO.items():
        f = forces.get(name)
        if f is None:
            raise ValueError(f"fleet detail: no force named {name!r}")
        b = bases[f["base"]]
        inside = _in_box(b["lat"], b["lon"]) or ("at" in f and _in_box(*f["at"]))
        if inside != (name in FLANK_TARGETS):
            raise ValueError(f"fleet detail: {name!r} is {'inside' if inside else 'outside'} "
                             "the Northern Flank box against its FLANK_TARGETS mark")
        check_units(f["side"], specs, name)
        f["units"] = f["units"] + list(specs)

    for spec in NEW_FORCES:
        name = spec["name"]
        if name in forces:
            raise ValueError(f"fleet detail: force {name!r} already exists")
        b = bases.get(spec["base"])
        if b is None:
            raise ValueError(f"fleet detail: {name!r} names unknown base {spec['base']!r}")
        inside = _in_box(b["lat"], b["lon"]) or ("at" in spec and _in_box(*spec["at"]))
        if inside != bool(spec.get("flank")):
            raise ValueError(f"fleet detail: {name!r} is {'inside' if inside else 'outside'} "
                             "the Northern Flank box against its flank mark")
        check_units(b["side"], spec["units"], name)
        f = {"name": name, "side": b["side"], "base": b["id"], "type": spec["type"]}
        if "at" in spec:
            f["at"] = list(spec["at"])
        f["units"] = list(spec["units"])
        if "cargo" in spec:
            f["cargo"] = spec["cargo"]
        world["forces"].append(f)
        forces[name] = f
        if spec.get("patrol"):
            world["patrols"].append({"force": name, "points": [list(p) for p in spec["patrol"]]})
    return world


def added_value(world_before, world_after):
    """Credits of forces each side gained: {"blue": n, "red": n}."""
    import re

    def total(world):
        out = {"blue": 0, "red": 0}
        for f in world["forces"]:
            for spec in f["units"]:
                m = re.match(r"^(\S+)(?: x(\d+))?", spec)
                out[f["side"]] += world["values"][m[1]] * int(m[2] or 1)
        return out
    a, b = total(world_before), total(world_after)
    return {s: b[s] - a[s] for s in a}
