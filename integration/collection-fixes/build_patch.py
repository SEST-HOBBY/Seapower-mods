#!/usr/bin/env python3
"""Build SEST Collection Fixes: the surgical overrides from the collection audit.

docs/collection-interop-audit.md examined every contested file across the 133
mods. Eleven of its findings were fixed by measured load-order moves (see
data/load-order.tokens.txt); the rest are value-level defects where no order
can win — the right stats are split across two mods, or every shipped copy has
the same bug. Those become overrides here, at the top of the order where the
SEST invariant guarantees they win.

Every file is a clone of one proven donor with the minimum deltas, each guarded
so an upstream change to the donor fails the build loudly instead of silently
shipping a stale merge. The audit cohort that justifies each fix is cited
inline — the full evidence (what each mod shipped, what was measured, what the
alternatives cost) lives in docs/collection-interop-audit.md.

Every other AIM-424 in the collection (usn_aim-424, the YF-23's and the FQ-44
Fury's) is given SEST's own flight model and model block by an Anchor Chain
#!extend in ammunition_overwrite/, read from integration/common/aim424.py at
build time (build_aim424, the player's decision of 14 Oct 2026).

Fifteen enemy missiles that a mod left on another weapon's model (Red Storm
Arsenal's Nasir on the game's AGM-84 Harpoon; the PLAN Submarines YJ-18, the
Akula's Kalibr and the Tu-95's Kh-55s on the Tomahawk; and others) are drawn
with a model of their own family that a mod or the game already ships, by one
#!extend each in ammunition_overwrite/ that sets model and effect-position
keys only (build_missile_models, MISSILE_MODELS; 15 Nov 2026). The two KD-88
rounds wait for a folder check on the PC (MISSILE_MODELS_DEFERRED).

Usage (repo root):  python3 integration/collection-fixes/build_patch.py
"""
import functools
import json
import re
import sys
import textwrap
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODS = ROOT / "mods-source"
OUT = Path(__file__).resolve().parent / "SEST_Collection_Fixes"

sys.path.insert(0, str(ROOT / "integration"))
from common.ras import LAND_ATTACK, LONG_RANGE_SAM, tag_ammunition  # noqa: E402
from common import combat  # noqa: E402
from common import quotes  # noqa: E402
from common import airbase  # noqa: E402
from common import unrep_rounds  # noqa: E402
from common import drift  # noqa: E402
from common import flags  # noqa: E402
from common import aim424  # noqa: E402

# SEST Replenishment At Sea meters every heavy ship-launched strike and
# area-SAM round under a counted SEST_ supply category (the rule and its
# reasons are in integration/common/ras.py). Six of those rounds are files
# THIS pack ships, and two packs cannot ship one path, so the tag rides in
# this pack's copy instead of that pack's. It is not a fix and changes nothing
# about how the round flies: it only means an auxiliary has to stock the
# category to hand the round over. integration/replenishment/build_patch.py
# checks both ways that this table and its derived rule agree, so a round
# that stops qualifying fails the build rather than staying tagged.
RAS_METERED = {
    "usn_rgm_184a": LAND_ATTACK,
    "usn_rim-161b": LONG_RANGE_SAM,
    "usn_rim-161c": LONG_RANGE_SAM,
    "usn_rim-161d": LONG_RANGE_SAM,
    "usn_rim-174a": LONG_RANGE_SAM,
}


def ras_meter(text, name):
    """(text, header note) with this round's SEST Replenishment tag in place."""
    if name not in RAS_METERED:
        return text, ""
    if re.search(r"^SupplyCategory\s*=", text, re.M):
        sys.exit(f"{name}: upstream now declares a SupplyCategory - re-check "
                 "RAS_METERED against it before adding a second one")
    category = RAS_METERED[name]
    return (tag_ammunition(text, category, name),
            f"\nSupplyCategory={category} added for SEST Replenishment At Sea,\n"
            "which meters this round; not a fix, see RAS_METERED in the builder.")

INFO_INI = """\
[Language_en]
Name=SEST Collection Fixes
Description=Value-level corrections from the collection-wide override audit: \
gives the Buk-M3 battery its author's 120 s reload under a launcher name of \
its own, points the Topol-M and DF-41 trucks at the launcher section their mod \
defines so they can fire, \
restores the vanilla-fidelity AGM-88 HARM the F-16 fleet was authored against, \
opens the GBU-53/B StormBreaker's 200-ft release window to 500-45000 ft, \
returns the GBU-12D and GBU-24 to conventional Paveway behaviour, makes the \
B-2's ADM-160 MALD decoy glide at its release height instead of skimming the \
sea, gives the \
ESSM its only ECCM bonuses, re-unites the AC-130's 30mm definition with \
Euromod's ballistics, lifts the Hellfire's 2000-ft launch ceiling for the \
gunship, fixes AIM-9L/M impact size and speed-penalty keys, raises the \
AIM-9X turn rate, sharpens the GBU-39 SDB to its author's 1.5 m CEP, gives \
the KD-88 its 108 nm range and the AKF-98A its active-radar seeker, restores \
the eight Nimitz Expanded carriers with the CVN-70 typo fixed, keeps the \
Nimitz (2000s)'s type, class and hull names now that the retired mod that \
alone supplied them is gone, and repairs the MH-60R's dangling Penguin seat \
reference, gives the MH-60R an 816 \
Squadron RAN squadron under the Australian flag and returns the S-70B-2 to \
the Australian flag it only ever flew under, restores the loft angle the \
SM-3, SM-6 and PAC-3 MSE had commented out, brings the SM-3's \
unreachable 220,000-ft target floor down to 150,000 ft, where the \
ballistic threats it exists to intercept actually fly, and gives the SM-3 \
the 100 nm / 90 deg seeker, 50 nm terminal handover and launch profile its \
author ships in the Euromod Anchorchain Expansion, so it homes the same \
with or without the Anchor Chain preloader, gives every other AIM-424 in \
the collection (usn_aim-424, the YF-23's and the FQ-44 Fury's) SEST's own \
AIM-424 flight model and model block through Anchor Chain #!extend files, \
which need the preloader, sets the collection's five \
large airbases (Modern Chinese, PLAAF airlift, Modern Russian, Modern PLAN \
large and US) to the game's own launch-rate values - spawn interval, ground \
crews, park slots, taxi speed - where the mods dropped or lowered them, \
and registers to the Russian Federation instead of the USSR, through \
#!extend stubs that set only their Nation, the collection's post-1991, \
Russian-built ships and submarines (the Gorshkov and Grigorovich frigates, \
the Steregushchiy, Gremyashchiy and Buyan-M corvettes and the Yasen, \
Belgorod, Borei and Improved Kilo boats), the modern Russian refits of \
Soviet-built ships (the Kuznetsov's 2016 fit, Admiral Nakhimov, Marshal \
Ustinov, the Nanuchka III Smerch, the R-60 and the REDFOR mod's Smetlivy), \
the Akulas, Oscar IIs and Grishas launched after 1991, the Sierra II Pskov \
and Admiral Chabanenko (launched in 1992 and 1994), and the aircraft of \
post-1991 Russian types and upgrades (the Su-57, Su-35S, Su-30SM, Su-33, MiG-31BM, \
MiG-29K, MiG-35, A-50U and their like); Soviet-era fits and Cold War \
aircraft stay Soviet. Generated by \
integration/collection-fixes/build_patch.py; must load above every workshop mod.

[Compatibility]
ApproximateVersion=0.9.3
"""


def read(mod, rel):
    src = MODS / mod / rel
    if not src.exists():
        sys.exit(f"donor missing (re-export {mod}?): {src}")
    return src.read_text(encoding="utf-8-sig", errors="replace")


def write(rel, text, header):
    dst = OUT / rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    banner = "".join(f"# {line}\n" for line in header.splitlines())
    dst.write_text(banner + text, encoding="utf-8")


def edit(text, pattern, repl, expect, ctx):
    """Regex-sub with an exact match-count guard (the SEAD260 lesson: never
    splice against a file you have not just re-verified)."""
    out, n = re.subn(pattern, repl, text, flags=re.M)
    if n != expect:
        sys.exit(f"{ctx}: pattern {pattern!r} matched {n} times, expected {expect} "
                 "- donor changed upstream, rebase this fix")
    return out


# --------------------------------------------------- SM-3 overwrite fold
# The Euromod SM-3s (usn_rim-161b/c/d) keep their guidance in two places.
# The base file in 3629144864 carries a stub: an 18 s unguided first phase
# (14 s on the D), an 8 nm terminal handover, a 10 nm / 30 deg IR seeker,
# and LaunchTurnRate and TimeLimited commented out. The author's real values
# sit in the Euromod Anchorchain Expansion (3784474738), in
# ammunition_overwrite/usn_rim-161*_OVWR.ini - and that folder is read only
# by the Anchor Chain preloader, whose install data/mod-catalog.json records
# as unverified (known_missing_dependencies). Without it the round homes on
# the stub: a seeker that sees 10 nm and takes over from midcourse at 8.
#
# So the overwrite's flight model is folded into the base file, and the
# round flies the same with or without the preloader. Every value below is
# the overwrite's; nothing is invented. The builder re-reads the overwrite
# on every build and fails if the author changes anything in it that bears
# on flight - a copied value, a declined one, one that agrees with the base
# file, or a key it did not set before.
#
# MaxLoftAngle is 90.0, the overwrite's value, not the 85.0 on the line the
# author commented out in the base file (which this pack un-commented
# first). Three reasons. With the preloader the overwrite puts 90.0 back on
# top of whatever this pack ships, so 85.0 would leave the one flight-model
# key on which the two configurations still differ. The overwrite has
# carried 90.0 and LaunchTurnRate=5 together since the first export: a Mk 41
# cell fires straight up, and a vertical loft asks nothing of a launch turn
# that slow. And the SM-6 overwrites repeat their base files' commented
# 80.0, so the SM-3's different figure reads as a revision, not a slip.
# The difference in flight is small - a 5 deg lean is under 3 nm of ground
# in a climb to 200,000 ft - and 90.0 is a value the engine flies: a dozen
# other shipped files use it, among them Euromod's own ger_3DDS and
# usn_ircps and the collection's SLBMs (JL-3, R-29RMU, Trident, M51).
SM3_OVERWRITE = "3784474738"
SM3_OVWR_VALUES = {
    "InitialFlightPhaseDuration": "5",
    "MaxLoftAngle": "90.0",
    "TerminalApproachDist": "50.0",
    "SeekerFOV": "90",
    "SeekerPassiveRange": "100",
    # Commented out in the base file; the B has no TimeLimited line at all.
    "LaunchTurnRate": "5",
    "TimeLimited": "True",
}
# Where the overwrite gives one round its own figure. 27 Sep export: the
# author took the Block IIA's (usn_rim-161c) loft from 90.0 to 75.0 and left
# the B and the D at 90.0, so the C folds 75.0.
SM3_OVWR_PER_ROUND = {
    "MaxLoftAngle": {"usn_rim-161c": "75.0"},
}


def sm3_value(key, name):
    """The overwrite's value of key for this round."""
    return SM3_OVWR_PER_ROUND.get(key, {}).get(name, SM3_OVWR_VALUES[key])
# Keys the overwrite sets that this pack knowingly does not copy, with the
# overwrite's value per round (a round not listed must not set the key).
# MaxFlightTime: the overwrite gives the D 3000 s, and since the 25 Oct 2026
# export the B and C as well. This pack sizes the flight times to each
# block's declared range (600/600/900, main() below) rather than a figure
# that would let the round fly for fifty minutes on every install. With the
# preloader the overwrite still applies on top, and the rounds then fly
# 3000 s whatever this pack ships.
# The five seeker keys: since the 28 Oct 2026 export the IIA and IIB
# overwrites (the C and the D; the B has none) carry an [ExtendedGuidance]
# section - SeekerProfile=IIR_Imaging, SeekerTrackRate=50,
# IRBackgroundRejection=0.8, IRBrightnessRejection=0.6, IRShapeRejection=0.25
# - which ini_values() reads as overwrite keys like any other. Declined, the
# owner's decision of 30 Oct 2026. They are extension keys, read only by the
# AC Pack's ExtendedGuidance plugin (0.9.7 in this export), which SEST play
# keeps off: SEST Intercept Model and the SM-3 tuning assume the game's own
# Pk (docs/workshop-refresh-20261022-review.md, section 5, and the catalog
# note of 3784474738). The game reads none of them: Seapower-Scripts.dll
# eab2297b (Build 261021) holds no string for any of the five, as it holds
# none for the AutoAttack*, OptimalTargetDist and ThermalGlow keys
# SM3_OVWR_IGNORABLE passes, while it does hold SeekerFOV,
# SeekerPassiveRange, TerminalLoft and OptimizeLoftAlt, which the fold
# copies. So the rounds keep the supported native guidance, and this pack
# writes no key that only a plugin it keeps off would read. They are listed
# here rather than in SM3_OVWR_IGNORABLE so the build still stops if the
# author moves a value or gives the B the section: with the plugin on, they
# are what the rounds' seekers run on.
SM3_OVWR_DECLINED = {
    "MaxFlightTime": {"usn_rim-161b": "3000", "usn_rim-161c": "3000",
                      "usn_rim-161d": "3000"},
    "SeekerProfile": {"usn_rim-161c": "IIR_Imaging", "usn_rim-161d": "IIR_Imaging"},
    "SeekerTrackRate": {"usn_rim-161c": "50", "usn_rim-161d": "50"},
    "IRBackgroundRejection": {"usn_rim-161c": "0.8", "usn_rim-161d": "0.8"},
    "IRBrightnessRejection": {"usn_rim-161c": "0.6", "usn_rim-161d": "0.6"},
    "IRShapeRejection": {"usn_rim-161c": "0.25", "usn_rim-161d": "0.25"},
}
# Keys the overwrite sets for some rounds only, copied for those rounds (a
# round not listed must not set the key). 18 Oct 2026 export: the author gave
# the Block IIB (usn_rim-161d) a terminal loft and an optimised loft altitude.
# Both are engine keys (vanilla's wp_ss-1c declares OptimizeLoftAlt; the D's
# own base file carries TerminalLoft=True commented out), so they are folded
# like the others and the D flies the same with or without the preloader.
# 25 Oct 2026 export: the B and C take both as well.
SM3_OVWR_ROUND_ONLY = {
    "TerminalLoft": {"usn_rim-161b": "True", "usn_rim-161c": "True",
                     "usn_rim-161d": "True"},
    "OptimizeLoftAlt": {"usn_rim-161b": "True", "usn_rim-161c": "True",
                        "usn_rim-161d": "True"},
}
# Keys the overwrite moves off a live donor value for some rounds only. 25 Oct
# 2026 export: the D's mid-course guidance goes from 1 (radio command) to 3,
# the value vanilla's SM-2s (usn_rim-66c/d/h, usn_rim-67b) fly.
SM3_OVWR_ROUND_LIVE = {
    "MidCourseCorrection": {"usn_rim-161d": "3"},
}
# Keys the overwrite sets to the base file's own value. They are checked,
# not copied: if the overwrite moves off the base value (the 2026-09-20
# export cleared CanNotAttackTypes, so only with the preloader did the
# seeker stop ignoring aircraft), the build stops so the choice is made on
# purpose.
SM3_OVWR_SAME = ("TargetType", "CanNotAttackTypes")
# Everything else the overwrite declares is presentation - meshes, stages,
# effects, audio, control-fin animation - or one of the four extension keys
# no vanilla file declares (AutoAttackBelowMinAltitude/AboveMaxAltitude,
# OptimalTargetDist, NumberOfStages), which the overwrite still supplies
# whenever the preloader that reads them is installed. The ThermalGlow* keys
# (27 Sep export: material, start/full speed, intensity, heat-up/cool-down/
# fade-in times, start stage) are the extension's heated-airframe glow - how
# the round looks at speed, read only by the preloader, nothing it flies by.
SM3_OVWR_IGNORABLE = re.compile(
    r"^(Stage\d|SubModel|ControlStages|ControlSurface|Resources|NumberOfStages|ThermalGlow|"
    r"NumberOfSubModels|OptimalTargetDist|AutoAttack(Below|Above)\w*Altitude|"
    r"Mesh$|Position$|Rotation$|Type$|InFlightSound$)|"
    r"(Effect|Mesh|AudioClip|Explosion|Splash)")


def ini_values(text):
    """Every live key=value in an .ini, as {key: [values]}, comments cut."""
    out = {}
    for ln in text.splitlines():
        body = ln.split("//", 1)[0]
        if "=" in body and ln.strip()[:1] not in ("#", ";", "["):
            key, value = body.split("=", 1)
            out.setdefault(key.strip(), []).append(value.strip())
    return out


def sm3_check_overwrite(t, name):
    """Fail unless the overwrite still reads exactly as SM3_* records it."""
    ovwr = ini_values(read(SM3_OVERWRITE, f"ammunition_overwrite/{name}_OVWR.ini"))
    base = ini_values(t)

    def shown(values):
        return "(not set)" if values is None else " / ".join(v or "(empty)" for v in values)

    rebase = "rebase the SM-3 overwrite fold"
    for key in SM3_OVWR_VALUES:
        value = sm3_value(key, name)
        if ovwr.get(key) != [value]:
            sys.exit(f"{name}: the Anchorchain overwrite now has {key}="
                     f"{shown(ovwr.get(key))}, not {value} - {rebase}, or the round "
                     "flies differently with and without the preloader")
    for key, per_round in SM3_OVWR_DECLINED.items():
        want = [per_round[name]] if name in per_round else None
        if ovwr.get(key) != want:
            sys.exit(f"{name}: the Anchorchain overwrite now has {key}="
                     f"{shown(ovwr.get(key))} where {shown(want)} was recorded - "
                     f"{rebase}")
    for key in SM3_OVWR_SAME:
        if ovwr.get(key) != base.get(key):
            sys.exit(f"{name}: the Anchorchain overwrite now has {key}="
                     f"{shown(ovwr.get(key))}, the base file {shown(base.get(key))} - "
                     f"decide which the round should have and {rebase}")
    for key, per_round in SM3_OVWR_ROUND_ONLY.items():
        want = [per_round[name]] if name in per_round else None
        if ovwr.get(key) != want:
            sys.exit(f"{name}: the Anchorchain overwrite now has {key}="
                     f"{shown(ovwr.get(key))} where {shown(want)} was recorded - "
                     f"{rebase}")
    for key, per_round in SM3_OVWR_ROUND_LIVE.items():
        want = [per_round[name]] if name in per_round else None
        if ovwr.get(key) != want:
            sys.exit(f"{name}: the Anchorchain overwrite now has {key}="
                     f"{shown(ovwr.get(key))} where {shown(want)} was recorded - "
                     f"{rebase}")
    known = (set(SM3_OVWR_VALUES) | set(SM3_OVWR_DECLINED) | set(SM3_OVWR_SAME)
             | set(SM3_OVWR_ROUND_ONLY) | set(SM3_OVWR_ROUND_LIVE))
    new = sorted(k for k in ovwr if k not in known and not SM3_OVWR_IGNORABLE.search(k))
    if new:
        sys.exit(f"{name}: the Anchorchain overwrite now also sets {', '.join(new)}. "
                 "Copy each into SM3_OVWR_VALUES or record it in SM3_OVWR_DECLINED "
                 f"with a reason - {rebase}")


def sm3_fold_overwrite(t, name):
    """Fold the overwrite's flight model into the base file (see SM3_*).
    Returns the text and the header lines that say so."""
    sm3_check_overwrite(t, name)
    for key in ("InitialFlightPhaseDuration", "MaxLoftAngle", "TerminalApproachDist",
                "SeekerFOV", "SeekerPassiveRange"):
        t = edit(t, rf"^{key}=[\d.]+(?![\d.])", f"{key}={sm3_value(key, name)}", 1, name)
    for key in ("LaunchTurnRate", "TimeLimited"):
        if re.search(rf"^{key}=", t, re.M):
            sys.exit(f"{name}: {key} is now live in the donor - drop this edit")
        if re.search(rf"^[;#]{key}=", t, re.M):
            # Both markers: the C comments LaunchTurnRate with '#', its
            # siblings with ';'.
            t = edit(t, rf"^[;#]{key}=[^\s/]*", f"{key}={sm3_value(key, name)}", 1, name)
        elif key == "TimeLimited":
            # The B never declares it, even commented out. It goes next to
            # VelocityBleed, near where the C and D keep theirs.
            t = edit(t, r"^(VelocityBleed=[^\n]*)$",
                     rf"\1\n{key}={sm3_value(key, name)}", 1, name)
        else:
            sys.exit(f"{name}: no {key} line in the donor - rebase this fix")
    own = {k: v[name] for k, v in SM3_OVWR_ROUND_ONLY.items() if name in v}
    for key, value in own.items():
        if re.search(rf"^{key}=", t, re.M):
            sys.exit(f"{name}: {key} is now live in the donor - drop this edit")
        if re.search(rf"^[;#]{key}=", t, re.M):
            t = edit(t, rf"^[;#]{key}=[^\s/]*", f"{key}={value}", 1, name)
        elif key == "OptimizeLoftAlt":
            # Not in the donor even commented out; beside the loft ceiling.
            t = edit(t, r"^(MaxLoftAlt=[^\n]*)$", rf"\1\n{key}={value}", 1, name)
        elif key == "TerminalLoft":
            # The B has no line even commented out; where its siblings keep
            # theirs, beside the flight time.
            t = edit(t, r"^(MaxFlightTime=[^\n]*)$", rf"\1\n{key}={value}", 1, name)
        else:
            sys.exit(f"{name}: no {key} line in the donor - rebase this fix")
    for key, per_round in SM3_OVWR_ROUND_LIVE.items():
        if name in per_round:
            t = edit(t, rf"^{key}=\d+(?!\d)", f"{key}={per_round[name]}", 1, name)
            own[key] = per_round[name]
    # Kept to three lines: the header counts against the file's similarity
    # to its donor, and below 90% the file drops out of dist CREDITS.txt.
    # "These", not "the round": the D's declined MaxFlightTime still differs
    # with the preloader.
    note = ("From the Anchorchain overwrite, so these hold without the preloader "
            "too: " + ", ".join([f"{k}={sm3_value(k, name)}" for k in SM3_OVWR_VALUES]
                                + [f"{k}={v}" for k, v in own.items()])
            + ".")
    return t, "\n" + textwrap.fill(note, 76, break_on_hyphens=False)


