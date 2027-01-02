"""GCO's amphibious ships carry troops and its depots' airlift can fly.

A player reported on 27 December 2026 that no amphibious ship lands troops and
no airlift can be ordered: ground.lift named two classes, and 51 of 53 depots
had no airfield. integration/world-sandbox/landings_airlift.py writes the
campaign's part; runtime/WorldLift.cs, tested in tests/WorldLiftTests.cs
against Dynamic Campaign Mod itself, finds the airfields. Which aircraft and
ships each nation sends is there and in the Runtime (WorldAirlifters.cs,
WorldSealift.cs, tests/WorldAirliftersTests.cs): here the two are compared.
"""
import json
import re
import subprocess
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
CAMPAIGN = HERE / "SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json"

# Runs in its own interpreter: landings_airlift puts integration/campaign on
# sys.path and imports build_pack by bare name, as the builders do.
SCRIPT = r"""
import copy, json, sys
from pathlib import Path
sys.path.insert(0, sys.argv[1])
import landings_airlift as L
campaign = json.loads(Path(sys.argv[2]).read_text(encoding="utf-8"))
def refused(change):
    c = copy.deepcopy(campaign)
    change(c)
    try:
        L.apply(c)
    except ValueError as ex:
        return str(ex)
def buy(unit):
    return lambda c: c["catalogue"].append({"unit": unit, "side": "red"})
def tanker(c):
    c["tankers"]["usmc_kc-130t"] = 1.0
def gone(c):
    c["catalogue"] = [e for e in c["catalogue"] if e["unit"] != "usn_lst_newport"]
print(json.dumps({
    "same": L.apply(copy.deepcopy(campaign)) == campaign,
    "lift": {u: n for u, (n, _) in L.LIFT.items()},
    "both": sorted(set(L.LIFT) & set(L.NO_TROOPS)),
    "landing": sorted(u for u in L.ships(campaign) if L.says_landing(u)),
    "none": sorted(L.NO_TROOPS),
    "aircraft": {u: L.bp.winning(f"aircraft/{u}.ini") is not None for u in set(campaign["convoys"]["airlifts"].values())},
    "flights": L.FLIGHTS,
    "fleets": L.FLEETS,
    "loads": {u: t for u, (t, _) in L.LOADS.items()},
    "sealift": L.SEALIFT,
    "new": refused(buy("wp_bdk_new_class")),
    "gone": refused(gone),
    "tanker": refused(tanker),
}))
"""


class LandingsAirliftTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        run = subprocess.run([sys.executable, "-c", SCRIPT, str(HERE), str(CAMPAIGN)], capture_output=True, text=True, cwd=ROOT)
        assert run.returncode == 0, run.stderr[-2000:]
        cls.got = json.loads(run.stdout)
        cls.campaign = json.loads(CAMPAIGN.read_text(encoding="utf-8"))

    def test_the_committed_campaign_is_this_layers(self):
        self.assertTrue(self.got["same"], "run integration/world-sandbox/build_regions.py")

    def test_every_amphibious_ship_has_troops_or_a_reason(self):
        lift = self.campaign["ground"]["lift"]
        self.assertEqual(lift, self.got["lift"])
        self.assertEqual(self.got["both"], [])
        self.assertEqual(sorted(set(self.got["landing"]) - set(lift) - set(self.got["none"])), [])
        self.assertTrue(all(1 <= n <= 3 for n in lift.values()))
        afloat = {u.split()[0] for f in self.campaign["forces"] for u in f["units"]}
        self.assertGreaterEqual(len(afloat & set(lift)), 11)
        self.assertIn("ae_lhd_juan_carlos", afloat & set(lift))
        self.assertIn("wp_bdk_ropucha", afloat & set(lift))

    def test_a_new_ship_or_a_lost_one_stops_the_build(self):
        self.assertIn("wp_bdk_new_class", self.got["new"])
        self.assertIn("usn_lst_newport", self.got["gone"])

    def test_transports(self):
        self.assertTrue(all(self.got["aircraft"].values()), self.got["aircraft"])
        self.assertIn("usmc_kc-130t", self.got["tanker"])
        airlifts = self.campaign["convoys"]["airlifts"]
        self.assertFalse(set(airlifts.values()) & set(self.campaign["tankers"]), "DCM would fold the tanker squadrons away")
        self.assertEqual(airlifts["Iran"], "ir_il-76md")
        self.assertEqual({b["airlifts"] for b in self.campaign["bases"] if b.get("airlifts")}, {self.got["flights"]})

    def table(self, file, name):
        """A dictionary of the Runtime's source: its C# constants resolved, a list or a number per key."""
        text = (ROOT / "integration/beta-feature-parity/runtime" / file).read_text(encoding="utf-8")
        const = dict(re.findall(r'(\w+) = "([^"]+)"', " ".join(re.findall(r"const string ([^;]+);", text))))
        others = re.search(r"string\[\] Others = \{([^}]*)\}", text)
        body = re.search(rf"> {name} = new Dictionary.*?\n    \{{\n(.*?)\n    \}};", text, re.S)[1]
        plain = lambda token: token.strip().strip('"') if token.strip().startswith('"') else const[token.strip()]  # noqa: E731
        rows = {plain(key): value for key, value in re.findall(r'\[("?[\w.-]+"?)\] = (new\[\] \{[^}]*\}|[\d.]+|"[^"]*")', body)}
        rows = {key: [plain(u) for u in value[value.index("{") + 1:-1].split(",")] if "{" in value else value.strip('"')
                for key, value in rows.items()}
        if others:
            rows[""] = [plain(u) for u in others[1].split(",")]
        return rows

    def test_the_runtime_sends_the_same_aircraft_and_ships(self):
        fleets = self.table("AirliftTypes.cs", "Fleets")
        self.assertEqual(fleets, self.got["fleets"])
        self.assertEqual(set(fleets), set(self.campaign["convoys"]["airlifts"]))
        self.assertEqual({n: f[0] for n, f in fleets.items()}, self.campaign["convoys"]["airlifts"])
        loads = {u: float(t) for u, t in self.table("AirliftTypes.cs", "Loads").items()}
        self.assertEqual(loads, self.got["loads"])
        flown = {u for f in fleets.values() for u in f}
        self.assertLessEqual(set(loads), flown)
        # DCM's 15 t is right for a C-130 and for nothing else here.
        self.assertTrue(all("c-130" in u for u in flown - set(loads)), flown - set(loads))
        names = self.table("AirliftTypes.cs", "Names")
        self.assertEqual(set(names), {u for u in flown if re.match(r"civ_[ab]\d", u)})
        self.assertLessEqual(flown, set(self.campaign["values"]))
        self.assertEqual(self.table("WorldSealift.cs", "Ships"), self.got["sealift"])

    def test_ground_missions_fly_in_the_nations_own_aircraft(self):
        text = (ROOT / "integration/ground-war/core/GroundRules.cs").read_text(encoding="utf-8")
        said = {n: name for name, _, nations in re.findall(r'\("([\w-]+)", (\d+), "([^"]+)"\)', text) for n in nations.split()}
        kind = lambda u: next(k for k, sign in (("C-17As", "c-17"), ("Y-20s", "y-20"), ("A400Ms", "a400m"), ("Il-76s", "il-76"), ("C-130s", "c-130")) if sign in u)  # noqa: E731
        order = ["C-17As", "Y-20s", "Il-76s", "A400Ms", "C-130s"]
        for nation, fleet in self.got["fleets"].items():
            best = min((kind(u) for u in fleet if not u.startswith("civ_")), key=order.index)
            self.assertEqual(said.get(nation, "C-130s"), best, nation)

    def test_the_switch_ships_on(self):
        for ini in ("integration/runtime-fixes", "integration/campaign/SEST_Campaign/plugins", "integration/dist/SEST_Integration/plugins"):
            lines = (ROOT / ini / "sest_runtime.ini").read_text(encoding="utf-8").splitlines()
            self.assertIn("WorldLift=1", lines, ini)
            self.assertIn("WorldTransports=1", lines, ini)


if __name__ == "__main__":
    unittest.main()
