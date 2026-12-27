"""GCO's amphibious ships carry troops and its depots' airlift can fly.

A player reported on 27 December 2026 that no amphibious ship lands troops and
no airlift can be ordered: ground.lift named two classes, and 51 of 53 depots
had no airfield. integration/world-sandbox/landings_airlift.py writes the
campaign's part; runtime/WorldLift.cs, tested in tests/WorldLiftTests.cs
against Dynamic Campaign Mod itself, finds the airfields.
"""
import json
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
    c["tankers"][L.TRANSPORTS["US"]] = 1.0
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

    def test_the_switch_ships_on(self):
        for ini in ("integration/runtime-fixes", "integration/campaign/SEST_Campaign/plugins", "integration/dist/SEST_Integration/plugins"):
            self.assertIn("WorldLift=1", (ROOT / ini / "sest_runtime.ini").read_text(encoding="utf-8").splitlines(), ini)


if __name__ == "__main__":
    unittest.main()