def main():
    built = []

    # ------------------------------------------------------------------ ammo
    # usn_agm-88 [audit: usn_agm-88 cohort]. Murder Hornet (3430135740) ships
    # an AGM-45 Shrike under this id and never fires it - its own airframes all
    # use usn_agm-88g. Every actual consumer is an F-16 from 3758320372 (plus
    # SEST F-16CM JATM), authored against this vanilla-fidelity HARM copy.
    # Shipped verbatim: the audit diffed it against vanilla usn_agm-88a.ini.
    t = read("3758320372", "ammunition/usn_agm-88.ini")
    if "AGM-88A HARM" not in t:
        sys.exit("usn_agm-88: donor no longer labelled AGM-88A HARM - re-verify")
    write("ammunition/usn_agm-88.ini", t,
          "SEST Collection Fixes - restores the AGM-88A HARM (3758320372's vanilla-\n"
          "fidelity copy). The prior winner was an AGM-45 Shrike under this id: 50 nm\n"
          "range, 25 nm seeker, no loft, which nothing in the collection ever fired.")
    built.append("usn_agm-88")

    # usn_aim-9l [audit: usn_aim-9l/9m cohort]. The winning copy carries
    # ImpactSize=5 - a numeric non-enum value used nowhere else (372x Medium /
    # 350x Large / 167x VerySmall repo-wide, zero numeric) - and drops
    # InterceptSpeedPenaltyMultiplier that vanilla carries. Everything else kept.
    #
    # DONOR REBASED THREE TIMES. 2026-09-20: the original donor was the
    # deprecated Super Hornet (3426791311), unsubscribed and pruned, so it
    # moved to US Naval Aviation (3737267013). 2026-10-09: USNA deleted its
    # copy in the 9 Oct export, which failed this build outright, and the
    # F-16 pack (3758320372) became the sole provider. 2026-10-20: USNA v99
    # re-ships its copy and outranks the F-16 pack again, so the donor is
    # USNA's once more. Re-measured, not assumed: USNA's 9L carries the same
    # two defects (ImpactSize=5, no InterceptSpeedPenaltyMultiplier,
    # KillProbability=0.80), and its flight model is vanilla's - 1450 kt,
    # 24 deg/s capped at 40 g, ACM 0.1 - where the F-16 pack's turned at
    # 90 deg/s, out-turning the R-73 (60) and SEST's AIM-9X (70) and, with
    # USNA's vanilla-model AIM-9M now winning, its own successor almost four
    # times over. The player's call (20 Oct 2026): whichever is realistic,
    # which is vanilla's scale for both.
    #
    # usn_aim-9m is RETIRED from this pack: the winning copy (USNA's since
    # 20 Oct, vanilla's flight model, ACM 0.25 above the 9L's 0.1) is already
    # ImpactSize=VerySmall with InterceptSpeedPenaltyMultiplier present, so
    # there is nothing left to correct. The check below keeps that true: a
    # new winner carrying either defect stops the build instead of shipping.
    nine_m = read(top_provider("ammunition/usn_aim-9m.ini"), "ammunition/usn_aim-9m.ini")
    if (not re.search(r"^ImpactSize=VerySmall\b", nine_m, re.M)
            or "InterceptSpeedPenaltyMultiplier" not in nine_m):
        sys.exit("usn_aim-9m: the winning copy now carries ImpactSize/ISPM defects - "
                 "bring it back into this pack")
    ispm = ("InterceptSpeedPenaltyMultiplier=0.75                  "
            "// multiplier to the severity of the speed penalty, 0.75 for good, "
            "1.0 for average, 1.25 for poor")
    for name, kp in (("usn_aim-9l", "0.80"),):
        t = read("3737267013", f"ammunition/{name}.ini")
        t = edit(t, r"^ImpactSize=5(\s)", r"ImpactSize=VerySmall\1", 1, name)
        if "InterceptSpeedPenaltyMultiplier" in t:
            sys.exit(f"{name}: donor now defines InterceptSpeedPenaltyMultiplier - rebase")
        t = edit(t, rf"^(KillProbability={re.escape(kp)})", ispm + "\n\\1", 1, name)
        write(f"ammunition/{name}.ini", t,
              "SEST Collection Fixes - base: 3737267013's file. Two deltas back to\n"
              "vanilla convention: ImpactSize 5 (non-enum) -> VerySmall, and the\n"
              "dropped InterceptSpeedPenaltyMultiplier=0.75 restored.")
        built.append(name)

    # usn_aim-9x [audit: usn_aim-9x cohort]. The 2027-mod winner is the right
    # era anchor (full kinematics, 19.4 nm reach, best ECCM) but its
    # MaxTurnRate=45 is the lowest of five authors by a wide margin (70 / 80 /
    # 150 / 180 elsewhere) on a thrust-vectoring dogfight missile. Raised to
    # 70, matching the maintained US Naval Aviation value; everything else is
    # the winner's tuning untouched.
    t = read("3606774881", "ammunition/usn_aim-9x.ini")
    t = edit(t, r"^MaxTurnRate=45(\s)", r"MaxTurnRate=70\1", 1, "usn_aim-9x")
    write("ammunition/usn_aim-9x.ini", t,
          "SEST Collection Fixes - base: 3606774881's kinematic rewrite. One delta:\n"
          "MaxTurnRate 45 -> 70 deg/s (the other four authors wrote 70/80/150/180;\n"
          "45 was the outlier on a thrust-vectoring HOBS missile).")
    built.append("usn_aim-9x")

    # usn_gbu-39 [audit: usn_gbu-39 cohort]. USNA's winning SDB keeps the
    # correct glide kinematics but carries CircularErrorRadius=15 m - an order
    # of magnitude off the F-22 author's 1.5 m for a weapon whose entire point
    # is precision - plus the weaker warhead block. Audit call: winner's
    # kinematics + loser's CEP/Power/ImpactSize/TargetMemory.
    t = read("3737267013", "ammunition/usn_gbu-39.ini")
    # Power: the author raised 12 to 29 on 24 Nov, above the audit's 27, so
    # the author's value stands and SEST no longer edits it.
    if not re.search(r"^Power=29$", t, re.M):
        sys.exit("usn_gbu-39: donor Power changed again - re-audit")
    t = edit(t, r"^ImpactSize=Medium(\s)", r"ImpactSize=Large\1", 1, "usn_gbu-39")
    t = edit(t, r"^CircularErrorRadius=15(\s)", r"CircularErrorRadius=1.5\1", 1, "usn_gbu-39")
    if "TargetMemory" in t:
        sys.exit("usn_gbu-39: donor now defines TargetMemory - rebase")
    t = edit(t, r"^(CircularErrorRadius=1\.5.*)$", "\\1\n#Homing\nTargetMemory=True",
             1, "usn_gbu-39")
    write("ammunition/usn_gbu-39.ini", t,
          "SEST Collection Fixes - base: 3737267013's glide kinematics; CEP 15 ->\n"
          "1.5 m, ImpactSize Medium -> Large, TargetMemory=True taken from the\n"
          "F-22 author's copy (3418252667) per the audit. Power is the author's\n"
          "own 29 since 24 Nov.")
    built.append("usn_gbu-39")

    # usn_gbu-53 [audit: usn_f-35c/usn_gbu-53 cohort - the launch-envelope
    # trap]. The winning StormBreaker's release window is MinLaunchAltitude
    # 9900 / MaxLaunchAltitude 10100 - a 200-foot band that reads like a
    # hand-tuned test value. 34 mission F-35Cs and 24 Block IIIs carry it.
    # Seeker, ReattackMode, 47 nm reach and the 93 kg-appropriate warhead all
    # kept; only the envelope opens to the losers' 500-45000 ft.
    t = read("3607989779", "ammunition/usn_gbu-53.ini")
    t = edit(t, r"^MinLaunchAltitude=9900(\s)", r"MinLaunchAltitude=500\1", 1, "usn_gbu-53")
    t = edit(t, r"^MaxLaunchAltitude=10100(\s)", r"MaxLaunchAltitude=45000\1", 1, "usn_gbu-53")
    write("ammunition/usn_gbu-53.ini", t,
          "SEST Collection Fixes - base: 3607989779's radar-seeking StormBreaker.\n"
          "One fix: the 9900-10100 ft release window (a 200-ft band no aircraft\n"
          "holds) opened to 500-45000 ft. Warhead stays 13/Small/Moderate - the\n"
          "defensible figure for a 93 kg SDB II.")
    built.append("usn_gbu-53")

    # usn_gbu-12d [audit: usn_gbu-12d cohort]. The winner re-roled the GBU-12
    # as an armour-piercing penetrator with a 2000 ft floor, applied to every
    # carrier in the collection (mission Super Hornets included). The three
    # losers agree on the conventional blast-frag Paveway II; USNA's copy is
    # the maintained one. Its Mass=363 is a GBU-16 figure - the audit endorses
    # the winner's 275 kg for a 500 lb Paveway II, so that one value is kept.
    t = read("3737267013", "ammunition/usn_gbu-12d.ini")
    t = edit(t, r"^Mass=363(\s)", r"Mass=275\1", 1, "usn_gbu-12d")
    write("ammunition/usn_gbu-12d.ini", t,
          "SEST Collection Fixes - base: 3737267013's conventional Paveway II\n"
          "(blast-frag Power 32, 500 ft floor, vanilla 10 nm seeker convention).\n"
          "One delta: Mass 363 -> 275 kg, the accurate 500 lb figure.")
    built.append("usn_gbu-12d")

    # usn_gbu-24 [audit: usn_gbu-24 cohort]. The winning copy is a 363 kg
    # GBU-27 substituted under the GBU-24's id (Murder Hornet, 3430135740).
    # Live consumers: the vanilla A-6E (DateBased_GBU from 1983) and the
    # Italian Cold War Tornado IDS '95 (3505420313 am_tornado_ids_95). Since
    # 20 Oct 2026 US Naval Aviation re-ships a 907 kg copy that it says needs
    # a stats revision; it ranks below Murder Hornet and this pack, so it
    # never loads. Vanilla body verbatim: guaranteed assets, and what those
    # consumers were authored against.
    t = read("_vanilla/original", "ammunition/usn_gbu-24.ini")
    if "Mass=1050" not in t:
        sys.exit("usn_gbu-24: vanilla export changed - re-verify")
    write("ammunition/usn_gbu-24.ini", t,
          "SEST Collection Fixes - the vanilla GBU-24 Paveway III, verbatim. The\n"
          "prior winner shipped a 363 kg GBU-27 under this id; the only consumer\n"
          "(vanilla A-6E) expects this file.")
    built.append("usn_gbu-24")

    # b-2_jsow_ecm, the B-2 Spirit's ADM-160 MALD decoy (play test, 19 Oct
    # 2026: "does not glide, it sea skims at 6 feet"). The mod builds it as
    # an unpowered JSOW with no flight profile at all - no kinematics, no
    # terminal dive - and GravityFactor=4, so it falls at four times gravity
    # to the game's default wave-top height and skims there. The fix is the
    # glide the Dingtools JSOW (dts_agm-154a) flies: full kinematics, its
    # 680 kt ceiling (a glider's stall is a quarter of it), at release height
    # until 15 nm out and then down. Its decoy jammer, range and seekerless
    # guidance stay the author's. The B-2's three JSOWs share the profile and
    # are not changed here.
    t = read("3480965706", "ammunition/b-2_jsow_ecm.ini")
    t = edit(t, r"^GravityFactor=4[^\n]*\n", "", 1, "b-2_jsow_ecm")
    t = edit(t, r"^VelocityBleed=2[^\n]*\n", "", 1, "b-2_jsow_ecm")
    t = edit(t, r"^MaxVelocity=1000\b", "MaxVelocity=680", 1, "b-2_jsow_ecm")
    if re.search(r"^(ApplyKinematics|TerminalDiveDistance)=", t, re.M):
        sys.exit("b-2_jsow_ecm: donor now defines its own glide - rebase")
    t = edit(t, r"^(TerminalApproachDist=1000.*)$",
             "\\1\nApplyKinematics=True\nTerminalDiveDistance=15                 // in N. miles.",
             1, "b-2_jsow_ecm")
    write("ammunition/b-2_jsow_ecm.ini", t,
          "SEST Collection Fixes - base: 3480965706's ADM-160 MALD (the B-2 Spirit).\n"
          "It glides instead of skimming the sea: ApplyKinematics=True and a 15 nm\n"
          "terminal dive, as the Dingtools JSOW flies; GravityFactor=4 and\n"
          "VelocityBleed=2 removed; MaxVelocity 1000 -> 680 kt.")
    built.append("b-2_jsow_ecm")

    # usa_agm-114k [audit: usa_agm-114k cohort]. The French Helicopter
    # Package's winning Hellfire has the better kinematics (13 deg/s, 5.94 nm,
    # Power 21) but a 2000 ft launch ceiling - one tenth of the mission
    # AC-130J's cruise altitude, gating its only precision weapon. Ceiling
    # raised to 20000 ft; the AC-130 pack's supply cost restored.
    t = read("3567228449", "ammunition/usa_agm-114k.ini")
    t = edit(t, r"^MaxLaunchAltitude=2000(\s)", r"MaxLaunchAltitude=20000\1", 1, "usa_agm-114k")
    if "AmmoPoints" in t:
        sys.exit("usa_agm-114k: donor now defines AmmoPoints - rebase")
    t = edit(t, r"^(Mass=45\.7.*)$",
             "\\1\nAmmoPoints=65                          // For Supply System. "
             'Defines "price" of ammunition based on mass, volume, complexity and availability',
             1, "usa_agm-114k")
    write("ammunition/usa_agm-114k.ini", t,
          "SEST Collection Fixes - base: 3567228449's agile Hellfire (kept for the\n"
          "whole helicopter fleet). Two deltas: MaxLaunchAltitude 2000 -> 20000 ft\n"
          "so the AC-130J can fire from orbit altitude, and the AC-130 pack's\n"
          "AmmoPoints=65 supply cost restored.")
    built.append("usa_agm-114k")

    # usn_cal_30mm [audit: usn_cal_30mm cohort]. Euromod's winning definition
    # is a stripped file: no Mass/AmmoPoints, no GravityFactor, no proximity
    # fuze, no intercept probability, no [Models] block - all authored by the
    # AC-130 pack and silently dropped by the whole-file override. Composed:
    # Euromod's ballistics (1109 m/s, 4000 m, CEP 12) + the AC-130 pack's
    # missing keys and shell mesh. Live on the gunship's gun and the
    # Zumwalt's 30mm mount.
    euro = read("3629144864", "ammunition/usn_cal_30mm.ini")
    ac130 = read("3559495372", "ammunition/usn_cal_30mm.ini")
    for needle, where in (("MuzzleVelocity=1109", euro), ("CircularErrorProbable=12", euro),
                          ("FuzeProximityDistance=25", ac130), ("KillProbability=0.0002", ac130),
                          ("ResourcesRoot=shell_small", ac130), ("GravityFactor=4", ac130)):
        if needle not in where:
            sys.exit(f"usn_cal_30mm: donor lost {needle!r} - rebase this merge")
    write("ammunition/usn_cal_30mm.ini", COMPOSED_CAL_30MM,
          "SEST Collection Fixes - merge of both authors: Euromod's ballistics\n"
          "(1109 m/s, 4000 m, CEP 12) + the AC-130 pack's Mass/AmmoPoints,\n"
          "GravityFactor, 25 m proximity fuze, intercept KillProbability and\n"
          "shell-mesh [Models] block that the override was silently dropping.")
    built.append("usn_cal_30mm")

    # usn_rim-162 [audit: usn_rim-116/162 cohort]. Until 6 Oct 2026 this pack
    # shipped 3461044389's ESSM with the live ECCM pair added from the Mogami
    # mod's losing copy. The Ford mod's 6 Oct update carries both keys itself
    # (AntiCountermeasuresBonus=0.6, AntiJammerBonus=0.55) and outranks the
    # Mogami copy, so the override is retired; this only proves the donor
    # still has them, and stops the build the day it drops one again.
    t = read("3461044389", "ammunition/usn_rim-162.ini")
    for key in ("AntiCountermeasuresBonus", "AntiJammerBonus"):
        if not re.search(rf"^{key}=", t, re.M):
            sys.exit(f"usn_rim-162: 3461044389's ESSM lost {key} again - restore the "
                     "override this pack shipped before 6 Oct 2026")

    # plaaf_kd-88 [audit: plaaf_kd-88 cohort]. REBASED 2026-10-09 off
    # 3663564190, which has been DELISTED from the Workshop - a public comment
    # reports the mod "doesn't work anymore", and the user had to recover it
    # from an archive. A builder that reads a mod nobody can install is a
    # build that only works on one machine, so this override moves to a donor
    # that is still obtainable.
    #
    # 3486502935 is the better base on every performance key - 108 nm (which
    # is the figure this override used to have to write by hand), 580 kt
    # against 560, Power 42 against 39 - and it drops exactly one thing the
    # old donor had: LandAttackCapability. Without that key the KD-88 is an
    # anti-ship round only, which is the one capability the audit cared about,
    # so it is restored here rather than lost in the move. 3812111085 also
    # carries the key, which is the corroboration that All is the right value.
    t = read("3486502935", "ammunition/plaaf_kd-88.ini")
    if "LandAttackCapability" in t:
        sys.exit("plaaf_kd-88: 3486502935 now declares LandAttackCapability itself - "
                 "drop the re-add below and check its value")
    for key, value in (("MaxLaunchRange", "108"), ("MaxVelocity", "580")):
        if not re.search(rf"^{key}={value}(\s|$)", t, re.M):
            sys.exit(f"plaaf_kd-88: 3486502935 no longer has {key}={value} - the reason "
                     "this donor was chosen over the delisted one was its kinematics; "
                     "re-check before shipping")
    t = edit(t, r"^(TargetType=ASuW[^\n]*\n)",
             r"\1LandAttackCapability=All               "
             r"// can be  All, Installation, Mobile, ShoreTargetsOnly\n",
             1, "plaaf_kd-88")
    write("ammunition/plaaf_kd-88.ini", t,
          "SEST Collection Fixes - base: 3486502935's KD-88, which carries the 108 nm\n"
          "range, 580 kt and Power 42 this override used to have to write by hand onto\n"
          "the CV-18 mod's slower copy. One delta: LandAttackCapability=All restored -\n"
          "the only key this donor drops, and without it the round cannot engage the\n"
          "shore targets it exists for. Rebased off 3663564190, now delisted.")
    built.append("plaaf_kd-88")

    # plaaf_akf-98a [audit: plaaf_akf-98a cohort]. WITHDRAWN 2026-10-09.
    # This override existed to set GuidanceType 4 -> 3 on 3663564190's copy,
    # whose anti-radiation type contradicted its own active-seeker block
    # (SeekerActiveRange=50, Ku-band 35 kW). That mod is delisted, and the
    # copy that wins without it - 3506979898's - already declares
    # GuidanceType=3. The fix is upstream now, so shipping it again would
    # only re-assert a value the collection already has, from a donor nobody
    # can install. Restore this block if 3506979898 ever regresses to 4.

    # usn_rgm_184a [NSM investigation, secondary finding]. The RAN's NSM carries
    # MinAttackAltitude=55 - "minimum altitude of a TARGET, in feet. Outside
    # Min/Max altitude missile deviation is greatly increaced". Its targets are
    # ships, at ~0 ft, so every shot this round ever takes is outside its own
    # band. This is NOT why the Anzacs held fire (that was the missing
    # datalink provider, fixed in integration/ran-fleet/build_fleet.py) - the
    # key degrades accuracy, it does not veto launch, confirmed against the 74
    # vanilla files that carry it. But no ship-launched anti-ship round should
    # have it at all: all 74 vanilla carriers are AAW missiles, and none of the
    # three comparison NSMs (Euromod's knm_nsm_1a, the Type 23's rn_nsm,
    # vanilla's usn_rgm-84d Harpoon) declares an attack-altitude floor.
    # Deliberately NOT touched: TerminalApproachDist=25 against a 20 nm seeker.
    # It looks wrong, but it is Red Storm Arsenal's house style across its whole
    # arsenal (plan_yj18 19.5 vs 14, wp_ss_n_19a 30 vs 14) and vanilla ships the
    # same shape on the Charlie-I's SS-N-7, so it is proven not to break launch
    # or flight - and TargetMemory=True carries the round through the gap.
    # UPSTREAM ADOPTED IT, 2026-10-09. Red Storm Arsenal's author removed
    # MinAttackAltitude=55 from this round in the 9 Oct export - the same
    # correction this override existed to make - and dropped MaxAttackAltitude
    # with it. So the floor edit is conditional now: make it where the key
    # survives, stand aside where upstream got there first, and say which.
    #
    # The block still ships, because ras_meter() below is what SEST
    # Replenishment meters this round by and has nothing to do with the floor.
    t = read("3413868677", "ammunition/usn_rgm_184a.ini")
    had_floor = bool(re.search(r"^MinAttackAltitude=55", t, re.M))
    if had_floor:
        t = edit(t, r"^MinAttackAltitude=55[^\n]*\n", "", 1, "usn_rgm_184a")
        delta = ("One delta: MinAttackAltitude=55 removed. It\n"
                 "put every sea-level target outside the round's own engagement band, "
                 "where\nthe engine 'greatly increases' missile deviation; no vanilla "
                 "anti-ship\nround declares the key and no other NSM in the collection "
                 "does either.")
    elif re.search(r"^MinAttackAltitude=", t, re.M):
        sys.exit("usn_rgm_184a: MinAttackAltitude is present but not 55 - upstream set "
                 "a new floor, re-measure before deciding whether to strip it")
    else:
        delta = ("No delta to the floor: the author removed MinAttackAltitude\n"
                 "himself in the 9 Oct export, which is what this override used to do. "
                 "The\nfile is shipped only for the metering tag below.")
        print("    usn_rgm_184a: upstream removed MinAttackAltitude - no override needed")
    t, meter_note = ras_meter(t, "usn_rgm_184a")
    write("ammunition/usn_rgm_184a.ini", t,
          "SEST Collection Fixes - base: 3413868677's NSM (RGM-184A), the round the\n"
          "RAN Anzacs and Hobarts fire. " + delta + meter_note)
    built.append("usn_rgm_184a")

    # usn_rim-161b/c/d, usn_rim-174a, usn_pac3_mse [SM-3 investigation].
    # Reported in game: the SM-3 flies strangely and shows ~5% intercept
    # against everything (7% against supersonic-high).
    #
    # All six rounds investigated (the SM-6 IB among them, retired from the
    # table below) declare MaxLoftAlt with their MaxLoftAngle COMMENTED OUT - the author wrote the value, then disabled the line.
    # 527 missiles across the collection pair the two keys; 14 do not, and
    # every one of the 14 is either one of these six or lofts to 300 ft or
    # less, where a climb angle means nothing. So a missile told to reach
    # 300,000 ft is given no angle to climb at, and flies whatever the
    # engine defaults to instead of the near-vertical boost the number
    # describes. Same shape as the ARRW's missing MaxLoftAlt: a key left
    # off, silently costing the weapon its behaviour - except here the
    # intended value is sitting in the file, so nothing is invented.
    #
    # The two symptoms are one bug. An interceptor that never reaches its
    # band is out of altitude for the whole engagement, and the engine's
    # out-of-altitude term is what drives the Pk readout into the single
    # digits.
    #
    # Second defect, same family, and the one behind the rest of the report
    # (lock/unlock cycling, wandering off for minutes, ~5% intercept against
    # everything and 7% against supersonic-high): the three SM-3s gate at
    # MinAttackAltitude=220000, and outside a round's altitude band the
    # engine "greatly increases missile deviation" - its own comment. A
    # deviating missile loses and regains its track, which is the cycling,
    # and MaxFlightTime=300 is how it wanders for five minutes. The "high"
    # profile scoring 7% rather than 5% is the same term: less far below
    # the gate.
    #
    # 220,000 ft is unsatisfiable in practice. Of 589 missiles in the
    # collection only eleven threat rounds ever reach it - the Chinese
    # DF-21/DF-26/JL-1/YJ-17/YJ-20 family. Everything else an SM-3 exists to
    # shoot at peaks below: JL-3, R-39 and R-29RMU at 200,000, Kinzhal at
    # 200,000, YJ-21 at 180,000, SS-26 at 165,000. So nearly every
    # engagement the round can be given is an out-of-band one.
    #
    # 150,000 ft is a deliberate compromise, chosen by the user, and it is
    # worth being honest that it is not anchored the way the rest of this
    # file is. Three candidates were on the table:
    #
    #   220,000 (upstream)  the realistic PARAMETER. Real SM-3 intercepts
    #                       are exoatmospheric, 70-100 km up. But only 11 of
    #                       the collection's threats ever reach it, so the
    #                       round is inert and wanders - a far less
    #                       realistic OUTCOME than a working interceptor.
    #    99,000 (hq-19)     the anchored option: pla_hq-19, the collection's
    #                       only other exoatmospheric BMD interceptor, same
    #                       role and same CanNotAttackTypes, uses it. Covers
    #                       29 threats.
    #   150,000 (chosen)    leans back toward the real engagement regime
    #                       while still covering 18 threats - the whole
    #                       DF-21/DF-26/YJ-17/YJ-20/JL family, plus JL-3,
    #                       R-39, R-29RMU and Kinzhal at 200,000, YJ-21 at
    #                       180,000, SS-26 at 165,000 and PrSM at 160,000.
    #
    # What the choice costs, so it is on the record: the 99,000 ft tier goes
    # out of band - plan_yj21 and plaaf_cm401 (Chinese anti-ship hypersonics)
    # and usn_cps / usn_arrw. If those need intercepting, 99,000 is the
    # number and pla_hq-19 is the justification for it.
    #
    # Either way the round stays high-altitude: cruise missiles and
    # sea-skimmers are nowhere near the band, and aircraft are excluded
    # outright by upstream's CanNotAttackTypes=Aircraft,Helicopter, which is
    # correct - the SM-3's kill vehicle manoeuvres on thrusters in vacuum
    # and has no aerodynamic control surfaces.
    #
    # Precedent in this file: usn_rgm_184a above, where MinAttackAltitude=55
    # was removed for the same engine behaviour against sea-level targets.
    # Not removed here, because unlike the NSM this round really is a
    # high-altitude interceptor - the floor is wrong, not the idea of one.
    #
    # NOT touched: MaxAttackAltitude. An earlier revision of this comment
    # said the SM-3s do not declare it. They do - 1,640,000 ft on the B and
    # C, 3,000,000 on the D - and both are realistic, which is exactly why
    # the 300,000 ft MaxLoftAlt cap above is a defect rather than a choice.
    #
    # NOT touched: KillProbability. 0.85/0.85/0.90 against pla_hq-19's 0.95
    # looks like the same asymmetry, but it is not - the real SM-3 test
    # record is around 30 hits in 40 attempts, so these are honest numbers.
    # If anything the 0.95 is the generous one, and it belongs to another
    # author's mod.
    # MaxFlightTime sized to each block's own declared range at its own
    # MaxVelocity, with headroom for VelocityBleed=0.6: the B and C need
    # 300 s for 486 nm and get 600; the D needs 617 s for 1500 nm and gets
    # 900. Real SM-3 engagements at these ranges run ten minutes and up.
    SM3 = {"usn_rim-161b": 600, "usn_rim-161c": 600, "usn_rim-161d": 900}
    # usn_rim-174c (SM-6 Block IB) left this table on 13 Oct 2026: Euromod
    # Main Pack deleted its copy, and the round the game reads now is U.S.
    # Navy 2027's, which already flies MaxLoftAngle=80.0 - the value this fix
    # un-commented. The player chose that round over keeping Euromod's.
    LOFT_ANGLE = {"usn_rim-161b": "85.0", "usn_rim-161c": "85.0",
                  "usn_rim-161d": "85.0", "usn_rim-174a": "80.0",
                  "usn_pac3_mse": "65.0"}
    usn2027_sm6 = read("3606774881", "ammunition/usn_rim-174c.ini")
    if not re.search(r"^MaxLoftAngle=80\.0\b", usn2027_sm6, re.M):
        sys.exit("usn_rim-174c: U.S. Navy 2027's SM-6 IB no longer flies MaxLoftAngle=80.0 - "
                 "decide whether SEST should fix it again")
    for name, angle in LOFT_ANGLE.items():
        t = read("3629144864", f"ammunition/{name}.ini")
        if re.search(r"^MaxLoftAngle=", t, re.M):
            sys.exit(f"{name}: upstream enabled MaxLoftAngle - drop this fix")
        t = edit(t, rf"^[;#]\s*MaxLoftAngle={angle}\b([^\n]*)$",
                 f"MaxLoftAngle={angle}\\1", 1, name)
        extra = ""
        if name in SM3:
            # ---- the SM-3 realism pass -----------------------------------
            # Benchmark is pla_hq-19: the collection's other dedicated
            # exoatmospheric BMD interceptor, a Chinese one, and the round
            # this has to be measured against if the two sides are to behave
            # like their real counterparts.
            #
            # 1. IT CANNOT CLIMB TO ITS OWN CEILING. MaxAttackAltitude is
            #    1,640,000 ft (500 km) on the B and C and 3,000,000 ft
            #    (914 km) on the D - realistic figures - but MaxLoftAlt caps
            #    the climb at 300,000 ft (91 km). So the round is cleared to
            #    engage through a band whose top 82-90% it physically cannot
            #    reach. The real Block IIA apogees far above that and
            #    intercepted an ICBM-class target in 2020. hq-19 has no such
            #    hole because it lofts to "Target" - a documented symbolic
            #    value meaning "climb to the altitude the target was at" -
            #    so it always reaches its mark. The SM-3 gets the same.
            t = edit(t, r"^MaxLoftAlt=300000\.0\b", "MaxLoftAlt=Target", 1, name)

            # 2. THE PROVEN INTERCEPTOR IS RATED THE WORST ONE. SM-3 is the
            #    most combat-proven BMD interceptor in service, and sits at
            #    0.50 - "poor" by the file's own scale - while pla_hq-19 and
            #    pla_hq-9 both get 0.10 and the SM-6 gets 0.15. The C is
            #    worse still at 1.10, the only value in 151 AAW rounds past
            #    the documented end of the scale. All three to hq-19's 0.10:
            #    its direct opposite number, same role, same collection.
            t = edit(t, r"^InterceptOutOfAltitudePenalty=(?:0\.50|1\.10)\b",
                     "InterceptOutOfAltitudePenalty=0.10", 1, name)

            # 3. IT DIES BEFORE ITS DECLARED RANGE. MaxFlightTime=300 s at
            #    MaxVelocity buys the B and C exactly their 486 nm with zero
            #    margin, and the D only 729 nm of its declared 1500 - it
            #    expires at the half-way point of a shot the file says it can
            #    take. VelocityBleed=0.6 makes both worse in practice. By
            #    contrast hq-19's 280 s covers its 175 nm two and a half
            #    times over, so the enemy round has the margin this one
            #    lacks. Sized to the declared range plus that bleed.
            t = edit(t, r"^MaxFlightTime=300\b", f"MaxFlightTime={SM3[name]}", 1, name)
            extra = (f"\nMaxLoftAlt 300000 -> Target, so it climbs to the target instead "
                     f"of\nstopping at 91 km inside a band that reaches 500-914 km.\n"
                     f"InterceptOutOfAltitudePenalty -> 0.10, the value its opposite "
                     f"number\npla_hq-19 carries; it had 0.50 ('poor'), and the C had an "
                     f"off-scale 1.10.\nMaxFlightTime 300 -> {SM3[name]} s, enough to "
                     f"actually fly its declared range.\nMinAttackAltitude 220000 -> "
                     f"150000, where the ballistic threats fly.")
            t = edit(t, r"^MinAttackAltitude=220000\b", "MinAttackAltitude=150000",
                     1, name)

            # 4. IT HOMES ON A STUB. The seeker, handover and launch profile
            #    are the author's, from the Anchorchain overwrite, so they no
            #    longer depend on the preloader (sm3_fold_overwrite above).
            t, fold = sm3_fold_overwrite(t, name)
            extra += fold
        if name == "usn_rim-174a":
            # The SM-6 Block I's 240 s life against its 260 nm MaxLaunchRange
            # (22 Oct 2026): even at its 3600 kt top speed throughout it
            # covers 240 nm, so the declared range cannot be flown. The base
            # file keeps TimeLimited commented out, but the Anchorchain
            # overwrite sets TimeLimited=True on top whenever the preloader
            # SETUP installs is present, which makes the 240 a hard limit.
            # The overwrite carried MaxFlightTime=300 from 19 to 21 Oct and
            # withdrew it on 22 Oct; 300 s is that author's own figure, kept
            # here. It is not sized with the SM-3s' headroom above: the round
            # slows after its 50 s burn (VelocityBleed=0.3), so whether 300 s
            # reaches 260 nm is for the game to show, not this file to claim.
            # The RIM-174B (SEST Replenishment's #!alias of this file)
            # inherits it.
            ovwr = ini_values(read(SM3_OVERWRITE, f"ammunition_overwrite/{name}_OVWR.ini"))
            if ovwr.get("MaxFlightTime") is not None or ovwr.get("TimeLimited") != ["True"]:
                sys.exit(f"{name}: the Anchorchain overwrite now has MaxFlightTime="
                         f"{ovwr.get('MaxFlightTime')} and TimeLimited={ovwr.get('TimeLimited')} "
                         "- re-check the SM-6 flight time")
            t = edit(t, r"^MaxFlightTime=240\b", "MaxFlightTime=300", 1, name)
            extra += ("\nMaxFlightTime 240 -> 300 s, the Anchorchain overwrite's own figure of "
                      "19-21 Oct:\nat 3600 kt, 240 s cannot fly the declared 260 nm once the "
                      "preloader\nmakes the limit hard (TimeLimited=True).")
        if name == "usn_rim-161d":
            # The D is the fastest and newest of the three and is penalised
            # 30x more than its older siblings for target speed, which is
            # backwards. Aligned to the B and C's value - in-family, and the
            # softest change in this block.
            t = edit(t, r"^InterceptSpeedPenaltyMultiplier=0\.3\b",
                     "InterceptSpeedPenaltyMultiplier=0.01", 1, name)
            extra += ("\nInterceptSpeedPenaltyMultiplier 0.3 -> 0.01, its own B and C "
                      "siblings'\nvalue: the fastest of the three was the worst at "
                      "catching fast targets.")
        t, meter_note = ras_meter(t, name)
        extra += meter_note
        write(f"ammunition/{name}.ini", t,
              f"SEST Collection Fixes - base: 3629144864's {name}. One delta:\n"
              f"MaxLoftAngle={angle} un-commented. The author wrote the value and then\n"
              "disabled the line, which left MaxLoftAlt with no climb angle: the round\n"
              "is told what altitude to reach and not how steeply to get there." + extra)
        built.append(name)

    # -------------------------------------------------------------- vessels
    # usn_cvn_nimitz_variants [audit: usn_cvn_nimitz_variants cohort]. Flight
    # Deck Ops' 2-variant file was discarding Nimitz Expanded's other eight
    # carriers (CVN-70..77, each with hull numbers and period air wings).
    # Shipping the 10-variant file here composes the two mods instead of
    # reordering 20 slots: FDO keeps the hull and all deck-ops animation.
    # One fix: Variant3's 'sn_s-3a' dangling id -> usn_s-3a, so Vinson's
    # Vikings actually spawn.
    t = read("3432592449", "vessels/usn_cvn_nimitz_variants.ini")
    if "NumberOfVariants=10" not in t:
        sys.exit("usn_cvn_nimitz_variants: donor no longer 10 variants - rebase")
    t = edit(t, r"^sn_s-3a=Squadron8,10$", "usn_s-3a=Squadron8,10", 1, "usn_cvn_nimitz_variants")
    write("vessels/usn_cvn_nimitz_variants.ini", t,
          "SEST Collection Fixes - base: 3432592449's 10-variant table (CVN-68..77\n"
          "with per-hull numbers, emblems and period air wings), which Flight Deck\n"
          "Ops' 2-variant file was overriding away. One delta: Variant3's dangling\n"
          "'sn_s-3a' corrected to usn_s-3a. The FDO hull and animations still win.")
    built.append("usn_cvn_nimitz_variants")

    # ------------------------------------------------------------- aircraft
    # usn_mh-60r [audit: usn_mh-60r cohorts] - RETIRED 2026-09-20.
    #
    # The fix removed a dangling '|MK46' seat from the AntiShip fit's Penguin.
    # In the 2026-09-20 export U.S. Navy 2027 has reworked the aircraft
    # outright: the AntiShip loadout is gone, replaced by Anti-shipEarly
    # (usn_agm-119_air) and Anti-shipLate (AGM-114 on TERAGM114), and the
    # string MK46 no longer appears anywhere in the file. There is nothing
    # left to correct, so the override is dropped rather than re-aimed.
    #
    # Checked before dropping, because retiring an override changes which file
    # the game reads: the active mission's MH-60R flies LoadoutVariant=Default,
    # and the four SEST RAAF base rosters name the unit without a loadout, so
    # nothing referenced the loadout key that disappeared.
    for stale in ("aircraft/usn_mh-60r.ini", "ammunition/usn_aim-9m.ini"):
        f = OUT / stale
        if f.exists():
            f.unlink()
            print(f"    removed {stale} (retired - upstream no longer carries the defect)")

    # usn_mh-60r_squadrons - the Royal Australian Navy's Seahawk.
    #
    # The campaign flies the MH-60R as the RAN's ship's flight, and every one
    # of the type's squadrons, in every mod, is a US Navy squadron with
    # Nation=US - the unit panel showed a foreign flag on HMAS Arafura's
    # helicopter. The squadron is what carries a nation for an aircraft (stock
    # usn_p-2h_squadrons.ini gives its RAAF squadron Nation=Australia and
    # flag_australia), so the fix is a squadron, not a new airframe.
    #
    # Donor: 3737267013's 19-squadron table. It is the one written for the
    # model the winning aircraft file draws - U.S. Navy 2027's usn_mh-60r
    # loads 3737267013's sh60 mesh with `Modex` and `Emblem` submodels, which
    # is what this table's SerialnumberReferences=Modex / EmblemReference=
    # Emblem decorate. The copy that won before (3590477166, three squadrons)
    # names a `number` submodel the model does not have. One delta: an 816
    # Squadron RAN entry appended as Squadron20, on the Default livery and
    # serials, with no US squadron badge.
    t = read("3737267013", "aircraft/usn_mh-60r_squadrons.ini").replace("\r\n", "\n")
    if "NumberOfSquadrons=19" not in t or "SerialnumberReferences=Modex" not in t:
        sys.exit("usn_mh-60r_squadrons: donor no longer the 19-squadron Modex table - rebase")
    t = edit(t, r"^NumberOfSquadrons=19$", "NumberOfSquadrons=20", 1, "usn_mh-60r_squadrons")
    default = re.search(r"^\[Default\]\n(.*?)(?=^\[)", t, re.S | re.M).group(1)
    serials = re.search(r"^SerialnumberTextures=(.+)$", default, re.M).group(1)
    livery = re.search(r"^LiveryTexture=(.+)$", default, re.M).group(1)
    t = t.rstrip("\n") + (
        "\n\n[Squadron20] #816 Squadron RAN - HMAS Albatross, Nowra\n"
        "ResourcesSerialnumberFolder=aircraft/materials/modex/\n"
        "SerialNumberPrefix=\n"
        f"SerialnumberTextures={serials}\n"
        "ResourcesEmblemFolder=\n"
        "ResourcesLiveryFolder=aircraft/usn_mh-60r/\n"
        f"LiveryTexture={livery}\n"
        "SpecularTexture=sh60_SpecTex.png\n"
        "ResourcesFlagFolder=ships/materials/textures/\n"
        "FlagTexture=flag_australia\n"
        "Nation=Australia\n")
    write("aircraft/usn_mh-60r_squadrons.ini", t,
          "SEST Collection Fixes - base: 3737267013's 19-squadron MH-60R table,\n"
          "the one written for the sh60 model U.S. Navy 2027's usn_mh-60r draws.\n"
          "One delta: Squadron20, 816 Squadron RAN, Nation=Australia with the\n"
          "Australian flag, for the Royal Australian Navy's ship's flights.")
    built.append("usn_mh-60r_squadrons")

    # S-70B-2_Seahawk_squadrons - the RAN's own Seahawk, flagged American.
    #
    # The S-70B-2 flew only with the Royal Australian Navy (816 Squadron, the
    # Tigers), and the mod's one squadron is named "S-70B-2 'Tiger'" - but
    # both its [Default] and [Squadron1] say Nation=US, so every one on an RAN
    # deck showed the US flag. One delta per section: Nation=Australia.
    # The donor was 3403661005's own file until MNO 1.2 retired that item;
    # Royal Australian Defence Forces ships the same file, byte for byte,
    # beside its copy of the model (aircraft/ran_S-70B-2_Seahawk/).
    t = read("3455404959", "aircraft/ran_S-70B-2_Seahawk/S-70B-2_Seahawk_squadrons.ini").replace("\r\n", "\n")
    if "NumberOfSquadrons=1" not in t:
        sys.exit("S-70B-2_Seahawk_squadrons: donor no longer one squadron - rebase")
    t = edit(t, r"^Nation=US$", "Nation=Australia", 2, "S-70B-2_Seahawk_squadrons")
    write("aircraft/S-70B-2_Seahawk_squadrons.ini", t,
          "SEST Collection Fixes - base: the S-70B-2's squadron table (3403661005's,\n"
          "as 3455404959 ships it). One delta: Nation=US -> Australia in [Default] and\n"
          "[Squadron1], 816 Squadron's 'Tiger'.")
    built.append("S-70B-2_Seahawk_squadrons")

    # plaaf_jh7a_squadrons - the JH-7A has no squadron. 3526982088's table
    # declares NumberOfSquadrons=7 but defines only [Default] Nation=China, so
    # a mission or roster naming Squadron1 finds nothing: the campaigns'
    # enemy rosters file it as Squadron1, and the Situation window showed the
    # unknown flag on its row (16 Oct 2026 test). One delta: a [Squadron1]
    # repeating the Default's Nation, and the count the table actually holds.
    t = read("3526982088", "aircraft/plaaf_jh7a_squadrons.ini").replace("\r\n", "\n")
    if re.search(r"^\[Squadron\d+\]", t, re.M) or not re.search(r"^Nation=China$", t, re.M):
        sys.exit("plaaf_jh7a_squadrons: donor now defines squadrons or another nation - retire this fix")
    t = edit(t, r"^NumberOfSquadrons=7$", "NumberOfSquadrons=1", 1, "plaaf_jh7a_squadrons")
    t = t.rstrip("\n") + "\n\n[Squadron1]\nNation=China\n"
    write("aircraft/plaaf_jh7a_squadrons.ini", t,
          "SEST Collection Fixes - base: 3526982088's JH-7A squadron table.\n"
          "One delta: [Squadron1] Nation=China (the mod declares seven squadrons\n"
          "and defines none), NumberOfSquadrons=1 to match.")
    built.append("plaaf_jh7a_squadrons")

    # ran_seakingmk50ab_squadrons - RETIRED 5 Nov 2026. Euromod RAN's Sea
    # King Mk.50A/B is aircraft/ran_seakingmk50ab.ini, and until the 1 Nov
    # 2026 update its squadron table was spelled ran_seakingmk50bab_squadrons
    # .ini, so the game found none: the Unit Reference showed it under
    # Missing Type and Missing Class, 0 m long (19 Oct 2026). SEST copied
    # the table verbatim under the name the game reads. The 3 Nov 2026
    # export has the author's table under the right name (one rename, the
    # same content), so the copy is dropped; a stale copy would outrank the
    # author's every time they edit it. The check keeps this true: the
    # fix comes back the day the right name disappears again.
    if not (MODS / "3820759806" / "aircraft" / "ran_seakingmk50ab_squadrons.ini").exists():
        sys.exit("ran_seakingmk50ab_squadrons: upstream no longer ships the right name - "
                 "bring the copy back into this pack")
    stale_table = OUT / "aircraft" / "ran_seakingmk50ab_squadrons.ini"
    if stale_table.exists():
        stale_table.unlink()
        print("    removed aircraft/ran_seakingmk50ab_squadrons.ini (retired - upstream ships the name)")

    # usaf_f-16c_blk40_squadrons - Euromod South Korea Navy's USAF F-16C
    # Block 40 has no squadron table at all (and no name: SEST Name Fixes
    # gives it one). Cloned from the same mod's KF-16 table, which carries
    # no livery fields either, with the US flag and one squadron.
    if (MODS / "3789208859" / "aircraft" / "usaf_f-16c_blk40_squadrons.ini").exists():
        sys.exit("usaf_f-16c_blk40_squadrons: upstream now ships one - retire this fix")
    t = read("3789208859", "aircraft/rok_kf16_squadrons.ini").replace("\r\n", "\n")
    t = edit(t, r"^NumberOfSquadrons=0$", "NumberOfSquadrons=1", 1, "usaf_f-16c_blk40_squadrons")
    t = edit(t, r"^FlagTexture=South Korea$", "FlagTexture=flag_usn", 1, "usaf_f-16c_blk40_squadrons")
    t = edit(t, r"^Nation=South_Korea$", "Nation=US", 1, "usaf_f-16c_blk40_squadrons")
    t = t.rstrip("\n") + "\n\n[Squadron1]\nNation=US\n"
    write("aircraft/usaf_f-16c_blk40_squadrons.ini", t,
          "SEST Collection Fixes - base: 3789208859's rok_kf16_squadrons.ini, for the\n"
          "same mod's usaf_f-16c_blk40, which ships no table: the US flag and one squadron.")
    built.append("usaf_f-16c_blk40_squadrons")

    # plaaf_jh7a - the JH-7A flies two AN/ALQ-99s. 3526982088 mounts them as
    # SensorSystem9 and 10 on every fit (no *_SensorsToRemove takes them off):
    # the EA-6B's tactical jamming suite, Universal type, 1,000 km, a 0.45
    # jam chance per pod against every round fired at it. The play test of
    # 18 Oct 2026 asked whether that is right, having found the strike pair
    # in Weapons Free all but impossible to engage. It is not: the ALQ-99 is
    # an American system on American electronic-attack aircraft, and the
    # JH-7A carries a Chinese self-protection pod (the KG-300G class) for
    # itself, not a stand-off jammer for a package. One delta: one pod, the
    # game's own late self-protection jammer (AircraftDECM_Late: Defensive,
    # 0.40, no stand-off reach). The second pod's header in the donor has no
    # closing bracket ("[SensorSystem10 #ECM Pod Right"), so the count drops
    # to the nine sections that are well formed.
    t = read("3526982088", "aircraft/plaaf_jh7a.ini").replace("\r\n", "\n")
    t = edit(t, r"^NumberOfSensorSystems=10$", "NumberOfSensorSystems=9", 1, "plaaf_jh7a")
    t = edit(t, r"^(\[SensorSystem9\] #ECM Pod Left\nType=ECM\n)SystemName=AN/ALQ-99$",
             r"\1SystemName=AircraftDECM_Late  // SEST Collection Fixes: was AN/ALQ-99",
             1, "plaaf_jh7a")
    t = edit(t, r"^\[SensorSystem10 #ECM Pod Right\nType=ECM\nSystemName=AN/ALQ-99\nModuleType=Sensor\n",
             "", 1, "plaaf_jh7a")
    if re.search(r"^SystemName=AN/ALQ-99", t, re.M):
        sys.exit("plaaf_jh7a: donor mounts another AN/ALQ-99 - rebase this fix")
    write("aircraft/plaaf_jh7a.ini", t,
          "SEST Collection Fixes - base: 3526982088's JH-7A.\n"
          "One delta: the two AN/ALQ-99 tactical jamming pods become one\n"
          "self-protection jammer (AircraftDECM_Late), and the malformed second\n"
          "pod section goes with them. Everything else is the author's file.")
    built.append("plaaf_jh7a")

    build_mh60r_names()
    added = build_missing_sensors()
    named = build_missing_loadout_names()
    carried = build_carried_vessel_names()
    tips, own = build_loading_tips()
    renamed = build_english_store_names()
    profiles, restored_profiles = build_combat_systems()
    restored, tuned, skipped, added_launchers = build_ciws()
    extended = build_extends()
    dated = build_fit_dates()
    russian = build_russian_registrations()
    in_port = build_no_reload()
    built.extend(build_land_variants())
    navies = build_navy_stubs()
    build_catalog_room()
    retargeted = build_stale_overwrites()
    clean_ammunition_overwrite()
    malice = build_aim424()
    missiles = build_missile_models()
    dark_eagle = build_dark_eagle()
    flags = build_nation_flags()
    returned = build_stale_vanilla_files()
    built.extend(build_ford_wing_variants())
    built.extend(build_j20_close_range())
    fields = build_airbases()
    repaired_land = build_land_repairs()
    returned += restore_vanilla_sensor_sections()
    e7a_restored, e7a_sources = restore_stale_sensor_copy()
    radars = fix_broken_radar_keys()
    litening = build_litening()
    print(f"  + Litening: the SAAF Gripen's designator apart from {litening} mods' cameras")

    (OUT / "_info.ini").write_text(INFO_INI, encoding="utf-8")
    print(f"built {OUT.relative_to(ROOT)}: {len(built)} overrides - {', '.join(built)}")
    print(f"  + {len(added)} sensor definitions no mod supplied: {', '.join(added)}")
    print(f"  + {in_port} ship(s) whose ballistic missiles are loaded in port, not at sea")
    print(f"  + {dark_eagle}: Dark Eagle fires at land targets without a datalink")
    print(f"  + {len(radars)} radar(s) with a Role or Type the game cannot read, corrected: {', '.join(radars)}")
    print(f"  + sensors.ini: {len(e7a_restored)} section(s) taken back from the E-7A item's pre-0.9.0 copy "
          f"({', '.join(f'{n} from {k}' for k, n in sorted(e7a_sources.items()))})")
    print(f"  + {len(named)} loadout display names: {', '.join(named)}")
    print(f"  + {len(carried)} vessel name section(s) carried: {', '.join(carried)}")
    print(f"  + loading text: {own} quotations in place of the game's tips"
          + (f", over {', '.join(tips)}" if tips else ""))
    print(f"  + {len(renamed)} store name(s) given in English: {', '.join(renamed)}")
    print(f"  + {len(profiles)} combat-system profiles cloned under SEST names")
    print(f"  + combatsystems.ini: {len(restored_profiles)} of the game's own profiles restored "
          f"over the stale copies"
          + (f" ({', '.join(restored_profiles)})" if restored_profiles else ""))
    print(f"  + weapons.ini: {len(restored)} of the game's own sections restored over the stale "
          f"copies, {len(tuned)} mod CIWS retuned, {len(added_launchers)} launcher "
          f"section(s) added under SEST names ({', '.join(added_launchers)})"
          + (f"; left to their winner: {', '.join(skipped)}" if skipped else ""))
    for line in ciws_ladder_notice():
        print("  ! " + line)
    print(f"  + {len(extended)} hulls given a combat system by #!extend")
    print(f"  + {len(dated)} fit(s) dated before their ship, moved to its year: {', '.join(dated)}")
    ships = [u for kind, u in russian if kind == "vessels"]
    planes = [u for kind, u in russian if kind == "aircraft"]
    print(f"  + {len(ships)} hulls and {len(planes)} aircraft registered to the Russian "
          f"Federation by #!extend Nation stubs (sections): {', '.join(ships)}; "
          f"{', '.join(planes)}")
    print(f"  + {len(navies)} Turkish and Singapore file(s) corrected key by key: {', '.join(navies)}")
    print(f"  + nation flags: {', '.join(flags)}")
    print(f"  + {len(retargeted)} stale overwrite(s) pointed off a unit no mod ships: "
          f"{', '.join(retargeted)}")
    print(f"  + {len(malice)} AIM-424 round(s) given SEST's flight model and model block by "
          f"#!extend: {', '.join(malice)}")
    print(f"  + {len(missiles)} enemy missile(s) drawn with a model of their own family by "
          f"#!extend, model and effect-position keys only (donor in brackets): "
          f"{', '.join(missiles)}; held for the PC check: {', '.join(MISSILE_MODELS_DEFERRED)}")
    print(f"  + {len(returned)} game file(s)/section(s) restored over stale mod copies: "
          f"{', '.join(returned)}")
    print(f"  + {len(fields)} large airbase(s) retuned to the game's launch-rate values: "
          f"{', '.join(fields)}")
    print(f"  + {len(repaired_land)} land unit(s) with a mistyped system name corrected: "
          f"{', '.join(repaired_land)}")


