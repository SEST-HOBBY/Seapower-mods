#!/usr/bin/env python3
"""Check that every weapon can actually be EMPLOYED, not merely resolved.

preflight walks references: does the id exist in the file that wins. This
walks contracts: given the round that actually loads, can the mount carrying
it actually shoot it? Those are different questions, and the gap between them
is where HMAS Warramunga sat on her NSMs for a whole mission with every
reference resolving perfectly.

That bug had a shape worth generalising. usn_rgm_184a is
MidCourseCorrection=3 - datalink midcourse - so its launcher must draw a
guidance channel from an associated sensor. The Anzac's MK141 blocks were
cloned from a donor firing vanilla's Harpoon (MidCourseCorrection=0, no
channel needed) and only the Ammunition= line was swapped. Nothing dangled;
the weapon simply never fired.

Every check here was calibrated against the collection before being trusted,
because a checker that cries wolf gets ignored:

  MCC=3 (datalink)     370 of 371 launcher blocks associate a sensor
  MCC=1 (radio cmd)    675 of 684 do
  MCC=2 (wire guided)   12 of 88 do - the wire IS the guidance, so wire-
                        guided rounds are EXEMPT here. Vanilla's own
                        submarines fire them from sensor-less tubes.

The exceptions at MCC=1/3 are SAM TELs (vanilla's SA-4/SA-6/SA-10 take their
channel from a separate battery radar vehicle) and ASW standoff rounds fired
at a datum, so both are allowed for by ALLOW below rather than by weakening
the rule.

A SEST file that forks an upstream unit inherits that unit's defects with it.
SEST_Replenishment forks some three hundred modern hulls to add one line per
bare launcher, and more than a dozen of them arrive with a CIWS pointing at
a magazine the upstream file never wrote. Those are reported, not failed: a
finding on a SEST file that the same check also makes on an upstream copy of
the SAME file is upstream's, equally broken with or without the pack, and
failing it would leave dropping the fork as the only way back to green. A
finding upstream does not share is this repo's and still fails. Same rule,
same reason, as the inherited stores and systems in
tools/check_dependencies.py.

    python3 tools/check_weapon_employment.py [mission name]

Exits non-zero if a weapon cannot be employed. Advisories and inherited
findings print but pass.
"""
import re
import sys
from pathlib import Path
from collections import defaultdict

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "integration" / "mission-seeds"))
from refine_civ_traffic import file_stack, winning_file  # noqa: E402

INTEGRATION = ROOT / "integration"

UNIT_DIRS = ("aircraft", "vessels", "submarines", "land_units", "biologic")
MOUNT_KINDS = ("vessels", "submarines", "land_units")

