"""Focused synthetic inputs for the December campaign review."""
import runpy
import tempfile
import unittest
from pathlib import Path
from unittest.mock import Mock, patch

ROOT = Path(__file__).resolve().parents[2] / "integration"


class PlaytestGuards(unittest.TestCase):
    def test_ceiling(self):
        plan = runpy.run_path(str(ROOT / "stat-fixes/build_pack.py"))["plan"]
        aircraft = Mock(order=["Performance"])
        aircraft.set_by.return_value = None
        for cruise, ceiling, accepted in [(None, 30000, False), ("????", 30000, False),
                                          ("5", 50, False), ("5", 15, False), ("90", 101, True)]:
            with self.subTest(cruise=cruise, ceiling=ceiling):
                data = dict(CruiseAltitude=cruise, Ceiling="50000", Altitudes="20,100,5000,15000")
                aircraft.get.side_effect = lambda sec, key: data.get(key)
                fix = dict(target="aircraft/sample.ini", key="Ceiling", value=str(ceiling))
                with patch.dict(plan.__globals__, effective=lambda *a, **kw: aircraft, read_fixes=lambda: [fix]):
                    stubs, held = plan()
                self.assertEqual(bool(stubs), accepted)
                self.assertEqual(len(held), int(not accepted))
                if accepted:
                    self.assertEqual(stubs[fix["target"]]["sections"]["Performance"]["Altitudes"], "20,100")

    def test_prices(self):
        mod = runpy.run_path(str(ROOT / "replenishment/build_patch.py"))
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            (out / "vessels").mkdir()
            (out / "ammunition").mkdir()
            (out / "vessels/x.ini").write_text("[WeaponSystem1]\n" + mod["RELOAD_LINE"] + "\nAmmunition1=r\n")
            override = out / "ammunition/r.ini"
            for price, category, free, supplier in [("0", False, 1, 1), ("0.0", True, 0, 1),
                                                     ("0.1", False, 0, 0), ("-1", False, 1, 1)]:
                with self.subTest(price=price), patch.dict(mod["free_round_check"].__globals__,
                        OUT=out, SUPPLIERS=["x"], CLONES=[], FOREIGN_SUPPLIERS=set(),
                        foreign_paths=lambda: {}, live_ammunition=lambda text: {"r"},
                        ammo_facts=lambda rid: (price, None, None, category)):
                    self.assertEqual(mod["free_to_replenish"]()[0], free)
                    self.assertEqual(len(mod["free_round_check"]()), supplier)
            override.write_text("[General]\nAmmoPoints=0\n")
            with patch.dict(mod["_round_covered"].__globals__, ammo_facts=lambda rid: ("5", None, None, False)):
                self.assertFalse(mod["_round_covered"]("r", override, True))

    def test_category_inheritance(self):
        facts = runpy.run_path(str(ROOT / "replenishment/build_patch.py"))["ammo_facts"]
        files = {"child": "#!alias ammunition/parent.ini\n[General]\nAmmoPoints=1\nType=A\nTargetType=B\n",
                 "parent": "[General]\nSupplyCategory=R\nAmmoPoints=3\n"}
        with patch.dict(facts.__globals__, winning_ammo=lambda rid: (None, rid),
                        read=files.get, ammo_layers=lambda rid: []):
            self.assertEqual(facts("child"), ("1", "A", "B", True))
