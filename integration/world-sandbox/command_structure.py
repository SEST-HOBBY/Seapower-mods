"""GCO's command structure for Dynamic Campaign Mod 1.0.4: sea regions,
fleets and Career starts.

Dynamic Campaign Mod 1.0.4 builds its command chain from three campaign
fields the original GCO never had:

- "seaRegions": a file beside the campaign folders (sea_regions_world.json)
  naming the theatre's strategic sea regions, each a set of [lat, lon]
  polygons. DCM makes each region a sector of the fleet that holds it.
- "fleets": each side's fleets, each with a base and a depot of its side and
  its regions. DCM's rule (CampaignDefinition validation, 1.0.4): every
  region in exactly one fleet of a side.
- "careerStarts": the starts Career offers, each for nations of a playable
  side. Without them DCM greys Career out ("Not in this campaign yet").

The regions here are rectangles in the campaign's continuous longitude
(-100 to 258). They do not overlap, and every water point inside the bounds
falls in exactly one of them except the inland seas in INLAND, which no
fleet can reach. check() proves both on the land mask the campaign checker
uses.

Fleets follow the real 2028 commands where the collection has the base (US
2nd, 3rd, 4th, 5th, 6th and 7th Fleets, the Royal Navy, the JMSDF Self
Defense Fleet, the Royal Australian Navy, the Indian Navy; Russia's
Northern, Baltic, Black Sea and Pacific Fleets, the PLA Navy's three theatre
fleets and Iran's navy). Their split of the world's oceans is a scenario
choice. "navy" names a navy in Dynamic Campaign Mod's own commander book
(commanders/navies.json in DCM's folder): it draws the commanders' names,
ranks and portraits. DCM 1.0.4 reads that book only for a campaign inside
its own folder; for GCO, which ships in SEST's folder, it uses a built-in
book with one generic navy ("navy") and ignores these ids, unless
CommanderBook.Fallback names DCM's folder. SEST's runtime sets that field
(integration/beta-feature-parity/runtime/WorldCommanderBook.cs,
WorldCommanderBook=0 under [Runtime] turns it off). With the real book DCM
checks every fleet's "navy" and refuses the campaign for an id the book
lacks, so tools/tests/test_world_commander_book.py pins these ids. A navy
the book does not have (India, Russia, Iran) is left out; DCM then takes
the navy of the base's nation, or of the side's first nation with one (usn
for blue, plan for red).

Career starts are scenario choices too: each puts the player's first ships
at a named place with a first order of DCM's own kinds (hold, intercept,
defend, coverLane), shaped as Dynamic Campaign Mod's own campaigns write them.
An air base start (DCM 1.0.5, kind "air") gives the player a field of the
side's instead of ships: it names the field and no place, and its first order
covers the nearest of the side's lanes. A naval base start gives ships and the
port they work from (NAVAL_STARTS below). Every navy gets starts in each theatre
it fights in (owner, 16 Dec 2026: "more options"), and the same zones are the
ones the SEST runtime's restationing offers once the campaign has begun
(integration/beta-feature-parity/runtime/WorldRestation.cs). DCM's Career
setup frames all of a navy's starts on one chart, so a navy with starts on
both sides of the world is drawn small: the runtime keeps that chart's base
labels apart (WorldStartChart.cs).
"""
REGIONS_FILE = "sea_regions_world.json"
LAT_MIN, LAT_MAX, LON_MIN, LON_MAX = -79.0, 89.0, -100.0, 258.0

# id: (name, [(south, north, west, east), ...]) in continuous longitude.
REGIONS = {
    "canadian_arctic": ("Canadian Arctic and Baffin Bay", [(66, 89, -100, -35)]),
    "north_atlantic_west": ("Western North Atlantic", [(45, 66, -100, -35)]),
    "western_atlantic": ("US East Coast", [(30, 45, -100, -35)]),
    "caribbean_gulf": ("Gulf of Mexico and Caribbean", [(5, 30, -100, -55)]),
    "central_atlantic": ("Central Atlantic", [(5, 30, -55, -35)]),
    "south_atlantic_west": ("South American Waters", [(-79, 5, -100, -35)]),
    "greenland_sea": ("Greenland Sea and GIUK Gap", [(60, 89, -35, -6)]),
    "northeast_atlantic": ("Eastern North Atlantic", [(36, 60, -35, -6)]),
    "eastern_central_atlantic": ("Canaries and West Africa", [(5, 36, -35, -6)]),
    "south_atlantic": ("South Atlantic and Gulf of Guinea", [(-79, 5, -35, 20), (5, 8, -6, 20)]),
    "norwegian_barents": ("Norwegian, Barents and White Seas", [(66, 89, -6, 60), (63, 66, 32, 45)]),
    "north_sea_baltic": ("North Sea and Baltic", [(50, 66, -6, 32)]),
    "channel_biscay": ("Channel and Bay of Biscay", [(43.5, 50, -6, 3)]),
    "mediterranean_west": ("Western Mediterranean", [(30, 43.5, -6, 15), (43.5, 46, 3, 15)]),
    "mediterranean_east": ("Eastern Mediterranean and Adriatic", [(30, 41, 15, 37), (41, 46, 15, 20)]),
    "black_sea": ("Black Sea", [(41, 48, 27, 42)]),
    "red_sea": ("Red Sea", [(12, 30, 32, 44)]),
    "persian_gulf": ("Persian Gulf", [(23, 31, 47, 57.5)]),
    "arabian_sea": ("Arabian Sea and Gulf of Aden", [(5, 23, 44, 78), (23, 26, 57.5, 70), (10, 12, 42, 44)]),
    "bay_of_bengal": ("Bay of Bengal", [(5, 26, 78, 98)]),
    "western_indian_ocean": ("Western Indian Ocean", [(-45, 5, 20, 78)]),
    "eastern_indian_ocean": ("Eastern Indian Ocean", [(-45, 0, 78, 105), (0, 5, 78, 98)]),
    "indonesian_seas": ("Indonesian Seas", [(-12, 0, 105, 141)]),
    "timor_west_australia": ("Timor Sea and Western Australia", [(-45, -12, 105, 141)]),
    "south_china_sea": ("South China Sea", [(0, 23, 98, 121)]),
    "east_china_sea": ("East China Sea and Taiwan Strait", [(23, 33, 117, 131)]),
    "yellow_sea": ("Yellow Sea", [(33, 41, 117, 129)]),
    "sea_of_japan": ("Sea of Japan", [(33, 52, 129, 142)]),
    "philippine_sea": ("Philippine Sea", [(0, 23, 121, 145), (23, 33, 131, 145)]),
    "japan_pacific": ("Pacific off Japan", [(33, 45, 142, 160)]),
    "okhotsk": ("Sea of Okhotsk and Kurils", [(52, 66, 135, 170), (45, 52, 142, 170)]),
    "siberian_arctic": ("Kara, Laptev and East Siberian Seas", [(66, 89, 60, 170)]),
    "bering": ("Bering, Chukchi and Beaufort Seas", [(52, 89, 170, 200), (66, 89, 200, 258)]),
    "gulf_of_alaska": ("Gulf of Alaska", [(52, 66, 200, 235)]),
    "north_pacific": ("North Pacific", [(33, 52, 170, 235), (33, 45, 160, 170)]),
    "central_pacific": ("Central Pacific and Hawaii", [(0, 33, 145, 235)]),
    "eastern_pacific": ("US West Coast and Eastern Pacific", [(0, 60, 235, 258)]),
    "coral_tasman": ("Coral and Tasman Seas", [(-45, -10, 141, 180)]),
    "south_pacific": ("South Pacific", [(-45, 0, 180, 258), (-10, 0, 141, 180)]),
    "southern_ocean": ("Southern Ocean", [(-79, -45, 20, 258)]),
}