# Game files that a mod overrides with a stale copy of its own, where the game's
# copy is the better one and the units that read it are not that mod's alone.
# Load order cannot fix any of these: nothing else ships the path, so the mod
# wins at every position. Each is shipped here verbatim from the game export,
# the usn_gbu-24 pattern above, under three guards: the stale shippers are
# still exactly the ones named (a new shipper means a new decision), the
# game's copy still has what makes it better, and the stale copy still lacks
# it (when it catches up, the restore retires). Added with the October 2026
# subscriptions, on the player's decision to restore the game's versions.
#
#   path                          stale shipper(s)         what the game's copy has
STALE_VANILLA_FILES = {
    "ammunition/usn_cal_40mm.ini": (
        ("3491248180",), "AmmoPoints",
        "The Royal Navy's copy predates the supply system: no Mass, AmmoPoints,\n"
        "area keys or MaxAARange, MaxRange 4500 for 10500. Every 40 mm Bofors in\n"
        "the game reads it, three SEST replenishment ships among them - unpriced,\n"
        "they would rearm for free."),
    "ammunition/usn_cal_25mm_m2.ini": (
        ("3412480633",), "AmmoPoints",
        "Ground Upgrade: IFV's copy has no AmmoPoints or Mass and adds an AAW role.\n"
        "The Mk 38 on forty SEST-forked destroyers and frigates fires this round."),
    "ammunition/usa_bgm-71a.ini": (
        ("3412480633",), "AmmoPoints",
        "Ground Upgrade: IFV's TOW-1 has no AmmoPoints, no IOC/FOC dates and no\n"
        "air-launch keys; the AH-1W, the Lynx AH.7 and the TOW pickup fire it."),
    "ammunition/usn_cal_105mm.ini": (
        ("3410473695",), "AmmoPoints",
        "Ground Upgrade: MBT's copy has no AmmoPoints, Mass, area keys or\n"
        "RequiresLOS, and MaxRange 2400 for 4100."),
    "ammunition/wp_cal_100mm_d10.ini": (
        ("3410473695",), "AmmoPoints",
        "Ground Upgrade: MBT's copy has no AmmoPoints, Mass, area keys or\n"
        "RequiresLOS; the T-55 family and an armed merchant's alias read it."),
    "ammunition/wp_cal_125mm.ini": (
        ("3410473695",), "AmmoPoints",
        "Ground Upgrade: MBT's copy has no AmmoPoints, Mass, area keys or\n"
        "RequiresLOS; every vanilla T-72/T-80 reads it."),
    "ammunition/usn_ssq-47.ini": (
        ("3628203171",), "FOCDate",
        "The Alize's copy is headed 'REQUIRES STATS REVISION': Mass 10 for 16.3,\n"
        "AmmoPoints 5 for 20.375, no FOCDate or area keys. The P-3Cs in SEST\n"
        "missions hang it."),
    "ammunition/knm_terne_shell.ini": (
        ("3491248180",), "AmmoPoints",
        "The Royal Navy's copy has no AmmoPoints or Mass; no Royal Navy unit uses\n"
        "it, the vanilla Oslo and Sleipner in SEST missions do."),
    "ammunition/rn_squid_shell.ini": (
        ("3491248180",), "AmmoPoints",
        "The Royal Navy's copy has no AmmoPoints or Mass."),
    "ammunition/usn_agm-12b.ini": (
        ("3491248180",), "AmmoPoints",
        "The Royal Navy's Bullpup drops AmmoPoints, FOCDate, the AN/ARW-77 guidance\n"
        "link and the kinematics block."),
    "ammunition/rn_cal_113mm.ini": (
        ("3491248180",), "AmmoPoints",
        "The Royal Navy's 4.5 inch has no AmmoPoints or Mass; every vanilla\n"
        "Royal Navy hull with the Mk 6 or Mk 8 reads it."),
    "vessels/usn_avp_barnegat_mod.ini": (
        ("3752415457",), "[CombatSystems]",
        "The Luzon Line's copy is a pre-0.8.3 fork that drops the game's\n"
        "[CombatSystems] block; it is a player hull in the stock Pacific Strike\n"
        "campaign. The Luzon Line's own _variants file still wins and is kept."),
    # The R-27 family (12 Nov 2026). The Shenyang J-11 mod (3436170138), which
    # its author removed from the Workshop and the owner unsubscribed, shipped
    # live-schema copies of all three and sat above every other copy (the
    # catalog's j-11 entry). Since it left, J10C's copy wins, byte-identical
    # to JH7A's; Ultimate Missile Workshop's, lowest, is a partial file.
    "ammunition/wp_aa-10b.ini": (
        ("3481228992", "3526982088", "3672072359"), "AmmoPoints",
        "J10C's R-27T (byte-identical in JH7A) predates the supply system and\n"
        "the kinematics model: no AmmoPoints or ApplyKinematics, MaxVelocity\n"
        "2432 kt. It loads since the Shenyang J-11 mod (3436170138), whose copy\n"
        "outranked it, left the Workshop on 12 Nov 2026. Every R-27 carrier\n"
        "reads it."),
    "ammunition/wp_aa-10c.ini": (
        ("3481228992", "3526982088", "3672072359"), "AmmoPoints",
        "J10C's R-27ER (byte-identical in JH7A) predates the supply system and\n"
        "the kinematics model: no AmmoPoints or ApplyKinematics, MaxVelocity\n"
        "2432 kt and MaxLaunchRange 91.89 NM for the game's 60. It loads since\n"
        "the Shenyang J-11 mod (3436170138), whose copy (65 NM) outranked it,\n"
        "left the Workshop on 12 Nov 2026. Every R-27 carrier reads it, Southern\n"
        "Watch D7's MiG-23A (1987 fit) among them."),
    "ammunition/wp_aa-10d.ini": (
        ("3481228992", "3526982088", "3672072359"), "AmmoPoints",
        "J10C's R-27ET (byte-identical in JH7A) predates the supply system and\n"
        "the kinematics model: no AmmoPoints or ApplyKinematics, MaxVelocity\n"
        "2432 kt. It loads since the Shenyang J-11 mod (3436170138), whose copy\n"
        "outranked it, left the Workshop on 12 Nov 2026. Every R-27 carrier\n"
        "reads it."),
    # The Soviet heavy weapons (27 Dec 2026). The Tu-95MS mod carries copies of
    # eleven conventional game weapons from before the supply system, changed for
    # the damage model of that time: "all munitions with VeryLarge impact size more
    # power but Large impact size" (its own description). The game has since given
    # them a power on the scale of their published warhead, the VeryLarge impact,
    # armour, a measured radar size, seeker and warhead reliability and a price.
    # The 18 Dec stat fixes cut the copies' Power to the published warhead and left
    # the smaller impact, so these rounds hit weaker than the game means them to.
    # The mod's own weapons (wp_as-15*, damage.ini) are not touched.
    "ammunition/wp_as-2.ini": (
        ("3395022688",), "AmmoPoints",
        "The K-10S: Power 92 with a VeryLarge impact for 153 and Large, jammed more\n"
        "easily than later missiles as in the game, and a price."),
    "ammunition/wp_as-4.ini": (
        ("3395022688",), "AmmoPoints",
        "The Kh-22: 2,400 kn for 2,160, Power 93 with a VeryLarge impact, armour,\n"
        "seeker and warhead reliability, and a price. Every Tu-22M and Tu-22K in the\n"
        "game and most of the modded ones fire it."),
    "ammunition/wp_as-4b.ini": (
        ("3395022688",), "AmmoPoints",
        "The Kh-22 anti-ship variant, as wp_as-4."),
    "ammunition/wp_as-6.ini": (
        ("3395022688",), "AmmoPoints",
        "The KSR-5, as wp_as-4: armour, the slower turn and the game's price."),
    "ammunition/wp_65-76.ini": (
        ("3395022688",), "AmmoPoints",
        "The 650 mm wake homer: the game's two speed settings (35 kn to 54 nm, 50 kn\n"
        "to 27 nm) for one, Power 94 with a VeryLarge impact, and a price."),
    "ammunition/wp_rbk-250.ini": (
        ("3395022688",), "AmmoPoints",
        "The cluster bomb: Power 16 per hit for 53, and a price."),
    "ammunition/wp_ss-n-3.ini": (
        ("3395022688",), "AmmoPoints",
        "The P-5/P-6/P-35 family: Power 95 with a VeryLarge impact, armour and a price."),
    "ammunition/wp_ss-n-7.ini": (
        ("3395022688",), "AmmoPoints",
        "The P-70 Ametist: as wp_ss-n-3."),
    "ammunition/wp_ss-n-9.ini": (
        ("3395022688",), "AmmoPoints",
        "The P-120 Malakhit: as wp_ss-n-3."),
    "ammunition/wp_ss-n-12.ini": (
        ("3395022688",), "AmmoPoints",
        "The P-500 Bazalt: groups of 16, home-on-jam, armour, evasion and the low\n"
        "last leg the copy lacks, Power 95 with a VeryLarge impact, price and supply\n"
        "category (SEST Replenishment put only those two back until 27 Dec 2026)."),
    "ammunition/wp_ss-n-19.ini": (
        ("3395022688",), "AmmoPoints",
        "The P-700 Granit: 1,100 kn for 970, groups of 24, a 35 nm seeker with\n"
        "home-on-jam, armour and evasion, Power 82 with a VeryLarge impact, price and\n"
        "supply category (as wp_ss-n-12)."),
    # Three more Russian rounds whose loaded copy is older than the game's own.
    "ammunition/wp_aa-10a.ini": (
        ("3416372890", "3672072359"), "ApplyKinematics",
        "The R-27R of MIG-29A & F-16A is from before the kinematics model: 27 nm for\n"
        "the game's 43 and no typical launch figures. The R-27ER and ET above are\n"
        "the game's since November, so the long and the basic missile now follow\n"
        "the same rules."),
    "ammunition/wp_aa-11.ini": (
        ("3416372890", "3672072359"), "TypicalFiringAlt",
        "The R-73 of MIG-29A & F-16A is headed 'REQUIRES STATS REVISION': 10.8 nm for\n"
        "the game's 16.2 (the published 30 km), 20 s of flight for 30, no limit on\n"
        "turn load. Every Fulcrum and Flanker reads it."),
    "ammunition/wp_as-14a.ini": (
        ("3451166840",), "AmmoPoints",
        "The SU-25 mod's Kh-29L has no AmmoPoints, Power 75 with a SemiSmall impact\n"
        "for the game's 54 and Large (317 kg warhead)."),
    # Not a round: the game's mini-map settings. The copy is the 0.8.7 file
    # byte for byte, so it carries nothing of the mod's own and hid nothing
    # until 0.9.0 added a key to the game's.
    "ui/minimap.ini": (
        ("3416372890",), "SandMaxHeight",
        "Apex Predators ships the game's mini-map settings as they were before\n"
        "Sea Power 0.9.0, which added SandMaxHeight (land below 8 m fades into\n"
        "the sand colour at the coast). Nothing in the copy is the mod's own."),
}


def build_stale_vanilla_files():
    """Ship the game's copy of each STALE_VANILLA_FILES path, guarded."""
    out = []
    for rel, (shippers, marker, why) in STALE_VANILLA_FILES.items():
        found = sorted(p.parts[-3] for p in MODS.glob(f"*/{rel}")
                       if p.parts[-3] != "_vanilla")
        if not found:
            # Every stale copy is gone: the game's own file loads unaided.
            drift.skip("SEST_Collection_Fixes", rel,
                       f"no mod ships the stale copy any more (was {', '.join(shippers)}); "
                       "the game's own loads, no restore needed")
            continue
        if found != sorted(shippers):
            sys.exit(f"{rel}: now shipped by {found}, not {list(shippers)} - "
                     "re-decide which copy should load before restoring the game's")
        t = read("_vanilla/original", rel)
        has = (lambda text: marker in text) if marker.startswith("[") else \
              (lambda text: re.search(rf"^{marker}\s*=\s*\S", text, re.M) is not None)
        if not has(t):
            sys.exit(f"{rel}: the game's copy no longer has {marker} - re-verify")
        if all(has(read(m, rel)) for m in shippers):
            sys.exit(f"{rel}: the stale copy now has {marker} too - compare again and "
                     "retire the restore if it caught up")
        write(rel, t,
              f"SEST Collection Fixes - the game's own {rel}, verbatim, over the\n"
              f"stale copy in {', '.join(shippers)}.\n{why}")
        out.append(Path(rel).stem)
    return out


# The same for systems sections: a mod redefines a game section with values
# that change units other than its own. systems/ merges key by key, and SEST
# sits above every mod, so the game's whole body restated here wins every key.
STALE_VANILLA_SENSORS = {
    "Type2031": (("3491248180",),
                 "The Royal Navy's [Type2031] cuts the towed array's PassiveRange from\n"
                 "90 km to 23 km and its Gain from 56 to 50 dB; the Type 23s SEST\n"
                 "fields tow it."),
    # 0.9.0 (11 Nov 2026) halved the Western MAD, 1.0 to 0.5 nm. The PLAN mod
    # carries the game's own section as it stood until then, key for key, so
    # until 0.9.0 it changed nothing and since 0.9.0 it holds every aircraft
    # that mounts the set at the old range. (The deprecated Wedgetail mod's
    # older copy of the whole file named it too, below the PLAN mod, until
    # MNO 1.2 retired that item; docs/campaigns/southern-watch/build-notes.md.)
    "AN/ASQ-81V2": (("3417801942",),
                    "Sea Power 0.9.0 cut this MAD's MaxDetectionRange from 1.0 to 0.5 nm.\n"
                    "The Chinese Navy (PLAN) mod restates the section as the game had it\n"
                    "before, so the Sea Kings, the MV-75 and the other aircraft that\n"
                    "mount it kept the old range."),
}


def restore_vanilla_sensor_sections():
    out, blocks = [], []
    vanilla = read_file(MODS / "_vanilla" / "original" / "systems" / "sensors.ini")
    for name, (shippers, why) in STALE_VANILLA_SENSORS.items():
        pat = re.compile(rf"^\[{re.escape(name)}\][^\n]*\n(.*?)(?=^\[|\Z)", re.S | re.M)
        definers = sorted(f.parts[-3] for f in MODS.glob("*/systems/sensors.ini")
                          if f.parts[-3] != "_vanilla" and pat.search(read_file(f)))
        if not definers:
            drift.skip("SEST_Collection_Fixes", f"[{name}]",
                       f"no mod redefines the sensor any more (was {', '.join(shippers)}); "
                       "the game's own section loads, no restore needed")
            continue
        if definers != sorted(shippers):
            sys.exit(f"[{name}]: now defined by {definers}, not {list(shippers)} - re-decide")
        m = pat.search(vanilla)
        if not m:
            sys.exit(f"[{name}]: gone from the game's sensors.ini - re-verify")
        body = m.group(1).strip()
        for mod in shippers:
            theirs = pat.search(read_file(MODS / mod / "systems" / "sensors.ini")).group(1).strip()
            if theirs == body:
                sys.exit(f"[{name}]: {mod}'s copy now matches the game's - retire the restore")
        blocks.append("".join(f"# {l}\n" for l in why.splitlines())
                      + f"# The game's own definition, restored over {', '.join(shippers)}.\n"
                      + f"[{name}]\n{body}\n")
        out.append(f"[{name}]")
    if blocks:
        path = OUT / "systems" / "sensors.ini"
        path.parent.mkdir(parents=True, exist_ok=True)
        prior = path.read_text(encoding="utf-8") if path.exists() else ""
        path.write_text(prior + ("\n" if prior else "")
                        + "# Game sensor sections restored over a mod's stale redefinition.\n\n"
                        + "\n".join(blocks), encoding="utf-8")
    return out


# The deprecated E-7A Wedgetail item (3499239964) ships a copy of the game's
# whole systems/sensors.ini from before 0.9.0 beside its own radar. Sitting at
# load position 103, its copy is the winning definition of about 220 of the
# game's own sensor sections - [Eyes], [Optics], SPS-49, SPG-62, SQS-53 and
# MGK-355 among them - at pre-0.9.0 values, without keys the game has added
# since (FCSolutionGainRate, SignalProcessing, MaxConvergenceZones). It also
# shadows the deliberate versions of mods listed below it (Red Storm Arsenal's
# SPG-60, SPG-62 and MGK-355, the Royal Navy's and RADF's Type 293Q). The
# owner chose on 30 Nov 2026 to undo that: for every game sensor section the
# copy wins with different keys, this pack carries what would win if the copy
# were not there - the next mod in the load order that defines the section
# differently, else the game's own text. The item's own sections (its MESA
# radar and the rest no game file defines) are left alone, and the item stays
# required.
#
# The game's text is that of the newest build in data/game-builds.json (the
# list runs oldest first), exported from the owner's PC into
# data/game-reference/<version>/ (systems/*.ini and changelog.txt), not
# mods-source/_vanilla (0.9.0). It follows the game: on Build 261204 the game
# corrected Top Dome, Plinth Net, Scoop Pair, Pop Group and the RGB sonobuoys,
# and this pack, built from the 261130 text, put the old values back over
# those fixes (found 16 Dec 2026). A newest build with no export stops the
# build rather than restoring an older build's text.
STALE_SENSOR_COPY = "3499239964"
# MNO 1.2 retired the item (owner, 19 Dec 2026: the E-7A is now Modern RAN's).
# Its old text is not gone with it: the KC-135 item's copy (STALE_VANILLA_COPIES),
# P-750 Meteorit-A and the French helicopter package carry the same pre-0.9.0
# sections word for word, and RADF (STALE_COMBAT_COPIES) its Type 293Q, all
# lower in the load order, so 25 sensors would fall back to old values. The
# item's game sections are kept as build input (STALE_SENSOR_REFERENCE) and
# stand in its old slot, just below STALE_SENSOR_SLOT_BELOW, so this restore
# writes what it wrote while the item was loaded.
STALE_SENSOR_REFERENCE = (Path(__file__).resolve().parent / "retired-upstream" / STALE_SENSOR_COPY
                          / "systems" / "sensors.ini")
STALE_SENSOR_SLOT_BELOW = "3808882954"


def stale_sensor_definitions():
    """system_definitions("sensors.ini"), with the retired copy in its old slot
    when its item is no longer exported."""
    defs = system_definitions("sensors.ini")
    if (MODS / STALE_SENSOR_COPY / "systems" / "sensors.ini").is_file():
        return defs
    rank = load_rank()
    if STALE_SENSOR_SLOT_BELOW not in rank:
        sys.exit(f"{STALE_SENSOR_SLOT_BELOW} left the load order: re-decide STALE_SENSOR_SLOT_BELOW")
    slot = rank[STALE_SENSOR_SLOT_BELOW] + 0.5
    defs = {k: list(v) for k, v in defs.items()}
    for name, header, body in ini_sections(read_file(STALE_SENSOR_REFERENCE).replace("\r", "")):
        defs.setdefault(name, []).append((slot, STALE_SENSOR_COPY, header, body))
    for v in defs.values():
        v.sort(key=lambda t: t[0])
    return defs


def game_reference():
    """The newest listed game build and its exported systems folder."""
    builds = json.loads((ROOT / "data" / "game-builds.json").read_text(encoding="utf-8"))["builds"]
    version = builds[-1]["version"]
    path = ROOT / "data" / "game-reference" / version
    if not (path / "systems" / "sensors.ini").is_file() or not (path / "changelog.txt").is_file():
        sys.exit(f"{path}: no export of the game's systems folder for {version}, the newest build in "
                 "data/game-builds.json. Copy Sea Power_Data/StreamingAssets/original/systems/*.ini and "
                 "Sea Power_Data/StreamingAssets/changelog.txt from that build's install into it.")
    number, build = version.split("-", 1)
    return path, f"{number} Build {build}"


GAME_REFERENCE, GAME_LABEL = game_reference()


def restore_stale_sensor_copy():
    game_file = GAME_REFERENCE / "systems" / "sensors.ini"
    game = {n: (h, b) for n, h, b in ini_sections(read_file(game_file).replace("\r", ""))}
    if len(game) < 500:
        sys.exit(f"{game_file}: only {len(game)} sections - not the game's sensors.ini")
    held = set(STALE_VANILLA_SENSORS) | set(BROKEN_RADAR_KEYS) | set(MISSING_SENSORS)
    restored, blocks, sources = [], [], {}
    for name, cands in sorted(stale_sensor_definitions().items()):
        if name in held or name not in game:
            continue
        loaded = [c for c in cands if c[0] < 10**5]          # in the load order, or vanilla
        if not loaded or loaded[0][1] != STALE_SENSOR_COPY:
            continue                                         # someone above it wins
        stale = keyed(loaded[0][3])
        if stale == keyed(game[name][1]):
            continue                                         # the copy says what the game says
        # A mod known to ship a whole stale copy of the game's systems files
        # (STALE_VANILLA_COPIES, STALE_COMBAT_COPIES) is not a deliberate
        # definition either: skip it and fall through to the game's text.
        nxt = next((c for c in loaded[1:] if c[1] != "_vanilla" and keyed(c[3]) != stale
                    and c[1] not in STALE_VANILLA_COPIES + STALE_COMBAT_COPIES), None)
        if nxt:
            src, header, body = nxt[1], nxt[2], nxt[3]
            why = f"the next definition in the load order, from {src}"
        else:
            src, (header, body) = "game", game[name]
            why = f"the game's own definition ({GAME_LABEL})"
        blocks.append(f"# [{name}]: {why}, restored over the pre-0.9.0 copy in {STALE_SENSOR_COPY}.\n"
                      f"{header}\n{own_lines(body)}\n")
        restored.append(name)
        sources[src] = sources.get(src, 0) + 1
    if len(restored) < 150:
        sys.exit(f"only {len(restored)} sections restored over {STALE_SENSOR_COPY} - expected about 220; "
                 "has the item changed? Re-decide STALE_SENSOR_COPY")
    path = OUT / "systems" / "sensors.ini"
    path.parent.mkdir(parents=True, exist_ok=True)
    prior = path.read_text(encoding="utf-8") if path.exists() else ""
    have = {n for n, _, _ in ini_sections(prior)}
    clash = sorted(have & set(restored))
    if clash:
        sys.exit(f"sensors.ini would define these twice: {clash}")
    path.write_text(prior + ("\n" if prior else "")
                    + f"# Game sensor sections the deprecated E-7A item's pre-0.9.0 copy ({STALE_SENSOR_COPY}) "
                      + ("would otherwise hold.\n\n" if (MODS / STALE_SENSOR_COPY).is_dir() else
                         "held until MNO 1.2 retired it, kept at these values so the\n# same old text "
                         "other mods lower in the load order carry does not take them back.\n\n")
                    + "\n".join(blocks), encoding="utf-8")
    return restored, sources

# Sensor types that units mount but NO mod defines, so the sensor is inert.
# systems/ merges section-by-section, so supplying the missing definition adds
# capability without overriding anybody. Each is CLONED from the closest
# same-class, same-era definition rather than invented - donor named per entry.
#
#   new type          donor                       who mounts it (mission units)
MISSING_SENSORS = {
    "SPQ-9B": ("3499239964", "SPQ-9B",
               "US Navy X-band search radar of the Flight IIA and III Burkes. "
               "Euromod - Modern US Navy's Burkes (13 hulls) mount it under this "
               "name and no mod MNO requires defines it: until MNO 1.2 the "
               "deprecated E-7A item's sensors.ini did. Carried over unchanged "
               "from that copy (retired-upstream/3499239964)."),
    "Side_Globe": ("_vanilla/original", "Gurzuf",
                   "Soviet shipboard noise jammer, NATO's Side Globe. Donor is "
                   "vanilla's own Side Globe, which 0.8.3 (1 Oct 2026) added "
                   "under its Soviet name Gurzuf for Kiev, Kirov, Slava, Kara "
                   "and Kresta (until then the donor was Start_ECM, the "
                   "Sovremenny's smaller set). Mounted under this name by "
                   "ru_cv_varyag and wp_rkr_pyotr_veliky, both fielded."),
    "Rum_Tub": ("_vanilla/original", "Start_ESM",
                "Soviet shipboard ESM array, the receive half of the same suite "
                "as Side Globe. Mounted by wp_rkr_pyotr_veliky."),
    "J/OPS-20": ("3629144864", "eu_nav_radar",
                 "JMSDF navigation radar. Donor is Euromod's modern naval "
                 "navigation radar. Mounted by jmsdf_ddg_maya, fielded."),
    "pla_pod_kg-800": ("_vanilla/original", "Azaliya_OECM",
                       "PLAN escort jamming pod on the J-15D, the type's whole "
                       "reason to exist. Donor is vanilla's Soviet EW-aircraft "
                       "jammer at 5 kW - deliberately a fraction of the NGJ's "
                       "75 kW in SEST_Growler_NGJ_MALICE, so red gets a working "
                       "jammer rather than a Growler. 8 airframes fielded."),
    "4th_Gen_FLIR": ("_vanilla/original", "AdvancedOptics",
                     "EO/IR turret on the Z-9D. Donor is vanilla's advanced "
                     "optical sight."),
    "ZW06": ("3629144864", "eu_zw06",
             "Signaal ZW06 surface-search radar on Euromod-Brazilian Armed "
             "Forces' Niteroi and Niteroi 2005. EUROMOD-Armada de Chile "
             "defined it until its 22 Oct 2026 update, which dropped its own "
             "copy for Euromod's eu_zw06, the donor here. The world campaign "
             "places two Niteroi 2005 at Rio."),
    "EOMS-NG": ("3567256221", "EOMS_NG",
                "Safran EOMS-NG electro-optical search sensor (40 km, air and "
                "surface, datalinked): SensorSystem6 on fr_cvn_charles-de-gaulle, "
                "SensorSystem5 on fr_cvn_charles-de-gaulle_late. Charles De "
                "Gaulle & Modern French Navy renamed its definition [EOMS_NG] "
                "in the 28 Oct 2026 export and left both carriers naming "
                "EOMS-NG. The donor is that renamed section, so the clone is "
                "the author's current definition, which dropped the old one's "
                "RPM=60 and Bonus IRST range multipliers. Southern Watch D3 "
                "places the carrier, the RAN campaigns' allied rosters sell it "
                "and the World Sandbox fields both hulls."),
    # The Y-8/Y-9 Special Mission Aircraft Family (3637954857) was the only
    # mod that defined these two. Its author removed it from the Workshop
    # and the owner unsubscribed it (12 Nov 2026 capture), so SEST defines
    # them, modelled on the game's own sections. Nothing of that mod's file
    # or values is used.
    "KQT-8": ("_vanilla/original", "WP_MAD",
              "KQT-8 MAD, the magnetic anomaly detector the PLAN Pack's own "
              "plan_y-8fq and plan_y-9fq mount (SensorSystem5) and its "
              "language files name \"KQT-8 MAD\". The Y-8/Y-9 family "
              "(3637954857), removed from the Workshop on 12 Nov 2026, was "
              "its only definer. SEST models it on the game's own airborne "
              "MAD: [WP_MAD], the Il-38's and Tu-142M's, four-engine "
              "turboprop patrol aircraft like the Y-8FQ and Y-9FQ (1.0 nm "
              "datalinked detection and no ModuleType; the P-3C's stock "
              "[AN/ASQ-81V2] matched it until 0.9.0 cut that set to 0.5 nm). "
              "Red Line places the Y-9FQ in "
              "four missions and sells it in its roster; Global Maritime "
              "Operations 2028 fields both."),
    "Morden_RWR": ("_vanilla/original", "AircraftRWR",
                   "Radar warning receiver the Pakistani Pack's paf_zdk-03 "
                   "mounts (SensorSystem3, #RWR). The Y-8/Y-9 family "
                   "(3637954857), removed from the Workshop on 12 Nov 2026, "
                   "was its only definer. SEST models it on the game's own "
                   "generic aircraft RWR. Makran Line fields the ZDK-03."),
}


# Radar sections whose Role or Type is a value the game does not recognise.
# SensorSystemRadar reads Type case-blind as exactly "search",
# "directedsearch" or "targeting", and RadarParameters reads Role as exactly
# "surface", "air" or "airandsurface"; anything else leaves the radar
# Undefined (an unknown Type builds no radar at all) and the Unit Reference
# shows "MISSING TEXT - [SensorType]<Role><Type>Radar". Each fix clones the
# author's section and changes that one key, pinned to the value it replaces:
# when the author corrects or changes it, the build stops so the fix can go.
#
#   section: (mod, key, author's value, correction, why)
BROKEN_RADAR_KEYS = {
    "DRUA-33": ("3567256221", "Role", "SurfaceAirAnd", "AirAndSurface",
                "submarine search radar (Rubis; the Galerna, Thomson and Hashmat "
                "mods mount it too). The author's comment beside the key lists "
                "\"AirAndSurface\"; the word order came out reversed. Reported "
                "on the PC 28 Nov 2026 as [SensorType]SurfaceAirAndSearchRadar."),
    "96l6": ("3496055699", "Type", "Direct Search", "DirectedSearch",
             "the S-500 mod's 96L6 all-altitude detection radar (wp_96l6). "
             "\"Direct Search\" is not a type the game knows, so the radar was "
             "never built. Reported on the PC 28 Nov 2026 as "
             "[SensorType]AirDirectSearchRadar."),
}
RADAR_ROLES = {"surface", "air", "airandsurface"}
RADAR_TYPES = {"search", "directedsearch", "targeting"}


def radar_value(body, key):
    """The game's reading of KEY in a section body: comments (;, //, #) cut, trimmed."""
    m = re.search(rf"^{key}[ \t]*=([^\n]*)", body, re.M)
    if not m:
        return None
    return re.split(r";|//|#", m.group(1))[0].strip()


def fix_broken_radar_keys():
    out, blocks = [], []
    rank = load_rank()
    order = sorted((t for t in rank if t.isdigit()), key=rank.get)
    for name, (mod, key, old, new, why) in BROKEN_RADAR_KEYS.items():
        pat = re.compile(rf"^\[{re.escape(name)}\][^\n]*\n(.*?)(?=^\[|\Z)", re.S | re.M)
        definers = [t for t in order if (MODS / t / "systems" / "sensors.ini").is_file()
                    and pat.search(read_file(MODS / t / "systems" / "sensors.ini"))]
        if not definers or definers[0] != mod:
            sys.exit(f"[{name}]: the winning definition is now {definers[:1] or 'none'}, "
                     f"not {mod} - re-decide BROKEN_RADAR_KEYS")
        body = pat.search(read_file(MODS / mod / "systems" / "sensors.ini")).group(1).rstrip()
        if radar_value(body, key) != old:
            sys.exit(f"[{name}]: {mod} now has {key}={radar_value(body, key)!r}, not {old!r} - "
                     "retire or update the fix")
        fixed = re.sub(rf"^({key}[ \t]*=)[^\n]*?(?=[ \t]*(//|;|#|$))", lambda m: m.group(1) + new,
                       body, count=1, flags=re.M)
        if radar_value(fixed, key) != new:
            sys.exit(f"[{name}]: could not set {key}={new}")
        body = "\n".join(l for l in fixed.splitlines() if not l.strip().startswith("#Users:"))
        blocks.append(f"# {name}: {why}\n"
                      f"# Cloned from [{name}] in {mod}; one change: {key}={old} becomes {key}={new}.\n"
                      f"[{name}]\n{body}\n")
        out.append(name)
    # Any other winning radar the game cannot read is reported, not guessed at.
    seen, odd = set(), []
    for t in order:
        f = MODS / t / "systems" / "sensors.ini"
        if not f.is_file():
            continue
        for m in re.finditer(r"(?ms)^\[([^\]]+)\][^\n]*\n(.*?)(?=^\[|\Z)", read_file(f)):
            sec, body = m.group(1), m.group(2)
            if sec in seen:
                continue
            seen.add(sec)
            if radar_value(body, "Kind") != "Radar" or sec in BROKEN_RADAR_KEYS:
                continue
            role, typ = radar_value(body, "Role"), radar_value(body, "Type")
            if role is None and typ is None:
                continue        # an unfinished stub (3499239964's Snoop_Pair): nothing to read
            if (role or "").lower() not in RADAR_ROLES or (typ or "").lower() not in RADAR_TYPES:
                odd.append(f"[{sec}] in {t}: Role={role!r} Type={typ!r}")
    if odd:
        sys.exit("radar sections the game cannot read - add them to BROKEN_RADAR_KEYS:\n  "
                 + "\n  ".join(odd))
    if blocks:
        path = OUT / "systems" / "sensors.ini"
        path.parent.mkdir(parents=True, exist_ok=True)
        prior = path.read_text(encoding="utf-8") if path.exists() else ""
        path.write_text(prior + ("\n" if prior else "")
                        + "# Radars whose Role or Type the game does not recognise, corrected.\n\n"
                        + "\n".join(blocks), encoding="utf-8")
    return out


# Saab JAS 39C Gripen - 2 Squadron SAAF (3838821266) names its laser designator
# [Litening]; six other mods give that name to the pod's camera (Kind=Visual).
# The game joins all sensors files by section and key, the mod nearest the top
# winning, so the one record it builds is a Visual with the Gripen's lone
# ViewArcs=360.0. The start-up message "Malformed view arcs 360.0 ... in system
# Litening" comes from that (SensorMetadataProvider.MakeVisual wants two arcs),
# and the Gripen's own lookup finds no LaserDesignator record, so its laser
# falls back to the game's 10 nm by day only, not its author's 15 nm by night too.
LITENING_MOD = "3838821266"
LITENING_UNIT = "saaf_gripen_c"
LITENING_LASER = "SEST_SAAF_Litening"


def build_litening():
    """The Gripen's designator under a name of its own, and two arcs in [Litening]."""
    pat = re.compile(r"^\[Litening\][^\n]*\n(.*?)(?=^\[|\Z)", re.S | re.M)
    source = MODS / LITENING_MOD / "systems" / "sensors" / "saaf_gripen.ini"
    m = pat.search(read_file(source)) if source.is_file() else None
    if not m or radar_value(m.group(1), "Kind") != "LaserDesignator":
        sys.exit("[Litening]: the SAAF Gripen no longer defines a laser designator of that name - drop build_litening")
    unit = read_file(MODS / LITENING_MOD / "aircraft" / f"{LITENING_UNIT}.ini")
    section = re.search(r"^\[(SensorSystem\d+)\][^\n]*\n(?:(?!\[)[^\n]*\n)*?SystemName[ \t]*=[ \t]*Litening\b", unit, re.M)
    if not section:
        sys.exit(f"{LITENING_UNIT}: no sensor named Litening any more - drop build_litening")
    cameras = [f.parts[-3] for f in sorted(MODS.glob("*/systems/sensors.ini"))
               if (c := pat.search(read_file(f))) and radar_value(c.group(1), "Kind") == "Visual"]
    if not cameras:
        sys.exit("[Litening]: no mod defines the camera any more - drop build_litening")
    path = OUT / "systems" / "sensors.ini"
    prior = path.read_text(encoding="utf-8") if path.exists() else ""
    path.write_text(
        prior + ("\n" if prior else "")
        + "# Litening: one name for two sensors. The camera of the other mods keeps the\n"
        "# name and their values; only the view arcs, which the SAAF Gripen's laser\n"
        "# designator left there in a form a camera cannot read, are set (all round,\n"
        "# the game's own default for a camera without arcs).\n"
        "[Litening]\nViewArcs=-181,181|-181,181\n\n"
        f"# The SAAF Gripen's laser designator, its author's values ({LITENING_MOD}),\n"
        "# under a name of its own.\n"
        f"[{LITENING_LASER}]\n{m.group(1).rstrip()}\n", encoding="utf-8")
    out_dir = OUT / "aircraft_overwrite"
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / f"{LITENING_UNIT}_litening_SEST.ini").write_text(
        f"#!extend aircraft/{LITENING_UNIT}.ini\n"
        f"# SEST Collection Fixes - {LITENING_UNIT}: its laser designator by a name of its\n"
        "# own. Six other mods use the name Litening for the pod's camera, and the game\n"
        "# keeps one record a name, so the designator was not found. Only SystemName is\n"
        "# set; every other key, the file and its credit stay the author's (Boon).\n\n"
        f"[{section.group(1)}]\nSystemName={LITENING_LASER}\n", encoding="utf-8")
    names = OUT / "language_en" / "systemgroups.ini"
    names.parent.mkdir(parents=True, exist_ok=True)
    names.write_text(
        "# The name the unit lists show for SEST Collection Fixes' own sensor.\n"
        "[SystemNames]\n"
        f"{LITENING_LASER}=Litening (laser)|The laser designator of the Litening targeting pod. "
        "It marks targets for laser-guided bombs.\n", encoding="utf-8")
    return len(cameras)


def build_missing_sensors():
    """Supply definitions for sensor types every mod references and none defines."""
    out, blocks = [], []
    for name, (donor_mod, donor_sec, why) in MISSING_SENSORS.items():
        # If anyone starts defining it, ours would shadow theirs - stop instead.
        for f in (ROOT / "mods-source").rglob("systems/sensors.ini"):
            if re.search(rf"^\[{re.escape(name)}\]", read_file(f), re.M):
                sys.exit(f"{name} is now defined by {f.parts[-3]} - drop it from "
                         "MISSING_SENSORS rather than shadowing upstream")
        src = read_file(STALE_SENSOR_REFERENCE if donor_mod == STALE_SENSOR_COPY
                        and not (MODS / donor_mod).is_dir()
                        else MODS / donor_mod / "systems" / "sensors.ini")
        # 0.8.3 writes "[Gurzuf] # Side Globes": a header may carry a comment.
        m = re.search(rf"^\[{re.escape(donor_sec)}\][^\n]*\n(.*?)(?=^\[|\Z)", src, re.S | re.M)
        if not m:
            sys.exit(f"donor sensor [{donor_sec}] missing from {donor_mod} - rebase")
        body = "\n".join(l for l in m.group(1).strip().splitlines()
                         if not l.strip().startswith("#Users:"))
        blocks.append(f"# {name}: {why}\n"
                      f"# Cloned from [{donor_sec}] in {donor_mod}.\n"
                      f"[{name}]\n{body}\n")
        out.append(name)
    if blocks:
        (OUT / "systems").mkdir(parents=True, exist_ok=True)
        (OUT / "systems" / "sensors.ini").write_text(
            "# SEST Collection Fixes - sensor types that units mount but no mod\n"
            "# defines, so the sensor does nothing at all. systems/ files merge\n"
            "# section-by-section, so these ADD the missing definitions without\n"
            "# overriding anything. Every one is cloned from the closest\n"
            "# same-class, same-era definition; none is invented.\n\n"
            + "\n".join(blocks), encoding="utf-8")
    return out


