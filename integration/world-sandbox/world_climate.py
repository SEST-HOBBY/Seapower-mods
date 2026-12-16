#!/usr/bin/env python3
"""World weather for Global Command Operations (GCO): sest-climate.json.

Dynamic Campaign Mod (1.0.4 and 1.0.5) has two weather theatres, "pacific"
(Western Pacific, 15 climate regions, 75E-135W) and "atlantic" (North
Atlantic and Europe, 16 regions), and picks one per campaign from
campaign.json's "weather" field or the centre of its bounds. GCO's bounds
(-100..258) put it on "pacific", so outside 75E-135W every ocean had one flat
default (wind 4 kn from 270, 60 % cloud, few lows) and only the western
Pacific and Australian cyclone basins existed.

This file is the data half of the fix. It writes sest-climate.json beside
GCO's campaign.json; SEST's runtime (integration/beta-feature-parity/runtime/
WorldClimate.cs, [Runtime] WorldClimate=1, default on) then gives that
campaign a world theatre: DCM's own Pacific and Atlantic regions and basins,
used by reference and never copied, plus the regions, cyclone basins and land
boxes below, all shifted into the campaign's longitude frame. campaign.json is
not changed: DCM rejects an unknown "weather" value, so the theatre is chosen
by the sidecar alone, and without SEST's runtime the campaign keeps DCM's own
weather.

Data kind (GSCO rule 7): CLIMATOLOGICAL. Every number is a monthly normal
(about 1991-2020) set by hand, the way DCM's own regions are, from the
published marine climatology listed in SOURCES. Nothing here is copied from a
third-party data file, observed on a date, forecast or random; DCM's seeded
lows, highs, gales and cyclones (synthetic) still move through it. 1.1 plan:
derive the same fields numerically from reanalysis with a reproducible tool
and replace these hand-set values (integration/beta-feature-parity/README.md,
"World weather theatre").

Fields per region and month (Jan..Dec), with DCM's meanings
(DynamicCampaignMod.Core.Sim.ClimateRegion / WeatherModel.Compose):
  from     mean wind direction, degrees the wind blows FROM
  kn       steady (vector-mean) wind in knots; DCM adds noise and systems
  var      wind variability (knots of noise on each component)
  rain     chance of precipitation at a given hour (0-1)
  thunder  chance that precipitation is a thunderstorm
  snow     chance that precipitation falls as snow
  fog      chance of fog in light wind and no rain
  cloud    mean cloud fraction (0-1)
  slp      sea-level pressure, hPa
  lows     extratropical lows born per 10x10 degree cell per day (x cos lat)
  gales    gale-force lows born per 10x10 degree cell per day (x cos lat)
Longitudes are degrees east in -180..180; a region may run past 180 (for
example 162..202 for the Bering Sea). The runtime adds copies 360 degrees
apart so every region and land box covers the campaign's frame; a basin box
is clipped to the frame instead, so no cyclone is born twice.

    python3 integration/world-sandbox/world_climate.py OUT_FOLDER   # write
    python3 integration/world-sandbox/world_climate.py --check FILE  # check

The checks here are the runtime's (ClimateSidecar.Parse): a file this
accepts is accepted there, and a file it rejects is rejected there whole.
"""
import json
import math
import sys
from pathlib import Path

FORMAT = "sest-climate/1"
FILE_NAME = "sest-climate.json"
FIELDS = ("from", "kn", "var", "rain", "thunder", "snow", "fog", "cloud", "slp", "lows", "gales")
# Physical and DCM ranges per field: the runtime rejects anything outside.
LIMITS = {"from": (0, 360), "kn": (0, 40), "var": (0, 15), "rain": (0, 0.95), "thunder": (0, 0.95),
          "snow": (0, 1), "fog": (0, 0.9), "cloud": (0, 1), "slp": (960, 1050),
          "lows": (0, 0.4), "gales": (0, 0.2)}
INCLUDES = ("dcm:pacific", "dcm:atlantic")


def M(*v):
    if len(v) != 12:
        raise ValueError(f"12 months needed, got {len(v)}")
    return list(v)


def A(v):
    return [v] * 12


SOURCES = [
    {"id": "nga-pilot-charts", "title": "Atlas of Pilot Charts, Pubs. 105-109 (South Atlantic, North Atlantic, "
     "Central American Waters, North Pacific, Indian Ocean)", "publisher": "US National Geospatial-Intelligence Agency",
     "licence": "public domain (US Government work)", "url": "https://msi.nga.mil/Publications/APC",
     "use": "wind direction and strength, gale and fog frequency, pressure by month"},
    {"id": "noaa-marine-climatic-atlas", "title": "U.S. Navy Marine Climatic Atlas of the World",
     "publisher": "NOAA NCEI / US Navy", "licence": "public domain (US Government work)",
     "url": "https://www.ncei.noaa.gov/", "use": "monsoon, shamal and polar seasons; visibility and precipitation"},
    {"id": "ibtracs", "title": "International Best Track Archive for Climate Stewardship (IBTrACS) v04",
     "publisher": "NOAA NCEI (Knapp et al. 2010)", "licence": "public domain (US Government work)",
     "url": "https://www.ncei.noaa.gov/products/international-best-track-archive",
     "use": "tropical cyclone counts by basin and month, genesis areas, share reaching 64 kn"},
    {"id": "rsmc-cyclone-climatology", "title": "Cyclone climatologies of RSMC New Delhi (IMD), RSMC La Reunion "
     "(Meteo-France) and the US National Hurricane Center (eastern North Pacific)",
     "publisher": "IMD, Meteo-France, NOAA NHC", "licence": "reference only (no data copied)",
     "url": "https://www.nhc.noaa.gov/climo/", "use": "season shapes of the North Indian, South-West Indian and East Pacific basins"},
    {"id": "dcm-weather", "title": "Dynamic Campaign Mod weather theatres (Pacific, Atlantic)",
     "publisher": "Bungalow (Workshop 3813157776)", "licence": "used at runtime by reference, not copied",
     "url": "https://steamcommunity.com/sharedfiles/filedetails/?id=3813157776",
     "use": "the 31 regions and 3 basins this file adds to; the scale of every field"},
]

# Steering: subtropical ridge latitude and westerly strength by month, one
# set for the world (DCM keeps one per theatre). The mean of DCM's Pacific
# and Atlantic values in the north; slightly stronger southern westerlies.
STEERING = {
    "ridgeN": M(23, 23, 24.5, 26.5, 29, 31.5, 34, 34.5, 31.5, 28, 25.5, 23.5),
    "westerlyN": M(25.5, 25.5, 23.5, 20.5, 17.5, 14.5, 12.5, 12.5, 15.5, 19.5, 22.5, 25.5),
    "ridgeS": M(-31, -31, -30.5, -28.5, -27, -26, -25, -26, -27, -28.5, -29.5, -30.5),
    "westerlyS": M(21, 21, 21.5, 22, 23, 23.5, 23.5, 23.5, 23, 22, 21.5, 21),
}

# Where no region reaches (inland): a quiet mid-latitude default.
FALLBACK = {"from": A(270), "kn": A(5), "var": A(6), "rain": A(0.22), "thunder": A(0.08), "snow": A(0.1),
            "fog": A(0.03), "cloud": A(0.55), "slp": A(1013), "lows": A(0.06), "gales": A(0.006)}


def R(name, lat, lon, feather, priority, regimes=(), **fields):
    row = {"name": name, "lat": list(lat), "lon": list(lon), "feather": feather, "priority": priority}
    for f in FIELDS:
        row[f] = fields[f]
    row["regimes"] = [list(r) for r in regimes]
    return row


NO_SNOW = A(0.0)

