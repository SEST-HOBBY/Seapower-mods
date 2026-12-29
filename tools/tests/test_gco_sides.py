"""The player's own Red and Blue in GCO (runtime/WorldSidesRules.cs) against the
campaign it works on: its table of nations, the bases on another nation's soil
and the middles of the sea regions."""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RULES = (ROOT / "integration/beta-feature-parity/runtime/WorldSidesRules.cs").read_text(encoding="utf-8")
PACK = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns"
WORLD = json.loads((PACK / "sest-world-regions-2028/campaign.json").read_text(encoding="utf-8-sig"))


def table(start, end):
    return RULES[RULES.index(start):RULES.index(end, RULES.index(start))]


class GcoSides(unittest.TestCase):
    def test_every_nation_has_a_place_in_the_code(self):
        order = re.findall(r'"(\w+)"', table("string[] Order", "};"))
        self.assertEqual(len(order), len(set(order)))
        self.assertEqual(set(order), {n for side in WORLD["sides"] for n in side["nations"]})

    def test_hosted_bases_are_american_and_their_hosts_are_nations(self):
        bases = {b["id"]: b for b in WORLD["bases"]}
        nations = {n for side in WORLD["sides"] for n in side["nations"]}
        hosts = re.findall(r'\["(\w+)"\] = "(\w+)"', table("Hosts = new", "};"))
        self.assertEqual(len(hosts), 13)
        for base, host in hosts:
            with self.subTest(base=base):
                self.assertEqual(bases[base]["nation"], "US")
                self.assertIn(host, nations)

    def test_the_seas_are_the_campaigns_seas(self):
        regions = json.loads((PACK / WORLD["seaRegions"]).read_text(encoding="utf-8-sig"))["regions"]
        seas = {k: (float(a), float(b)) for k, a, b in re.findall(r'\["(\w+)"\] = new\[\] \{ (-?[\d.]+), (-?[\d.]+) \}', table("Seas = new", "};"))}
        self.assertEqual(set(seas), {r["id"] for r in regions})
        for r in regions:
            lat, lon = seas[r["id"]]
            with self.subTest(sea=r["id"]):
                self.assertTrue(any(min(p[0] for p in a) <= lat <= max(p[0] for p in a) and min(p[1] for p in a) <= lon <= max(p[1] for p in a)
                                    for a in r["areas"]))


if __name__ == "__main__":
    unittest.main()