# Water no fleet can reach: (name, south, north, west, east).
INLAND = [("Caspian Sea", 36, 48, 46, 56), ("Lake Baikal", 51, 56, 103, 110),
          ("Aral Sea", 43, 47, 58, 62), ("Lake Balkhash", 44, 48, 73, 80)]

# (id, name, navy or None, side, base, depot, [regions])
FLEETS = [
    ("us_2nd_fleet", "US 2nd Fleet", "usn", "blue", "usa_norfolk_naval_station_norfolk",
     "usa_norfolk_naval_station_norfolk", ["canadian_arctic", "north_atlantic_west", "western_atlantic"]),
    ("us_4th_fleet", "US 4th Fleet", "usn", "blue", "home_usa_kings_bay", "usa_norfolk_naval_station_norfolk",
     ["caribbean_gulf", "central_atlantic", "south_atlantic_west", "south_atlantic"]),
    ("royal_navy", "Royal Navy Fleet", "rn", "blue", "home_uk_portsmouth", "home_uk_portsmouth",
     ["greenland_sea", "northeast_atlantic", "norwegian_barents", "north_sea_baltic", "channel_biscay"]),
    ("us_6th_fleet", "US 6th Fleet", "usn", "blue", "med_rota_naval_station", "med_sigonella_nas_sigonella",
     ["eastern_central_atlantic", "mediterranean_west", "mediterranean_east", "black_sea"]),
    ("us_5th_fleet", "US 5th Fleet", "usn", "blue", "me_bahrain_nsa_bahrain", "me_bahrain_nsa_bahrain",
     ["red_sea", "persian_gulf", "arabian_sea"]),
    ("indian_navy", "Indian Navy", None, "blue", "home_ind_mumbai", "home_ind_mumbai",
     ["bay_of_bengal", "western_indian_ocean", "eastern_indian_ocean"]),
    ("us_7th_fleet", "US 7th Fleet", "usn", "blue", "wpac_yokosuka_naval_base", "wpac_yokosuka_naval_base",
     ["south_china_sea", "east_china_sea", "yellow_sea", "philippine_sea", "indonesian_seas"]),
    ("jmsdf_fleet", "JMSDF Self Defense Fleet", "jmsdf", "blue", "home_jpn_kure", "home_jpn_kure",
     ["sea_of_japan", "japan_pacific", "okhotsk"]),
    ("us_3rd_fleet", "US 3rd Fleet", "usn", "blue", "usp_sandiego_naval_base_san_diego",
     "usp_sandiego_naval_base_san_diego",
     ["north_pacific", "central_pacific", "eastern_pacific", "gulf_of_alaska", "bering", "siberian_arctic"]),
    ("australian_fleet", "Australian Fleet", "ran", "blue", "aus_stirling_hmas_stirling",
     "aus_stirling_hmas_stirling", ["timor_west_australia", "coral_tasman", "south_pacific", "southern_ocean"]),

    ("northern_fleet", "Northern Fleet", "soviet", "red", "home_rus_severomorsk", "home_rus_severomorsk",
     ["norwegian_barents", "greenland_sea", "siberian_arctic", "canadian_arctic", "north_atlantic_west",
      "northeast_atlantic", "western_atlantic", "central_atlantic", "caribbean_gulf"]),
    ("baltic_fleet", "Baltic Fleet", "soviet", "red", "home_rus_baltiysk", "home_rus_baltiysk",
     ["north_sea_baltic", "channel_biscay"]),
    ("black_sea_fleet", "Black Sea Fleet", "soviet", "red", "home_rus_novorossiysk", "home_rus_novorossiysk",
     ["black_sea", "mediterranean_east", "mediterranean_west", "eastern_central_atlantic", "south_atlantic",
      "south_atlantic_west"]),
    ("iranian_navy", "Islamic Republic of Iran Navy", None, "red", "home_irn_bandar_abbas",
     "home_irn_bandar_abbas", ["persian_gulf", "red_sea", "arabian_sea", "western_indian_ocean"]),
    ("pacific_fleet", "Pacific Fleet", "soviet", "red", "home_rus_vladivostok", "home_rus_vladivostok",
     ["sea_of_japan", "okhotsk", "bering", "gulf_of_alaska", "japan_pacific", "north_pacific", "eastern_pacific"]),
    ("plan_north_sea", "PLAN Northern Theatre Fleet", "plan", "red", "home_chn_qingdao", "home_chn_qingdao",
     ["yellow_sea"]),
    ("plan_east_sea", "PLAN Eastern Theatre Fleet", "plan", "red", "chn_zhejiang_ningbo_naval_base",
     "chn_zhejiang_ningbo_naval_base", ["east_china_sea", "philippine_sea", "central_pacific"]),
    ("plan_south_sea", "PLAN Southern Theatre Fleet", "plan", "red", "home_chn_zhanjiang", "home_chn_zhanjiang",
     ["south_china_sea", "indonesian_seas", "bay_of_bengal", "eastern_indian_ocean", "timor_west_australia",
      "coral_tasman", "south_pacific", "southern_ocean"]),
]

CAREER_BUDGET = 3500
# DCM's 1985 campaigns give 515, and MNO gave 500 until the third small fix of 1.2.3 (23 Dec 2026). The
# Task Force Builder charges a ship with her weapons, so 500 was one 1991 Burke, not two; 3,500 is four
# Flight IIA destroyers with their standard load. docs/releases/1.2.3/rebuild.py records that change.
CAREER_SUBS_MOST = 1


def _hold(title, briefing, lat, lon, radius, hours, days):
    return {"kind": "hold", "title": title, "briefing": briefing, "lat": lat, "lon": lon,
            "radiusNm": radius, "hours": hours, "days": days}


def _intercept(title, briefing, lat, lon, radius, days):
    return {"kind": "intercept", "title": title, "briefing": briefing, "lat": lat, "lon": lon,
            "radiusNm": radius, "days": days}


def _defend(title, briefing, base, radius, hours, days):
    return {"kind": "defend", "base": base, "title": title, "briefing": briefing,
            "radiusNm": radius, "hours": hours, "days": days}


def _cover(title, briefing, radius, hours, days):
    """An air base start's first order: cover the side's nearest lane within
    radius of the field (DCM falls back to the nearest lane anywhere)."""
    return {"kind": "coverLane", "title": title, "briefing": briefing,
            "radiusNm": radius, "hours": hours, "days": days}