REGIONS = [
    # ---- Arctic -------------------------------------------------------------
    R("Central Arctic Ocean", (80, 90), (-180, 180), 4, 1.5,
      [(10, 4, "polar night, the Arctic high"), (6, 8, "summer fog over the pack")],
      **{"from": A(90), "kn": M(4, 4, 4, 4, 4, 3, 3, 3, 4, 4, 4, 4), "var": M(6, 6, 6, 5, 5, 5, 5, 5, 6, 6, 6, 6),
         "rain": M(0.2, 0.18, 0.18, 0.18, 0.22, 0.28, 0.32, 0.35, 0.33, 0.28, 0.22, 0.2),
         "thunder": A(0.0), "snow": M(1, 1, 1, 1, 0.9, 0.5, 0.25, 0.35, 0.75, 0.95, 1, 1),
         "fog": M(0.04, 0.04, 0.04, 0.06, 0.15, 0.35, 0.45, 0.4, 0.2, 0.08, 0.05, 0.04),
         "cloud": M(0.55, 0.55, 0.55, 0.6, 0.8, 0.88, 0.9, 0.92, 0.9, 0.8, 0.62, 0.55),
         "slp": M(1017, 1018, 1019, 1020, 1016, 1012, 1010, 1009, 1011, 1013, 1015, 1016),
         "lows": M(0.05, 0.05, 0.05, 0.05, 0.06, 0.07, 0.08, 0.08, 0.07, 0.06, 0.05, 0.05),
         "gales": M(0.012, 0.012, 0.01, 0.008, 0.006, 0.005, 0.006, 0.008, 0.01, 0.014, 0.014, 0.012)}),
    R("Kara Sea", (68, 80), (55, 100), 4, 2,
      [(10, 5, "polar night, ice and snow"), (7, 9, "the short open-water season, fog")],
      **{"from": M(200, 200, 200, 180, 90, 30, 20, 30, 120, 200, 200, 200), "kn": M(9, 9, 8, 6, 5, 5, 5, 5, 6, 8, 9, 9),
         "var": M(6, 6, 6, 5, 4, 4, 4, 4, 5, 6, 6, 6),
         "rain": M(0.3, 0.28, 0.25, 0.22, 0.22, 0.25, 0.3, 0.35, 0.38, 0.38, 0.33, 0.3),
         "thunder": A(0.0), "snow": M(1, 1, 1, 0.98, 0.85, 0.35, 0.08, 0.12, 0.45, 0.85, 1, 1),
         "fog": M(0.03, 0.03, 0.03, 0.06, 0.15, 0.3, 0.4, 0.32, 0.12, 0.05, 0.03, 0.03),
         "cloud": M(0.72, 0.7, 0.7, 0.72, 0.82, 0.86, 0.88, 0.9, 0.88, 0.85, 0.78, 0.74),
         "slp": M(1010, 1011, 1013, 1015, 1014, 1010, 1008, 1008, 1009, 1009, 1009, 1010),
         "lows": M(0.09, 0.09, 0.08, 0.07, 0.06, 0.06, 0.07, 0.08, 0.09, 0.1, 0.1, 0.09),
         "gales": M(0.035, 0.032, 0.028, 0.016, 0.006, 0.003, 0.003, 0.005, 0.012, 0.03, 0.035, 0.035)}),
    R("Laptev and East Siberian Seas", (70, 80), (100, 180), 4, 2,
      [(10, 5, "polar night, the Siberian high"), (7, 9, "the short open-water season, fog")],
      **{"from": M(200, 200, 200, 180, 30, 20, 10, 20, 60, 180, 200, 200), "kn": M(7, 7, 6, 5, 5, 5, 5, 5, 5, 6, 7, 7),
         "var": M(5, 5, 5, 4, 4, 4, 4, 4, 4, 5, 5, 5),
         "rain": M(0.18, 0.16, 0.15, 0.15, 0.18, 0.25, 0.3, 0.33, 0.3, 0.25, 0.2, 0.18),
         "thunder": A(0.0), "snow": M(1, 1, 1, 1, 0.9, 0.45, 0.12, 0.18, 0.6, 0.95, 1, 1),
         "fog": M(0.03, 0.03, 0.03, 0.05, 0.15, 0.32, 0.42, 0.35, 0.15, 0.05, 0.03, 0.03),
         "cloud": M(0.55, 0.55, 0.55, 0.62, 0.78, 0.85, 0.86, 0.88, 0.85, 0.75, 0.62, 0.56),
         "slp": M(1020, 1020, 1020, 1018, 1014, 1010, 1008, 1008, 1010, 1013, 1017, 1019),
         "lows": M(0.05, 0.05, 0.05, 0.05, 0.05, 0.06, 0.07, 0.07, 0.07, 0.06, 0.05, 0.05),
         "gales": M(0.015, 0.014, 0.012, 0.008, 0.004, 0.003, 0.003, 0.005, 0.01, 0.018, 0.018, 0.016)}),
    R("Chukchi and Beaufort Seas", (66, 78), (180, 235), 4, 2,
      [(11, 4, "the Beaufort high, easterlies and snow"), (7, 9, "summer fog and the open lead"),
       (10, 10, "autumn storms at the ice edge")],
      **{"from": M(70, 70, 70, 70, 80, 90, 90, 90, 80, 70, 70, 70), "kn": M(9, 9, 8, 7, 6, 5, 5, 6, 7, 9, 9, 9),
         "var": M(6, 6, 5, 5, 4, 4, 4, 4, 5, 6, 6, 6),
         "rain": M(0.18, 0.16, 0.15, 0.15, 0.17, 0.22, 0.3, 0.35, 0.33, 0.28, 0.22, 0.2),
         "thunder": A(0.0), "snow": M(1, 1, 1, 1, 0.88, 0.4, 0.12, 0.18, 0.55, 0.92, 1, 1),
         "fog": M(0.04, 0.04, 0.04, 0.06, 0.15, 0.3, 0.35, 0.3, 0.15, 0.06, 0.04, 0.04),
         "cloud": M(0.55, 0.55, 0.55, 0.62, 0.8, 0.85, 0.86, 0.9, 0.88, 0.8, 0.65, 0.58),
         "slp": M(1021, 1022, 1023, 1024, 1019, 1013, 1012, 1011, 1012, 1015, 1018, 1020),
         "lows": M(0.05, 0.05, 0.05, 0.05, 0.05, 0.06, 0.07, 0.08, 0.08, 0.07, 0.06, 0.05),
         "gales": M(0.018, 0.016, 0.014, 0.01, 0.006, 0.004, 0.005, 0.008, 0.016, 0.028, 0.025, 0.02)}),
    R("Bering Sea", (52, 66), (162, 202), 4, 2.5,
      [(10, 4, "winter gales, the Aleutian low and the ice edge"), (6, 8, "summer fog")],
      **{"from": M(20, 20, 20, 30, 160, 190, 200, 200, 180, 20, 20, 20), "kn": M(16, 15, 13, 10, 7, 6, 6, 7, 9, 13, 15, 16),
         "var": M(7, 7, 6, 6, 5, 4, 4, 4, 5, 6, 7, 7),
         "rain": M(0.42, 0.4, 0.36, 0.3, 0.28, 0.28, 0.32, 0.38, 0.42, 0.45, 0.45, 0.43),
         "thunder": A(0.01), "snow": M(0.85, 0.85, 0.8, 0.6, 0.25, 0.03, 0, 0, 0.05, 0.3, 0.6, 0.8),
         "fog": M(0.02, 0.02, 0.03, 0.06, 0.18, 0.35, 0.42, 0.35, 0.15, 0.05, 0.03, 0.02),
         "cloud": M(0.85, 0.84, 0.82, 0.82, 0.86, 0.9, 0.92, 0.92, 0.9, 0.88, 0.86, 0.85),
         "slp": M(1000, 1002, 1006, 1010, 1012, 1012, 1012, 1010, 1008, 1004, 1001, 1000),
         "lows": M(0.16, 0.15, 0.14, 0.12, 0.1, 0.08, 0.08, 0.1, 0.12, 0.15, 0.16, 0.16),
         "gales": M(0.065, 0.06, 0.05, 0.03, 0.012, 0.005, 0.004, 0.008, 0.02, 0.05, 0.06, 0.065)}),
    # ---- Eastern North Pacific -------------------------------------------------
    R("Gulf of Alaska", (50, 62), (200, 230), 4, 2,
      [(10, 3, "the Aleutian low, gales and rain on the coast"), (6, 8, "summer calms and fog")],
      **{"from": M(110, 110, 120, 150, 200, 220, 230, 220, 170, 120, 110, 110), "kn": M(15, 14, 12, 9, 7, 6, 6, 6, 8, 12, 14, 15),
         "var": M(7, 7, 6, 5, 5, 4, 4, 4, 5, 6, 7, 7),
         "rain": M(0.48, 0.45, 0.42, 0.36, 0.3, 0.28, 0.28, 0.32, 0.4, 0.48, 0.5, 0.5),
         "thunder": A(0.02), "snow": M(0.3, 0.3, 0.25, 0.1, 0, 0, 0, 0, 0, 0.04, 0.15, 0.28),
         "fog": M(0.02, 0.02, 0.03, 0.05, 0.1, 0.15, 0.18, 0.15, 0.08, 0.04, 0.02, 0.02),
         "cloud": M(0.85, 0.84, 0.82, 0.8, 0.8, 0.82, 0.84, 0.85, 0.85, 0.86, 0.86, 0.86),
         "slp": M(1001, 1003, 1006, 1010, 1013, 1014, 1015, 1013, 1010, 1005, 1002, 1000),
         "lows": M(0.15, 0.15, 0.14, 0.12, 0.1, 0.08, 0.07, 0.08, 0.11, 0.14, 0.15, 0.15),
         "gales": M(0.06, 0.055, 0.045, 0.025, 0.01, 0.004, 0.003, 0.006, 0.018, 0.045, 0.055, 0.06)}),
    R("North-east Pacific", (35, 50), (220, 245), 5, 1.5,
      [(11, 3, "winter storms off the coast"), (5, 9, "summer northerlies, the Pacific high")],
      **{"from": M(230, 240, 260, 300, 320, 330, 330, 330, 320, 290, 240, 230), "kn": M(11, 10, 9, 9, 10, 11, 12, 11, 9, 8, 10, 11),
         "var": M(6, 6, 5, 5, 4, 4, 3, 3, 4, 5, 6, 6),
         "rain": M(0.35, 0.32, 0.28, 0.2, 0.12, 0.07, 0.04, 0.05, 0.1, 0.2, 0.3, 0.36),
         "thunder": A(0.03), "snow": M(0.02, 0.02, 0.01, 0, 0, 0, 0, 0, 0, 0, 0, 0.01),
         "fog": M(0.03, 0.03, 0.04, 0.06, 0.1, 0.14, 0.18, 0.18, 0.12, 0.08, 0.04, 0.03),
         "cloud": M(0.75, 0.72, 0.7, 0.66, 0.65, 0.66, 0.68, 0.68, 0.62, 0.65, 0.72, 0.76),
         "slp": M(1018, 1018, 1018, 1019, 1020, 1021, 1022, 1021, 1019, 1018, 1018, 1018),
         "lows": M(0.12, 0.12, 0.1, 0.08, 0.05, 0.03, 0.02, 0.03, 0.05, 0.08, 0.11, 0.12),
         "gales": M(0.035, 0.032, 0.025, 0.012, 0.004, 0.001, 0, 0.001, 0.004, 0.015, 0.03, 0.035)}),
    R("California Current", (20, 35), (225, 256), 4, 2,
      [(4, 9, "the northerlies and the marine layer"), (11, 3, "winter storms reach the north")],
      **{"from": M(320, 320, 320, 325, 330, 335, 335, 335, 330, 325, 320, 320), "kn": M(9, 10, 11, 13, 14, 15, 14, 13, 11, 10, 9, 9),
         "var": M(4, 4, 4, 3, 3, 3, 3, 3, 3, 4, 4, 4),
         "rain": M(0.12, 0.12, 0.1, 0.05, 0.02, 0.01, 0.01, 0.01, 0.02, 0.04, 0.08, 0.12),
         "thunder": A(0.03), "snow": NO_SNOW,
         "fog": M(0.04, 0.05, 0.06, 0.08, 0.12, 0.16, 0.2, 0.2, 0.15, 0.1, 0.06, 0.04),
         "cloud": M(0.48, 0.5, 0.5, 0.52, 0.6, 0.68, 0.7, 0.66, 0.58, 0.5, 0.46, 0.47),
         "slp": M(1018, 1018, 1018, 1018, 1018, 1017, 1016, 1015, 1015, 1016, 1018, 1018),
         "lows": M(0.05, 0.05, 0.04, 0.03, 0.01, 0.01, 0.01, 0.01, 0.01, 0.02, 0.04, 0.05),
         "gales": M(0.006, 0.006, 0.004, 0.002, 0, 0, 0, 0, 0, 0.001, 0.004, 0.006)}),
    R("Eastern tropical Pacific", (0, 20), (225, 283), 4, 1.5,
      [(6, 10, "hurricane season, the monsoon trough"), (11, 3, "NE trades, Tehuantepec and Papagayo gales")],
      **{"from": M(50, 50, 55, 60, 70, 90, 90, 90, 90, 70, 55, 50), "kn": M(13, 13, 12, 11, 10, 9, 9, 9, 9, 10, 12, 13),
         "var": M(4, 4, 4, 4, 4, 5, 5, 5, 5, 4, 4, 4),
         "rain": M(0.12, 0.1, 0.1, 0.12, 0.18, 0.28, 0.3, 0.3, 0.32, 0.26, 0.18, 0.14),
         "thunder": M(0.1, 0.1, 0.1, 0.12, 0.18, 0.25, 0.25, 0.25, 0.25, 0.22, 0.15, 0.1), "snow": NO_SNOW,
         "fog": A(0.005), "cloud": M(0.52, 0.5, 0.5, 0.52, 0.56, 0.62, 0.62, 0.62, 0.64, 0.6, 0.55, 0.52),
         "slp": M(1012, 1012, 1011, 1011, 1010, 1010, 1011, 1011, 1010, 1010, 1011, 1012),
         "lows": A(0.03), "gales": M(0.006, 0.005, 0.003, 0.001, 0, 0, 0, 0, 0, 0.001, 0.004, 0.006)}),
    # ---- South-east Pacific and the Southern Ocean ------------------------------
    R("Equatorial and south-east Pacific", (-20, 0), (225, 290), 4, 1.5,
      [(1, 12, "SE trades over the cold tongue"), (6, 10, "the garua, stratus off Peru")],
      **{"from": M(130, 130, 130, 135, 140, 145, 145, 145, 145, 140, 135, 130), "kn": M(11, 10, 10, 11, 12, 13, 14, 14, 14, 13, 12, 11),
         "var": A(3), "rain": M(0.1, 0.12, 0.12, 0.1, 0.08, 0.06, 0.05, 0.05, 0.05, 0.05, 0.06, 0.08),
         "thunder": M(0.08, 0.1, 0.1, 0.08, 0.05, 0.03, 0.02, 0.02, 0.02, 0.02, 0.04, 0.06), "snow": NO_SNOW,
         "fog": M(0.01, 0.01, 0.01, 0.02, 0.03, 0.05, 0.06, 0.06, 0.05, 0.03, 0.02, 0.01),
         "cloud": M(0.55, 0.55, 0.55, 0.58, 0.62, 0.68, 0.72, 0.72, 0.7, 0.66, 0.6, 0.56),
         "slp": M(1011, 1011, 1011, 1012, 1013, 1014, 1015, 1015, 1015, 1014, 1013, 1012),
         "lows": A(0.02), "gales": A(0.0)}),
    R("South-east Pacific high", (-40, -20), (225, 290), 5, 1.5,
      [(10, 3, "southerlies off Chile, the South Pacific high"), (5, 8, "winter fronts reach central Chile")],
      **{"from": M(180, 180, 180, 170, 160, 160, 160, 160, 165, 175, 180, 180), "kn": M(13, 13, 12, 10, 9, 9, 9, 9, 10, 11, 12, 13),
         "var": M(4, 4, 4, 5, 5, 5, 5, 5, 5, 4, 4, 4),
         "rain": M(0.06, 0.06, 0.08, 0.1, 0.14, 0.18, 0.18, 0.16, 0.12, 0.1, 0.08, 0.06),
         "thunder": A(0.02), "snow": NO_SNOW,
         "fog": M(0.03, 0.03, 0.03, 0.04, 0.05, 0.05, 0.05, 0.05, 0.05, 0.04, 0.03, 0.03),
         "cloud": M(0.52, 0.52, 0.55, 0.58, 0.62, 0.64, 0.64, 0.62, 0.6, 0.56, 0.54, 0.52),
         "slp": M(1020, 1020, 1020, 1020, 1020, 1021, 1022, 1022, 1022, 1021, 1020, 1020),
         "lows": M(0.03, 0.03, 0.04, 0.05, 0.06, 0.07, 0.07, 0.07, 0.06, 0.05, 0.04, 0.03),
         "gales": M(0.002, 0.002, 0.003, 0.005, 0.008, 0.01, 0.01, 0.01, 0.008, 0.005, 0.003, 0.002)}),
    R("Southern Ocean, Pacific sector", (-64, -40), (225, 295), 5, 1.5,
      [(1, 12, "westerlies, the Furious Fifties")],
      **{"from": M(285, 285, 285, 290, 290, 290, 290, 290, 290, 285, 285, 285), "kn": M(15, 15, 16, 17, 17, 17, 17, 17, 17, 16, 15, 15),
         "var": A(6), "rain": M(0.38, 0.38, 0.4, 0.42, 0.44, 0.44, 0.44, 0.44, 0.42, 0.4, 0.38, 0.38),
         "thunder": A(0.02), "snow": M(0.05, 0.05, 0.08, 0.12, 0.2, 0.25, 0.28, 0.28, 0.22, 0.15, 0.1, 0.06),
         "fog": M(0.04, 0.04, 0.03, 0.03, 0.02, 0.02, 0.02, 0.02, 0.02, 0.03, 0.03, 0.04),
         "cloud": A(0.82), "slp": M(1000, 1000, 999, 998, 998, 998, 998, 998, 998, 998, 999, 1000),
         "lows": A(0.15), "gales": M(0.035, 0.035, 0.038, 0.042, 0.045, 0.048, 0.048, 0.048, 0.045, 0.042, 0.038, 0.035)}),
    R("Drake Passage and the Scotia Sea", (-66, -54), (-75, -40), 3, 2.5,
      [(1, 12, "the Furious Fifties, Drake Passage gales")],
      **{"from": M(285, 285, 285, 285, 285, 285, 285, 285, 285, 285, 285, 285), "kn": M(17, 17, 18, 19, 19, 19, 19, 19, 19, 18, 17, 17),
         "var": A(7), "rain": M(0.45, 0.45, 0.46, 0.48, 0.48, 0.48, 0.48, 0.48, 0.48, 0.46, 0.45, 0.45),
         "thunder": A(0.01), "snow": M(0.25, 0.25, 0.3, 0.4, 0.55, 0.65, 0.7, 0.7, 0.6, 0.45, 0.35, 0.28),
         "fog": M(0.06, 0.06, 0.05, 0.04, 0.03, 0.03, 0.03, 0.03, 0.03, 0.04, 0.05, 0.06),
         "cloud": A(0.88), "slp": M(990, 990, 989, 989, 989, 990, 990, 990, 989, 988, 989, 990),
         "lows": A(0.16), "gales": M(0.06, 0.06, 0.062, 0.066, 0.07, 0.07, 0.07, 0.07, 0.068, 0.065, 0.062, 0.06)}),
    R("Southern Ocean, Atlantic and Indian sectors", (-62, -38), (-65, 80), 5, 1.5,
      [(1, 12, "westerlies, the Roaring Forties")],
      **{"from": M(275, 275, 275, 280, 280, 285, 285, 285, 280, 275, 275, 275), "kn": M(14, 14, 15, 16, 17, 17, 17, 17, 16, 15, 14, 14),
         "var": A(6), "rain": M(0.36, 0.36, 0.37, 0.39, 0.41, 0.42, 0.42, 0.42, 0.4, 0.38, 0.37, 0.36),
         "thunder": A(0.03), "snow": M(0.03, 0.03, 0.04, 0.07, 0.1, 0.14, 0.16, 0.16, 0.12, 0.08, 0.05, 0.03),
         "fog": A(0.03), "cloud": A(0.8), "slp": M(1006, 1006, 1005, 1004, 1004, 1004, 1004, 1004, 1004, 1004, 1005, 1006),
         "lows": A(0.15), "gales": M(0.03, 0.03, 0.033, 0.037, 0.04, 0.042, 0.042, 0.042, 0.04, 0.036, 0.033, 0.03)}),
    R("Antarctic coast and the sea-ice zone", (-79, -62), (-180, 180), 4, 2,
      [(4, 10, "winter, katabatic easterlies and pack ice"), (12, 2, "the short summer at the ice edge")],
      **{"from": M(100, 100, 100, 105, 110, 110, 110, 110, 110, 105, 100, 100), "kn": M(8, 8, 9, 10, 11, 11, 11, 11, 11, 10, 9, 8),
         "var": A(7), "rain": M(0.3, 0.32, 0.35, 0.35, 0.35, 0.35, 0.35, 0.35, 0.35, 0.33, 0.3, 0.3),
         "thunder": A(0.0), "snow": M(0.85, 0.88, 0.95, 1, 1, 1, 1, 1, 1, 0.98, 0.92, 0.86),
         "fog": M(0.08, 0.08, 0.06, 0.04, 0.03, 0.03, 0.03, 0.03, 0.03, 0.04, 0.06, 0.08),
         "cloud": M(0.82, 0.84, 0.85, 0.82, 0.78, 0.76, 0.76, 0.76, 0.78, 0.8, 0.82, 0.82),
         "slp": M(990, 989, 987, 986, 986, 987, 987, 987, 986, 985, 987, 989),
         "lows": A(0.12), "gales": M(0.035, 0.035, 0.04, 0.045, 0.045, 0.045, 0.045, 0.045, 0.045, 0.042, 0.038, 0.035)}),
    # ---- South Atlantic and the Cape ------------------------------------------
    R("Patagonian shelf and the Falklands", (-55, -38), (-70, -50), 3, 2.5,
      [(1, 12, "strong westerlies off the coast"), (5, 9, "winter, snow showers in the south")],
      **{"from": M(280, 280, 275, 270, 270, 270, 270, 270, 270, 275, 280, 280), "kn": M(16, 15, 14, 14, 14, 14, 14, 14, 15, 16, 16, 16),
         "var": A(6), "rain": M(0.22, 0.22, 0.24, 0.25, 0.26, 0.26, 0.26, 0.25, 0.24, 0.22, 0.22, 0.22),
         "thunder": A(0.02), "snow": M(0.02, 0.02, 0.05, 0.12, 0.25, 0.35, 0.38, 0.35, 0.25, 0.12, 0.05, 0.02),
         "fog": A(0.03), "cloud": M(0.68, 0.68, 0.7, 0.72, 0.74, 0.74, 0.74, 0.72, 0.7, 0.7, 0.68, 0.68),
         "slp": M(1006, 1006, 1007, 1008, 1008, 1008, 1008, 1008, 1008, 1007, 1006, 1006),
         "lows": A(0.14), "gales": M(0.035, 0.035, 0.035, 0.038, 0.04, 0.04, 0.04, 0.04, 0.04, 0.038, 0.035, 0.035)}),
    R("Brazil and the south-west Atlantic", (-38, -20), (-58, -10), 4, 1.5,
      [(10, 3, "NE winds, the South Atlantic high"), (5, 8, "winter fronts and the pampero")],
      **{"from": M(60, 60, 70, 90, 120, 160, 180, 160, 110, 80, 60, 60), "kn": M(10, 10, 9, 8, 7, 7, 7, 7, 8, 9, 10, 10),
         "var": M(4, 4, 4, 5, 5, 6, 6, 6, 5, 5, 4, 4),
         "rain": M(0.2, 0.2, 0.2, 0.18, 0.18, 0.18, 0.18, 0.16, 0.16, 0.18, 0.18, 0.2),
         "thunder": M(0.15, 0.15, 0.12, 0.08, 0.05, 0.04, 0.04, 0.04, 0.06, 0.1, 0.12, 0.15), "snow": NO_SNOW,
         "fog": M(0.02, 0.02, 0.02, 0.03, 0.05, 0.06, 0.06, 0.05, 0.04, 0.03, 0.02, 0.02),
         "cloud": M(0.55, 0.55, 0.55, 0.55, 0.55, 0.55, 0.52, 0.5, 0.52, 0.55, 0.55, 0.55),
         "slp": M(1016, 1016, 1017, 1018, 1019, 1021, 1022, 1021, 1020, 1018, 1017, 1016),
         "lows": M(0.04, 0.04, 0.04, 0.05, 0.06, 0.07, 0.07, 0.07, 0.06, 0.05, 0.04, 0.04),
         "gales": M(0.004, 0.004, 0.005, 0.007, 0.01, 0.012, 0.012, 0.012, 0.01, 0.007, 0.005, 0.004)}),
    R("Benguela and the south-east Atlantic", (-35, -10), (-10, 16), 4, 1.8,
      [(10, 3, "strong southerlies, the Benguela upwelling"), (5, 9, "winter, fronts reach the Cape coast")],
      **{"from": M(160, 160, 160, 155, 150, 150, 150, 150, 155, 160, 160, 160), "kn": M(15, 14, 13, 12, 11, 11, 11, 12, 13, 14, 15, 15),
         "var": A(4), "rain": M(0.03, 0.03, 0.04, 0.05, 0.06, 0.07, 0.07, 0.06, 0.05, 0.04, 0.03, 0.03),
         "thunder": A(0.03), "snow": NO_SNOW,
         "fog": M(0.06, 0.06, 0.07, 0.08, 0.09, 0.08, 0.08, 0.08, 0.08, 0.07, 0.06, 0.06),
         "cloud": M(0.6, 0.6, 0.62, 0.62, 0.6, 0.58, 0.58, 0.6, 0.62, 0.62, 0.6, 0.6),
         "slp": M(1015, 1015, 1016, 1017, 1018, 1019, 1020, 1020, 1019, 1018, 1016, 1015),
         "lows": A(0.02), "gales": A(0.001)}),
    R("South Atlantic trades", (-20, -2), (-42, 12), 4, 1.5,
      [(1, 12, "SE trades")],
      **{"from": M(130, 130, 130, 135, 140, 145, 145, 145, 140, 135, 130, 130), "kn": M(12, 12, 11, 12, 13, 14, 15, 15, 15, 14, 13, 12),
         "var": A(3), "rain": M(0.12, 0.14, 0.15, 0.14, 0.1, 0.08, 0.07, 0.07, 0.07, 0.08, 0.1, 0.11),
         "thunder": M(0.08, 0.1, 0.1, 0.08, 0.05, 0.03, 0.02, 0.02, 0.03, 0.04, 0.05, 0.06), "snow": NO_SNOW,
         "fog": A(0.005), "cloud": M(0.5, 0.52, 0.55, 0.55, 0.52, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5),
         "slp": M(1012, 1012, 1012, 1013, 1014, 1016, 1017, 1017, 1016, 1015, 1013, 1012),
         "lows": A(0.02), "gales": A(0.0)}),
    R("Agulhas and the Cape of Good Hope", (-42, -30), (12, 40), 3, 2.5,
      [(11, 3, "the south-easter, the Cape Doctor"), (5, 9, "winter north-westerly gales, the Agulhas swell")],
      **{"from": M(150, 150, 150, 180, 270, 285, 285, 275, 210, 160, 150, 150), "kn": M(13, 12, 10, 8, 9, 11, 11, 11, 9, 10, 12, 13),
         "var": A(6), "rain": M(0.12, 0.12, 0.15, 0.2, 0.26, 0.3, 0.3, 0.28, 0.22, 0.18, 0.14, 0.12),
         "thunder": A(0.05), "snow": NO_SNOW,
         "fog": M(0.03, 0.03, 0.04, 0.05, 0.05, 0.04, 0.04, 0.04, 0.04, 0.04, 0.03, 0.03),
         "cloud": M(0.45, 0.45, 0.5, 0.55, 0.6, 0.6, 0.6, 0.58, 0.55, 0.52, 0.48, 0.45),
         "slp": M(1015, 1015, 1016, 1018, 1019, 1020, 1021, 1020, 1019, 1017, 1016, 1015),
         "lows": A(0.12), "gales": M(0.015, 0.015, 0.018, 0.022, 0.028, 0.032, 0.032, 0.03, 0.025, 0.02, 0.017, 0.015)}),
    # ---- Tropical Atlantic, Caribbean and Gulf ---------------------------------
    R("Equatorial Atlantic and the Gulf of Guinea", (-5, 8), (-60, 12), 4, 1.5,
      [(6, 9, "the West African monsoon rains"), (12, 2, "the harmattan season")],
      **{"from": M(70, 80, 100, 140, 180, 200, 210, 210, 200, 170, 110, 80), "kn": M(6, 6, 5, 5, 6, 8, 9, 9, 8, 6, 5, 6),
         "var": A(4), "rain": M(0.15, 0.18, 0.22, 0.28, 0.32, 0.35, 0.35, 0.33, 0.32, 0.3, 0.24, 0.18),
         "thunder": M(0.2, 0.22, 0.25, 0.28, 0.28, 0.25, 0.2, 0.2, 0.25, 0.28, 0.25, 0.2), "snow": NO_SNOW,
         "fog": M(0.02, 0.02, 0.01, 0.01, 0.01, 0.01, 0.01, 0.01, 0.01, 0.01, 0.01, 0.02),
         "cloud": M(0.55, 0.58, 0.62, 0.65, 0.68, 0.72, 0.74, 0.74, 0.72, 0.68, 0.62, 0.56),
         "slp": M(1011, 1011, 1011, 1011, 1012, 1013, 1014, 1014, 1013, 1012, 1011, 1011),
         "lows": A(0.03), "gales": A(0.0)}),
    R("Tropical North Atlantic and the Cape Verde trades", (8, 20), (-60, -15), 4, 1.5,
      [(6, 11, "hurricane season, easterly waves"), (12, 5, "steady NE trades")],
      **{"from": M(60, 60, 60, 65, 70, 75, 80, 85, 85, 75, 65, 60), "kn": M(15, 15, 15, 14, 14, 14, 13, 12, 11, 11, 13, 15),
         "var": A(3), "rain": M(0.06, 0.05, 0.05, 0.05, 0.07, 0.12, 0.18, 0.22, 0.24, 0.2, 0.12, 0.08),
         "thunder": M(0.05, 0.05, 0.05, 0.06, 0.08, 0.12, 0.18, 0.22, 0.22, 0.18, 0.1, 0.06), "snow": NO_SNOW,
         "fog": A(0.005), "cloud": M(0.45, 0.43, 0.42, 0.42, 0.44, 0.48, 0.52, 0.55, 0.56, 0.54, 0.5, 0.47),
         "slp": M(1015, 1015, 1015, 1014, 1014, 1015, 1015, 1014, 1013, 1012, 1013, 1014),
         "lows": A(0.03), "gales": A(0.001)}),
    R("Canary Current and north-west Africa", (15, 34), (-26, -5), 3, 2,
      [(5, 9, "strong NE trades, the Canary Current"), (11, 3, "winter, fronts reach the north")],
      **{"from": M(20, 20, 20, 20, 15, 15, 15, 15, 15, 20, 20, 20), "kn": M(13, 13, 14, 15, 16, 17, 18, 17, 15, 13, 13, 13),
         "var": A(3), "rain": M(0.07, 0.06, 0.05, 0.03, 0.01, 0, 0, 0.01, 0.02, 0.04, 0.06, 0.07),
         "thunder": A(0.05), "snow": NO_SNOW,
         "fog": M(0.03, 0.03, 0.04, 0.05, 0.06, 0.07, 0.07, 0.07, 0.06, 0.05, 0.04, 0.03),
         "cloud": M(0.42, 0.42, 0.4, 0.38, 0.38, 0.4, 0.4, 0.4, 0.38, 0.38, 0.4, 0.42),
         "slp": M(1018, 1018, 1018, 1017, 1017, 1016, 1015, 1015, 1015, 1016, 1017, 1018),
         "lows": M(0.03, 0.03, 0.02, 0.02, 0.01, 0.01, 0.01, 0.01, 0.01, 0.02, 0.03, 0.03),
         "gales": M(0.003, 0.003, 0.002, 0.001, 0, 0, 0, 0, 0, 0.001, 0.002, 0.003)}),
    R("Caribbean Sea", (9, 22), (-88, -60), 3, 2,
      [(6, 11, "hurricane season, the rainy season"), (12, 5, "the dry season, strong trades")],
      **{"from": M(75, 75, 80, 85, 90, 90, 90, 90, 95, 90, 80, 75), "kn": M(16, 16, 15, 14, 13, 15, 17, 14, 11, 11, 14, 16),
         "var": A(3), "rain": M(0.1, 0.08, 0.07, 0.08, 0.14, 0.2, 0.2, 0.22, 0.25, 0.26, 0.2, 0.13),
         "thunder": M(0.06, 0.05, 0.06, 0.1, 0.18, 0.22, 0.2, 0.24, 0.26, 0.24, 0.15, 0.08), "snow": NO_SNOW,
         "fog": A(0.005), "cloud": M(0.45, 0.42, 0.4, 0.42, 0.48, 0.54, 0.54, 0.55, 0.58, 0.58, 0.52, 0.48),
         "slp": M(1014, 1014, 1013, 1013, 1012, 1013, 1014, 1013, 1011, 1010, 1011, 1013),
         "lows": A(0.03), "gales": M(0.004, 0.003, 0.002, 0.001, 0, 0, 0, 0, 0, 0.001, 0.003, 0.004)}),
    R("Gulf of Mexico", (18, 31), (-98, -80), 2.5, 2.5,
      [(11, 3, "northers behind winter fronts"), (6, 11, "hurricane season, summer thunderstorms")],
      **{"from": M(60, 70, 100, 130, 140, 140, 140, 120, 90, 60, 50, 50), "kn": M(9, 9, 9, 9, 8, 7, 6, 6, 7, 9, 10, 10),
         "var": M(6, 6, 5, 5, 4, 4, 4, 4, 4, 5, 6, 6),
         "rain": M(0.16, 0.15, 0.13, 0.1, 0.1, 0.18, 0.22, 0.22, 0.22, 0.14, 0.14, 0.16),
         "thunder": M(0.08, 0.08, 0.1, 0.15, 0.22, 0.3, 0.32, 0.32, 0.28, 0.15, 0.1, 0.08), "snow": NO_SNOW,
         "fog": M(0.06, 0.08, 0.08, 0.05, 0.02, 0.01, 0.01, 0.01, 0.01, 0.02, 0.04, 0.06),
         "cloud": M(0.55, 0.55, 0.5, 0.45, 0.42, 0.48, 0.5, 0.5, 0.5, 0.42, 0.48, 0.55),
         "slp": M(1019, 1018, 1016, 1015, 1014, 1014, 1015, 1014, 1013, 1015, 1017, 1019),
         "lows": M(0.07, 0.07, 0.06, 0.04, 0.03, 0.02, 0.02, 0.02, 0.03, 0.04, 0.06, 0.07),
         "gales": M(0.015, 0.014, 0.01, 0.005, 0.001, 0, 0, 0, 0.001, 0.006, 0.012, 0.015)}),
    # ---- Canadian Arctic and Labrador -------------------------------------------
    R("Labrador Sea and Baffin Bay", (53, 78), (-80, -45), 4, 1.8,
      [(10, 4, "winter north-westerlies, cold outbreaks and ice"), (7, 8, "summer fog")],
      **{"from": M(310, 310, 310, 300, 280, 240, 230, 240, 280, 300, 310, 310), "kn": M(14, 14, 12, 9, 6, 5, 5, 6, 8, 11, 13, 14),
         "var": M(7, 7, 6, 5, 5, 4, 4, 4, 5, 6, 7, 7),
         "rain": M(0.32, 0.3, 0.28, 0.25, 0.25, 0.26, 0.3, 0.32, 0.35, 0.36, 0.35, 0.33),
         "thunder": A(0.0), "snow": M(0.95, 0.95, 0.92, 0.8, 0.5, 0.15, 0.05, 0.08, 0.3, 0.65, 0.88, 0.95),
         "fog": M(0.02, 0.02, 0.03, 0.05, 0.12, 0.2, 0.25, 0.2, 0.1, 0.04, 0.02, 0.02),
         "cloud": M(0.72, 0.7, 0.7, 0.72, 0.78, 0.8, 0.8, 0.8, 0.8, 0.8, 0.78, 0.74),
         "slp": M(1005, 1007, 1009, 1012, 1013, 1012, 1010, 1010, 1009, 1007, 1006, 1005),
         "lows": M(0.13, 0.13, 0.12, 0.11, 0.1, 0.09, 0.09, 0.1, 0.11, 0.13, 0.13, 0.13),
         "gales": M(0.055, 0.05, 0.042, 0.025, 0.01, 0.004, 0.003, 0.006, 0.015, 0.04, 0.05, 0.055)}),
    R("Hudson Bay", (51, 66), (-95, -76), 3, 2.5,
      [(11, 6, "frozen bay, Arctic air"), (8, 10, "open water, autumn gales")],
      **{"from": M(320, 320, 320, 330, 340, 300, 270, 270, 300, 320, 320, 320), "kn": M(10, 10, 9, 8, 7, 6, 6, 7, 9, 11, 11, 10),
         "var": M(6, 6, 6, 5, 5, 5, 5, 5, 5, 6, 6, 6),
         "rain": M(0.22, 0.2, 0.2, 0.2, 0.22, 0.25, 0.3, 0.32, 0.36, 0.38, 0.32, 0.25),
         "thunder": M(0, 0, 0, 0, 0.01, 0.03, 0.05, 0.04, 0.01, 0, 0, 0),
         "snow": M(1, 1, 1, 0.92, 0.6, 0.15, 0, 0.02, 0.25, 0.7, 0.95, 1),
         "fog": M(0.03, 0.03, 0.03, 0.05, 0.08, 0.12, 0.14, 0.1, 0.06, 0.04, 0.03, 0.03),
         "cloud": M(0.62, 0.6, 0.6, 0.65, 0.72, 0.72, 0.7, 0.75, 0.8, 0.85, 0.82, 0.68),
         "slp": M(1018, 1020, 1020, 1018, 1015, 1011, 1009, 1009, 1010, 1011, 1013, 1016),
         "lows": A(0.08), "gales": M(0.018, 0.015, 0.012, 0.008, 0.005, 0.003, 0.004, 0.008, 0.02, 0.035, 0.03, 0.022)}),
    R("Canadian Arctic Archipelago and north Greenland", (68, 83), (-125, -60), 4, 1.5,
      [(10, 5, "polar night, the Arctic high"), (7, 8, "summer fog in the straits")],
      **{"from": M(300, 300, 300, 300, 300, 300, 300, 300, 300, 300, 300, 300), "kn": M(6, 6, 6, 5, 5, 5, 5, 5, 6, 7, 7, 6),
         "var": A(5), "rain": M(0.15, 0.14, 0.14, 0.14, 0.16, 0.22, 0.28, 0.3, 0.28, 0.24, 0.18, 0.16),
         "thunder": A(0.0), "snow": M(1, 1, 1, 1, 0.95, 0.55, 0.2, 0.3, 0.75, 0.98, 1, 1),
         "fog": M(0.03, 0.03, 0.03, 0.05, 0.12, 0.25, 0.3, 0.28, 0.14, 0.05, 0.03, 0.03),
         "cloud": M(0.5, 0.5, 0.5, 0.55, 0.72, 0.8, 0.82, 0.85, 0.82, 0.72, 0.58, 0.52),
         "slp": M(1020, 1021, 1022, 1022, 1018, 1013, 1011, 1010, 1011, 1014, 1017, 1019),
         "lows": A(0.05), "gales": M(0.015, 0.014, 0.012, 0.008, 0.005, 0.004, 0.005, 0.008, 0.012, 0.018, 0.018, 0.016)}),
    # ---- Red Sea, Arabian Sea and the Gulf --------------------------------------
    R("Northern Red Sea and the Gulf of Suez", (20, 30), (32, 40), 2, 3,
      [(1, 12, "steady north-north-westerlies")],
      **{"from": M(335, 335, 335, 335, 335, 335, 335, 335, 335, 335, 335, 335), "kn": M(11, 11, 12, 12, 12, 14, 14, 14, 13, 11, 10, 10),
         "var": A(3), "rain": M(0.02, 0.02, 0.02, 0.01, 0.01, 0, 0, 0, 0, 0.01, 0.02, 0.02),
         "thunder": A(0.15), "snow": NO_SNOW, "fog": A(0.005),
         "cloud": M(0.25, 0.25, 0.22, 0.18, 0.12, 0.05, 0.05, 0.05, 0.06, 0.12, 0.2, 0.25),
         "slp": M(1017, 1016, 1014, 1012, 1010, 1007, 1005, 1006, 1009, 1012, 1015, 1017),
         "lows": A(0.01), "gales": A(0.0)}),
    R("Southern Red Sea and the Bab-el-Mandeb", (12, 20), (37, 44), 2, 3,
      [(10, 5, "SSE winds up the strait"), (6, 9, "NNW winds, the Tokar gap")],
      **{"from": M(155, 155, 155, 150, 160, 330, 330, 330, 330, 155, 155, 155), "kn": M(13, 13, 12, 9, 6, 8, 10, 10, 7, 8, 11, 13),
         "var": A(3), "rain": M(0.02, 0.02, 0.02, 0.02, 0.01, 0.01, 0.03, 0.04, 0.02, 0.01, 0.02, 0.02),
         "thunder": A(0.2), "snow": NO_SNOW, "fog": A(0.005),
         "cloud": M(0.3, 0.3, 0.28, 0.25, 0.2, 0.18, 0.3, 0.32, 0.22, 0.18, 0.22, 0.28),
         "slp": M(1013, 1012, 1011, 1010, 1008, 1006, 1005, 1005, 1007, 1009, 1011, 1013),
         "lows": A(0.01), "gales": A(0.0)}),
    R("Gulf of Aden and the Somali coast", (2, 16), (42, 58), 3, 2.5,
      [(6, 9, "SW monsoon, the Somali jet"), (11, 3, "NE monsoon"), (4, 5, "the monsoon's turn"), (10, 10, "the monsoon's turn")],
      **{"from": M(60, 70, 90, 120, 190, 220, 225, 225, 220, 90, 60, 55), "kn": M(12, 11, 8, 6, 10, 20, 24, 22, 16, 7, 10, 12),
         "var": M(4, 4, 4, 4, 5, 5, 5, 5, 5, 4, 4, 4),
         "rain": M(0.04, 0.03, 0.03, 0.05, 0.05, 0.04, 0.04, 0.04, 0.04, 0.06, 0.07, 0.05),
         "thunder": A(0.1), "snow": NO_SNOW, "fog": A(0.005),
         "cloud": M(0.3, 0.28, 0.3, 0.35, 0.38, 0.45, 0.5, 0.48, 0.42, 0.35, 0.32, 0.3),
         "slp": M(1012, 1011, 1010, 1009, 1007, 1005, 1004, 1004, 1006, 1008, 1010, 1012),
         "lows": A(0.01), "gales": A(0.0)}),
    R("Arabian Sea", (5, 24), (58, 76), 4, 2,
      [(6, 9, "SW monsoon"), (5, 5, "cyclone season before the monsoon"), (10, 10, "cyclone season after the monsoon"),
       (11, 2, "NE monsoon"), (3, 4, "the monsoon's turn")],
      **{"from": M(30, 40, 330, 290, 250, 240, 245, 250, 260, 350, 30, 30), "kn": M(10, 9, 7, 7, 10, 18, 21, 19, 13, 6, 9, 10),
         "var": A(4), "rain": M(0.03, 0.02, 0.02, 0.03, 0.08, 0.3, 0.35, 0.3, 0.2, 0.08, 0.06, 0.04),
         "thunder": M(0.05, 0.05, 0.05, 0.1, 0.2, 0.25, 0.15, 0.15, 0.2, 0.25, 0.15, 0.08), "snow": NO_SNOW,
         "fog": A(0.005), "cloud": M(0.25, 0.2, 0.2, 0.25, 0.35, 0.7, 0.8, 0.75, 0.6, 0.35, 0.3, 0.25),
         "slp": M(1013, 1012, 1011, 1009, 1006, 1003, 1002, 1003, 1006, 1009, 1012, 1013),
         "lows": A(0.02), "gales": A(0.0)}),
    R("The Persian Gulf", (23, 30.5), (47.5, 56.5), 1.5, 4,
      [(6, 7, "the summer shamal"), (11, 3, "winter shamals behind fronts"), (8, 10, "summer haze and humidity")],
      **{"from": M(320, 320, 320, 320, 320, 320, 320, 320, 320, 320, 320, 320), "kn": M(9, 9, 9, 8, 8, 12, 11, 9, 7, 7, 8, 9),
         "var": A(4), "rain": M(0.06, 0.05, 0.05, 0.03, 0.01, 0, 0, 0, 0, 0.01, 0.03, 0.06),
         "thunder": A(0.2), "snow": NO_SNOW,
         "fog": M(0.05, 0.05, 0.03, 0.02, 0.01, 0.01, 0.02, 0.04, 0.04, 0.03, 0.03, 0.05),
         "cloud": M(0.35, 0.35, 0.3, 0.25, 0.12, 0.05, 0.05, 0.06, 0.06, 0.1, 0.2, 0.35),
         "slp": M(1018, 1016, 1013, 1010, 1006, 1001, 998, 999, 1004, 1010, 1015, 1018),
         "lows": M(0.03, 0.03, 0.03, 0.02, 0.01, 0.01, 0.01, 0.01, 0.01, 0.01, 0.02, 0.03),
         "gales": M(0.006, 0.006, 0.005, 0.003, 0.002, 0.004, 0.004, 0.001, 0, 0.001, 0.003, 0.006)}),
    R("Gulf of Oman and the Strait of Hormuz", (22, 27), (56, 62), 1.5, 3.5,
      [(11, 3, "winter NW winds"), (6, 9, "the monsoon's fringe, humid southerlies")],
      **{"from": M(320, 320, 310, 290, 200, 180, 170, 180, 200, 300, 320, 320), "kn": M(8, 8, 7, 6, 6, 8, 9, 8, 6, 5, 7, 8),
         "var": A(4), "rain": M(0.05, 0.05, 0.04, 0.02, 0.01, 0.01, 0.02, 0.02, 0.01, 0.01, 0.02, 0.04),
         "thunder": A(0.2), "snow": NO_SNOW,
         "fog": M(0.02, 0.02, 0.02, 0.02, 0.02, 0.02, 0.03, 0.04, 0.03, 0.02, 0.02, 0.02),
         "cloud": M(0.3, 0.3, 0.28, 0.2, 0.12, 0.15, 0.22, 0.2, 0.12, 0.1, 0.18, 0.28),
         "slp": M(1017, 1015, 1013, 1010, 1006, 1001, 999, 1000, 1005, 1010, 1014, 1017),
         "lows": A(0.02), "gales": M(0.002, 0.002, 0.002, 0.001, 0, 0, 0, 0, 0, 0, 0.001, 0.002)}),
    # ---- Bay of Bengal and the Indian Ocean -------------------------------------
    R("Bay of Bengal and the Andaman Sea", (5, 23), (79, 95), 3, 2.5,
      [(6, 9, "SW monsoon rains"), (4, 5, "cyclone season before the monsoon"), (10, 12, "cyclone season after the monsoon"),
       (1, 3, "NE monsoon")],
      **{"from": M(30, 40, 200, 200, 215, 230, 240, 240, 230, 40, 30, 30), "kn": M(9, 7, 6, 7, 10, 14, 15, 14, 11, 7, 9, 9),
         "var": A(4), "rain": M(0.06, 0.05, 0.06, 0.1, 0.22, 0.4, 0.45, 0.42, 0.38, 0.3, 0.15, 0.08),
         "thunder": M(0.05, 0.05, 0.1, 0.2, 0.25, 0.2, 0.15, 0.15, 0.2, 0.25, 0.15, 0.08), "snow": NO_SNOW,
         "fog": M(0.03, 0.02, 0.01, 0.005, 0.005, 0.005, 0.005, 0.005, 0.005, 0.005, 0.01, 0.03),
         "cloud": M(0.3, 0.28, 0.3, 0.4, 0.6, 0.8, 0.85, 0.82, 0.75, 0.6, 0.45, 0.35),
         "slp": M(1014, 1013, 1011, 1009, 1006, 1002, 1001, 1002, 1005, 1009, 1012, 1014),
         "lows": A(0.03), "gales": A(0.0)}),
    R("Equatorial Indian Ocean and the Maldives", (-10, 5), (39, 95), 4, 1.5,
      [(12, 3, "the NE monsoon's tail, NW winds south of the line"), (5, 10, "SW monsoon, squalls")],
      **{"from": M(330, 330, 300, 270, 230, 220, 220, 220, 230, 260, 300, 320), "kn": M(5, 5, 4, 4, 7, 10, 11, 10, 8, 5, 4, 5),
         "var": A(4), "rain": M(0.3, 0.28, 0.28, 0.3, 0.3, 0.26, 0.24, 0.24, 0.26, 0.3, 0.32, 0.32),
         "thunder": A(0.25), "snow": NO_SNOW, "fog": A(0.005),
         "cloud": M(0.6, 0.58, 0.58, 0.6, 0.62, 0.62, 0.6, 0.6, 0.6, 0.62, 0.62, 0.62),
         "slp": M(1010, 1010, 1010, 1010, 1010, 1011, 1011, 1011, 1011, 1010, 1010, 1010),
         "lows": A(0.03), "gales": A(0.0)}),
    R("South Indian Ocean trades", (-28, -10), (45, 105), 5, 1.5,
      [(11, 4, "cyclone season"), (5, 10, "SE trades, the Mascarene high")],
      **{"from": M(110, 110, 115, 120, 125, 125, 125, 125, 125, 120, 115, 110), "kn": M(12, 12, 12, 13, 14, 15, 16, 16, 15, 14, 13, 12),
         "var": A(4), "rain": M(0.22, 0.24, 0.22, 0.18, 0.15, 0.14, 0.14, 0.12, 0.1, 0.1, 0.14, 0.18),
         "thunder": M(0.12, 0.12, 0.12, 0.08, 0.05, 0.04, 0.03, 0.03, 0.03, 0.04, 0.06, 0.1), "snow": NO_SNOW,
         "fog": A(0.005), "cloud": M(0.55, 0.56, 0.55, 0.52, 0.5, 0.5, 0.5, 0.48, 0.46, 0.46, 0.48, 0.52),
         "slp": M(1012, 1012, 1013, 1015, 1017, 1019, 1020, 1020, 1019, 1017, 1015, 1013),
         "lows": A(0.03), "gales": M(0.002, 0.002, 0.002, 0.002, 0.003, 0.004, 0.004, 0.004, 0.003, 0.002, 0.002, 0.002)}),
    R("Mozambique Channel and Madagascar", (-27, -10), (32, 50), 3, 2.5,
      [(12, 3, "the wet season, cyclones in the channel"), (5, 10, "SE trades and the dry season")],
      **{"from": M(30, 30, 60, 130, 150, 160, 160, 150, 140, 120, 60, 40), "kn": M(7, 7, 6, 8, 10, 11, 12, 11, 10, 8, 7, 7),
         "var": A(4), "rain": M(0.25, 0.25, 0.22, 0.15, 0.1, 0.08, 0.08, 0.07, 0.07, 0.08, 0.14, 0.22),
         "thunder": M(0.2, 0.2, 0.18, 0.12, 0.06, 0.04, 0.03, 0.03, 0.04, 0.06, 0.12, 0.18), "snow": NO_SNOW,
         "fog": A(0.01), "cloud": M(0.6, 0.6, 0.58, 0.5, 0.42, 0.4, 0.4, 0.38, 0.38, 0.42, 0.5, 0.58),
         "slp": M(1009, 1009, 1010, 1013, 1016, 1018, 1019, 1018, 1016, 1014, 1011, 1009),
         "lows": A(0.04), "gales": M(0.002, 0.002, 0.002, 0.003, 0.004, 0.005, 0.005, 0.005, 0.004, 0.003, 0.002, 0.002)}),
    R("Tasman Sea", (-44, -30), (147, 175), 4, 2,
      [(5, 9, "winter westerlies and east-coast lows"), (11, 3, "summer south-easterlies")],
      **{"from": M(160, 160, 180, 220, 240, 250, 250, 245, 230, 210, 180, 160), "kn": M(10, 10, 9, 10, 12, 13, 13, 13, 12, 11, 10, 10),
         "var": A(5), "rain": M(0.25, 0.27, 0.28, 0.3, 0.32, 0.33, 0.33, 0.32, 0.3, 0.28, 0.27, 0.25),
         "thunder": M(0.08, 0.08, 0.06, 0.04, 0.03, 0.02, 0.02, 0.02, 0.03, 0.05, 0.07, 0.08), "snow": NO_SNOW,
         "fog": A(0.02), "cloud": M(0.62, 0.62, 0.64, 0.65, 0.66, 0.66, 0.65, 0.64, 0.63, 0.62, 0.62, 0.62),
         "slp": M(1015, 1016, 1017, 1018, 1018, 1017, 1017, 1017, 1016, 1015, 1015, 1015),
         "lows": A(0.11), "gales": M(0.018, 0.018, 0.02, 0.024, 0.028, 0.03, 0.03, 0.03, 0.028, 0.024, 0.02, 0.018)}),
    # ---- Seams between DCM's own regions (the world theatre joins them) ------
    R("Subtropical South Indian Ocean and the Bight", (-40, -26), (35, 147), 5, 1.2,
      [(11, 3, "the Mascarene high"), (5, 9, "winter westerlies and cold fronts")],
      **{"from": M(110, 110, 120, 160, 250, 265, 270, 265, 250, 180, 130, 115), "kn": M(7, 7, 6, 5, 7, 9, 10, 9, 8, 6, 6, 7),
         "var": M(5, 5, 5, 5, 6, 6, 6, 6, 6, 5, 5, 5), "rain": M(0.12, 0.12, 0.14, 0.18, 0.22, 0.25, 0.25, 0.24, 0.2, 0.16, 0.13, 0.12),
         "thunder": M(0.05, 0.05, 0.04, 0.03, 0.02, 0.02, 0.02, 0.02, 0.02, 0.03, 0.04, 0.05), "snow": NO_SNOW,
         "fog": A(0.02), "cloud": M(0.5, 0.5, 0.52, 0.56, 0.6, 0.62, 0.62, 0.6, 0.58, 0.55, 0.52, 0.5),
         "slp": M(1019, 1019, 1020, 1021, 1022, 1023, 1024, 1024, 1023, 1021, 1020, 1019),
         "lows": M(0.05, 0.05, 0.06, 0.07, 0.09, 0.1, 0.1, 0.1, 0.09, 0.07, 0.06, 0.05),
         "gales": M(0.004, 0.004, 0.006, 0.01, 0.014, 0.018, 0.018, 0.018, 0.014, 0.01, 0.006, 0.004)}),
    R("Subtropical South Pacific and the Kermadecs", (-38, -28), (150, 225), 4, 1.2,
      [(11, 3, "the subtropical high"), (5, 9, "winter westerlies and fronts")],
      **{"from": M(100, 100, 110, 150, 240, 255, 260, 255, 240, 170, 120, 105), "kn": M(7, 7, 6, 6, 8, 9, 10, 9, 8, 7, 6, 7),
         "var": M(5, 5, 5, 5, 6, 6, 6, 6, 6, 5, 5, 5), "rain": M(0.14, 0.15, 0.16, 0.19, 0.23, 0.26, 0.26, 0.25, 0.21, 0.18, 0.15, 0.14),
         "thunder": M(0.06, 0.06, 0.05, 0.04, 0.03, 0.02, 0.02, 0.02, 0.03, 0.04, 0.05, 0.06), "snow": NO_SNOW,
         "fog": A(0.02), "cloud": M(0.52, 0.53, 0.55, 0.58, 0.62, 0.64, 0.64, 0.62, 0.6, 0.57, 0.54, 0.52),
         "slp": M(1017, 1017, 1018, 1019, 1020, 1021, 1021, 1021, 1020, 1019, 1018, 1017),
         "lows": M(0.05, 0.05, 0.06, 0.07, 0.09, 0.1, 0.1, 0.1, 0.09, 0.07, 0.06, 0.05),
         "gales": M(0.004, 0.004, 0.006, 0.01, 0.014, 0.018, 0.018, 0.018, 0.014, 0.01, 0.006, 0.004)}),
    R("Celtic Sea, the Irish Sea and the Channel", (48, 56), (-12, 1), 3, 2,
      [(10, 3, "Atlantic gales"), (5, 8, "summer westerlies")],
      **{"from": M(235, 240, 250, 270, 290, 280, 260, 250, 240, 230, 230, 235), "kn": M(11, 10, 8, 5, 4, 4, 5, 5, 6, 8, 10, 11),
         "var": M(6, 6, 5, 5, 4, 4, 4, 4, 5, 5, 6, 6), "rain": M(0.38, 0.33, 0.31, 0.26, 0.24, 0.22, 0.23, 0.26, 0.3, 0.36, 0.39, 0.4),
         "thunder": M(0.02, 0.02, 0.02, 0.03, 0.04, 0.05, 0.05, 0.05, 0.04, 0.03, 0.02, 0.02),
         "snow": M(0.1, 0.12, 0.06, 0.01, 0, 0, 0, 0, 0, 0, 0.02, 0.07),
         "fog": M(0.04, 0.04, 0.05, 0.07, 0.08, 0.07, 0.06, 0.06, 0.06, 0.05, 0.05, 0.04),
         "cloud": M(0.78, 0.75, 0.71, 0.66, 0.63, 0.63, 0.66, 0.66, 0.68, 0.74, 0.78, 0.8),
         "slp": M(1011, 1012, 1013, 1014, 1016, 1016, 1016, 1015, 1014, 1012, 1011, 1011),
         "lows": A(0.13), "gales": M(0.042, 0.037, 0.03, 0.016, 0.006, 0.003, 0.002, 0.005, 0.008, 0.028, 0.038, 0.042)}),
    R("Adriatic and Tyrrhenian Seas", (40, 46), (8.5, 20), 2.5, 2,
      [(11, 3, "bora and scirocco"), (6, 8, "summer calms and thunderstorms")],
      **{"from": M(30, 30, 40, 120, 150, 250, 300, 300, 250, 120, 50, 30), "kn": M(7, 7, 6, 4, 3, 3, 4, 4, 3, 4, 6, 7),
         "var": M(6, 6, 5, 5, 4, 4, 3, 3, 4, 5, 6, 6), "rain": M(0.24, 0.22, 0.22, 0.22, 0.18, 0.12, 0.07, 0.09, 0.16, 0.24, 0.28, 0.27),
         "thunder": M(0.08, 0.08, 0.1, 0.15, 0.22, 0.28, 0.3, 0.3, 0.28, 0.2, 0.12, 0.08),
         "snow": M(0.05, 0.05, 0.02, 0, 0, 0, 0, 0, 0, 0, 0.01, 0.04),
         "fog": M(0.04, 0.04, 0.04, 0.03, 0.02, 0.02, 0.01, 0.01, 0.02, 0.03, 0.04, 0.05),
         "cloud": M(0.55, 0.53, 0.52, 0.5, 0.42, 0.3, 0.2, 0.22, 0.35, 0.48, 0.56, 0.57),
         "slp": M(1018, 1017, 1015, 1013, 1014, 1015, 1014, 1014, 1016, 1017, 1017, 1018),
         "lows": A(0.1), "gales": M(0.02, 0.018, 0.014, 0.008, 0.003, 0.001, 0.001, 0.001, 0.004, 0.01, 0.016, 0.02)}),
    # ---- Land around the new seas (air bases; low priority, so coasts read as sea) ---
    R("The Indian subcontinent", (10, 30), (73, 88), 3, 0.6,
      [(6, 9, "the monsoon rains"), (4, 5, "pre-monsoon heat and storms"), (12, 2, "dry season, northern fog")],
      **{"from": M(30, 30, 270, 250, 230, 230, 240, 240, 240, 40, 30, 30), "kn": M(3, 3, 3, 4, 5, 6, 6, 5, 4, 3, 3, 3),
         "var": A(3), "rain": M(0.04, 0.04, 0.05, 0.08, 0.14, 0.35, 0.45, 0.42, 0.32, 0.12, 0.05, 0.03),
         "thunder": M(0.1, 0.1, 0.2, 0.3, 0.35, 0.25, 0.15, 0.15, 0.2, 0.25, 0.15, 0.1), "snow": NO_SNOW,
         "fog": M(0.12, 0.08, 0.03, 0.01, 0.01, 0.01, 0.01, 0.01, 0.01, 0.02, 0.05, 0.12),
         "cloud": M(0.2, 0.2, 0.22, 0.28, 0.35, 0.7, 0.82, 0.8, 0.65, 0.35, 0.22, 0.2),
         "slp": M(1016, 1014, 1012, 1008, 1004, 1000, 999, 1000, 1004, 1009, 1013, 1016),
         "lows": A(0.02), "gales": A(0.0)}),
    R("The Arabian Peninsula and the Levant", (15, 35), (34, 56), 3, 0.5,
      [(5, 9, "summer heat and dust"), (11, 3, "winter, fronts and the shamal")],
      **{"from": M(330, 330, 330, 330, 330, 330, 330, 330, 330, 330, 330, 330), "kn": A(5), "var": A(3),
         "rain": M(0.05, 0.05, 0.05, 0.03, 0.01, 0, 0, 0, 0, 0.01, 0.03, 0.05),
         "thunder": A(0.2), "snow": NO_SNOW, "fog": A(0.01),
         "cloud": M(0.3, 0.3, 0.28, 0.2, 0.1, 0.03, 0.03, 0.03, 0.04, 0.1, 0.2, 0.3),
         "slp": M(1019, 1017, 1014, 1011, 1008, 1003, 1000, 1001, 1006, 1011, 1015, 1018),
         "lows": A(0.02), "gales": A(0.0)}),
]