# Findings verified benign, each with the evidence that settled it. Matching is
# by substring, so an entry pins one known case rather than muting a check.
ALLOW = {
    "usn_ssgn_virginia_blk5_vpm":
        "MCC=2 wire-guided rounds; vanilla submarines fire these from "
        "sensor-less tubes too (76 of 88 corpus-wide)",
    "ger_seaspider":
        "MCC=2 wire-guided anti-torpedo round, steered over its wire from the "
        "hull sonar picture",
    # A TUPLE key means every part must appear in the row. Keyed on the unit
    # and the specific dangling magazine rather than the pack path: the same
    # finding surfaces under SEST_Growler_NGJ_MALICE/aircraft or
    # SEST_Integration/aircraft depending on which copy is walked, and
    # "usn_ea-18g" also covers usn_ea-18g_2020. Naming the magazine keeps the
    # waiver pinned to this defect instead of blessing the airframe outright.
    ("usn_ea-18g", "WeaponMagazineM61"):
        "upstream's own file, and correct in effect: the real EA-18G deletes "
        "the M61 (its bay holds the ALQ-218 receiver), so a gun with no "
        "magazine is a gun that never fires. Re-confirmed in the 2026-09-20 "
        "export, where U.S. Navy 2027 commented the [WeaponMagazineM61] block "
        "out of usn_ea-18g while leaving the gun's AssociatedMagazine line - "
        "the packs copy that faithfully, and inventing a magazine here would "
        "arm a gun the real aircraft does not carry",
    ("wp_su-57 (3503594612/aircraft)", "|KH-58"):
        "the same case mismatch as plan_j-15d below, and settled the same way: "
        "the SEAD fit seats two wp_as-11 on |KH-58 while the file defines "
        "Kh-58Positions (lowercase h) in both of its hardpoint blocks. The "
        "seats differ by (0,0,0.001) and (0,-0.0025,0.015), so the worst case "
        "is a seat offset of about a centimetre on two rounds - not worth a "
        "whole-file override of a workshop aircraft. Surfaced by the SEST "
        "Banda vignettes, which field the Biak airfield this aircraft flies "
        "from; latent in every mission that does",
    ("plaaf_j-16 (3812111085/aircraft)", "|KAB-1500c"):
        "the same case mismatch, put right by SEST Collection Fixes' #!extend "
        "(NAVY_KEYS in its builder), which this check does not read; "
        "tools/tests/test_own_units.py holds it to that",
    "plan_j-15d (3486502935/aircraft)":
        "upstream writes |KH-31 against its own Kh-31Positions key - a case "
        "mismatch worth at most a ~17 cm seat offset on two YJ-91s; not worth "
        "overriding a 3000-line workshop aircraft file",
    # Keyed on the unit and the magazine, not the mod path: the Fujian mod's
    # file carried this, and since 3 Oct 2026 the PLAN Pack's own Fujian,
    # which outranks it, carries the same two magazines byte for byte.
    ("plan_cv_type_003", "WeaponMagazine_FQF2500"):
        "dead data: the FQF-2500 magazines hold Ammunition1_Count=0 of a round "
        "no mod ships (plan_f3200a), and no weapon system references them - in "
        "the Fujian mod's file and in the PLAN Pack's Fujian alike",
    ("ger_tornado_ids", "am_kb44"):
        "only in the AntiArmor and AntiRunway fits, which the German Tornado does "
        "not offer: own_aircraft.py leaves both out of its AvailableLoadouts",
    ("ger_tornado_ids", "am_stabo"):
        "only in the AntiArmor and AntiRunway fits, which the German Tornado does "
        "not offer: own_aircraft.py leaves both out of its AvailableLoadouts",
    "plan_z-9d (3775128499/aircraft) loadout 'Transport'":
        "a transport fit carries no weapons by design",
}


def allowed(row):
    """A string key must appear in the row; a TUPLE key needs every part.

    The tuple form keeps a waiver pinned to one unit AND one defect, so it
    cannot quietly grow into a blanket exemption for an airframe."""
    def hit(key):
        return all(k in row for k in key) if isinstance(key, tuple) else key in row

    return next((why for key, why in ALLOW.items() if hit(key)), None)


def txt(p):
    return Path(p).read_text(encoding="utf-8-sig", errors="replace")


_SECTION = re.compile(r"^\[([^\]]+)\][^\n]*\n", re.M)


def _sections(text):
    """-> (text before the first section, [(name, header line, body)])."""
    heads = list(_SECTION.finditer(text))
    out = [(m.group(1), m.group(0), text[m.end():(heads[i + 1].start() if i + 1 < len(heads)
                                                   else len(text))])
           for i, m in enumerate(heads)]
    return (text[:heads[0].start()] if heads else text), out


def unit_txt(f, depth=0):
    """A unit file as the game loads it: a file opening with '#!alias
    <folder>/<base>.ini' is its base with the file's own sections laid over
    it, key by key (U.S. Navy 2027's usn_p8_2027 since the 29 Nov 2026
    export: three loadouts over US Naval Aviation's usn_p-8a). A key the
    file writes replaces the base's line; a new key or section is added.
    Bases are followed four deep, as build_pack.chain_owners does.
    An own-flag aircraft (own_aircraft.py) gets its base's MNO patches written
    again beside it. The game reads a patch before the file, so they are laid
    over last."""
    t = txt(f)
    m = re.match(r"\s*#!alias[ \t]+(\S+)", t)
    base = winning_file(m.group(1)) if m and depth < 4 else None
    if not base:
        return t
    whole = laid_over(unit_txt(base, depth + 1), t)
    if ROOT / "integration" in Path(f).parents:
        for patch in sorted(Path(f).parents[1].glob(f"{Path(f).parent.name}_overwrite/{Path(f).stem}_SEST_*.ini")):
            whole = laid_over(whole, txt(patch))
    return whole