# (id, name, nations, kind, difficulty, lat, lon, first order)
CAREER_STARTS = [
    ("gco_us_luzon_strait", "Luzon Strait, west of Batanes", ["US"], "tf", "medium", 19.5, 119.0,
     _intercept("Find the Fujian carrier group",
                "PLANS Fujian and her escorts sailed from Hainan and are believed to be working some 300 nm "
                "south-west of you, between the Paracels and Scarborough Shoal. Find the group and engage it "
                "within 3 days, before its aircraft can cover the approaches to the Luzon Strait. Expect J-15s "
                "from the carrier and land-based fighters from Woody Island.", 16.0, 114.0, 60, 3)),
    ("gco_us_kola", "Barents Sea, north of the Kola Inlet", ["US"], "sub", "hard", 72.6, 33.0,
     _hold("Watch the Kola Inlet",
           "Every Northern Fleet group bound for the Norwegian Sea comes out of the Kola Inlet past Severomorsk, "
           "and the submarine bases at Gadzhiyevo and Zapadnaya Litsa lie beside it. Take station within 40 nm "
           "of the inlet's mouth and keep the boat there for 18 hours in all within 2 days. Expect patrol "
           "aircraft from Olenya and a submarine on patrol at the entrance.", 70.3, 33.8, 40, 18, 2)),
    ("gco_us_hormuz", "Gulf of Oman, off Fujairah", ["US"], "tf", "easy", 25.2, 57.2,
     _hold("Hold the Strait of Hormuz",
           "The tanker lanes out of the Gulf pass within sight of Iran's bases at Bandar Abbas and Jask. Take "
           "station within 25 nm of the strait's narrows and keep a ship there for 12 hours in all within 2 "
           "days. Expect fast attack craft, a submarine and land-based missiles: stay out in the deep channel.",
           26.4, 56.6, 25, 12, 2)),
    ("gco_us_hatteras", "Western Atlantic, off Cape Hatteras", ["US"], "tf", "easy", 35.4, -74.2,
     _defend("Guard the Norfolk approaches",
             "Northern Fleet submarines armed with Kalibr and Tsirkon missiles are believed to be working off the "
             "East Coast, within range of Naval Station Norfolk and the yards on Hampton Roads. Keep a ship within "
             "60 nm of Norfolk for 12 hours in all within 2 days and see that the base is not attacked. Expect "
             "submarines, not surface ships.", "usa_norfolk_naval_station_norfolk", 60, 12, 2)),
    ("gco_us_east_med", "Eastern Mediterranean, south of Cyprus", ["US"], "tf", "medium", 33.6, 33.2,
     _hold("Watch the Tartus approaches",
           "Russia's Mediterranean squadron works out of its forward port at Tartus, with fighters and patrol "
           "aircraft at Hmeimim close by. Take station within 40 nm of the marked point off the Syrian coast and "
           "keep a ship there for 18 hours in all within 3 days. Expect aircraft from Hmeimim and a submarine "
           "out of Tartus.", 34.6, 35.2, 40, 18, 3)),
    ("gco_us_guam", "Philippine Sea, west of Guam", ["US"], "tf", "easy", 13.8, 143.6,
     _defend("Guard Apra Harbor",
             "Guam is the hub of every American move west of Hawaii: submarines and tankers at Apra Harbor, "
             "bombers at Andersen. Keep a ship within 60 nm of Apra Harbor for 12 hours in all within 2 days and "
             "see that the base is not attacked. Expect long-range H-6 strikes and a submarine sent ahead of them.",
             "wpac_guam_naval_base_apra_harbor", 60, 12, 2)),
    ("gco_us_hainan", "South China Sea, south of Hainan", ["US"], "sub", "hard", 17.2, 109.8,
     _hold("Watch the Yulin approaches",
           "Yulin and Longpo, at the southern tip of Hainan, are home to the PLA Navy's ballistic missile "
           "submarines and the Southern Theatre's carrier. Take the boat within 30 nm of the marked point off "
           "Sanya and keep it there for 18 hours in all within 3 days. Expect patrol aircraft from Lingshui, "
           "corvettes hunting close inshore and a nuclear attack boat on the approaches.", 17.8, 109.6, 30, 18, 3)),
    ("gco_us_kamchatka", "North Pacific, off Kamchatka", ["US"], "sub", "hard", 51.8, 160.5,
     _hold("Watch Avacha Bay",
           "The Pacific Fleet's ballistic missile submarines and its Yasen-class boats sail from Vilyuchinsk "
           "through Avacha Bay into the open Pacific. Take the boat within 30 nm of the bay's mouth and keep it "
           "there for 18 hours in all within 3 days. Expect Il-38N patrol aircraft from Yelizovo and Russian "
           "submarines leaving or coming home.", 52.6, 159.0, 30, 18, 3)),
    ("gco_uk_giuk", "Iceland-Faroes Gap", ["UK"], "tf", "medium", 63.0, -10.5,
     _hold("Close the Iceland-Faroes gap",
           "Northern Fleet submarines and surface groups bound for the Atlantic must cross the gap between "
           "Iceland and the Faroes. Take station within 40 nm of the marked point and keep a ship there for 24 "
           "hours in all within 3 days. Expect submarines first, and long-range bombers from the Kola.",
           63.6, -8.5, 40, 24, 3)),
    ("gco_uk_norwegian_sea", "Norwegian Sea, north of the Lofotens", ["UK"], "sub", "hard", 70.8, 16.5,
     _hold("Shadow the Northern Fleet's way out",
           "Every Northern Fleet submarine bound for the Atlantic passes between the North Cape and Bear Island. "
           "Take the boat within 40 nm of the marked point and keep it there for 24 hours in all within 3 days. "
           "Expect Il-38N and Tu-142 patrol aircraft from the Kola, and Russian attack submarines on the same "
           "errand.", 72.5, 20.0, 40, 24, 3)),
    ("gco_uk_falklands", "South Atlantic, off the Falklands", ["UK"], "tf", "easy", -52.5, -57.0,
     _defend("Guard Mare Harbour",
             "The Falklands garrison depends on Mare Harbour and the airfield at Mount Pleasant, at the far end of "
             "a very long supply line. Keep a ship within 60 nm of Mare Harbour for 12 hours in all within 2 days "
             "and see that it is not attacked. A quiet post: expect at most a submarine sent south from the Black "
             "Sea Fleet's Atlantic patrols.", "satl_falklands_mare_harbour", 60, 12, 2)),
    ("gco_fr_crete", "Libyan Sea, south of Crete", ["France"], "tf", "easy", 34.3, 24.8,
     _defend("Guard Souda Bay",
             "Souda Bay is the coalition's forward anchorage in the eastern Mediterranean, and the Black Sea "
             "Fleet's ships and submarines can reach it through the Aegean. Keep a ship within 60 nm of the "
             "bay for 12 hours in all within 2 days and see that it is not attacked.",
             "med_souda_bay_nsa", 60, 12, 2)),
    ("gco_fr_aegean", "North Aegean, off Lemnos", ["France"], "sub", "hard", 39.0, 25.0,
     _hold("Watch the Dardanelles",
           "The Black Sea Fleet's ships can reach the Mediterranean only through the Bosporus and the "
           "Dardanelles. Take the boat within 30 nm of the Dardanelles' mouth and keep it there for 18 hours in "
           "all within 3 days. Expect Black Sea Fleet frigates and submarines coming out.", 39.7, 25.9, 30, 18, 3)),
    ("gco_fr_djibouti", "Gulf of Aden, off Djibouti", ["France"], "tf", "medium", 11.9, 44.0,
     _defend("Guard Djibouti",
             "France's base at Djibouti watches the Bab el-Mandeb, with the PLA Navy's own support base a few miles "
             "along the coast. Keep a ship within 60 nm of the Heron naval facility for 12 hours in all within 2 "
             "days and see that it is not attacked. Expect PLA Navy escorts from the support base.",
             "hoa_djibouti_fr_ba188_heron", 60, 12, 2)),
    ("gco_jp_tsushima", "Korea Strait, off Tsushima", ["Japan"], "tf", "easy", 34.6, 129.7,
     _hold("Hold the Tsushima Strait",
           "The Pacific Fleet's way south from Vladivostok, and North Korea's from Sinpo, runs through the "
           "Korea Strait either side of Tsushima. Take station within 30 nm of the eastern channel and keep a "
           "ship there for 12 hours in all within 2 days.", 34.2, 129.6, 30, 12, 2)),
    ("gco_jp_senkaku", "East China Sea, off the Senkakus", ["Japan"], "tf", "hard", 25.9, 124.3,
     _hold("Hold the Senkakus",
           "The PLA Navy's Eastern Theatre presses on the Senkaku Islands, and the first shots of a wider war may "
           "be fired here. Take station within 30 nm of the islands and keep a ship there for 24 hours in all "
           "within 2 days. Expect destroyer groups out of Ningbo and fighters from Longtian.",
           25.75, 123.65, 30, 24, 2)),
    ("gco_jp_soya", "Soya Strait, off Wakkanai", ["Japan"], "sub", "medium", 45.3, 141.6,
     _hold("Watch the Soya Strait",
           "The Pacific Fleet's submarines bound for their bastion in the Sea of Okhotsk can go round by the "
           "Kurils or take the short way through the Soya Strait, between Hokkaido and Sakhalin. Take the boat "
           "within 25 nm of the strait and keep it there for 18 hours in all within 3 days. Expect Russian "
           "submarines and the Pacific Fleet's patrol aircraft.", 45.75, 142.0, 25, 18, 3)),
    ("gco_au_lombok", "Bali Sea, north of Lombok", ["Australia"], "tf", "medium", -7.6, 116.0,
     _hold("Watch the Lombok Strait",
           "The deep-water route between the Indian Ocean and the Java Sea runs through the Lombok Strait, and "
           "submarines out of the South China Sea use it to reach Australia's western approaches. Take station "
           "within 30 nm of the strait and keep a ship there for 12 hours in all within 3 days.",
           -8.6, 115.8, 30, 12, 3)),
    ("gco_au_sunda", "Indian Ocean, south of the Sunda Strait", ["Australia"], "sub", "hard", -7.0, 104.8,
     _hold("Watch the Sunda Strait",
           "PLA Navy groups bound for the Indian Ocean can avoid the Malacca Strait by the Sunda Strait, between "
           "Java and Sumatra and past Indonesia's own bases. Take the boat within 25 nm of the strait and keep it "
           "there for 18 hours in all within 3 days. Expect Indonesian patrol craft and PLA Navy escorts.",
           -6.1, 105.7, 25, 18, 3)),
    ("gco_in_arabian", "Arabian Sea, south of Karachi", ["India"], "tf", "medium", 22.0, 66.0,
     _hold("Watch the approaches to Karachi",
           "Pakistan's fleet and its Chinese-built submarines sail from Karachi. Take station within 40 nm of "
           "the marked point south of the port and keep a ship there for 18 hours in all within 3 days. Expect "
           "JF-17s from Masroor and a submarine on patrol off the harbour.", 24.2, 66.5, 40, 18, 3)),
    ("gco_in_makran", "Arabian Sea, off the Makran coast", ["India"], "sub", "hard", 22.8, 62.0,
     _hold("Watch the Makran coast",
           "Pakistan's and Iran's ships pass along the Makran coast between Karachi and Chabahar. Take the boat "
           "within 30 nm of the marked point off Gwatar Bay and keep it there for 18 hours in all within 3 days. "
           "Expect Iranian patrol craft from Chabahar and Konarak, and Pakistani aircraft from Masroor.",
           24.9, 61.5, 30, 18, 3)),
    ("gco_in_nicobars", "Andaman Sea, off the Nicobars", ["India"], "tf", "medium", 8.5, 94.2,
     _hold("Hold the Six Degree Channel",
           "Every PLA Navy group bound for the Indian Ocean from the Malacca Strait passes through the Six Degree "
           "Channel, between Great Nicobar and Sumatra. Take station within 40 nm of the marked point and keep a "
           "ship there for 24 hours in all within 3 days. Expect PLA Navy destroyers and a submarine; patrol "
           "aircraft from INS Utkrosh at Port Blair can support you.", 6.0, 94.4, 40, 24, 3)),
    ("gco_it_taranto", "Gulf of Taranto", ["Italy"], "tf", "easy", 39.7, 17.4,
     _defend("Guard Taranto",
             "Taranto is the Marina Militare's main base, and Russian submarines from Tartus and Tobruk can reach "
             "the Ionian Sea in days. Keep a ship within 60 nm of Taranto for 12 hours in all within 2 days and see "
             "that the base is not attacked.", "home_ita_taranto", 60, 12, 2)),
    ("gco_it_sicily", "Strait of Sicily, south of Pantelleria", ["Italy"], "tf", "medium", 36.3, 12.4,
     _hold("Hold the Sicilian Narrows",
           "The Russian expeditionary air groups in Libya and the ships using Tobruk can close the narrows between "
           "Sicily and Tunisia to our convoys. Take station within 40 nm of the marked point near Lampedusa and "
           "keep a ship there for 18 hours in all within 3 days. Expect strike aircraft from Al-Jufra and "
           "Al-Khadim, and a submarine.", 35.8, 12.9, 40, 18, 3)),
    ("gco_es_gibraltar", "Alboran Sea, east of Gibraltar", ["Spain"], "tf", "medium", 36.0, -4.5,
     _hold("Hold the Strait of Gibraltar",
           "Russian submarines moving between the Atlantic and their Mediterranean squadron must pass the Strait "
           "of Gibraltar. Take station within 25 nm of the strait and keep a ship there for 18 hours in all within "
           "2 days. Expect submarines first: a ship with a good sonar and a helicopter earns her keep here.",
           35.95, -5.5, 25, 18, 2)),
    ("gco_de_baltic", "Baltic Sea, east of Bornholm", ["Germany"], "tf", "medium", 55.2, 16.0,
     _hold("Watch the Baltiysk approaches",
           "The Baltic Fleet sails from Baltiysk under the cover of Kaliningrad's fighters and coastal missiles. "
           "Take station within 40 nm of the marked point in the Gulf of Gdansk and keep a ship there for 18 hours "
           "in all within 2 days. Expect fighters from Chkalovsk and missile corvettes out of Baltiysk.",
           55.3, 18.6, 40, 18, 2)),
    ("gco_de_finland", "Gulf of Finland, off Tallinn", ["Germany"], "sub", "hard", 59.6, 24.5,
     _hold("Watch the Gulf of Finland",
           "Russia's ships at Kronstadt and the yards at St Petersburg reach the Baltic only through the Gulf of "
           "Finland, narrow and shallow. Take the boat within 30 nm of the marked point and keep it there for 18 "
           "hours in all within 3 days. Expect patrol ships from Kronstadt in crowded, shallow water.",
           59.95, 26.8, 30, 18, 3)),
    ("gco_nl_evenes", "Norwegian Sea, off Andoya", ["Netherlands"], "tf", "medium", 69.3, 15.2,
     _defend("Guard Evenes",
             "Evenes is NATO's air station in northern Norway: its P-8s and fighters watch the Northern Fleet's "
             "way into the Norwegian Sea. Keep a ship within 60 nm of Evenes for 12 hours in all within 2 days and "
             "see that it is not attacked. Expect Russian submarines and long-range bombers from the Kola.",
             "hn_evenes_air_station", 60, 12, 2)),
    ("gco_no_finnmark", "Finnmark coast, off Hammerfest", ["Norway"], "tf", "hard", 70.9, 23.0,
     _hold("Watch the North Cape",
           "Norway's coast is the western flank of the Northern Fleet's bastion. Take station within 30 nm of the "
           "marked point off the North Cape and keep a ship there for 18 hours in all within 2 days, close under "
           "the coast where small ships can hide among the islands. Expect Northern Fleet surface groups, "
           "submarines and strike aircraft from the Kola.", 71.3, 25.6, 30, 18, 2)),
    ("gco_kr_yellow_sea", "Yellow Sea, off Baengnyeong", ["South_Korea"], "tf", "hard", 37.2, 124.4,
     _hold("Hold the Northern Limit Line",
           "Baengnyeong Island lies just south of the Northern Limit Line, within sight of North Korea's coast "
           "and in the path of the PLA Navy's Northern Theatre fleet. Take station within 30 nm of the marked "
           "point and keep a ship there for 24 hours in all within 2 days. Expect fast attack craft and "
           "submarines from Nampo and destroyer groups out of Qingdao.", 37.7, 124.4, 30, 24, 2)),
    ("gco_kr_east_sea", "East Sea, off Ulleungdo", ["South_Korea"], "tf", "medium", 37.3, 130.6,
     _hold("Watch Sinpo",
           "North Korea's missile submarines sail from Sinpo on its east coast. Take station within 40 nm of the "
           "marked point off the North Korean coast and keep a ship there for 18 hours in all within 3 days. "
           "Expect submarines, and aircraft from Orang.", 39.6, 129.0, 40, 18, 3)),
    ("gco_ph_ayungin", "West Philippine Sea, off Palawan", ["Philippines"], "tf", "hard", 9.6, 117.0,
     _hold("Hold Second Thomas Shoal",
           "The marines aboard BRP Sierra Madre on Second Thomas Shoal live on supply runs that Chinese ships "
           "from Mischief Reef try to block. Take station within 30 nm of the shoal and keep a ship there for 24 "
           "hours in all within 3 days. Expect PLA Navy ships from Mischief Reef and fighters from Fiery Cross.",
           9.7, 115.9, 30, 24, 3)),
    ("gco_th_ream", "Gulf of Thailand, off Sattahip", ["Thailand"], "tf", "medium", 12.0, 101.2,
     _hold("Watch Ream",
           "Ream, in Cambodia, is a PLA Navy support base on the Gulf of Thailand, a day's steaming from "
           "Sattahip. Take station within 40 nm of the marked point off the Cambodian coast and keep a ship there "
           "for 18 hours in all within 3 days. Expect PLA Navy corvettes and frigates using Ream.",
           10.3, 102.9, 40, 18, 3)),
    ("gco_sg_strait", "South China Sea, off the Singapore Strait", ["Singapore"], "tf", "medium", 2.2, 104.9,
     _hold("Keep the Singapore Strait open",
           "Most of the oil and trade bound for Japan, Korea and Taiwan passes the Singapore Strait. PLA Navy "
           "groups from Hainan and Ream and Indonesian ships from the Natunas can close its eastern approach. "
           "Take station within 40 nm of the marked point and keep a ship there for 24 hours in all within 3 "
           "days. Expect frigates, a submarine and strike aircraft from Natuna.", 2.4, 105.3, 40, 24, 3)),
    ("gco_gr_kythira", "Sea of Crete, north of Souda Bay", ["Greece"], "tf", "medium", 35.9, 24.3,
     _hold("Hold the Kythira Channel",
           "Black Sea Fleet ships and submarines bound for Tartus and Tobruk leave the Aegean between Kythira "
           "and Crete. Take station within 30 nm of the marked point and keep a ship there for 18 hours in all "
           "within 3 days. Expect frigates and a submarine; the F-16s at Araxos can support you.",
           35.7, 23.3, 30, 18, 3)),
    ("gco_tr_bosporus", "Black Sea, off the Bosporus", ["Turkey"], "tf", "medium", 41.6, 29.3,
     _hold("Hold the Bosporus approach",
           "Every Black Sea Fleet ship bound for the Mediterranean must come to the Bosporus. Take station within "
           "30 nm of the marked point and keep a ship there for 18 hours in all within 3 days. Expect the "
           "Novorossiysk frigates and their Kalibr missiles, and submarines.", 41.7, 29.6, 30, 18, 3)),

    ("gco_ru_bear_gap", "Barents Sea, west of the Kola", ["Russia"], "tf", "medium", 71.5, 27.0,
     _hold("Cover the Bear Gap",
           "The Northern Fleet's bastion begins at the gap between the North Cape and Bear Island. Take station "
           "within 40 nm of the marked point and keep a ship there for 24 hours in all within 2 days, so that "
           "no NATO submarine or surface group enters the Barents Sea unseen.", 73.0, 20.0, 40, 24, 2)),
    ("gco_ru_north_channel", "North Atlantic, west of the Hebrides", ["Russia"], "sub", "hard", 58.5, -11.0,
     _hold("Watch the North Channel",
           "The Royal Navy's submarines and the convoys for the Clyde pass through the North Channel between "
           "Scotland and Ireland. Take the boat within 30 nm of the marked point and keep it there for 18 hours "
           "in all within 3 days. Expect P-8s from Lossiemouth and frigates out of Faslane.",
           55.6, -6.4, 30, 18, 3)),
    ("gco_ru_vladivostok", "Peter the Great Gulf", ["Russia"], "tf", "easy", 42.6, 132.2,
     _defend("Guard Vladivostok",
             "The Pacific Fleet's main base must not be caught in harbour. Keep a ship within 60 nm of "
             "Vladivostok for 12 hours in all within 2 days and see that it is not attacked.",
             "home_rus_vladivostok", 60, 12, 2)),
    ("gco_ru_gotland", "Baltic Sea, east of Gotland", ["Russia"], "tf", "medium", 56.0, 19.5,
     _hold("Hold the Gotland gap",
           "Gotland sits in the middle of the Baltic, and whoever holds the water round it can close the sea to "
           "the other's shipping. Take station within 40 nm of the marked point east of the island and keep a "
           "ship there for 18 hours in all within 2 days. Expect Swedish and German ships, and NATO fighters from "
           "Poland and Denmark.", 57.0, 19.6, 40, 18, 2)),
    ("gco_ru_tartus", "Eastern Mediterranean, off Tartus", ["Russia"], "tf", "medium", 34.8, 35.2,
     _defend("Guard Tartus",
             "Tartus is the Mediterranean squadron's only port east of Tobruk. Keep a ship within 60 nm of it for "
             "12 hours in all within 2 days and see that it is not attacked. Expect the US 6th Fleet out of Souda "
             "Bay and fighters from RAF Akrotiri.", "reg_rus_tartus", 60, 12, 2)),
    ("gco_ru_bosporus", "Black Sea, off the Bosporus", ["Russia"], "sub", "hard", 42.4, 30.5,
     _hold("Watch the Bosporus",
           "Every NATO ship bound into the Black Sea, and every Turkish ship leaving Golcuk for it, passes through "
           "the Bosporus. Take the boat within 30 nm of the strait's northern mouth and keep it there for 18 "
           "hours in all within 3 days. Expect Turkish ships and patrol aircraft.", 41.4, 29.3, 30, 18, 3)),
    ("gco_ru_norfolk", "Western Atlantic, off Norfolk", ["Russia"], "sub", "hard", 35.0, -71.0,
     _hold("Watch Hampton Roads",
           "The US 2nd Fleet's carriers and destroyers sail from Norfolk through the mouth of Chesapeake Bay. "
           "Take the boat within 40 nm of the marked point off the bay and keep it there for 18 hours in all "
           "within 3 days. Expect P-8As from Jacksonville, destroyers out of Norfolk and American attack "
           "submarines.", 36.9, -75.4, 40, 18, 3)),
    ("gco_cn_scarborough", "South China Sea, east of the Paracels", ["China"], "tf", "medium", 16.5, 114.5,
     _hold("Hold Scarborough Shoal",
           "Scarborough Shoal guards the eastern approach to the South China Sea from Subic Bay and the "
           "Philippine Sea. Take station within 40 nm of the shoal and keep a ship there for 24 hours in all "
           "within 3 days. Expect the US 7th Fleet out of Subic and Guam.", 15.2, 117.8, 40, 24, 3)),
    ("gco_cn_taiwan", "Taiwan Strait, off Pingtan", ["China"], "tf", "hard", 25.3, 120.2,
     _hold("Close the Taiwan Strait",
           "Close the Taiwan Strait to the coalition's ships. Take station within 30 nm of the marked point "
           "in mid-strait and keep a ship there for 24 hours in all within 2 days. Expect anti-ship missiles "
           "from Taiwan's coast and fighters from both sides of the strait.", 24.6, 119.8, 30, 24, 2)),
    ("gco_cn_miyako", "East China Sea, north of the Miyako Strait", ["China"], "sub", "hard", 25.8, 125.0,
     _hold("Watch the Miyako Strait",
           "The Miyako Strait between Okinawa and Miyako-jima is the fleet's way into the Pacific, and the "
           "JMSDF watches it. Take the boat within 30 nm of the strait and keep it there for 18 hours in all "
           "within 3 days.", 24.9, 125.6, 30, 18, 3)),
    ("gco_cn_qingdao", "Yellow Sea, off Qingdao", ["China"], "tf", "easy", 35.6, 121.2,
     _defend("Guard Qingdao",
             "Qingdao is the Northern Theatre Navy's headquarters and the home of its carrier group. Keep a ship "
             "within 60 nm of it for 12 hours in all within 2 days and see that it is not attacked. Expect South "
             "Korean and American submarines, and aircraft from Osan and Kunsan.", "home_chn_qingdao", 60, 12, 2)),
    ("gco_cn_bashi", "Bashi Channel, south of Taiwan", ["China"], "sub", "hard", 20.5, 119.8,
     _hold("Close the Bashi Channel",
           "The Bashi Channel, between Taiwan and the Batanes, is the coalition's short way from the South China "
           "Sea into the Philippine Sea. Take the boat within 30 nm of the channel and keep it there for 18 hours "
           "in all within 3 days. Expect P-8As and destroyers, and Taiwanese patrols.", 21.3, 121.0, 30, 18, 3)),
    ("gco_cn_guam", "Philippine Sea, west of Guam", ["China"], "sub", "hard", 14.5, 140.5,
     _hold("Watch Apra Harbor",
           "Guam is where the Americans gather for any move west: submarines and tankers at Apra Harbor, bombers "
           "at Andersen. Take the boat within 40 nm of the marked point off Apra Harbor and keep it there for 18 "
           "hours in all within 3 days. Expect P-8As and American attack submarines.", 13.5, 144.3, 40, 18, 3)),
    ("gco_cn_djibouti", "Gulf of Aden, off Djibouti", ["China"], "tf", "medium", 11.9, 44.6,
     _defend("Guard the Djibouti support base",
             "The PLA Navy's support base at Djibouti keeps its escort groups in the Indian Ocean going, with "
             "French, American, Italian and Japanese bases a few miles away. Keep a ship within 60 nm of the base "
             "for 12 hours in all within 2 days and see that it is not attacked. Expect French and American ships, "
             "and aircraft from Camp Lemonnier.", "hoa_djibouti_pla_support_base", 60, 12, 2)),
    ("gco_ir_hormuz", "Strait of Hormuz, off Bandar Abbas", ["Iran"], "tf", "medium", 26.9, 56.3,
     _hold("Hold the Strait of Hormuz",
           "The coalition's ships in the Gulf leave and supply it through the Strait of Hormuz. Take station "
           "within 20 nm of the narrows and keep a ship there for 18 hours in all within 2 days. Expect the US "
           "5th Fleet out of Bahrain.", 26.5, 56.4, 20, 18, 2)),
    ("gco_ir_bushehr", "Persian Gulf, off Bushehr", ["Iran"], "tf", "easy", 28.6, 50.3,
     _defend("Guard Bushehr",
             "Bushehr is the navy's base in the northern Gulf, opposite the US 5th Fleet's headquarters in Bahrain. "
             "Keep a ship within 60 nm of it for 12 hours in all within 2 days and see that it is not attacked. "
             "Expect American destroyers, and aircraft from Bahrain and Al Udeid.", "home_irn_bushehr_naval",
             60, 12, 2)),
    ("gco_pk_karachi", "Arabian Sea, off Karachi", ["Pakistan"], "tf", "easy", 24.4, 66.6,
     _defend("Guard Karachi",
             "Karachi is the navy's only main base, and India's Western Fleet is a day's steaming away at Mumbai. "
             "Keep a ship within 60 nm of Karachi for 12 hours in all within 2 days and see that it is not "
             "attacked. Expect Indian destroyers and aircraft.", "home_pak_karachi", 60, 12, 2)),
    ("gco_pk_mumbai", "Arabian Sea, off Mumbai", ["Pakistan"], "sub", "hard", 17.8, 70.8,
     _hold("Watch Mumbai",
           "India's Western Fleet sails from Mumbai. Take the boat within 30 nm of the marked point off the "
           "harbour and keep it there for 18 hours in all within 3 days. Expect Indian destroyers, helicopters "
           "and patrol aircraft.", 18.8, 72.4, 30, 18, 3)),
    ("gco_id_surabaya", "Java Sea, off Surabaya", ["Indonesia"], "tf", "easy", -6.5, 112.8,
     _defend("Guard Surabaya",
             "Surabaya is the home of Indonesia's eastern fleet and its submarines. Keep a ship within 60 nm of it "
             "for 12 hours in all within 2 days and see that it is not attacked. Expect Australian submarines "
             "through the Lombok Strait and aircraft from Darwin.", "home_idn_surabaya", 60, 12, 2)),
]


