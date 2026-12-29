#!/usr/bin/env python3
"""MNO unit rules (integration/unit-rules): the game's merge as modelled, a
rule's limits, and the reload rule against what MNO ships today.

The owner, 19 Dec 2026: MNO's upgrades should reach every unit in any
scenario without the owner reporting each mod update, and without MNO
overriding authors' updates wholesale. A rule says what a unit should be able
to do in terms of its own data and sets only keys the unit leaves unset, so
these checks pin three things:

  * the merge model follows the game's IniHandler line by line (patches first
    and top first, then the file, what it copies, its prepends and its alias
    targets as shipped; first value of a key wins; a section named twice in
    one file is read once);
  * a rule never overrides a key the author set, even to False, and leaves the
    game's own units and out-of-service hulls alone;
  * the reload-at-sea rule's patches carry every launcher SEST
    Replenishment's whole copies used to flag (except the ones listed here
    with the reason), and no hull is copied for the flag alone any more;
  * a hull whose copy went keeps the sizes the game measured for it, by a
    fill-in file that never beats a size its author gives.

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

    def test_a_prepend_fills_in_before_the_alias_target(self):
        t = Tree([
            ("mod", {"vessels/child.ini": "#!alias vessels/parent.ini\n[Measured]\nSideArea=1\n",
                     "vessels/parent.ini": "[Measured]\nSideArea=9\nFrontalArea=9\nVolume=9\n",
                     "vessels_overwrite/child_sizes.ini":
                         "#!prepend vessels/child.ini\n[Measured]\nSideArea=5\nFrontalArea=5\n"}),
        ])
        try:
            m = t.layers.merged("vessels/child.ini")["Measured"]
            self.assertEqual(dict(m), {"SideArea": "1", "FrontalArea": "5", "Volume": "9"},
                             "the unit's own value, then the prepend's, then the alias target's")
        finally:
            t.close()

    def test_a_copy_source_is_read_after_the_file_as_shipped(self):
        t = Tree([
            ("mod", {"vessels/new.ini": "#!copy vessels/base.ini\n[SensorSystem2]\nSystemName=new\n",
                     "vessels/base.ini": "#!copy vessels/root.ini\n[SensorSystem2]\nSystemName=old\n"
                                         "[WeaponSystem3]\nAmmunition=a\n",
                     "vessels/root.ini": "[WeaponSystem9]\nAmmunition=r\n",
                     "vessels_overwrite/base_fix.ini": "#!extend vessels/base.ini\n[WeaponSystem3]\nX=1\n",
                     "vessels_overwrite/new_pre.ini":
                         "#!prepend vessels/new.ini\n[WeaponSystem3]\nAmmunition=pre\nZ=1\n"}),
        ])
        try:
            m = t.layers.merged("vessels/new.ini")
            self.assertEqual(m["SensorSystem2"]["SystemName"], "new")
            self.assertEqual(dict(m["WeaponSystem3"]), {"Ammunition": "a", "Z": "1"},
                             "the copied file comes before a prepend, and a patch on it does not come along")
            self.assertEqual(m["WeaponSystem9"]["Ammunition"], "r", "a copied file's own copy source is read too")
            self.assertEqual(t.layers.builds_on("vessels/new.ini"), ["vessels/base.ini", "vessels/root.ini"])
        finally:
            t.close()

    def test_a_section_named_twice_in_one_file_is_read_once(self):
        hull = ("[WeaponSystem9]\nType=Noisemaker\nAssociatedMagazine=M\n"
                "[WeaponSystem9]\nType=Chaff\nAmmunition=chaff\n")
        t = Tree([
            ("mod", {"vessels/twice.ini": hull, "vessels/patched.ini": hull,
                     "vessels_overwrite/patched_x.ini": "#!extend vessels/patched.ini\n[WeaponSystem9]\nX=1\n"}),
        ])
        try:
            self.assertEqual(dict(t.layers.merged("vessels/twice.ini")["WeaponSystem9"]),
                             {"Type": "Noisemaker", "AssociatedMagazine": "M"},
                             "the game ignores the second [WeaponSystem9] of a file")
            self.assertEqual(dict(t.layers.merged("vessels/patched.ini")["WeaponSystem9"]),
                             {"X": "1", "Type": "Noisemaker", "AssociatedMagazine": "M", "Ammunition": "chaff"},
                             "unless a patch read earlier opened the section: then both are laid onto it")
        finally:
            t.close()

    def test_headers_keys_and_patch_lines_as_the_game_takes_them(self):
        parsed = U.parse("stray=1\n[ ---- Takeoff ---- ]\nLost=1\n[S] trailing\nA=1\na=2\nB = x = y \n"
                         "[=====]\nLost=2\n[T]\nC=1 // note\n")
        self.assertEqual({k: dict(v) for k, v in parsed.items()},
                         {"S": {"A": "1", "B": "x=y"}, "T": {"C": "1"}},
                         "keys under a decoration header or outside a section are dropped; "
                         "a key is one key whatever its case")
        self.assertEqual(U.header("\ufeff// note\n#!extend vessels/a.ini, vessels\\b.ini\n"
                                  "#!prepend vessels/c.ini\n#!copy vessels/d.ini\n[S]\n#!extend vessels/late.ini\n"),
                         (["vessels/a.ini", "vessels/b.ini"], ["vessels/c.ini"], ["vessels/d.ini"]),
                         "patch lines count anywhere before the first section, and may name several files")
        t = Tree([
            ("mod", {"vessels/a.ini": "[S]\nA=file\n", "vessels/b.ini": "[S]\nA=file\n",
                     "patches/deep/both.ini": "// one patch for two hulls\n#!extend vessels/a.ini, vessels/b.ini\n[S]\nA=patch\n"}),
        ])
        try:
            for rel in ("vessels/a.ini", "vessels/b.ini"):
                self.assertEqual(t.layers.merged(rel)["S"]["A"], "patch",
                                 "a patch file is found in any folder of a mod")
        finally:
            t.close()

    def test_repeat_blocks_are_stamped_out(self):
        parsed = U.parse("[A]\n#!repeat n=1-3 side=L|R|L\nCell{n}={side}\n#!end\n"
                         "#!repeat k=7\n[W{k}]\nAmmunition=x\n#!end\n")
        self.assertEqual(dict(parsed["A"]), {"Cell1": "L", "Cell2": "R", "Cell3": "L"})
        self.assertEqual(dict(parsed["W7"]), {"Ammunition": "x"})


class FillIn(unittest.TestCase):
    """A fill-in (#!prepend) file and the game's order for measured sizes."""

    SIZES = {"FrontalArea": "100", "SideArea": "900", "BottomArea": "800", "Volume": "5000"}

    def tree(self, hull, extra=None):
        files = {"vessels/h.ini": hull,
                 "vessels_overwrite/h_Sizes_SEST.ini": U.fill_in_text("vessels/h.ini", "Measured", self.SIZES, ["test"])}
        files.update(extra or {})
        return Tree([("mod", files)])

    def used(self, t, rel="vessels/h.ini"):
        view = t.layers.merged(rel)
        return {k: U.size_in_use(view, k) for k in U.SIZE_KEYS}

    def test_it_gives_the_sizes_where_the_author_gives_none(self):
        t = self.tree("[General]\nLength=120\n")
        try:
            self.assertEqual(self.used(t), {k: ("Measured", v) for k, v in self.SIZES.items()})
            kind, target = U.directive(U.fill_in_text("vessels/h.ini", "Measured", self.SIZES, ["test"]))
            self.assertEqual((kind, target), ("prepend", "vessels/h.ini"))
        finally:
            t.close()

    def test_the_authors_own_measured_sizes_win(self):
        t = self.tree("[General]\nLength=120\n[Measured]\nBakeVersion=8\nFrontalArea=111\nSideArea=999\nBottomArea=888\n")
        try:
            self.assertEqual(self.used(t), {"FrontalArea": ("Measured", "111"), "SideArea": ("Measured", "999"),
                                            "BottomArea": ("Measured", "888"), "Volume": ("Measured", "5000")},
                             "theirs where they have one, the fill-in only for what they leave out")
        finally:
            t.close()

    def test_sizes_the_author_typed_by_hand_win(self):
        t = self.tree("[General]\nFrontalArea=90\nSideArea=910\nBottomArea=0\n")
        try:
            used = self.used(t)
            self.assertEqual(used["FrontalArea"], ("General", "90"))
            self.assertEqual(used["SideArea"], ("General", "910"))
            self.assertEqual(used["BottomArea"], ("Measured", "800"), "a typed zero is no size to the game")
        finally:
            t.close()

    def test_a_hull_that_builds_on_another_needs_its_own_fill_in(self):
        t = self.tree("[General]\nLength=120\n", {"vessels/child.ini": "#!alias vessels/h.ini\n[General]\nLength=130\n"})
        try:
            self.assertEqual(set(self.used(t, "vessels/child.ini").values()), {None},
                             "the fill-in on the target's path does not reach the hull that builds on it")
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
    """The reload rule against what MNO ships: since December 2026
    SEST Replenishment no longer copies a hull to add the reload flag. The
    rule's key-level patches carry it (vessels_overwrite/*_Reload_SEST.ini),
    and a hull is shipped whole only where a repair replaces lines."""

    # Flagged by the old copies and out of service before 1990: the rule's first
    # form stopped at 1990 and dropped them. It has no era line now.
    OLDER = {"vessels/ae_cvl_dedalo.ini", "vessels/ae_cvl_dedalo_late.ini", "vessels/ae_f31_pizarro.ini",
             "vessels/ae_ffg_descubierta.ini", "vessels/tha_ff_makut_rajakumarn.ini"}
    PACK = ROOT / "integration/replenishment/SEST_Replenishment"

    @classmethod
    def setUpClass(cls):
        sys.path.insert(0, str(ROOT / "integration"))
        sys.path.insert(0, str(ROOT / "integration/replenishment"))
        import build_patch
        from common import ras
        from common.unrep_rounds import NO_RELOAD
        cls.no_reload = NO_RELOAD
        cls.builder, cls.ras = build_patch, ras
        cls.upstream = U.Layers()                                   # the mods and the game, no MNO
        cls.plain = U.Layers(tops=build_patch.sibling_packs())      # with MNO's other packs: what the builder patches
        cls.shipped = U.Layers(tops=[DIST])                         # with all of MNO
        cls.rule = next(r for r in U.load_rules() if r["id"] == "reload-at-sea")
        hits, cls.left = U.reach([cls.rule], cls.plain)
        whole = {f"vessels/{f.name}" for f in (cls.PACK / "vessels").glob("*.ini")}
        cls.hits = {rel: change for rel, change in hits["reload-at-sea"].items() if rel not in whole}
        cls.patches = sorted((cls.PACK / "vessels_overwrite").glob("*_Reload_SEST.ini"))

    @staticmethod
    def flag(view, sec):
        got = next((kv for name, kv in (view or {}).items() if name.lower() == sec.lower()), {})
        return next((v for k, v in got.items() if k.lower() == "reloadablewithoutmagazine"), None)

    def test_every_launcher_the_rule_names_reloads_in_the_shipped_pack(self):
        """Patch, repaired whole copy or a sibling pack's own copy: with MNO
        on top, the game reads the flag on every launcher the rule names."""
        self.assertGreater(len(self.hits), 400)
        missing = [f"{rel} [{sec}]" for rel, change in self.hits.items() for sec in change
                   if (self.flag(self.shipped.merged(rel), sec) or "").lower() != "true"]
        self.assertEqual(missing, [])

    def test_every_launcher_the_old_copies_flagged_still_reloads(self):
        """The whole-copy stage flagged by the hull file's own text
        (ras.make_reloadable). Each of those launchers still reloads, unless
        the game's merged view shows what the text did not (a magazine, an
        own reload setting)."""
        dropped, checked = {}, 0
        for rel, mod, _title in self.builder.modern_hulls():
            text = U.read(ROOT / "mods-source" / mod / rel)
            _patched, n = self.ras.make_reloadable(text)
            if not n:
                continue
            view, plain = self.shipped.merged(rel), self.plain.merged(rel)
            for m in self.ras._WEAPON_BLOCK.finditer(text):
                block = m.group(0)
                if not self.ras._HAS_AMMO.search(block) or self.ras._HAS_MAGAZINE.search(block) or self.ras._HAS_FLAG.search(block):
                    continue
                sec = "WeaponSystem" + m.group(1) + (m.group(2) or "")
                checked += 1
                if (self.flag(view, sec) or "").lower() == "true":
                    continue
                fed = next((kv for name, kv in (plain or {}).items() if name.lower() == sec.lower()), None)
                if fed is None:
                    continue            # another MNO pack ships this hull without that launcher
                if any(k.lower() == "associatedmagazine" for k in fed):
                    continue            # the text was a second section of that name, which the game does not read
                if sec in self.no_reload.get(rel, ([], ""))[0]:
                    # Ballistic missiles, loaded in port: MNO switches these off itself.
                    self.assertEqual((self.flag(view, sec) or "").lower(), "false", f"{rel} [{sec}]")
                    continue
                dropped.setdefault(rel, []).append(sec)
        self.assertGreater(checked, 2000)
        self.assertEqual(dropped, {}, dropped)

    def test_a_hull_of_any_era_is_reached(self):
        """No era line: the five hulls the copies flagged that left service
        before 1990 reload again, and no hull is left out for its dates."""
        self.assertNotIn("in_service_from", self.rule["scope"])
        by_date = {rel: why for rel, why in self.left["reload-at-sea"].items() if why.startswith("out of service")}
        self.assertEqual(by_date, {})
        for rel in self.OLDER:
            view = self.shipped.merged(rel)
            bare = [sec for sec, kv in view.items()
                    if U.evaluate(self.rule, {sec: kv})]
            self.assertEqual(bare, [], rel)
            self.assertTrue(any((self.flag(view, sec) or "").lower() == "true" for sec in view), rel)

    def test_no_hull_is_copied_for_the_flag_alone(self):
        """A whole copy freezes its author's file. One stays only where the
        pack changes more than the flag: a supply ship, a clone, a repair."""
        flag = self.ras.RELOAD_LINE.strip()
        kept = []
        for f in sorted((self.PACK / "vessels").glob("*.ini")):
            hit = self.upstream.whole(f"vessels/{f.name}")
            if hit is None:
                continue                # a new MNO hull (a clone and its variants)
            mine = [line for line in U.read(f).splitlines() if flag not in line]
            if mine == U.read(hit[1]).splitlines():
                kept.append(f.name)
        self.assertEqual(kept, [])
        self.assertLess(len(list((self.PACK / "vessels").glob("*.ini"))), 60)

    def test_a_patch_sets_the_reload_flag_and_nothing_else(self):
        self.assertGreater(len(self.patches), 400)
        named = {}
        for f in self.patches:
            text = U.read(f)
            kind, target = U.directive(text)
            self.assertEqual(kind, "extend", f.name)
            self.assertIn(target, self.hits, f.name)
            self.assertNotIn(target, named, f"{f.name} and {named.get(target)} patch one hull")
            named[target] = f.name
            parsed = U.parse(text)
            self.assertEqual({sec.lower() for sec in parsed}, {sec.lower() for sec in self.hits[target]}, f.name)
            for sec, kv in parsed.items():
                self.assertRegex(sec, r"(?i)^WeaponSystem\d+([A-Za-z]\w*)?$", f.name)
                self.assertEqual(dict(kv), {"ReloadableWithoutMagazine": "True"}, f"{f.name} [{sec}]")
            # The author's own value always wins the merge: the patch never names a key they set.
            theirs = self.plain.merged(target)
            for sec in parsed:
                self.assertIsNone(self.flag(theirs, sec), f"{f.name} [{sec}]")

    def test_the_rule_reaches_mods_the_old_list_never_named(self):
        outside = [rel for rel in self.hits if self.plain.whole(rel)[0] not in self.builder.MODERN_SOURCES]
        self.assertGreater(len(outside), 50, "hulls from mods MNO never copied should be reached too")
        patched = {U.directive(U.read(f))[1] for f in self.patches}
        self.assertGreater(len(patched & set(outside)), 50)

    def test_a_hull_another_mno_pack_ships_is_reached_too(self):
        """The old stage skipped a hull a sibling pack ships and trusted its
        builder to flag it. Two packs never did."""
        patched = {U.directive(U.read(f))[1] for f in self.patches}
        for rel in ("vessels/usn_avp_barnegat_mod.ini", "vessels/ins_d-63.ini"):
            self.assertTrue(self.plain.whole(rel)[0].startswith("SEST"), rel)
            self.assertIn(rel, patched)
        # ... and one whose builder does flag its copy gets no patch.
        self.assertTrue(self.plain.whole("vessels/js_ffg_mogami.ini")[0].startswith("SEST"))
        self.assertNotIn("vessels/js_ffg_mogami.ini", patched)

    def test_deck_lists_need_no_change_today(self):
        """MNO's cross-deck lists already hold every type the authors list, so
        the deck rule is a no-op on today's mods: it only acts after an update."""
        rule = next(r for r in U.load_rules() if r["id"] == "deck-lists-add-up")
        hits, _left = U.reach([rule], self.shipped)
        self.assertEqual(dict(hits["deck-lists-add-up"]), {})


@unittest.skipUnless((ROOT / "integration/replenishment/SEST_Replenishment/vessels_overwrite").is_dir()
                     and (ROOT / "mods-source/_vanilla/original").is_dir(),
                     "needs the built supply pack and the captured mods")
class MeasuredSizes(unittest.TestCase):
    """MNO 1.2.2 carried the hull sizes the game measured at upload inside
    its whole hull copies. With the copies gone, a fill-in file per hull keeps
    them for the hulls whose author gives none (measured-sizes.json)."""

    PACK = ROOT / "integration/replenishment/SEST_Replenishment"

    @classmethod
    def setUpClass(cls):
        sys.path.insert(0, str(ROOT / "integration"))
        sys.path.insert(0, str(ROOT / "integration/replenishment"))
        import build_patch
        import json
        cls.builder = build_patch
        cls.table = json.loads(build_patch.SIZES_FILE.read_text(encoding="utf-8"))
        cls.plain = U.Layers(tops=build_patch.sibling_packs())               # the authors' files under MNO's other packs
        cls.packed = U.Layers(tops=[cls.PACK] + build_patch.sibling_packs())  # with the supply pack on top
        cls.files = sorted((cls.PACK / "vessels_overwrite").glob("*_Sizes_SEST.ini"))

    def test_the_table_is_what_the_builder_reads(self):
        self.assertEqual(self.table["format"], self.builder.SIZES_FORMAT)
        self.assertEqual(tuple(self.table["keys"]), U.SIZE_KEYS)
        self.assertGreater(len(self.table["hulls"]), 100)
        for rel, sizes in self.table["hulls"].items():
            self.assertRegex(rel, r"^vessels/[^/]+\.ini$")
            self.assertEqual(list(sizes), list(U.SIZE_KEYS), rel)
            for key, value in sizes.items():
                self.assertGreater(float(value), 0, f"{rel} {key}")

    def test_a_fill_in_file_holds_the_tables_sizes_and_nothing_else(self):
        self.assertGreater(len(self.files), 50)
        named = set()
        for f in self.files:
            text = U.read(f)
            extend, prepend, copy = U.header(text)
            self.assertEqual((extend, copy, len(prepend)), ([], [], 1), f.name)
            self.assertIn(prepend[0], self.table["hulls"], f.name)
            self.assertNotIn(prepend[0], named, f.name)
            named.add(prepend[0])
            self.assertEqual({sec: dict(kv) for sec, kv in U.parse(text).items()},
                             {"Measured": self.table["hulls"][prepend[0]]}, f.name)

    def test_every_hull_of_the_table_keeps_its_sizes(self):
        """With the pack, the game reads all four sizes for every hull of the
        table: the author's where the author gives one, else the measured one."""
        written = {U.header(U.read(f))[1][0] for f in self.files}
        for rel, sizes in self.table["hulls"].items():
            before, after = self.plain.merged(rel), self.packed.merged(rel)
            if before is None:
                continue                # the hull's mod is not in this capture
            for key in U.SIZE_KEYS:
                theirs, now = U.size_in_use(before, key), U.size_in_use(after, key)
                self.assertEqual(now, theirs or ("Measured", sizes[key]), f"{rel} {key}")
            needs = any(U.size_in_use(before, key) is None for key in U.SIZE_KEYS)
            self.assertEqual(rel in written, needs, f"{rel}: a fill-in file exactly where the author leaves a size out")

    def test_no_fill_in_overrides_an_author(self):
        """A fill-in is a prepend file in [Measured]: it can never beat a
        size typed in [General] or measured into the author's own file."""
        for f in self.files:
            rel = U.header(U.read(f))[1][0]
            before, after = self.plain.merged(rel), self.packed.merged(rel)
            for key in U.SIZE_KEYS:
                theirs = U.size_in_use(before, key)
                if theirs is not None:
                    self.assertEqual(U.size_in_use(after, key), theirs, f"{f.name} {key}")


if __name__ == "__main__":
    unittest.main()
