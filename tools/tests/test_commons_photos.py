"""integration/gallery/commons_photos.py: a reviewed Commons photo goes into the
gallery with its credit, becomes the unit's encyclopedia picture, and the
gallery builder notices a sheet that has not been applied."""
import csv
import hashlib
import importlib.util
import shutil
import tempfile
import unittest
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
GALLERY = ROOT / "integration" / "gallery"


def load():
    spec = importlib.util.spec_from_file_location("commons_photos", GALLERY / "commons_photos.py")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class CommonsPhotos(unittest.TestCase):

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        self.cp = load()
        # a private copy of the gallery files the importer writes
        src = self.tmp / "source"
        (src / "data").mkdir(parents=True)
        for rel in ("catalogue.js", "PHOTO_CREDITS.txt", "data/unit_image_mapping.csv"):
            shutil.copyfile(GALLERY / "source" / rel, src / rel)
        import json, re
        cat = json.loads(re.match(r"window\.CATALOGUE=(.*);\s*$", (src / "catalogue.js").read_text(
            encoding="utf-8"), re.S).group(1))
        cat["assets"] = [a for a in cat["assets"] if a["asset_id"] != "topolm"]
        (src / "catalogue.js").write_text("window.CATALOGUE=" + json.dumps(cat) + ";\n", encoding="utf-8")
        # the table without the test unit's own row, whatever the real one holds
        (self.tmp / "profiles.tsv").write_text("".join(
            l for l in (GALLERY / "profiles.tsv").read_text(encoding="utf-8").splitlines(True)
            if not l.lower().startswith("wp_ss-27_tel\t")), encoding="utf-8")
        self.cp.SOURCE, self.cp.STORE = src, self.tmp / "commons"
        self.cp.SHEET, self.cp.PROFILES = self.tmp / "commons-photos.csv", self.tmp / "profiles.tsv"
        # a kit run: one downloaded photo and its record
        kit = self.tmp / "kit"
        (kit / "downloaded" / "verified_file_pages").mkdir(parents=True)
        photo = kit / "downloaded" / "verified_file_pages" / "topolm.jpg"
        Image.new("RGB", (1200, 800), (90, 110, 70)).save(photo, "JPEG")
        self.kit, self.digest = kit, hashlib.sha256(photo.read_bytes()).hexdigest()
        fields = ["asset_group", "unit_ids", "unit_labels", "local_file", "author", "licence",
                  "licence_url", "source_page", "source_file_title", "direct_url",
                  "downloaded_url", "width", "height", "sha256", "changes", "date_checked"]
        with (kit / "ACQUIRED_IMAGES.csv").open("w", encoding="utf-8-sig", newline="") as f:
            w = csv.DictWriter(f, fieldnames=fields)
            w.writeheader()
            w.writerow({"asset_group": "topolm", "unit_ids": "wp_ss-27_tel",
                        "unit_labels": "Topol-M mobile TEL",
                        "local_file": "downloaded/verified_file_pages/topolm.jpg",
                        "author": "Vitaly V. Kuzmin", "licence": "CC0", "licence_url": "",
                        "source_page": "https://commons.wikimedia.org/wiki/File:Topol-M-09-05-2011.jpg",
                        "source_file_title": "File:Topol-M-09-05-2011.jpg", "direct_url": "",
                        "downloaded_url": "", "width": "3072", "height": "2304",
                        "sha256": self.digest, "changes": "resized by Wikimedia Commons thumbnail service",
                        "date_checked": "2026-10-15"})
        self.review = self.tmp / "review.csv"

    def tearDown(self):
        shutil.rmtree(self.tmp)

    def write_review(self, decision="approve", verdict="same_type"):
        self.review.write_text("asset_group,decision,verdict,category,note\n"
                               f"topolm,{decision},{verdict},,\n", encoding="utf-8")

    def test_an_approved_photo_is_taken_in_applied_and_pictured(self):
        self.write_review()
        self.cp.intake(self.kit, self.review)
        (row,) = self.cp.sheet()
        self.assertEqual((row["asset_id"], row["category"], row["unit_ids"]),
                         ("topolm", "Land units", "wp_ss-27_tel"))
        self.cp.apply()
        cat = self.cp.load_catalogue()
        a = next(x for x in cat["assets"] if x["asset_id"] == "topolm")
        self.assertEqual(a["file"], "images/land/topolm_commons.jpg")
        self.assertEqual((a["license"], a["origin"]), ("CC0", "wikimedia_commons_reviewed"))
        self.assertTrue((self.cp.SOURCE / a["file"]).is_file())
        self.assertIn("topolm — Topol-M mobile TEL\nCreator: Vitaly V. Kuzmin",
                      (self.cp.SOURCE / "PHOTO_CREDITS.txt").read_text(encoding="utf-8"))
        self.assertIn("wp_ss-27_tel\ttopolm\tsame_type", self.cp.PROFILES.read_text(encoding="utf-8"))
        self.assertEqual(self.cp.stale(cat), [])
        self.cp.apply()                                   # a second run changes nothing
        self.assertEqual(self.cp.PROFILES.read_text(encoding="utf-8").count("wp_ss-27_tel\t"), 1)

    def test_a_rejected_photo_is_not_taken_in(self):
        self.write_review(decision="reject")
        self.cp.intake(self.kit, self.review)
        self.assertEqual(self.cp.sheet(), [])

    def test_a_context_photo_makes_no_encyclopedia_picture(self):
        self.write_review(verdict="context")
        self.cp.intake(self.kit, self.review)
        self.cp.apply()
        self.assertNotIn("wp_ss-27_tel\ttopolm", self.cp.PROFILES.read_text(encoding="utf-8"))

    def test_changed_bytes_are_refused(self):
        self.write_review()
        (self.kit / "downloaded" / "verified_file_pages" / "topolm.jpg").write_bytes(b"\xff\xd8 not it")
        with self.assertRaises(SystemExit):
            self.cp.intake(self.kit, self.review)

    def test_a_photo_the_gallery_already_has_is_refused(self):
        cat = self.cp.load_catalogue()
        cat["assets"].append({"asset_id": "topolm", "file": "images/land/topolm_sest.jpg"})
        (self.cp.SOURCE / "catalogue.js").write_text(
            "window.CATALOGUE=" + __import__("json").dumps(cat) + ";\n", encoding="utf-8")
        self.write_review()
        with self.assertRaisesRegex(SystemExit, "already has a photo"):
            self.cp.intake(self.kit, self.review)

    def test_a_reviewed_same_type_picture_is_kept(self):
        with self.cp.PROFILES.open("a", encoding="utf-8") as f:
            f.write("wp_ss-27_tel\tother\tsame_type\tearlier\n")
        self.write_review()
        self.cp.intake(self.kit, self.review)
        self.cp.apply()
        self.assertIn("wp_ss-27_tel\tother\tsame_type", self.cp.PROFILES.read_text(encoding="utf-8"))

    def test_a_same_ship_photo_replaces_a_sister_ship_picture(self):
        with self.cp.PROFILES.open("a", encoding="utf-8") as f:
            f.write("wp_ss-27_tel\tother\tsame_type\tearlier\n")
        self.write_review(verdict="same_ship")
        self.cp.intake(self.kit, self.review)
        self.cp.apply()
        text = self.cp.PROFILES.read_text(encoding="utf-8")
        # written as same_type: the encyclopedia calls it the unit's own type
        self.assertIn("wp_ss-27_tel\ttopolm\tsame_type", text)
        self.assertNotIn("wp_ss-27_tel\tother", text)
        a = next(x for x in self.cp.load_catalogue()["assets"] if x["asset_id"] == "topolm")
        self.assertEqual(a["reference_type"], "exact_ship_photo")

    def test_a_same_ship_picture_is_kept_against_a_same_type_photo(self):
        self.write_review(verdict="same_ship")
        self.cp.intake(self.kit, self.review)
        self.cp.apply()
        with self.cp.SHEET.open(encoding="utf-8", newline="") as f:
            rows = list(csv.DictReader(f))
        rows.append(dict(rows[0], asset_id="topolm2", file="topolm2.jpg", verdict="same_type",
                         reference_type="exact_class_photo"))
        shutil.copyfile(self.cp.STORE / "topolm.jpg", self.cp.STORE / "topolm2.jpg")
        self.cp.write_sheet(rows)
        self.cp.apply()
        self.assertIn("wp_ss-27_tel\ttopolm\tsame_type", self.cp.PROFILES.read_text(encoding="utf-8"))

    def test_the_builder_notices_an_unapplied_sheet(self):
        self.write_review()
        self.cp.intake(self.kit, self.review)
        self.assertEqual(self.cp.stale(self.cp.load_catalogue()), ["topolm"])


if __name__ == "__main__":
    unittest.main()