# Naval base starts: (id, name, nations, difficulty, lat, lon, port, title, briefing).
# Dynamic Campaign Mod knows no start of the kind and refuses a "base" on a start
# at sea, so each is a task force start off its port, with "_navbase_" in its id
# and a first order that guards that port. The SEST runtime reads both and puts
# the port under the player's command (runtime/WorldBaseAccess.cs); without it
# the start plays as the task force start it is.
NAVAL_STARTS = [
    ("gco_us_navbase_souda", "Souda Bay naval base", ["US"], "medium", 35.7, 24.2, "med_souda_bay_nsa",
     "Guard Souda Bay",
     "Souda Bay on Crete is the 6th Fleet's forward base in the eastern Mediterranean, and you command it and the "
     "ships that work from it. Keep a ship within 60 nm of the base for 12 hours in all within 2 days and see that "
     "it is not attacked. Expect Russian submarines from Tartus and Tobruk, and aircraft from Libya."),
    ("gco_us_navbase_yokosuka", "Yokosuka naval base", ["US"], "medium", 34.9, 139.6, "wpac_yokosuka_naval_base",
     "Guard Yokosuka",
     "Yokosuka is the 7th Fleet's main base and the home of its forward carrier, and you command it and the ships "
     "that work from it. Keep a ship within 60 nm of the base for 12 hours in all within 2 days and see that it is "
     "not attacked. Expect submarines off Sagami Bay and long-range bombers."),
    ("gco_uk_navbase_clyde", "Clyde naval base (Faslane)", ["UK"], "easy", 55.4, -5.1, "home_uk_faslane",
     "Guard the Clyde",
     "Faslane on the Clyde is the home of the Royal Navy's submarines, and you command it and the ships that work "
     "from it. Keep a ship within 60 nm of the base for 12 hours in all within 2 days and see that it is not "
     "attacked. Expect Northern Fleet submarines in the North Channel."),
    ("gco_jp_navbase_kure", "Kure naval base", ["Japan"], "medium", 33.7, 132.3, "home_jpn_kure",
     "Guard Kure",
     "Kure, on the Inland Sea, is the JMSDF's base for its largest ships and its submarines, and you command it and "
     "the ships that work from it. Keep a ship within 60 nm of the base for 12 hours in all within 2 days and see "
     "that it is not attacked. Expect submarines in the Bungo Channel, and missiles and aircraft from the west."),
    ("gco_ru_navbase_severomorsk", "Severomorsk naval base", ["Russia"], "easy", 69.5, 33.7, "home_rus_severomorsk",
     "Guard Severomorsk",
     "Severomorsk is the Northern Fleet's main base, and you command it and the ships that work from it. Keep a "
     "ship within 60 nm of the base for 12 hours in all within 2 days and see that it is not attacked. Expect NATO "
     "submarines off the Kola inlet and cruise missiles."),
    ("gco_cn_navbase_qingdao", "Qingdao naval base", ["China"], "medium", 35.8, 120.9, "home_chn_qingdao",
     "Guard Qingdao's harbour",
     "Qingdao is the Northern Theatre Navy's main base, and you command it and the ships that work from it. Keep a "
     "ship within 60 nm of the base for 12 hours in all within 2 days and see that it is not attacked. Expect South "
     "Korean and American submarines, and aircraft from Osan and Kunsan."),
    ("gco_cn_navbase_yulin", "Yulin naval base (Hainan)", ["China"], "medium", 17.9, 109.6, "chn_hainan_yulin_naval_base",
     "Guard Yulin",
     "Yulin on Hainan is the Southern Theatre Navy's base for its submarines and carriers, and you command it and "
     "the ships that work from it. Keep a ship within 60 nm of the base for 12 hours in all within 2 days and see "
     "that it is not attacked. Expect American submarines and carrier aircraft."),
    ("gco_ir_navbase_bandar_abbas", "Bandar Abbas naval base", ["Iran"], "hard", 26.9, 56.2, "home_irn_bandar_abbas",
     "Guard Bandar Abbas",
     "Bandar Abbas on the Strait of Hormuz is the navy's main base, and you command it and the ships that work from "
     "it. Keep a ship within 60 nm of the base for 12 hours in all within 2 days and see that it is not attacked. "
     "Expect the US 5th Fleet out of Bahrain and aircraft from Al Dhafra."),
]


