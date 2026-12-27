"""New loadouts for European aircraft, read by review_data.LOADOUTS (same recipe
format). Fits of GCO's own-flag aircraft are in world-sandbox/own_aircraft_europe.py."""

TORNADO_WIKI = ("Panavia Tornado (Wikipedia): Italy's 2002 upgrade contract added Storm Shadow, JDAM and Paveway III",
                "https://en.wikipedia.org/wiki/Panavia_Tornado")
SHADOW_WIKI = ("Storm Shadow (Wikipedia): Italian Tornados fired 20 to 30 of them over Libya in 2011",
               "https://en.wikipedia.org/wiki/Storm_Shadow")

SLAMER_TR = ("Zona Militar, 26 Mar 2025: the AGM-84K-1 SLAM-ER equips the Turkish Air Force's F-16s",
             "https://www.zona-militar.com/en/2025/03/26/a-turkish-air-force-f-16-fighter-jet-carried-out-the-first-"
             "launch-of-the-new-som-j-anti-ship-missile-developed-by-roketsan/")
SLAMER_TR_LIST = ("List of equipment of the Turkish Air Force (Wikipedia): 48 SLAM-ER",
                  "https://en.wikipedia.org/wiki/List_of_equipment_of_the_Turkish_Air_Force")

LOADOUTS_EUROPE = [
    dict(aircraft="tuaf_f-16c", key="MNO_EU_F16TR_SLAMER", name="Strike SLAM-ER×2",
         base="AntiShip",
         set={(1, 9): "mno_agm-84h|Harpoon", (1, 10): "mno_agm-84h|Harpoon"},
         why="In service. Two SLAM-ER where the Harpoons hang, with the tanks and missiles of the AntiShip fit.",
         sources=[SLAMER_TR, SLAMER_TR_LIST]),
    dict(aircraft="am_tornado_ids_95", key="MNO_EU_TornadoShadow", name="Strike Storm Shadow×2",
         base="AntiShip", year=2004,
         # A Storm Shadow is deeper than the Kormoran whose station it takes.
         racks={(1, "Shadow"): "0,-0.0007,0"},
         set={(1, 25): "eu_scalp-eg|Shadow", (1, 26): "eu_scalp-eg|Shadow"},
         why="Two Storm Shadows under the fuselage, where the Kormorans hang, with the wing "
             "tanks, Sidewinders and countermeasure pods of the AntiShip fit.",
         sources=[TORNADO_WIKI, SHADOW_WIKI]),
]
