"""tools/workshop_watch.py: the index is current, and each finding fires on its case.

The fixtures are invented folders in a temporary directory. They stand in
for the two things that broke 1.0.1 on 17 Dec 2026: a Required Item that
left the Workshop (the Z-21) and an update that renamed a unit a campaign
names (Modern India Navy's ins_d63).
"""
import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
spec = importlib.util.spec_from_file_location("workshop_watch", ROOT / "tools" / "workshop_watch.py")
ww = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ww)
import fingerprint_mods  # noqa: E402


def write(path, text=""):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


def fixture_index():
    return {
        "format": ww.FORMAT,
        "loaders": {ww.MNO_LOADER: "MNO Loader"},
        "required": [
            {"id": "1001", "supplies": "a unit a mission places", "title": "India Navy"},
            {"id": "1002", "supplies": "a unit a mission places", "title": "Z-21"},
            {"id": "1003", "supplies": "a unit a mission places", "title": "Movers"},
        ],
        "titles": {"1001": "India Navy", "1002": "Z-21", "1003": "Movers"},
        "units": {
            "vessels/ins_d63": {"unit": "ins_d63", "supplier": "1001", "mno_copy": False,
                                "uses": 3, "examples": ["campaigns/x/missions/a.ini"]},
            "vessels/ins_d66": {"unit": "ins_d66", "supplier": "1001", "mno_copy": False,
                                "uses": 1, "examples": ["campaigns/x/missions/b.ini"]},
            "aircraft/plan_z-21": {"unit": "plan_z-21", "supplier": "1002", "mno_copy": False,
                                   "uses": 2, "examples": ["campaigns/x/missions/c.ini"]},
            "aircraft/moved_jet": {"unit": "moved_jet", "supplier": "1003", "mno_copy": False,
                                   "uses": 1, "examples": ["campaigns/x/missions/d.ini"]},
            "vessels/edited_hull": {"unit": "edited_hull", "supplier": "1003", "mno_copy": True,
                                    "uses": 1, "examples": ["campaigns/x/missions/e.ini"]},
            "ammunition/kept_round": {"unit": "kept_round", "supplier": "1003", "mno_copy": False,
                                      "uses": 1, "examples": ["aircraft_overwrite/y_SEST_stat.ini"]},
        },
    }


