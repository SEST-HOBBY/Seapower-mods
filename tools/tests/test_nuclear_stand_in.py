"""Nuclear rounds show one of the game's own explosions while Euromod's Expansion Pack is missing."""
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "integration" / "nuclear-weapons" / "SEST_Nuclear_Weapons" / "ammunition_overwrite"
EFFECTS = ROOT / "mods-source" / "_vanilla" / "original" / "effects" / "effects.ini"
PACK_EFFECT = re.compile(r"^(Hit\w+)=effects/explosions/emitters/ac_(?:terra|pelagos)", re.M)


class StandInTests(unittest.TestCase):
    def test_every_explosion_of_the_pack_names_a_class_of_the_game(self):
        text = EFFECTS.read_text(encoding="utf-8", errors="replace")
        # listed under [Effects] and with a section of its own, else the game finds nothing
        listed = set(re.findall(r"^EffectClass\d+=(\w+)", text, re.M)) & set(re.findall(r"^\[(\w+)\]", text, re.M))
        seen = 0
        for path in sorted(PACK.glob("*.ini")):
            stub = path.read_text(encoding="utf-8")
            for key in PACK_EFFECT.findall(stub):
                with self.subTest(round=path.name, key=key):
                    name = re.search(rf"^{key}Class=(.*)$", stub, re.M)
                    self.assertIsNotNone(name)
                    self.assertIn(name.group(1), listed)
                    seen += 1
        self.assertGreater(seen, 100)


if __name__ == "__main__":
    unittest.main()
