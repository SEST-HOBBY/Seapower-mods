"""The world's other trade routes, more airways, and boats that can really appear.

From the sea traffic list Gemini answered on 2 January 2027 (work package M1),
checked here. Until now GCO's shipping ran from Asia through Suez to the North
Atlantic, round the Cape and along the Arctic; the English Channel, the North Sea
and Baltic, the Black Sea, both sides of Panama, the Gulf of Mexico, South
America, the Yellow Sea, the Sea of Japan, Lombok, Sunda, north-west Australia
and India had none.

How Dynamic Campaign Mod 1.0.7 uses it (read from its code, not seen in the
game): every battle makes its own traffic from the lanes within 90 nm, so a new
lane takes no ships from Hormuz or Malacca. Every leg counts by itself, so
many short legs crowd a strait; the lanes here have as few points as the land
allows, and a lower weight where they need more.

Changed from Gemini's list, and why:
- The western Mediterranean lane doubles GCO's "Mediterranean": left out.
- Eleven lanes crossed land on the route planner's mask: moved.
- The Dardanelles and the Bosporus are land on that mask: the Aegean, the Sea
  of Marmara and the Black Sea are three lanes.
- The US West Coast lane left GCO's map, whose edge is 100 W, the same meridian
  as 260 E: two lanes with a gap off Mexico.
- Sunda is weight 1, not 3: too shallow for the big tankers the list names.
- Santiago to Sydney and Lisbon to Sao Paulo: no aircraft in those airlines'
  colours is in the collection. London to Tokyo crosses the map's edge: two airways.
- Fishing grounds and whale areas: the campaign mod has no place for a position.

A merchant or a boat appears only if it has the flag of a country that is at war
with nobody in GCO. That is why the South-East Asian coasts get Malaysia's boats
beside their own, and why MERCHANTS are ships under the flags of Liberia and Panama.
"""
import copy

# name, weight, points. Longitudes run on past 180 in the Pacific. Every leg is
# water at 1 nm steps (tools/tests/test_sea_traffic.py checks it).
LANES = [
    ("English Channel and Dover Strait", 4,
     [(49.0, -6.5), (49.8, -3.5), (50.3, -1.0), (51.05, 1.55), (52.1, 3.6)]),
    ("North Sea: Rotterdam to the Skagerrak", 3,
     [(52.1, 3.6), (53.8, 5.0), (54.3, 7.2), (56.5, 7.5), (57.8, 8.5)]),
    ("Skagerrak and the Great Belt", 2,
     [(57.8, 8.5), (57.9, 10.7), (56.65, 10.95), (56.3, 11.3), (55.75, 10.85), (55.1, 11.05), (54.8, 10.85),
      (54.5, 11.3)]),
    ("Baltic Sea: Fehmarn Belt to the Gulf of Finland", 3,
     [(54.5, 11.3), (54.55, 12.35), (55.45, 14.75), (57.3, 19.6), (59.1, 20.8), (59.8, 25.0), (60.0, 27.5)]),
    ("Aegean Sea to the Dardanelles", 3, [(36.0, 23.5), (40.0, 25.85)]),
    ("Sea of Marmara", 2, [(40.45, 26.95), (40.75, 27.65), (40.9, 28.8)]),
    ("Black Sea: Bosporus to Novorossiysk", 3, [(41.35, 29.25), (43.0, 31.5), (44.3, 37.5)]),
    ("Panama Canal to the US East Coast", 3,
     [(9.5, -79.9), (13.5, -78.5), (18.5, -75.0), (20.0, -73.8), (21.5, -74.4), (22.8, -74.5), (24.5, -74.0), (32.0, -74.5),
      (35.2, -74.8), (36.9, -75.6)]),
    ("Panama Canal to Europe", 2,
     [(9.5, -79.9), (13.5, -74.0), (17.5, -67.9), (18.7, -67.6), (25.0, -56.0), (36.0, -35.0), (46.0, -14.0),
      (49.0, -6.5)]),
    ("Gulf of Mexico to the US East Coast", 3,
     [(29.0, -94.5), (26.0, -88.0), (24.2, -83.0), (24.2, -80.5), (26.0, -79.7), (29.5, -79.5), (34.0, -76.0)]),
    ("North Pacific: Japan to Puget Sound", 2,
     [(41.5, 143.0), (47.0, 158.0), (53.3, 177.5), (54.35, 195.1), (53.5, 197.0),
      (51.5, 218.0), (48.5, 234.5)]),
    ("US West Coast to Mexico", 2, [(33.3, 241.6), (30.0, 243.0), (26.0, 245.5), (22.3, 249.8), (17.3, 257.5)]),
    ("Central America to the Panama Canal", 2,
     [(13.5, -99.5), (11.0, -90.0), (7.0, -81.0), (7.0, -79.8), (8.5, -79.5)]),
    ("Korea Strait to the Tsugaru Strait", 2,
     [(32.0, 126.5), (34.5, 128.8), (38.5, 134.5), (41.2, 139.6), (41.35, 140.3), (41.65, 140.9), (41.5, 143.0)]),
    ("Yellow Sea and the Bohai Strait", 3,
     [(31.0, 123.4), (34.5, 123.0), (37.5, 123.2), (38.55, 121.0), (38.8, 118.5)]),
    ("Lombok and Makassar Straits", 2,
     [(-9.5, 115.6), (-8.6, 115.8), (-6.5, 116.6), (-3.8, 117.6), (0.5, 119.0), (3.0, 121.0), (5.0, 124.5),
      (6.0, 129.0)]),
    ("Sunda Strait to Singapore", 1,
     [(-6.9, 104.8), (-6.5, 105.05), (-5.9, 105.85), (-4.5, 106.7), (-3.0, 107.2), (-1.0, 106.5), (1.3, 104.8)]),
    ("Port Hedland to the Lombok Strait", 2, [(-19.8, 118.4), (-15.0, 117.0), (-9.5, 115.6)]),
    ("Gladstone to the Coral Sea", 1,
     [(-23.5, 152.3), (-18.0, 156.0), (-11.5, 163.5), (-5.0, 163.0), (5.0, 155.0)]),
    ("Brazil to Europe", 2,
     [(-24.3, -46.2), (-23.5, -41.5), (-10.0, -33.5), (5.0, -29.0), (15.0, -20.5), (28.0, -19.0), (36.0, -10.0)]),
    ("Rio de la Plata to the Panama Canal", 1,
     [(-35.5, -55.0), (-34.5, -52.0), (-25.0, -45.5), (-23.5, -41.5), (-17.0, -37.0), (-7.5, -34.0),
      (-4.0, -35.0), (6.5, -50.0), (11.7, -61.0), (12.9, -70.0), (11.5, -76.5), (9.5, -79.9)]),
    ("Bay of Bengal: Sri Lanka to Chittagong", 2,
     [(5.7, 80.5), (6.5, 82.2), (13.5, 84.5), (17.5, 85.5), (21.2, 89.8)]),
    ("Arabian Sea: Gulf of Oman to Sri Lanka", 3,
     [(23.5, 59.5), (21.0, 67.0), (18.5, 71.5), (10.5, 75.0), (7.0, 77.5), (5.5, 80.5)]),
]