# Air base starts (DCM 1.0.5): (id, name, nations, difficulty, field, first order).
# The field is an air base of the nations' side; the start takes its place.
AIR_STARTS = [
    ("gco_us_sigonella", "Naval Air Station Sigonella", ["US"], "medium", "med_sigonella_nas_sigonella",
     _cover("Cover the central Mediterranean lane",
            "Sigonella's patrol aircraft watch the lanes that supply the 6th Fleet across the central "
            "Mediterranean, within reach of the Russian expeditionary air groups in Libya. Keep aircraft over our "
            "nearest lane for 12 hours in all within 2 days. Expect Russian submarines from Tartus and Tobruk, and "
            "fighters from Al-Jufra.", 400, 12, 2)),
    ("gco_us_kadena", "Kadena Air Base", ["US"], "hard", "ops_usa_kadena",
     _cover("Cover the Okinawa lane",
            "Kadena sits inside the PLA's missile umbrella, and the lane that supplies Okinawa from Japan runs "
            "past the Miyako Strait. Keep aircraft over our nearest lane for 12 hours in all within 2 days. Expect "
            "fighters from Longtian and Zhangzhou, H-6 bombers and raids on the field.", 400, 12, 2)),
    ("gco_jp_naha", "JMSDF Naha Air Base", ["Japan"], "medium", "jpn_okinawa_naha",
     _cover("Cover the Nansei lane",
            "Naha is the JMSDF's patrol base for the Nansei islands, and the lane south from Kyushu to Okinawa is "
            "the one the PLA Navy would cut first. Keep aircraft over our nearest lane for 12 hours in all within "
            "2 days. Expect fighters from the mainland and surface groups coming through the Miyako Strait.",
            400, 12, 2)),
    ("gco_au_darwin", "RAAF Base Darwin", ["Australia"], "medium", "ops_aus_darwin",
     _cover("Cover the Timor Sea lane",
            "Darwin is Australia's northern door, and the lane that supplies it crosses the Timor and Arafura Seas "
            "within reach of Indonesia's bases. Keep aircraft over our nearest lane for 12 hours in all within 2 "
            "days. Expect submarines out of Surabaya and aircraft from Sultan Hasanuddin.", 400, 12, 2)),
    ("gco_de_nordholz", "Nordholz Naval Air Base", ["Germany"], "medium", "ops_deu_nordholz",
     _cover("Cover the German Bight lane",
            "Nordholz, near Cuxhaven, is the German Navy's air base: Marinefliegergeschwader 3's Poseidons and "
            "Marinefliegergeschwader 5's NH90s fly from it. Russian submarines threaten the lanes that supply "
            "Wilhelmshaven. Keep patrol aircraft over our nearest lane for 12 hours in all within 2 days: take at "
            "least one squadron of P-8As, for helicopters and Eurofighters cannot do it.", 400, 12, 2)),
    ("gco_ru_severomorsk", "Severomorsk-3", ["Russia"], "medium", "home_rus_severomorsk3",
     _cover("Cover the Kola lane",
            "The Northern Fleet's own lane along the Kola coast feeds Severomorsk and the submarine bases, and NATO "
            "submarines will go for it. Keep aircraft over our nearest lane for 12 hours in all within 2 days. "
            "Expect submarines, and fighters from Norway if you stray west.", 400, 12, 2)),
    ("gco_cn_woody_island", "Woody Island (Paracels)", ["China"], "medium", "home_chn_woody_island",
     _cover("Cover the Paracels lane",
            "Woody Island's airfield covers the lane from Hainan to the Spratly reefs. Keep aircraft over our "
            "nearest lane for 12 hours in all within 2 days. Expect American carrier aircraft and P-8As.",
            400, 12, 2)),
    ("gco_ir_bandar_abbas", "Bandar Abbas Air Base", ["Iran"], "hard", "ops_irn_bandar_abbas_air",
     _cover("Cover the Hormuz lane",
            "Bandar Abbas covers the navy's own lane along the Strait of Hormuz to Jask and Chabahar. Keep aircraft "
            "over our nearest lane for 12 hours in all within 2 days. Expect American fighters from the carriers "
            "in the Arabian Sea and from Al Dhafra.", 300, 12, 2)),
]


