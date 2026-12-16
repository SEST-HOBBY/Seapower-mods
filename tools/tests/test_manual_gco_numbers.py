"""The player manual's GCO figures are the shipped campaign's.

docs/mno/manual/MNO-MANUAL.md is written by hand. Its GCO table, the two sides'
nation counts and the command-stage table said what the campaign held when
they were written; the buy list then moved with author updates (1,668 in the
manual against 1,676 shipped by 15 Dec 2026) and nothing noticed. This holds
each figure to integration/dist's campaign.json, so a rebuild that moves one
fails here and the manual is updated with it.
"""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MANUAL = ROOT / "docs/mno/manual/MNO-MANUAL.md"
GCO = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028/campaign.json"


def section(text, heading):
    start = text.index(heading)
    end = text.find("\n### ", start + len(heading))
    return text[start:end if end >= 0 else len(text)]


def row(text, label):
    found = re.findall(r"^\| " + re.escape(label) + r" \| ([^|]+) \|$", text, re.M)
    if len(found) != 1:
        raise AssertionError(f"one table row '{label}' expected, found {len(found)}")
    return found[0].strip()


def number(cell):
    return int(re.match(r"[\d,]+", cell).group(0).replace(",", ""))


class ManualGcoNumbers(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.gco = section(MANUAL.read_text(encoding="utf-8"), "### 4.1 Global Command Operations (GCO)")
        cls.campaign = json.loads(GCO.read_text(encoding="utf-8"))

    def test_contents_table(self):
        c = self.campaign
        expected = {
            "Bases": len(c["bases"]),
            "Force groups": len(c["forces"]),
            "Patrol routes": len(c["patrols"]),
            "Recruitment (shipyard) entries": len(c["catalogue"]),
            "Career starts": len(c["careerStarts"]["starts"]),
            "Fleets": len(c["fleets"]),
        }
        for label, value in expected.items():
            with self.subTest(row=label):
                self.assertEqual(number(row(self.gco, label)), value)
        fleets = row(self.gco, "Fleets")
        for side in ("blue", "red"):
            n = sum(1 for f in c["fleets"] if f["side"] == side)
            self.assertIn(f"{n} {side.capitalize()}", fleets)

    def test_command_stages(self):
        ranks = self.campaign["ranks"]
        self.assertEqual(ranks["blue"], ranks["red"], "the manual gives one table for both sides")
        self.assertEqual(number(row(self.gco, "Command stages")), len(ranks["blue"]))
        for stage, rank in enumerate(ranks["blue"], 1):
            with self.subTest(stage=stage):
                self.assertIn(f"| {stage} | {rank['name']} | {rank['renown']:,} |", self.gco)

    def test_sides(self):
        for side in self.campaign["sides"]:
            with self.subTest(side=side["id"]):
                self.assertIn(f'"{side["name"]}"', self.gco)
                if side["id"] == "blue":
                    self.assertIn(f"({len(side['nations'])} nations", self.gco)


FLANK = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-gco-northern-flank-2028/campaign.json"


class ManualNorthernFlankNumbers(unittest.TestCase):
    """Section 4.2's table, held to the cut build_northern_flank.py writes."""

    @classmethod
    def setUpClass(cls):
        cls.text = section(MANUAL.read_text(encoding="utf-8"), "### 4.2 GCO: Northern Flank 2028")
        cls.campaign = json.loads(FLANK.read_text(encoding="utf-8"))
        cls.regions = json.loads((FLANK.parent.parent / cls.campaign["seaRegions"]).read_text(encoding="utf-8"))["regions"]

    def test_contents_table(self):
        c = self.campaign
        expected = {
            "Bases": len(c["bases"]),
            "Force groups": len(c["forces"]),
            "Patrol routes": len(c["patrols"]),
            "Sea regions": len(self.regions),
            "Fleets": len(c["fleets"]),
            "Career starts": len(c["careerStarts"]["starts"]),
        }
        for label, value in expected.items():
            with self.subTest(row=label):
                self.assertEqual(number(row(self.text, label)), value)
        gco = {json.dumps(f, sort_keys=True) for f in json.loads(GCO.read_text(encoding="utf-8"))["forces"]}
        kept = sum(1 for f in c["forces"] if json.dumps(f, sort_keys=True) in gco)
        self.assertIn(f"GCO's {kept} inside the area, plus a US carrier strike group", row(self.text, "Force groups"))
        self.assertEqual(len(c["forces"]) - kept, 1)
        for region in self.regions:
            with self.subTest(region=region["id"]):
                self.assertIn(region["name"], row(self.text, "Sea regions"))


ROUTE = ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-gco-northern-sea-route-2028/campaign.json"


class ManualNorthernSeaRouteNumbers(unittest.TestCase):
    """Section 4.3's table, held to the cut build_northern_sea_route.py writes."""

    @classmethod
    def setUpClass(cls):
        cls.text = section(MANUAL.read_text(encoding="utf-8"), "### 4.3 GCO: Northern Sea Route 2028")
        cls.campaign = json.loads(ROUTE.read_text(encoding="utf-8"))
        cls.regions = json.loads((ROUTE.parent.parent / cls.campaign["seaRegions"]).read_text(encoding="utf-8"))["regions"]

    def test_contents_table(self):
        c = self.campaign
        expected = {
            "Bases": len(c["bases"]),
            "Force groups": len(c["forces"]),
            "Patrol routes": len(c["patrols"]),
            "Sea regions": len(self.regions),
            "Fleets": len(c["fleets"]),
            "Career starts": len(c["careerStarts"]["starts"]),
        }
        for label, value in expected.items():
            with self.subTest(row=label):
                self.assertEqual(number(row(self.text, label)), value)
        world = json.loads(GCO.read_text(encoding="utf-8"))
        gco_bases = {b["id"] for b in world["bases"]}
        kept_bases = sum(1 for b in c["bases"] if b["id"] in gco_bases)
        self.assertIn(f"GCO's {kept_bases} on the Kola and at Evenes, plus {len(c['bases']) - kept_bases} Arctic bases",
                      row(self.text, "Bases"))
        gco = {json.dumps(f, sort_keys=True) for f in world["forces"]}
        kept = sum(1 for f in c["forces"] if json.dumps(f, sort_keys=True) in gco)
        self.assertIn(f"GCO's {kept} inside the area, plus {len(c['forces']) - kept} for the Arctic bases",
                      row(self.text, "Force groups"))
        for region in self.regions:
            with self.subTest(region=region["id"]):
                self.assertIn(region["name"], row(self.text, "Sea regions"))
        self.assertEqual(len(c["traffic"]["lanes"]), 12)
        self.assertIn("Twelve shipping lanes", self.text)


if __name__ == "__main__":
    unittest.main()
