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


class RenamesByContent(unittest.TestCase):
    """A unit renamed upstream is found by what its file says, not its name:
    the owner should not have to report renames (19 Dec 2026)."""

    HULL = ("[General]\nUnitType=Vessel\nLength=163.0   // m\nBeam=17.4\n"
            "[WeaponSystem1]\nSystemName=BrahMos_VLS\nAmmunition=ind_brahmos\n"
            "[WeaponSystem2]\nSystemName=Barak8_VLS\nAmmunition=ind_barak8\n"
            "[Sensors]\nRadar1=ind_mf-star\nSonar1=ind_humsa\n")

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        root = Path(self.tmp.name)
        self.ws, self.mods = root / "ws", root / "mods"
        write(self.mods / "1001/vessels/ins_d63.ini", self.HULL)
        # v2 renamed the file and fixed one value; a sister ship shares less.
        write(self.ws / "1001/vessels/ins_ddg_kolkata.ini", self.HULL.replace("Beam=17.4", "Beam=17.40 // fixed"))
        write(self.ws / "1001/vessels/ins_ddg_visakhapatnam.ini",
              self.HULL.replace("163.0", "164.0").replace("ind_humsa", "ind_humsa_ng").replace("Barak8_VLS", "Barak8ER_VLS"))
        write(self.ws / "1001/vessels/ins_d66.ini", "[General]\nUnitType=Vessel\n")
        self.index = fixture_index()
        ww._LINE_CACHE.clear()

    def tearDown(self):
        self.tmp.cleanup()

    def test_rename_found_by_content(self):
        f = ww.check_workshop(self.index, self.ws, mods=self.mods)
        b = {x["unit"]: x for x in f["broken"]}["ins_d63"]
        self.assertEqual(b["renamed_to"]["unit"], "ins_ddg_kolkata")
        self.assertEqual(b["renamed_to"]["item"], "1001")
        self.assertEqual(b["renamed_to"]["alias"], "vessels/ins_d63.ini = #!alias vessels/ins_ddg_kolkata.ini")
        self.assertGreaterEqual(b["renamed_to"]["shared"], ww.RENAME_MIN_SHARED)
        self.assertEqual(ww.print_check(f, self.index), 1, "still action needed: MNO must ship the alias")

    def test_a_sister_ship_is_not_a_rename(self):
        (self.ws / "1001/vessels/ins_ddg_kolkata.ini").unlink()
        f = ww.check_workshop(self.index, self.ws, mods=self.mods)
        b = {x["unit"]: x for x in f["broken"]}["ins_d63"]
        self.assertNotIn("renamed_to", b, "a class sister shares too little to call it a rename")

    def test_moved_to_another_item_and_renamed(self):
        (self.ws / "1001/vessels/ins_ddg_kolkata.ini").rename(self.ws / "1001/vessels/x.txt")
        write(self.ws / "1003/vessels/kolkata_2027.ini", self.HULL)
        f = ww.check_workshop(self.index, self.ws, mods=self.mods)
        b = {x["unit"]: x for x in f["broken"]}["ins_d63"]
        self.assertEqual((b["renamed_to"]["item"], b["renamed_to"]["unit"]), ("1003", "kolkata_2027"))

    def test_a_sibling_the_item_already_had_is_not_a_rename(self):
        # Hull-number twins are often byte-for-byte the same data.
        write(self.mods / "1001/vessels/ins_d64.ini", self.HULL)
        write(self.ws / "1001/vessels/ins_d64.ini", self.HULL)
        (self.ws / "1001/vessels/ins_ddg_kolkata.ini").unlink()
        f = ww.check_workshop(self.index, self.ws, mods=self.mods)
        b = {x["unit"]: x for x in f["broken"]}["ins_d63"]
        self.assertNotIn("renamed_to", b, "ins_d64 was there at capture: a twin, not the renamed ins_d63")

    def test_names_mno_already_uses_are_not_candidates(self):
        write(self.ws / "1001/vessels/ins_d66.ini", self.HULL)
        (self.ws / "1001/vessels/ins_ddg_kolkata.ini").unlink()
        f = ww.check_workshop(self.index, self.ws, mods=self.mods)
        b = {x["unit"]: x for x in f["broken"]}["ins_d63"]
        self.assertNotIn("renamed_to", b, "ins_d66 is a unit MNO names already, not a new name")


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