def _poly(rect):
    s, n, w, e = rect
    return [[n, w], [n, e], [s, e], [s, w]]


def regions_file(regions=None, name="World", comment=None):
    return {
        "_comment": comment or ("Global Command Operations' sea regions for Dynamic Campaign Mod 1.0.4, the same "
                                "for both sides; built by integration/world-sandbox/command_structure.py. "
                                "Rectangles in the campaign's continuous longitude (-100 to 258)."),
        "name": name,
        "regions": [{"id": rid, "name": rname, "areas": [_poly(r) for r in rects]}
                    for rid, (rname, rects) in (REGIONS if regions is None else regions).items()],
    }


def fleets():
    out = []
    for fid, name, navy, side, base, depot, regions in FLEETS:
        f = {"id": fid, "name": name}
        if navy:
            f["navy"] = navy
        f.update(side=side, base=base, depot=depot, regions=list(regions))
        out.append(f)
    return out


def career_starts():
    starts = [{"id": sid, "name": name, "nations": list(nations), "kind": kind, "difficulty": diff,
               "lat": lat, "lon": lon, "firstOrder": dict(order)}
              for sid, name, nations, kind, diff, lat, lon, order in CAREER_STARTS]
    starts += [{"id": sid, "name": name, "nations": list(nations), "kind": "tf", "difficulty": diff,
                "lat": lat, "lon": lon, "firstOrder": _defend(title, briefing, port, 60, 12, 2)}
               for sid, name, nations, diff, lat, lon, port, title, briefing in NAVAL_STARTS]
    starts += [{"id": sid, "name": name, "nations": list(nations), "kind": "air", "difficulty": diff,
                "base": field, "firstOrder": dict(order)}
               for sid, name, nations, diff, field, order in AIR_STARTS]
    return {"budget": CAREER_BUDGET, "subsMost": CAREER_SUBS_MOST, "starts": starts}


