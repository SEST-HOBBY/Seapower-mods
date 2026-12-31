"""The exhaust trail of the Hornet family and the F-35C.

Their authors give them the F-4J Phantom's or the Mirage F1's smoke emitter.
Both draw the game's sooty trail (material fx_contrail, texture
contrail_rgba_dirty), dark brown below contrail height. The game's own Hornet
emitter, usn_fa-18_smokeemitter, draws the light turbofan trail (fx_turbofan,
contrail_rgba_clean) that its F/A-18A, F-15C and F-14A leave. Owner, 30 Dec
2026: "why are Super Hornet smoke trails black"; the fix was offered and
accepted the same day.
"""
import re
import sys

HORNET = "aircraft/particles/usn_fa-18_smokeemitter"
SOOTY = ("aircraft/particles/usn_f-4j_smokeemitter", "aircraft/particles/fr_f1_smokeemitter")


def hornet_trail(text: str, source_name: str) -> str:
    """The unit's one ExhaustSmoke line set to the game's Hornet emitter."""
    found = re.findall(r"(?m)^ExhaustSmoke=(\S+)[ \t]*$", text)
    if len(found) != 1:
        sys.exit(f"{source_name}: expected one ExhaustSmoke line, found {len(found)}")
    if found[0] == HORNET:
        return text
    if found[0] not in SOOTY:
        sys.exit(f"{source_name}: the author changed the exhaust trail to {found[0]}; "
                 "review common/exhaust.py (the author may have mended it)")
    return re.sub(r"(?m)^ExhaustSmoke=\S+", "ExhaustSmoke=" + HORNET, text, count=1)
