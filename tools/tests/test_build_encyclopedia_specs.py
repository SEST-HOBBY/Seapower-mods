"""tools/build_encyclopedia_specs.py: Sea Power unit conventions, file
resolution and the Gallery build gates (schema v6)."""
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import build_encyclopedia_specs as specs  # noqa: E402


def ini(text):
    d = Path(tempfile.mkdtemp())
    p = d / "x.ini"
    p.write_text(text, encoding="utf-8")
    return p


class FakeFiles:
    """The part of specs.Files the readers use: {rel: [(rank, token, path)]}."""

    def __init__(self, stack):
        self.stack = stack

    def winner(self, rel):
        return self.stack[rel][0]


class Parsing(unittest.TestCase):
    def test_header_comments_and_inline_comments(self):
        _, secs = specs.parse_ini(ini(
            "[General]\nUnitType=Vessel\n"
            "[SensorSystem2] #SPS-52\nType=Radar\nSystemName=SPS-52\n"
            "[TorpedoRoom]\nAmmunition2=usn_mk14                    ; ADDED: remainder\n"
            "Type=Targeting                    # Tres important pour FCR\n"))
        self.assertEqual(secs["general"]["unittype"], "Vessel")
        self.assertEqual(secs["sensorsystem2"]["systemname"], "SPS-52")
        self.assertEqual(secs["torpedoroom"]["ammunition2"], "usn_mk14")
        self.assertEqual(secs["torpedoroom"]["type"], "Targeting")

    def test_directive_below_a_banner(self):
        d, _ = specs.parse_ini(ini("# banner\n#!alias ammunition/usn_aim-120a.ini\n[General]\n"))
        self.assertEqual(d, ("alias", ["ammunition/usn_aim-120a.ini"]))
        d, _ = specs.parse_ini(ini("[General]\n#!alias ammunition/x.ini\n"))
        self.assertIsNone(d, "a directive after real content is not a directive")


class Units(unittest.TestCase):
    def ammo(self, text, uid="x"):
        _, secs = specs.parse_ini(ini(text))
        rec = {}
        specs.ammo_record(uid, secs, rec)
        return rec

    def test_launch_range_is_nmi_whatever_the_comment_says(self):
        rec = self.ammo("[General]\nType=Missile\n[Guidance]\nGuidanceType=3\n"
                        "MaxVelocity=2000.0   // ~Mach 3 (booster added)\n"
                        "MaxLaunchRange=65.0  // 120 km\nMinLaunchRange=1.5\n")
        self.assertEqual(rec["ammo_kind"], "missile")
        self.assertEqual(rec["max_range_nmi"], 65.0)
        self.assertEqual(rec["max_speed_kn"], 2000.0)
        self.assertEqual(rec["mach_limit"], 3.02)
        self.assertEqual(rec["seeker"], "Active radar")

    def test_strategic_range_is_not_read_as_metres(self):
        rec = self.ammo("[General]\nType=Missile\n[Guidance]\nMaxLaunchRange=4600\n")
        self.assertEqual(rec["max_range_nmi"], 4600.0)

    def test_projectile_metres_and_metres_per_second(self):
        rec = self.ammo("[General]\nType=Projectile\n[Physics]\nMuzzleVelocity=815 // meter per second\n"
                        "MaxRange=3000 // in m\n[Particles]\nMaxRange=99999\n")
        self.assertEqual(rec["ammo_kind"], "gun")
        self.assertEqual(rec["max_range_nmi"], 1.62)
        self.assertEqual(rec["max_speed_kn"], 1584.2)

    def test_round_types(self):
        for t, kind in (("RBU", "rocket"), ("MLRS", "rocket"), ("AerialRocket", "rocket"),
                        ("ASROC", "torpedo"), ("AirDepthCharge", "bomb"), ("Container", "store"),
                        ("Fueltank", "store"), ("Paratrooper", "store"), ("MOSS", "countermeasure"),
                        ("Sonobuoy", "countermeasure")):
            self.assertEqual(self.ammo(f"[General]\nType={t}\n")["ammo_kind"], kind, t)

    def test_vessel_displacement_is_tons(self):
        _, secs = specs.parse_ini(ini("[Physics]\nDisplacement=3400 // in tons\nMaxForwardVelocity=29.0\n"
                                      "[SnorkelMastSystem]\nMaxForwardVelocity=8\n"))
        rec = {}
        specs.platform_record("vessels", secs, rec, {})
        self.assertEqual(rec, {"displacement_t": 3400, "max_speed_kn": 29.0})

    def test_aircraft_performance(self):
        _, secs = specs.parse_ini(ini(
            "[WeaponSystems]\nAvailableLoadouts=AirToAir,SEST_MALICE\n"
            "[Performance]\nEmptyMass=18100.0\nMaxFuel=7348.0\nCeiling=55000.0 // ceiling in feet (16,764 m)\n"
            "MaxSpeedAtSeaLevel=800\nMachLimit=2.34\n"))
        rec = {}
        specs.platform_record("aircraft", secs, rec, {"airtoair": "Air to Air", "sest_malice": "SEST InterceptMALICE"})
        self.assertEqual(rec["ceiling_ft"], 55000)
        self.assertEqual(rec["mach_limit"], 2.34)
        self.assertEqual(rec["loadouts"], ["Air to Air", "InterceptMALICE"])

    def test_loadout_stores_count_stations(self):
        _, secs = specs.parse_ini(ini(
            "[WeaponSystems]\nAvailableLoadouts=Strike,AirToAir\nDateBased_Sparrow=0,aim-7e|1983,aim-7m\n"
            "[WeaponSystem1]\nStation1=-0.05,0,0\n"
            "[WeaponSystem1Strike]\nStation1=jdam|rack\nStation2=jdam|rack\nStation3=no_such_round\nReadyUpTime=5\n"
            "[WeaponSystem2Strike]\nStation1=tank\n"
            "[WeaponSystem1AirToAir]\nStation1=DateBased_Sparrow\nStation2=aim-9x\n"))
        known = {"jdam", "tank", "aim-7e", "aim-7m", "aim-9x"}
        self.assertEqual(specs.loadout_stores(secs, "Strike", known), {"jdam": 2, "tank": 1})
        self.assertEqual(specs.loadout_stores(secs, "AirToAir", known), {"aim-7m": 1, "aim-9x": 1})

    def test_weapon_refs_read_rounds_not_models(self):
        _, secs = specs.parse_ini(ini(
            "[WeaponSystems]\nDateBased_Sparrow=0,usn_aim-7e|1983,usn_aim-7m\n"
            "[WeaponSystem1] #MK22\nMount=usn_rim-66b\nContainer1=usn_rim-66b\nGun=CIWS_Gun_1\nPilot=usn_pilot_a-7\n"
            "Ammunition=usn_rur-5\n"
            "[WeaponSystem1Default]\nStation3=DateBased_Sparrow|Rack1\nStation9=usn_tank_267_f-14\n"
            "SubModelsToHide=agm-114_pyl_l\n"
            "[WeaponMagazineMK22]\nAmmunition1=usn_rim-66a\nAmmunition1_Count=16\n"
            "[RAM_Tube_1]\nMesh=usn_rim-116\n"))
        self.assertEqual(specs.weapon_refs(secs),
                         {"usn_rur-5", "usn_aim-7e", "usn_aim-7m", "usn_tank_267_f-14", "usn_rim-66a"})