# Loadout keys offered in a picker with no display name anywhere, so the UI
# shows the raw key. language_*/ merges key-by-key, so these are additive.
MISSING_LOADOUT_NAMES = {
    "Strike158": "Strike (AGM-158 JASSM)",
    "Strike86": "Strike (AGM-86 ALCM)",
    "StrikeNuke": "Strike (nuclear)",
    "CAS1": "Close Air Support (alt)",
    "StrikePrecision1": "Strike Precision (alt)",
    "StrikeLowAltitude": "Strike Low Altitude",
    # upstream typo: vanilla's key is AirToAirLongRange with a capital R, so the
    # Su-35's lowercase spelling matches nothing and shows raw in the picker
    "AirToAirLongrange": "Air To Air Long Range",
    # U.S. Navy 2027's MH-60R (the winning Seahawk, sold in Southern Watch
    # and flown in White Water's Ship's Flight) and the JMSDF SH-60K offer
    # these two and no mod names them - the picker read "MISSING TEXT -
    # [LoadoutNames]Anti-shipLate". Early hangs a Penguin with the Hellfires;
    # Late is Hellfires alone.
    "Anti-shipEarly": "Anti-ship (Penguin, Hellfire)",
    "Anti-shipLate": "Anti-ship (Hellfire)",
    # The Mi-24P's alternates, in the same (alt) style as the rows above.
    "DefaultAlt": "Default (alt)",
    "DefaultHeavy": "Default Heavy",
    "AntiArmorAlt": "AntiTank (alt)",
    "AntiArmorHeavy": "AntiTank Heavy",
    # J-36: YJ-91 and AKF-98 anti-radiation rounds with PL-15s.
    "AntiRadiation": "Anti-Radiation",
    # AS 332M Cougar: _1 dummies the .50 cal and keeps the 20 mm door gun,
    # _2 the reverse.
    "CASLight_1": "Close Air Support Light (20 mm)",
    "CASLight_2": "Close Air Support Light (.50 cal)",
    # RC-135V/W Rivet Joint (3808882954): its SIGINT fit was named nowhere in
    # the mod (30 Sep 2026) and is since the author's 14 Oct 2026 update
    # ("SIGINT / ELINT Reconnaissance"), so the entry went that day.
    # Tu-95MA: an upstream typo for Default with no weapon section behind
    # it, so the fit carries nothing. Named for what it is rather than
    # disguised as the real Default.
    "Defaul": "Unarmed (mod typo)",
    # The YF-23 (3796349767), the Fury escort and strike (3804868806) and the
    # MV-75 (3810611344) added a Steelfin loadout on 16 Oct 2026, the
    # air-launched interceptor each mod ships as usn_steelfin_air ("Air-launched
    # Steelfin interceptor"), and none of them names the loadout. Since 17 Oct
    # the Steelfin mod (3820576916) names it "Steelfin"; none of the three
    # requires that mod, so the entry stays, with the same text.
    "Steelfin": "Steelfin",
    # The Pakistani Pack's JF-17 Block II and III (3812140001), sold in Makran
    # Line from 11 Nov 2026, offer three long-range strike alternates no mod
    # names; the PLAAF pack's J-10A and J-10C and the J-10CE use the first two
    # keys with other stores, so the names say only which alternate.
    "StrikeLongRange1": "Strike Long Range (alt 1)",
    "StrikeLongRange2": "Strike Long Range (alt 2)",
    "StrikeLongRange3": "Strike Long Range (alt 3)",
}


RAN_SEAHAWK = "Squadron20"


def build_mh60r_names():
    """[usn_mh-60r] display names for the composed squadron table.

    language_*/ merges key-by-key, and 3590477166 - which loads above
    3737267013 - names Squadron1-3 after ITS three squadrons (HSM-51/74/77),
    so over 3737267013's liveries (HSM-35/37/40) the names would be wrong.
    Squadron1-3 and the callsign list are copied from 3737267013's own file;
    Squadron20 and its callsign are the one addition.
    """
    src = read("3737267013", "language_en/aircraft_names.ini").replace("\r\n", "\n")
    sec = re.search(r"^\[usn_mh-60r\]\n(.*?)(?=^\[|\Z)", src, re.S | re.M)
    if not sec:
        sys.exit("3737267013 no longer names usn_mh-60r - rebase build_mh60r_names")
    keys = dict(re.findall(r"^(Squadron[123]|Callsigns)=(.+)$", sec.group(1), re.M))
    if set(keys) != {"Squadron1", "Squadron2", "Squadron3", "Callsigns"} or \
            "Squadron20" in keys["Callsigns"]:
        sys.exit(f"usn_mh-60r names changed upstream ({sorted(keys)}) - rebase")
    keys[RAN_SEAHAWK] = "MH-60R 816 Squadron RAN,MH-60R"
    keys["Callsigns"] += f"|{RAN_SEAHAWK},Tiger"
    order = ["Squadron1", "Squadron2", "Squadron3", RAN_SEAHAWK, "Callsigns"]
    body = ("# SEST Collection Fixes - names for the composed usn_mh-60r squadron\n"
            "# table: Squadron1-3 and Callsigns as 3737267013 wrote them (the\n"
            "# livery owner), plus the RAN squadron. Merges key-by-key.\n"
            "[usn_mh-60r]\n" + "".join(f"{k}={keys[k]}\n" for k in order))
    (OUT / "language_en").mkdir(parents=True, exist_ok=True)
    (OUT / "language_en" / "aircraft_names.ini").write_text(body, encoding="utf-8")


def build_missing_loadout_names():
    src = read_file(MODS / "_vanilla/original" / "language_en" / "loadout_names.ini")
    clash = [k for k in MISSING_LOADOUT_NAMES if re.search(rf"^{re.escape(k)}=", src, re.M)]
    if clash:
        sys.exit(f"vanilla now names these loadouts: {clash} - drop them here")
    body = ("# SEST Collection Fixes - display names for loadout keys that no mod\n"
            "# names, which the picker would otherwise show as the raw key.\n"
            "# language_*/ merges key-by-key, so nothing upstream is replaced.\n"
            "[LoadoutNames]\n"
            + "".join(f"{k}={v}\n" for k, v in MISSING_LOADOUT_NAMES.items())
            + "".join(corrected_names(MISNAMED_LOADOUTS, "loadout_names.ini")))
    (OUT / "language_en").mkdir(parents=True, exist_ok=True)
    (OUT / "language_en" / "loadout_names.ini").write_text(body, encoding="utf-8")
    return list(MISSING_LOADOUT_NAMES)


# The game's loading-screen text: the SEST quotation set in place of the
# game's gameplay tips (10 Oct 2026, the media pack report's "no original-game
# tips under the new imagery"). language_*/ merges key-by-key across the load
# order, and the keys are positional (Count, Header, Tip001...), so ANY mod
# that puts a [LoadingTips] section in language_en/ overwrites vanilla's tips
# one for one, whatever its file is called. The PLAAF Aircraft Pack
# (3812111085) does exactly that from language_en/loading_tips_plaaf.ini -
# eleven tips and a header in Chinese, filed under the English folder - and
# the player's first screen after subscribing read entirely in Chinese (3 Oct
# 2026). The pack ships from the top of the order, so its Count, Header and
# Tip001..TipNNN win over both; Count stops the panel at the last quotation,
# so a vanilla tip numbered beyond it is never drawn. The section is written
# whole and its first line declares the replacement, which is how
# tools/check_vanilla_drift.py tells a vanilla tip this masks on purpose from
# one a builder shadowed by mistake. The other languages' tips are the
# game's, untouched.
LOADING_HEADER = "QUOTATION"


def build_loading_tips():
    vanilla = MODS / "_vanilla/original" / "language_en" / "loading_tips.ini"
    src = read_file(vanilla).replace("\r\n", "\n").lstrip("\ufeff")
    count = re.search(r"^Count=(\d+)\s*$", src, re.M)
    tips = [int(n) for n in re.findall(r"^Tip(\d+)=", src, re.M)]
    if "[LoadingTips]" not in src or not count or not re.search(r"^Header=", src, re.M):
        sys.exit("vanilla loading_tips.ini no longer has the [LoadingTips] shape - re-check")
    n = int(count.group(1))
    if tips != list(range(1, n + 1)):
        sys.exit(f"vanilla loading_tips.ini: Count={n} but the tips run {tips[:3]}..{tips[-3:]} - "
                 "re-check: the panel is assumed to draw Tip001..Count")
    lines = [quotes.tip_line(q) for q in quotes.QUOTES]
    offenders = []
    for f in sorted(MODS.glob("*/language_en/*.ini")):
        if f.parts[-3].startswith("_"):
            continue
        if re.search(r"^\[LoadingTips\]", read_file(f), re.M):
            offenders.append(f"{f.parts[-3]}/{f.name}")
    head = ("# replaces: [LoadingTips]\n"
            "# SEST Collection Fixes - the loading-screen text: the SEST quotation set\n"
            f"# ({len(lines)} lines, integration/common/quotes.py) in place of the game's {n} tips.\n"
            "# language_en/ merges key-by-key and this pack loads first, so Count, Header and\n"
            "# every Tip below win; Count ends the panel at the last quotation")
    if offenders:
        head += (",\n# over vanilla's tips and the [LoadingTips] section another mod files under\n"
                 "# language_en/ (" + ", ".join(offenders) + ").\n")
    else:
        head += ".\n"
    body = (f"[LoadingTips]\nCount={len(lines)}\nHeader={LOADING_HEADER}\n"
            + "".join(f"Tip{i:03d}={t}\n" for i, t in enumerate(lines, 1)))
    (OUT / "language_en").mkdir(parents=True, exist_ok=True)
    (OUT / "language_en" / "loading_tips.ini").write_text(head + body, encoding="utf-8")
    return offenders, len(lines)


# English display names for rounds whose only provider names them in another
# language under language_en/. The PLAAF Aircraft Pack's ammunition_names.ini is
# English throughout except its H-6J ESM pod, which it names in Chinese; the
# bottom bar shows that line as the mod wrote it. language_*/ merges
# key-by-key, so one key here renames one store and touches nothing else.
#   store id -> (owning mod, English line in the game's own name,,type,blurb form)
ENGLISH_STORE_NAMES = {
    "plaaf_h-6j_esm_pod": ("3812111085",
        "RKL-600 ELINT pod,,ELINT pod,The RKL-600 is the H-6J's long-range passive "
        "electronic-reconnaissance pod. It detects and tracks the radar emissions of "
        "hostile warships at long range and passes fire-control data to the "
        "bomber's anti-ship missiles."),
}

# Rounds named after a weapon they are not: id -> (owning mod, the line's start today, the corrected start).
# The rest of the author's line is kept. The build stops when the author changes the line.
MISNAMED_STORES = {
    # There is no powered GBU-32: Boeing's Powered JDAM / JDAM LR is the GBU-75, with a 500 lb warhead.
    # This round homes by radar, so it stands for the maritime strike version Boeing plans (no designation of its own).
    "mq28_gbu-32": ("3855033344",
        "GBU-32(V)2/B JDAM-LR,Powered JDAM,Long-Range Cruise Bomb,1000-lb Boeing PJDAM turbojet-powered "
        "Long-Range penetrator weapon with",
        "GBU-75/B JDAM-LR,Maritime Strike,Long-Range Cruise Bomb,Boeing's turbojet-powered JDAM with a 500-lb warhead and"),
}
MISNAMED_LOADOUTS = {
    "Heavy_JDAM": ("3855033344", "1x GBU-32 JDAM-LR", "1x GBU-75 JDAM-LR"),
}


def corrected_names(table, filename):
    out = []
    for key, (mod, was, now) in table.items():
        donor = MODS / mod / "language_en" / filename
        m = re.search(rf"^{re.escape(key)}=(.*)$", read_file(donor), re.M) if donor.exists() else None
        if not m:
            continue
        if was not in m.group(1):
            sys.exit(f"{key}: {mod} changed its name line - review its entry in MISNAMED_*")
        out.append(f"{key}={m.group(1).strip().replace(was, now)}\n")
    return out


def build_english_store_names():
    named = corrected_names(MISNAMED_STORES, "ammunition_names.ini")
    for sid, (mod, line) in ENGLISH_STORE_NAMES.items():
        donor = MODS / mod / "language_en" / "ammunition_names.ini"
        if not donor.exists():
            continue
        m = re.search(rf"^{re.escape(sid)}=(.*)$", read_file(donor), re.M)
        if not m:
            continue
        if not re.search(r"[\u4e00-\u9fff]", m.group(1)):
            sys.exit(f"{sid}: {mod} now names it in English - drop it from ENGLISH_STORE_NAMES")
        named.append(f"{sid}={line}\n")
    if not named:
        return []
    body = ("# SEST Collection Fixes - English names for stores whose only provider\n"
            "# names them in another language under language_en/, or names them after\n"
            "# another weapon. Key-by-key merge:\n"
            "# one key renames one store, nothing else is touched.\n"
            "[AmmunitionNames]\n" + "".join(named))
    (OUT / "language_en").mkdir(parents=True, exist_ok=True)
    (OUT / "language_en" / "ammunition_names.ini").write_text(body, encoding="utf-8")
    return [n.split("=", 1)[0] for n in named]


# Vessel name sections whose ONLY provider is a mod the collection is shedding.
#   unit id -> (mod that shipped the section, the section text verbatim)
# usn_cvn_nimitz_2000s: the hull is won by Murder Hornet (3430135740), which
# ships no language file at all. Its Type/class/hull names came solely from the
# DEPRECATED MyGo Super Hornet (3426791311) - the mod docs/setup-runbook.md
# tells the user to unsubscribe - and there they sat on line 1 behind a UTF-8
# BOM. Without them the picker files the carrier under "Missing Type" and
# labels it "MISSING: usn_cvn_nimitz_2000s name or squadron reference".
# language_*/ merges key-by-key, so carrying the section verbatim is a no-op
# while a provider is present and keeps the names when it goes.
#
# THE CARRY HOLDS THE TEXT, NOT A POINTER TO IT. Reading the section out of the
# donor at build time works only while the donor is still exported - which is
# exactly the case the carry exists to survive. MyGo was unsubscribed on
# 19 Sep 2026, the next export dropped the file, and the build then died on it
# instead of quietly keeping the names. The text below is the section as it
# stood in mods-source/3426791311/language_en/vessel_names.ini at 7a31060c, the
# last export that shipped it. While the donor IS present the build re-reads it
# and fails on any drift, so this copy cannot go stale unnoticed.
CARRIED_VESSEL_NAMES = {
    "usn_cvn_nimitz_2000s": ("3426791311", """\
Type=CVN,Aircraft Carrier
Default=Nimitz-class (2000s),Nimitz
DefaultDescription=The largest warships in USN service during the Cold War the Nimitz-class is a nuclear powered supercarrier displacing over 100000 tons. These ships are one of the most threatening ways that the USN has to project power away from the US coastline.
Variant1=Nimitz CVN-68,Nimitz
Variant2=Dwight D. Eisenhower CVN-69,Eisenhower
Variant3=Carl Vinson CVN-70,Vinson"""),
}


def build_carried_vessel_names():
    blocks, out = [], []
    for uid, (donor_mod, carried) in CARRIED_VESSEL_NAMES.items():
        donor = MODS / donor_mod / "language_en" / "vessel_names.ini"
        if donor.exists():
            m = re.search(rf"^\[{re.escape(uid)}\]\n(.*?)(?=^\[|\Z)",
                          read_file(donor), re.S | re.M)
            if not m:
                sys.exit(f"[{uid}] no longer in {donor_mod}'s vessel_names.ini - rebase")
            live = m.group(1).strip("\n")
            if live != carried:
                sys.exit(f"[{uid}] has drifted in {donor_mod}. Update "
                         f"CARRIED_VESSEL_NAMES to the live text:\n{live}")
        blocks.append(f"[{uid}]\n{carried}\n")
        out.append(uid)
    if blocks:
        (OUT / "language_en").mkdir(parents=True, exist_ok=True)
        (OUT / "language_en" / "vessel_names.ini").write_text(
            "# SEST Collection Fixes - vessel name sections carried verbatim from the\n"
            "# only mod that provides them, so the unit keeps its type, class and hull\n"
            "# names when that mod is unsubscribed. language_*/ merges key-by-key, so\n"
            "# nothing upstream is replaced. See CARRIED_VESSEL_NAMES in build_patch.py.\n\n"
            + "\n".join(blocks), encoding="utf-8")
    return out


# ---------------------------------------------------------------- 0.8.3 combat
# Sea Power 0.8.3 (1 Oct 2026) gave every hull an OODA profile named from a
# [CombatSystems] block, and re-modelled CIWS bursts as projectiles with a
# new key set (FireControlMode, ReactionTime, BurstTime, VolleyMaxRounds,
# VolleyCooldown; MissileInterceptChance is now a "calibration anchor" - the
# Phalanx fell from 65 to 40). The tables and helpers shared with the RAN
# Fleet and Mogami builders are in integration/common/combat.py; what this
# pack adds is the collection-wide part, in three pieces:
#
#   build_combat_systems  systems/combatsystems.ini - the SEST_ profiles, and
#                         (since 0.9.0) the game's own profiles restored where
#                         two mods' stale copies of the whole file shadow them.
#   build_ciws            systems/weapons.ini - (a) the game's own sections
#                         restored where four aircraft mods' stale copies of
#                         the whole file shadow them, (b) the mod CIWS the
#                         campaigns field, retuned onto the new keys.
#   build_extends         vessels_overwrite/ - one #!extend file per fielded
#                         mod hull that declares no combat system.

# Four aircraft mods (Tu-95MS, MORE SU24M VARIANTS, KC-135 Stratotanker,
# Su-30SM2; the second and the last have left MNO since) each ship a 213-section copy of the game's systems/weapons.ini
# whose only addition is [SA-26]; the four copies are byte-identical on every
# shared section. The copy predates 0.8.3, so 67 of its sections differed from
# the 0.8.3 game by keys the game ADDED (the CIWS model on AK630, MK15 and
# AK230; ForceMoveToLoadPosition on the Mk 10/11/13/22/26 and SA-N-1/3/4;
# FireRate on ASROC and the Mk 13...) - none it removed, none it changed on
# purpose. systems/ merges section by section, the copies outrank vanilla,
# so on every vanilla AK-630 (76 fielded mounts) and Phalanx (39) the game's
# new model is simply not read. These sections are restored here from the
# game's own file; the builder checks the copies still agree with one
# another, so a real edit by one of the authors stops the build instead of
# being overwritten. A section some other mod deliberately redefines above
# the copies is left alone: it already wins. The restore reads the game's
# file at build time, so it follows a game update by itself: on 0.9.0 it is
# 66 sections, the rebalanced AK-230, AK-630 and Phalanx among them. Since
# 13 Nov 2026 two definitions are compared by their keys, not their comments
# (keyed): three sections the copies word differently in a comment only are
# no longer restated.
STALE_VANILLA_COPIES = ("3715323261", "3722749887", "3762023575")

# The same in systems/combatsystems.ini, which 0.9.0 (11 Nov 2026) made
# matter. Euromod's Modern Royal Australian Navy mod and Royal Australian
# Defence Forces each ship the game's whole file with their own profiles
# added. Until 0.9.0 their copies of the game's 55 profiles were the game's
# text, key for key, so they changed nothing. 0.9.0 then changed ten of the
# profiles ("populated Soviet OODA systems": Alleya_2, BIP_Volna, CAAIS_64k,
# Koren_1134A and B, More_U, Planshet_35, Titanit, WDS_Mk4_Tartar, ZKJ-3),
# and the copies hold every hull on one of them at the old values - the two
# Ludas this pack points at ZKJ-3 and the Peykaap boats at Titanit among
# them. Restored by the same rule and under the same guards.
STALE_COMBAT_COPIES = ("3820759806", "3455404959")

# Mod CIWS the campaigns field, still on the pre-0.8.3 keys, retuned onto the
# new model. Vanilla's calibration ladder of 0.8.3 to 0.8.7, which these sit
# on: Phalanx Block 0 anchor 40, Block 1 (APDS) 50, AK-630 20, AK-230 10, a
# hand-aimed 20 mm 2.
#
# 0.9.0 (11 Nov 2026) MOVED VANILLA'S LADDER and these entries have not
# followed: "CIWS used flat hit rolls instead of its ballistics" was fixed
# and the guns rebalanced, to Block 0 65, Block 1 70, AK-630 40 and AK-230
# 20, with volleys cut (250, 375, 400 rounds) and cooldowns raised (10, 10
# and 30 s). CIWS_LADDER below is the ladder the table was written on, and
# the build prints the difference every time (ciws_ladder_notice). Every
# figure here is still the 3 Oct one: where an entry says "vanilla's", read
# "vanilla's of 0.8.3". Moving them is a balance decision nobody has played,
# and every other mod's CIWS (the PLAN Pack's 730 and 1130, Euromod's
# Goalkeeper and Phalanx, the Kuznetsov mod's Kashtan) sits on the same old
# ladder until its author moves it; see the 0.9.0 section of
# docs/campaigns/southern-watch/build-notes.md for the figures side by side.
# "closed": a self-contained mount (dome radar or EO on the gun) -
# FireControlMode=ClosedLoop, the Phalanx pattern. "director": an off-mount
# director, the AK-630 pattern (no closed-loop key, slower burst resolution).
# Everything not named here - Effect, positions, rotation rates, FireRate,
# RoundsLoaded, Audio - stays the mod's own; MinimumMissileInterceptTime, a
# key the game dropped, is removed. The guard stops the build when a mod
# adopts the new keys itself, so an entry is deleted the day its author
# retunes.
CLOSED = dict(ReactionTime="3.0", BurstTime="1.0")
# Vanilla's own guns as CIWS_RETUNE was written against them (0.8.3 to 0.8.7).
CIWS_LADDER = {
    "MK15":      dict(MissileInterceptChance="40", VolleyMaxRounds="500", VolleyCooldown="3.0"),
    "MK15_Blk1": dict(MissileInterceptChance="50", VolleyMaxRounds="1000", VolleyCooldown="6.0"),
    "AK630":     dict(MissileInterceptChance="20", VolleyMaxRounds="1000", VolleyCooldown="5.0",
                      VolleyRange="2000"),
    "AK230":     dict(MissileInterceptChance="10", VolleyMaxRounds="100", VolleyCooldown="10.0"),
}
CIWS_RETUNE = {
    # 30 mm Gatling CIWS, on-mount tracking: one step above the APDS Phalanx.
    # The PLAN Pack's own Type 730 and 1130 were here from the morning of 3 Oct
    # to the afternoon: its update that day moved them onto the 0.8.3 keys
    # itself (730 at anchor 65, 1130 at 90 with a 2800-round volley), so the
    # guard below retired our entries as designed. The Type 071's own copy of
    # the 730 is a different mod and still on the old keys.
    "071_Type730": ("closed", dict(MissileInterceptChance="55", AircraftInterceptChance="80",
                                   VolleyMaxRounds="700", VolleyCooldown="4.0"),
                    "the Type 071's Type 730 (was anchor 75)"),
    # eu_goalkeeper RETIRED 2026-10-09, the same way and for the same reason as
    # the PLAN Pack's pair above: Euromod Main's 9 Oct update moved its
    # Goalkeeper onto the 0.8.3 keys itself, and the guard below caught it -
    # "3629144864 now ships it on the 0.8.3 keys - drop it from CIWS_RETUNE
    # rather than retuning the author's retune". Restore the entry only if
    # Euromod reverts to the old keys.
    # Phalanx Block 1A/1B as the US, Korean and Euromod packs define them.
    "MK15B":    ("closed", dict(MissileInterceptChance="50", AircraftInterceptChance="75",
                                VolleyMaxRounds="1000", VolleyCooldown="6.0"),
                 "Phalanx Block 1A: the figures vanilla's Block 1 had until 0.9.0 (was anchor 85)"),
    # eu_MK15B RETIRED 2026-10-09: Euromod Main's 9 Oct update moved it onto the
    # 0.8.3 keys (FireControlMode / VolleyMaxRounds / VolleyCooldown), so the
    # guard retired it as designed - retuning the author's own retune is not
    # this pack's business. Restore only if it reverts to the old keys.
    "MK15C":    ("closed", dict(MissileInterceptChance="55", AircraftInterceptChance="75",
                                VolleyMaxRounds="1000", VolleyCooldown="6.0"),
                 "Phalanx Block 1B: one step above vanilla's Block 1 of 0.8.3 (was anchor 90)"),
    # eu_MK15C RETIRED 2026-10-09: Euromod Main's 9 Oct update moved it onto the
    # 0.8.3 keys (FireControlMode / VolleyMaxRounds / VolleyCooldown), so the
    # guard retired it as designed - retuning the author's own retune is not
    # this pack's business. Restore only if it reverts to the old keys.
    # Kortik/Kashtan family: twin 30 mm Gatlings with an on-mount radar/EO
    # director (the missiles are separate launchers).
    # Kashtan RETIRED 2026-10-09: the Kuznetsov mod's 9 Oct update moved it onto the
    # 0.8.3 keys (FireControlMode / VolleyMaxRounds / VolleyCooldown), so the
    # guard retired it as designed - retuning the author's own retune is not
    # this pack's business. Restore only if it reverts to the old keys.
    "CADS-N-1":     ("closed", dict(MissileInterceptChance="45", AircraftInterceptChance="70",
                                    ReactionTime="3.5", VolleyMaxRounds="1000", VolleyCooldown="5.0"),
                     "Red Storm's Kortik gun (was anchor 60)"),
    # Kortik_Gun RETIRED 2026-12-31: the Kirov mod's rewrite of 31 Dec dropped it; its
    # new CV38_KashtanGun is the author's own tune on the 0.8.3 keys and is left alone.
    "rfn_kortik-m": ("closed", dict(MissileInterceptChance="45", AircraftInterceptChance="90",
                                    ReactionTime="3.5", VolleyMaxRounds="1000", VolleyCooldown="5.0"),
                     "Russian Navy 21's Kortik-M (was 95/100)"),
    "rfn_palash":   ("closed", dict(MissileInterceptChance="50", AircraftInterceptChance="90",
                                    VolleyMaxRounds="1000", VolleyCooldown="5.0"),
                     "Russian Navy 21's Palash, the Kortik's successor (was 95/100)"),
    # AK-630M: vanilla's AK-630 with a better director, so vanilla's pattern
    # one step up.
    "rfn_ak630m": ("director", dict(MissileInterceptChance="25", AircraftInterceptChance="70",
                                    ReactionTime="4.0", BurstTime="2.0", RangingBurstRounds="40",
                                    RangingBurstInterval="2.0", VolleyMaxRounds="1000",
                                    VolleyCooldown="5.0", VolleyRange="2000"),
                   "Russian Navy 21's AK-630M (was anchor 80; vanilla's AK-630 was 20 until 0.9.0)"),
    # 35 mm AHEAD gun, director-fed.
    # eu_Millennium_Gun RETIRED 2026-10-09: Euromod Main's 9 Oct update moved
    # it onto the 0.8.3 keys, like its Goalkeeper and both Phalanx blocks.
    # Remote autocannon in CIWS slots: a 20-30 mm single barrel at 200-1700
    # rounds a minute is not a Gatling, and vanilla gives its own 20 mm
    # mounts an anchor of 2 and the ZU-23 10.
    "eu_mlg_27":      ("closed", dict(MissileInterceptChance="15", AircraftInterceptChance="50",
                                      VolleyMaxRounds="90", VolleyCooldown="3.0"),
                       "Euromod's MLG 27 (was anchor 25)"),
    # NEXTER-NARWHAL left this table on 6 Oct 2026: the French pack now ships
    # its Narwhal on the 0.8.3 keys itself (anchor 50, BurstTime 1.0, volleys
    # of 200), which is the author's own retune and not this pack's to redo.
    # 20_mm_modèle_F2 left with it: the same update makes the F2 a plain
    # OpenMount_Light gun (anchors 1 and 35), no longer a CIWS module at all.
    # These two declare no ModuleType, so the game treats them as guns, not
    # CIWS modules: the burst keys would mean nothing, and only the anchors
    # move ("anchor" pattern).
    "eu_DS30M_A1":    ("anchor", dict(MissileInterceptChance="5", AircraftInterceptChance="20"),
                       "Euromod's 30 mm DS30M Mk 2 (was anchor 70)"),
    "eu_Mk38_Mod4":   ("anchor", dict(MissileInterceptChance="5", AircraftInterceptChance="15"),
                       "Euromod's 25 mm Mk 38 Mod 4 (was anchor 70)"),
}
# Key order of vanilla's own CIWS sections, so the retuned ones read
# like the game's. Keys the mod has that are not listed keep their place
# after these.
CIWS_ORDER = ("FireControlMode", "MissileInterceptChance", "ReactionTime",
              "AircraftInterceptChance", "HorizontalDegreesPerSecond",
              "VerticalDegreesPerSecond", "FireRate", "BurstTime", "RangingBurstRounds",
              "RangingBurstInterval", "VolleyMaxRounds", "VolleyCooldown", "VolleyRange",
              "RoundsLoaded", "ReloadTime", "MoveToRestPositionTime")
NEW_MODEL_KEYS = ("FireControlMode", "VolleyMaxRounds", "VolleyCooldown")
DROPPED_KEYS = ("MinimumMissileInterceptTime",)

# Mod hulls the campaigns field that declare no combat system -> the profile
# they get, by #!extend. Surface hulls only: vanilla assigns none of its 46
# submarines one, and neither does this pack. Vanilla names where vanilla
# models the ship or its generation; SEST_ names (common/combat.py) elsewhere.
# The builder refuses an entry whose hull now declares its own system, is
# extended by another mod, is an alias, or is a submarine.
EXTENDS = {
    # RED STORM ARSENAL DID THE SAME, 9 Oct 2026. Exactly as the PLAN Pack did
    # on 3 Oct, Red Storm Arsenal's update gave its hulls their own
    # [CombatSystems] - ZBJ-1/1A/1B, ZKJ-4A/5/5A, Sigma_22350, Lesorub_M,
    # AEGIS_Late and AEGIS_Modern - and the guard retired FOURTEEN entries:
    # the Type 055 pair, 045 late, the 054 trio, 051M, 956E, 1164E, 1143E,
    # Nakhimov refit, Slava 16, Kansas late and the Burke Flight III 2030 -
    # then five more on the same pass: the 052C and 052D, Hobart alt late,
    # Adelaide FFG upgrade and Ticonderoga VLS. Nineteen in all.
    # Extending a profile the author now declares himself would be retuning
    # his own work. Restore an entry only if a hull loses its [CombatSystem1].
    # The PLAN Pack (3775128499) was here from the morning of 3 Oct to the
    # afternoon: its update that day gave every hull its own [CombatSystems]
    # (ZKJ-5A on the 054A, ZBJ-1A on the 052D, ZBJ-1B on the 055 and its new
    # Fujian) from a combatsystems.ini of its own, and the guard below retired
    # our eight entries. Its Fujian also outranks the Fujian mod's, so that
    # carrier is the PLAN Pack's now and declares its own.
    # the other carriers and the LPD, each its own mod
    "plan_cv16_liaoning": "SEST_PLAN_Carrier", "plan_lpd_type_071": "SEST_PLAN_Amphibious",
    # Chinese Navy (3417801942): vanilla-era hulls, vanilla's own profiles
    "plan_ddg_luda_typ_051d": "ZKJ-3", "plan_ddg_luda_typ_051dt": "ZKJ-3",
    "plan_em_sovremenny": "Sapfir_U",
    # Red Storm Arsenal's PLAN
    # Russian Navy 21 (3597650470)
    "rfn_ffg_22350_1-4": "SEST_RU_AAW", "rfn_ffg_22350_5-8": "SEST_RU_AAW",
    "rfn_ddg_21956_late": "SEST_RU_AAW", "rfn_ffg_11356": "SEST_RU_Multirole",
    "rfn_cvt_20380_7-12": "SEST_RU_Compact", "rfn_cvt_20385": "SEST_RU_Compact",
    # Soviet-lineage hulls in other mods
    "ru_cv_kuznetsov": "Lesorub_55", "ru_cv_varyag": "Lesorub_55",
    # Iran
    "ir_ptg_peykaap_3": "Titanit",
    # 6 Oct 2026: the Ford, Fujian/Type 004, Kirov and French packs now ship
    # systems/combatsystems.ini with their own profiles (MU_SSDS_Carrier,
    # MU_PLAN_Carrier, MU_Sigma_1144M, SENIT8_CDG, CMS_Horizon, SETIS_FDI,
    # SETIS_FREMM_DA/ASW, SENIT_FLF_RMV) and name them on their hulls, so
    # eleven entries left this table; the Mogami's builder does the same.
    # blue
    # usn_cg_ticonderoga_vls_2027 DROPPED 2026-10-09, and it needs a look.
    # U.S. Navy 2027's 9 Oct update turned the hull into an alias:
    #   usn_cg_ticonderoga_vls_2027 -> #!alias usn_cg_bunker_hill_vls_2024
    # and THAT is an alias too, with no [CombatSystem1] of its own. An
    # extend cannot target an extend, so SEST_AEGIS_BL9 no longer reaches
    # this ship. Dropped rather than re-pointed: the right target is
    # whatever concrete hull sits at the bottom of that chain, and picking
    # it is a judgement about which ship this pack should patch, not a
    # mechanical substitution. The 2027 Ticonderoga has no SEST combat
    # profile until someone makes that call.
    "usn_cvn_nimitz_2000s": "SEST_SSDS_Carrier", "usn_cvn_nimitz_2000s_adou": "SEST_SSDS_Carrier",
    "ko_ddg-991": "SEST_AEGIS_BL9", "ko_ffg-818": "SEST_CMS_Compact_Enhanced",
}
# Mod copies of vanilla hulls that dropped vanilla's block: they get vanilla's
# own profile, read from vanilla's file.
# EMPTY SINCE 12 Nov 2026. It held the deprecated Seahawk mod's (3403661005)
# Spruance and Perry, whose copies win over vanilla's and declare no combat
# system, and gave them vanilla's NTDS_TAS and Mk92_CAS_Link14. The Euromod
# Anchorchain Expansion (3784474738) updated on 12 Nov 2026 now extends both
# hulls itself (vessels/Original/usn_dd_spruance_Mk15_OVWR.ini and
# usn_ffg_oliver_hazard_perry_Mk15_OVWR.ini: a Mk15 radar per Phalanx mount),
# and in what order two extends of one id apply has not been seen, so the
# guard in build_extends() retired both. Until a single extend carries both,
# the game derives their combat system from the service year, as it did
# before this table. Restore an entry only when no mod extends the hull.
VANILLA_SAME = ()


# Nation flags. ui/Default/Settings_UI_General.ini is a whole file: the
# highest copy wins, and today that is Operation STEADFAST LANTERN's
# (3779799226), itself a union of every flag-carrying mod's copy. A unit
# whose Nation= is not a key in its [NationFlags] shows the built-in
# "flag missing" icon (that file's own header says so). Eleven nations that
# units in the collection use have no entry, and four keys are misspellings
# in mods' variant files of nations that do. SEST ships the winner's file
# with those lines added, and the eleven flags as PNGs from the gallery
# (integration/gallery/source/visuals/flags/png, credited in that gallery's
# VISUAL_CREDITS.txt). Mast flags are left alone.
#   key -> gallery flag file to ship, or ("alias", an existing entry's path)
FLAG_ADDITIONS = {
    "Peru": "peru", "Kazakhstan": "kazakhstan", "Serbia": "serbia",
    "Luxemburg": "luxembourg", "Ireland": "ireland", "Hong_Kong": "hong_kong",
    "Bahrain": "bahrain", "Lebanon": "lebanon", "Greenland": "greenland",
    "Tahiti": "french_polynesia", "Uzbekistan": "uzbekistan",
    "Grecee": ("alias", "Greece"), "KSA": ("alias", "Saudi"),
    "AUS": ("alias", "Australia"), "RU": ("alias", "Russia"),
    # The Meridian Maritime Group, the 2028 campaigns' antagonist: a fictional
    # company flag drawn for SEST (integration/common/flags.py says which
    # units fly it). nations.ini names it below the table.
    flags.MERIDIAN[0]: flags.MERIDIAN[2],
    # Kenya joins Global Command Operations with the African navies
    # (integration/world-sandbox/africa_antarctica.py); no mod has its flag.
    "Kenya": "kenya",
}
# Flags the kept table names by path whose picture no mod in the collection
# ships: path in the table -> gallery flag file written there. Nigeria (GCO,
# africa_antarctica.py) has Nigeria=ui/bottom/flag_nigeria.png in the table
# and no such file anywhere in the order, so its bases showed "flag missing".
FLAG_PICTURES_MISSING = {"ui/bottom/flag_nigeria.png": "nigeria"}
# Display names for nation keys the game's nations.ini does not name.
NATION_NAMES = {"Nigeria": "Nigeria", "Kenya": "Kenya"}
FLAG_DIR = "ui/flag/sest"
# Operation STEADFAST LANTERN left MNO's Required Items in the update after
# 1.2.3 (optional campaign), but its table stays the one SEST builds on: it is
# the fullest copy (172 nation flags), and the next one in the order holds 83.
# SEST keeps that copy as its own source file (taken from the 23 Dec 2026
# capture), so the build needs no subscription to the campaign. It is used
# only while the campaign is out of the load order.
FLAG_TABLE_KEPT = "3779799226"
FLAG_TABLE_KEPT_FILE = Path(__file__).resolve().parent / "sources" / "flag-table-3779799226.ini"
FLAG_SIZE_W = 128


