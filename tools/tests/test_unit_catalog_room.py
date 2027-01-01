"""The loadout names MNO takes off other mods' lists to stay under the game's
4,032 unit classes (1 January 2027): 18 ships without one name each
(CATALOG_ROOM) and 25 Arleigh Burkes without their three battle flag fits
(BATTLE_FLAG_SHIPS). Each stub is the author's list without those names, and
nothing MNO ships asks for them."""
from pathlib import Path
import importlib.util
import re
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
DIST = ROOT / "integration/dist/SEST_Integration"
TAKEN_OFF = {"NoGunners": 10, "Empty_deck": 4, "Clemceau": 4}
FLAG_FITS = ("AA", "MST", "ASW")
# Under a name of its own: several packs have a build_patch.py, and other tests import theirs by that name.
PACK = ROOT / "integration/collection-fixes"
sys.path[:0] = [str(ROOT / "integration"), str(PACK)]
SPEC = importlib.util.spec_from_file_location("collection_build_patch", PACK / "build_patch.py")
build_patch = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(build_patch)
sys.path.remove(str(PACK))


def stub_lists():
    """{the ship's file: (the stub, its names in order)}"""
    out = {}
    for stub in sorted((DIST / "vessels_overwrite").glob("*_Catalog_SEST.ini")):
        text = stub.read_text(encoding="utf-8")
        out[text.splitlines()[0].split(" ", 1)[1]] = (stub, build_patch.listed_loadouts(text))
    return out


def author_file(rel):
    """The ship's file in the Workshop capture, whichever mod it is in."""
    return [p for p in (ROOT / "mods-source").glob("*/" + rel) if not p.parts[-3].startswith("_")]


class UnitCatalogRoom(unittest.TestCase):
    def test_each_stub_takes_off_one_name(self):
        flags = {Path(rel).stem for rel in build_patch.BATTLE_FLAG_SHIPS}
        stubs = [p for p in sorted((DIST / "vessels_overwrite").glob("*_Catalog_SEST.ini"))
                 if p.name.removesuffix("_Catalog_SEST.ini") not in flags]
        self.assertEqual(len(stubs), sum(TAKEN_OFF.values()))
        seen = dict.fromkeys(TAKEN_OFF, 0)
        for stub in stubs:
            text = stub.read_text(encoding="utf-8")
            body = [line for line in text.splitlines()[1:] if line and not line.startswith("#")]
            self.assertEqual(body[0], "[WeaponSystems]", stub.name)
            self.assertEqual(len(body), 2, f"{stub.name} sets only the list")
            ours = set(body[1].split("=", 1)[1].split(","))
            rel = text.splitlines()[0].split(" ", 1)[1]
            lists = [re.search(r"^AvailableLoadouts=([^\n/#;]*)", p.read_text(encoding="utf-8-sig", errors="replace"), re.M)
                     for p in author_file(rel)]
            theirs = set().union(*({n.strip() for n in m.group(1).split(",")} for m in lists if m))
            self.assertIn("Default", ours, stub.name)
            self.assertLessEqual(ours - {"Default"}, theirs, stub.name)
            gone = theirs - ours
            self.assertEqual(len(gone), 1, stub.name)
            seen[gone.pop()] += 1
        self.assertEqual(seen, TAKEN_OFF)

    def test_the_burkes_lose_only_their_battle_flag_fits(self):
        self.assertEqual(len(build_patch.BATTLE_FLAG_SHIPS), 25)
        stubs = stub_lists()
        for rel in build_patch.BATTLE_FLAG_SHIPS:
            with self.subTest(rel):
                text = (ROOT / "mods-source" / build_patch.BATTLE_FLAG_MOD / rel).read_text(encoding="utf-8-sig")
                theirs = build_patch.listed_loadouts(text)
                stub, ours = stubs[rel]
                sets = [line for line in stub.read_text(encoding="utf-8").splitlines()[1:]
                        if line and not line.startswith("#")]
                self.assertEqual((sets[0], len(sets)), ("[WeaponSystems]", 2), "sets only the list")
                self.assertEqual(ours, [n for n in theirs if not n.endswith("BF")], "the author's order")
                self.assertEqual(len(theirs) - len(ours), 3)
                self.assertEqual([n.rsplit("_", 1)[-1] for n in ours], ["Default", *FLAG_FITS])
                variants = (ROOT / "mods-source" / build_patch.BATTLE_FLAG_MOD / rel.replace(".ini", "_variants.ini"))
                self.assertNotRegex(variants.read_text(encoding="utf-8-sig"), r"(?m)^\s*LoadoutVariant\s*=.*BF\b")

    def test_a_flag_fit_with_other_weapons_stays(self):
        ship = ("[WeaponSystems]\nAvailableLoadouts=Default,x_AA,x_AABF\n"
                "x_AA_SubModelsToHide=Flag11\nx_AABF_SubModelsToHide={hide}\n"
                "[WeaponSystem1x_AA]\nAssociatedMagazine=M1\n[WeaponSystem1x_AABF]\nAssociatedMagazine={magazine}\n")
        twins = lambda **k: build_patch.battle_flag_twins(ship.format(**{"hide": "Flag1", "magazine": "M1", **k}))
        self.assertEqual(twins(), (["x_AABF"], []))
        self.assertEqual(twins(magazine="M2"), ([], ["x_AABF"]))
        self.assertEqual(twins(hide="Flag1,Harpoon"), ([], ["x_AABF"]))
        self.assertEqual(build_patch.battle_flag_twins(ship.format(hide="Flag1", magazine="M1").replace(
            "Default,x_AA,", "Default,")), ([], ["x_AABF"]), "no plain fit to fall back on")
        self.assertEqual(build_patch.battle_flag_twins(ship.format(hide="Flag1", magazine="M1")
                                                       + "[WeaponSystem2x_AABF]\nType=Gun\n"), ([], ["x_AABF"]))

    def test_nothing_of_mno_asks_for_them(self):
        names = re.compile(r"^(?!\s*[;#/]).*(\b(" + "|".join(TAKEN_OFF) + r")\b|≥\w+_(" + "|".join(FLAG_FITS) + r")BF\b)", re.M)
        folders = [DIST / name for name in ("missions", "campaigns", "dynamic_campaigns")]
        for folder in (*folders, ROOT / "integration/generated-forces", ROOT / "integration/edition/overrides"):
            for path in folder.rglob("*"):
                if path.suffix in (".ini", ".json"):
                    self.assertIsNone(names.search(path.read_text(encoding="utf-8", errors="replace")), path)


if __name__ == "__main__":
    unittest.main()
