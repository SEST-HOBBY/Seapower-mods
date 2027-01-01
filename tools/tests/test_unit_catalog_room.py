"""The 18 loadout names MNO takes off other mods' lists to stay under the
game's 4,032 unit classes (CATALOG_ROOM, 1 January 2027): each stub is the
author's list without that one name, and nothing MNO ships asks for the name."""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
DIST = ROOT / "integration/dist/SEST_Integration"
TAKEN_OFF = {"NoGunners": 10, "Empty_deck": 4, "Clemceau": 4}


def author_file(rel):
    """The ship's file in the Workshop capture, whichever mod it is in."""
    return [p for p in (ROOT / "mods-source").glob("*/" + rel) if not p.parts[-3].startswith("_")]


class UnitCatalogRoom(unittest.TestCase):
    def test_each_stub_takes_off_one_name(self):
        stubs = sorted((DIST / "vessels_overwrite").glob("*_Catalog_SEST.ini"))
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

    def test_nothing_of_mno_asks_for_them(self):
        names = re.compile(r"^(?!\s*[;#/]).*\b(" + "|".join(TAKEN_OFF) + r")\b", re.M)
        for folder in ("missions", "campaigns", "dynamic_campaigns"):
            for path in (DIST / folder).rglob("*"):
                if path.suffix in (".ini", ".json"):
                    self.assertIsNone(names.search(path.read_text(encoding="utf-8", errors="replace")), path)


if __name__ == "__main__":
    unittest.main()