def B(id, word, south, season_start, count, boxes, cool_lat, recurve, share, names):
    return {"id": id, "word": word, "south": south, "seasonStart": season_start, "count": count,
            "boxes": [{"lat": [b[0], b[1]], "lon": [b[2], b[3]], "weight": b[4]} for b in boxes],
            "coolLat": cool_lat, "recurve": recurve, "typhoonShare": share, "names": names}


# Basins DCM's two theatres lack. Count: named storms (34 kn or more) per
# month (IBTrACS 1991-2020 shape); a box weight picks where each is born.
BASINS = [
    B("nio", "Cyclone", False, 1,
      M(0.1, 0.05, 0.05, 0.2, 0.7, 0.4, 0.15, 0.1, 0.2, 0.8, 1.1, 0.5),
      [(10, 18, 62, 72, M(0.3, 0.3, 0.3, 0.4, 0.6, 0.8, 0.5, 0.4, 0.4, 0.45, 0.35, 0.3)),
       (8, 17, 84, 93, M(0.7, 0.7, 0.7, 0.6, 0.4, 0.2, 0.5, 0.6, 0.6, 0.55, 0.65, 0.7))],
      M(20, 20, 21, 22, 23, 24, 24, 24, 23, 22, 21, 20),
      M(13, 13, 14, 15, 16, 18, 20, 20, 18, 16, 14, 13), 0.35,
      ["Anila", "Barsha", "Chandan", "Damini", "Ekta", "Gulmohar", "Himani", "Ira", "Jharna", "Kaveri",
       "Lalima", "Madhu", "Neela", "Oorja", "Pavani", "Ratna", "Sagarika", "Tara", "Urmila", "Vasudha"]),
    B("swio", "Cyclone", True, 7,
      M(2.3, 2.3, 1.6, 0.8, 0.25, 0.05, 0.03, 0.02, 0.05, 0.2, 0.5, 1.3),
      [(-15, -8, 52, 90, A(1.0)),
       (-20, -12, 38, 46, M(0.25, 0.25, 0.25, 0.1, 0, 0, 0, 0, 0, 0, 0.1, 0.2))],
      M(-27, -27, -26, -25, -24, -23, -23, -23, -24, -25, -26, -27),
      M(-19, -19, -18, -17, -16, -15, -15, -15, -16, -17, -18, -19), 0.5,
      ["Albine", "Bertine", "Clotilde", "Danitza", "Eunice", "Fanja", "Gelena", "Hellen", "Ines", "Josie",
       "Kalinka", "Lisette", "Maholy", "Nadia", "Odile", "Pelagie", "Rosita", "Sitrida", "Tania", "Valerie"]),
    # Born west of 104W: GCO's frame seam is at 101W, and DCM cannot carry
    # a storm across its seam, so East Pacific genesis starts a little west.
    B("epac", "Hurricane", False, 1,
      M(0.02, 0.01, 0.01, 0.01, 0.6, 2.2, 3.4, 3.7, 2.8, 1.8, 0.4, 0.05),
      [(10, 17, -125, -104, A(1.0))],
      M(22, 22, 22, 23, 24, 25, 26, 27, 27, 25, 23, 22),
      M(15, 15, 16, 17, 18, 20, 22, 23, 22, 19, 16, 15), 0.55,
      ["Adele", "Blanca", "Connie", "Dolores", "Eileen", "Francesca", "Gretchen", "Helga", "Ione", "Joyce",
       "Kirsten", "Lorraine", "Maggie", "Norma", "Orlene", "Patricia", "Rosalie", "Selma", "Toni", "Winnie"]),
]

