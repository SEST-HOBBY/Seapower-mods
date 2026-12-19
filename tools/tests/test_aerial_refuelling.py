"""SEST Aerial Refuelling: tankers must be able to tank, and receivers must receive, as the game assembles them.

integration/aerial-refuelling/build_pack.py writes one `#!extend` stub per
aircraft from tankers.py and receivers.tsv. These read every tanker and
receiver the way the game assembles it, INCLUDING the committed pack output,
so they fail when an author update or another layer takes a value away (a
tanker loses its fuel, a hose point or its moving boom; a receiver loses its
system), or when the committed pack drifts from its inputs.
"""
import csv
import importlib.util
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "aerial-refuelling"
sys.path.insert(0, str(ROOT / "integration"))

from common.effective_ini import effective, header_directives  # noqa: E402

# Several packs name their builder build_pack.py; load this one under its own name.
_spec = importlib.util.spec_from_file_location("aerial_refuelling_build_pack", PACK / "build_pack.py")
build_pack = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(build_pack)
tankers = build_pack.tankers

OUT = build_pack.OUT
SECTION = re.compile(r"^\[(.+)\]\s*$")
SYSTEMS = ("Boom", "ProbeAndDrogue", "Wingtip")


def stub_values(path):
    out, sec = [], None
    for line in path.read_text(encoding="utf-8").splitlines():
        m = SECTION.match(line)
        if m:
            sec = m.group(1)
        elif sec and "=" in line and not line.startswith("#"):
            k, v = line.split("=", 1)
            out.append((sec, k.strip(), v.strip()))
    return out


def stubs():
    return sorted(OUT.glob("aircraft_overwrite/*.ini"))


def unit_of(p):
    return p.name[:-len(build_pack.SUFFIX + ".ini")]


def systems_in(text):
    return {x.strip() for x in (text or "").split(",") if x.strip() and x.strip() != "None"}


def offered(e):
    """{tanker section: [systems]} as the game reads them, per loadout section."""
    out = {}
    for s in e.order:
        if s.startswith("AerialRefueling") and e.get(s, "TankerSystems"):
            out[s] = sorted(systems_in(e.get(s, "TankerSystems")))
    return out


def value(e, sec, key):
    """A key of an [AerialRefueling<Loadout>] section, falling back to [AerialRefueling]."""
    v = e.get(sec, key)
    return v if v is not None else e.get("AerialRefueling", key)