def build_nation_flags():
    rel = Path("ui/Default/Settings_UI_General.ini")
    rank = load_rank()
    copies = sorted((rank.get(p.parts[-4], 10**5), p) for p in MODS.glob("*/ui/Default/Settings_UI_General.ini")
                    if p.parts[-4] in rank)
    kept = FLAG_TABLE_KEPT_FILE
    if FLAG_TABLE_KEPT not in rank:
        if not kept.is_file():
            sys.exit(f"{kept}: the kept flag table is missing - re-check the flag table")
        copies.insert(0, (-1, kept))
    if not copies:
        sys.exit("no Workshop mod ships Settings_UI_General.ini any more - re-check the flag table")
    src = copies[0][1]
    text = read_file(src).replace("\r\n", "\n")
    m = re.search(r"^\[NationFlags\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.M | re.S)
    if not m:
        sys.exit(f"{src}: no [NationFlags] section")
    have = {}
    for line in m.group(1).splitlines():
        k = line.split("//")[0].split(";")[0]
        if "=" in k:
            have[k.split("=", 1)[0].strip().lower()] = k.split("=", 1)[1].strip()
    from PIL import Image
    gallery = ROOT / "integration" / "gallery" / "source" / "visuals" / "flags" / "png"
    lines, added = [], []
    for key, val in FLAG_ADDITIONS.items():
        if key.lower() in have:
            continue                    # the winner has it now: its entry stands
        if isinstance(val, tuple):
            target = have.get(val[1].lower())
            if not target:
                sys.exit(f"flag alias {key}: {val[1]} has no entry in {src.name}")
            lines.append(f"{key}={target}")
        else:
            png = gallery / f"{val}.png"
            if not png.is_file():
                sys.exit(f"flag {key}: {png} missing from the gallery")
            out = OUT / FLAG_DIR / f"{val}.png"
            out.parent.mkdir(parents=True, exist_ok=True)
            with Image.open(png) as im:
                h = round(im.height * FLAG_SIZE_W / im.width)
                im.convert("RGBA").resize((FLAG_SIZE_W, h), Image.LANCZOS).save(out)
            lines.append(f"{key}={FLAG_DIR}/{val}.png")
        added.append(key)
    for rel_png, flag in FLAG_PICTURES_MISSING.items():
        if rel_png.lower() not in {v.lower() for v in have.values()}:
            sys.exit(f"{rel_png}: the flag table no longer names this picture - drop it from FLAG_PICTURES_MISSING")
        if any(MODS.glob(f"*/{rel_png}")):
            continue                    # a mod ships the picture now: theirs stands
        out = OUT / rel_png
        out.parent.mkdir(parents=True, exist_ok=True)
        with Image.open(gallery / f"{flag}.png") as im:
            h = round(im.height * FLAG_SIZE_W / im.width)
            im.convert("RGBA").resize((FLAG_SIZE_W, h), Image.LANCZOS).save(out)
    body = m.group(1).rstrip("\n") + "\n; SEST Collection Fixes: nations used by units in the collection that had no flag,\n" \
        "; and four misspelt nation keys pointed at the flag they mean.\n" + "\n".join(lines) + "\n\n"
    header = (f"; SEST Collection Fixes: {FLAG_TABLE_KEPT if src == FLAG_TABLE_KEPT_FILE else src.parts[-4]}'s copy (the load-order winner) with\n"
              f"; {len(added)} [NationFlags] entries added at the end of that section.\n")
    (OUT / rel).parent.mkdir(parents=True, exist_ok=True)
    (OUT / rel).write_text(header + text[:m.start(1)] + body + text[m.end(1):], encoding="utf-8")
    # The display name of the nation the flag above adds. language_en/ merges
    # key by key, so one key here names one nation and touches nothing else.
    (OUT / "language_en").mkdir(parents=True, exist_ok=True)
    (OUT / "language_en" / "nations.ini").write_text(
        "# SEST Collection Fixes - display names for two nations the 2028 missions fly\n"
        "# flags for that the game's nations.ini does not name: the Russian Federation\n"
        "# (the flag table carries Russia=; the game names only Soviet=USSR) and the\n"
        "# campaigns' antagonist (integration/common/flags.py).\n"
        f"[Nations]\nRussia=Russian Federation\n{flags.MERIDIAN[0]}={flags.MERIDIAN[1]}\n"
        "# Nations of Global Command Operations the game does not name.\n"
        + "".join(f"{key}={name}\n" for key, name in NATION_NAMES.items()),
        encoding="utf-8")
    return added


def load_rank():
    toks = [l.strip() for l in (ROOT / "data" / "load-order.tokens.txt").read_text(
        encoding="utf-8").splitlines() if l.strip() and not l.startswith("#")]
    return {t: i for i, t in enumerate(toks)}


def top_provider(rel):
    """The highest-ranked Workshop mod in the load order that ships rel, for
    read(); vanilla when none does."""
    rank = load_rank()
    mods = [m for m in rank if (MODS / m / rel).is_file()]
    return min(mods, key=rank.get) if mods else "_vanilla/original"


def ini_sections(text):
    """[(name, header line, body)] in file order; a header may carry a comment."""
    out = []
    for m in re.finditer(r"^\[([^\]\n]+)\]([^\n]*)\n(.*?)(?=^\[|\Z)", text, re.M | re.S):
        out.append((m.group(1).strip(), m.group(0).split("\n", 1)[0], m.group(3)))
    return out


def body_key(body):
    """A section body with CRLF, trailing blanks and blank lines normalised,
    so two copies of one definition compare equal."""
    return "\n".join(l.rstrip() for l in body.replace("\r", "").split("\n") if l.strip())


def keyed(body):
    """A section body as the game reads it: its key lines, comments cut. Two
    copies that differ only in a comment define the same thing - and the
    comment lines at a body's end belong to the section that follows it."""
    out = []
    for line in body.replace("\r", "").split("\n"):
        line = re.split(r"//|#|;", line)[0].strip()
        if "=" in line:
            key, value = line.split("=", 1)
            out.append(key.strip() + "=" + value.strip())
    return "\n".join(out)


def own_lines(body):
    """body_key() without the comment lines at its end, which introduce the
    next section of the file the body was cut from."""
    lines = body_key(body).split("\n")
    while lines and lines[-1].lstrip().startswith(("#", "//", ";")):
        lines.pop()
    return "\n".join(lines)


def build_combat_systems():
    """systems/combatsystems.ini: the SEST profiles, cloned from Euromod, and
    the game's own profiles where a stale copy of its file shadows them."""
    needed = sorted(set(EXTENDS.values()) | {"SEST_AEGIS_BL9", "SEST_9LV_MLU", "SEST_9LV_Compact",
                                             "SEST_OYQ_Integrated"})
    combat.check_profiles(needed)
    for name in combat.PROFILES:
        if name not in needed:
            sys.exit(f"{name} is defined in common/combat.py but no hull takes it - "
                     "drop it or assign it")
    defs = system_definitions("combatsystems.ini")
    restored, blocks, skipped = restore_vanilla_sections(defs, STALE_COMBAT_COPIES,
                                                         "combatsystems.ini")
    if skipped:
        sys.exit(f"combatsystems.ini: {', '.join(skipped)} - a mod now redefines one of the "
                 "game's profiles above the stale copies; look before building")
    clash = sorted(set(restored) & set(combat.PROFILES))
    if clash:
        sys.exit(f"combatsystems.ini: {clash} is both a SEST profile and a game profile")
    text = ("# SEST Collection Fixes - combat-system (OODA) profiles for the hulls the\n"
            "# SEST packs assign one to (RAN Fleet, Mogami, and the #!extend files in\n"
            "# vessels_overwrite/). Each is a clone of a Euromod profile under a SEST\n"
            "# name, so nothing here depends on another mod's ids; systems/ merges\n"
            "# section by section, so these add to the game's own without replacing\n"
            "# any. The one edited key is marked on its clone. See common/combat.py.\n\n"
            + combat.render_profiles())
    if blocks:
        text += ("\n# The game's own profiles, restored. Two mods ship the game's whole\n"
                 "# combatsystems.ini with their profiles added (STALE_COMBAT_COPIES in\n"
                 "# build_patch.py), and their copies of these profiles are the game's\n"
                 "# text from before its last change to them, which the copies would\n"
                 "# otherwise put back on every hull that names one.\n\n"
                 + "\n".join(blocks))
    (OUT / "systems").mkdir(parents=True, exist_ok=True)
    (OUT / "systems" / "combatsystems.ini").write_text(text, encoding="utf-8")
    return list(combat.PROFILES), restored


def weapon_definitions():
    """system_definitions() of systems/weapons.ini."""
    return system_definitions("weapons.ini")


def system_definitions(filename):
    """name -> [(rank, mod, header, body)] from every mod's systems/<filename>,
    best rank first; vanilla last under rank 10**6."""
    rank = load_rank()
    defs = {}
    files = [(m.parts[-3], m) for m in MODS.glob("*/systems/" + filename)
             if m.parts[-3] != "_vanilla"]
    files.append(("_vanilla", MODS / "_vanilla" / "original" / "systems" / filename))
    for mod, path in files:
        r = 10**6 if mod == "_vanilla" else rank.get(mod, 10**5)
        for name, header, body in ini_sections(read_file(path).replace("\r", "")):
            defs.setdefault(name, []).append((r, mod, header, body))
    for v in defs.values():
        v.sort(key=lambda t: t[0])
    return defs


def restore_vanilla_sections(defs, stale=STALE_VANILLA_COPIES, filename="weapons.ini"):
    """(a): vanilla's current text for every section the stale copies shadow."""
    vanilla = {name: body for name, (r, mod, h, body) in
               ((n, c[-1]) for n, c in defs.items()) if mod == "_vanilla"}
    restored, blocks, skipped = [], [], []
    for name, cands in sorted(defs.items()):
        if name not in vanilla:
            continue
        copies = [c for c in cands if c[1] in stale]
        if not copies:
            continue
        bodies = {keyed(c[3]) for c in copies}
        if len(bodies) > 1:
            sys.exit(f"[{name}]: the stale {filename} copies no longer agree with one "
                     f"another ({sorted(c[1] for c in copies)}) - one author edited it; "
                     "look before restoring vanilla over it")
        if bodies == {keyed(vanilla[name])}:
            continue                       # the copy says what the game says
        winner = cands[0]
        if winner[1] not in stale:
            skipped.append(f"{name} ({winner[1]} wins)")   # a deliberate redefinition
            continue
        vh = [c for c in cands if c[1] == "_vanilla"][0]
        blocks.append(f"# [{name}]: the game's own definition, restored over the stale "
                      f"copy in {', '.join(sorted(c[1] for c in copies))}.\n"
                      f"{vh[2]}\n{own_lines(vh[3])}\n")
        restored.append(name)
    return restored, blocks, skipped


def ciws_ladder_notice():
    """Lines to print when vanilla's own guns have left the ladder CIWS_RETUNE
    was written on. A notice, not a stop: moving the entries is a decision."""
    defs = system_definitions("weapons.ini")
    moved = []
    for name, was in CIWS_LADDER.items():
        stock = [c for c in defs.get(name, []) if c[1] == "_vanilla"]
        if not stock:
            sys.exit(f"[{name}]: gone from the game's weapons.ini - CIWS_LADDER names it")
        now = {k: (re.search(rf"^{k}\s*=\s*([^\s/#]+)", stock[0][3], re.M) or [None, None])[1]
               for k in was}
        diff = [f"{k} {was[k]} -> {now[k]}" for k in was
                if now[k] is None or float(now[k]) != float(was[k])]
        if diff:
            moved.append(f"[{name}] {', '.join(diff)}")
    if not moved:
        return []
    return ["CIWS_RETUNE is still on vanilla's 0.8.3 ladder; the game's own guns have moved: "
            + "; ".join(moved) + f". The {len(CIWS_RETUNE)} retuned mod CIWS keep the older "
            "figures until that is decided."]


def retune_ciws(defs):
    """(b): the mod CIWS in CIWS_RETUNE, on the 0.8.3 keys."""
    done, blocks = [], []
    for name, (pattern, tune, why) in CIWS_RETUNE.items():
        cands = [c for c in defs.get(name, []) if c[1] != "_vanilla"]
        if not cands:
            sys.exit(f"[{name}]: no mod defines it any more - drop it from CIWS_RETUNE")
        r, mod, header, body = cands[0]
        if any(re.search(rf"^{k}\s*=", body, re.M) for k in NEW_MODEL_KEYS):
            sys.exit(f"[{name}]: {mod} now ships it on the 0.8.3 keys - drop it from "
                     "CIWS_RETUNE rather than retuning the author's retune")
        is_ciws = bool(re.search(r"^ModuleType\s*=\s*CIWS", body, re.M))
        if is_ciws != (pattern != "anchor"):
            sys.exit(f"[{name}]: {mod}'s section is {'' if is_ciws else 'not '}ModuleType=CIWS, "
                     f"which does not fit the {pattern} pattern - re-check")
        keyed, comments, order = {}, [], []
        for line in body.replace("\r", "").split("\n"):
            s = line.strip()
            if not s:
                continue
            if "=" not in s or s.startswith("#") or s.startswith("//"):
                comments.append(s)
                continue
            key, value = s.split("=", 1)
            key = key.strip()
            if key in DROPPED_KEYS:
                continue
            keyed[key] = value.split("//")[0].strip()
            order.append(key)
        keyed.update(tune)
        if pattern == "closed":
            keyed["FireControlMode"] = "ClosedLoop"
            keyed.setdefault("ReactionTime", CLOSED["ReactionTime"])
            keyed.setdefault("BurstTime", CLOSED["BurstTime"])
        elif "FireControlMode" in keyed:
            del keyed["FireControlMode"]
        if pattern != "anchor":
            for k in ("ReactionTime", "BurstTime", "VolleyMaxRounds", "VolleyCooldown"):
                if k not in keyed:
                    sys.exit(f"[{name}]: retune sets no {k}")
        seq = [k for k in CIWS_ORDER if k in keyed] + [k for k in order if k not in CIWS_ORDER]
        seq += [k for k in keyed if k not in seq]
        changed = ", ".join(f"{k} {v}" for k, v in tune.items())
        dropped = "; MinimumMissileInterceptTime dropped" if any(
            k in order for k in DROPPED_KEYS) or pattern != "anchor" else ""
        lines = [f"# [{name}]: {why}. SEST Collection Fixes retune onto the burst model",
                 f"# of 0.8.3: {pattern} pattern; {changed}{dropped}.",
                 f"# Base: {mod}'s section; everything not named is its own."]
        lines += [c for c in comments if c.startswith("#")]
        lines.append(f"[{name}]")
        lines += [f"{k}={keyed[k]}" for k in seq]
        blocks.append("\n".join(lines) + "\n")
        done.append(name)
    return done, blocks


def build_ciws():
    """systems/weapons.ini: vanilla's own sections restored, mod CIWS retuned."""
    defs = weapon_definitions()
    overlap = set(CIWS_RETUNE) & {n for n, c in defs.items() if any(m == "_vanilla" for _, m, _, _ in c)}
    if overlap:
        sys.exit(f"CIWS_RETUNE names vanilla sections {sorted(overlap)} - those are "
                 "restored, not retuned")
    restored, rblocks, skipped = restore_vanilla_sections(defs)
    tuned, tblocks = retune_ciws(defs)
    added, ablocks = add_launcher_sections(defs)
    text = ("# SEST Collection Fixes - systems/weapons.ini. systems/ files merge section\n"
            "# by section across the load order, and the SEST pack sits on top, so each\n"
            "# section here is the one the game reads. Three kinds:\n"
            "#   restored  the game's own current text for a section that four aircraft\n"
            "#             mods' stale copies of the whole file otherwise shadow\n"
            "#             (STALE_VANILLA_COPIES in build_patch.py);\n"
            "#   retuned   a mod's CIWS moved onto the burst model of 0.8.3\n"
            "#             (CIWS_RETUNE in build_patch.py), its own values kept\n"
            "#             wherever the model did not change them. Its figures are\n"
            "#             those of 3 Oct 2026, set against the game's guns of that\n"
            "#             day; 0.9.0 rebalanced the game's guns and these have not\n"
            "#             been moved after them;\n"
            "#   added     a mod's own launcher section copied under a SEST name\n"
            "#             (ADDED_LAUNCHERS), for units LAND_UNIT_REPAIRS repoints.\n\n"
            + "\n".join(rblocks) + "\n" + "\n".join(tblocks) + "\n" + "\n".join(ablocks))
    (OUT / "systems").mkdir(parents=True, exist_ok=True)
    (OUT / "systems" / "weapons.ini").write_text(text, encoding="utf-8")
    return restored, tuned, skipped, added


def hull_index():
    """unit id -> [(rank, mod, path)] for every mod and vanilla vessel file,
    best rank first (SEST packs excluded: they fork these)."""
    rank = load_rank()
    idx = {}
    for p in list(MODS.glob("*/vessels/*.ini")) + list(
            (MODS / "_vanilla" / "original" / "vessels").glob("*.ini")):
        if p.name.endswith("_variants.ini"):
            continue
        mod = "_vanilla" if "_vanilla" in p.parts else p.parts[-3]
        r = 10**6 if mod == "_vanilla" else rank.get(mod, 10**5)
        idx.setdefault(p.stem, []).append((r, mod, p))
    for v in idx.values():
        v.sort(key=lambda t: t[0])
    return idx


@functools.lru_cache(maxsize=None)
def extended_by_mods():
    """lower-cased `<kind>/<file>.ini` targets of every #!extend file a mod
    ships (read once: build_extends and build_russian_registrations both ask)."""
    out = {}
    for p in MODS.glob("*/**/*.ini"):
        if "_vanilla" in p.parts:
            continue
        with open(p, encoding="utf-8", errors="replace") as fh:
            first = fh.readline()
        m = re.match(r"﻿?#!extend\s+(\S+)", first)
        if m:
            out.setdefault(m.group(1).lower(), []).append(p.parts[-3])
    return out


# vessels_overwrite/ files that #!extend a hull no mod ships any more. A
# same-named file here wins over the author's (the pack loads first), so the
# patch stops naming the dead id; the replacement extends a hull that exists
# and sets no keys, so it changes nothing.
#   file -> (the author's target, the id it now points at, why[, mod])
# Euromod Main Pack's own entries (the renamed Spruances, the folded
# Ticonderoga and dated Virginia fits, the Dolfijn) were dropped on 30 Nov
# 2026: its 30 Nov update removed those 89 stale patches itself.
STALE_OVERWRITES = {}
# U.S. Navy 2027 Capabilities, 20 Nov 2026: the author retired its
# usn_cvn_nimitz_2027s_adou (an alias of Euromod's usn_cvn_nimitz_2025, kept
# only in its vessels/Backup folder, which the game does not read) but still
# ships its combat-system patch. SEST's missions and allied roster moved to
# usn_cvn_nimitz_2025 the same day.
STALE_OVERWRITES["usn_cvn_nimitz_2027s_adou_CombatSystems_OVWR.ini"] = (
    "vessels/usn_cvn_nimitz_2027s_adou.ini", "vessels/usn_cvn_nimitz_2025.ini",
    "U.S. Navy 2027 Capabilities retired that hull on 20 Nov 2026; this file now extends "
    "usn_cvn_nimitz_2025, the hull it aliased, with no keys, so it changes nothing",
    "3606774881")
# Sea Lance & SUBROC, 2 Jan 2027: one of its five files names a Flight II of the
# 1991 Gulf War that neither Euromod nor any other mod ships.
STALE_OVERWRITES["usn_los_angeles_flt2_ods_subroc_OVWR.ini"] = (
    "vessels/usn_ssn_los_angeles_flt2_ods.ini", "vessels/usn_ssn_los_angeles_flt2_90.ini",
    "This file now extends usn_ssn_los_angeles_flt2_90, the Flight II that exists and that the "
    "mod arms in another file, with no keys, so it changes nothing",
    "3851194199")
EUROMOD_MAIN = "3629144864"
MOD_NAMES = {"3629144864": "Euromod Main Pack", "3606774881": "U.S. Navy 2027 Capabilities",
             "3851194199": "USN Submarine Standoff ASW"}


# The large airbases the SEST missions fly from, retuned to the game's own
# launch-rate values (integration/common/airbase.py says what and why). A
# full-file copy under land_units/, which the pack's position at the top of
# the order makes the one the game reads; the build stops if the named mod
# no longer wins the file, so the retune is never applied to a copy the game
# does not load.
#   unit id -> the mod whose file is retuned
# The modern Chinese and Russian bases are MNO's own (integration/own-units).
AIRBASE_RETUNE = {
    "plaaf_airlift_airbase": "3782020901",  # PLAAF airlift base (Y-20, KJ-3000)
    "china_large_airbase": "3413868677",    # Modern PLAN Systems' large base
    "usa_airbase": "3413868677",            # the US base the NF missions use
}


def build_ford_wing_variants():
    # Native CustomAirGroup in a variant outranks the base [AirGroup]. Patch
    # both modern Ford families so a hull-number selection cannot drop JSFs.
    from common.carrier_wings import modern_ford_group
    built = []
    for mod, uid in (("3461044389", "usn_cvn_ford"),
                     ("3413868677", "usn_cvn_gerald_r_ford")):
        rel = f"vessels/{uid}_variants.ini"
        text = modern_ford_group(read(mod, rel), uid, variants=True)
        write(rel, text, "SEST 2028 Ford air wing: 16 F-35Cs, US squadrons, 70 total.\n"
              "Hull-number, livery and nation metadata remain the donor's.\n"
              "This authored wing is not a claim about an actual deployed CVW.")
        built.append(uid + "_variants")
    return built


def build_j20_close_range():
    """An explicit SEST playability choice, independent of radar stealth."""
    rel = "aircraft/plaaf_j-20a.ini"
    text = read("3591563716", rel)
    for key, before, after in (("VisualIdentificationRange", "5", "6"),
                               ("IRSignature", "SemiSmall", "Meager")):
        text = edit(text, rf"^{key}={before}(?=\s|$)[^\n]*", f"{key}={after}", 1, "J-20 close-range profile")
    # RCS is a nonzero numeric value. The encyclopedia rounds it to 0 m².
    if not re.search(r"^RCS=0\.0014\s*$", text, re.M):
        sys.exit("J-20: donor radar signature changed; review before retaining this balance override")
    write(rel, text,
          "SEST playtest choice, 20 October 2026; base: J-20A, Workshop 3591563716.\n"
          "Visual identification 5 -> 6 nm, matching ordinary SEST fighter VID caps.\n"
          "IRSignature SemiSmall (10) -> Meager (50), an authored close-range IR\n"
          "balance adjustment, not a measured real-world signature. This changes\n"
          "no radar RCS (0.0014), radar seeker, flight model or weapon parameters.\n"
          "Cloud, aspect, sensor field of view and seeker requirements still apply.")
    return ["plaaf_j-20a"]


def build_airbases():
    rank = load_rank()
    (OUT / "land_units").mkdir(parents=True, exist_ok=True)
    done = []
    for unit_id, mod in AIRBASE_RETUNE.items():
        owners = sorted((rank.get(p.parts[-3], 10**5), p.parts[-3], p)
                        for p in MODS.glob(f"*/land_units/{unit_id}.ini")
                        if not p.parts[-3].startswith("_"))
        if not owners:
            sys.exit(f"AIRBASE_RETUNE: no mod ships land_units/{unit_id}.ini any more")
        if owners[0][1] != mod:
            sys.exit(f"AIRBASE_RETUNE: {unit_id} is won by {owners[0][1]}, not {mod} - "
                     "re-check which copy the game loads before retuning it")
        src = read_file(owners[0][2])
        text, changes = airbase.retune(src)
        if not changes:
            sys.exit(f"AIRBASE_RETUNE: {unit_id} already carries every value - drop it")
        (OUT / "land_units" / f"{unit_id}.ini").write_text(
            airbase.header(unit_id, mod, changes) + text, encoding="utf-8")
        done.append(f"{unit_id} ({len(changes)})")
    return done

# Land units whose author mistyped a system name, repaired in a full-file copy
# under land_units/ (the AIRBASE_RETUNE shape): the named mod must win the
# file, each old line must occur exactly `count` times and the new line must
# not already be there, so the copy goes the day the author fixes it. Player's
# calls of 14 Oct 2026.
#   unit id -> (mod, [(old line, new line, count, why)])
BUK_LAUNCHER = "SA-26_BukM3"
LAND_UNIT_REPAIRS = {
    # Buk-M3 (THE REDFOR MOD, 3732654992; the BUK-M3 mod it was merged from left
    # the Required Items on 26 Dec 2026): its TELAR and its 9A316M launcher name the shared
    # [SA-26], which KC-135 Stratotanker and MORE SU-24M VARIANTS define above
    # it with ReloadTime=0 (stale copies of the game's weapons.ini), so the
    # battery reloaded at once. Under its own name it keeps the author's 120 s
    # (ADDED_LAUNCHERS); REDFOR's 3K60 Bal keeps the shared section as it was.
    "wp_buk-m3": ("3732654992", [
        ("SystemName=SA-26", f"SystemName={BUK_LAUNCHER}", 1,
         "the TELAR's launcher under the Buk-M3's own name (author's 120 s reload)")]),
    "wp_bukslave": ("3732654992", [
        ("SystemName=SA-26", f"SystemName={BUK_LAUNCHER}", 2,
         "both 9A316M launchers under the Buk-M3's own name (author's 120 s reload)")]),
    # Road Mobile ICBMs (3571718093): both trucks name ICBM_Launcher while the
    # mod's systems/weapons.ini defines [ICBM_Launchers] (ICBM silos,
    # 3556629790, the same), so the launcher resolved to nothing.
    "wp_ss-27_tel": ("3571718093", [
        ("SystemName=ICBM_Launcher", "SystemName=ICBM_Launchers", 1,
         "the launcher section the mod defines ([ICBM_Launchers], not the singular)")]),
    "pla_df-41_tel": ("3571718093", [
        ("SystemName=ICBM_Launcher", "SystemName=ICBM_Launchers", 1,
         "the launcher section the mod defines ([ICBM_Launchers], not the singular)")]),
}

# Launcher sections this pack adds to systems/weapons.ini under SEST names,
# each a verbatim copy of one mod's own section, so a unit LAND_UNIT_REPAIRS
# repoints keeps its author's values where a shared section name would hand
# it somebody else's copy. The build stops if the source section is gone.
#   new section -> (mod, its section, why)
ADDED_LAUNCHERS = {
    BUK_LAUNCHER: ("3732654992", "SA-26",
                   "the Buk-M3's own [SA-26], ReloadTime=120, which the shared name "
                   "loses to the 0 s copies in two aircraft mods above it"),
}


def add_launcher_sections(defs):
    """(c): ADDED_LAUNCHERS, copied verbatim under their SEST names."""
    added, blocks = [], []
    for name, (mod, source, why) in ADDED_LAUNCHERS.items():
        cands = [c for c in defs.get(source, []) if c[1] == mod]
        if not cands:
            sys.exit(f"ADDED_LAUNCHERS [{name}]: {mod} no longer defines [{source}] - "
                     "re-check before shipping a copy of it")
        if name in defs:
            sys.exit(f"ADDED_LAUNCHERS [{name}]: {sorted(c[1] for c in defs[name])} "
                     "already define that name - pick another")
        body = cands[0][3]
        if not re.search(r"^ReloadTime\s*=", body, re.M):
            sys.exit(f"ADDED_LAUNCHERS [{name}]: {mod}'s [{source}] has no ReloadTime - "
                     "the copy would not do what it is for")
        blocks.append(f"# [{name}]: {why} (LAND_UNIT_REPAIRS in build_patch.py points the "
                      f"units at it).\n[{name}]\n{body_key(body)}\n")
        added.append(name)
    return added, blocks


def repair_header(unit_id, mod, changes):
    lines = "\n".join(f"#   {c}" for c in changes)
    return (f"# SEST Collection Fixes - {unit_id}.ini: the {mod} file with a mistyped system\n"
            "# name corrected (LAND_UNIT_REPAIRS in build_patch.py says why). Changed lines:\n"
            f"{lines}\n# Everything else is the author's text, byte for byte.\n")


def build_land_repairs():
    rank = load_rank()
    (OUT / "land_units").mkdir(parents=True, exist_ok=True)
    done = []
    for unit_id, (mod, repairs) in LAND_UNIT_REPAIRS.items():
        owners = sorted((rank.get(p.parts[-3], 10**5), p.parts[-3], p)
                        for p in MODS.glob(f"*/land_units/{unit_id}.ini")
                        if not p.parts[-3].startswith("_"))
        if not owners:
            sys.exit(f"LAND_UNIT_REPAIRS: no mod ships land_units/{unit_id}.ini any more")
        if owners[0][1] != mod:
            sys.exit(f"LAND_UNIT_REPAIRS: {unit_id} is won by {owners[0][1]}, not {mod} - "
                     "re-check which copy the game loads before repairing it")
        text = read_file(owners[0][2]).replace("\r\n", "\n")
        changes = []
        for old, new, count, why in repairs:
            pattern = re.compile(rf"^{re.escape(old)}[ \t]*$", re.M)
            found = len(pattern.findall(text))
            if found != count:
                if found == 0 and re.search(rf"^{re.escape(new)}", text, re.M):
                    sys.exit(f"LAND_UNIT_REPAIRS: {unit_id} already carries '{new}' - "
                             "the author fixed it; drop the repair")
                sys.exit(f"LAND_UNIT_REPAIRS: {unit_id}: '{old}' found {found} time(s), "
                         f"expected {count} - the file changed; re-check the repair")
            text = pattern.sub(lambda m: new, text)
            changes.append(f"{old} -> {new} ({count}x): {why}")
        (OUT / "land_units" / f"{unit_id}.ini").write_text(
            repair_header(unit_id, mod, changes) + text, encoding="utf-8")
        done.append(f"{unit_id} ({mod})")
    return done


def build_stale_overwrites():
    """vessels_overwrite/<Euromod's file name>, retargeted - see STALE_OVERWRITES.
    Stops the build when Euromod fixes or drops a file, or the dead hull comes
    back, so an entry is deleted the day it is no longer needed."""
    out_dir = OUT / "vessels_overwrite"
    out_dir.mkdir(parents=True, exist_ok=True)
    for stale in out_dir.glob("*_OVWR.ini"):
        stale.unlink()
    idx = hull_index()
    done = []
    for name, entry in sorted(STALE_OVERWRITES.items()):
        old, new, why = entry[:3]
        mod = entry[3] if len(entry) > 3 else EUROMOD_MAIN
        owner = MOD_NAMES.get(mod, mod)
        src = MODS / mod / "vessels_overwrite" / name
        if not src.is_file():
            sys.exit(f"{name}: {owner} no longer ships it - drop it from STALE_OVERWRITES")
        text = read_file(src)
        if not text.lstrip("\ufeff").startswith(f"#!extend {old}"):
            sys.exit(f"{name}: {owner} changed its target - re-check, then drop or update the entry")
        old_id, new_id = (Path(t).stem for t in (old, new))
        if [c for c in idx.get(old_id, []) if c[1] != "_vanilla"]:
            sys.exit(f"{name}: a mod ships {old_id} again - drop it from STALE_OVERWRITES")
        if not idx.get(new_id):
            sys.exit(f"{name}: {new_id} is not shipped by any mod - pick another target")
        (out_dir / name).write_text(
            f"#!extend {new}\n\n"
            f"# SEST Collection Fixes: replaces {owner}{chr(39) if owner.endswith('s') else chr(39) + 's'} {name}, which extends\n"
            f"# {old} - a hull no enabled mod ships, so the game built a unit with no\n"
            f"# names from the patch. {why}.\n"
            f"# No keys are set here.\n", encoding="utf-8")
        done.append(old_id)
    return done


# ------------------------------------------- AIM-424: SEST's round, every id
# The collection ships three AIM-424 ids besides SEST's own sest_aim-424
# (docs/conflicts-and-load-order.md, "Four AIM-424s"): usn_aim-424, which
# U.S. Navy 2027 (3606774881) wins over US Naval Aviation (3737267013); the
# YF-23 mod's yf23_aim424_internal (3796349767); and the FQ-44 Fury's
# fury_aim424 (3804868806), a copy of the YF-23's round on a copy of its
# mesh. Each flew and looked unlike SEST's. On the player's decision of
# 14 Oct 2026 every one of them flies SEST's flight model on SEST's model
# block. One Anchor Chain #!extend per id, in ammunition_overwrite/ (the
# folder the Euromod Anchorchain Expansion patches its rounds from, read by
# the preloader SETUP installs), lays over the round:
#   - SEST's [Guidance], every key: motor, loft, datalink and terminal
#     handover, seeker, agility, envelope, flight time, ECCM;
#   - SEST's model block: every key of [Models], [Colliders] and [col_main],
#     and the encyclopedia camera keys of [General]. It is US Naval
#     Aviation's usn_agm-88g block, the one proven to load (common/aim424.py),
#     and the build checks that it still is;
#   - the round's effect positions, moved to the point where US Naval
#     Aviation's AGM-88G puts all three of its effects (0,0,-0.04, the
#     nozzle of that mesh). Left alone, the YF-23's plume would sit where its
#     author's own mesh ends (0,0,-0.0306). The effects themselves stay the
#     author's. The meshes are not in the export, so this is read from the
#     files, not seen.
# Every value is read from common/aim424.py at build time, so the stubs
# cannot drift from SEST's own round. Each round keeps its warhead, kill
# probability, mass, cost, signature, effects, sounds and name.
#
# A KNOWN LICENCE EXCEPTION (23 Oct 2026). The YF-23's and the Fury's
# LICENSE.txt (RSG, maintainer AlpineStatic) let a compatibility patch add
# content alongside the mod but not override its material, and the
# yf23_aim424_internal and fury_aim424 extends do override it. The owner
# recorded them as a known exception rather than ask RSG or drop them
# (docs/workshop-refresh-20261023-review.md, section 4). They stay; if RSG
# asks, delete those two ids from the AIM-424 build and the rounds fly as
# their author shipped them.
#
# AN EXTEND CANNOT REMOVE A KEY. A key the round sets in a laid section that
# SEST's block does not set survives under SEST's keys, and a stray key in a
# model block is how SEST's own round once fell back to a RIM-7 (the
# ResourcesMeshScale note in common/aim424.py). So every such key is listed
# below with what is done about it, and the build stops on one that is not.
# It also stops when a round gains or loses a key the stub sets (`adds`
# records the ones the stub supplies that the round does not), when the
# round's winning copy moves to another mod, when an id leaves the export or
# a new AIM-424 file joins it, and when another mod's overwrite of the id
# changes.
AIM424_LAID = ("Guidance", "Models", "Colliders", "col_main")
AIM424_CAMERA = ("DefaultCameraDistance", "MinCameraDistanceForeAft",
                 "MinCameraDistanceBroadside", "CameraPivotHeight")
AIM424_MODEL_DONOR = ("3737267013", "ammunition/usn_agm-88g.ini")
# SEST's [Models] keys no other AIM-424 sets: the asset-bundle stand-in.
_AIM424_ASSET_BUNDLE = ("AssetBundleMeshes", "AssetBundleMaterials", "AssetBundleMesh",
                        "AssetBundleDamagedMesh", "AssetBundleMaterial",
                        "AssetBundleMeshHullCollider")
# SEST's [Guidance] keys the YF-23's round (and the Fury's copy) does not set.
_AIM424_YF23_ADDS = ("Retargetable", "TerminalLoft", "IgnoreHeightDifferenceForTargetDist",
                     "VelocityBleed", "MaxAttackVelocity", "CircularErrorRadius",
                     "CircularErrorRadiusLarge", "MinAltMalusFactor",
                     "SecondaryPassiveRadarGuidanceType", "PassiveRadarGuidanceFrequencies",
                     "CounterMeasuresRejection", "NoiseRejection",
                     "SelfDestructAfterTargetGone")
#   id -> mod:      the provider whose copy wins today; the stub lands on it
#         adds:     {section: keys the stub sets that the round does not}
#         kept:     {key: (value, why)} [Guidance] keys only the round sets,
#                   left as the author's
#         neutral:  {key: (round's value, value laid, why)} model keys only
#                   the round sets, laid at the value that means no change
#         replaces: (mod, file, {section: keys}) another mod's overwrite of
#                   this id, which the stub replaces by taking its file name
AIM424_ROUNDS = {
    # Carried by the Super Hornets (MH_CAP_424, MH_LRAAM, MH_PenetratorLRAAM),
    # the F-35C (AirToAirInterceptLongRange, AirToAirLRAAM, AirToAirLRAAMclean)
    # and the ROK F-35A (AirToAirInterceptLongRange).
    "usn_aim-424": dict(
        mod="3606774881",
        adds={"Guidance": ("SelfDestructDelay",), "Models": _AIM424_ASSET_BUNDLE},
        kept={
            "RangeGate": ("2", "seeker gating against decoys. SEST's round leaves it to "
                          "the game, whose default is not documented, so no value here "
                          "would mean 'not set'"),
            "SizeGate": ("1.1", "as RangeGate"),
        },
        # U.S. Navy 2027 patches its own round with a multi-stage block (the
        # Euromod Anchorchain Expansion's keys): Stage1Mesh=aim-424, a 31 s
        # smokeless motor plume and motor audio. Stage1Mesh names a part of
        # the aim-424 model, which SEST's block does not load, and in what
        # order two extends of one id apply has not been seen. This stub
        # takes that file's name, so it replaces it (the same-name rule
        # STALE_OVERWRITES relies on) and one extend lands. The file's camera
        # and Resources keys repeat the round's own values; the build checks.
        replaces=("3606774881", "usn_aim-424_OVWR.ini", {
            "General": AIM424_CAMERA,
            "Models": ("ResourcesFolder", "ResourcesRoot", "ResourcesMesh", "ResourcesMaterial",
                       "NumberOfStages", "Stage1Mesh", "Stage1MeshPosition",
                       "Stage1MeshRotation", "Stage1FlightEffect",
                       "Stage1FlightEffectPosition", "Stage1BurnTime", "Stage1AudioClip",
                       "InFlightSound"),
        }),
    ),
    # Carried by the YF-23 only: AirToAirIntercept, stations 15-16 (internal).
    "yf23_aim424_internal": dict(
        mod="3796349767",
        adds={"Guidance": _AIM424_YF23_ADDS, "Models": _AIM424_ASSET_BUNDLE},
    ),
    # Carried by the FQ-44 Fury interceptor (usn_fury_interceptor):
    # AirToAirIntercept, stations 5, 6, 15 and 16.
    "fury_aim424": dict(
        mod="3804868806",
        adds={"Guidance": _AIM424_YF23_ADDS, "Models": _AIM424_ASSET_BUNDLE},
        neutral={
            "ResourcesMeshRotation": (
                "0,0,45", "0,0,0",
                "the author's turn of his own mesh. 0,0,0 is no turn, the value the "
                "Euromod Anchorchain Expansion's Nulka overwrites set by #!extend"),
        },
    ),
}


def aim424_sections(text):
    """{section: {key: value}} for the live lines of an .ini text, comments cut."""
    out, cur = {}, None
    for line in text.splitlines():
        m = re.match(r"^\s*\[([^\]\n]+)\]", line)
        if m:
            cur = out.setdefault(m.group(1).strip(), {})
            continue
        body = line.split("//", 1)[0].strip()
        if cur is not None and "=" in body and body[0] not in "#;":
            key, value = body.split("=", 1)
            cur[key.strip()] = value.strip()
    return out


def aim424_sest():
    """SEST's round as common/aim424.py writes it, and its nozzle point.
    Stops if its model block is no longer US Naval Aviation's AGM-88G block."""
    sest = aim424_sections(aim424.AIM424_INI)
    nozzle = {v for k, v in sest["Particles"].items() if k.endswith("EffectPosition")}
    if len(nozzle) != 1:
        sys.exit("AIM-424: SEST's round puts its effects at "
                 f"{', '.join(sorted(nozzle)) or 'no position'}, not one nozzle point - "
                 "decide where another round's effects go on this mesh")
    mod, rel = AIM424_MODEL_DONOR
    donor = aim424_sections(read(mod, rel))
    for sec in ("Models", "Colliders", "col_main"):
        if donor.get(sec) != sest.get(sec):
            sys.exit(f"AIM-424: SEST's [{sec}] no longer reads as US Naval Aviation's "
                     f"usn_agm-88g ({mod}/{rel}), the block proven to load - see that "
                     "SEST's round still renders before laying it over other rounds")
    theirs = {v for k, v in donor.get("Particles", {}).items() if k.endswith("EffectPosition")}
    if theirs != nozzle:
        sys.exit(f"AIM-424: US Naval Aviation's usn_agm-88g puts its effects at "
                 f"{', '.join(sorted(theirs))}, SEST's round at {', '.join(sorted(nozzle))} - "
                 "re-check where the AGM-88G mesh's nozzle is")
    return sest, nozzle.pop()


def aim424_ids():
    """{id: [mods shipping ammunition/<id>.ini]} for every AIM-424 file in the export."""
    out = {}
    for p in MODS.glob("*/ammunition/*.ini"):
        if not p.parts[-3].startswith("_") and re.search(r"aim.?424", p.stem, re.I):
            out.setdefault(p.stem, []).append(p.parts[-3])
    return out


def mod_title(mod):
    m = re.search(r"^Name=(.+)$", read(mod, "_info.ini"), re.M)
    return m.group(1).strip() if m else mod


def aim424_laid(uid, spec, sest, nozzle, own):
    """{section: {key: value}} the stub sets on this round. Stops on any key
    the round sets, or no longer sets, that AIM424_ROUNDS does not record."""
    laid = {"General": {k: sest["General"][k] for k in AIM424_CAMERA}}
    laid.update({sec: dict(sest[sec]) for sec in AIM424_LAID})
    kept, neutral = spec.get("kept", {}), spec.get("neutral", {})
    for sec in AIM424_LAID:
        table, name = (kept, "kept") if sec == "Guidance" else (neutral, "neutral")
        for key, value in own.get(sec, {}).items():
            if key in laid[sec]:
                continue
            if key not in table:
                sys.exit(f"{uid}: its [{sec}] now also sets {key}={value}, which SEST's round "
                         "does not, and an #!extend cannot remove a key - decide it and record "
                         f"it under '{name}' in AIM424_ROUNDS")
            if value != table[key][0]:
                sys.exit(f"{uid}: {key} is now {value}, recorded as {table[key][0]} - "
                         "re-check the reason in AIM424_ROUNDS")
            if table is neutral:
                laid[sec][key] = table[key][1]
    gone = [k for k in kept if k not in own.get("Guidance", {})] + [
        k for k in neutral if not any(k in own.get(sec, {}) for sec in AIM424_LAID)]
    if gone:
        sys.exit(f"{uid}: no longer sets {', '.join(gone)} - drop it from AIM424_ROUNDS")
    changes = []
    for sec in ("General",) + AIM424_LAID:
        lacks = {k for k in laid[sec] if k not in own.get(sec, {})}
        want = set(spec["adds"].get(sec, ()))
        changes += [f"[{sec}] {k} now set by the round (the stub supplied it)"
                    for k in sorted(want - lacks)]
        changes += [f"[{sec}] {k} no longer set by the round (the stub supplies it now)"
                    for k in sorted(lacks - want)]
    if changes:
        sys.exit(f"{uid}: the round's keys changed upstream - check each against SEST's, "
                 "then update 'adds' in AIM424_ROUNDS:\n  " + "\n  ".join(changes))
    laid["Particles"] = {k: sest["Particles"].get(k, nozzle)
                         for k in own.get("Particles", {}) if k.endswith("EffectPosition")}
    return laid


def clean_ammunition_overwrite():
    """Empty ammunition_overwrite/ once, before build_aim424 and
    build_missile_models write into it. The folder is theirs and
    build_dark_eagle's alone, and each leaves the others' files in place."""
    out_dir = OUT / "ammunition_overwrite"
    if out_dir.is_dir():
        for stale in out_dir.glob("*.ini"):
            stale.unlink()


def build_aim424():
    """ammunition_overwrite/<file> for each id in AIM424_ROUNDS.
    Returns 'id (n of m keys changed)' per round. main() empties the folder
    first (clean_ammunition_overwrite)."""
    sest, nozzle = aim424_sest()
    out_dir = OUT / "ammunition_overwrite"
    out_dir.mkdir(parents=True, exist_ok=True)
    found = aim424_ids()
    new = sorted(i for i in found if i not in AIM424_ROUNDS)
    gone = sorted(i for i in AIM424_ROUNDS if i not in found)
    if new or gone:
        sys.exit("AIM-424: the export's AIM-424 rounds changed - "
                 + "; ".join([f"new: {i} ({', '.join(sorted(found[i]))})" for i in new]
                             + [f"gone: {i}" for i in gone])
                 + ". Decide each in AIM424_ROUNDS (docs/conflicts-and-load-order.md, "
                 "'Four AIM-424s')")
    rank, extended, done = load_rank(), extended_by_mods(), []
    for uid, spec in AIM424_ROUNDS.items():
        rel = f"ammunition/{uid}.ini"
        mod = spec["mod"]
        shippers = sorted(found[uid], key=lambda m: rank.get(m, 10**5))
        if shippers[0] != mod:
            sys.exit(f"{uid}: {shippers[0]}'s copy wins now, not {mod}'s - re-check the "
                     "round the stub lands on and update AIM424_ROUNDS")
        text = read(mod, rel)
        if text.lstrip().startswith("#!"):
            sys.exit(f"{uid}: {mod}'s file is an alias/extend itself - extend its base instead")
        own = aim424_sections(text)
        title = mod_title(mod)
        name, notes = f"{uid}_SEST.ini", []
        who = sorted(extended.get(rel.lower(), []))
        if spec.get("replaces"):
            r_mod, r_file, r_keys = spec["replaces"]
            if who != [r_mod]:
                sys.exit(f"{uid}: extended by {', '.join(who) or 'no mod'}, not {r_mod} alone - "
                         "re-check which overwrite this stub replaces")
            r_text = read(r_mod, f"ammunition_overwrite/{r_file}")
            if not r_text.startswith(f"#!extend {rel}"):     # read() drops a BOM
                sys.exit(f"{uid}: {r_mod}'s ammunition_overwrite/{r_file} no longer extends {rel}")
            r_own = aim424_sections(r_text)
            have = {f"[{sec}] {k}" for sec, keys in r_own.items() for k in keys}
            want = {f"[{sec}] {k}" for sec, keys in r_keys.items() for k in keys}
            if have != want:
                what = ([f"now also sets {', '.join(sorted(have - want))}"] if have - want else []) \
                    + ([f"no longer sets {', '.join(sorted(want - have))}"] if want - have else [])
                sys.exit(f"{uid}: {r_mod}'s ammunition_overwrite/{r_file} changed - "
                         f"{'; '.join(what)}. Replacing it drops all of it: decide again, then "
                         "update 'replaces' in AIM424_ROUNDS")
            for sec, keys in r_own.items():
                for k in keys:
                    if (not k.startswith(("Stage", "NumberOfStages", "InFlightSound"))
                            and r_own[sec][k] != own.get(sec, {}).get(k)):
                        sys.exit(f"{uid}: {r_mod}'s overwrite now sets {k}={r_own[sec][k]}, "
                                 f"the round {own.get(sec, {}).get(k, '(not set)')} - "
                                 "replacing it would drop more than its stage block")
            name = r_file
            stages = r_own.get("Models", {})
            notes.append(f"Replaces the file of this name that {mod_title(r_mod)} ({r_mod}) "
                         f"ships: its stage block (NumberOfStages={stages.get('NumberOfStages')}, "
                         f"Stage1Mesh={stages.get('Stage1Mesh')}, a "
                         f"{stages.get('Stage1BurnTime')} s motor plume and motor audio) names "
                         "a part of the aim-424 model, which this model block does not load.")
        elif who:
            sys.exit(f"{uid}: already extended by {', '.join(who)} - decide which keys win "
                     "first and record it under 'replaces' in AIM424_ROUNDS")
        laid = aim424_laid(uid, spec, sest, nozzle, own)
        notes += [f"Kept from the author: {k}={v}, {why}."
                  for k, (v, why) in spec.get("kept", {}).items()]
        notes += [f"{k}={new} in place of the author's {v}: {why}."
                  for k, (v, new, why) in spec.get("neutral", {}).items()]
        lines = [f"#!extend {rel}", ""]
        for note in [f"SEST Collection Fixes: {uid} ({title}, {mod}) flies SEST's "
                     "sest_aim-424 flight model on SEST's model block, as every AIM-424 in "
                     "the collection does (the player's decision of 14 Oct 2026). Every value "
                     "below is read from integration/common/aim424.py when the pack is built. "
                     "The round keeps its own warhead, kill probability, mass, cost, "
                     "signature, effects, sounds and name; its effect positions move to the "
                     "nozzle of the AGM-88G mesh SEST's round renders with. Read by the "
                     "Anchor Chain preloader."] + notes:
            lines += textwrap.wrap(note, 76, initial_indent="# ", subsequent_indent="# ",
                                   break_on_hyphens=False)
        for sec in ("General", "Guidance", "Models", "Particles", "Colliders", "col_main"):
            if laid[sec]:
                lines += ["", f"[{sec}]"] + [f"{k}={v}" for k, v in laid[sec].items()]
        (out_dir / name).write_text("\n".join(lines) + "\n", encoding="utf-8")
        total = sum(len(v) for v in laid.values())
        differ = sum(own.get(sec, {}).get(k) != v
                     for sec, keys in laid.items() for k, v in keys.items())
        done.append(f"{uid} ({differ} of {total} keys changed)")
    return done


# ------------------------------------------ Dark Eagle: a land-attack round
# US Army Long Range Fires (3854695894) flies its LRHW with no seeker
# (GuidanceType=0) on radio command from the battery. The game holds such a
# round to the launcher's radar horizon (WeaponSystemLauncher.CalculateHorizon:
# GuidanceType None with RadioCommand), some 20 to 30 nm on the ground, and to
# its fire control radar's view of a ship. The round's least range is 50 nm, so
# "Target too far" is the answer for every target. Only CecMod (3835062590)
# lifts that, and CecMod is not in MNO. Euromod's own Navy round of the same
# glide body, usn_ircps, has no link and strikes land only: the same three keys
# make Dark Eagle fire. Without a seeker or a link it cannot follow a ship.
DARK_EAGLE = ("3854695894", "usa_lrhw", {
    "General": {"CanNotAttackTypes": ("Submarine", "Vessel,Submarine")},
    "Guidance": {"MidCourseCorrection": ("1", "0"), "LocalTerminalOnly": ("True", "False")}})


def build_dark_eagle():
    """ammunition_overwrite/usa_lrhw_SEST.ini. Stops the build when the author
    changes one of the keys it sets."""
    mod, uid, changes = DARK_EAGLE
    rel = f"ammunition/{uid}.ini"
    own = ini_values(read(mod, rel))
    lines = [f"#!extend {rel}", "",
             "# SEST Collection Fixes: Dark Eagle strikes land targets.",
             "# Its round has no seeker and is steered by radio command, which the game",
             "# holds to the launcher's radar horizon: below the round's 50 nm least range,",
             "# so every launch was refused as 'Target too far'. These are the values of",
             "# Euromod's Navy round of the same glide body (usn_ircps)."]
    for sec, keys in changes.items():
        lines += ["", f"[{sec}]"]
        for key, (theirs, ours) in keys.items():
            if own.get(key) != [theirs]:
                sys.exit(f"{uid}: the author now has {key}={own.get(key)}, not {theirs} - "
                         "re-check whether Dark Eagle still needs the stub")
            lines.append(f"{key}={ours}")
    out_dir = OUT / "ammunition_overwrite"
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / f"{uid}_SEST.ini").write_text("\n".join(lines) + "\n", encoding="utf-8")
    return uid