def laid_over(base, t):
    """The unit text `base` with the sections and keys of `t` over it."""
    head, merged = _sections(base.replace("\r\n", "\n"))
    index = {name: i for i, (name, _h, _b) in enumerate(merged)}
    for name, header, body in _sections(t.replace("\r\n", "\n"))[1]:
        if name not in index:
            # a base whose last line has no newline (am_tornado_ids_95) would
            # otherwise run into this section's header and hide it
            if merged and not merged[-1][2].endswith("\n"):
                merged[-1] = (*merged[-1][:2], merged[-1][2] + "\n")
            index[name] = len(merged)
            merged.append((name, header, body if body.endswith("\n") else body + "\n"))
            continue
        lines = merged[index[name]][2].split("\n")
        for line in body.split("\n"):
            k = re.match(r"\s*([^=#/;\s][^=]*?)\s*=", line)
            if not k:
                continue
            at = next((i for i, l in enumerate(lines)
                       if re.match(rf"\s*{re.escape(k.group(1))}\s*=", l)), None)
            if at is None:
                last = max((i for i, l in enumerate(lines) if l.strip()), default=-1)
                lines.insert(last + 1, line)
            else:
                lines[at] = line
        merged[index[name]] = (name, merged[index[name]][1], "\n".join(lines))
    return head + "".join(h + b for _n, h, b in merged)


_ammo = {}


def ammo(aid):
    """Guidance and launch keys of the round that actually loads."""
    if aid not in _ammo:
        f = winning_file(f"ammunition/{aid}.ini")
        d = None
        if f:
            t = txt(f)

            def g(k, cast=str):
                m = re.search(rf"^{k}=([^/\s]+)", t, re.M)
                try:
                    return cast(m.group(1)) if m else None
                except ValueError:
                    return None

            d = {"gt": g("GuidanceType", int), "mcc": g("MidCourseCorrection", int),
                 "minalt": g("MinLaunchAltitude", float),
                 "maxalt": g("MaxLaunchAltitude", float)}
        _ammo[aid] = d
    return _ammo[aid]


_sensors = None


def sensor_defs():
    """SystemName -> capabilities, from the merged systems/sensors.ini stack."""
    global _sensors
    if _sensors is None:
        order = [l.strip() for l in txt(ROOT / "data/load-order.tokens.txt").splitlines()
                 if l.strip() and not l.startswith("#")]
        files = []
        for tok in order:
            if tok.startswith("SEST_"):
                files += sorted(ROOT.glob(f"integration/*/{tok}/systems/sensors.ini"))
            else:
                p = ROOT / "mods-source" / tok / "systems" / "sensors.ini"
                if p.exists():
                    files.append(p)
        files.append(ROOT / "mods-source/_vanilla/original/systems/sensors.ini")
        out = {}
        for f in files:                     # highest first; first wins
            # [^\n]* after the bracket: a header may carry a comment, as
            # vanilla's own "[Recon_Camera] #Generic recon camera" does. A
            # header that had to end at "]" skipped every such sensor, and
            # Red Storm Arsenal writes "[Type_345] #HHQ-7 FCR" - so the HQ-7's
            # two-channel command radar read as no radar at all.
            for m in re.finditer(r"^\[([^\]]+)\][^\n]*\n(.*?)(?=^\[|\Z)", txt(f),
                                 re.S | re.M):
                name = m.group(1).strip()
                if name in out:
                    continue

                def g(k, body=m.group(2)):
                    mm = re.search(rf"^{k}=([^/\s]+)", body, re.M)
                    return mm.group(1).strip() if mm else None

                out[name] = {"mode": g("Mode"), "wch": g("WeaponChannels")}
        _sensors = out
    return _sensors


def channels(name):
    try:
        return float((sensor_defs().get(name) or {}).get("wch") or 0)
    except ValueError:
        return 0