# name, weight, points, airliners. Liveries of airlines that fly the route.
AIRWAYS = [
    ("Los Angeles to Tokyo", 2, [(33.9, 241.6), (46.0, 215.0), (52.0, 185.0), (45.0, 155.0), (35.5, 139.8)],
     ["civ_b777_300er_ana", "civ_b777_300er_jal", "civ_b777_300er_american"]),
    ("Sydney to San Francisco", 1, [(-33.9, 151.2), (-18.0, 175.0), (5.0, 198.0), (24.0, 220.0), (37.6, 237.6)],
     ["civ_a380_800_qantas"]),
    ("London to Cape Town", 1, [(51.5, -0.5), (38.0, -10.0), (18.0, -17.5), (-5.0, 5.0), (-33.9, 18.6)],
     ["civ_a380_800_british_airways"]),
    ("Paris to Sao Paulo", 1, [(49.0, 2.5), (33.0, -12.0), (15.0, -24.0), (-5.0, -34.0), (-23.4, -46.5)],
     ["civ_b777_300er_air_france"]),
    ("Dubai to Sydney", 2, [(25.3, 55.4), (10.0, 76.0), (-8.0, 102.0), (-24.0, 128.0), (-33.9, 151.2)],
     ["civ_a380_800_emirates", "civ_b777_300er_emirates"]),
    ("Seoul to Los Angeles", 2, [(37.5, 126.4), (46.0, 155.0), (51.0, 185.0), (45.0, 218.0), (33.9, 241.6)],
     ["civ_a380_800_korean_air", "civ_b747_8i_korean_air"]),
    ("London to Tokyo", 1, [(51.5, -0.5), (68.0, -25.0), (74.0, -99.0)],
     ["civ_b777_300er_ana", "civ_b777_300er_jal"]),
    ("Tokyo to London", 1, [(35.5, 139.8), (58.0, 175.0), (74.0, 240.0), (74.0, 257.5)],
     ["civ_b777_300er_ana", "civ_b777_300er_jal"]),
    ("London to Singapore", 2, [(51.5, -0.5), (40.0, 26.0), (25.0, 56.0), (12.0, 82.0), (1.4, 104.0)],
     ["civ_a380_800_british_airways", "civ_a380_800_singapore", "civ_a380_800_qantas"]),
    ("Perth to Johannesburg", 1, [(-31.9, 116.0), (-34.0, 90.0), (-33.0, 60.0), (-29.0, 38.0), (-26.1, 28.2)],
     ["civ_a340_600_south_african"]),
    ("Miami to London", 2, [(25.8, -80.3), (34.0, -65.0), (43.0, -40.0), (49.0, -15.0), (51.5, -0.5)],
     ["civ_b777_300er_american", "civ_a380_800_british_airways"]),
    ("New York to Singapore", 1, [(40.6, -73.8), (50.0, -25.0), (36.0, 25.0), (15.0, 75.0), (1.4, 104.0)],
     ["civ_b777_300er_singapore"]),
    ("Honolulu to Tokyo", 1, [(21.3, 202.1), (27.0, 185.0), (32.0, 165.0), (35.5, 139.8)],
     ["civ_b777_300er_ana", "civ_b777_300er_jal", "civ_a330_200_hawaiian"]),
    ("Auckland to Los Angeles", 1, [(-37.0, 174.8), (-15.0, 192.0), (10.0, 212.0), (33.9, 241.6)],
     ["civ_b777_300er_american"]),
]

