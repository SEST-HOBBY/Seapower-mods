"""The world builder writes the Global Command Operations world that is on Steam.

MNO 1.2.2 and 1.2.3 were published from kits, and for a time the builder still
wrote the 1.2 world. These tests hold the builder's committed output to the
published bytes, and the named 1.2.2 changes (sest-southern-access.json) to the
positional record of that release.
"""
import hashlib
import importlib.util
import json
import sys
import unittest
from unittest import mock
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORLD = ROOT / "integration/world-sandbox"
BUILT = WORLD / "SEST_World_Campaign"
GCO = "dynamic_campaigns/sest-world-regions-2028/campaign.json"
OPERATIONS = "dynamic_campaigns/sest-world-regions-2028/sest_operations.json"


def module(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    loaded = importlib.util.module_from_spec(spec)
    sys.modules[name] = loaded
    spec.loader.exec_module(loaded)
    return loaded


class SouthernAccess(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        sys.path.insert(0, str(ROOT / "docs/releases/1.2.3"))
        cls.rebuild = module("mno_123_rebuild_for_world", ROOT / "docs/releases/1.2.3/rebuild.py")
        cls.southern = module("mno_southern_access", WORLD / "southern_access.py")
        cls.spec = cls.southern.data()

    def test_the_builder_output_is_the_published_campaign_plus_new_units(self):
        """Key for key the published world; only the purchase list may have grown.

        On the sources of 1.2.3 (feature/mno-r16 at 40ec2d207) the built file was
        the published one byte for byte (sha256 a10f353e...). Authors' updates
        since then add units, which the builder puts on sale: those may be added
        to catalogue, values and yardChoices, and nothing else may differ. A unit
        may leave the list only when no captured mod ships it any more (Modern US
        Navy renamed usn_sh-60b_late to usn_sh-60b_y2k on 24 December 2026, and
        again to usn_sh-60b_musn on 30 December 2026).

        The update after 1.2.4 reprices aircraft (aircraft_values.py): the value
        of a purchase-list aircraft may differ from the published one, and no
        ship's value may.
        """
        raw = (BUILT / GCO).read_bytes()
        self.assertFalse(raw.endswith(b"\n"))
        # Africa and Antarctica (africa_antarctica.py) came after 1.2.4: the built
        # file is the published one with that layer applied, then the Turkish straits
        # and the Caspian's name (turkish_straits.py, 26 December 2026) and the
        # shipping canals (shipping_canals.py, 27 December 2026), then the names
        # of its ships in the game's own spelling (hull_name_match.py), then the nation of
        # each group of borrowed hulls (force_nations.py), and nothing else.
        sys.path.insert(0, str(ROOT / "integration/world-sandbox"))
        import africa_antarctica
        import force_nations
        import hull_name_match
        import shipping_canals
        import turkish_straits
        import new_arrivals
        # The ships, aircraft and civil traffic of January 2027 (new_arrivals.py), which
        # has its own test, are left out of the comparison.
        built = new_arrivals.take_out(json.loads(raw))
        later = {f["name"] for f in new_arrivals.NEW_FORCES}
        patch = mock.patch.object(force_nations, "VISITORS", force_nations.VISITORS - later)
        patch.start()
        self.addCleanup(patch.stop)
        published = force_nations.apply(hull_name_match.apply(shipping_canals.apply(turkish_straits.apply(
            africa_antarctica.apply(json.loads(self.rebuild.payload(GCO))))))[0])
        # The register's working notes left the names a player reads (January 2027).
        import build_regions
        published = build_regions.without_working_notes(published)
        # Shandong has her own hull since January 2027 (fleet_detail.py).
        for force in published["forces"]:
            force["units"] = ["plan_cv17_shandong named PLAN CV-17 Shandong (2024)"
                              if unit.startswith("plan_cv16_liaoning named PLANS Shandong") else unit
                              for unit in force["units"]]
        # Iran's Alvand-class frigates were all sunk in 2026: missile boats in their
        # place since January 2027 (test_iran_2028.py).
        iran = {"Bandar Abbas Naval Base harbour": ("ir_ffg_alvand_95 x2", None),
                "Jask Naval Base harbour": ("ir_ffg_alvand", "ir_ptg_peykaap_2 x2"),
                "Iranian Makran coastal patrol": ("ir_ffg_alvand_95", "ir_ptg_combattante_II")}
        for force in published["forces"]:
            lost, instead = iran.get(force["name"], (None, None))
            if lost:
                force["units"] = [unit if unit != lost else instead for unit in force["units"]
                                  if unit != lost or instead]
                if force["name"].startswith("Bandar Abbas"):
                    force["units"].append("irgcn_ptg_ashura x4")
        published["standIns"] = [name for name in published["standIns"]
                                 if name != "plan_cv16_liaoning named PLANS Shandong CV17"]
        # 1.2.7 writes Kadena's longitude with five decimals: the game's Mono reads
        # 127.769444 as another number than .NET does, which made the baked land map
        # look out of date in the game (land-bake/README.md).
        for base in published["bases"]:
            for place in (base, base.get("field") or {}):
                if place.get("lon") == 127.769444:
                    place["lon"] = 127.76944
        # The land war of 26 December 2026 (land-warfare/theatres.json) replaces the
        # one front of 1.2.2, together with the land grid baked for it.
        import land_map
        if land_map.own_countries(built):
            published = module("mno_land_warfare_for_world", ROOT / "integration/land-warfare/land_warfare.py").apply_land(published)
        # The Greek, Turkish and Singaporean navies, the Korean land units and the
        # batteries for sale (26 December 2026, coastal_batteries.py): left out of
        # the comparison, then checked for what they are.
        sys.path.insert(0, str(ROOT / "integration/world-sandbox"))
        # Troops for every amphibious ship and the depots' transports (27 December 2026).
        import landings_airlift
        valued = set(published["values"])
        landings_airlift.write(published)
        # The harbours of the land war come with apply_land above, on both sides here.
        # Taiwan's naval base and three air bases of 31 December 2026 (Republic of
        # China Armed Forces).
        taiwan = {"home_twn_zuoying", "home_twn_hualien", "home_twn_ching_chuan_kang", "home_twn_pingtung"}
        added = {"home_grc_araxos", "home_sgp_changi", "home_sgp_paya_lebar"} | taiwan
        self.assertEqual({b["id"] for b in built["bases"]} - {b["id"] for b in published["bases"]}, added)
        self.assertEqual({n for side in built["sides"] for n in side["nations"]}
                         - {n for side in published["sides"] for n in side["nations"]}, {"Singapore"})
        renewed = added | {"home_grc_tanagra", "home_grc_salamis", "home_tur_golcuk"}
        self.leave_out(built, renewed)
        self.leave_out(published, renewed)
        self.assertEqual(list(built), list(published))
        # Hsinchu is supplied from Taiwan's own naval base now, not from Subic Bay.
        for base in published["bases"]:
            if base["id"] == "home_twn_hsinchu":
                self.assertEqual(base["supplyFrom"], "home_phl_subic")
                base["supplyFrom"] = "home_twn_zuoying"
        # ... and Taiwan builds its ships there.
        self.assertEqual(built["yards"].pop("RoC"), "home_twn_zuoying")
        # The car carriers and ferries of RORO, Coaster and Dredgers (31 December
        # 2026) sail in China's convoys and in the world's traffic: taken out of
        # the comparison, after a check that they are there.
        roro = {"civ_aster_vehicle_220_red", "civ_xinghai_ferry_179_red",
                "civ_aster_vehicle_220_blue", "civ_xinghai_ferry_179_blue"}
        self.assertEqual({name for name in roro if name in json.dumps(built["convoys"])},
                         {"civ_aster_vehicle_220_red", "civ_xinghai_ferry_179_red"})
        self.assertEqual({name for name in roro if name in json.dumps(built["traffic"])},
                         {"civ_aster_vehicle_220_blue", "civ_xinghai_ferry_179_blue"})
        # The same for Aster Merchant Shipping (31 December 2026): container ships, gas
        # carriers and a bulk carrier in five nations' convoys, fifteen ships in the traffic.
        import build_dynamic_campaign as world_builder
        aster_convoys = {"civ_box_postpanamax335", "civ_box_panamax294_medium",
                         "civ_box_neopanamax366", "civ_tanker_bunker185", "civ_supramax",
                         "civ_tanker_lng298", "civ_tanker_moss300", "civ_tanker_moss289"}
        in_convoys = {n for names in built["convoys"]["merchants"].values() for n in names}
        self.assertLessEqual(aster_convoys, in_convoys)
        self.assertLessEqual(set(world_builder.ASTER_TRAFFIC), set(built["traffic"]["merchants"]))
        self.assertEqual(len(world_builder.ASTER_TRAFFIC), 15)
        roro |= aster_convoys | set(world_builder.ASTER_TRAFFIC)

        def without_roro(value):
            if isinstance(value, dict):
                return {k: without_roro(v) for k, v in value.items()}
            if isinstance(value, list):
                return [without_roro(v) for v in value if not (isinstance(v, str) and v in roro)]
            return value
        for key in ("convoys", "traffic"):
            built[key] = without_roro(built[key])
        # Each nation's own garrisons, air defence, troops and batteries (2 January 2027):
        # the nations stay, what stands on their bases is new (test_land_units.py).
        for key in ("garrisons", "airDefence", "troops"):
            self.assertEqual(set(built["ground"].pop(key)), set(published["ground"].pop(key)), key)
        published["ground"].pop("defences", None)
        built["ground"].pop("defences", None)
        for key in published:
            if key not in ("catalogue", "values", "yardChoices"):
                self.assertEqual(built[key], published[key], key)
        new = [entry["unit"] for entry in built["catalogue"]
               if entry["unit"] not in {e["unit"] for e in published["catalogue"]}]
        gone = {e["unit"] for e in published["catalogue"]} - {e["unit"] for e in built["catalogue"]}
        # The F-47A Talon and the F/A-38A Specter, taken out by the owner (27 December
        # 2026): still shipped and priced for running careers, no longer for sale.
        replaced = {"usaf_f_47", "usn_fa_xx"}
        # The units of three mods their own authors retired (1.2.14): aliases of the newer
        # unit, at its value (legacy_units.SOLD_BEFORE), no longer for sale.
        from legacy_units import SOLD_BEFORE
        for unit in SOLD_BEFORE:
            self.assertIn(unit, built["values"])
        replaced |= set(SOLD_BEFORE)
        for unit in sorted(gone - replaced):
            self.assertFalse(list((ROOT / "mods-source").glob(f"*/*/{unit}.ini")), f"{unit} is still shipped")
        self.assertLessEqual(len(gone - replaced), 3)
        self.assertEqual([e for e in built["catalogue"] if e["unit"] not in new],
                         [e for e in published["catalogue"] if e["unit"] not in gone])
        aircraft = {e["unit"] for e in built["catalogue"] if e.get("aircraft")}
        self.assertEqual({u: v for u, v in built["values"].items()
                          if u not in new and u not in aircraft and u not in replaced},
                         {u: v for u, v in published["values"].items()
                          if u not in gone and u not in aircraft})
        # Its civil aircraft are worth something and not for sale.
        hired = {u for fleet in landings_airlift.FLEETS.values() for u in fleet if u.startswith("civ_")}
        self.assertEqual(set(built["values"]) - valued, set(new) | hired)

    @staticmethod
    def leave_out(world, bases):
        """Take the renewed bases' forces and the new nation out of a world."""
        gone = {force["name"] for force in world["forces"] if force["base"] in bases}
        # Iran's Orions at Bandar Abbas (27 December 2026).
        gone |= {"Bandar Abbas P-3F Orion detachment"}
        # Nordholz's squadrons and Russia's answer to them (27 December 2026).
        gone |= {"Nordholz P-8A Poseidon (MFG 3)", "Nordholz NH90 Sea Tiger (MFG 5)",
                 "Severomorsk-3 (naval aviation) Il-38N"}
        world["bases"] = [base for base in world["bases"]
                          if base["id"] not in {"home_grc_araxos", "home_sgp_changi", "home_sgp_paya_lebar",
                                                "home_twn_zuoying", "home_twn_hualien",
                                                "home_twn_ching_chuan_kang", "home_twn_pingtung"}]
        world["forces"] = [force for force in world["forces"] if force["name"] not in gone]
        world["patrols"] = [patrol for patrol in world["patrols"] if patrol["force"] not in gone]
        for side in world["sides"]:
            side["nations"] = [nation for nation in side["nations"] if nation != "Singapore"]
        for part in (world, world["ground"], world["convoys"]):
            for value in part.values():
                if isinstance(value, dict):
                    value.pop("Singapore", None)
        world["ground"].pop("defences", None)
        for section in ("garrisons", "airDefence", "troops"):
            world["ground"][section].pop("South_Korea")
        world["careerStarts"]["starts"] = [start for start in world["careerStarts"]["starts"]
                                           if start["id"] not in {"gco_sg_strait", "gco_gr_kythira", "gco_tr_bosporus",
                                                               "gco_de_nordholz"}
                                           and "_navbase_" not in start["id"]]
        world["standIns"] = [name for name in world["standIns"]
                             if not name.startswith(("hn_ss_papanikolis_214 ", "ch_ss_thomson_mlu named HS ",
                                                     # Turkey's boats are Turkish Navy Mod's own
                                                     # hull since 31 December 2026.
                                                     "ch_ss_thomson_mlu named TCG "))]

    def test_the_operations_manifest_is_the_published_one_with_its_own_counts(self):
        built = json.loads((BUILT / OPERATIONS).read_bytes())
        published = json.loads(self.rebuild.payload(OPERATIONS))
        world = json.loads((BUILT / GCO).read_bytes())
        self.assertEqual(built["counts"], {key: len(world[key]) for key in published["counts"]})
        self.assertEqual(dict(built, counts=None), dict(published, counts=None))
        self.assertEqual(list(built["geography"]), list(published["geography"]))

    def test_the_named_changes_equal_the_positional_record_of_1_2_2(self):
        """On the 1.2 world, apply() gives the published 1.2.2 file."""
        recipe = json.loads((ROOT / "docs/releases/1.2.2/campaign-edits.json").read_bytes())[GCO]
        world = json.loads((ROOT / "docs/releases/1.2.2/base" / GCO).read_bytes())
        self.assertEqual(hashlib.sha256(json.dumps(world, sort_keys=True).encode()).hexdigest(), recipe["base"])
        self.southern.apply(world, self.spec)
        published = (ROOT / "docs/releases/1.2.2/update" / GCO).read_bytes()
        self.assertEqual(json.dumps(world, indent=2).encode(), published)

    def test_the_units_left_out_are_those_of_the_1_2_3_record(self):
        recipe = json.loads((ROOT / "docs/releases/1.2.3/campaigns.json").read_bytes())
        self.assertEqual(self.spec["default_build_lacks"], recipe["drop_units"])
        world = json.loads((BUILT / GCO).read_bytes())
        for unit in self.spec["default_build_lacks"]:
            self.assertEqual(list(self.southern.uses(world, unit)), [])

    def test_apply_stops_when_a_force_it_removes_is_gone(self):
        world = json.loads((ROOT / "docs/releases/1.2.2/base" / GCO).read_bytes())
        gone = self.spec["forces_removed"][0]
        world["forces"] = [force for force in world["forces"] if force["name"] != gone]
        with self.assertRaises(ValueError):
            self.southern.apply(world, self.spec)

    def test_apply_stops_on_a_base_the_world_already_has(self):
        world = json.loads((ROOT / "docs/releases/1.2.2/base" / GCO).read_bytes())
        world["bases"].append(dict(self.spec["bases"][0]))
        with self.assertRaises(ValueError):
            self.southern.apply(world, self.spec)

    def test_the_career_start_is_the_published_3500(self):
        world = json.loads((BUILT / GCO).read_bytes())
        self.assertEqual(world["careerStarts"]["budget"], 3500)
        self.assertEqual((len(world["bases"]), len(world["forces"]), len(world["patrols"])), (279, 450, 70))
        self.assertGreaterEqual(len(world["catalogue"]), 1732)

if __name__ == "__main__":
    unittest.main()
