"""GCO's look for Dynamic Campaign Mod's commanders (build_gco_commanders.py).

The source (integration/world-sandbox/gco_commanders/commanders.json) hides
DCM portraits, adds SEST's own and rewords DCM's traits and navies for Global
Command Operations; the SEST runtime (WorldCommanders.cs) applies it in
memory. These check the source against DCM's book as taken in
(mods-source/3813157776), that the builder refuses what the runtime could not
apply, and that the shipped manifest is what the builder writes now.
"""
import copy
import importlib.util
import io
import json
import re
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILDER = ROOT / "integration/world-sandbox/build_gco_commanders.py"
SHIPPED = ROOT / "integration/world-sandbox/SEST_World_Campaign/gco_commanders"
DCM = ROOT / "mods-source/3813157776"
RUNTIME = ROOT / "integration/beta-feature-parity/runtime"

spec_ = importlib.util.spec_from_file_location("build_gco_commanders", BUILDER)
build = importlib.util.module_from_spec(spec_)
spec_.loader.exec_module(build)
tool_ = importlib.util.spec_from_file_location("make_gco_portrait", ROOT / "integration/world-sandbox/make_gco_portrait.py")
tool = importlib.util.module_from_spec(tool_)
tool_.loader.exec_module(tool)
cutter_ = importlib.util.spec_from_file_location("cut_gco_sheet", ROOT / "integration/world-sandbox/cut_gco_sheet.py")
cutter = importlib.util.module_from_spec(cutter_)
cutter_.loader.exec_module(cutter)
sys.path.insert(0, str(ROOT / "integration/world-sandbox"))
retake_ = importlib.util.spec_from_file_location("take_redrawn_portraits", ROOT / "integration/world-sandbox/take_redrawn_portraits.py")
retake = importlib.util.module_from_spec(retake_)
retake_.loader.exec_module(retake)
sys.path.pop(0)


def source():
    return json.loads((build.SOURCE / "commanders.json").read_text(encoding="utf-8"))