def apply(world):
    """Add the command structure to the modernised world (in place)."""
    world["seaRegions"] = REGIONS_FILE
    world["fleets"] = fleets()
    world["careerStarts"] = career_starts()
    import build_dynamic_campaign       # the campaign checker's land mask
    check(world, is_water=build_dynamic_campaign.is_water)
    return world


def _inside(rect, lat, lon):
    s, n, w, e = rect
    return s <= lat < n and w <= lon < e


def region_of(lat, lon, regions=None):
    regions = REGIONS if regions is None else regions
    return [rid for rid, (_n, rects) in regions.items() if any(_inside(r, lat, lon) for r in rects)]


def check(world, is_water=None, step=1.0, regions=None, bounds=None, inland=None,
          label="GCO command structure"):
    """DCM 1.0.4's own rules for these fields, plus SEST's coverage proof.
    Raises ValueError with every problem found. GCO's regions, bounds and
    inland seas by default; a smaller campaign built from GCO passes its own."""
    regions = REGIONS if regions is None else regions
    lat_min, lat_max, lon_min, lon_max = (LAT_MIN, LAT_MAX, LON_MIN, LON_MAX) if bounds is None else bounds
    inland = INLAND if inland is None else inland
    bad = []
    bases = {b["id"]: b for b in world["bases"]}
    sides = {s["id"]: s for s in world["sides"]}
    playable = {n for s in world["sides"] if not s.get("aiOnly") and not s.get("comingSoon") for n in s["nations"]}
    for rid, (_name, rects) in regions.items():
        for s, n, w, e in rects:
            if not (lat_min <= s < n <= lat_max and lon_min <= w < e <= lon_max):
                bad.append(f"region {rid}: rectangle {(s, n, w, e)} outside the campaign bounds")
    # No two rectangles overlap.
    flat = [(rid, r) for rid, (_n, rects) in regions.items() for r in rects]
    for i, (a, ra) in enumerate(flat):
        for b, rb in flat[i + 1:]:
            if ra[0] < rb[1] and rb[0] < ra[1] and ra[2] < rb[3] and rb[2] < ra[3]:
                bad.append(f"regions {a} and {b} overlap")
    b = world["bounds"]
    if (b["latMin"], b["latMax"], b["lonMin"], b["lonMax"]) != (lat_min, lat_max, lon_min, lon_max):
        bad.append(f"campaign bounds {b} are not the regions' {lat_min, lat_max, lon_min, lon_max}")
    ids = set()
    for f in world["fleets"]:
        if f["id"] in ids:
            bad.append(f"fleet id {f['id']} is used twice")
        ids.add(f["id"])
        for key in ("base", "depot"):
            x = bases.get(f[key])
            if x is None:
                bad.append(f"fleet {f['id']}: unknown {key} {f[key]}")
            elif x["side"] != f["side"]:
                bad.append(f"fleet {f['id']}: {key} {f[key]} is on another side")
            elif key == "depot" and not x.get("depot"):
                bad.append(f"fleet {f['id']}: {f[key]} is not a depot")
        if f["side"] not in sides:
            bad.append(f"fleet {f['id']}: unknown side {f['side']}")
        for r in f["regions"]:
            if r not in regions:
                bad.append(f"fleet {f['id']}: unknown sea region {r}")
    for side in sides:
        held = [r for f in world["fleets"] if f["side"] == side for r in f["regions"]]
        for rid in regions:
            if held.count(rid) != 1:
                bad.append(f"sea region {rid} is in {held.count(rid)} fleets of {side}; DCM needs exactly one")
    cs = world["careerStarts"]
    if not 1 <= cs["subsMost"] <= 3 or cs["budget"] <= 0:
        bad.append("careerStarts: budget above 0 and subsMost 1 to 3")
    seen = set()
    for s in cs["starts"]:
        if s["id"] in seen:
            bad.append(f"career start {s['id']} is used twice")
        seen.add(s["id"])
        if not set(s["nations"]) <= playable:
            bad.append(f"career start {s['id']}: {s['nations']} not all nations of a playable side")
        if s["kind"] not in ("tf", "sub", "air") or s["difficulty"] not in ("easy", "medium", "hard"):
            bad.append(f"career start {s['id']}: kind tf, sub or air, difficulty easy, medium or hard")
        o = s["firstOrder"]
        side = next((sd["id"] for sd in world["sides"] if s["nations"][0] in sd["nations"]), None)
        if s["kind"] == "air":
            # DCM 1.0.5 CampaignDefinition.ValidateCareerStarts: an air start names
            # an airfield of its side and takes its place: no lat/lon.
            x = bases.get(s.get("base"))
            if x is None or x["kind"] != "AirBase" or x["side"] != side:
                bad.append(f"career start {s['id']}: an air start's base must be an air base of {side}")
            if "lat" in s or "lon" in s:
                bad.append(f"career start {s['id']}: an air start takes its base's place, no lat/lon")
            if o["kind"] != "coverLane":
                bad.append(f"career start {s['id']}: an air start's first order covers a lane")
            points = []
        else:
            if "base" in s:
                bad.append(f"career start {s['id']}: a start at sea names no base")
            points = [(s["lat"], s["lon"])]
        points += [(o["lat"], o["lon"])] if "lat" in o else []
        for lat, lon in points:
            if not (b["latMin"] <= lat <= b["latMax"] and b["lonMin"] <= lon <= b["lonMax"]):
                bad.append(f"career start {s['id']}: {lat}, {lon} outside the bounds")
            elif is_water and is_water(lat, lon) is False:
                bad.append(f"career start {s['id']}: {lat}, {lon} is land")
        if "_navbase_" in s["id"] and (s["kind"] != "tf" or o["kind"] != "defend" or bases.get(o["base"], {}).get("kind") != "NavalBase"
                                       or bases[o["base"]]["nation"] not in s["nations"]):
            bad.append(f"career start {s['id']}: a naval base start is a task force start that guards a naval base of its nation")
        if o["kind"] == "defend":
            x = bases.get(o["base"])
            if x is None or x["side"] != side:
                bad.append(f"career start {s['id']}: defend base {o['base']} is not its side's")
        if o["kind"] not in ("hold", "intercept", "defend", "coverLane") or not o["title"] or not o["briefing"] \
                or o["days"] <= 0:
            bad.append(f"career start {s['id']}: first order needs a known kind, a title, a briefing and days")
    if is_water:
        lat = lat_min + step / 2
        while lat < lat_max:
            lon = lon_min + step / 2
            while lon < lon_max:
                if is_water(lat, lon) and len(region_of(lat, lon, regions)) != 1:
                    wrapped = ((lon + 180) % 360) - 180
                    if not any(s <= lat <= n and w <= wrapped <= e for _nm, s, n, w, e in inland):
                        bad.append(f"water at {lat}, {lon} is in {len(region_of(lat, lon, regions))} regions")
                lon += step
            lat += step
    if bad:
        raise ValueError(label + ":\n  " + "\n  ".join(bad))