class Sensors(unittest.TestCase):
    def test_kind_decides_the_unit(self):
        p = ini("[ ===== General ===== ]\n[General]\nDataLinkUpdateRate=1\n"
                "[SPS-49]\nKind=Radar\nType=Search\nRole=Air\nMaxRange=555.6 // (300 nmi)\nFrequency=C-Band\nTargetChannels=12\n"
                "[Kaira-23L] #Laser part of Kaira-23 system\nKind=LaserDesignator\nMaxRange=8.0 //max distance in nm\n"
                "[SQS-26]\nKind=Sonar\nType=Hull\nActiveRange=37 // in km\nPassiveRange=18.52\n"
                "[WP_MAD]\nKind=MAD\nMaxDetectionRange=1.0 //in nm\n"
                "[TestRadar]\nKind=Radar\nMaxRange=9000\nHideIn=Encyclopedia,Signatures\n")
        out = specs.sensor_records(FakeFiles({"systems/sensors.ini": [(0, "vanilla", p)]}))
        self.assertEqual(sorted(out), ["kaira-23l", "sps-49", "sqs-26", "wp_mad"])
        self.assertEqual(out["sps-49"]["max_range_nmi"], 300.0)
        self.assertEqual(out["sps-49"]["sensor_type"], "Radar")
        self.assertEqual(out["sps-49"]["detects"], ["Air"])
        self.assertEqual(out["kaira-23l"]["max_range_nmi"], 8.0)
        self.assertEqual(out["sqs-26"]["max_range_nmi"], 20.0)
        self.assertEqual(out["wp_mad"]["max_range_nmi"], 1.0)

    def test_higher_mod_overrides_keys(self):
        low = ini("[SPS-49]\nKind=Radar\nMaxRange=100\nFrequency=C-Band\n")
        high = ini("[SPS-49]\nMaxRange=200\n")
        out = specs.sensor_records(FakeFiles({"systems/sensors.ini": [(0, "MNO", high), (5, "vanilla", low)]}))
        self.assertEqual(out["sps-49"]["max_range_nmi"], 108.0)
        self.assertEqual(out["sps-49"]["band"], "C-Band")


