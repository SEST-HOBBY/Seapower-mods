"""Aircraft a GCO nation flies that no mod carries under that nation.

Dynamic Campaign Mod (DCM) sells a nation the aircraft its catalogue lists for
it, and an air base start may take only those. Its lane cover order counts only
fixed-wing aircraft with the MPA or ASW role (Lanes.PatrolAircraft, 1.0.7), and
a start whose squadrons have none gets no first order at all. Germany's list
held Eurofighters, helicopters and transports, so a start at Nordholz, the
German Navy's patrol base, could not have done its first task.

Each entry gives an author's aircraft a second id of ours under the nation that
flies it: one #!alias line, so the author's own unit is what the game loads
(with MNO's fixes to it), plus our squadrons and name. Nothing of the author's
is copied. The catalogue then finds it like any other unit.

Germany: eight P-8A on order for Marinefliegergeschwader 3 "Graf Zeppelin" at
Nordholz, the first delivered in the autumn of 2025, three there by June 2026,
the last due by 2029 (Janes, FlightGlobal). The model has no German paint: it
wears the author's US Navy grey (USN.png).

    python3 integration/world-sandbox/own_aircraft.py   # write the files
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "world-sandbox" / "SEST_World_Campaign"

OWN = {
    "ger_p-8a": {
        "base": "usn_p8", "nation": "Germany", "since": 2025,
        "type": "ASW Aircraft,Maritime Patrol", "name": "P-8A Poseidon (Germany),P-8A",
        "description": "The German Navy's P-8A Poseidon replaces the P-3C Orion. Eight are on order for "
                       "Marinefliegergeschwader 3 'Graf Zeppelin' at Nordholz, near Cuxhaven, which hunts submarines "
                       "and watches shipping in the North Sea, the Baltic and the North Atlantic.",
        "squadron": "P-8A MFG 3 'Graf Zeppelin',P-8A", "callsign": "Zeppelin",
        "livery": ("aircraft/P8_Poseidon/Upgrade/Liveries/", "USN.png"),
    },
}


def write(pack=PACK):
    """The alias and squadrons files, and the names added to the pack's
    aircraft_names.ini. Stops when an author's unit is gone."""
    out = pack / "aircraft"
    out.mkdir(parents=True, exist_ok=True)
    names = pack / "language_en" / "aircraft_names.ini"
    text = names.read_text(encoding="utf-8") if names.exists() else ""
    for ours, a in OWN.items():
        if not sorted((ROOT / "mods-source").glob(f"*/aircraft/{a['base']}.ini")):
            raise SystemExit(f"own_aircraft.py: no mod has aircraft/{a['base']}.ini any more")
        (out / f"{ours}.ini").write_text(f"#!alias aircraft/{a['base']}.ini\n", encoding="utf-8")
        folder, livery = a["livery"]
        body = (f"ServiceDate={a['since']}\nResourcesLiveryFolder={folder}\nLiveryTexture={livery}\n"
                f"Nation={a['nation']}\n")
        (out / f"{ours}_squadrons.ini").write_text(
            f"# MNO: {a['base']} under {a['nation']}'s flag (integration/world-sandbox/own_aircraft.py)\n"
            f"# The aircraft itself is loaded from its author's own mod.\n"
            f"[General]\nNationFlagReference=Flag1\nNumberOfSquadrons=1\n\n"
            f"[Default]\n{body}\n[Squadron1]\n{body}", encoding="utf-8")
        text = re.sub(rf"(?ms)^\[{re.escape(ours)}\]\n.*?(?=^\[|\Z)", "", text).rstrip("\n")
        text += ("\n\n" if text else "") + (
            f"[{ours}]\nType={a['type']}\nDefault={a['name']}\nDefaultDescription={a['description']}\n"
            f"Squadron1={a['squadron']}\nCallsigns=Squadron1,{a['callsign']}\n")
    names.parent.mkdir(parents=True, exist_ok=True)
    names.write_text(text, encoding="utf-8")


if __name__ == "__main__":
    write()