# -------------------------- Enemy missiles drawn with another weapon's model
# Fifteen enemy rounds that a mod cloned from another weapon and left on that
# weapon's model: Red Storm Arsenal's Nasir flies as the game's AGM-84
# Harpoon, the PLAN Submarines YJ-18, the Akula's Kalibr and the Tu-95's four
# Kh-55s as the Tomahawk, the Type 004's HQ-10 as an SA-N-5 Grail, the PLAN's
# PL-10 as an R-60, and so on (docs/conflicts-and-load-order.md, 'Enemy
# missile models, 15 Nov 2026', lists each with where it is fired). Each is
# drawn instead with a model of its own family that another mod, or the
# game, already ships and that a round of that type already uses, by one
# #!extend per id in ammunition_overwrite/<id>_SEST.ini: line 1 is
# '#!extend ammunition/<id>.ini', then comment lines, one [Models] block and,
# where the new mesh's nozzle sits elsewhere, a [Particles] block of effect
# positions only.
#
# 0.9.2's own #!extend applies it; no preloader is needed. The game registers
# every modifier file of every layer, reads the extends before the base and
# keeps the first value of a key, so only the keys set here change. An empty
# launch or canister name is skipped, so blanking one draws no stage part.
# Nothing at runtime measures the mesh, so flight, seeker, warhead,
# signature, effects and name stay the author's.
#
# The model files are not in the export: what can be read is checked here
# and the rest is the PC check in the doc section. The build stops when the
# round's winning copy moves away from `mod`; when that copy is an alias,
# extend or prepend itself, or any file names the round in a #! header line;
# when a mod ships a file of the stub's name; when the round's model or
# effect-position keys are no longer `was` (the author changed them); when
# its [Models] sets a mesh transform, stage or submodel key, which the new
# mesh would inherit; when it sets ResourcesMaterialFolder and the entry does
# not; when it has no position key the entry moves; when a laid value no
# longer matches the donor's file; when the material the game reads is not
# the donor's own; and when any round the game reads sets a ResourcesMesh*
# Position, Rotation or Scale key on a root an entry draws from. The loader
# writes those keys onto the one cached template every round of a root
# shares, so they would leak from one round to the others. For the same
# reason no entry may set a Scale key: the Nasir is drawn at the YJ-8's own
# size, about 40% longer than a real C-704.
#
#   id -> mod:       the provider whose copy wins today; the stub lands on it
#         was:       that copy's [Models] Resources* and [Particles] *Position
#                    keys as they read today
#         donor:     (mod, file) whose model block is laid; 'vanilla' is the
#                    game's own file
#         real:      the missile, as the stub's comment names it
#         models:    the [Models] keys laid (MODEL_KEYS only); a blank launch
#                    or canister name draws no stage part
#         particles: the [Particles] position keys laid, each one the round sets
#         positions: (mod, file, key) the positions are read from, where they
#                    are not the donor's keys of the same name
#         launch:    (mod, file) whose ResourcesMeshForLaunch is laid, where it is
#                    not the donor's; with no ResourcesMeshSwitchTime in the
#                    entry, the round's own switch time must equal that file's
#         why:       why the round's model was wrong and why this one
MODEL_KEYS = ("ResourcesFolder", "ResourcesRoot", "ResourcesMesh", "ResourcesMaterialFolder",
              "ResourcesMaterial", "ResourcesMeshForLaunch", "ResourcesMeshCanister",
              "ResourcesMeshSwitchTime")
MODEL_POSITION = re.compile(r"^(\w+EffectPosition|UnderwaterTrailPosition)$")
# What the loader writes onto a root's shared template.
MODEL_TRANSFORM = re.compile(
    r"^ResourcesMesh(ForLaunch|Canister|ForDebris)?(Position|Rotation|Scale)$", re.I)
# A key in the round's [Models] the new mesh would inherit: a transform set
# for the old mesh, or a stage or submodel that names the old mesh's parts.
MODEL_INHERITED = re.compile(
    r"^(ResourcesMesh(ForLaunch|Canister|ForDebris)?(Position|Rotation|Scale)"
    r"|NumberOfStages|Stage\d+\w*|SubModel\d+\w*)$", re.I)
_TOMAHAWK_WAS = dict(
    ResourcesFolder="weapons/usn_rgm-109/", ResourcesRoot="usn_rgm-109",
    ResourcesMesh="usn_rgm-109", ResourcesMaterial="usn_rgm-109_mat",
    ResourcesMeshForLaunch="usn_rgm-109_dummy", ResourcesMeshCanister="usn_rgm-109_dummy",
    ResourcesMeshSwitchTime="3", BoosterEffectPosition="0,0,0",
    InFlightEffectPosition="0,0,-0.022", UnderwaterTrailPosition="0,0,-0.022")
_KH55 = dict(
    mod="3395022688", was=_TOMAHAWK_WAS, donor=("3509329205", "ammunition/KH-55.ini"),
    real="Kh-55 (AS-15 Kent)",
    models=dict(ResourcesFolder="assets/models/weapon/KH-55/", ResourcesRoot="KH-55.obj",
                ResourcesMesh="body", ResourcesMaterialFolder="assets/models/weapon/KH-55/",
                ResourcesMaterial="KH-55_mat.ini", ResourcesMeshForLaunch="body_2",
                ResourcesMeshCanister="body_2", ResourcesMeshSwitchTime="2"),
    particles={},
    why="The Tu-95 mod drew its four Kh-55 variants as the stock Tomahawk. The TU-160 mod's "
        "Kh-55 model is the missile's own, with its folded-wing carriage part for the first "
        "2 s. The Tu-95MS of Southern Watch 08's Russian air group carries them.")

# Rounds another mod #!aliases, checked by hand. The game reads an #!alias
# base as shipped: an #!extend on the base path (the model stub) does not
# reach the alias, so the alias keeps the base author's model and keys.
#   (round, alias file under mods-source) -> why that is acceptable
ALIAS_READERS_DECIDED = {
    ("usn_rum-139c", "3814016483/ammunition/jmsdf_ffm_type07_asroc_proxy.ini"):
        "JMSDF Fleet's Type 07 ASROC proxy (a Required Item from MNO 1.2) keeps "
        "Euromod's RUM-139C as shipped, RUR-5 model included; no SEST mission fires it",
}

MISSILE_MODELS = {
    # Fired at the player: the combat history counts ir_nasir.
    "ir_nasir": dict(
        mod="3413868677",
        was=dict(ResourcesFolder="weapons/usn_agm-84/", ResourcesRoot="usn_agm-84",
                 ResourcesMesh="usn_agm-84", ResourcesMaterial="plan_yj83_mat.ini",
                 ResourcesMeshForLaunch="usn_rgm_84_dummy",
                 ResourcesMeshCanister="usn_rgm_84_dummy", ResourcesMeshSwitchTime="0.2",
                 BoosterEffectPosition="0,0,0", InFlightEffectPosition="0,0,-0.022",
                 UnderwaterTrailPosition="0,0,-0.022"),
        donor=("3413868677", "ammunition/plan_yj83k.ini"),
        real="Nasir (C-704 family, Iran)",
        models=dict(ResourcesFolder="weapons/plan_yj-8/", ResourcesRoot="plan_yj-8",
                    ResourcesMesh="plan_yj-8", ResourcesMaterialFolder="weapons/plan_yj-8/",
                    ResourcesMaterial="plan_yj_83_mat.ini",
                    ResourcesMeshForLaunch="wplan_yj-8_dummy", ResourcesMeshCanister=""),
        particles=dict(BoosterEffectPosition="0,0,-0.029", InFlightEffectPosition="0,0,-0.029",
                       UnderwaterTrailPosition="0,0,-0.029"),
        # The YJ-8's sustainer nozzle; the C-704 has no separate booster.
        positions=("vanilla", "ammunition/plan_yj-8.ini", "SustainerEffectPosition"),
        # The game's own YJ-8 shows its launch dummy, then switches to the body
        # (plan_yj-8.ini:139-140); RSA's plan_yj83k sets no launch part.
        launch=("vanilla", "ammunition/plan_yj-8.ini"),
        why="Red Storm Arsenal cloned the Nasir from the RGM-84 and drew it as the game's "
            "AGM-84 Harpoon. It is a rocket-powered C-704-family missile, and the only enemy "
            "missile of Sulu Line 01, The Island Road (Sulu Line 01, 02, 04, 05 and Southern "
            "Watch field it). The game's YJ-8 (C-801) body is its family's, in Red Storm "
            "Arsenal's own YJ-83 paint for that body. As on the game's own YJ-8, its launch "
            "dummy shows for the round's 0.2 s before the body; no canister or booster is "
            "drawn, and the plume sits at the YJ-8's sustainer nozzle. It is larger than a "
            "real C-704: no scale may be set on a shared template."),
    # pla_yj-18 left this table on 19 Nov 2026: PLAN Submarines renamed its
    # round pla_yj-18_mw and gave it a YJ-18 model and launch capsule of its own.
    # Placed enemy units with a known loadout.
    # wp_ss-n-27a left this table on 19 Nov 2026: Russian Submarines renamed
    # its round wp_ss-n-27a_mw and gave it a 3M-54K Kalibr model of its own.
    "pla_hq-10": dict(
        mod="3486502935",
        was=dict(ResourcesFolder="weapons/wp_sa-n-5/", ResourcesRoot="wp_sa-n-5",
                 ResourcesMesh="wp_sa-n-5", ResourcesMaterial="wp_sa-n-5_mat",
                 ResourcesMeshForLaunch="wp_sa-n-5_dummy", ResourcesMeshSwitchTime="0.5",
                 BoosterEffectPosition="0,0,-0.012", InFlightEffectPosition="0,0,-0.012"),
        donor=("3775128499", "ammunition/plan_hq-10.ini"),
        real="HQ-10 (FL-3000N)",
        models=dict(ResourcesFolder="assets/ammunition/", ResourcesRoot="HQ-10.obj",
                    ResourcesMesh="hq-10", ResourcesMaterialFolder="assets/ammunition/",
                    ResourcesMaterial="hq-10_mat.ini", ResourcesMeshForLaunch="launch",
                    ResourcesMeshSwitchTime="0.1"),
        particles={},
        why="The carrier mod drew the HQ-10, a 120 mm RAM-class point-defence SAM, as the "
            "stock SA-N-5 Grail, a shoulder-launched Strela-2M. Modern PLAN Systems' HQ-10 "
            "model is the missile's own. The Type 004 of Southern Watch D6 carries it."),
    # wp_9m317ma left this table on 26 Dec 2026 with the BUK-M3 mod: THE REDFOR
    # MOD's Buk-M3 fires Euromod's wp_sa-27.
    # Carried only by enemy air groups.
    "wp_as-15": _KH55,
    "wp_as-15_antiship": _KH55,
    "wp_as-15_antiship_nuclear": _KH55,
    "wp_as-15_nuclear": _KH55,
    "plan_pl-10": dict(
        mod="3417801942",
        was=dict(ResourcesFolder="weapons/wp_aa-8/", ResourcesRoot="wp_aa-8",
                 ResourcesMesh="wp_aa-8", ResourcesMaterial="wp_aa-8_mat",
                 BoosterEffectPosition="0,0,-0.005", InFlightEffectPosition="0,0,-0.005"),
        donor=("3486502935", "ammunition/plaaf_pl-10.ini"),
        real="PL-10",
        models=dict(ResourcesFolder="assets/ammunition/models/", ResourcesRoot="pl-10.obj",
                    ResourcesMesh="PL-10", ResourcesMaterialFolder="assets/ammunition/materials/",
                    ResourcesMaterial="pl-10_mat.ini"),
        particles=dict(BoosterEffectPosition="0,0,-0.015", InFlightEffectPosition="0,0,-0.015"),
        why="The Chinese Navy mod drew the PL-10, a modern short-range IR missile, as the "
            "stock AA-8 Aphid (R-60), a much smaller 1970s missile. The carrier mod's PL-10 "
            "model is the missile's own. The J-15A of Southern Watch 08 and D6 carries it."),
    "plan_pl-15": dict(
        mod="3417801942",
        was=dict(ResourcesFolder="weapons/wp_aa-7c/", ResourcesRoot="wp_aa-7c",
                 ResourcesMesh="wp_aa-7c", ResourcesMaterial="wp_aa-7c_mat",
                 BoosterEffectPosition="0,0,-0.038", InFlightEffectPosition="0,0,-0.038"),
        donor=("3486502935", "ammunition/plaaf_pl-15.ini"),
        real="PL-15",
        models=dict(ResourcesFolder="assets/ammunition/models/", ResourcesRoot="pl-15.obj",
                    ResourcesMesh="pl-15", ResourcesMaterialFolder="assets/ammunition/materials/",
                    ResourcesMaterial="pl-15_mat.ini"),
        particles=dict(BoosterEffectPosition="0,0,-0.022", InFlightEffectPosition="0,0,-0.022"),
        why="The Chinese Navy mod drew the PL-15, a long-range active-radar missile, as the "
            "stock AA-7 Apex (R-24). The carrier mod's PL-15 model is the missile's own. The "
            "J-15A of Southern Watch 08 and D6 carries it."),
    "plaaf_yj-83": dict(
        mod="3526982088",
        was=dict(ResourcesFolder="assets/models/ammunition/KH-31/", ResourcesRoot="kd88.obj",
                 ResourcesMesh="kd",
                 ResourcesMaterialFolder="assets/models/ammunition/KH-31/textures/",
                 ResourcesMaterial="YJ83_mat.ini", BoosterEffectPosition="0,0,-0.028",
                 InFlightEffectPosition="0,0,-0.022"),
        donor=("3775128499", "ammunition/plan_yj-83.ini"),
        real="YJ-83K (air-launched)",
        models=dict(ResourcesFolder="assets/models/ammunition/", ResourcesRoot="yj_83.obj",
                    ResourcesMesh="yj_83", ResourcesMaterialFolder="assets/models/ammunition/",
                    ResourcesMaterial="yj_83_mat.ini"),
        # BoosterEffect is None in this round, so its booster position stays.
        particles=dict(InFlightEffectPosition="0,0,-0.0345"),
        why="The JH-7A mod drew its YJ-83K on its own KD-88 body (KH-31/kd88.obj, part 'kd'). "
            "Modern PLAN Systems' YJ-83 model is the missile's own. The JH-7A of Southern "
            "Watch 08 and D6 carries it."),
    # Same-family stand-ins, and roots no 0.9.2 file uses.
    "pla_yj-83": dict(
        mod="3486502935",
        was=dict(ResourcesFolder="weapons/plan_yj-8/", ResourcesRoot="plan_yj-8",
                 ResourcesMesh="plan_yj-8", ResourcesMaterial="plan_yj-8_mat",
                 ResourcesMeshForLaunch="wplan_yj-8_dummy", ResourcesMeshSwitchTime="0.2",
                 BoosterEffectPosition="0,0,-0.0345", InFlightEffectPosition="0,0,-0.0345"),
        donor=("3775128499", "ammunition/plan_yj-83.ini"),
        real="YJ-83K (air-launched; J-15/J-15D only)",
        models=dict(ResourcesFolder="assets/models/ammunition/", ResourcesRoot="yj_83.obj",
                    ResourcesMesh="yj_83", ResourcesMaterialFolder="assets/models/ammunition/",
                    ResourcesMaterial="yj_83_mat.ini", ResourcesMeshForLaunch="",
                    ResourcesMeshCanister=""),
        particles={},
        why="The carrier mod's copy (PLAN Submarines renamed its own on 19 Nov 2026) draws the "
            "YJ-83K as the stock YJ-8 (C-801), its family's older missile with no intake. "
            "Only the J-15 and J-15D carry it, so Modern PLAN Systems' YJ-83 model is laid "
            "without its ship-launch part."),
    "usn_rum-139c": dict(
        mod="3629144864",
        was=dict(ResourcesFolder="weapons/usn_rur-5/", ResourcesRoot="usn_rur-5",
                 ResourcesMesh="usn_rur-5", ResourcesMaterial="usn_rur-5_mat",
                 ResourcesMeshForLaunch="usn_rur-5_dummy", ResourcesMeshCanister="usn_rur-5_dummy",
                 ResourcesMeshSwitchTime="0.2", BoosterEffectPosition="0,0,0",
                 InFlightEffectPosition="0,0,0", UnderwaterTrailPosition="0,0,-0.022"),
        donor=("vanilla", "ammunition/usn_rum-139a.ini"),
        real="RUM-139C VL-ASROC",
        models=dict(ResourcesFolder="weapons/usn_rum-139a/", ResourcesRoot="usn_rum-139a",
                    ResourcesMesh="usn_rum-139a", ResourcesMaterialFolder="weapons/usn_rum-139a/",
                    ResourcesMaterial="usn_rum-139a_mat",
                    ResourcesMeshForLaunch="usn_rum-139a_dummy", ResourcesMeshCanister=""),
        particles={},
        why="Euromod drew the RUM-139C VL-ASROC as the stock RUR-5 ASROC. The game's own "
            "RUM-139A model is the missile's. The JMSDF Maya of Red Line O2 (enemy) and 03 "
            "(neutral) fires it. US ships' RUM-139A stay the RUR-5, as Euromod draws them."),
    "plaaf_aspide-1a": dict(
        mod="3812111085",
        was=dict(ResourcesFolder="weapons/usn_aim-7/", ResourcesRoot="usn_aim-7",
                 ResourcesMesh="usn_aim-7", ResourcesMaterial="usn_aim-7_mat",
                 ResourcesMeshForLaunch="usn_aim-7", ResourcesMeshSwitchTime="0.2",
                 BoosterEffectPosition="0,0,-0.022", InFlightEffectPosition="0,0,-0.022"),
        donor=("vanilla", "ammunition/it_aspide_1.ini"),
        real="Aspide Mk.1A / PL-11",
        models=dict(ResourcesFolder="weapons/it_aspide/", ResourcesRoot="it_aspide",
                    ResourcesMesh="it_aspide_1", ResourcesMaterialFolder="weapons/it_aspide/",
                    ResourcesMaterial="it_aspide_mat", ResourcesMeshForLaunch=""),
        particles=dict(BoosterEffectPosition="0,0,-0.0275"),
        why="The PLAAF pack drew the Aspide Mk.1A (the PL-11 is a licence copy) on an AIM-7 "
            "root, weapons/usn_aim-7, that no 0.9.2 file uses (the game's AIM-7 root is "
            "usa_aim-7). The game's own Aspide model is the missile's. The J-8B of Southern "
            "Watch 08 and D6 carries it."),
    "plan_hy-1ja": dict(
        mod="3417801942",
        was=dict(ResourcesFolder="weapons/wp_ss-n-2/", ResourcesRoot="wp_ss-n-2",
                 ResourcesMesh="wp_ss-n-2", ResourcesMaterial="wp_ss-n-2_mat",
                 ResourcesMeshForLaunch="wp_ss-n-2_dummy", ResourcesMeshSwitchTime="0.5",
                 BoosterEffectPosition="0,0,0", InFlightEffectPosition="0,0,-0.042"),
        donor=("vanilla", "ammunition/plan_hy-1j.ini"),
        real="HY-1JA (Chinese P-15 copy)",
        models=dict(ResourcesFolder="weapons/plan_silkworm_collection/",
                    ResourcesRoot="plan_silkworm_collection", ResourcesMesh="plan_hy-1a",
                    ResourcesMaterialFolder="weapons/plan_silkworm_collection/",
                    ResourcesMaterial="plan_hy-1a_mat", ResourcesMeshForLaunch="plan_hy-1a_dummy"),
        particles=dict(BoosterEffectPosition="0,0.000098,-0.011548",
                       InFlightEffectPosition="0,0,-0.043"),
        why="The Chinese Navy mod drew the HY-1JA, the ship-launched Chinese P-15 copy, on a "
            "Styx root, weapons/wp_ss-n-2, that no 0.9.2 file uses. The game's own HY-1 model "
            "is the missile's. The Luda 051DT of Southern Watch 06 and 11 fires it."),
}
# Held back from the 15 Nov 2026 release until the owner's PC folder check.
# Both would draw the PLAAF Aircraft Pack's (3812111085) kd-88.obj, but the
# J-10C (3481228992) and JH-7A (3526982088) mods both ship
# assets/models/ammunition/KD-88/ and outrank it, and the game's file index
# ignores case, so a kd-88.obj of theirs would replace that mesh. The export
# has no binaries; only a listing of those two folders on the PC clears it.
# When it is clean, pla_kd-88 goes into MISSILE_MODELS as
#   mod="3486502935", donor=("3812111085", "ammunition/plaaf_kd-88a.ini"), real="KD-88",
#   was=dict(ResourcesFolder="weapons/fr_am-39/", ResourcesRoot="fr_am-39",
#            ResourcesMesh="fr_am-39", ResourcesMaterial="fr_am-39_mat",
#            ResourcesMeshSwitchTime="0.0", BoosterEffectPosition="0,0,-0.0345",
#            InFlightEffectPosition="0,0,-0.0345"),
#   models=dict(ResourcesFolder="assets/models/ammunition/kd-88/", ResourcesRoot="kd-88.obj",
#               ResourcesMesh="kd-88", ResourcesMaterialFolder="assets/models/ammunition/kd-88/",
#               ResourcesMaterial="kd-88a_mat.ini", ResourcesMeshForLaunch="launch",
#               ResourcesMeshSwitchTime="1.5"), particles={}
# and plaaf_kd-88, SEST's own whole file (the plaaf_kd-88 block of main()),
# takes the same [Models] keys and InFlightEffectPosition=0,0,-0.0345 in that
# block rather than by a stub.
MISSILE_MODELS_DEFERRED = {
    "pla_kd-88": "the Type 003/004 carrier mod's KD-88, drawn as the stock AM39 Exocet",
    "plaaf_kd-88": "SEST's own KD-88 (3486502935's file with one delta), drawn as the stock "
                   "AM39 Exocet",
}


def game_ini(text, data=None):
    """{section: {key: value}} as IniHandler.ReadFileToIni reads one file into
    `data`; pass one dict to several calls, extends first, to read them as the
    game merges them. A comment line is skipped and a line cut at its first
    ';', '//' or '#'; a '[ ...]', '[=...]', '[-...]' or '[*...]' header, and a
    header repeated within one file, drop the keys that follow; a section seen
    in an earlier file merges; a key already present keeps its first value,
    matched without regard to case (tools/tests/test_collection_fixes.py
    replays the same reader)."""
    data = {} if data is None else data
    seen, current = [], None
    for raw in text.splitlines():
        line = raw.strip()
        if re.match(r"^(//|#|;)", line):
            continue
        line = re.split(r";|//|#", line, maxsplit=1)[0].strip()
        m = re.match(r"^\[(.+)\]", line)
        if m:
            name = m.group(1)
            if re.match(r"^[ =\-*]", name) or name in seen:
                current = None
            elif name in data:
                current = data[name]
            else:
                current = data[name] = {}
                seen.append(name)
            continue
        parts = line.split("=")
        if current is None or len(parts) < 2:
            continue
        key = parts[0].strip()
        if key.lower() not in {k.lower() for k in current}:
            current[key] = "=".join(x.strip() for x in parts[1:])
    return data


def header_directives(text):
    """[(keyword, [targets])] for the #! lines of a file's header - every line
    before its first '[' line, as IniHandler.ScanForModifierFiles reads it -
    lower-cased, the targets split at commas."""
    out = []
    for line in text.splitlines():
        s = line.strip().lstrip("﻿")
        if s.startswith("["):
            break
        m = re.match(r"#!(\w+)\s*(.*)$", s)
        if m:
            out.append((m.group(1).lower(), [t.strip().replace("\\", "/").lower()
                                             for t in m.group(2).split(",") if t.strip()]))
    return out


@functools.lru_cache(maxsize=None)
def layer_index():
    """{lower-cased path: [(token, file)], the copy the game reads first} for
    every .ini of the layers the game reads, in load_rank() order: SEST's packs
    (as SEST_Integration; the consolidated dist aside), every mod in the load
    order, then the game's own files. Paths match without regard to case, as
    the game's layer index does (OrdinalIgnoreCase)."""
    rank = load_rank()
    # SEST Stat Fixes and SEST Aerial Refuelling build after every pack and
    # only set published figures (mass, range, speed, warhead...) or refuelling
    # data, never a model or effect key this pack guards, and they refuse a key
    # another SEST stub sets. Reading their previous build here would make this
    # pack's guards depend on whether that output is on disk (build_all
    # --from-scratch deletes it first, a plain run does not). SEST Nuclear
    # Weapons is the same for the blast and explosion of nuclear rounds.
    late = {"SEST_Stat_Fixes", "SEST_Aerial_Refuelling", "SEST_Nuclear_Weapons"}
    layers = [(rank.get("SEST_Integration", -1), "SEST_Integration", p)
              for p in sorted((ROOT / "integration").glob("*/SEST_*"))
              if p.is_dir() and p.parent.name != "dist" and p.name not in late]
    layers += [(r, t, MODS / t) for t, r in rank.items()
               if t != "SEST_Integration" and (MODS / t).is_dir()]
    layers.append((len(rank), "_vanilla/original", MODS / "_vanilla" / "original"))
    out = {}
    for _r, tok, root in sorted(layers, key=lambda layer: layer[0]):
        for p in sorted(root.rglob("*")):
            if p.suffix.lower() == ".ini" and p.is_file():
                out.setdefault(p.relative_to(root).as_posix().lower(), []).append((tok, p))
    return out


@functools.lru_cache(maxsize=None)
def header_targets():
    """{lower-cased target: [(keyword, token, file)]} for every #! directive in
    the header of every copy of every file in the layers. Losing copies are
    read too: which layers' modifier files the game registers is not narrowed
    here."""
    out = {}
    for copies in layer_index().values():
        for tok, p in copies:
            for kw, targets in header_directives(read_file(p)):
                for target in targets:
                    out.setdefault(target, []).append((kw, tok, p))
    return out


def is_modifier(text):
    return any(kw in ("extend", "prepend") for kw, _t in header_directives(text))


@functools.lru_cache(maxsize=None)
def ammunition_records():
    """{lower-cased 'ammunition/<id>.ini': [(file, its [Models] keys, is the
    base)]} for every round the layers define: each file that #!extends or
    #!prepends it, then its base - the first copy that is not a modifier
    itself - and, through an #!alias, the base that one reads."""
    index, targets = layer_index(), header_targets()

    def models(p):
        return game_ini(read_file(p)).get("Models", {})

    def base(rel, depth=0):
        for _tok, p in index.get(rel, []):
            text = read_file(p)
            if is_modifier(text):
                continue
            out = [(p, models(p), True)]
            for kw, aliased in header_directives(text):
                if kw == "alias" and depth < 4:
                    out += [r for t in aliased for r in base(t, depth + 1)]
            return out
        return []

    rels = {r for r in index if r.startswith("ammunition/")}
    rels |= {t for t in targets if t.startswith("ammunition/")}
    return {rel: [(p, models(p), False) for kw, _tok, p in targets.get(rel, [])
                  if kw in ("extend", "prepend")] + base(rel)
            for rel in sorted(rels)}


def model_root(models):
    """ResourcesFolder + ResourcesRoot, lower-cased: the path the loader caches
    a root's template under."""
    low = {k.lower(): v for k, v in models.items()}
    folder = low.get("resourcesfolder", "").replace("\\", "/").strip().rstrip("/")
    return f"{folder}/{low.get('resourcesroot', '').strip()}".lower()