class Prices(unittest.TestCase):
    def test_roster_points_are_after_the_bar(self):
        p = ini("; syntax is: <unit_type>=<variant_number>,...|<points_cost>\n"
                "[AllowedVessels]\nusn_dd_gearing=Variant9,Variant10,Variant18\n"
                "ran_ffh_anzac=Variant3,Variant8|240\n"
                "[AllowedAircraft]\nraaf_f-35a=Squadron3|45   ; No. 75 Squadron\n"
                "[LoadoutPrices]\nran_ffh_anzac=99\n")
        files = FakeFiles({"campaigns/c/player_task_force_roster.ini": [(0, "MNO", p)]})
        pts = specs.roster_points(files, {"usn_dd_gearing", "ran_ffh_anzac", "raaf_f-35a"})
        self.assertEqual(pts, {"ran_ffh_anzac": [240], "raaf_f-35a": [45]})

    def test_gco_reads_values_of_mno_campaigns_only(self):
        mno = ini(json.dumps({"values": {"E7A_Wedgetail": 242}, "ground": {"lift": {"usn_lhd_wasp": 3}}}))
        dcm = ini(json.dumps({"values": {"E7A_Wedgetail": 999}}))
        files = FakeFiles({"dynamic_campaigns/a/campaign.json": [(0, "MNO", mno)],
                           "dynamic_campaigns/b/campaign.json": [(9, "3813157776", dcm)]})
        self.assertEqual(specs.gco_points(files, {"e7a_wedgetail", "usn_lhd_wasp"}), {"e7a_wedgetail": [242]})


@unittest.skipUnless((specs.VANILLA / "ammunition").is_dir(), "needs the mods-source export")
class RoundAndLauncherOfOneName(unittest.TestCase):
    """wp_rs26 is ammunition/wp_rs26.ini and land_units/wp_rs26.ini."""

    def build(self, *folders):
        """The record of an id that is in both folders, the disk listing them in this order."""
        root = Path(tempfile.mkdtemp())
        for folder, text in (("ammunition", "[General]\nType=Missile\n[Guidance]\nMaxLaunchRange=65\n"),
                             ("land_units", "[General]\nUnitType=LandUnit\n")):
            (root / folder).mkdir()
            (root / folder / "both.ini").write_text(text, encoding="utf-8")
        listed = {f: root / f for f in folders}
        children = specs._children
        specs._children = lambda d: listed if d == root else children(d)
        try:
            return specs.build_specs([("test", root)])["units"]["both"]
        finally:
            specs._children = children

    def test_the_round_wins_whatever_order_the_disk_lists(self):
        first = self.build("ammunition", "land_units")
        self.assertEqual(first["folder"], "ammunition")
        self.assertEqual(first["max_range_nmi"], 65.0)
        self.assertEqual(self.build("land_units", "ammunition"), first)


class AgainstTheRepository(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.payload = specs.build_specs()
        cls.units = cls.payload["units"]

    def test_vanilla_is_read(self):
        self.assertEqual(self.units["usn_f-14a"]["provider"], "vanilla")
        self.assertEqual(self.units["usn_f-14a"]["ceiling_ft"], 55000)
        self.assertEqual(self.units["usn_f-14a"]["name"], "F-14A")

    def test_known_values(self):
        u = self.units
        self.assertEqual(u["fr_cal_30mm"]["max_range_nmi"], 1.35)  # 3758943352 wins: MaxRange=2500 m
        self.assertEqual(u["jmsdf_type23_asam"]["max_speed_kn"], 2000.0)
        self.assertGreater(u["usn_ugm-96a"]["max_range_nmi"], 3000)
        self.assertEqual(u["usn_ffg_brooke"]["displacement_t"], 3400)
        self.assertNotIn("empty_mass_kg", u["usn_ffg_brooke"])
        self.assertTrue({"usn_rur-5", "usn_cal_5in38"} <= set(u["usn_ffg_brooke"]["weapons"]))

    def test_mno_stat_fixes_overwrites_apply(self):
        # SEST_Stat_Fixes ammunition_overwrite/usn_arrw_SEST_stat.ini: 1375 -> 869 nmi
        self.assertEqual(self.units["usn_arrw"]["max_range_nmi"], 869.0)
        self.assertEqual(self.units["usn_arrw"]["max_speed_kn"], 4630.0)

    def test_sidecars_and_subfolders_are_not_units(self):
        self.assertFalse([u for u in self.units if u.endswith(("_squadrons", "_variants"))])

    def test_no_chartable_weapon_is_absurd(self):
        for uid, r in self.units.items():
            if r.get("ammo_kind") in ("missile", "torpedo", "bomb", "rocket") and "max_speed_kn" in r:
                self.assertLess(r["max_speed_kn"], 30000, uid)

    def test_matches_the_games_winning_file(self):
        sys.path.insert(0, str(ROOT / "integration" / "mission-seeds"))
        from refine_civ_traffic import winning_file
        files = specs.Files()
        rels = sorted(r for r in files.stack if r.split("/", 1)[0] in specs.UNIT_KINDS)[::25]
        for rel in rels:
            self.assertEqual(winning_file(rel).resolve(), files.winner(rel)[2].resolve(), rel)

    def test_render_is_publishable_and_deterministic(self):
        sys.path.insert(0, str(ROOT / "integration" / "gallery"))
        import publish
        text = specs.render(self.payload)
        self.assertEqual(publish.leftovers(text), [])
        self.assertEqual(text, specs.render(json.loads(json.dumps(self.payload))))
        self.assertNotIn("\r", text)


if __name__ == "__main__":
    unittest.main()