# Rough interiors only (DCM slows lows and cyclones over land); never a sea.
LAND = [
    [8, 15, -12, 30], [-15, 5, 12, 30], [-30, -15, 15, 32], [15, 25, -12, 32], [-10, 5, 30, 38],
    [18, 23, 44, 55], [23, 30, 38, 47], [15, 28, 74, 80], [20, 28, 80, 86], [28, 38, 52, 70], [40, 55, 55, 75],
    [-25, -3, -60, -45], [-10, 5, -75, -50], [-40, -25, -68, -60], [35, 58, -120, -100], [60, 70, -160, -141],
    [62, 82, -50, -25],
]


def document():
    return {
        "format": FORMAT,
        "kind": "climatological",
        "id": "sest-world",
        "name": "World weather",
        "note": "GCO world weather: DCM's Pacific and Atlantic theatres plus the regions and basins below. "
                "Written by integration/world-sandbox/world_climate.py; read by SEST Runtime (WorldClimate.cs).",
        "licence": "CC BY-NC-ND 4.0, SocRefleX27 / SEST-DEV (campaign configuration, LICENSE.md section 2); "
                   "SEST-set values, no third-party data copied",
        "method": "Monthly normals (about 1991-2020) set by hand from the references in sources, in the scale of "
                  "Dynamic Campaign Mod's own regions; not computed from a dataset.",
        "sources": SOURCES,
        "include": list(INCLUDES),
        "steering": STEERING,
        "fallback": FALLBACK,
        "regions": REGIONS,
        "basins": BASINS,
        "land": LAND,
    }


