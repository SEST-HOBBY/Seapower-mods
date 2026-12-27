"""New loadouts for European aircraft, read by review_data.LOADOUTS (same recipe
format). Fits of GCO's own-flag aircraft are in world-sandbox/own_aircraft_europe.py."""

TORNADO_WIKI = ("Panavia Tornado (Wikipedia): Italy's 2002 upgrade contract added Storm Shadow, JDAM and Paveway III",
                "https://en.wikipedia.org/wiki/Panavia_Tornado")
SHADOW_WIKI = ("Storm Shadow (Wikipedia): Italian Tornados fired 20 to 30 of them over Libya in 2011",
               "https://en.wikipedia.org/wiki/Storm_Shadow")

LOADOUTS_EUROPE = [
    dict(aircraft="am_tornado_ids_95", key="MNO_EU_TornadoShadow", name="Strike Storm Shadow×2",
         base="AntiShip", year=2004,
         # A Storm Shadow is deeper than the Kormoran whose station it takes.
         racks={(1, "Shadow"): "0,-0.0007,0"},
         set={(1, 25): "eu_scalp-eg|Shadow", (1, 26): "eu_scalp-eg|Shadow"},
         why="Two Storm Shadows under the fuselage, where the Kormorans hang, with the wing "
             "tanks, Sidewinders and countermeasure pods of the AntiShip fit.",
         sources=[TORNADO_WIKI, SHADOW_WIKI]),
]