# Ships of today under a flag that is at war with nobody, so they appear for a
# Blue and for a Red player.
MERCHANTS = ["civ_box_feeder160_medium", "civ_box_feedermax215_medium", "civ_box_neopanamax366",
             "civ_box_panamax294", "civ_box_postpanamax335_medium", "civ_tanker_moss289",
             "civ_tanker_vlcc333_ballast", "civ_tanker_vlcc336"]

# By the nation of the nearest base. Malaysia's boats work the same waters as
# their neighbours'; the North Atlantic gets a boat with Iceland's flag and South
# America two with Argentina's, in place of the default list's dhow.
_MALAY, _NORTH, _SOUTH = (["civ_my_fishing_1", "civ_my_fishing_3"], ["civ_fv_fishingboat_b", "civ_fv_sterntrawler_b"],
                          ["civ_fv_sidetrawler", "civ_fv_fishingboat_d"])
FISHING = {
    **{n: _MALAY for n in ("Indonesia", "Philippines", "Singapore", "Thailand", "Vietnam")},
    **{n: _NORTH for n in ("Belgium", "Canada", "Denmark", "Germany", "Netherlands", "Norway", "Poland", "Sweden")},
    **{n: _SOUTH for n in ("Brazil", "Chile")},
}


def apply(world, resolves=None):
    world = copy.deepcopy(world)
    traffic = world["traffic"]
    for uid in sorted({*MERCHANTS, *sum(FISHING.values(), []), *(a for w in AIRWAYS for a in w[3])}):
        if resolves is not None and not resolves(uid):
            raise ValueError(f"sea traffic: no enabled mod defines {uid}")
    for key, new in (("lanes", LANES), ("airways", AIRWAYS)):
        double = {w["name"] for w in traffic[key]} & {w[0] for w in new}
        if double:
            raise ValueError(f"sea traffic: {key} exist already: {sorted(double)}")
    traffic["lanes"] += [{"name": n, "weight": w, "points": [list(p) for p in points]} for n, w, points in LANES]
    traffic["airways"] += [{"name": n, "weight": w, "suspended": False, "points": [list(p) for p in points],
                            "airliners": [a + "/Squadron1" for a in airliners]}
                           for n, w, points, airliners in AIRWAYS]
    traffic["airliners"] = sorted({a for w in traffic["airways"] for a in w["airliners"]})
    traffic["merchants"] = sorted({*traffic["merchants"], *MERCHANTS})
    for nation, boats in FISHING.items():
        traffic["fishing"][nation] = traffic["fishing"].get(nation, []) + boats
    traffic["fishing"]["default"] = traffic["fishing"].pop("default")      # last, as it was
    return world


def take_out(world):
    """The world without this layer, for the tests that compare it with an earlier one."""
    world = copy.deepcopy(world)
    traffic = world["traffic"]
    if LANES[0][0] not in {w["name"] for w in traffic["lanes"]}:
        return world
    for key, new in (("lanes", LANES), ("airways", AIRWAYS)):
        traffic[key] = [w for w in traffic[key] if w["name"] not in {n[0] for n in new}]
    traffic["airliners"] = sorted({a for w in traffic["airways"] for a in w["airliners"]})
    traffic["merchants"] = [u for u in traffic["merchants"] if u not in MERCHANTS]
    for nation, boats in FISHING.items():
        del traffic["fishing"][nation][-len(boats):]
        if not traffic["fishing"][nation]:
            del traffic["fishing"][nation]
    return world
