"""The plain C-17A transport, for own_aircraft.py.

The collection's C-17As (usaf_c-17a_rd of FAMM and MACE Loadouts, 3849836588, and
MNO's raaf_c-17a_rd) are missile carriers: they attack. Dynamic Campaign Mod takes
every squadron of a transport type into the airlift, where it flies supplies and
nothing else, so GCO's airlift needs a C-17A of its own (landings_airlift.py;
owner, 2 January 2027: "none of our transport seems to feature commercial craft
or upgraded C-17 type vehicle").

usaf_c-17a: IN SERVICE, the author's aircraft without its pallets, its fits and
their datalink, and with the role of a transport. The squadrons are of the eight
air forces that fly it (en.wikipedia.org/wiki/Boeing_C-17_Globemaster_III, read 2
January 2027); all wear the model's US Air Force grey, the only paint there is.
Range: 2,420 nmi with 71.2 t and 6,230 nmi empty (the same article), which makes
about 3,100 with the 58 t GCO loads; the author's 2,400 is that with the full load.
"""


def squadron(name, callsign, nation, since):
    return {"name": f"C-17A {name},C-17A", "callsign": callsign, "nation": nation, "since": since}


OWN = {
    "usaf_c-17a": {
        "base": "usaf_c-17a_rd", "nation": "US", "since": 1995,
        "type": "Transport", "name": "C-17A Globemaster III,C-17A",
        "description": "The US Air Force's main airlifter since 1995: 77 tonnes at most, a main battle tank or 100 "
                       "paratroopers, from runways of little more than a kilometre. Britain, Australia, Canada, India, "
                       "Qatar, the Emirates and Kuwait fly it too, and twelve nations share three at Papa in Hungary. "
                       "In Global Command Operations it flies the airlift. This one carries no weapons. It wears US Air "
                       "Force grey whoever flies it, the only paint the model has.",
        "squadron": "C-17A 437th AW Charleston,C-17A", "callsign": "Reach",
        "squadrons": [
            squadron("62nd AW McChord", "Moose", "US", 1999),
            squadron("99 Sqn RAF", "Ascot", "UK", 2001),
            squadron("36 Sqn RAAF", "Stallion", "Australia", 2006),
            squadron("429 Sqn RCAF", "Canforce", "Canada", 2007),
            squadron("81 Sqn IAF", "Skylord", "India", 2013),
            squadron("Qatar Emiri Air Force", "Amiri", "Qatar", 2009),
            squadron("UAE Air Force", "Falcon", "UAE", 2011),
            squadron("Kuwait Air Force", "Kuwait", "Kuwait", 2014),
        ],
        "keys": {
            "AI": {"Role": "Transport"},
            "Performance": {"SpeedAndRange_Cruise": "0.74,3100"},
            "SensorSystems": {"NumberOfSensorSystems": "2"},
            "WeaponSystems": {"AvailableLoadouts": "Empty"},
        },
    },
}
