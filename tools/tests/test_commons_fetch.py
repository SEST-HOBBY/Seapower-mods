"""commons_fetch.py reads licences from Commons' rendered file pages. These
pages are shaped like the real ones of December 2026; no network is used."""
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration" / "gallery"))
import commons_fetch as cf  # noqa: E402

SIZE = ('<div class="fileInfo">(1,600 × 1,067 pixels, file size: 120 KB, MIME type: '
        '<span class="mime-type">image/jpeg</span>)</div>'
        '<div class="fullMedia"><a href="https://upload.wikimedia.org/wikipedia/commons/a/ab/X.jpg">'
        'Original file</a></div>')
DESC = '<td class="description">English: A Royal Navy Lynx HMA8.</td>'


def licence_block(cls, short, link, attr, attr_tag="span"):
    return (f'<table class="{cls}"><tr><td>'
            f'<span class="licensetpl&#95;short" style="display:none;">{short}</span>'
            f'<span class="licensetpl&#95;link" style="display:none;">{link}</span>'
            f'<{attr_tag} class="licensetpl&#95;attr" style="display:none;">{attr}</{attr_tag}>'
            f'<p>You are free: to share - to copy, distribute and transmit the work</p>'
            f'</td></tr></table>')


class FileInfo(unittest.TestCase):
    def read(self, body):
        old = cf.page
        cf.page = lambda title, **_: SIZE + DESC + body
        try:
            return cf.file_info("File:X.jpg")
        finally:
            cf.page = old

    def test_licence_inside_a_block_with_other_classes_and_escaped_underscores(self):
        ii = self.read(licence_block("responsive-license-cc layouttemplate licensetpl", "CC BY-SA 2.0",
                                     "https://creativecommons.org/licenses/by-sa/2.0", "Jane Doe"))
        self.assertEqual((ii["licence"], ii["author"]), ("CC BY-SA 2.0", "Jane Doe"))
        self.assertEqual((ii["width"], ii["height"], ii["mime"]), (1600, 1067, "image/jpeg"))
        self.assertEqual(cf.usable(ii), "CC BY-SA")

    def test_attribution_in_a_div_stops_at_its_own_closing_tag(self):
        ii = self.read(licence_block("licensetpl", "Public domain", "", "U.S. Navy photo", attr_tag="div"))
        self.assertEqual(ii["author"], "U.S. Navy photo")
        self.assertNotIn("You are free", ii["author"])

    def test_gfdl_only_is_refused_and_a_second_free_licence_is_taken(self):
        gfdl = licence_block("licensetpl", "GFDL", "https://www.gnu.org/copyleft/fdl.html", "A")
        self.assertEqual(cf.usable(self.read(gfdl)), "")
        both = gfdl + licence_block("licensetpl", "CC BY 3.0", "https://creativecommons.org/licenses/by/3.0", "B")
        ii = self.read(both)
        self.assertEqual((ii["licence"], ii["author"]), ("CC BY 3.0", "B"))
        self.assertEqual(ii["all_licences"], "GFDL; CC BY 3.0")

    def test_non_commercial_and_no_derivatives_are_never_usable(self):
        for short in ("CC BY-NC 2.0", "CC BY-ND 4.0", "CC BY-NC-SA 3.0"):
            self.assertEqual(cf.licence_family(short, ""), "", short)


if __name__ == "__main__":
    unittest.main()
