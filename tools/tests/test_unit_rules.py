#!/usr/bin/env python3
"""MNO unit rules (integration/unit-rules): the game's merge as modelled, a
rule's limits, and the reload rule against what MNO ships today.

The owner, 19 Dec 2026: MNO's upgrades should reach every unit in any
scenario without the owner reporting each mod update, and without MNO
overriding authors' updates wholesale. A rule says what a unit should be able
to do in terms of its own data and sets only keys the unit leaves unset, so
these checks pin three things:

  * the merge model follows IniHandler.open (patches first and top first,
    first value of a key wins, an alias file reads its target as shipped);
  * a rule never overrides a key the author set, even to False, and leaves the
    game's own units and out-of-service hulls alone;
  * the reload-at-sea rule reaches every hull SEST Replenishment's copies
    flag today, except the ones listed here with the reason.

Run from the repository root:
    python3 -m unittest discover -s tools/tests -p 'test_unit_rules.py' -v
"""
import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DIST = ROOT / "integration/dist/SEST_Integration"


def load():
    spec = importlib.util.spec_from_file_location(
        "mno_unit_rules", ROOT / "integration/unit-rules/unit_rules.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


U = load()

RELOAD = {
    "id": "test-reload", "summary": "test", "files": "vessels/*.ini",
    "skip_files": "*_variants.ini",
    "scope": {"in_service_from": 1990, "game_units": False},
    "sections": [r"WeaponSystem\d+([A-Za-z]\w*)?"], "skip_sections": ["WeaponSystems"],
    "when": {"has": [r"Ammunition\d*"], "lacks": ["AssociatedMagazine", "ReloadableWithoutMagazine"]},
    "set": {"ReloadableWithoutMagazine": "True"},
}


class Tree:
    """A throwaway mods-source: {token: {rel: text}}, top layer first."""

    def __init__(self, layers):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        self.tokens = []
        for token, files in layers:
            base = self.root / (token if token != U.VANILLA else f"{U.VANILLA}/original")
            if token != U.VANILLA:
                self.tokens.append(token)
            for rel, text in files.items():
                p = base / rel
                p.parent.mkdir(parents=True, exist_ok=True)
                p.write_text(text, encoding="utf-8")
        self.layers = U.Layers(tokens=self.tokens, mods=self.root)

    def close(self):
        self.tmp.cleanup()


class MergeModel(unittest.TestCase):
    def test_comments_cut_like_the_game(self):
        self.assertEqual(U.strip_comment("Ammunition=usn_rim-66 // SM-2"), "Ammunition=usn_rim-66")
        self.assertEqual(U.strip_comment("Ammunition=a # note"), "Ammunition=a")
        self.assertEqual(U.strip_comment("; whole line"), "")
        self.assertEqual(U.strip_comment("Name=a;b"), "Name=a;b")

    def test_patches_win_top_first_then_file_then_prepend(self):
        t = Tree([
            ("top", {"vessels_overwrite/x_a.ini": "#!extend vessels/x.ini\n[S]\nA=top\n"}),
            ("mid", {"vessels/x.ini": "[S]\nA=file\nB=file\n",
                     "vessels_overwrite/x_b.ini": "#!extend vessels/x.ini\n[S]\nA=mid\nC=mid\n",
                     "vessels_overwrite/x_p.ini": "#!prepend vessels/x.ini\n[S]\nB=pre\nD=pre\n"}),
            (U.VANILLA, {"vessels/x.ini": "[S]\nA=game\nE=game\n"}),
        ])
        try:
            m = t.layers.merged("vessels/x.ini")["S"]
            self.assertEqual(dict(m), {"A": "top", "C": "mid", "B": "file", "D": "pre"},
                             "the top whole file wins outright; the game's copy below it is not read")
        finally:
            t.close()

    def test_alias_reads_target_as_shipped(self):
        t = Tree([
            ("mod", {"vessels/child.ini": "#!alias vessels/parent.ini\n[WeaponSystem2]\nAmmunition=b\n",
                     "vessels/parent.ini": "[WeaponSystem1]\nAmmunition=a\n",
                     "vessels_overwrite/parent_fix.ini": "#!extend vessels/parent.ini\n[WeaponSystem1]\nX=1\n",
                     "vessels_overwrite/child_fix.ini": "#!extend vessels/child.ini\n[WeaponSystem2]\nY=1\n"}),
        ])
        try:
            m = t.layers.merged("vessels/child.ini")
            self.assertEqual(m["WeaponSystem1"].get("Ammunition"), "a")
            self.assertNotIn("X", m["WeaponSystem1"], "a patch on the alias target does not reach the alias")
            self.assertEqual(m["WeaponSystem2"].get("Y"), "1", "a patch on the alias path does")
        finally:
            t.close()


class RuleLimits(unittest.TestCase):
    def setUp(self):
        hull = ("[WeaponSystem1]\nAmmunition=usn_rim-162\n"
                "[WeaponSystem2]\nAmmunition=usn_rgm-84\nReloadableWithoutMagazine=False\n"
                "[WeaponSystem3]\nAmmunition=usn_mk46\nAssociatedMagazine=TorpedoMagazine\n"
                "[WeaponSystem4]\nType=Gun\n"
                "[WeaponSystems]\nAmmunition1=x\n")
        self.t = Tree([
            ("mod", {"vessels/new.ini": hull,
                     "vessels/new_variants.ini": "[Default]\nServiceDate=1995|2040\n",
                     "vessels/old.ini": hull,
                     "vessels/old_variants.ini": "[Default]\nServiceDate=1960|1985\n",
                     "vessels/undated.ini": hull}),
            (U.VANILLA, {"vessels/game.ini": hull}),
        ])

    def tearDown(self):
        self.t.close()

    def test_only_unset_keys_on_bare_launchers(self):
        hits, _left = U.reach([RELOAD], self.t.layers)
        change = hits["test-reload"]["vessels/new.ini"]
        self.assertEqual(list(change), ["WeaponSystem1"],
                         "an author's False stays, a magazine-fed launcher and a gun are left alone")
        self.assertEqual(dict(change["WeaponSystem1"]), {"ReloadableWithoutMagazine": "True"})

    def test_scope(self):
        hits, left = U.reach([RELOAD], self.t.layers)
        self.assertIn("vessels/undated.ini", hits["test-reload"], "an undated hull is taken as current")
        self.assertEqual(left["test-reload"].get("vessels/old.ini"), "out of service by 1985")
        self.assertEqual(left["test-reload"].get("vessels/game.ini"), "the game's own unit")
        self.assertNotIn("vessels/new_variants.ini", hits["test-reload"])

    def test_patch_sets_only_the_rule_keys(self):
        hits, _left = U.reach([RELOAD], self.t.layers)
        text = U.patch_text(RELOAD, "vessels/new.ini", hits["test-reload"]["vessels/new.ini"])
        self.assertTrue(text.startswith("#!extend vessels/new.ini\n"))
        body = [l for l in text.splitlines() if l and not l.startswith("#")]
        self.assertEqual(body, ["[WeaponSystem1]", "ReloadableWithoutMagazine=True"])
        self.assertEqual(U.patch_name("vessels/fr_ffg_floréal.ini", "UnitRules_SEST"),
                         "vessels_overwrite/fr_ffg_flor_al_UnitRules_SEST.ini")


DECKS = {"id": "test-decks", "kind": "merge_list", "summary": "test", "files": "vessels/*.ini",
         "skip_files": "*_variants.ini", "scope": {"game_units": True},
         "section": "FlightDeck", "key": "AircraftSupported"}


class DeckLists(unittest.TestCase):
    def test_an_authors_later_types_come_through_beside_a_patch(self):
        t = Tree([
            ("mno", {"vessels_overwrite/d_CrossDeck.ini": "#!extend vessels/d.ini\n[FlightDeck]\nAircraftSupported=usn_mh-60r, ran_mh-60r\n",
                     "vessels_overwrite/open_CrossDeck.ini": "#!extend vessels/open.ini\n[General]\nX=1\n"}),
            ("author", {"vessels/d.ini": "[FlightDeck]\nAircraftSupported=usn_mh-60r,jmsdf_sh-60l // new in v2\n",
                        "vessels/open.ini": "[FlightDeck]\nNumberOfElevators=1\n"}),
        ])
        try:
            hits, _left = U.reach([DECKS], t.layers)
            h = hits["test-decks"]
            self.assertEqual(h["vessels/d.ini"], {"FlightDeck": {"AircraftSupported": "usn_mh-60r,ran_mh-60r,jmsdf_sh-60l"}},
                             "the patch's list first, in its order, then the author's new type")
            self.assertNotIn("vessels/open.ini", h, "a deck with no list takes anything: left alone")
            self.assertEqual(U.reach([dict(DECKS)], t.layers)[0]["test-decks"].keys(), h.keys())
        finally:
            t.close()


class RuntimeData(unittest.TestCase):
    def test_runtime_rules_match_the_rule_file(self):
        """MNO Runtime's compiled rules (UnitRulesData.g.cs) say what rules.json says."""
        self.assertEqual(U.CSHARP.read_text(encoding="utf-8"), U.csharp(U.load_rules()),
                         "run: python3 integration/unit-rules/unit_rules.py csharp")

    def test_runtime_refuses_shapes_it_cannot_read(self):
        bad = dict(RELOAD, files="vessels/usn_*.ini")
        with self.assertRaises(SystemExit):
            U.csharp([bad])


@unittest.skipUnless((DIST / "vessels").is_dir() and (ROOT / "mods-source/_vanilla/original").is_dir(),
                     "needs a build (integration/dist) and the captured mods")
class ReloadParity(unittest.TestCase):
    """The shipped rule against the flags MNO's copied hulls carry today."""

    # Flagged today, deliberately not by the rule: out of service before 1990.
    PRE_1990 = {"vessels/ae_cvl_dedalo.ini", "vessels/ae_cvl_dedalo_late.ini", "vessels/ae_f31_pizarro.ini",
                "vessels/ae_ffg_descubierta.ini", "vessels/tha_ff_makut_rajakumarn.ini"}
    # MNO's own hulls: they carry the flag in their own files.
    MNO_OWN = {"vessels/ran_lsd_choules.ini", "vessels/ran_opv_arafura.ini"}

    @classmethod
    def setUpClass(cls):
        cls.plain = U.Layers()
        cls.shipped = U.Layers(tops=[DIST])
        rule = next(r for r in U.load_rules() if r["id"] == "reload-at-sea")
        hits, cls.left = U.reach([rule], cls.plain)
        cls.hits = hits["reload-at-sea"]
        cls.flagged = {}
        for rel in cls.shipped.units("vessels/*.ini"):
            if rel.lower().endswith("_variants.ini"):
                continue
            mine, theirs = cls.shipped.merged(rel), cls.plain.merged(rel) or {}
            for sec, kv in (mine or {}).items():
                if kv.get("ReloadableWithoutMagazine", "").lower() == "true" \
                        and "ReloadableWithoutMagazine" not in theirs.get(sec, {}):
                    cls.flagged.setdefault(rel, set()).add(sec)

    def test_rule_reaches_every_hull_flagged_today(self):
        missing = sorted(set(self.flagged) - set(self.hits) - self.PRE_1990 - self.MNO_OWN)
        self.assertEqual(missing, [], "hulls MNO flags today that the rule would drop")
        for rel in self.PRE_1990:
            if rel in self.flagged:
                self.assertTrue(self.left["reload-at-sea"].get(rel, "").startswith("out of service"), rel)

    def test_deck_lists_need_no_change_today(self):
        """MNO's cross-deck lists already hold every type the authors list, so
        the deck rule is a no-op on today's mods: it only acts after an update."""
        rule = next(r for r in U.load_rules() if r["id"] == "deck-lists-add-up")
        hits, _left = U.reach([rule], self.shipped)
        self.assertEqual(dict(hits["deck-lists-add-up"]), {})

    def test_rule_reaches_more_than_the_copies(self):
        self.assertGreater(len(set(self.hits) - set(self.flagged)), 50,
                           "hulls from mods MNO never copied should be reached too")


if __name__ == "__main__":
    unittest.main()