ACF = '''"AppWorkshop"
{
	"appid"		"1286220"
	"WorkshopItemsInstalled"
	{
		"%(loader)s"	{ "size" "1" }
		"%(mno)s"	{ "size" "1" }
		"1001"	{ "size" "1" }
		"1003"	{ "size" "1" }
		"2001"	{ "size" "1" }
		"2002"	{ "size" "1" }
		"2003"	{ "size" "1" }
		"9001"	{ "size" "1" }
	}
	"WorkshopItemDetails"
	{
		"%(loader)s"	{ "subscribedby" "1" }
		"%(mno)s"	{ "subscribedby" "1" }
		"1001"	{ "subscribedby" "1" }
		"1003"	{ "subscribedby" "1" }
		"2001"	{ "subscribedby" "1" }
		"2002"	{ "subscribedby" "1" }
		"2003"	{ "subscribedby" "1" }
		"2004"	{ "subscribedby" "1" }
		"9001"	{ "subscribedby" "1" }
		"9002"	{ "manifest" "5" }
	}
}
''' % {"loader": ww.MNO_LOADER, "mno": ww.MNO_ITEM}

USERSETTINGS = """[General]
Foo=1
[LoadOrder]
Mod2Directory=%(mno)s,True,%(mno)s
Mod1Directory=%(loader)s,True,%(loader)s
Mod3Directory=1001,True,1001
Mod4Directory=1003,False,1003
Mod5Directory=2001,True,2001
Mod6Directory=1002,False,1002
Mod7Directory=SEST_Integration,False,0
NumberOfModFiles=7
[AutoGen]
Mod9Directory=7777,True,7777
""" % {"loader": ww.MNO_LOADER, "mno": ww.MNO_ITEM}


class Subscriptions(unittest.TestCase):
    """A PC with every kind of item the report sorts (invented ids).

    1001 required, ticked; 1002 required, not subscribed (MISSING); 1003
    required, unticked (OFF); 2001 extra, ticked (EXTRA ON); 2002 extra, off;
    2003 extra kept on purpose; 2004 subscribed, not downloaded; 9001 retired
    and still subscribed; 9002 retired, unsubscribed, folder left behind;
    _old a non-Workshop folder; SEST_Integration a local load-order entry."""

    def setUp(self):
        self.subscribed, self.installed = ww.read_subscriptions(ACF)
        self.load_order = ww.read_load_order(USERSETTINGS)
        folders = {k: "" for k in self.installed}
        folders.update({"9002": "", "_old": ""})
        retired = {"9001": {"id": "9001", "why": "replaced", "since": "1.2"},
                   "9002": {"id": "9002", "title": "Old pack", "why": "replaced by MNO", "since": "1.0"}}
        self.rep = ww.subscription_report(fixture_index(), self.subscribed, self.installed, folders,
                                          self.load_order, retired, {"2003": "study"}, {"2001": "Extra jet"})

    def ids(self, key):
        return [r["id"] for r in self.rep[key]]

    def test_vdf_reads_subscribers_only(self):
        self.assertIn("2004", self.subscribed)
        self.assertNotIn("9002", self.subscribed)  # entry without subscribedby
        self.assertEqual(len(self.installed), 8)

    def test_load_order_is_sorted_and_only_from_its_section(self):
        self.assertEqual(self.load_order[0], (ww.MNO_LOADER, True))
        self.assertEqual(self.load_order[1], (ww.MNO_ITEM, True))
        self.assertNotIn(("7777", True), self.load_order)
        self.assertEqual(len(self.load_order), 7)

    def test_categories(self):
        self.assertEqual(self.ids("missing"), ["1002"])
        self.assertEqual(self.ids("off"), ["1003"])
        self.assertEqual(self.ids("extra_on"), ["2001"])
        self.assertEqual(self.ids("extra_off"), ["2002", "2004"])
        self.assertEqual(self.ids("kept"), ["2003"])
        self.assertEqual(self.ids("retired"), ["9001"])
        self.assertEqual(self.ids("leftover"), ["9002", "_old"])
        self.assertEqual(self.ids("not_on_disk"), ["2004"])
        self.assertEqual(self.ids("stale_load_order"), ["1002", "SEST_Integration"])
        self.assertEqual(self.rep["ok"], 3)  # Loader, MNO, 1001

    def test_titles_and_links(self):
        extra = self.rep["extra_on"][0]
        self.assertEqual(extra["title"], "Extra jet")
        self.assertTrue(extra["url"].endswith("?id=2001"))
        self.assertEqual(self.rep["leftover"][0]["title"], "Old pack")
        self.assertEqual(self.rep["leftover"][1]["url"], "")

    def test_exit_code(self):
        import contextlib
        import io
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(ww.print_subscriptions(self.rep), 1)
            clean = dict(self.rep, missing=[], off=[])
            self.assertEqual(ww.print_subscriptions(clean), 0)

    def test_keep_accepts_ids_lists_and_files(self):
        with tempfile.TemporaryDirectory() as tmp:
            f = Path(tmp) / "keep.txt"
            f.write_text("# study\n3820272150  # Pacific 2027\n\n3855294021\n", encoding="utf-8")
            keep = ww.read_keep(["111,222", str(f)])
        self.assertEqual(sorted(keep), ["111", "222", "3820272150", "3855294021"])
        self.assertEqual(keep["3820272150"], "Pacific 2027")


