"""F11 without Combat Cost Tracker: every unit and weapon has a price of MNO's own."""
import json
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "integration"), str(ROOT / "integration/combat-costs")]
import own_prices  # noqa: E402
from common import costs  # noqa: E402
from common.cost_completion import CATEGORY_RE, Definitions, info  # noqa: E402

SYSTEMS = ROOT / "integration/combat-costs/SEST_Combat_Costs/systems"
KNOWN_IGNORED = {"chaff_dircm", "cv16_ly1_laser", "ger_hel", "usn_laser"}


class OwnCosts(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = json.loads((ROOT / "docs/combat-costs/coverage.json").read_text(encoding="utf-8"))["completion"]["rows"]
        cls.defs = Definitions(ROOT)
        cls.first = {k: costs.read_ini(SYSTEMS / f"sest_{k}_costs.ini") for k in own_prices.KINDS}
        cls.second = {k: costs.read_ini(SYSTEMS / own_prices.filename(k)) for k in own_prices.KINDS}

    def test_every_reference_has_a_price_without_the_tracker(self):
        open_ones, categories = [], []
        for row in self.rows:
            kind, uid = row["kind"], row["id"].casefold()
            if kind == "land":
                continue
            historical, category_key = info(kind)[2:]
            merged = {uid: {**self.second[kind].get(uid, {}), **self.first[kind].get(uid, {})}}
            own = self.defs.sections(kind, uid).get("general", {})
            for field in (historical, "CurrentYearCost"):
                if costs.price(costs.resolve_field(own, merged, uid, field)) is None:
                    open_ones.append((kind, uid, field))
            if kind == "weapon":
                category = costs.resolve_field(own, merged, uid, "Category", category_key) or ""
                if not CATEGORY_RE.fullmatch(category) or (category.casefold() == "ignore") != (uid in KNOWN_IGNORED):
                    categories.append((uid, category))
        self.assertEqual(open_ones, [])
        self.assertEqual([c for c in categories if c[0] in self.second["weapon"]], [])

    def test_the_lists_do_not_extend_the_trackers(self):
        for kind in own_prices.KINDS:
            text = (SYSTEMS / own_prices.filename(kind)).read_text(encoding="utf-8")
            self.assertNotIn("#!", text)
            self.assertNotIn("Combat Cost Tracker 0.7.1", text)

    def test_table_prices_each_unit_and_no_line_is_unused(self):
        table = own_prices.rules()
        used = set()
        for kind in own_prices.KINDS:
            for uid in self.second[kind]:
                rule = next((r for r in table if r["kind"] == kind and r["pattern"].search(uid)), None)
                self.assertIsNotNone(rule, uid)
                used.add(rule["line"])
        self.assertEqual([r["label"] for r in table if r["line"] not in used], [])

    def test_known_figures(self):
        for kind, uid, price in (("vessel", "usn_ddg_arleigh_burke_flight2a_2026", "2200000000"), ("aircraft", "usaf_f-16c_blk40", "18800000"),
                                 ("aircraft", "ran_s-70b-2_seahawk", "28000000"), ("weapon", "usn_rim-162", "1795000"), ("weapon", "usn_ugm-109e", "1870000"),
                                 ("weapon", "rn_seadart", "500000"), ("weapon", "usa_fim-92", "119300")):
            self.assertEqual(self.second[kind][uid][info(kind)[2].casefold()], price, uid)


if __name__ == "__main__":
    unittest.main()