def _number(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)


def _months(errors, where, values, lo, hi):
    if not isinstance(values, list) or len(values) != 12:
        errors.append(f"{where}: 12 monthly values are needed")
        return
    for v in values:
        if not _number(v) or v < lo or v > hi:
            errors.append(f"{where}: {v!r} is outside {lo}..{hi}")
            return


def _span(errors, where, pair, lo, hi, width):
    if not isinstance(pair, list) or len(pair) != 2 or not all(_number(v) for v in pair):
        errors.append(f"{where}: needs [min, max]")
        return
    a, b = pair
    if a < lo or b > hi or b <= a or b - a > width:
        errors.append(f"{where}: [{a}, {b}] must be increasing, within {lo}..{hi} and at most {width} wide")


def _keys(errors, where, row, allowed, required):
    if not isinstance(row, dict):
        errors.append(f"{where}: not an object")
        return False
    extra = set(row) - set(allowed)
    missing = set(required) - set(row)
    if extra:
        errors.append(f"{where}: unknown field(s) {sorted(extra)}")
    if missing:
        errors.append(f"{where}: missing field(s) {sorted(missing)}")
    return not extra and not missing


def _climate(errors, where, row):
    for f in FIELDS:
        _months(errors, f"{where} {f}", row.get(f), *LIMITS[f])