class Findings(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.ws = Path(self.tmp.name)
        # India Navy renamed ins_d63 -> ins_ddg_kolkata and dropped nothing else.
        write(self.ws / "1001/vessels/ins_ddg_kolkata.ini", "[General]\n")
        write(self.ws / "1001/vessels/ins_d66.ini", "[General]\n")
        write(self.ws / "1001/vessels/ins_d66_variants.ini", "[Variant1]\n")
        # 1002 (the Z-21) is gone. 1003 moved its jet to the loader's folder (any item counts).
        write(self.ws / "1003/ammunition/kept_round.ini", "[General]\n")
        write(self.ws / f"{ww.MNO_LOADER}/aircraft/moved_jet.ini", "[General]\n")
        self.index = fixture_index()

    def tearDown(self):
        self.tmp.cleanup()

    def test_each_finding(self):
        f = ww.check_workshop(self.index, self.ws)
        self.assertEqual([m["id"] for m in f["missing"]], ["1002"])
        broken = {b["unit"]: b for b in f["broken"]}
        self.assertEqual(set(broken), {"ins_d63", "plan_z-21"})
        self.assertTrue(broken["plan_z-21"].get("supplier_missing"))
        # The nearest names the supplier has now are offered (here, ins_d66).
        self.assertIn("ins_d66", broken["ins_d63"]["nearest"])
        self.assertEqual([m["unit"] for m in f["moved"]], ["moved_jet"])
        self.assertEqual(f["moved"][0]["now_in"], [ww.MNO_LOADER])
        self.assertEqual([c["unit"] for c in f["copies"]], ["edited_hull"])
        self.assertEqual(f["updated"], [])

    def test_exit_code(self):
        f = ww.check_workshop(self.index, self.ws)
        self.assertEqual(ww.print_check(f, self.index), 1)
        write(self.ws / "1002/aircraft/plan_z-21.ini", "[General]\n")
        write(self.ws / "1001/vessels/ins_d63.ini", "[General]\n")
        write(self.ws / "1003/aircraft/moved_jet.ini", "[General]\n")
        write(self.ws / "1003/vessels/edited_hull.ini", "[General]\n")
        f = ww.check_workshop(self.index, self.ws)
        self.assertEqual((f["missing"], f["broken"], f["moved"], f["copies"]), ([], [], [], []))
        self.assertEqual(ww.print_check(f, self.index), 0)

    def test_updated_uses_the_capture_fingerprint(self):
        fp, _ = ww.fingerprint(self.ws / "1001")
        fps = {"1001": {"fingerprint": fp}, "1003": {"fingerprint": "0" * 64}}
        f = ww.check_workshop(self.index, self.ws, fps)
        self.assertEqual([u["id"] for u in f["updated"]], ["1003"])

    def test_case_insensitive_like_the_game(self):
        write(self.ws / "1002/Aircraft/PLAN_Z-21.INI", "[General]\n")
        f = ww.check_workshop(self.index, self.ws)
        self.assertNotIn("plan_z-21", {b["unit"] for b in f["broken"]})


class SameHashAsTheExport(unittest.TestCase):
    def test_fingerprint_matches_fingerprint_mods(self):
        self.assertEqual(ww.FP_EXTS, fingerprint_mods.EXTS)
        self.assertEqual(ww.FP_MAX_BYTES, fingerprint_mods.MAX_BYTES)
        self.assertEqual(ww.FP_RUNTIME_FILES, fingerprint_mods.RUNTIME_FILES)
        with tempfile.TemporaryDirectory() as t:
            d = Path(t)
            write(d / "vessels/a.ini", "x=1\n")
            write(d / "Notes.TXT", "hello\n")
            write(d / "model.obj", "binary-ish\n")
            self.assertEqual(ww.fingerprint(d), fingerprint_mods.fingerprint(d))


class Online(unittest.TestCase):
    COLLECTION = (
        '<div id="sharedfile_1001" class="collectionItem"><div class="workshopItem">'
        '<a href="x"><div class="workshopItemTitle">India Navy</div></a></div>'
        '<div id="sharedfile_1003" class="collectionItem">'
        '<div class="workshopItemTitle">Movers &amp; Shakers</div></div>'
        f'<div id="sharedfile_{ww.MNO_LOADER}"><div class="workshopItemTitle">MNO Loader</div></div>'
    )
    BROWSE = ('{\\"publishedfileid\\":\\"1001\\",\\"creator\\":\\"7656\\",\\"consumer_appid\\":1286220,'
              '\\"title\\":\\"India Navy\\",\\"banned\\":false,\\"time_created\\":1,\\"time_updated\\":2000},'
              '{\\"publishedfileid\\":\\"9999\\",\\"creator\\":\\"7656\\",\\"consumer_appid\\":1286220,'
              '\\"title\\":\\"Other\\",\\"banned\\":false,\\"time_created\\":1,\\"time_updated\\":500}')

    def fetch(self, url, data=None):
        if "filedetails" in url:
            return self.COLLECTION
        return self.BROWSE if "p=1&" in url else ""

    def test_parsers(self):
        self.assertEqual(ww.parse_collection(self.COLLECTION),
                         {"1001": "India Navy", "1003": "Movers & Shakers", ww.MNO_LOADER: "MNO Loader"})
        rows = ww.parse_browse(self.BROWSE)
        self.assertEqual([(r["publishedfileid"], r["time_updated"]) for r in rows],
                         [("1001", 2000), ("9999", 500)])

    def test_community_report(self):
        seen = {"1001": "India Navy", "1003": "Movers"}
        gone, renamed, updated, titles = ww.community_report(fixture_index(), 1000, fetch=self.fetch,
                                                             pause=0, seen=seen)
        self.assertEqual([g["id"] for g in gone], ["1002"])
        # Retitled only against Steam's last-seen title, never against MNO's curated name.
        self.assertEqual([(r["id"], r["now"]) for r in renamed], [("1003", "Movers & Shakers")])
        self.assertEqual(titles["1003"], "Movers & Shakers")
        self.assertEqual([u["id"] for u in updated], ["1001"])

    def test_api_report(self):
        def fetch(url, data=None):
            return json.dumps({"response": {"publishedfiledetails": [
                {"publishedfileid": "1001", "result": 1, "title": "India Navy", "time_updated": 2000,
                 "visibility": 0, "banned": False},
                {"publishedfileid": "1002", "result": 9},
                {"publishedfileid": "1003", "result": 1, "title": "Movers", "time_updated": 10,
                 "visibility": 2, "banned": False},
                {"publishedfileid": ww.MNO_LOADER, "result": 1, "title": "MNO Loader",
                 "time_updated": 10, "visibility": 0},
            ]}})
        gone, renamed, updated, titles = ww.api_report(fixture_index(), 1000, fetch=fetch)
        self.assertEqual(renamed, [])
        self.assertEqual([g["id"] for g in gone], ["1002", "1003"])
        self.assertEqual([u["id"] for u in updated], ["1001"])


class CommittedIndex(unittest.TestCase):
    def test_index_is_current(self):
        """data/workshop-watch.json must match what the shipped files name today."""
        expected = json.dumps(ww.build_index(), indent=1, ensure_ascii=False) + "\n"
        self.assertEqual(ww.INDEX.read_text(encoding="utf-8"), expected,
                         "run: python3 tools/workshop_watch.py index")

    def test_index_covers_the_required_items(self):
        data = json.loads(ww.INDEX.read_text(encoding="utf-8"))
        ids = {r["id"] for r in data["required"]}
        self.assertEqual(len(ids), len(data["required"]))
        self.assertNotIn(ww.MNO_ITEM, ids)
        self.assertNotIn("3774746803", ids, "the Z-21 left the Workshop on 17 Dec 2026")
        for key, u in data["units"].items():
            self.assertIn(u["supplier"], ids, key)


if __name__ == "__main__":
    unittest.main()
