"""The work packages for GPT and Gemini (tools/handoff_packages.py): the check finds
what would stop the game or carry an unsourced fact, and passes a sound answer."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import handoff_packages as hp  # noqa: E402

SOUND = {"package": "stations", "entries": [
    {"unit": "hdms_absalon", "verdict": "place", "base": "home_dnk_frederikshavn", "count": 1,
     "names": ["F341 Absalon"], "source": "https://example.org/a", "words": "based at Frederikshavn"}]}


class Handoff(unittest.TestCase):
    def test_a_sound_answer_passes(self):
        self.assertEqual(hp.problems(SOUND), [])

    def test_faults_are_named(self):
        for change, word in (({"unit": "no_such_ship"}, "no unit"), ({"base": "nowhere"}, "no base"),
                             ({"base": "home_dnk_karup"}, "AirBase"), ({"names": ["L16 Absalon"]}, "no hull"),
                             ({"count": 99}, "count"), ({"source": ""}, "no source")):
            with self.subTest(change=change):
                found = hp.problems({"package": "stations", "entries": [{**SOUND["entries"][0], **change}]})
                self.assertTrue(any(word in f for f in found), found)

    def test_photo_licence(self):
        e = {"unit": "hdms_absalon", "file": "File:A.jpg", "author": "A", "licence": "CC BY-NC 4.0",
             "page": "https://commons.wikimedia.org/wiki/File:A.jpg"}
        self.assertTrue(hp.problems({"package": "photos", "entries": [e]}))
        self.assertEqual(hp.problems({"package": "photos", "entries": [{**e, "licence": "CC BY-SA 4.0"}]}), [])

    def test_every_package_carries_its_rules(self):
        every = hp.units()
        for name, build in hp.PACKAGES.items():
            with self.subTest(package=name):
                text = build(every)
                self.assertIn("## Rules", text)
                self.assertIn("```json", text)


if __name__ == "__main__":
    unittest.main()
