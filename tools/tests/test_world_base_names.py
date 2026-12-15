"""World campaign base names stay inside what Sea Power can read.

Sea Power reads a city's Ports= and Airports= lines as comma-separated lists.
Dynamic Campaign Mod writes one city per base with "Port <base name>" or
"AB <base name>" on that line, so a base whose name holds a comma leaves its
port or airfield in no city. The game says so when the campaign loads
("WARNING: No city contains the port Port Ream Naval Base (Cambodia, PLA
support)", seen on game 0.9.3-261204b, 15 Dec 2026). Since then the builder
writes " - " for a comma and the validator refuses one.
"""
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = ROOT / "integration/world-sandbox"
VALIDATOR = HERE / "check_dynamic_campaign.py"
CAMPAIGNS = [
    HERE / "SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json",
    HERE / "SEST_World_Campaign/legacy_campaigns/sest-world-sandbox/campaign.json",
    ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json",
    ROOT / "integration/dist/SEST_Integration/legacy_campaigns/sest-world-sandbox/campaign.json",
]


class BaseNames(unittest.TestCase):
    def test_no_shipped_base_name_has_a_comma(self):
        for path in CAMPAIGNS:
            with self.subTest(campaign=str(path.relative_to(ROOT))):
                bases = json.loads(path.read_text(encoding="utf-8"))["bases"]
                bad = [(b["id"], b["name"]) for b in bases if "," in b["name"]]
                self.assertEqual(bad, [])

    def test_builder_writes_a_dash_for_a_comma(self):
        sys.path.insert(0, str(HERE))
        try:
            import build_dynamic_campaign as builder
        finally:
            sys.path.remove(str(HERE))
        self.assertEqual(builder.clean_name("Naha (JMSDF air station, Okinawa)"),
                         "Naha (JMSDF air station - Okinawa)")
        self.assertEqual(builder.clean_name("Base, Djibouti ,"), "Base - Djibouti")
        self.assertNotIn(",", builder.clean_name("a,b , c"))

    def test_validator_refuses_a_comma(self):
        source = CAMPAIGNS[0]
        campaign = json.loads(source.read_text(encoding="utf-8"))
        ream = next(b for b in campaign["bases"] if b["id"] == "home_chn_ream")
        ream["name"] = "Ream Naval Base (Cambodia, PLA support)"
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "campaign.json"
            path.write_text(json.dumps(campaign), encoding="utf-8")
            run = subprocess.run([sys.executable, str(VALIDATOR), str(path)],
                                 capture_output=True, text=True, cwd=ROOT)
        self.assertNotEqual(run.returncode, 0, run.stdout[-2000:])
        self.assertIn('base "home_chn_ream": the name can\'t have a comma', run.stdout)


if __name__ == "__main__":
    unittest.main()