def check_shared_templates(roots):
    """Stop the build if any round the layers define - whole files, aliases,
    and every extend or prepend over one, SEST's own included - sets a
    ResourcesMesh* Position, Rotation or Scale key while drawn from a root in
    `roots` ({root: [MISSILE_MODELS ids]})."""
    for rel, files in ammunition_records().items():
        merged, base = {}, {}
        for _p, keys, is_base in files:
            for k, v in keys.items():
                merged.setdefault(k.lower(), v)
                if is_base:
                    base.setdefault(k.lower(), v)
        drawn = {model_root(merged), model_root(base)} & set(roots)
        sets = [(p, k, v) for p, keys, _b in files for k, v in keys.items()
                if MODEL_TRANSFORM.match(k)]
        if drawn and sets:
            root = sorted(drawn)[0]
            sys.exit(f"{rel}: drawn from {root}, which {', '.join(roots[root])} now draw(s), "
                     "and " + "; ".join(f"{p.relative_to(ROOT).as_posix()} sets {k}={v}"
                                        for p, k, v in sets)
                     + ". The loader writes that onto the template every round of the root "
                     "shares, so it would move, turn or scale those rounds too - drop the "
                     "entry or pick another root (MISSILE_MODELS)")


@functools.lru_cache(maxsize=None)
def vanilla_model_blocks():
    """[(file name, (folder, root, material) lower-cased)] for the game's own rounds."""
    out = []
    for f in sorted((MODS / "_vanilla" / "original" / "ammunition").glob("*.ini")):
        m = {k.lower(): v for k, v in game_ini(read_file(f)).get("Models", {}).items()}
        out.append((f.name, tuple(m.get(k, "").lower() for k in
                                  ("resourcesfolder", "resourcesroot", "resourcesmaterial"))))
    return out


def missile_stub(uid, spec):
    """The text of ammunition_overwrite/<uid>_SEST.ini, or sys.exit with what
    stopped it (the guards are listed above MODEL_KEYS)."""
    rel, name = f"ammunition/{uid}.ini".lower(), f"{uid}_SEST.ini"
    models, particles = spec["models"], spec["particles"]
    scaled = [k for k in list(models) + list(particles) if "scale" in k.lower()]
    if scaled:
        sys.exit(f"{uid}: the entry sets {', '.join(scaled)} - the loader writes it onto the "
                 "template every round of the root shares, so no entry may scale its mesh")
    stray = [k for k in models if k not in MODEL_KEYS]
    stray += [k for k in particles if not MODEL_POSITION.match(k)]
    if stray:
        sys.exit(f"{uid}: {', '.join(stray)} is not a model or effect-position key - the "
                 "stubs set those only (MODEL_KEYS)")
    copies = layer_index().get(rel, [])
    if not copies:
        sys.exit(f"{uid}: no layer ships {rel} - drop it from MISSILE_MODELS")
    tok, path = copies[0]
    mod = spec["mod"]
    if tok.lower() != mod.lower():
        sys.exit(f"{uid}: {tok}'s copy wins now, not {mod}'s - re-check the round the stub "
                 "lands on and update MISSILE_MODELS")
    text = read(tok, path.relative_to(MODS / tok).as_posix())
    if text.lstrip().startswith("#!") or header_directives(text):
        sys.exit(f"{uid}: {mod}'s file is an alias/extend itself - extend its base instead")
    aimed = [(kw, p) for kw, t, p in header_targets().get(rel, [])
             if not (t == "SEST_Integration" and p.parent.name == "ammunition_overwrite"
                     and p.name.lower() == name.lower())
             and not (kw == "alias" and (uid, p.relative_to(MODS).as_posix().lower())
                      in ALIAS_READERS_DECIDED)
             # MNO's [CT] UNREP pool files set one key of their own, never a model's.
             and not (kw == "extend" and p.parent.name == "ammunition_overwrite"
                      and p.name.endswith(f"{unrep_rounds.SUFFIX}.ini")
                      and t in ("SEST_Integration", "SEST_Replenishment"))]
    if aimed:
        sys.exit(f"{uid}: " + "; ".join(f"{p.relative_to(ROOT).as_posix()} #!{kw}s it"
                                        for kw, p in aimed)
                 + " - decide which keys win before laying a model over it")
    clash = [t for t, _p in layer_index().get(f"ammunition_overwrite/{name}".lower(), [])
             if t != "SEST_Integration"]
    if clash:
        sys.exit(f"{uid}: {', '.join(clash)} ships ammunition_overwrite/{name}, which this "
                 "stub would replace - rename the stub")
    base = game_ini(text)
    own_models, own_particles = base.get("Models", {}), base.get("Particles", {})
    inherited = sorted(k for k in own_models if MODEL_INHERITED.match(k))
    if inherited:
        sys.exit(f"{uid}: {mod}'s [Models] sets {', '.join(inherited)}, which the new mesh "
                 "would inherit and an #!extend cannot remove - decide them first")
    if any(k.lower() == "resourcesmaterialfolder" for k in own_models) \
            and "ResourcesMaterialFolder" not in models:
        sys.exit(f"{uid}: {mod}'s round sets ResourcesMaterialFolder and the entry does not - "
                 "the new material would be looked for in the round's own folder")
    missing = [k for k in particles if k not in own_particles]
    if missing:
        sys.exit(f"{uid}: {mod}'s [Particles] sets no {', '.join(missing)} - the entry would "
                 "add a position for an effect the round does not have")
    have = {k: v for k, v in own_models.items() if k.lower().startswith("resources")}
    have.update({k: v for k, v in own_particles.items() if MODEL_POSITION.match(k)})
    if have != spec["was"]:
        changes = [f"{k}={have.get(k, '(not set)')}, recorded {spec['was'].get(k, '(not set)')}"
                   for k in sorted(set(have) | set(spec["was"]))
                   if have.get(k) != spec["was"].get(k)]
        sys.exit(f"{uid}: {mod}'s model or effect positions changed upstream - "
                 + "; ".join(changes) + ". Re-check the entry against the round, then update "
                 "'was' in MISSILE_MODELS")
    dmod, drel = spec["donor"]
    dtok = "_vanilla/original" if dmod == "vanilla" else dmod
    donor = game_ini(read(dtok, drel))
    lmod, lrel = spec.get("launch") or (dmod, drel)
    launch = game_ini(read("_vanilla/original" if lmod == "vanilla" else lmod, lrel))
    for k, v in models.items():
        want = donor.get("Models", {}).get(k)
        if k == "ResourcesMeshForLaunch" and spec.get("launch"):
            want = launch.get("Models", {}).get(k)                  # the named launch source
            drel_k, dmod_k = lrel, lmod
        else:
            drel_k, dmod_k = drel, dmod
        if k == "ResourcesMaterialFolder" and want is None:
            want = donor.get("Models", {}).get("ResourcesFolder")   # the loader's default
        if k in ("ResourcesMeshForLaunch", "ResourcesMeshCanister") and v == "":
            continue                                                 # no stage part drawn
        if want != v:
            sys.exit(f"{uid}: [Models] {k}={v}, but the donor {dmod_k}'s {drel_k} has "
                     f"{want if want is not None else '(not set)'} - re-check the model")
    note = []
    if spec.get("launch"):
        lswitch = launch.get("Models", {}).get("ResourcesMeshSwitchTime")
        own = own_models.get("ResourcesMeshSwitchTime")
        if "ResourcesMeshSwitchTime" not in models and own != lswitch:
            sys.exit(f"{uid}: its launch part is {lmod}'s {lrel}, which switches at "
                     f"{lswitch if lswitch is not None else '(not set)'}, but the round "
                     f"switches at {own if own is not None else '(not set)'} - set "
                     "ResourcesMeshSwitchTime or re-check the launch part")
        who = "the game's" if lmod == "vanilla" else f"{lmod}'s"
        note = [f"# Launch part as {who} {lrel}; the switch time,",
                f"# {own_models.get('ResourcesMeshSwitchTime')} s, is the round's own."]
    pmod, prel, pkey = spec.get("positions") or (dmod, drel, None)
    source = game_ini(read("_vanilla/original" if pmod == "vanilla" else pmod, prel))
    for k, v in particles.items():
        want = source.get("Particles", {}).get(pkey or k)
        if want != v:
            sys.exit(f"{uid}: [Particles] {k}={v}, but {pmod}'s {prel} has {pkey or k}="
                     f"{want if want is not None else '(not set)'} - re-check the nozzle")
    eff = {k.lower(): v for k, v in game_ini(text, {"Models": dict(models)})["Models"].items()}
    mat = eff.get("resourcesmaterial", "")
    folder = eff.get("resourcesmaterialfolder") or eff.get("resourcesfolder", "")
    if mat.lower().endswith(".ini"):
        where = (folder.replace("\\", "/").rstrip("/") + "/" + mat).lower()
        found = layer_index().get(where, [])
        if not found:
            sys.exit(f"{uid}: its material {where} is in no layer")
        if found[0][0] != dtok:
            theirs = [p for t, p in found if t == dtok]
            if not theirs:
                sys.exit(f"{uid}: its material {where} comes from {found[0][0]}, and the donor "
                         f"{dmod} ships none - re-check whose model this is")
            if read_file(theirs[0]).replace("\r\n", "\n").strip() != \
                    read_file(found[0][1]).replace("\r\n", "\n").strip():
                sys.exit(f"{uid}: its material {where} is shadowed: {found[0][0]}'s copy, "
                         f"which the game reads, differs from the donor {dmod}'s")
    else:
        block = (eff.get("resourcesfolder", "").lower(), eff.get("resourcesroot", "").lower(),
                 mat.lower())
        if not any(b == block for _f, b in vanilla_model_blocks()):
            sys.exit(f"{uid}: the built-in material {mat} is paired with "
                     f"{block[0]}{block[1]} by no 0.9.2 file - re-check the model")
    lines = [f"#!extend {rel}", "",
             f"# SEST Collection Fixes: {uid} ({tok}) is drawn with the model of the",
             f"# {spec['real']} from {dmod}'s {drel}. Model and effect-",
             "# position keys only; flight, seeker, warhead, signature, effects and name stay",
             "# the author's."] + note + ["", "[Models]"]
    lines += [f"{k}={models[k]}" for k in MODEL_KEYS if k in models]
    if particles:
        lines += ["", "[Particles]"] + [f"{k}={v}" for k, v in particles.items()]
    stub = "\n".join(lines) + "\n"
    if header_directives(stub) != [("extend", [rel])] or game_ini(stub) != dict(
            Models=dict(models), **({"Particles": dict(particles)} if particles else {})):
        sys.exit(f"{uid}: the stub does not read back as the entry - check 'real' and the keys")
    return stub


def build_missile_models():
    """ammunition_overwrite/<id>_SEST.ini for each id in MISSILE_MODELS, after
    every guard has passed. main() empties the folder first
    (clean_ammunition_overwrite). Returns 'id (donor)' per round."""
    for other, table in ((AIM424_ROUNDS, "AIM424_ROUNDS"),
                         (MISSILE_MODELS_DEFERRED, "MISSILE_MODELS_DEFERRED")):
        both = sorted(set(MISSILE_MODELS) & set(other))
        if both:
            sys.exit(f"{', '.join(both)}: in MISSILE_MODELS and {table} - one extend per "
                     "round; decide which table it belongs to")
    stubs, roots, done = {}, {}, []
    for uid, spec in MISSILE_MODELS.items():
        stubs[f"{uid}_SEST.ini"] = missile_stub(uid, spec)
        roots.setdefault(model_root(spec["models"]), []).append(uid)
        done.append(f"{uid} ({'game' if spec['donor'][0] == 'vanilla' else spec['donor'][0]})")
    check_shared_templates(roots)
    out_dir = OUT / "ammunition_overwrite"
    out_dir.mkdir(parents=True, exist_ok=True)
    for name, text in stubs.items():
        (out_dir / name).write_text(text, encoding="utf-8", newline="\n")
    return done


def build_extends():
    """vessels_overwrite/<id>_CombatSystems_SEST.ini for every hull in EXTENDS."""
    idx, extended = hull_index(), extended_by_mods()
    vanilla_dir = MODS / "_vanilla" / "original" / "vessels"
    table = dict(EXTENDS)
    for uid in VANILLA_SAME:
        vt = read_file(vanilla_dir / f"{uid}.ini")
        m = re.search(r"^\[CombatSystem1\][^\n]*\n(?:(?!^\[).)*?^SystemName=(\S+)", vt, re.M | re.S)
        if not m:
            sys.exit(f"{uid}: vanilla's own file declares no combat system now - re-check")
        table[uid] = m.group(1)
    out_dir = OUT / "vessels_overwrite"
    out_dir.mkdir(parents=True, exist_ok=True)
    for stale in out_dir.glob("*_CombatSystems_SEST.ini"):
        stale.unlink()
    built = []
    for uid, profile in sorted(table.items()):
        cands = [c for c in idx.get(uid, []) if c[1] != "_vanilla"]
        if not cands:
            sys.exit(f"{uid}: no mod ships this hull (re-export, or drop it from EXTENDS)")
        r, mod, path = cands[0]
        text = read_file(path)
        if text.lstrip().startswith("#!"):
            sys.exit(f"{uid}: {mod}'s file is an alias/extend itself - extend the base instead")
        if not re.search(r"^UnitType=Vessel\s*$", text, re.M):
            sys.exit(f"{uid}: not UnitType=Vessel in {mod} - submarines take no profile here")
        own = re.search(r"^\[CombatSystem1\][^\n]*\n(?:(?!^\[).)*?^SystemName=([^\s/]+)",
                        text, re.M | re.S)
        if own and combat_profile_defined(own.group(1)):
            sys.exit(f"{uid}: {mod} now declares its own [CombatSystems] ({own.group(1)}) - "
                     "drop it from EXTENDS")
        elif own:
            # 6 Oct 2026: twelve hulls (Ford, Fujian 004, Kirov, Mogami, the French
            # pack) took [CombatSystems] blocks naming profiles - MU_SSDS_Carrier,
            # CMS_Horizon, SETIS_FDI and so on - that neither the game nor any mod
            # defines. A name that resolves to nothing is no choice to respect;
            # the extend keeps the SEST profile on the hull until the name exists.
            print(f"  {uid}: {mod}'s own combat system {own.group(1)} is defined nowhere - "
                  f"extended with {profile}")
        who = extended.get(f"vessels/{uid}.ini".lower())
        if who:
            sys.exit(f"{uid}: already extended by {who} - a second block would double it; "
                     "drop it from EXTENDS")
        why = (combat.PROFILES[profile][3] if profile in combat.PROFILES
               else combat.VANILLA_PROFILES.get(profile, "vanilla's own profile for this hull"))
        body = (f"#!extend vessels/{uid}.ini\n\n"
                f"# SEST Collection Fixes: {mod}'s {uid} declares no combat system, so the\n"
                f"# game would derive one from its service year. {profile}: {why}\n"
                + combat.combat_block(profile, "SEST Collection Fixes"))
        (out_dir / f"{uid}_CombatSystems_SEST.ini").write_text(body, encoding="utf-8")
        built.append(uid)
    return built


# A fit dated decades before its ship. The Hypersonic Waverider Suite's Los
# Angeles (Block 111E) enters service in 2028 (its variants file), and its
# "Late" fit still carries the 1985 of the boat it was copied from, so Global
# Command Operations lists a 2028 boat with a 1985 version (a player's report,
# 26 Dec 2026). One key, by #!extend; nothing else of the author's changes.
# {unit: (mod, fit, the author's year, the ship's year)}
FIT_DATES = {
    "usn_ssn_los_angeles_111e": ("3856830765", "Late", 1985, 2028),
    # The 2008 fit of Republic of China Armed Forces' Cheng Kung class still
    # carries the 1993 date of the ship's first fit as its default.
    "roc_pfg_chengkung_middle_class": ("3836580322", "Default", 1993, 2008),
}


def build_fit_dates():
    """vessels_overwrite/<id>_fit_dates_SEST.ini for every ship in FIT_DATES."""
    out_dir = OUT / "vessels_overwrite"
    for stale in out_dir.glob("*_fit_dates_SEST.ini"):
        stale.unlink()
    built = []
    for uid, (mod, fit, was, year) in sorted(FIT_DATES.items()):
        folder = MODS / mod / "vessels"
        dated = re.findall(rf"^LoadoutDate_{fit}\s*=\s*(\d{{4}})", read_file(folder / f"{uid}.ini"), re.M)
        if dated != [str(was)]:
            print(f"  {uid}: its author now dates the {fit} fit {', '.join(dated) or 'not at all'} - "
                  "no patch written; drop it from FIT_DATES")
            continue
        service = {int(y) for y in re.findall(r"^ServiceDate\s*=\s*(\d{4})", read_file(folder / f"{uid}_variants.ini"), re.M)}
        if service != {year}:
            sys.exit(f"{uid}: {mod} now gives it service from {sorted(service)}, not {year} - re-check FIT_DATES")
        (out_dir / f"{uid}_fit_dates_SEST.ini").write_text(
            f"#!extend vessels/{uid}.ini\n\n"
            f"# SEST Collection Fixes: {mod} dates this ship's {fit} fit {was}, but the ship\n"
            f"# enters service in {year}. The fit's year only.\n"
            f"[WeaponSystems]\nLoadoutDate_{fit}={year}\n", encoding="utf-8")
        built.append(f"{uid} ({fit}, {was} to {year})")
    return built


# The Russian Federation, not the USSR (the owner's decision of 11 Nov 2026,
# "russia is russia now"). Every modern Russian hull and aircraft in the
# collection registers the game's Soviet key, so the unit panel, the editor
# and the Situation window show the USSR on a 2020 frigate or an Su-57, and a
# Russia commander would get no same-nation discount on it (the game compares
# the commander's nation with the variant's or squadron's Nation,
# LinearCampaignTaskForceCommanderManager.NationsMatch). What registers the
# game's Russia key (named "Russian Federation" in this pack's
# language_en/nations.ini) is the owner's rule, widened the same day:
#   - a post-1991, Russian-built hull (Tier A): every section of its file
#     that resolves to Soviet (RU_REREGISTER);
#   - a Soviet-built ship in a modern Russian refit: only the refit's
#     sections, and, in a file that holds a class boat by boat, only the real
#     boats launched after 1991, in Russia, as the Akula Gepard was (a boat
#     launched by 1991 stays Soviet, as K-456 Tver, launched in June 1991 and
#     commissioned in 1992, does); the Soviet-era fits, fictional sections and
#     hulls never completed stay Soviet (RU_BY_SECTION, each with the sections
#     it names);
#   - an aircraft of a post-1991 Russian type or upgrade designation: the
#     Su-57, Su-35S, Su-30SM, Su-33 (in service 1998), MiG-31BM, MiG-29K 9.41,
#     A-50U and their like, and a post-1991 prototype (the Su-47); every
#     squadron of its file that resolves to Soviet, or the squadrons it names
#     (RU_AIRCRAFT). Cold War types and designations - the Su-27, Su-24M,
#     MiG-31, MiG-29 9.12, the Tu-160 as built, Tu-95MS, Il-76MD, Il-78, Ka-25,
#     Ka-27PL, Mi-8 and Mi-24 - stay Soviet, so stock Cold War scenarios are
#     unaffected, and a purely fictional type or variant stays as its author
#     has it (RU_AIRCRAFT_LEFT_SOVIET).
# Not re-registered: Red Storm Arsenal's fictional '98 fits of Soviet hulls,
# fictional files (Kirov II, Orel II, Ulyanovsk and the files that call
# themselves Fictional), and hulls never built (RU_LEFT_SOVIET). The
# candidates are the step 5 design's (modern_ru.json) re-checked against this
# export, with every aircraft whose winning squadrons file registers a
# squadron Soviet, the Belgorod, which the design's list missed because her
# file's ServiceDate is 1980|1996, and the Sierra II, the REDFOR mod's
# Smetlivy and its Tarantul III, which the review found; each decision is
# recorded with its reason, and a source where the file's own name, text and
# ServiceDate do not settle it (en.wikipedia.org, read 11 and 12 Nov 2026).
#
# How: one Anchor Chain #!extend stub per unit on its winning file - the
# hull's vessels/<uid>_variants.ini (vessels_overwrite/<uid>_variants_RU_SEST
# .ini) or the aircraft's aircraft/<uid>_squadrons.ini (aircraft_overwrite/
# <uid>_squadrons_RU_SEST.ini) - setting Nation=Russia on the sections it
# names, each of which must resolve to Soviet (its own Nation=, else
# [Default]'s, as build_pack.pick_nation reads it). The game opens both files
# through Utils.openIniFile, which applies the #!extend registry
# (IniHandler.open), and an extend's keys come before the target's, so the
# stub's Nation wins. The extend also comes first in the section order: open
# reads every extend into the new dictionary before the target, and
# ReadFileToIni adds a section where it first sees its header. The game's
# variant and squadron lists follow that order (getNamesOfAllSections, then
# InitializeSimpleParameters), and the Mission Editor numbers each entry by
# its place in the list and saves that number as Variant<N> or Squadron<N>
# (SetupUnitNames, WriteUnitData). So a stub lists, in the target's order,
# every section of the target up to the last one it registers, those it
# leaves alone as an empty header: an empty header adds no key, the target
# then fills it, and the order stays the author's. The author's file keeps
# its path, so its credit stays the author's; nothing is copied. No mod has
# used an #!extend on a variants or squadrons file before, so this waits on
# a PC check (the Southern Watch test card's RU rows). The campaigns do not
# depend on it: common/flags.py maps Russia to Russia, so every unit a SEST
# mission places writes the same Nation=Russia either way (an aircraft a
# Russian deck or airbase launches flies its own squadron's registration).
# The builder refuses a unit the game ships, a file a SEST pack
# writes itself, a unit a stock campaign roster names, a winner that is an
# alias or extend or that another mod already extends, a unit no mod ships
# the unit file of (the game would never read the table), and a named
# section that is gone, no longer resolves to Soviet or lies past the file's
# NumberOfVariants; a Soviet section left out needs its reason. The
# SEST-owned Pashin registers Russia in its own file (common/ras.py), not
# here.
ALL_SOVIET = None  # a sections value: every section of the file that resolves to Soviet
#   uid -> why it is a post-1991, Russian-built hull (every Soviet section)
RU_REREGISTER = {
    "rfn_cvt_20380_550": "Project 20380, Steregushchiy (in service 2008)",
    "rfn_cvt_20380_531": "Project 20380, Soobrazitelnyy (2011)",
    "rfn_cvt_20380_3-6": "Project 20380, Boikiy, Stoikiy, Sovershennyy and Gromkiy (2013-2018)",
    "rfn_cvt_20380_7-12": "Project 20380's later hulls, from Aldar Tsydenzhapov (2020)",
    "rfn_cvt_20385": "Project 20385, Gremyashchiy and her sisters (from 2020)",
    "rfn_cvt_21631": "Project 21631 Buyan-M (from 2014)",
    "rfn_ffg_11356": "Project 11356R, Admiral Grigorovich, Essen and Makarov (2016-2017)",
    "rfn_ffg_22350_1-4": "Project 22350, Admiral Gorshkov and the first batch (from 2018)",
    "rfn_ffg_22350_5-8": "Project 22350's second batch, Amelko to Spiridonov, building",
    "wp_skr_admiral_gorshkov_rsa": "Project 22350, the same ships in Red Storm Arsenal's fit",
    "wp_skr_admiral_gorshkov_m_rsa": ("Red Storm Arsenal's Project 22350M fit on the second "
                                      "batch's hulls, Chichagov to Spiridonov, building"),
    "wp_skr_admiral_grigorovich_rsa": "Project 11356R in Red Storm Arsenal's fit",
    "wp_ssgn_yasen": "Project 885/885M Yasen (Severodvinsk, in service 2014)",
    "wp_ssgn_oscar2_949am": "Project 949AM, the Oscar II refit with P-800 (the file's ServiceDate 2022)",
    "wp_ssgn_belgorod": ("Project 09852 Belgorod (K-329, laid down at Sevmash 1992, "
                         "in service 2022)"),
    "wp_ssbn_borei": "Project 955/955A Borei (Yury Dolgorukiy, in service 2013)",
    "wp_ss_improved_kilo": "Project 636.3, the Admiralty Shipyards' boats (from 2014)",
}
# Soviet-built classes whose file holds a post-1991 refit, or a class boat by
# boat: only the sections named register Russia.
#   uid -> (the sections, why they register Russia, why the file's other
#           Soviet sections stay Soviet - None when every one is named)
RU_BY_SECTION = {
    "ru_cv_kuznetsov": (
        ("Variant2",),
        "Admiral Kuznetsov in her 2016 fit (Variant2, TAVKR-063): a post-1991 refit",
        "[Default] and Variant1, her 1991 fit as commissioned at Nikolayev, stay Soviet"),
    "wp_rkr_admiral_nakhimov_refit": (
        ("Default", "Variant1"),
        "Admiral Nakhimov, the Kirov Soviet-built as Kalinin (1988), in her Russian refit "
        "(last at sea under her own power in July 1997, at Sevmash for repair and refit "
        "since 1999; ServiceDate 2027): the whole file is the refit",
        None),
    "wp_rkr_slavaLU": (
        ("Default", "Variant1"),
        "Marshal Ustinov in her 2016 refit at Zvezdochka (ServiceDate 2016): the whole file "
        "is the refit",
        None),
    "wp_rkr_slava_16": (
        ("Default", "Variant1", "Variant2", "Variant3"),
        "the Slava class in its 2016 fit ([Default]) and the three Slavas Russia sailed "
        "after 1991: Slava (Moskva from 1995), Marshal Ustinov and Chervona Ukrayina "
        "(Varyag from December 1995)",
        "Variant4 to Variant8 stay Soviet: Admiral Lobov was never completed for Russia "
        "(Ukraine's unfinished Ukrayina), and Oktyabrskaya Revolutsiya, Admiral Gorshkov, "
        "Vladivostok and Sevastopol were never built"),
    "wp_mrk_nanuchka3_rsa": (
        ("Default", "Variant17"),
        "the Nanuchka III class in its 2019 fit ([Default]) and Smerch, the one ship "
        "refitted to it: four quad Uran and an AK-176MA in place of the triple SS-N-9, "
        "2017 to 2019 (Wikipedia, Russian corvette Smerch)",
        "Shtil', Aysberg, Mirazh, Rassvyet, Zyb', Geyzer, Passat, Livien', Iney, Moroz and "
        "Razliv served Russia in 2019 but were never refitted with Uran (only Smerch was; "
        "Wikipedia, Nanuchka-class corvette), so in this fit they are fictional and stay as "
        "the author has them; Burun, Vyetyer, Tucha, Uragan, Priboy, Priliv and Meteor, "
        "decommissioned by 2005, and Perekat, never completed, stay Soviet too"),
    "wp_ptg_tarantul_r60": (
        ("Default", "Variant1"),
        "R-60, a Tarantul III commissioned in 1987, in her 2005 modernisation (its own text; "
        "ServiceDate 2005)",
        "Variant2 to Variant13 lie past the file's NumberOfVariants=1, so the game offers "
        "none of them; they are left as they are"),
    # wp_bpk_udaloy2 (Admiral Chabanenko) was here until THE REDFOR MOD's
    # December 2026 update removed the hull (data/drift, 15 Dec 2026).
    "wp_ssn_akula": (
        ("Variant8", "Variant9", "Variant11", "Variant12", "Variant13", "Variant16",
         "Variant17"),
        "the seven Akulas launched after 1991 (Wikipedia, Akula-class submarine): K-328 "
        "Leopard (1992), K-154 Tigr (1993), K-157 Vepr, the Akula II (1994), K-419 Kuzbass "
        "(1992), K-335 Gepard, the Akula III (1999), K-295 Samara (1994) and K-152 Nerpa "
        "(2006)",
        "[Default] (the class, from 1984) and the eight boats launched by 1991, K-461 Volk "
        "(June 1991) the last, stay Soviet, as do Kuguar, Rys and Irbis, never completed"),
    "wp_ssgn_oscar2": (
        ("Variant8", "Variant9", "Variant10", "Variant11"),
        "the four Oscar IIs launched after 1991 (Wikipedia, Oscar-class submarine): K-266 "
        "Orel (1992), K-186 Omsk (1993), K-150 Tomsk (1996) and K-141 Kursk (1994)",
        "[Default] and the seven boats launched by 1991, K-456 Tver (June 1991) the last, "
        "stay Soviet"),
    "wp_mpk_grisha_mu": (
        ("Variant24", "Variant25"),
        "the two Grishas launched after 1991, both at Zelenodolsk (Wikipedia, Grisha-class "
        "corvette): MPK-59 Snezhnogorsk (1993) and MPK-14 Monchegorsk (1992)",
        "[Default], the boats launched by 1991 and MPK-20, never completed, stay Soviet; "
        "U205 Lutsk and U209 Ternopil were completed in Kyiv for Ukraine, not built in "
        "Russia, so they stay as the author has them"),
    "wp_ssn_sierra2": (
        ("Variant2",),
        "B-336 Pskov, the Sierra II launched after 1991 (Wikipedia, Sierra-class submarine): "
        "laid down on 29 June 1989, launched on 28 July 1992 and commissioned on 17 December "
        "1993",
        "[Default] (the class, ServiceDate 1990) and B-534 Nizhny Novgorod, launched on 8 July "
        "1989 and commissioned in 1990, stay Soviet"),
    "wp_projekt61m": (
        ("Default", "Variant1"),
        "Smetlivy in her Project 01090 refit, completed in Russian service in 1995 with "
        "SS-N-25 (its own text; Wikipedia, Russian destroyer Smetlivy): the sections the "
        "game offers are the refit",
        "Variant2 to Variant19 lie past the file's NumberOfVariants=1, so the game offers "
        "none of them; they are left as they are"),
}
# Left Soviet, with the reason, so a later pass does not re-derive them. The
# design's Tier A hulls the rule does not admit, then its Tier B. Each key is
# the winning file's uid as spelt on disk.
RU_LEFT_SOVIET = {
    "rfn_ddg_21956_early": "Project 21956 was a 2007 design, never built (its own description)",
    "rfn_ddg_21956_late": "Project 21956 was a 2007 design, never built (its own description)",
    "rfn_ddg_21956m": "Project 21956 was a 2007 design, never built (its own description)",
    "rfn_lha_11780": "an unrealised 1980s Soviet design (its own description)",
    "ru_cv_varyag": "never completed for Russia (she became China's Liaoning): a fictional Varyag",
    "wp_rkr_pyotr_veliky": ("Pyotr Velikiy, launched 1989, is Soviet-built; her author's file of "
                            "30 Dec 2026 already flies the Russian ensign"),
    "wp_skr_admiral_gorshkov_alt_rsa": "the file's own name says Fictional",
    "wp_bpk_udaloy3": "the file's own name says Fictional",
    "wp_em_sovremenny_vls": "the file's own name says Fictional, on Soviet-built hulls",
    "wp_bpk_udaloy_98": ("Tier B: Red Storm Arsenal's fictional '98 world, which still "
                         "sails these Soviet-built hulls as the USSR's in 1998"),
    "wp_em_sovremenny_98": ("Tier B: Red Storm Arsenal's fictional '98 world, which still "
                            "sails these Soviet-built hulls as the USSR's in 1998"),
    "wp_rkr_slava_98": ("Tier B: Red Storm Arsenal's fictional '98 world, which still sails "
                        "these Soviet-built hulls as the USSR's in 1998; its fit mounts "
                        "SA-N-20, which no Slava carried"),
    "wp_rkr_varyag_95": "Tier B: Kirov II, fictional",
    "wp_rkr_varyag_08": "Tier B: Kirov II, fictional",
    "wp_rkr_varyag_12": "Tier B: Kirov II, fictional",
    "wp_tavkr_leningrad_98": "Tier B: Orel II, fictional",
    "wp_tavkr_ulyanovsk": "Tier B: Ulyanovsk, never completed",
    "wp_ssbn_delta4": "Tier B: Soviet-built Delta IVs, all six launched 1984-1990, as built",
    "wp_ptg_tarantul_mr": ("the Tarantul III (Project 1241.1M, built from 1987) as built, with "
                           "no refit section; R-2 Chuvashiya and R-29 were commissioned in 2000 "
                           "and 2003 (Wikipedia, List of active Russian Navy ships), but no "
                           "source read gives a launch after 1991, the test the boat-by-boat "
                           "files use, so every boat stays Soviet until one does"),
    "wp_cv_orel_1991": "Tier B: a 1991 Soviet carrier, fictional",
    # The owner named the REDFOR mod's 2017 Nanuchka III among the refits that
    # register Russia, but the mod ships only its variants file: no mod has a
    # vessels/wp_mrk_nanuchka_3.ini, so the game never reads the file and a
    # stub would change nothing. When the hull ships, it moves to RU_BY_SECTION
    # as ("Default", "Variant1"): the 2017 fit on Smerch, the one ship the file
    # offered (NumberOfVariants=1). 23 Dec 2026: the mod's update removed that
    # variants file too, so the entry has gone; nothing of the unit ships.
}
# Aircraft of a post-1991 Russian type or upgrade designation.
#   uid -> (ALL_SOVIET or the squadrons, why, why the file's other Soviet
#           squadrons stay Soviet - None when every one is registered)
# A squadron registered to another nation (China's Su-35SK, India's MiG-29K,
# Egypt's MiG-29M) keeps it.
RU_AIRCRAFT = {
    "wp_su-57": (ALL_SOVIET, "the Su-57, first flown in 2010 and in Russian service from 2020",
                 None),
    "wp_il-38N": (ALL_SOVIET, "the Il-38N, the Novella modernisation in Russian Navy service "
                              "from 2014 (its own ServiceDate)", None),
    "wp_su-35s": (ALL_SOVIET, "the Su-35S, delivered from 2012 (its own ServiceDate)", None),
    "wp_su_35s": (ALL_SOVIET, "the Su-35S in Red Storm Arsenal's file (ServiceDate 2014)", None),
    "wp_su-30sm": (ALL_SOVIET, "the Su-30SM, ordered in 2011 and delivered from 2012", None),
    "wp_su_30sm": (ALL_SOVIET, "the Su-30SM in Red Storm Arsenal's file (ServiceDate 2013)",
                   None),
    "wp_su-30sm2": (ALL_SOVIET, "the Su-30SM2, the Su-30SM's upgrade with the Irbis-E radar",
                    None),
    "wp_su-30m": (ALL_SOVIET, "the Su-30M (ServiceDate 1994; the Su-30 entered service in "
                              "1992) and its Russian Air Force Su-30M2 squadron (2010)", None),
    "wp_su_30m": (ALL_SOVIET, "the Su-30M in Red Storm Arsenal's file (ServiceDate 1994; the "
                              "Su-30 entered service in 1992)", None),
    "wp_su-30mkk": (ALL_SOVIET, "the Su-30MKK, first flown in 1999 for China: only its "
                                "[Default] registers Soviet", None),
    "wp_su-27sm": (ALL_SOVIET, "the Su-27SM, the Russian Air Force's Flanker upgrade from 2004 "
                               "(ServiceDate 2002)", None),
    "wp_su_27sm": (ALL_SOVIET, "the Su-27SM in Red Storm Arsenal's file (ServiceDate 2004)",
                   None),
    "wp_su-33": (ALL_SOVIET, "the Su-33, the Su-27K that entered Russian Naval Aviation "
                             "service under that name on 31 August 1998 (Wikipedia, Sukhoi "
                             "Su-33)", None),
    "wp_su_33": (ALL_SOVIET, "the Su-33 in Red Storm Arsenal's file (ServiceDate 1998), the "
                             "Su-27K that entered Russian Naval Aviation service as the Su-33 "
                             "on 31 August 1998: a post-1991 type, so every squadron, the "
                             "279th's and those Red Storm Arsenal adds for its fictional "
                             "carriers alike, as wp_su-33 on the fictional Varyag", None),
    "wp_mig-31bm": (ALL_SOVIET, "the MiG-31BM, the upgrade approved after state tests in "
                                "2008 (ServiceDate 2012)", None),
    "civ_il96_aeroflot": (ALL_SOVIET, "the Il-96-300 in Aeroflot service (its own ServiceDate "
                                      "1992); the type entered airline service after 1991", None),
    "civ_il96_rossiya_pu": (ALL_SOVIET, "the Il-96-300PU of the Rossiya special flight detachment, "
                                        "the Russian president's aircraft (its own ServiceDate 1996)",
                            None),
    "wp_mig-31k": (ALL_SOVIET, "the MiG-31K, the Kinzhal carrier (ServiceDate 2017)", None),
    "wp_mig-35": (ALL_SOVIET, "the MiG-35, in Russian service from June 2019", None),
    "wp_mig-29k_941": (ALL_SOVIET, "the MiG-29K/KR, product 9.41, first flown in 2007 and "
                                   "delivered to the Russian Navy from 2010", None),
    "wp_mig-29k_947": (ALL_SOVIET, "the MiG-29KUB/KUBR, product 9.47, first flown in 2007",
                       None),
    "wp_mig-29m_961": (ALL_SOVIET, "the new MiG-29M, first flown in 2005 (Wikipedia, Mikoyan "
                                   "MiG-29M; the author's 9.61)", None),
    "wp_mig-29m2_967": (ALL_SOVIET, "the MiG-29M2, the new MiG-29M's two-seater (the "
                                    "author's 9.67)", None),
    "wp_mig-29smt_918": (ALL_SOVIET, "the MiG-29SMT, the Russian upgrade of the 1990s and "
                                     "2000s", None),
    "wp_su-24m2": (ALL_SOVIET, "the Su-24M2, the upgrade introduced in 2000 (ServiceDate 1999)",
                   None),
    "wp_su-25sm3": (ALL_SOVIET, "the Su-25SM3, delivered from 2018", None),
    "wp_su_47": (ALL_SOVIET, "the Su-47 Berkut, an experimental type first flown on 25 "
                             "September 1997", None),
    "wp_a-50u": (ALL_SOVIET, "the A-50U, developed from 2003 and first delivered on 31 October "
                             "2011 (Wikipedia, Beriev A-50)", None),
    "wp_a-50ub": (ALL_SOVIET, "the A-50U, blue livery", None),
    "wp_a-50ubr": (ALL_SOVIET, "the A-50U, brown livery", None),
    "wp_a_50u": (ALL_SOVIET, "the A-50U in Red Storm Arsenal's file (ServiceDate 2011)", None),
    "msdvd_tu-214r": (ALL_SOVIET, "the Tu-214R, Project 141, first flown in 2009 (its own "
                                  "text)", None),
    "wp_ka-27rdl": (ALL_SOVIET, "the Ka-31 under its prototypes' name (the Ka-29RLD first flew "
                                "in 1987): it entered Russian Navy service in 1995 (Wikipedia, "
                                "Kamov Ka-31), the Su-33's case", None),
    "wp_ka-31": (ALL_SOVIET, "the Ka-31 in the Kuznetsov mod's file (ServiceDate 1995): it "
                             "entered Russian Navy service in 1995 (Wikipedia, Kamov Ka-31), "
                             "the Su-33's case", None),
    "wp_ka-52k_2010": (ALL_SOVIET, "the author's Ka-52K in its 2010 fit (its own ServiceDate), a "
                                   "post-1991 Russian type: the real Ka-52K first flew in 2015 "
                                   "(Wikipedia, Kamov Ka-50)", None),
    "usn_ForpostR705": (ALL_SOVIET, "the Forpost-R, the Russian-built Forpost (its own text: a "
                                    "Russian tactical reconnaissance UAV)", None),
    "usn_orlan10705": (ALL_SOVIET, "the Orlan-10, the Special Technology Center's UAV for the "
                                   "Russian armed forces", None),
    "sov_mi28n": (ALL_SOVIET, "the Mi-28N, in Russian service from 2009 (its own ServiceDate)", None),
}
# Every other non-stock aircraft whose winning squadrons file registers a
# squadron Soviet, with the reason; the game's own aircraft are left as the
# game ships them (no stub touches a stock id).
RU_AIRCRAFT_LEFT_SOVIET = {
    "sov_mi28a": "the Mi-28A, the Soviet prototype of 1989 (its own ServiceDate)",
    "wp_ka-52k": ("the author's alt-history Soviet Ka-52K of 1985 (its own ServiceDate): no "
                  "such helicopter existed, so it is fictional and stays Soviet"),
    "wp_ka-52k_1991": ("the author's alt-history Soviet Ka-52K of 1991 (its own ServiceDate): "
                       "fictional, so it stays Soviet"),
    "wp_tu-22m2b": "the Tu-22M2, a Cold War type (ServiceDate 1976)",
    "civ_il-76t": "the Il-76T freighter, a Cold War type (1970s)",
    "civ_il-76td": "the Il-76TD freighter, a Cold War type (1982)",
    "idn_tu-16ks1": "the Tu-16KS-1, a Cold War type",
    "msdvd_tu-214r_F": "the Tu-214RF, an anti-submarine Tu-214 that never existed: fictional",
    "msdvd_tu-214_AEW": "the Tu-214RM, an AEW&C Tu-214 that never existed: fictional",
    "sov_be12": "the author's 1965 Soviet Be-12 and 1981 Vietnamese squadron",
    "sov_be12n": "the author's 1972 Soviet Be-12N",
    "sov_mi6": "the author's Soviet Mi-6A with ServiceDate 1959|2002",
    "sov_mi26": "the author's 1983 Soviet Mi-26 in Soviet Air Force markings",
    "wp_a-50": "the A-50 as built (1985)",
    "wp_a-50b": "the A-50 as built (1985)",
    "wp_a-50g": "the A-50 as built (1985)",
    "wp_a_50": "the A-50 as built (ServiceDate 1985)",
    "wp_il-76md": "the Il-76MD, a Cold War type",
    "wp_il-76mdg": "the Il-76MD, a Cold War type",
    "wp_il_76md": "the Il-76MD, a Cold War type (ServiceDate 1984)",
    "wp_il-78": "the Il-78 tanker (1984), not the Il-78M-90A",
    "wp_ka_25e": ("a Ka-25, a Cold War type; no Ka-25E is recorded, so its 1993 ServiceDate is "
                  "Red Storm Arsenal's own"),
    "wp_ka_27PL": "the Ka-27PL, a Cold War type (ServiceDate 1988)",
    "wp_mi-24p": "the Mi-24P, a Cold War type",
    "wp_mi-24v": "the Mi-24V, a Cold War type",
    "wp_mi-24vp": "the Mi-24VP, a Cold War type (1989)",
    "wp_mi-8ew": "an Mi-8, a Cold War type: the file names no post-1991 variant",
    "wp_mi-8t": "the Mi-8T, a Cold War type",
    "wp_mi-8tv": "the Mi-8TV, a Cold War type",
    "wp_mig-29a": "the MiG-29 9.12, a Cold War designation",
    "wp_mig-29k": ("the MiG-29K 9.31, the Soviet prototype first flown on 23 July 1988 "
                   "(Wikipedia, Mikoyan MiG-29K), not the 9.41 of 2007"),
    "wp_mig-29m_915": "the MiG-29M 9.15 (MiG-33), the Soviet advanced Fulcrum of the 1980s",
    "wp_mig-31": "the MiG-31 (1981)",
    "wp_mig_23am_98": "Red Storm Arsenal's '98 world: fictional",
    "wp_mig-23p": "the MiG-23P interceptor, a Cold War type (its squadron 1982), added by THE REDFOR MOD on 24 Nov",
    "wp_mig-29_9-12": ("the MiG-29 9.12 of 1983 in its Soviet regiments (Kubinka, Wittstock, Mary), "
                       "a Cold War type, added by THE REDFOR MOD on 23 Dec"),
    "wp_mig-29ub_9-51": ("the MiG-29UB 9.51 two-seat trainer (ServiceDate 1985) in the same Soviet "
                         "regiments, a Cold War type, added by THE REDFOR MOD on 23 Dec"),
    "wp_p_42_98": "Red Storm Arsenal's '98 world: a fictional type",
    "wp_p_42_rldn_98": "Red Storm Arsenal's '98 world: a fictional type",
    "wp_perun_satellite": "a fictional orbital weapon (ServiceDate 2030)",
    "wp_su-24mp": "the Su-24MP, a Cold War designation (1983)",
    "wp_su-25": "the Su-25, a Cold War type",
    "wp_su-27": "the Su-27P, a Cold War designation (ServiceDate 1985)",
    "wp_su_27p": "the Su-27P, a Cold War designation (ServiceDate 1985)",
    "wp_taifun_98": "Red Storm Arsenal's '98 world: a fictional type",
    "wp_taifun_ew_98": "Red Storm Arsenal's '98 world: a fictional type",
    "wp_tu-160": "the Tu-160 as built (1987), not the Tu-160M",
    "wp_tu-16n": "the Tu-16N tanker, a Cold War type",
    "wp_tu-95_bearg": "the Tu-95K-22, a Cold War designation",
    "wp_tu-95ma": "the Tu-95MA, a 1980s trials carrier",
    "wp_tu-95ms": "the Tu-95MS (1981), a Cold War designation",
    "wp_tu95k": "the Tu-95K-22, a Cold War designation (ServiceDate 1987)",
    "wp_tu95ms": ("named the Tu-95MS, ServiceDate 1975: its Kh-101 fit is the 2010s', but the "
                  "file names no Tu-95MSM"),
    "wp_yak_44": ("the Yak-44, cancelled in 1992 before it flew: Red Storm Arsenal's '98 world, "
                  "fictional"),
}
RU_STUB_SUFFIX = "_variants_RU_SEST.ini"
RU_AIR_STUB_SUFFIX = "_squadrons_RU_SEST.ini"
SOVIET_KEYS = ("soviet", "ussr")
# kind -> (the winning file under it, the stub folder, the stub suffix)
RU_KINDS = {"vessels": ("variants", "vessels_overwrite", RU_STUB_SUFFIX),
            "aircraft": ("squadrons", "aircraft_overwrite", RU_AIR_STUB_SUFFIX)}