class GcoCommanders(unittest.TestCase):
    def test_source_checks_clean(self):
        self.assertEqual(build.check(source()), [])

    def test_shipped_manifest_is_current(self):
        spec = source()
        self.assertEqual((SHIPPED / "manifest.json").read_text(encoding="utf-8"), build.manifest_text(spec))
        self.assertEqual((SHIPPED / "GCO-COMMANDERS-READ-ME.txt").read_text(encoding="utf-8"), build.readme_text(spec))
        own = sorted(p.name for p in SHIPPED.glob("mno_*"))
        self.assertEqual(own, sorted(p["file"] for p in spec["portraits"]))

    def test_owner_examples_are_hidden(self):
        hidden = {h["file"] for h in source()["dcmPortraits"]["hide"]}
        # The owner's Portrait 13 (flight suit) and Portrait 17 (ball cap): the
        # Career page numbers a navy's pictures in manifest order.
        usn = [p["file"] for p in json.loads((DCM / "portraits/manifest.json").read_text(encoding="utf-8"))["portraits"] if p.get("navy") == "usn"]
        self.assertIn(usn[12], hidden)
        self.assertIn(usn[16], hidden)

    def test_every_navy_keeps_a_picture(self):
        spec = source()
        dcm = json.loads((DCM / "portraits/manifest.json").read_text(encoding="utf-8"))["portraits"]
        hidden = {h["file"] for h in spec["dcmPortraits"]["hide"] if not h.get("fallback")}
        for navy in {p["navy"] for p in dcm}:
            left = [p for p in dcm if p["navy"] == navy and p["file"] not in hidden]
            self.assertTrue(left, navy)

    def test_traits_keep_what_they_do(self):
        # Words only: the runtime copies a trait and sets name, text and enemyText.
        traits = {t["id"]: t for t in json.loads((DCM / "commanders/traits.json").read_text(encoding="utf-8"))["traits"]}
        for tid, words in source()["traits"].items():
            self.assertLessEqual(set(words), {"name", "text", "enemyText"}, tid)
            if "enemyText" in words:
                self.assertNotRegex(words["enemyText"], r"\b(he|his|him)\b", tid)
                # The enemy line keeps DCM's style prefix (Bold/Careful) or the trait's own name.
                self.assertTrue(words["enemyText"].startswith((words.get("name", traits[tid]["name"]) + ":", "Sends boats:")), tid)
        for numbers in ("50 nm", "one combat air patrol pair"):
            self.assertIn(numbers, source()["traits"]["missile_adherent"]["text"])

    def test_refusals(self):
        bad = copy.deepcopy(source())
        bad["dcmPortraits"]["hide"].append({"file": "usn_99.png", "sha256": "0" * 64, "why": "x"})
        bad["traits"]["laser_ace"] = {"name": "Laser ace"}
        bad["traits"]["aggressive"] = {"weight": 2}
        bad["navies"]["indian"] = {"name": "Indian Navy"}
        for h in bad["dcmPortraits"]["hide"]:
            h.pop("fallback", None)
        bad["portraits"] = [p for p in bad["portraits"] if p["navy"] != "rcn"]
        bad["portraits"].append({"navy": "rn", "file": "rn_06.png"})
        problems = "\n".join(build.check(bad))
        for expected in ("usn_99.png is not in DCM's", "laser_ace is not a DCM trait", "aggressive gives ['weight']",
                         "indian is not a DCM navy id", "navy rcn would have no portrait left",
                         "rn_06.png': name it mno_", "rn_06.png: no credit", "kind is not painting"):
            self.assertIn(expected, problems)

    def test_added_navies(self):
        dcm = {n for navy in json.loads((DCM / "commanders/navies.json").read_text(encoding="utf-8"))["navies"] for n in navy["nations"]}
        campaign = json.loads((ROOT / "integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json").read_text(encoding="utf-8"))
        added = [n for navy in source()["addNavies"] for n in navy["nations"]]
        missing = {n for side in campaign["sides"] for n in side["nations"]} - dcm
        # Russia takes DCM's Soviet navy (WorldRussianNavy.cs).
        self.assertEqual(sorted(added), sorted(missing - {"Russia"}))
        bad = copy.deepcopy(source())
        bad["addNavies"][0].update(id="usn", nations=["US"])
        bad["addNavies"][1]["ranks"].pop("flag1")
        bad["addNavies"][2]["first"] = ["Somchai"]
        problems = "\n".join(build.check(bad))
        for expected in ("'usn' is not a new id", "nation US is missing or has the navy usn", "ranks are captain", "first needs ten names"):
            self.assertIn(expected, problems)

    def test_own_photo_licence_and_provenance_refusals(self):
        bad = copy.deepcopy(source())
        bad["portraits"].append({"navy": "rn", "file": "mno_rn_90.png", "kind": "photograph", "credit": "x",
                                 "licence": "CC BY-NC-SA 4.0", "source": "http://example.org/x.jpg"})
        bad["portraits"].append({"navy": "rn", "file": "mno_rn_91.png", "kind": "photograph", "credit": "x",
                                 "licence": "CC BY-ND 4.0", "source": "https://example.org/y", "sourceSha256": "0" * 64,
                                 "crop": [0, 0, 400, 400], "sourceFile": "http://example.org/y-960px.jpg"})
        problems = "\n".join(build.check(bad))
        for expected in ("mno_rn_90.png: licence 'CC BY-NC-SA 4.0' is not one", "mno_rn_90.png: source is not the https",
                         "mno_rn_90.png: no sourceSha256", "mno_rn_90.png: no crop", "mno_rn_91.png: licence 'CC BY-ND 4.0'",
                         "mno_rn_91.png: crop 400 x 400 is not 4:5", "mno_rn_91.png is not beside commanders.json",
                         "mno_rn_91.png: sourceFile is not the https"):
            self.assertIn(expected, problems)

    def test_portrait_tool_makes_a_checked_entry(self):
        from PIL import Image
        original = Image.new("RGB", (1200, 1600))
        original.putdata([((x * 7) % 256, (y * 3) % 256, (x + y) % 256) for y in range(1600) for x in range(1200)])
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            original.save(tmp / "original.jpg", quality=90)
            first = io.StringIO()
            args = [str(tmp / "original.jpg"), "mno_rn_01.png", "--box", "300,200,500,500", "--navy", "rn",
                    "--rank", "vice_admiral", "--from", "2019", "--credit", "Test photographer",
                    "--licence", "CC BY 4.0", "--source", "https://commons.wikimedia.org/wiki/File:Test.jpg",
                    "--subject", "Vice Admiral Test", "--out", str(tmp),
                    "--source-file", "https://upload.wikimedia.org/wikipedia/commons/thumb/0/00/Test.jpg/960px-Test.jpg"]
            stdout = sys.stdout
            try:
                sys.stdout = first
                tool.main(args)
            finally:
                sys.stdout = stdout
            entry = json.loads(first.getvalue())
            png = (tmp / "mno_rn_01.png").read_bytes()
            self.assertEqual(build.png_size(png), build.SIZE)
            self.assertEqual(entry["crop"], [300, 138, 500, 625])
            self.assertTrue(entry["sourceFile"].startswith("https://upload.wikimedia.org/"))
            self.assertEqual(tool.make(tmp / "original.jpg", [300, 200, 500, 500])[0], png)
            with self.assertRaises(ValueError):
                tool.make(tmp / "original.jpg", [0, 0, 120, 150])
            spec = copy.deepcopy(source())
            spec["portraits"] = [entry]
            spec["women"] = {}
            spec["dcmPortraits"]["hide"] = [h for h in spec["dcmPortraits"]["hide"] if h["why"] != build.PHOTOGRAPHED]
            saved = build.SOURCE
            try:
                build.SOURCE = tmp
                self.assertEqual(build.check(spec), [])
            finally:
                build.SOURCE = saved
            readme = " ".join(build.readme_text(spec).split())
            self.assertIn("mno_rn_01.png: photograph of Vice Admiral Test by Test photographer, CC BY 4.0", readme)
            self.assertIn("https://commons.wikimedia.org/wiki/File:Test.jpg", readme)
            self.assertIn("cropped and scaled to 384 x 480", readme)

    def test_paintings_are_the_sheets_faces(self):
        # sheets.json is what cut_gco_sheet.py cuts by: the same faces, women and corrections as the entries.
        spec, book = source(), json.loads((build.SOURCE / "sheets.json").read_text(encoding="utf-8"))
        self.assertEqual((build.SOURCE / "sheets.json").read_text(encoding="utf-8"), cutter.sheets_text(book))
        expected = {}
        for sheet in book["sheets"]:
            for row in filter(None, sheet["rows"]):
                self.assertLessEqual(set(row), {"navy", "faces", "women", "skip", "crowns", "marks", "boards", "stars"})
                self.assertEqual(("navy" in row) + ("faces" in row), 1)
                edited = {at for edit in ("crowns", "marks", "boards", "stars") for at in row.get(edit, {})}
                faces = row.get("faces") or [[row["navy"], place] for place in range(1, 8)]
                self.assertLessEqual(len(faces), 7)
                for at, (navy, place) in enumerate(faces, 1):
                    if str(at) not in row.get("skip", {}) and navy not in book["photographs"] and navy not in retake.SHEETS:
                        name = f"mno_{navy}_{place:02d}.jpg"
                        self.assertNotIn(name, expected)
                        expected[name] = (navy, sheet["name"], sheet["sha256"], at in row.get("women", [6, 7]), str(at) in edited)
        for navy, (name, sha) in retake.SHEETS.items():
            expected.update({f"mno_{navy}_{n:02d}.jpg": (navy, name, sha, n > 5, False) for n in range(1, 8)})
        painted = {p["file"]: (p["navy"], p["source"], p["sourceSha256"], p.get("sex") == "f", "edited" in p)
                   for p in spec["portraits"] if p["kind"] == "painting"}
        self.assertEqual(painted, expected)
        campaign = json.loads((ROOT / "integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028/campaign.json").read_text(encoding="utf-8"))
        navy_of = {n: v["id"] for v in json.loads((DCM / "commanders/navies.json").read_text(encoding="utf-8"))["navies"] + spec["addNavies"] for n in v["nations"]}
        nations = {n for side in campaign["sides"] for n in side["nations"]}
        # Every nation has its seven painted officers, or photographs (Russia wears DCM's Soviet navy, soviet).
        self.assertEqual({p[0] for p in painted.values()} | set(book["photographs"]), {navy_of.get(n, "soviet") for n in nations})
        self.assertEqual({len([p for p in painted.values() if p[0] == navy]) for navy in {p[0] for p in painted.values()}}, {7})

    def test_redrawn_portraits_keep_their_credits(self):
        spec = source()
        self.assertEqual({p.get("redrawn") for p in spec["portraits"]}, build.REDRAWN)
        readme = build.readme_text(spec)
        flat = " ".join(readme.split())
        photographs = [p for p in spec["portraits"] if p["kind"] == "photograph"]
        shared = [p for p in photographs if "BY-SA" in p["licence"]]
        self.assertEqual((len(photographs), len(shared)), (176, 20))
        for p in photographs:
            line = flat.split(f"{p['file']}: ")[1].split(" mno_")[0]
            for part in (p["subject"], p["credit"], p["licence"], build.LICENCES[p["licence"]], p["source"], "redrawn with"):
                self.assertIn(" ".join(part.split()), line)
            self.assertEqual("This portrait is shared under CC BY-SA 4.0" in line, p in shared, p["file"])
        self.assertIn("does not imply or constitute DoW endorsement", flat)
        for name in ("integration/edition/overrides/CREDITS.txt", "integration/edition/overrides/DISTRIBUTION-SCOPE.txt"):
            words = " ".join((ROOT / name).read_text(encoding="utf-8").split())
            self.assertIn("CC BY-SA 4.0", words)
            self.assertRegex(words, r"[Tt]he 20 made from share-alike photographs")
        bad = copy.deepcopy(spec)
        bad["portraits"][0]["redrawn"] = "x"
        self.assertIn("redrawn is not one of", "\n".join(build.check(bad)))

    def test_photographed_navies_have_only_photographs(self):
        spec, book = source(), json.loads((build.SOURCE / "sheets.json").read_text(encoding="utf-8"))
        photographs = [p for p in spec["portraits"] if p["kind"] == "photograph"]
        self.assertEqual({p["navy"] for p in photographs}, set(book["photographs"]))
        self.assertNotIn("Sokolov", " ".join(p["subject"] for p in photographs))
        dcm = json.loads((DCM / "portraits/manifest.json").read_text(encoding="utf-8"))["portraits"]
        hidden = {h["file"] for h in spec["dcmPortraits"]["hide"]}
        self.assertEqual([p["file"] for p in dcm if p["navy"] in book["photographs"] and p["file"] not in hidden], [])
        for navy in book["photographs"]:
            self.assertGreaterEqual(len([p for p in photographs if p["navy"] == navy]), 3, navy)
        bad = copy.deepcopy(spec)
        bad["portraits"].append(dict(bad["portraits"][-1], navy="rn", file="mno_rn_91.jpg"))
        bad["portraits"] = [p for p in bad["portraits"] if p["navy"] != "plan"]
        problems = "\n".join(build.check(bad))
        self.assertIn("navy rn has both photographs and paintings", problems)
        self.assertIn("plan_02.png is hidden for photographs its navy does not have", problems)

    def test_cutting_a_sheet(self):
        from PIL import Image, ImageDraw
        image = Image.new("RGB", (1500, 700), (30, 34, 44))
        draw = ImageDraw.Draw(image)
        for row in range(2):
            for column in range(7):
                x, y = 10 + column * 212, 10 + row * 345
                draw.rectangle((x, y, x + 199, y + 330), fill=(120, 110, 100))
        data = io.BytesIO()
        image.save(data, "PNG")
        sheet = {"name": "s.png", "sha256": "0" * 64, "rows": [None, {"navy": "plan", "women": [3], "skip": {"1": "x"}}]}
        made = [entry for entry, _ in cutter.cut(data.getvalue(), sheet)]
        self.assertEqual([p["file"] for p in made], [f"mno_plan_{n:02d}.jpg" for n in range(2, 8)])
        self.assertEqual([p["file"] for p in made if p.get("sex") == "f"], ["mno_plan_03.jpg"])
        self.assertEqual(made[0]["crop"][2] * 5, made[0]["crop"][3] * 4)
        # A row of officers from several nations: each takes the place it is given in its own nation's row.
        faces = [["uae", 1], ["plan", 5], ["uae", 6], ["rn", 2], ["rn", 3], ["rn", 4], ["rn", 5]]
        mixed = [entry for entry, _ in cutter.cut(data.getvalue(), dict(sheet, rows=[None, {"faces": faces, "women": [3], "skip": {"7": "x"}}]))]
        self.assertEqual([p["file"] for p in mixed], ["mno_uae_01.jpg", "mno_plan_05.jpg", "mno_uae_06.jpg", "mno_rn_02.jpg", "mno_rn_03.jpg", "mno_rn_04.jpg"])
        self.assertEqual([p["navy"] for p in mixed if p.get("sex") == "f"], ["uae"])
        self.assertEqual([p["crop"] for p in mixed[1:]], [p["crop"] for p in made[:5]])
        with self.assertRaises(ValueError):
            cutter.cut(data.getvalue(), dict(sheet, rows=[None, None, {"navy": "plan"}]))
        # Four larger faces in two rows of two; the row says how many there are.
        small = Image.new("RGB", (1000, 1240), (30, 34, 44))
        for row in range(2):
            for column in range(2):
                x, y = 20 + column * 490, 20 + row * 610
                ImageDraw.Draw(small).rectangle((x, y, x + 469, y + 589), fill=(120, 110, 100))
        data = io.BytesIO()
        small.save(data, "PNG")
        rows = [{"faces": [["plan", 1], ["plan", 3]], "women": [2]}, {"faces": [["plan", 6], ["vpn", 7]], "women": [2]}]
        four = [entry for entry, _ in cutter.cut(data.getvalue(), dict(sheet, rows=rows))]
        self.assertEqual([(p["file"], p.get("sex")) for p in four], [("mno_plan_01.jpg", None), ("mno_plan_03.jpg", "f"), ("mno_plan_06.jpg", None), ("mno_vpn_07.jpg", "f")])
        with self.assertRaises(ValueError):
            cutter.cut(data.getvalue(), dict(sheet, rows=[rows[0], {"navy": "plan"}]))
        text = '{\n  "portraits": [\n    {"file": "a"}\n  ],\n  "x": 1\n}\n'
        self.assertEqual(json.loads(cutter.with_portraits(text, [{"file": "b"}, {"file": "c"}])), {"portraits": [{"file": "b"}, {"file": "c"}], "x": 1})

    def test_painting_out_a_crown(self):
        from PIL import Image, ImageDraw
        face = Image.new("RGB", build.SIZE, (230, 225, 210))
        draw = ImageDraw.Draw(face)
        draw.rectangle((160, 40, 220, 110), fill=(20, 20, 22))  # the badge's cloth
        draw.rectangle((180, 52, 200, 70), fill=(200, 160, 60))  # the crown
        draw.rectangle((186, 76, 194, 100), fill=(200, 160, 60))  # the anchor
        before = face.copy()
        after = cutter.without_crown(face, [175, 46, 206, 73])
        self.assertEqual(after.getpixel((190, 60)), (20, 20, 22))
        self.assertEqual(after.crop((160, 73, 221, 111)).tobytes(), before.crop((160, 73, 221, 111)).tobytes())
        self.assertEqual(after.crop((0, 0, 384, 46)).tobytes(), before.crop((0, 0, 384, 46)).tobytes())
        with self.assertRaises(ValueError):
            cutter.without_crown(after, [175, 46, 206, 73])

    def test_painting_out_a_mark_in_a_star(self):
        from PIL import Image, ImageDraw
        face = Image.new("RGB", build.SIZE, (20, 20, 22))
        draw = ImageDraw.Draw(face)
        draw.rectangle((180, 110, 204, 134), fill=(160, 24, 18))  # the star
        plain = face.copy()
        draw.rectangle((188, 118, 194, 124), fill=(230, 150, 110))  # the mark
        self.assertEqual(cutter.without_star_mark(face, [186, 116, 197, 127]).tobytes(), plain.tobytes())
        for box in ([186, 116, 197, 127], [20, 20, 30, 30]):  # nothing left to paint out; no star there
            with self.assertRaises(ValueError):
                cutter.without_star_mark(face, box)

    def test_painting_out_a_shoulder_board(self):
        from PIL import Image, ImageDraw
        cloth, flag = (18, 22, 32), (240, 190, 30)
        face = Image.new("RGB", build.SIZE, flag)  # a yellow flag above the shoulder must stay
        draw = ImageDraw.Draw(face)
        draw.rectangle((0, 300, 383, 479), fill=cloth)
        plain = face.copy()
        draw.rectangle((320, 304, 340, 325), fill=(200, 150, 60))
        self.assertEqual(cutter.without_board(face, [[300, 300], [383, 300]], 36).tobytes(), plain.tobytes())
        with self.assertRaises(ValueError):
            cutter.without_board(face, [[300, 300], [383, 300]], 36)

    def test_women_refusals(self):
        bad = copy.deepcopy(source())
        bad["women"]["usn"] = {"first": ["Katherine", "Ann"]}
        bad["women"]["qatari"]["last"] = {"Nobody": "Nobodya"}
        bad["women"]["klingon"] = {"first": ["a", "b", "c", "d"]}
        bad["women"].pop("kuwaiti")
        bad["portraits"] = [p for p in bad["portraits"] if not (p["navy"] == "egyptian" and p.get("sex"))]
        problems = "\n".join(build.check(bad))
        for expected in ("women: usn gives first (four names or more)", "['Nobody'] are not among its surnames", "women: klingon is not",
                         "navy kuwaiti has no women's names", "women: egyptian has no woman's portrait"):
            self.assertIn(expected, problems)

    def test_external_source_is_checked(self):
        spec = source()
        self.assertEqual([x["id"] for x in spec["external"]], ["pacific-2027"])
        x = spec["external"][0]
        self.assertEqual((x["workshop"], x["assembly"], x["author"]), ("3820272150", "DynamicCampaignMod.Fork", "TofuFallingFromSky"))
        navies = {n["id"] for n in json.loads((DCM / "commanders/navies.json").read_text(encoding="utf-8"))["navies"]}
        self.assertLessEqual(set(x["navies"]), navies)
        self.assertIn('"external": [', build.manifest_text(spec))
        readme = " ".join(build.readme_text(spec).split())
        self.assertIn("Pacific 2027 - Dynamic Campaign (TofuFallingFromSky, Steam Workshop 3820272150)", readme)
        self.assertIn("None of its files are in this pack", readme)
        bad = copy.deepcopy(spec)
        bad["external"].append(dict(x, navies=["usn", "plaaf"], folder="../portraits", switch="Pacific2027", workshop="abc", skipRoles=["pilot"], extra=1))
        problems = "\n".join(build.check(bad))
        for expected in ("external pacific-2027 is listed twice", "navies must be DCM navy ids (['plaaf'])", "folder is not one folder name",
                         "switch is not a [Runtime] name", "workshop is not a Workshop item id", "skipRoles has a role", "unknown keys ['extra']"):
            self.assertIn(expected, problems)

    def test_pacific_2027_portraits_are_on_since_its_author_agreed(self):
        # Off when the line is absent (RuntimeFixesMod's fallback "0"). MNO 1.2
        # ships it on: TofuFallingFromSky agreed (owner's card, 19 Dec 2026;
        # request /mnt/project-files/mno/permissions/drafts-1.0/50-pacific-2027.txt).
        mod = (RUNTIME / "RuntimeFixesMod.cs").read_text(encoding="utf-8")
        self.assertIn('WorldCommanders.Option = option => Policy.TextOption(lines, option, "0");', mod)
        for ini in ("integration/runtime-fixes/sest_runtime.ini", "integration/campaign/SEST_Campaign/plugins/sest_runtime.ini",
                    "integration/dist/SEST_Integration/plugins/sest_runtime.ini"):
            self.assertRegex((ROOT / ini).read_text(encoding="utf-8"), r"(?m)^WorldCommandersPacific2027=1\r?$", ini)

    def test_runtime_is_wired(self):
        mod = (RUNTIME / "RuntimeFixesMod.cs").read_text(encoding="utf-8")
        self.assertRegex(mod, r'WorldCommanders\.Start\(assembly, Policy\.TextOption\(lines, "WorldCommanders", "1"\) == "1", fullName\);')
        ini = (ROOT / "integration/runtime-fixes/sest_runtime.ini").read_text(encoding="utf-8")
        self.assertIn("\nWorldCommanders=1\n", ini)
        hook = (RUNTIME / "WorldCommanders.cs").read_text(encoding="utf-8")
        self.assertIn('internal const string Folder = "gco_commanders";', hook)
        self.assertEqual(build.OUT.name, "gco_commanders")


if __name__ == "__main__":
    unittest.main()