def check(doc):
    """Every reason the runtime would reject this document (empty when fine)."""
    errors = []
    top = ("format", "kind", "id", "name", "note", "licence", "method", "sources", "include", "steering",
           "fallback", "regions", "basins", "land")
    if not _keys(errors, "file", doc, top, ("format", "kind", "id", "name", "regions")):
        return errors
    if doc["format"] != FORMAT:
        errors.append(f'format is not "{FORMAT}"')
    if doc["kind"] != "climatological":
        errors.append('kind must be "climatological" (the only kind this format carries)')
    if not isinstance(doc["id"], str) or not doc["id"].startswith("sest-") or not 6 <= len(doc["id"]) <= 32 \
            or any(c not in "abcdefghijklmnopqrstuvwxyz0123456789-" for c in doc["id"]):
        errors.append("id must be sest- and up to 32 of a-z, 0-9 and -")
    if not isinstance(doc["name"], str) or not 1 <= len(doc["name"]) <= 40:
        errors.append("name must be 1-40 characters")
    for inc in doc.get("include", []):
        if inc not in INCLUDES:
            errors.append(f"include: {inc!r} is not one of {list(INCLUDES)}")
    st = doc.get("steering")
    if st is not None and _keys(errors, "steering", st, ("ridgeN", "westerlyN", "ridgeS", "westerlyS"),
                                ("ridgeN", "westerlyN", "ridgeS", "westerlyS")):
        _months(errors, "steering ridgeN", st["ridgeN"], 5, 50)
        _months(errors, "steering westerlyN", st["westerlyN"], 0, 40)
        _months(errors, "steering ridgeS", st["ridgeS"], -50, -5)
        _months(errors, "steering westerlyS", st["westerlyS"], 0, 40)
    if "fallback" in doc and _keys(errors, "fallback", doc["fallback"], FIELDS, FIELDS):
        _climate(errors, "fallback", doc["fallback"])
    regions = doc["regions"]
    if not isinstance(regions, list) or not 1 <= len(regions) <= 96:
        errors.append("regions must hold 1 to 96 regions")
        regions = []
    names = set()
    for i, r in enumerate(regions):
        where = f"region {i + 1}"
        if not _keys(errors, where, r, ("name", "lat", "lon", "feather", "priority", "regimes") + FIELDS,
                     ("name", "lat", "lon", "feather", "priority") + FIELDS):
            continue
        name = r["name"]
        if not isinstance(name, str) or not 1 <= len(name) <= 60 or name in names:
            errors.append(f"{where}: name must be 1-60 characters and unique")
        names.add(name)
        where = f"region {name}"
        _span(errors, f"{where} lat", r["lat"], -90, 90, 180)
        _span(errors, f"{where} lon", r["lon"], -360, 360, 360)
        if not _number(r["feather"]) or not 0 <= r["feather"] <= 15:
            errors.append(f"{where}: feather must be 0-15")
        if not _number(r["priority"]) or not 0.1 <= r["priority"] <= 10:
            errors.append(f"{where}: priority must be 0.1-10")
        _climate(errors, where, r)
        for g in r.get("regimes", []):
            if not (isinstance(g, list) and len(g) == 3 and isinstance(g[0], int) and isinstance(g[1], int)
                    and 1 <= g[0] <= 12 and 1 <= g[1] <= 12 and isinstance(g[2], str) and 1 <= len(g[2]) <= 60):
                errors.append(f"{where}: a regime is [first month, last month, name of up to 60 characters]")
    basins = doc.get("basins", [])
    ids = set()
    for i, b in enumerate(basins if isinstance(basins, list) else []):
        where = f"basin {i + 1}"
        if not _keys(errors, where, b, ("id", "word", "south", "seasonStart", "count", "boxes", "coolLat", "recurve",
                                         "typhoonShare", "names"),
                     ("id", "word", "south", "seasonStart", "count", "boxes", "coolLat", "recurve", "typhoonShare", "names")):
            continue
        bid = b["id"]
        if not isinstance(bid, str) or not 1 <= len(bid) <= 16 or bid in ids or bid in ("wpac", "south", "atlantic"):
            errors.append(f"{where}: id must be 1-16 characters, unique and not one of DCM's (wpac, south, atlantic)")
        ids.add(bid)
        where = f"basin {bid}"
        if b["word"] not in ("Cyclone", "Typhoon", "Hurricane"):
            errors.append(f"{where}: word must be Cyclone, Typhoon or Hurricane")
        if not isinstance(b["south"], bool):
            errors.append(f"{where}: south must be true or false")
        if not isinstance(b["seasonStart"], int) or not 1 <= b["seasonStart"] <= 12:
            errors.append(f"{where}: seasonStart must be a month 1-12")
        _months(errors, f"{where} count", b["count"], 0, 8)
        lat_lo, lat_hi = (-40, 0) if b["south"] is True else (0, 40)
        _months(errors, f"{where} coolLat", b["coolLat"], lat_lo, lat_hi)
        _months(errors, f"{where} recurve", b["recurve"], lat_lo, lat_hi)
        if not _number(b["typhoonShare"]) or not 0 <= b["typhoonShare"] <= 1:
            errors.append(f"{where}: typhoonShare must be 0-1")
        if not isinstance(b["names"], list) or not 1 <= len(b["names"]) <= 64 or \
                not all(isinstance(n, str) and 1 <= len(n) <= 24 and n.isascii() for n in b["names"]):
            errors.append(f"{where}: names must be 1-64 ASCII names of up to 24 characters")
        boxes = b["boxes"]
        if not isinstance(boxes, list) or not 1 <= len(boxes) <= 8:
            errors.append(f"{where}: boxes must hold 1 to 8 boxes")
            continue
        for j, box in enumerate(boxes):
            bw = f"{where} box {j + 1}"
            if not _keys(errors, bw, box, ("lat", "lon", "weight"), ("lat", "lon", "weight")):
                continue
            _span(errors, f"{bw} lat", box["lat"], lat_lo, lat_hi, 40)
            _span(errors, f"{bw} lon", box["lon"], -360, 360, 120)
            _months(errors, f"{bw} weight", box["weight"], 0, 5)
    land = doc.get("land", [])
    if not isinstance(land, list) or len(land) > 64:
        errors.append("land must hold at most 64 boxes")
        land = []
    for i, box in enumerate(land):
        if not (isinstance(box, list) and len(box) == 4 and all(_number(v) for v in box)
                and -90 <= box[0] < box[1] <= 90 and -360 <= box[2] < box[3] <= 360 and box[3] - box[2] <= 360):
            errors.append(f"land box {i + 1}: [latMin, latMax, lonMin, lonMax], increasing")
    return errors


def render(doc):
    return json.dumps(doc, indent=1, ensure_ascii=True) + "\n"


def write(folder):
    """Write sest-climate.json into a campaign folder; checked first."""
    doc = document()
    errors = check(doc)
    if errors:
        raise ValueError("; ".join(errors))
    path = Path(folder) / FILE_NAME
    path.write_text(render(doc), encoding="utf-8", newline="\n")
    return path


def main(argv):
    if len(argv) == 3 and argv[1] == "--check":
        errors = check(json.loads(Path(argv[2]).read_text(encoding="utf-8")))
        for e in errors:
            print(e)
        return 1 if errors else 0
    if len(argv) == 2:
        print(write(argv[1]))
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv))