def section_nation(text, section):
    """The Nation= a section of a variants file declares, comments stripped;
    None when it declares none (build_pack.pick_nation's reading)."""
    m = re.search(rf"^\[{re.escape(section)}\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.M | re.S)
    n = m and re.search(r"^[ \t]*Nation[ \t]*=[ \t]*(.*?)[ \t]*\r?$", m.group(1), re.M)
    value = n and re.split(r"\s*(?://|#|;)", n.group(1), maxsplit=1)[0].strip()
    return value or None


def stock_rostered():
    """Lower-cased unit ids any stock campaign roster names (Pacific Strike's
    missions generate from theirs with DynamicGenerationAllowedNations=Soviet)."""
    ids = set()
    for f in sorted((MODS / "_vanilla" / "original" / "campaigns").glob("*/*roster*.ini")):
        for line in read_file(f).splitlines():
            s = line.split(";")[0].strip()
            if "=" in s and not s.startswith("["):
                ids.add(s.split("=", 1)[0].strip().lower())
    return ids


def sest_writers(rel):
    """The SEST packs (the consolidated dist aside) that ship `rel` themselves."""
    base = ROOT / "integration"
    return sorted(p.relative_to(base).parts[1] for p in base.glob(f"*/SEST_*/{rel}")
                  if p.relative_to(base).parts[0] != "dist")


def ru_registrations():
    """[(kind, uid, sections, why, rest)] for every unit the rule registers:
    RU_REREGISTER's hulls (every Soviet section), RU_BY_SECTION's and
    RU_AIRCRAFT's."""
    rows = [("vessels", uid, ALL_SOVIET, why, None) for uid, why in RU_REREGISTER.items()]
    rows += [("vessels", uid, secs, why, rest) for uid, (secs, why, rest) in RU_BY_SECTION.items()]
    rows += [("aircraft", uid, secs, why, rest) for uid, (secs, why, rest) in RU_AIRCRAFT.items()]
    return rows


def ru_stub(kind, uid, wanted, why, rest, extended, rostered):
    """(the stub's file name, its text, the sections it registers) for one
    unit; None when no mod ships the unit at all (drift); or sys.exit with
    what stopped it."""
    from common.ras import CLONES
    table, _folder, suffix = RU_KINDS[kind]
    rel = f"{kind}/{uid}_{table}.ini"
    vanilla = MODS / "_vanilla" / "original" / kind
    lists = "RU_AIRCRAFT" if kind == "aircraft" else (
        "RU_REREGISTER" if wanted is ALL_SOVIET else "RU_BY_SECTION")
    if (vanilla / f"{uid}.ini").is_file() or (vanilla / f"{uid}_{table}.ini").is_file():
        sys.exit(f"{uid}: the game itself ships this unit - stock missions fly it as "
                 f"the game registers it; drop it from {lists}")
    if kind == "vessels" and uid in CLONES:
        sys.exit(f"{uid}: SEST Replenishment writes this variants file itself - set "
                 "the nation in common/ras.py, as the Pashin does")
    own = sest_writers(rel)
    if own:
        sys.exit(f"{uid}: {', '.join(own)} writes {rel} itself - set the nation in that "
                 f"pack's source, not with a stub; drop it from {lists}")
    if uid.lower() in rostered:
        sys.exit(f"{uid}: a stock campaign roster names it, and its missions generate "
                 f"Soviet units from that roster - drop it from {lists}")
    mod = top_provider(rel)
    if mod == "_vanilla/original" and top_provider(f"{kind}/{uid}.ini") == "_vanilla/original":
        return None      # gone from every mod: the caller records the drift
    if mod == "_vanilla/original":
        sys.exit(f"{uid}: no mod ships {rel} (re-export, or drop it from {lists})")
    if top_provider(f"{kind}/{uid}.ini") == "_vanilla/original":
        sys.exit(f"{uid}: no mod ships {kind}/{uid}.ini, so the game never reads {rel} - "
                 f"a stub would change nothing; record it in the left-Soviet list until "
                 "the unit ships")
    who = extended.get(rel.lower())
    if who:
        sys.exit(f"{uid}: {', '.join(who)} already extends {rel} - decide whose keys "
                 "win before adding a second stub")
    text = read(mod, rel).replace("\r\n", "\n")
    if text.lstrip().startswith("#!"):
        sys.exit(f"{uid}: {mod}'s {rel} is an alias/extend itself - stub its base instead")
    sections = [name for name, _head, _body in ini_sections(text) if name != "General"]
    if "Default" not in sections:
        sys.exit(f"{uid}: {mod}'s {rel} has no [Default] section")
    default = section_nation(text, "Default")
    soviet = [s for s in sections
              if ((section_nation(text, s) or default) or "").lower() in SOVIET_KEYS]
    if wanted is ALL_SOVIET:
        chosen = soviet
        if not chosen:
            sys.exit(f"{uid}: {mod}'s {rel} registers no section Soviet now - the author "
                     f"re-registered it; drop it from {lists}")
    else:
        if not wanted:
            sys.exit(f"{uid}: {lists} names no section")
        if len(set(wanted)) != len(wanted):
            sys.exit(f"{uid}: {lists} names a section twice")
        gone = [s for s in wanted if s not in sections]
        if gone:
            sys.exit(f"{uid}: {mod}'s {rel} has no [{'], ['.join(gone)}] now - the author "
                     f"renumbered it; re-check {lists}")
        moved = [s for s in wanted if s not in soviet]
        if moved:
            sys.exit(f"{uid}: {mod}'s {rel} no longer registers [{'], ['.join(moved)}] "
                     f"Soviet - the author re-registered it; re-check {lists}")
        declared = re.search(r"^NumberOfVariants[ \t]*=[ \t]*(\d+)", text, re.M)
        if kind == "vessels" and declared:
            offered = ["Default"] + [s for s in sections if s != "Default"][:int(declared.group(1))]
            unseen = [s for s in wanted if s not in offered]
            if unseen:
                sys.exit(f"{uid}: [{'], ['.join(unseen)}] lie past {mod}'s NumberOfVariants="
                         f"{declared.group(1)} - the game does not offer them")
        chosen = [s for s in sections if s in wanted]          # in the file's order
    left = [s for s in soviet if s not in chosen]
    if left and not rest:
        sys.exit(f"{uid}: [{'], ['.join(left)}] register Soviet and {lists} neither names "
                 "them nor says why they stay Soviet")
    if rest and not left:
        sys.exit(f"{uid}: {lists} says why sections stay Soviet, but every Soviet section "
                 "is registered - drop the reason")
    others = sorted({section_nation(text, s) for s in sections if s not in soviet} - {None})
    # Every section up to the last one registered, in the file's order, so
    # the merged file keeps the author's variant or squadron order (see "How"
    # above RU_REREGISTER); those not registered get an empty header.
    listed = sections[:max(sections.index(s) for s in chosen) + 1]
    twice = sorted({s for s in listed if sections.count(s) > 1})
    if twice:
        sys.exit(f"{uid}: {mod}'s {rel} has [{'], ['.join(twice)}] more than once - the game "
                 "drops a repeated header's keys, and a stub listing it would let them in; "
                 f"re-check {lists}")
    title = mod_title(mod)
    word = "squadrons" if kind == "aircraft" else "sections"
    lines = [f"#!extend {rel}"]
    if kind == "vessels" and wanted is ALL_SOVIET:
        notes = [f"SEST Collection Fixes - {uid}: the Russian Federation, not the USSR.",
                 f"{title} ({mod}) registers it Soviet. {why[0].upper() + why[1:]}: "
                 "post-1991 and Russian-built, so it registers the game's Russia key "
                 "(Russian Federation in this pack's language_en/nations.ini). Only Nation "
                 "is set, on the sections that resolve to Soviet; every other key, the "
                 "file and its credit stay the author's."]
    else:
        notes = [f"SEST Collection Fixes - {uid}: the Russian Federation, not the USSR.",
                 f"{title} ({mod}) registers it Soviet. Registered here to the game's Russia "
                 "key (Russian Federation in this pack's language_en/nations.ini): "
                 f"{why}." + (f" {rest[0].upper() + rest[1:]}." if rest else "")
                 + f" Only Nation is set, on the {word} named below; every other key, the "
                 "file and its credit stay the author's."]
    if others:
        notes.append(f"{word.capitalize()} registered to {', '.join(others)} are left as "
                     "they are.")
    if len(listed) > len(chosen):
        one = "squadron" if kind == "aircraft" else "variant"
        notes.append(f"The {word} with no Nation below are listed empty, in the file's "
                     f"order, only so the game keeps the author's {one} order: it reads this "
                     f"file first, and the Mission Editor saves a {one} by its place in that "
                     "order. An empty header sets nothing.")
    for note in notes:
        lines += textwrap.wrap(note, 76, initial_indent="# ", subsequent_indent="# ",
                               break_on_hyphens=False)
    for s in listed:
        lines += ["", f"[{s}]"] + (["Nation=Russia"] if s in chosen else [])
    name = f"{uid}{suffix}"
    if not name.isascii():
        sys.exit(f"{uid}: a stub file name must be ASCII")
    return name, "\n".join(lines) + "\n", chosen


# ------------------------------------------------ Turkiye and Singapore navies
# Euromod - Turkiye Navy (3857585294) and Euromod - Singapore Navy (3855121987),
# taken in on 26 Dec 2026. Their hulls work, but a few keys are slips the
# files themselves show. Each is set by an #!extend stub, key by key: nothing of
# the authors' is copied, and each stub is pinned to the text it corrects, so
# an author's own fix makes the build leave that key to them (common/drift.py).
#   target -> (mod, note, [(section, key, the author's value, SEST's value, why)])
NAVY_KEYS = {
    "vessels/tcg_Istanbul_variants.ini": (
        "3857585294",
        "The game, its flag and MNO's world campaign call the nation Turkey. The class's next two "
        "ships, Izmir (F-516) and Izmit (F-517), were both on sea trials in 2026; 2027 is MNO's "
        "assumption for their entry into service.",
        [("General", "NumberOfVariants", "1", "3", "Izmir and Izmit beside Istanbul"),
         ("Default", "Nation", "Turkiye", "Turkey", "the game's key"),
         ("Variant1", "Nation", "Turkiye", "Turkey", "the game's key")]),
    "vessels/rsn_independence.ini": (
        "3855121987",
        "The file is the Formidable frigate's with one radar fewer. The class's search radar is the "
        "Thales NS100 (https://en.wikipedia.org/wiki/Independence-class_littoral_mission_vessel).",
        [("General", "Name", "Istanbul Class", "Independence Class", "another ship's name"),
         ("SensorSystem4", "SystemName", "Herakles", "eu_ns100", "the frigates' radar"),
         ("WeaponSystem1", "AssociatedSensors", "SensorSystem2,SensorSystem3,SensorSystem8",
          "SensorSystem4,SensorSystem5,SensorSystem6,SensorSystem12",
          "the gun was tied to the two navigation radars and the sonar, not to its directors"),
         ("WeaponSystem1", "FiringArcs", "40,-40", "-120,120",
          "a stern mount's arc on a bow gun: it could not fire ahead"),
         ("WeaponSystem1", "RestAngles", "180", "0", "the barrel rested over the bridge"),
         ("WeaponSystem2", "AssociatedSensors", "SensorSystem5,SensorSystem6,SensorSystem8",
          "SensorSystem4,SensorSystem5,SensorSystem6",
          "the Formidable's list, one place out: it left out the main radar and named the sonar")]),
    # Two units that borrowed a part of a Royal Navy mod its author has retired
    # ([OLD], out of MNO's required list in 1.2.14).
    "vessels/bra_type22b12.ini": (
        "3678767059",
        "Her search radar was defined only by the Workshop item Royal Navy Type 23 'Duke Class' "
        "Frigate [OLD] (3378409795), which MNO no longer requires. The game's own Broadsword, the "
        "class she was bought from, has the same radar under this name.",
        [("SensorSystem2", "SystemName", "Type968", "Type967_968", "the game's name for the radar")]),
    "aircraft/de_sea_lynx_mk88.ini": (
        "3455931957",
        "Its sonobuoy was defined only by the Workshop item Royal Navy Westland Lynx HAS.3 Kitbash "
        "[OLD] (3373356293), which MNO no longer requires. The Euromod's SSQ-904 is the same kind of "
        "passive buoy.",
        [("WeaponSystem1Empty", "Station5", "rn_jezebel|Sonobuoys", "rn_ssq-904|Sonobuoys", "the Euromod's buoy"),
         ("WeaponSystem1ASW", "Station5", "rn_jezebel|Sonobuoys", "rn_ssq-904|Sonobuoys", "the same"),
         ("WeaponSystem1AntiShip", "Station5", "rn_jezebel|Sonobuoys", "rn_ssq-904|Sonobuoys", "the same")]),
    # The J-16 of MNO's own Chinese air base (integration/own-units).
    "aircraft/plaaf_j-16.ini": (
        "3812111085",
        "The file places the bomb under the belly by KAB-1500CPositions, with a capital C, and the "
        "loadout asks for KAB-1500c, which nothing defines, so the bomb is not put where it belongs.",
        [("WeaponSystem1StrikePrecisionHeavy", "Station11", "plaaf_kab-1500kr|KAB-1500c",
          "plaaf_kab-1500kr|KAB-1500C", "the name the file defines")]),
}
# Variants a hull's file does not have, copied key for key from its [Variant1]
# but for the year: target -> [(section, ServiceDate)].
NAVY_VARIANTS = {"vessels/tcg_Istanbul_variants.ini": [("Variant2", "2027"), ("Variant3", "2027")]}
NAVY_STUB_SUFFIX = "_navy_SEST.ini"


def build_navy_stubs():
    """<kind>_overwrite/<uid>_navy_SEST.ini for NAVY_KEYS."""
    for kind in ("vessels", "aircraft"):
        (OUT / f"{kind}_overwrite").mkdir(parents=True, exist_ok=True)
        for stale in (OUT / f"{kind}_overwrite").glob(f"*{NAVY_STUB_SUFFIX}"):
            stale.unlink()
    made = []
    for rel, (mod, note, rows) in NAVY_KEYS.items():
        if top_provider(rel) != mod:
            drift.skip("SEST_Collection_Fixes", rel, f"{mod} is no longer the mod the game reads it from")
            continue
        sections = ini_sections(read(mod, rel).replace("\r\n", "\n"))
        bodies = {name: body for name, _head, body in sections}

        def value(section, key):
            m = re.search(rf"^[ \t]*{re.escape(key)}[ \t]*=([^\n]*)", bodies.get(section, ""), re.M)
            return re.split(r"//|#|;", m.group(1), maxsplit=1)[0].strip() if m else None

        keep, notes = {}, []
        for section, key, theirs, ours, why in rows:
            now = value(section, key)
            if now != theirs:
                drift.skip("SEST_Collection_Fixes", f"{rel} [{section}] {key}",
                           f"the author now has {now!r}, not {theirs!r}")
                continue
            keep.setdefault(section, []).append(f"{key}={ours}")
            notes.append(f"[{section}] {key}: {theirs} -> {ours}: {why}.")
        for section, year in NAVY_VARIANTS.get(rel, ()):
            if section in bodies or "General" not in keep:
                continue                    # the author has that ship now
            lines = [ln.split("//")[0].strip() for ln in bodies["Variant1"].splitlines()]
            keep[section] = ["Nation=Turkey" if ln.startswith("Nation=") else
                             f"ServiceDate={year}" if ln.startswith("ServiceDate=") else ln
                             for ln in lines if "=" in ln]
        if not keep:
            continue
        lines = [f"#!extend {rel}"]
        uid = Path(rel).stem
        for text in [f"SEST Collection Fixes - {uid}. {note}", *notes,
                     f"Every other key, the file and its credit stay {mod_title(mod)}'s."]:
            lines += textwrap.wrap(text, 76, initial_indent="# ", subsequent_indent="# ",
                                   break_on_hyphens=False, break_long_words=False)
        # In the file's order: the game lists variants as it first meets them.
        order = [n for n in bodies if n in keep] + [n for n in keep if n not in bodies]
        for section in order:
            lines += ["", f"[{section}]"] + keep[section]
        (OUT / f"{Path(rel).parts[0]}_overwrite" / f"{uid}{NAVY_STUB_SUFFIX}").write_text("\n".join(lines) + "\n", encoding="utf-8")
        made.append(uid)
    return made


# The game numbers every unit file and, for a warship with more than one
# loadout, each named loadout as a class of its own, 4,032 at most; over that
# it stops on the loading screen. On 1 January 2027 an update of Turkish Navy
# Mod took the full MNO list to 4,040. SEST Menu Background's CatalogGuard
# keeps a start under the limit, but Keel runs no mod code early after a start
# that did not finish, so a player already stuck needs room from data alone.
# These names give no ship another weapon, sensor or aircraft; a mission that
# names one still gets that look, since the ship's own file keeps its keys.
#   target -> (the name taken off the list, what it is)
CATALOG_ROOM = {
    **{f"vessels/{uid}.ini": ("NoGunners", "the same ship without the crew at its light guns")
       for uid in ("ger_ffg_f123_1994", "ger_ffg_f123_2007", "ger_ffg_f123_2012_MVP", "ger_ffg_f123_2015_essm",
                   "ger_ffg_f123_2025_mlu", "ger_ffg_f123_2030_mlu_high", "ger_fsg_k130_batch1_early",
                   "ger_fsg_k130_batch1_late", "ger_fsg_k130_batch2", "ger_fsg_k130_batch2_late")},
    **{f"vessels/{uid}.ini": ("Empty_deck", "the same ship without the models parked on deck")
       for uid in ("ae_cvl_dedalo", "ae_cvl_dedalo_late", "ae_cvl_principe_asturias", "ae_lhd_juan_carlos")},
    **{f"vessels/fra_cv_clemenceau_{age}.ini": ("Clemceau", "a misspelt Clemenceau, which no key and no variant uses")
       for age in ("60_low", "70_low", "60_deck_parkings", "70_deck_parkings")},
}
# U.S. Navy 2027's Arleigh Burkes offer each of their three weapon fits (AA, MST,
# ASW) a second time under the same name with "BF" behind it: the same ship
# flying a battle flag. Each of these names is one of the 4,032 classes, 75 in all.
# They are found by what they are, not by name, so a renamed fit is still
# caught; one that differs from its plain fit in anything but flags stays.
BATTLE_FLAG_MOD = "3606774881"
BATTLE_FLAG_SHIPS = tuple(f"vessels/usn_ddg_arleigh_{hull}_2027.ini" for hull in (
    "flt1_051", "flt1_052", "flt1_054", "flt1_062", "flt1_064", "flt2_072", "flt2_075",
    "flt2A_079", "flt2A_080", "flt2A_081", "flt2A_084", "flt2A_085", "flt2A_088", "flt2A_089",
    "flt2A_091", "flt2A_092", "flt2A_097", "flt2A_098", "flt2A_099", "flt2A_100", "flt2A_108",
    "flt2A_113", "flt2A_117", "flt2A_119", "flt3"))
CATALOG_STUB_SUFFIX = "_Catalog_SEST.ini"


def listed_loadouts(text):
    """The names on a ship's AvailableLoadouts, in the author's order."""
    listed = re.search(r"^[ \t]*AvailableLoadouts[ \t]*=([^\n/#;]*)", text, re.M)
    return [n.strip() for n in listed.group(1).split(",") if n.strip()] if listed else []


def loadout_keys(text, name):
    """{(section or "", key): value} of everything a ship's file sets for one
    loadout: its [<section><name>] sections and its <name>_<key> lines, with
    the name itself cut out so two loadouts can be compared."""
    out = {}
    section = ""
    for raw in text.replace("\ufeff", "").split("\n"):
        line = re.split(r"//|#", raw, maxsplit=1)[0].strip()
        if head := re.match(r"\[([^\]]+)\]", line):
            section = head.group(1).strip()
            if section.endswith(name) and section != name:
                out[(section[:-len(name)], "")] = ""
        elif "=" in line and not line.startswith(";"):
            key, value = (part.strip() for part in line.split("=", 1))
            if section.endswith(name) and section != name:
                out[(section[:-len(name)], key)] = value.replace(name, "<fit>")
            elif key.startswith(name + "_"):
                out[("", key[len(name) + 1:])] = value
            elif key != "AvailableLoadouts" and name in re.split(r"[\s,|]+", value):
                out[(section, key)] = "named here"
    return out


def battle_flag_twins(text):
    """(names to take off, names that must stay): every "<fit>BF" on the
    ship's list. It may go when <fit> is listed too and the two differ only in
    which Flag parts are hidden."""
    names = listed_loadouts(text)
    twins, kept = [], []
    for name in names:
        if not name.endswith("BF"):
            continue
        plain, flagged = loadout_keys(text, name[:-2]), loadout_keys(text, name)
        differs = {k for k in plain.keys() | flagged.keys() if plain.get(k) != flagged.get(k)}
        hidden = [{part.strip() for part in keys.get(("", "SubModelsToHide"), "").split(",") if part.strip()}
                  for keys in (plain, flagged)]
        same = (name[:-2] in names and flagged and differs <= {("", "SubModelsToHide")}
                and all(re.fullmatch(r"Flag\d*", part) for part in hidden[0] ^ hidden[1]))
        (twins if same else kept).append(name)
    return twins, kept


def build_catalog_room():
    """vessels_overwrite/<uid>_Catalog_SEST.ini: the author's AvailableLoadouts
    without the one name CATALOG_ROOM gives, or without the battle flag fits."""
    out_dir = OUT / "vessels_overwrite"
    out_dir.mkdir(parents=True, exist_ok=True)
    for stale in out_dir.glob(f"*{CATALOG_STUB_SUFFIX}"):
        stale.unlink()
    made = []

    def stub(rel, mod, names, gone, what):
        uid = Path(rel).stem
        names = [n for n in names if n not in gone]
        if "Default" not in names:          # the game falls back to this name
            names.insert(0, "Default")
        note = (f"SEST Collection Fixes - {uid}: {', '.join(gone)} ({what}) off {mod_title(mod)}'s loadout list, to keep the full "
                "mod list under the game's 4,032 unit classes. Every other key stays the author's.")
        lines = [f"#!extend {rel}"] + textwrap.wrap(note, 76, initial_indent="# ", subsequent_indent="# ",
                                                    break_on_hyphens=False)
        lines += ["", "[WeaponSystems]", f"AvailableLoadouts={','.join(names)}"]
        (out_dir / f"{uid}{CATALOG_STUB_SUFFIX}").write_text("\n".join(lines) + "\n", encoding="utf-8")
        made.append(uid)

    def author_text(rel):
        mod = top_provider(rel)
        return mod, "" if mod == "_vanilla/original" else read(mod, rel).replace("\r\n", "\n")

    for rel, (name, what) in CATALOG_ROOM.items():
        mod, text = author_text(rel)
        names = listed_loadouts(text)
        if name not in names:
            drift.skip("SEST_Collection_Fixes", Path(rel).stem, f"its author no longer lists the loadout {name}")
            continue
        stub(rel, mod, names, [name], what)
    for rel in BATTLE_FLAG_SHIPS:
        uid = Path(rel).stem
        mod, text = author_text(rel)
        twins, kept = battle_flag_twins(text) if mod == BATTLE_FLAG_MOD else ([], [])
        for name in kept:
            drift.skip("SEST_Collection_Fixes", uid, f"the loadout {name} now differs from its plain fit in more than flags")
        if twins:
            stub(rel, mod, listed_loadouts(text), twins, "the same weapons with a battle flag flying")
        elif not kept:
            drift.skip("SEST_Collection_Fixes", uid, "U.S. Navy 2027 no longer lists battle flag loadouts for it")
    return made


def build_no_reload():
    """Ballistic-missile launchers a supply ship cannot reload: the key is set
    to False, so MNO's reload-at-sea rule leaves them alone, here and in the
    game (common/unrep_rounds.NO_RELOAD)."""
    for rel, (sections, _what) in unrep_rounds.NO_RELOAD.items():
        top = top_provider(rel)
        for section in sections:
            if not re.search(rf"^\[{section}\]", read(top, rel), re.M):
                sys.exit(f"{rel}: no [{section}] in {top}'s copy - check unrep_rounds.NO_RELOAD")
        path = OUT / unrep_rounds.no_reload_path(rel)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(unrep_rounds.render_no_reload(rel), encoding="utf-8")
    return len(unrep_rounds.NO_RELOAD)


def build_russian_registrations():
    """vessels_overwrite/<uid>_variants_RU_SEST.ini for every hull in
    RU_REREGISTER and RU_BY_SECTION, and aircraft_overwrite/<uid>_squadrons_
    RU_SEST.ini for every aircraft in RU_AIRCRAFT: an #!extend stub with
    Nation=Russia on the sections each names (RU_REREGISTER: every section of
    the winning variants file that resolves to Soviet)."""
    hulls = set(RU_REREGISTER) | set(RU_BY_SECTION)
    for a, b, what in ((RU_REREGISTER, RU_BY_SECTION, "both every-section and by-section"),
                       (hulls, RU_LEFT_SOVIET, "both re-registered and left Soviet"),
                       (RU_AIRCRAFT, RU_AIRCRAFT_LEFT_SOVIET, "both re-registered and left "
                                                              "Soviet")):
        both = sorted(set(a) & set(b))
        if both:
            sys.exit(f"Russian registration: {', '.join(both)} {what}")
    for _kind, (_table, folder, suffix) in RU_KINDS.items():
        out_dir = OUT / folder
        out_dir.mkdir(parents=True, exist_ok=True)
        for stale in out_dir.glob(f"*{suffix}"):
            stale.unlink()
    extended, rostered = extended_by_mods(), stock_rostered()
    built = []
    for kind, uid, wanted, why, rest in ru_registrations():
        table = RU_KINDS[kind][0]
        stub = ru_stub(kind, uid, wanted, why, rest, extended, rostered)
        if stub is None:
            # The unit is gone from every mod: a registration stub would
            # extend nothing. Left out and reported, not a stop.
            drift.skip("SEST_Collection_Fixes", uid,
                       f"no mod ships {kind}/{uid}.ini or its {table} file any more "
                       "(Russian registration)")
            continue
        name, text, chosen = stub
        (OUT / RU_KINDS[kind][1] / name).write_text(text, encoding="utf-8")
        built.append((kind, f"{uid} ({len(chosen)})"))
    return built


# Land units whose variants file the game cannot use as its author wrote it.
#   uid -> (the variants the file holds, the nation key it writes, the game's
#           key, the year it enters service, why)
LAND_VARIANTS = {
    "ru_rs28_sarmat_silo": (1, "RU", "Russia", 2023,
                            "it has no [General] NumberOfVariants and no [Default], so the game lists no "
                            "variant (the after action report shows MISSING TEXT), and no game file has a "
                            "nation RU"),
}


def build_land_variants():
    """land_units_overwrite/<uid>_variants_RU_SEST.ini: the [General] and
    [Default] the game needs, and one Nation= per variant; the author's file
    is not copied."""
    out_dir = OUT / "land_units_overwrite"
    out_dir.mkdir(parents=True, exist_ok=True)
    for stale in out_dir.glob(f"*{RU_STUB_SUFFIX}"):
        stale.unlink()
    built = []
    for uid, (count, wrong, right, year, why) in LAND_VARIANTS.items():
        rel = f"land_units/{uid}_variants.ini"
        mod = top_provider(rel)
        if mod == "_vanilla/original":
            drift.skip("SEST_Collection_Fixes", uid, f"no mod ships {rel} any more (variants)")
            continue
        text = read(mod, rel).replace("\r\n", "\n")
        sections = [name for name, _head, _body in ini_sections(text)]
        if sections != [f"Variant{n}" for n in range(1, count + 1)] or any(
                section_nation(text, name) != wrong for name in sections):
            sys.exit(f"{uid}: {mod}'s {rel} has changed (sections {', '.join(sections)}) - re-check LAND_VARIANTS")
        note = (f"SEST Collection Fixes - {uid}: {mod_title(mod)} ({mod}). In its variants file {why}. "
                "Only the missing keys and Nation are set; the file stays the author's.")
        lines = [f"#!extend {rel}"] + textwrap.wrap(note, 76, initial_indent="# ", subsequent_indent="# ",
                                                    break_on_hyphens=False)
        lines += ["", "[General]", f"NumberOfVariants={count}"]
        for name in ["Default", *sections]:
            lines += ["", f"[{name}]", f"Nation={right}", f"ServiceDate={year}"]
        (out_dir / f"{uid}{RU_STUB_SUFFIX}").write_text("\n".join(lines) + "\n", encoding="utf-8")
        built.append(uid)
    return built


def read_file(p):
    return Path(p).read_text(encoding="utf-8-sig", errors="replace")


@functools.lru_cache(maxsize=None)
def combat_profiles_defined():
    """Every [section] name in a systems/ file of the game or any mod: the
    names a hull's SystemName can resolve to."""
    names = set()
    for f in list((MODS / "_vanilla" / "original" / "systems").glob("*.ini")) + list(MODS.glob("*/systems/*.ini")):
        names |= set(re.findall(r"^\[([^\]\n]+)\]", read_file(f), re.M))
    return names


def combat_profile_defined(name):
    return name in combat_profiles_defined() or name in combat.PROFILES


COMPOSED_CAL_30MM = """\
[General]
#30mm HE / HEI
Type=Projectile            // can be Projectile, Missile, Torpedo
TargetType=AAW             // can be AAW, ASuW, ASW
SecondaryTargetType=ASuW

Mass=4.5                               // in kg. Used for aircraft
AmmoPoints=4.5                         // For Supply System. Defines "price" of ammunition based on mass, volume, complexity and availability

DecalClass=GunImpacts      // referenced in effects/decals.ini

[Physics]
MuzzleVelocity=1109         // meter per second
MaxRange=4000              // in m
GravityFactor=4
CircularErrorProbable=12   // radius in meters at max range for shells to impact

[---------- Warhead Data ----------]
[WarheadData]
Power=0.85
ImpactSize=Tiny           // Impact size, can be small, medium, large, verylarge
Penetration=Minor         // can be minor, moderate, heavy, always
FuzeProximityDistance=25              // In meters
KillProbability=0.0002                // Chance to intercept missile. Relevant for Guns, irrelevant for CIWS

[---------- Mesh definitions----------]
[Models]
ResourcesFolder=weapons/shells/
ResourcesRoot=shell_small
ResourcesMesh=shell_small
ResourcesMaterial=shell_mat

[---------- Effects ----------]
[Particles]
TrailEffect=
HitShipExplosion=effects/Particle Emitters/impact_small_shell_multi
HitAirExplosionClass=SmallFlakExplosions
HitDefaultExplosion=effects/Particle Emitters/impact_small_shell
HitWaterSplashClass=TinyWaterSplashes
"""


if __name__ == "__main__":
    main()
    drift.write("SEST_Collection_Fixes")