def weapon_blocks(text):
    """[WeaponSystem<name>] -> (name, body). Names carry hyphens: StrikeGBU-12."""
    return [(m.group(1), m.group(2)) for m in
            re.finditer(r"^\[WeaponSystem([^\]]+)\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.S | re.M)]


def base_of(name):
    """'1StrikeGBU-12' -> '1'. Stations and seat groups live in the base block."""
    m = re.match(r"^(\d+)", name)
    return m.group(1) if m else name


def unit_sensors(text):
    out = {}
    for m in re.finditer(r"^\[SensorSystem(\d+)\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.S | re.M):
        sn = re.search(r"^SystemName=(.+)$", m.group(2), re.M)
        if sn:
            out[int(m.group(1))] = sn.group(1).strip()
    return out


def assoc_names(body, sensors):
    idx = []
    for m in re.finditer(r"^(?:AssociatedSensors|AssociatedSensor\d+)=(.+)$", body, re.M):
        idx += [int(x) for x in re.findall(r"SensorSystem(\d+)", m.group(1))]
    return [sensors.get(i) for i in idx if sensors.get(i)]


def mission_units(name):
    t = txt(ROOT / "integration" / "mission-seeds" / f"{name}.ini")
    queue = list(set(re.findall(r"^Type=(.+?)\s*$", t, re.M)) |
                 set(re.findall(r"^([a-z0-9_.\-]+)=Squadron\d+,\d+", t, re.M)))
    seen = set()
    while queue:                            # carriers and bases spawn air groups
        uid = queue.pop()
        if uid in seen:
            continue
        seen.add(uid)
        for kind in UNIT_DIRS:
            f = winning_file(f"{kind}/{uid}.ini")
            if f:
                queue += [s for s in re.findall(r"^([a-z0-9_.\-]+)=Squadron\d+,\d+",
                                                unit_txt(f), re.M) if s not in seen]
                break
    return seen


def scan(mission):
    """-> (failures, advisories, waived, inherited, checked)"""
    fail, note, waived, checked = defaultdict(list), defaultdict(list), [], 0
    inherited = defaultdict(list)

    targets = {}
    for uid in sorted(mission_units(mission)):
        for kind in UNIT_DIRS:
            f = winning_file(f"{kind}/{uid}.ini")
            if f:
                targets[(uid, kind)] = (f, True)
                break
    for pack in sorted((ROOT / "integration").glob("*/SEST_*")):
        if pack.parent.name == "dist":      # checked through its source packs
            continue
        for f in sorted(pack.rglob("*.ini")):
            if f.parent.name in UNIT_DIRS:
                targets.setdefault((f.stem, f.parent.name), (f, False))

    def record(bucket, check, row):
        why = allowed(row)
        if why:
            waived.append((row, why))
        else:
            bucket[check].append(row)

    for (uid, kind), (f, fielded) in sorted(targets.items()):
        where = f"{'MISSION' if fielded else 'sest'} {uid} ({f.parts[-3]}/{kind})"
        found, n = file_findings(f, kind, where)
        checked += n
        # What an upstream copy of this same file already fails, checked
        # under the same label so the rows compare as text. Only asked of a
        # file this repo ships; a workshop file has nothing above it to blame.
        theirs = set()
        if INTEGRATION in f.parents and any(b == "fail" for b, _, _ in found):
            for u in upstream_copies(kind, uid):
                theirs |= {(c, r) for b, c, r in file_findings(u, kind, where)[0]
                           if b == "fail"}
        for bucket, check, row in found:
            if bucket == "fail" and not allowed(row) and (check, row) in theirs:
                inherited[check].append(row)
            else:
                record(fail if bucket == "fail" else note, check, row)
    return fail, note, waived, inherited, checked


def upstream_copies(kind, uid):
    """Every workshop or vanilla copy of <kind>/<uid>.ini, without the SEST
    packs above them.

    All of them rather than the load-order winner alone, because a fork's
    source is not always the winner: SEST_Replenishment forks VANILLA for the
    nine auxiliaries RE-power also ships, deliberately, so the copy it
    inherited from sits below the one the game would otherwise load.
    """
    return [c for c in file_stack(f"{kind}/{uid}.ini") if INTEGRATION not in c.parents]


def file_findings(f, kind, where):
    """-> ([(bucket, check, row)], checked) for one unit file, bucket being
    "fail" or "note". Waivers are applied by the caller."""
    found, checked = [], 0
    fail, note = "fail", "note"

    def record(bucket, check, row):
        found.append((bucket, check, row))

    t = unit_txt(f)
    sensors = unit_sensors(t)
    blocks = weapon_blocks(t)
    by_name = dict(blocks)
    # (?=^\[|\Z): a magazine that is the LAST section in the file has no
    # following [ to close the match, so without the \Z alternative it is
    # invisible here and the weapon that points at it is reported as
    # pointing at nothing. jp_f-2a_late ends on [WeaponMagazineChaff] and
    # was flagged for a chaff magazine it plainly defines.
    mags = {m.group(1).lower(): (m.group(1), m.group(2)) for m in
            re.finditer(r"^\[WeaponMagazine([^\]]+)\][^\n]*\n(.*?)(?=^\[|\Z)", t,
                        re.S | re.M)}

    for wsname, body in blocks:
        am = re.search(r"^Ammunition=(\S+)", body, re.M)
        a = ammo(am.group(1).split("|")[0]) if am else None
        aid = am.group(1).split("|")[0] if am else ""
        names = assoc_names(body, sensors)
        checked += 1

        # midcourse guidance needs a channel; wire guidance (2) does not
        if a and a["mcc"] and a["mcc"] in (1, 3) and kind in MOUNT_KINDS:
            if not any(channels(n) > 0 for n in names):
                record(fail, "midcourse round with no guidance channel",
                       f"{where} WS{wsname} {aid} (MCC={a['mcc']}) -> "
                       f"{names or 'no associated sensor'}")

        # semi-active homing needs something lighting the target
        if a and a["gt"] == 2 and kind in MOUNT_KINDS:
            if not any((sensor_defs().get(n) or {}).get("mode") == "Illuminate"
                       and channels(n) > 0 for n in names):
                record(fail, "semi-active round with no illuminator",
                       f"{where} WS{wsname} {aid} -> {names or 'no associated sensor'}")

        for mm in re.finditer(r"^AssociatedMagazine=WeaponMagazine([^\s/]+)", body, re.M):
            entry = mags.get(mm.group(1).lower())
            mb = entry[1] if entry else None
            if mb is None:
                record(fail, "weapon points at a magazine the file never defines",
                       f"{where} WS{wsname} -> WeaponMagazine{mm.group(1)}")
            else:
                counts = [int(c) for c in re.findall(r"^Ammunition\d+_Count=(\d+)", mb, re.M)]
                if counts and sum(counts) == 0:
                    record(fail, "weapon wired to a magazine holding zero rounds",
                           f"{where} WS{wsname} -> WeaponMagazine{mm.group(1)}")

        # a seat group the block never defines: the MH-60R's |MK46 shape
        seats = body + by_name.get(base_of(wsname), "")
        for st in re.finditer(r"^Station\d+=[^\s|]+\|([^\s/#]+)", body, re.M):
            if not re.search(rf"^{re.escape(st.group(1))}Positions=", seats, re.M):
                record(fail, "store seated in a position group that is never defined",
                       f"{where} WS{wsname} |{st.group(1)}")

        # a loadout may not hang stores on a mount that has none
        if base_of(wsname) != wsname:
            bb = by_name.get(base_of(wsname), "")
            nst = re.search(r"^NumberOfStations=(\d+)", bb, re.M)
            if nst:
                over = sorted({int(x) for x in
                               re.findall(r"^Station(\d+)=[A-Za-z]", body, re.M)
                               if int(x) > int(nst.group(1))})
                if over:
                    record(fail, "loadout uses stations the mount does not have",
                           f"{where} WS{wsname} stations {over} > {nst.group(1)}")

        if re.search(r"^Type=Missile", body, re.M):
            nc = re.search(r"^NumberOfContainers=(\d+)", body, re.M)
            if nc and int(nc.group(1)) == 0:
                record(fail, "missile mount declares zero containers",
                       f"{where} WS{wsname}")

    for mname, mbody in mags.values():
        for k, v in re.findall(r"^(Ammunition\d+)=([^/\s]+)", mbody, re.M):
            checked += 1
            if not winning_file(f"ammunition/{v}.ini"):
                record(fail, "magazine holds a round no enabled mod defines",
                       f"{where} WeaponMagazine{mname} {k}={v}")

    # every selectable loadout should hang something
    av = re.search(r"^AvailableLoadouts=([^#\n]*)", t, re.M)
    if av:
        armed = any(re.search(r"^Station\d+=[A-Za-z]", b, re.M) for _, b in blocks)
        for key in [k.strip() for k in av.group(1).split(",") if k.strip()]:
            if key in ("Empty", "Ferry"):
                continue
            checked += 1
            if not any(n.endswith(key) for n in by_name):
                row = f"{where} loadout '{key}'"
                if armed:
                    record(fail, "selectable loadout has no weapon-system block", row)
                else:
                    record(note, "loadout with no block on an unarmed unit (cosmetic)", row)

    # a store the aircraft cannot release from the altitude it flies at.
    # Calibrated on the GBU-53, whose 9900-10100 ft window left an F-35C
    # cruising at 36000 exactly one usable rung.
    if kind == "aircraft":
        cru = re.search(r"^CruiseAltitude=(\d+)", t, re.M)
        alt = re.search(r"^Altitudes=([\d,\s]+)", t, re.M)
        band = [float(x) for x in alt.group(1).split(",") if x.strip()] if alt else []
        if cru:
            cruise, seen = float(cru.group(1)), set()
            for wsname, body in blocks:
                for st in re.finditer(r"^Station\d+=([A-Za-z][^\s|]*)", body, re.M):
                    sid = st.group(1)
                    a = ammo(sid)
                    if sid in seen or not a:
                        continue
                    if a["minalt"] is None and a["maxalt"] is None:
                        continue
                    lo = a["minalt"] or 0.0
                    hi = a["maxalt"] if a["maxalt"] is not None else 1e9
                    if lo <= cruise <= hi:
                        continue
                    seen.add(sid)
                    checked += 1
                    usable = [x for x in band if lo <= x <= hi]
                    row = (f"{where} {sid} releases {lo:.0f}-{hi:.0f} ft, "
                           f"cruise {cruise:.0f} ft, {len(usable)}/{len(band)} rungs usable")
                    record(fail if len(usable) <= 1 else note,
                           "store cannot be released from the altitude the aircraft flies"
                           if len(usable) <= 1 else
                           "store unusable from cruise altitude (lower rungs work)", row)
    return found, checked


def main():
    name = " ".join(sys.argv[1:]) or next(
        l.strip() for l in txt(ROOT / "data" / "active-mission.txt").splitlines()
        if l.strip() and not l.startswith("#"))
    print(f"mission: {name}\n")
    fail, note, waived, inherited, checked = scan(name)

    for check in sorted(note):
        rows = sorted(set(note[check]))
        print(f"advisory - {check} [{len(rows)}]")
        for r in rows[:8]:
            print(f"    {r}")
        if len(rows) > 8:
            print(f"    ... and {len(rows) - 8} more")
        print()

    if waived:
        print(f"waived as verified benign: {len(waived)} (see ALLOW in this file)\n")

    if inherited:
        rows = {r for rs in inherited.values() for r in rs}
        units = {r.split(" (")[0] for r in rows}
        print(f"inherited from upstream - reported, not failed: {len(rows)} finding(s) "
              f"on {len(units)} SEST file(s), each also made on an upstream copy of the "
              "same file")
        for check in sorted(inherited):
            rs = sorted(set(inherited[check]))
            print(f"  {check} [{len(rs)}]")
            for r in rs[:8]:
                print(f"    {r}")
            if len(rs) > 8:
                print(f"    ... and {len(rs) - 8} more")
        print()

    if not fail:
        print(f"checked {checked} weapon/loadout contract(s)\n")
        print("every weapon can be employed by the mount that carries it")
        return 0

    for check in sorted(fail):
        print(f"CANNOT EMPLOY - {check}:")
        for r in sorted(set(fail[check])):
            print(f"    {r}")
        print()
    print("A weapon here will silently never fire: every id resolves, but the "
          "mount cannot satisfy what the round needs. Wire the mount (see "
          "integration/ran-fleet/build_fleet.py for the NSM precedent), or "
          "override the round.")
    return 1


if __name__ == "__main__":
    sys.exit(main())
