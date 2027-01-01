"""Which GCO nation stands for which country of the real map.

The 44 nations are WorldSidesRules.Order (the Runtime). A dependency goes with
its country, and a country with no navy of its own in GCO goes with the one the
land war already has it follow (Finland with Norway, the Baltic states with
Poland, Belarus with Russia). Every other country is not in the war: roads
there are drawn, and nobody drives through."""

NATION = {
    "US": ["US", "PR", "GU", "MP", "VI", "AS", "UM"],
    "Australia": ["AU", "CX", "CC", "NF"], "Japan": ["JP"],
    "France": ["FR", "GP", "MQ", "GF", "RE", "YT", "NC", "PF", "PM", "WF", "BL", "MF"],
    "Italy": ["IT"],
    "UK": ["GB", "GI", "FK", "BM", "IO", "SH", "GG", "JE", "IM", "KY", "VG", "TC", "MS", "AI"],
    "Norway": ["NO", "SJ", "BV", "FI", "AX"], "Spain": ["ES"], "Germany": ["DE"],
    "Netherlands": ["NL", "AW", "CW", "SX", "BQ"], "Greece": ["GR"],
    "Poland": ["PL", "EE", "LV", "LT"], "Turkey": ["TR"], "Sweden": ["SE"],
    "Belgium": ["BE"], "Denmark": ["DK", "FO", "GL"], "Canada": ["CA"],
    "South_Korea": ["KR"], "Philippines": ["PH"], "Thailand": ["TH"],
    "NewZealand": ["NZ", "CK", "NU", "TK"], "RoC": ["TW"], "Israel": ["IL"],
    "UAE": ["AE"], "Qatar": ["QA"], "Kuwait": ["KW"], "Saudi": ["SA"],
    "Brazil": ["BR"], "India": ["IN"], "Egypt": ["EG"], "Chile": ["CL"],
    "Morocco": ["MA"], "Nigeria": ["NG"], "Kenya": ["KE"],
    "China": ["CN", "HK", "MO"], "Russia": ["RU", "BY"], "Iran": ["IR"],
    "North_Korea": ["KP"], "Vietnam": ["VN"], "Indonesia": ["ID"],
    "Pakistan": ["PK"], "Algeria": ["DZ"], "South_Africa": ["ZA"],
    "Singapore": ["SG"],
}
BY_ISO = {iso: nation for nation, isos in NATION.items() for iso in isos}

# Natural Earth gives no two-letter code for a few bases and borders inside
# another country; the ground there is the country's around it.
BY_ADM0 = {"USG": "US", "ESB": "UK", "WSB": "UK", "KAB": "", "BRI": "Brazil", "CSI": "Australia",
           "ATC": "Australia", "CLP": "France", "KNM": "North_Korea", "CNM": "", "CYN": "", "KAS": ""}


def nation_of(iso: str, adm0: str = "") -> str:
    return BY_ISO.get(iso) or BY_ADM0.get(adm0, "")