class AerialRefuelling(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.eff = {}

    def e(self, unit):
        if unit not in self.eff:
            self.eff[unit] = effective(f"aircraft/{unit}.ini")
        return self.eff[unit]

    def test_every_stub_extends_an_aircraft_that_still_loads(self):
        bad = []
        for p in stubs():
            targets = [t for kind, ts in header_directives(p) if kind == "extend" for t in ts]
            want = f"aircraft/{unit_of(p)}.ini"
            if targets != [want]:
                bad.append(f"{p.name}: extends {targets}, expected [{want}]")
            elif effective(want, exclude=(OUT,)) is None:
                bad.append(f"{p.name}: no layer ships {want} any more")
        self.assertEqual(bad, [], "rebuild integration/aerial-refuelling (build_all)")

    def test_every_value_the_pack_sets_is_what_the_game_reads(self):
        lost = []
        for p in stubs():
            e = self.e(unit_of(p))
            for sec, key, v in stub_values(p):
                got = e.get(sec, key)
                if (got or "").strip() != v:
                    lost.append(f"{unit_of(p)} [{sec}] {key}: pack sets {v}, game reads {got} from {e.set_by(sec, key)}")
        self.assertEqual(lost, [], "another layer now sets these keys first")

    def test_every_value_gives_its_reason_and_source(self):
        bare = []
        for p in stubs():
            text = p.read_text(encoding="utf-8")
            for sec, key, _v in stub_values(p):
                m = re.search(rf"^# \[{re.escape(sec)}\] {re.escape(key)}: .* -> .*\n#   Source: \S", text, re.M)
                if not m:
                    bare.append(f"{p.name} [{sec}] {key}")
        self.assertEqual(bare, [], "each key the pack sets needs its reason and source")

    def test_every_tanker_offers_fuel_at_a_rate_from_where_its_model_has_the_hose(self):
        bad = []
        for unit in tankers.TANKERS:
            e = self.e(unit)
            if e is None:
                bad.append(f"{unit}: no longer ships")
                continue
            supply = build_pack.supply_sections(e)
            if not supply:
                bad.append(f"{unit}: no RefuelSystem supply block")
            for sec, prefix in supply:
                own = (e.get(sec, prefix + "UseLoadoutFuelAsCargo") or "").lower() == "true"
                reserve = float(e.get(sec, prefix + "RecoveryFuelReserve") or 0)
                cargo = float(e.get(sec, prefix + "FuelCapacity") or 0)
                max_fuel = float(re.findall(r"\d+(?:\.\d+)?", e.get("Performance", "MaxFuel") or "0")[0])
                if own and not (0 < reserve < max_fuel) and not unit.startswith("usn_fa"):
                    bad.append(f"{unit} [{sec}]: own fuel with reserve {reserve:g} of {max_fuel:g} kg gives nothing")
                if not own and cargo <= 0:
                    bad.append(f"{unit} [{sec}]: no fuel to give")
            sections = offered(e)
            if not sections:
                bad.append(f"{unit}: offers no refuelling system")
            for sec, systems in sections.items():
                for system in systems:
                    if system not in SYSTEMS:
                        bad.append(f"{unit} [{sec}]: unknown system {system}")
                        continue
                    off = value(e, sec, f"{system}Offset")
                    if off is not None and tankers.vec(off) is None:
                        bad.append(f"{unit} [{sec}]: {system}Offset '{off}' is not one x,y,z")
                if "ProbeAndDrogue" in systems and not unit.startswith("usn_fa") \
                        and (unit, "ProbeAndDrogue") not in tankers.EXEMPT:
                    attach = [tankers.vec(value(e, sec, f"ProbeAndDrogueAttachPoint{'' if i == 0 else i + 1}"))
                              for i in range(4)]
                    exits = [tankers.vec(value(e, sec, f"ProbeAndDrogueHoseExit{'' if i == 0 else i + 1}"))
                             for i in range(4)]
                    attach = [a for a in attach if a]
                    if not attach:
                        bad.append(f"{unit} [{sec}]: no drogue attach point (basket hangs at a generic offset)")
                    for i, a in enumerate(attach):
                        x = exits[i] if i < len(exits) else None
                        if x and not (a[2] < x[2] and a[1] < x[1]):
                            bad.append(f"{unit} [{sec}]: basket {i + 1} {a} is not behind and below its hose exit {x}")
                    if not value(e, sec, "ProbeAndDrogueTransferRate") \
                            and (unit, "ProbeAndDrogueTransferRate") not in tankers.EXEMPT:
                        bad.append(f"{unit} [{sec}]: no drogue transfer rate")
                if "Boom" in systems:
                    if not value(e, sec, "BoomTransferRate"):
                        bad.append(f"{unit} [{sec}]: no boom transfer rate")
        self.assertEqual(bad, [], "a tanker lost its fuel, system, rate or hose points; see tankers.py")

    def test_modelled_booms_are_the_submodels_the_game_animates(self):
        bad = []
        for unit, (old, ext, tip) in tankers.RENAMES.items():
            e = self.e(unit)
            listed = [v.strip() for v in (e.data.get("Submodels") or {}).values()]
            if "Boom" not in listed:
                bad.append(f"{unit}: no Boom submodel (the boom will not move)")
                continue
            if old in listed:
                bad.append(f"{unit}: still lists {old} beside Boom (two booms drawn)")
            if not e.get("Boom", "Mesh"):
                bad.append(f"{unit}: [Boom] has no mesh")
            if ext and ((e.get("Boom_Extension", "Parent") or "").strip() != "Boom" or ext in listed):
                bad.append(f"{unit}: Boom_Extension is not the boom's telescope")
            if tip and ((e.get(build_pack.BOOM_AXIS, "Parent") or "").strip() != "Boom"
                        or build_pack.BOOM_AXIS not in listed):
                bad.append(f"{unit}: no Boom_Axis child at the boom tip")
            if "Boom" not in offered(e).get("AerialRefueling", []) and not any(
                    "Boom" in s for s in offered(e).values()):
                bad.append(f"{unit}: models a boom but does not offer one")
            hinge = tankers.submodel_pos(e, "Boom")
            attach = tankers.vec(e.get("AerialRefueling", "BoomAttachPoint"))
            if not attach or not (attach[1] < hinge[1] and attach[2] < hinge[2]):
                bad.append(f"{unit}: boom contact {attach} is not below and behind the hinge {hinge}")
        self.assertEqual(bad, [], "rebuild integration/aerial-refuelling")

    def test_every_listed_receiver_receives_as_listed(self):
        with build_pack.RECEIVERS.open(encoding="utf-8", newline="") as fh:
            rows = list(csv.DictReader(fh, delimiter="\t"))
        bad = []
        real = {n.lower(): n for n in build_pack.all_aircraft()}
        for r in rows:
            e = self.e(real.get(r["unit"].lower(), r["unit"]))
            if e is None:
                bad.append(f"{r['unit']}: no longer ships")
                continue
            want = systems_in(r["systems"])
            for s in [x for x in e.order if x.startswith("AerialRefueling")] or ["AerialRefueling"]:
                got = systems_in(value(e, s, "ReceiverSystems"))
                if got != want:
                    bad.append(f"{r['unit']} [{s}]: receives {sorted(got)}, receivers.tsv says {sorted(want)}")
        self.assertEqual(bad, [], "receivers.tsv and the game disagree; rebuild or fix the row")

    def test_boom_fighters_take_fuel_at_a_fighters_rate(self):
        if not build_pack.FIGHTER_RECEIVE_CAP:
            self.skipTest("receive cap switched off")
        bad = []
        for unit in build_pack.all_aircraft():
            e = self.e(unit)
            if e is None:
                continue
            got = set()
            for s in e.order:
                if s.startswith("AerialRefueling"):
                    got |= systems_in(e.get(s, "ReceiverSystems"))
            if "Boom" not in got:
                continue
            nums = re.findall(r"\d+(?:\.\d+)?", e.get("Performance", "EmptyMass") or "")
            if not nums or float(nums[0]) >= build_pack.FIGHTER_EMPTY_MASS_KG:
                continue
            if not any(e.get(s, "MaxReceiveRate") for s in e.order if s.startswith("AerialRefueling")):
                bad.append(unit)
        self.assertEqual(bad, [], "boom receivers without a receive cap: rebuild integration/aerial-refuelling")


if __name__ == "__main__":
    unittest.main()
