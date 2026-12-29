"""Regression checks for the World Sandbox renames: the Chilean hull (24 Oct
2026) and US Naval Aviation's HH-60H (25 Oct 2026)."""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORLD = Path("integration/world-sandbox/SEST_World_Campaign")
DIST = Path("integration/dist/SEST_Integration")
CAMPAIGN = Path("legacy_campaigns/sest-world-sandbox/campaign.json")
LEGACY = "ch_ffg_jvh"
CURRENT = "ch_ffg_jacob_van_heemskerck"
HISTORICAL = "197000000"
PRESENT = "800000000"


class WorldHullCompatibilityTests(unittest.TestCase):
    def test_new_campaign_uses_only_current_id(self):
        for pack in (WORLD, DIST):
            data = json.loads((ROOT / pack / CAMPAIGN).read_text(encoding="utf-8"))
            values = data["values"]
            catalogue = [entry["unit"] for entry in data["catalogue"]]
            self.assertNotIn(LEGACY, values)
            self.assertIn(CURRENT, values)
            self.assertNotIn(LEGACY, catalogue)
            self.assertEqual(catalogue.count(CURRENT), 1)

    def test_saved_hull_and_two_named_variants(self):
        for pack in (WORLD, DIST):
            vessel = (ROOT / pack / "vessels" / f"{LEGACY}.ini").read_text(encoding="utf-8")
            variant = (ROOT / pack / "vessels" / f"{LEGACY}_variants.ini").read_text(encoding="utf-8")
            names = (ROOT / pack / "language_en/vessel_names.ini").read_text(encoding="utf-8")
            self.assertEqual(vessel.strip(), f"#!alias vessels/{CURRENT}.ini")  # resolved from the mod root
            self.assertIn("NumberOfVariants=2", variant)
            self.assertIn("[Variant1]", variant)
            self.assertIn("[Variant2]", variant)
            match = re.search(rf"(?ms)^\[{LEGACY}\]\n(.*?)(?=^\[|\Z)", names)
            self.assertIsNotNone(match)
            self.assertIn("Variant1=", match.group(1))
            self.assertIn("Variant2=", match.group(1))

    def test_costs_preserved_for_both_ids(self):
        # Until 23 Dec 2026 both ids were SEST entries. The Combat Cost Tracker's author now
        # prices both himself, and an author's entry is never replaced: each id must be priced
        # by exactly one of the two lists, and by MNO's figures wherever MNO still ships it.
        author = (ROOT / "mods-source/3784474738/systems/vesselcosts.ini").read_text(encoding="utf-8", errors="replace")
        for pack in (Path("integration/combat-costs/SEST_Combat_Costs"), DIST):
            cfg = (ROOT / pack / "systems/sest_vessel_costs.ini").read_text(encoding="utf-8")
            for uid in (LEGACY, CURRENT):
                block = re.search(rf"(?ms)^\[{uid}\]\n(.*?)(?=^\[|\Z)", cfg)
                theirs = re.search(rf"(?mis)^\[{uid}\]\n(.*?)(?=^\[|\Z)", author)
                self.assertNotEqual(block is None, theirs is None, uid)
                if block:
                    self.assertIn(f"VesselCosts={HISTORICAL}", block.group(1))
                    self.assertIn(f"CurrentYearCost={PRESENT}", block.group(1))
                else:
                    self.assertRegex(theirs.group(1), r"(?m)^VesselCosts=\d+")
                    self.assertRegex(theirs.group(1), r"(?m)^CurrentYearCost=\d+")

    def test_renamed_hh60_in_new_campaigns_and_saves(self):
        # US Naval Aviation, 25 Oct 2026: usn_hh-60 -> usn_hh-60h.
        regional = Path("dynamic_campaigns/sest-world-regions-2028/campaign.json")
        for pack in (WORLD, DIST):
            for campaign in (CAMPAIGN, regional):
                data = json.loads((ROOT / pack / campaign).read_text(encoding="utf-8"))
                placed = [u for f in data["forces"] for u in f["units"]]
                self.assertFalse([u for u in placed if u.split(" x")[0] == "usn_hh-60"], campaign)
                # GCO placed the HH-60H only in base helicopter forces, which MNO
                # 1.2.2 took out of the world (southern_access.py); it still sells it.
                if campaign == regional:
                    self.assertIn("usn_hh-60h", data["values"])
                else:
                    self.assertTrue([u for u in placed if u.split(" x")[0] == "usn_hh-60h"], campaign)
                self.assertNotIn("usn_hh-60", data["values"])
                self.assertNotIn("usn_hh-60", [e["unit"] for e in data["catalogue"]])
            unit = (ROOT / pack / "aircraft/usn_hh-60.ini").read_text(encoding="utf-8")
            self.assertEqual(unit.strip(), "#!alias aircraft/usn_hh-60h.ini")
            squadrons = (ROOT / pack / "aircraft/usn_hh-60_squadrons.ini").read_text(encoding="utf-8")
            self.assertIn("[Squadron1]", squadrons)
            names = (ROOT / pack / "language_en/aircraft_names.ini").read_text(encoding="utf-8")
            self.assertRegex(names, r"(?m)^\[usn_hh-60\]$")

    def test_reviewed_legacy_target_exists_before_generated_output(self):
        import sys
        from unittest.mock import patch
        sys.path.insert(0, str(ROOT / "integration"))
        from common import costs
        generated = ROOT / WORLD
        original = costs.providers
        with patch.object(costs, "providers", side_effect=lambda root: [
                (owner, folder) for owner, folder in original(root) if folder != generated]):
            legacy = costs.inventory(ROOT)["vessel"][LEGACY]
        self.assertEqual(legacy["owner"], "SEST_World_Campaign")
        self.assertEqual(legacy["alias"], f"vessels/{CURRENT}.ini")

    def test_build_order_declared(self):
        entries = json.loads((ROOT / "data/mod-catalog.json").read_text(encoding="utf-8"))["local_packs"]
        prices = next(p for p in entries if p["folder"] == "SEST_Combat_Costs")
        self.assertIn("SEST_World_Campaign", prices["build_after"])

    def test_units_of_the_mods_retired_in_1214_live_on_in_saves(self):
        # Owner, 27 Dec 2026: "Clean up outdated and required items list". A saved ship or
        # squadron keeps its number, so each old id has as many as its retired mod had.
        ships = {"rn_type23": ("rn_ff_type23_early", ["Westminster", "Marlborough", "Argyll", "Grafton", "Monmouth",
                                                      "Montrose"]),
                 "rn_type23_refit": ("rn_ff_type23", ["Iron Duke", "Lancaster", "Richmond", "Somerset", "Portland",
                                                      "St Albans"])}
        aircraft = {"rn_lynx": ("rn_sea_lynx_has3", 4), "wp_su-24sm3": ("wp_su-24m2", 4)}
        regional = json.loads((ROOT / WORLD / "dynamic_campaigns/sest-world-regions-2028/campaign.json").read_text(
            encoding="utf-8"))
        for pack in (WORLD, DIST):
            names = {kind: (ROOT / pack / f"language_en/{kind}_names.ini").read_text(encoding="utf-8")
                     for kind in ("vessel", "aircraft")}

            def called(kind, uid):
                return re.search(rf"(?ms)^\[{re.escape(uid)}\]\n(.*?)(?=^\[|\Z)", names[kind]).group(1)
            for old, (new, crew) in ships.items():
                hull = (ROOT / pack / f"vessels/{old}.ini").read_text(encoding="utf-8")
                self.assertEqual(hull.strip(), f"#!alias vessels/{new}.ini")
                variants = (ROOT / pack / f"vessels/{old}_variants.ini").read_text(encoding="utf-8")
                self.assertIn(f"NumberOfVariants={len(crew)}", variants)
                for n, ship in enumerate(crew, 1):
                    self.assertIn(f"[Variant{n}]", variants)
                    self.assertRegex(called("vessel", old), rf"(?m)^Variant{n}=.*,{ship}$")
            for old, (new, count) in aircraft.items():
                unit = (ROOT / pack / f"aircraft/{old}.ini").read_text(encoding="utf-8")
                self.assertEqual(unit.strip(), f"#!alias aircraft/{new}.ini")
                squadrons = (ROOT / pack / f"aircraft/{old}_squadrons.ini").read_text(encoding="utf-8")
                self.assertIn(f"NumberOfSquadrons={count}", squadrons)
                for n in range(1, count + 1):
                    self.assertIn(f"[Squadron{n}]", squadrons)
                    self.assertRegex(called("aircraft", old), rf"(?m)^Squadron{n}=\S")
        sold = {entry["unit"] for entry in regional["catalogue"]}
        self.assertFalse({*ships, *aircraft} & sold)
        # Earlier versions sold them, so a running career may own one: each keeps a value.
        for old, (new, _) in (ships | aircraft).items():
            self.assertEqual(regional["values"][old], regional["values"][new], old)
        self.assertIn("rn_wildcat", sold)            # MNO's own under the old id


if __name__ == "__main__":
    unittest.main()