ITEM_PAGE = """<div class="workshopItemTitle">Big campaign</div>
<div class="requiredItemsContainer" id="RequiredItems">
  <a href="https://steamcommunity.com/workshop/filedetails/?id=2002" target="_blank" data-subscribed="0">
    <div class="requiredItem">
      Needed sub &amp; more		</div>
  </a>
  <a href="https://steamcommunity.com/workshop/filedetails/?id=5555" target="_blank" data-subscribed="0">
    <div class="requiredItem">Absent pack</div>
  </a>
</div>
<!-- created by -->
<a href="https://steamcommunity.com/workshop/filedetails/?id=7777"><div class="requiredItem">not a requirement</div></a>
"""


class OtherModsRequirements(unittest.TestCase):
    """Another subscribed mod's Steam Required Items outrank "extra" and
    "retired": the 19 Dec 2026 mix-up (Pacific 2027 needs its Extras and the
    JMSDF packs, which only overlapped with MNO) cannot recur."""

    def report(self, requires):
        subscribed, installed = ww.read_subscriptions(ACF)
        folders = {k: "" for k in installed}
        retired = {"9001": {"id": "9001", "why": "replaced", "since": "1.2"}}
        return ww.subscription_report(fixture_index(), subscribed, installed, folders,
                                      ww.read_load_order(USERSETTINGS), retired, {"2003": "study"},
                                      {"2001": "Extra jet", "2003": "Big campaign"}, requires)

    def test_parse_required_items(self):
        self.assertEqual(ww.parse_required_items(ITEM_PAGE),
                         [("2002", "Needed sub & more"), ("5555", "Absent pack")])
        self.assertEqual(ww.parse_required_items('<div class="workshopItemTitle">x</div>'), [])
        self.assertIsNone(ww.parse_required_items("<html>Sign in</html>"))

    def test_fetch_failure_is_unknown_not_empty(self):
        def boom(url):
            raise OSError("no route")
        self.assertEqual(ww.fetch_requirements(["2003"], fetch=boom, pause=0), {"2003": None})
        self.assertEqual(ww.fetch_requirements(["2003"], fetch=lambda u: ITEM_PAGE, pause=0)["2003"][0][0],
                         "2002")

    def test_needed_items_are_never_removable(self):
        rep = self.report({"2003": ww.parse_required_items(ITEM_PAGE),
                           "2001": [("9001", "Retired thing")], "2002": []})
        ids = lambda key: [r["id"] for r in rep[key]]
        self.assertEqual(ids("needed"), ["2002", "9001"])
        self.assertNotIn("2002", ids("extra_off"))
        self.assertEqual(ids("retired"), [])
        self.assertIn("required by Big campaign", rep["needed"][0]["why"])
        self.assertIn("MNO itself no longer uses it", rep["needed"][1]["why"])
        self.assertEqual(ids("missing_for_others"), ["5555"])
        self.assertEqual(rep["missing_for_others"][0]["title"], "Absent pack")
        self.assertTrue(rep["requirements_checked"])

    def test_unchecked_says_so(self):
        import contextlib
        import io
        for requires, words in ((None, "NOT checked"), ({"2003": None}, "Could not read")):
            rep = self.report(requires)
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                ww.print_subscriptions(rep)
            self.assertIn(words, out.getvalue())
            self.assertNotIn("safe to unsubscribe", out.getvalue())


class RetiredList(unittest.TestCase):
    def test_retired_items_are_not_required(self):
        index = ww.load_index()
        required = {r["id"] for r in index["required"]} | set(index["loaders"]) | {ww.MNO_ITEM}
        retired = ww.load_retired()
        self.assertTrue(retired)
        self.assertEqual(sorted(set(retired) & required), [],
                         "data/workshop-retired.json lists an item MNO still requires")
        for wid, r in retired.items():
            self.assertTrue(wid.isdigit() and r.get("why") and r.get("since"), wid)
