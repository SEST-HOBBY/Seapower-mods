import hashlib
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "docs/releases/1.2.3"))
import campaigns
sys.path.pop(0)


class CampaignTests(unittest.TestCase):
    """MNO 1.2.3's GCO campaigns: the published 1.2.2 ones without units the default build lacks."""

    def setUp(self):
        self.rules = campaigns.recipe()
        manifest = json.loads((ROOT / "docs/releases/1.2.2/update.json").read_bytes())
        self.published = {x["path"]: x["sha256"] for x in manifest["files"]}

    def test_every_published_gco_campaign_is_covered(self):
        expected = {name for name in self.published if name.endswith("/campaign.json")}
        self.assertEqual(set(self.rules["campaigns"]), expected)
        self.assertEqual(len(expected), 3)

    def test_the_base_is_the_published_122_file(self):
        for name, entry in self.rules["campaigns"].items():
            with self.subTest(campaign=name):
                self.assertEqual(entry["base"], self.published[name])
                self.assertEqual(hashlib.sha256((campaigns.BASE / name).read_bytes()).hexdigest(), entry["base"])

    def test_only_the_dropped_units_change(self):
        drop = set(self.rules["drop_units"])
        self.assertIn("usaf_e-3c", drop)
        for name, entry in self.rules["campaigns"].items():
            with self.subTest(campaign=name):
                data = campaigns.build(name)
                self.assertEqual(hashlib.sha256(data).hexdigest(), entry["sha256"])
                before = json.loads((campaigns.BASE / name).read_bytes())
                after = json.loads(data)
                self.assertEqual(data, json.dumps(after, indent=2).encode())
                self.assertEqual([e for e in before["catalogue"] if e["unit"] not in drop], after["catalogue"])
                self.assertEqual(len(before["catalogue"]) - len(after["catalogue"]), len(drop))
                self.assertEqual({k: v for k, v in before["values"].items() if k not in drop}, after["values"])
                self.assertEqual(list(after["values"]), [k for k in before["values"] if k not in drop])
                for key in before:
                    if key not in ("catalogue", "values"):
                        self.assertEqual(before[key], after[key], key)
                self.assertEqual(list(before), list(after))

    def test_no_dropped_unit_is_named_anywhere(self):
        for name in self.rules["campaigns"]:
            data = campaigns.build(name)
            for unit in self.rules["drop_units"]:
                with self.subTest(campaign=name, unit=unit):
                    self.assertEqual(list(campaigns.uses(json.loads(data), unit)), [])
                    self.assertNotIn(unit.encode(), data)

    def test_the_other_sentries_stay_on_sale(self):
        for name in self.rules["campaigns"]:
            after = json.loads(campaigns.build(name))
            for unit in ("usaf_e-3a", "usaf_e-3g"):
                with self.subTest(campaign=name, unit=unit):
                    entry = [e for e in after["catalogue"] if e["unit"] == unit]
                    self.assertEqual(len(entry), 1)
                    self.assertEqual((entry[0]["side"], entry[0]["tier"], entry[0].get("aircraft")), ("blue", 3, True))
                    self.assertEqual(after["values"][unit], 242)

    def test_a_changed_base_or_a_unit_still_in_use_stops_the_edit(self):
        name = "dynamic_campaigns/sest-gco-northern-sea-route-2028/campaign.json"
        source = (campaigns.BASE / name).read_bytes()
        base = self.rules["campaigns"][name]["base"]
        with self.assertRaises(ValueError):
            campaigns.fixed(source, "0" * 64, ["usaf_e-3c"])
        with self.assertRaises(ValueError):
            campaigns.fixed(source, base, ["sest_no_such_unit"])
        data = json.loads(source)
        data["forces"][0]["units"].append("usaf_e-3c x2")
        used = json.dumps(data, indent=2).encode()
        with self.assertRaisesRegex(ValueError, "still used at /forces/0/units/1"):
            campaigns.fixed(used, hashlib.sha256(used).hexdigest(), ["usaf_e-3c"])

    def test_uses_finds_keys_and_values(self):
        node = {"yards": {"usaf_e-3c": ["x"]}, "wings": [{"aircraft": "usaf_e-3c,Default"}], "other": ["usaf_e-3a"]}
        self.assertEqual(sorted(campaigns.uses(node, "usaf_e-3c")), ["/wings/0/aircraft", "/yards/usaf_e-3c"])


if __name__ == "__main__":
    unittest.main()
