#!/usr/bin/env python3
"""MNO unit rules: what a unit should be able to do, applied to whatever is installed.

WHY THIS EXISTS

The owner, 19 Dec 2026: MNO's upgrades should reach every unit and add-on in
any scenario, "but not in a way that creates this consistent need for updates
from my end ... I don't think the answer is to give MNO a ridiculously powerful
ability to just override everything that's been updated, because I would
appreciate the added functionality of an update."

Until now MNO reached units by copying an author's whole file and changing a
few lines in the copy. The copy then wins over the author's file for good: the
author's next update never reaches the game until MNO is rebuilt and
republished, and a hull MNO never copied (a new mod's) gets nothing. On
feature/mno-r16 (1.1.1) 539 unit files were such copies, 431 of them made by
SEST Replenishment, and 305 of those 431 differed from the author's file in one
key only: ReloadableWithoutMagazine=True on a launcher.

A rule says what a unit should be able to do in terms of the unit's own data
("a launcher with ammunition, no magazine and no reload setting of its own can
be reloaded alongside a supply ship"), not in terms of a file name. The same
rule is applied two ways:

  * by MNO Runtime as the game reads each unit file (UnitRules.cs), so it
    reaches every unit installed on the player's PC, including mods MNO has
    never seen; and
  * here, at build time, over every captured mod, writing one small #!extend
    patch per unit with only the keys the rule sets. The patches are the floor
    for a game build MNO's code does not run on, and they leave every other
    key to the author, so the author's updates come through.

A rule never overrides an author's own choice: a key the author sets (even to
False) is left alone, and a unit outside the rule's scope is left alone.

THE GAME'S MERGE, AS MODELLED HERE (SeaPower.IniHandler, read in the game's
own code for builds 261216 and 261116 on 22 Dec 2026; the two agree on
everything below):

  * Layers are the Mod Manager list, top first, then the game's own files.
    A whole file comes from the top layer that has it.
  * Every .ini of every layer, in any folder, is scanned for patch lines in
    its header (the lines before its first section): "#!extend a, b" and
    "#!prepend a, b" each name one or more files, by their path inside a
    layer.
  * A unit is read in this order, and each key keeps the FIRST value it
    meets: its "#!extend" files (top layer first), the winning whole file,
    the files its header names with "#!copy" (and theirs), its "#!prepend"
    files, then the target of every "#!alias" line met on the way (and that
    target's own alias targets). So a patch sets only the keys it names, and
    a prepend file only fills in what the unit's own files leave out, though
    it still comes before an alias target.
  * A copy source or alias target is read as shipped: the winning whole file
    alone. Patches on the target's path do not reach the unit that builds on
    it, so a patch must name the unit's own path, and is worked out here on
    the unit's merged view (its target's launchers included).
  * A section named twice in one file is read once: the second is ignored,
    unless a file read earlier (a patch) already opened that section, in
    which case both are laid onto it. A header whose name starts with a
    space, "=", "-" or "*" is decoration, and the keys under it are dropped.
  * A "#!repeat name=1-4 ... #!end" block is stamped out before reading.
  * A line is cut at "//" or "#"; ";" starts a comment only at line start
    (build 261116 also cuts at ";" inside a line).
  * Not modelled: the container-grid and animation templates the game
    expands after reading (they add Container and animation keys only).

GSCO (owner's 30 Nov directive): the rule file is versioned, deterministic data
(format mno-unit-rules/1) with no Sea Power code in it; only the merge model
and the patch writer here, and UnitRules.cs, know the game.

    python3 integration/unit-rules/unit_rules.py reach            # every unit each rule reaches
    python3 integration/unit-rules/unit_rules.py reach --json out.json
"""
import argparse
import fnmatch
import json
import re
import sys
from collections import OrderedDict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODS = ROOT / "mods-source"
VANILLA = "_vanilla"
RULES_FILE = Path(__file__).resolve().parent / "rules.json"
FORMAT = "mno-unit-rules/1"
CODEC = dict(encoding="utf-8", errors="surrogateescape")

_GAME_SECTION = re.compile(r"^\[(.+)\]")      # the game's own pattern: up to the last "]"
_DECORATION = re.compile(r"^[ =\-*]")
_COMMENT = re.compile(r"^(//|#|;)")
_RANGE = re.compile(r"^(\d+)-(\d+)$")
_NEWLINE = re.compile(r"\r\n|\n|\r")


# ---------------------------------------------------------------- ini reading

def strip_comment(line):
    """The game's cut: at "//" or "#", whichever comes first; ";" only at the start."""
    cut = len(line)
    for mark in ("//", "#"):
        i = line.find(mark)
        if 0 <= i < cut:
            cut = i
    s = line[:cut].strip()
    return "" if s.startswith(";") else s


def lines_of(text):
    """A file's lines as the game gets them (no byte order mark)."""
    return _NEWLINE.split(text.lstrip("\ufeff"))


def _targets(rest):
    return [t for t in (part.strip().replace("\\", "/") for part in rest.split(",")) if t]


def header(text):
    """(extend targets, prepend targets, copy sources) named in a file's
    header, the lines before its first section, as the game scans them."""
    extend, prepend, copy = [], [], []
    for raw in lines_of(text):
        t = raw.strip()
        if t.startswith("["):
            break
        if t[:6].lower() == "#!copy" and (len(t) == 6 or t[6].isspace()):
            copy += _targets(t[6:])
        elif t.startswith("#!prepend"):
            prepend += [x for x in _targets(t.replace("#!prepend", "")) if x not in prepend]
        elif t.startswith("#!extend"):
            extend += [x for x in _targets(t.replace("#!extend", "")) if x not in extend]
    return extend, prepend, copy


def aliases(text):
    """The target of every "#!alias" line of a file, in file order. The game
    takes them from any line, not only the header."""
    out = []
    for raw in lines_of(text):
        t = raw.strip()
        if t.startswith("#!alias"):
            target = t.replace("#!alias", "").strip().replace("\\", "/")
            if target and target not in out:
                out.append(target)
    return out


def directive(text):
    """("extend"|"prepend"|"alias"|"copy", first target) for a file, or (None, None)."""
    extend, prepend, copy = header(text)
    if extend:
        return "extend", extend[0]
    if prepend:
        return "prepend", prepend[0]
    alias = aliases(text)
    if alias:
        return "alias", alias[0]
    if copy:
        return "copy", copy[0]
    return None, None


def expand_repeats(lines):
    """Stamp out "#!repeat name=from-to|name=a|b ... #!end" blocks as the game does."""
    out, block, variables, count = [], None, None, 0
    for raw in lines:
        t = raw.strip()
        if t.startswith("#!repeat"):
            if block is not None:
                continue                      # nested: the game logs it and goes on
            block, variables, count = [], [], 1
            for arg in t[len("#!repeat"):].replace("\t", " ").split(" "):
                i = arg.find("=")
                if i <= 0:
                    continue
                m = _RANGE.match(arg[i + 1:])
                if m:
                    lo, hi = int(m.group(1)), int(m.group(2))
                    step = 1 if hi >= lo else -1
                    values = [str(lo + k * step) for k in range((hi - lo) * step + 1)]
                else:
                    values = arg[i + 1:].split("|")
                if len(values) > count:
                    count = len(values)
                variables.append(("{" + arg[:i] + "}", values))
        elif t.startswith("#!end"):
            if block is None:
                continue
            for n in range(count):
                for line in block:
                    for token, values in variables:
                        line = line.replace(token, values[min(n, len(values) - 1)])
                    out.append(line)
            block = variables = None
        elif block is not None:
            block.append(raw)
        else:
            out.append(raw)
    return out                                # a block without #!end is discarded


def blocks(text):
    """One file as the game reads it: [(section, [(key, value), ...]), ...] in
    file order, a section once for each time the file names it. Keys outside
    a section, or under a decoration header, are dropped."""
    out, cur = [], None
    for raw in expand_repeats(lines_of(text)):
        t = raw.strip()
        if _COMMENT.match(t):
            continue
        for mark in ("//", "#"):
            i = t.find(mark)
            if i >= 0:
                t = t[:i]
        t = t.strip()
        m = _GAME_SECTION.match(t)
        if m:
            if _DECORATION.match(m.group(1)):
                cur = None
            else:
                cur = []
                out.append((m.group(1), cur))
            continue
        if cur is None:
            continue
        parts = t.split("=")
        if len(parts) >= 2:
            cur.append((parts[0].strip(), "=".join(x.strip() for x in parts[1:])))
    return out


def read_into(ini, file_blocks):
    """Lay one file onto what was read before it: a key keeps its first value
    (key names without regard to case), and a section this file opens is read
    once, however often the file names it."""
    opened = set()
    for name, pairs in file_blocks:
        if name in opened:
            continue
        if name in ini:
            sec = ini[name]
        else:
            sec = ini[name] = OrderedDict()
            opened.add(name)
        have = {k.lower() for k in sec}
        for k, v in pairs:
            if k.lower() not in have:
                have.add(k.lower())
                sec[k] = v
    return ini


def parse(text):
    """OrderedDict section -> OrderedDict key -> value for one file read on
    its own, by the game's rules (read_into)."""
    return read_into(OrderedDict(), blocks(text))


def read(path):
    return Path(path).read_text(**CODEC)


# ---------------------------------------------------------------- the layers

def load_order(include_sest=False):
    tokens = []
    for line in (ROOT / "data" / "load-order.tokens.txt").read_text(**CODEC).splitlines():
        t = line.strip()
        if not t or t.startswith("#"):
            continue
        if t.startswith("SEST") and not include_sest:
            continue
        tokens.append(t)
    return tokens


class Layers:
    """A stack of mod folders, top first, ending with the game's own files.

    `tops` are extra folders laid above the Workshop mods (an MNO pack, to see
    what the game sees with it installed)."""

    UNIT_DIRS = ("vessels", "aircraft", "ammunition", "land_units", "vessels_overwrite",
                 "aircraft_overwrite", "ammunition_overwrite", "land_units_overwrite")

    def __init__(self, tops=(), tokens=None, mods=MODS):
        self.layers = [(Path(t).name, Path(t)) for t in tops]
        for tok in (load_order() if tokens is None else tokens):
            if (mods / tok).is_dir():
                self.layers.append((tok, mods / tok))
        self.layers.append((VANILLA, mods / VANILLA / "original"))
        self._whole = {}      # rel.lower() -> (token, path, rel as spelt) of the top whole file
        self._extends = {}    # target.lower() -> [path, ...] top layer first
        self._prepends = {}
        self._text = {}
        self._parsed = {}
        self._blocks = {}
        for token, base in self.layers:
            if not base.is_dir():
                continue
            # The game scans every .ini of a layer for patch lines, in any folder.
            for f in sorted(base.rglob("*.ini"), key=lambda q: q.relative_to(base).as_posix().lower()):
                extend, prepend, _copy = header(self._head(f))
                for registry, targets in ((self._extends, extend), (self._prepends, prepend)):
                    for target in targets:
                        files = registry.setdefault(target.lower(), [])
                        if f not in files:
                            files.append(f)
                sub = f.parent.name
                if f.parent.parent == base and sub in self.UNIT_DIRS and not sub.endswith("_overwrite") \
                        and not extend and not prepend:
                    rel = f"{sub}/{f.name}"
                    self._whole.setdefault(rel.lower(), (token, f, rel))

    @staticmethod
    def _head(path):
        """A file's header only: the lines up to its first section."""
        out = []
        with open(path, **CODEC) as fh:
            for line in fh:
                out.append(line)
                if line.strip().startswith("["):
                    break
        return "".join(out)

    def _t(self, path):
        if path not in self._text:
            self._text[path] = read(path)
        return self._text[path]

    def _b(self, path):
        if path not in self._blocks:
            self._blocks[path] = blocks(self._t(path))
        return self._blocks[path]

    def _p(self, path):
        """One file read on its own."""
        if path not in self._parsed:
            self._parsed[path] = read_into(OrderedDict(), self._b(path))
        return self._parsed[path]

    def whole(self, rel):
        """(token, path, rel) of the winning whole file, or None."""
        return self._whole.get(rel.lower())

    def units(self, pattern):
        """Relative paths (as spelt by their winning file) matching a glob."""
        return sorted(rel for (_tok, _p, rel) in self._whole.values()
                      if fnmatch.fnmatch(rel.lower(), pattern.lower()))

    def patches_on(self, rel):
        """The #!extend files on a unit's own path, top layer first."""
        hit = self.whole(rel)
        return [f for f in self._extends.get(rel.lower(), ()) if not hit or f != hit[1]]

    def prepends_on(self, rel):
        hit = self.whole(rel)
        return [f for f in self._prepends.get(rel.lower(), ()) if not hit or f != hit[1]]

    def copies_of(self, rel):
        """The whole files a unit's header copies from (#!copy), and theirs, in the game's order."""
        hit = self.whole(rel)
        if not hit:
            return []
        names, out, seen, i = list(header(self._t(hit[1]))[2]), [], set(), 0
        while i < len(names):
            name = names[i]
            i += 1
            if name.lower() in seen:
                continue
            seen.add(name.lower())
            source = self.whole(name)
            if not source or source[1] == hit[1]:
                continue
            out.append(source[1])
            names += header(self._t(source[1]))[2]
        return out

    def builds_on(self, rel):
        """The units this one takes content from as shipped (#!copy sources and
        #!alias targets, followed through), by their relative path."""
        out, queue = [], [rel]
        while queue:
            hit = self.whole(queue.pop(0))
            if not hit:
                continue
            for name in header(self._t(hit[1]))[2] + aliases(self._t(hit[1])):
                target = self.whole(name)
                if target and target[2].lower() != rel.lower() and target[2] not in out:
                    out.append(target[2])
                    queue.append(target[2])
        return out

    def merged(self, rel):
        """What the game reads for `rel`: its patches, the winning file, the
        files that one copies, its prepends, then every alias target met on
        the way, each as shipped; first value wins."""
        hit = self.whole(rel)
        if not hit:
            return None
        ini, queue, queued = OrderedDict(), [], []

        def feed(path):
            read_into(ini, self._b(path))
            for target in aliases(self._t(path)):
                if target not in queued:
                    queued.append(target)
                    queue.append(target)

        for f in self.patches_on(rel):
            feed(f)
        feed(hit[1])
        for f in self.copies_of(rel):
            feed(f)
        for f in self.prepends_on(rel):
            feed(f)
        while queue:
            target = self.whole(queue.pop(0))
            if target:
                feed(target[1])
        return ini


# ---------------------------------------------------------------- the rules

def load_rules(path=RULES_FILE):
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    if data.get("format") != FORMAT:
        raise SystemExit(f"{path}: format {data.get('format')!r}, expected {FORMAT!r}")
    return data["rules"]


def _matches_any(name, patterns):
    return any(re.fullmatch(p, name, re.I) for p in patterns)


def service_end(layers, rel):
    """The last year any variant of this unit is in service (ServiceDate=a|b),
    from its variants file, or its alias target's; None when undated."""
    seen = set()
    while rel and rel.lower() not in seen:
        seen.add(rel.lower())
        stem = rel[:-4]
        table = layers.merged(stem + "_variants.ini")
        if table:
            years = []
            for kv in table.values():
                m = re.match(r"\s*(\d{4})\s*\|\s*(\d{4})", kv.get("ServiceDate", ""))
                if m:
                    years.append(int(m.group(2)))
            if years:
                return max(years)
        hit = layers.whole(rel)
        targets = aliases(read(hit[1])) if hit else []
        rel = targets[0] if targets else None
    return None


def in_scope(rule, layers, rel):
    """(True, None) or (False, reason)."""
    scope = rule.get("scope", {})
    hit = layers.whole(rel)
    if hit is None:
        return False, "no such file"
    if fnmatch.fnmatch(rel.lower(), rule.get("skip_files", "").lower() or "\0"):
        return False, "skipped file"
    if hit[0] == VANILLA and not scope.get("game_units", False):
        return False, "the game's own unit"
    if hit[0].startswith("SEST") and not scope.get("mno_units", True):
        return False, "MNO's own unit"
    since = scope.get("in_service_from")
    if since:
        end = service_end(layers, rel)
        if end is not None and end < since:
            return False, f"out of service by {end}"
    return True, None


def evaluate(rule, merged):
    """{section: {key: value}} the rule would set on this merged view."""
    out = OrderedDict()
    sec_ok = rule["sections"]
    sec_skip = rule.get("skip_sections", [])
    when = rule.get("when", {})
    for sec, kv in merged.items():
        if not _matches_any(sec, sec_ok) or _matches_any(sec, sec_skip):
            continue
        keys = list(kv)
        if any(not any(re.fullmatch(p, k, re.I) and kv[k].strip() for k in keys) for p in when.get("has", [])):
            continue
        if any(any(re.fullmatch(p, k, re.I) for k in keys) for p in when.get("lacks", [])):
            continue
        have = {k.lower() for k in keys}
        sets = OrderedDict((k, v) for k, v in rule["set"].items() if k.lower() not in have)
        if sets:
            out[sec] = sets
    return out


def own_lists(layers, rel, section, key):
    """Every value the unit's own files set for [section] key, in the game's
    order: patches (top first), the winning file's own (an alias file's own,
    never its target's), prepends."""
    hit = layers.whole(rel)
    if not hit:
        return []
    files = layers.patches_on(rel) + [hit[1]] + layers.prepends_on(rel)
    out = []
    for f in files:
        for sec, kv in layers._p(f).items():
            if sec.lower() != section.lower():
                continue
            for k, v in kv.items():
                if k.lower() == key.lower():
                    out.append(v)
                    break
            break
    return out


def names(value):
    out = []
    for part in strip_comment(value or "").split(","):
        n = part.strip()
        if n and n.lower() not in {x.lower() for x in out}:
            out.append(n)
    return out


def merge_list(rule, layers, rel, merged):
    """{section: {key: merged list}} when other lists on the unit name types
    the game's list (the first one) lacks; MNO Runtime does the same."""
    sec = next((s for s in merged if s.lower() == rule["section"].lower()), None)
    if sec is None:
        return {}
    key = next((k for k in merged[sec] if k.lower() == rule["key"].lower()), None)
    if key is None or not merged[sec][key].strip():
        return {}
    current = names(merged[sec][key])
    have = {n.lower() for n in current}
    added = []
    for value in own_lists(layers, rel, rule["section"], rule["key"]):
        for n in names(value):
            if n.lower() not in have:
                have.add(n.lower())
                added.append(n)
    return {sec: {key: ",".join(current + added)}} if added else {}


def reach(rules, layers):
    """{rule id: {rel: {section: {key: value}}}} plus {rule id: {rel: reason}} for units left alone."""
    hits, left = {}, {}
    for rule in rules:
        hits[rule["id"]], left[rule["id"]] = OrderedDict(), OrderedDict()
        for rel in layers.units(rule["files"]):
            ok, why = in_scope(rule, layers, rel)
            merged = layers.merged(rel)
            if rule.get("kind") == "merge_list":
                change = merge_list(rule, layers, rel, merged) if merged else {}
            else:
                change = evaluate(rule, merged) if merged else {}
            if not change:
                continue
            if ok:
                hits[rule["id"]][rel] = change
            else:
                left[rule["id"]][rel] = why
    return hits, left


# ---------------------------------------------------------------- measured sizes

SIZE_KEYS = ("FrontalArea", "SideArea", "BottomArea", "Volume")


def size_in_use(merged, key):
    """(section, value) of a measured size as the game takes it
    (SeaPower.MeasuredData.Read): the key in [General] when it is a number
    above zero, else the key in [Measured], else None. Hull areas set a
    ship's sonar echo by aspect and its size as a gun target."""
    for section in ("General", "Measured"):
        for k, v in (merged or {}).get(section, {}).items():
            if k.lower() != key.lower():
                continue
            try:
                if float(v) > 0:
                    return section, v
            except ValueError:
                pass
            break
    return None


def fill_in_name(rel, suffix):
    return patch_name(rel, suffix)


def fill_in_text(rel, section, values, about):
    """A "#!prepend" file: the game reads it after the unit's own files, so
    each key counts only while the unit's author leaves it out."""
    lines = [f"#!prepend {rel}"] + [f"# {line}" for line in about] + ["", f"[{section}]"]
    lines += [f"{k}={v}" for k, v in values.items()]
    return "\n".join(lines) + "\n"


# ---------------------------------------------------------------- patches

def patch_name(rel, suffix):
    stem = Path(rel).stem
    safe = stem.encode("ascii", "replace").decode("ascii").replace("?", "_")
    return f"{Path(rel).parent.as_posix()}_overwrite/{safe}_{suffix}.ini"


def patch_text(rule, rel, change):
    lines = [f"#!extend {rel}",
             f"# MNO unit rule {rule['id']} (integration/unit-rules/rules.json): {rule['summary']}",
             "# Only the keys below are set; every other key stays the author's, so their updates come through.",
             "# MNO Runtime applies the same rule to units this file does not name (UnitRules=1).",
             ""]
    for sec, kv in change.items():
        lines.append(f"[{sec}]")
        for k, v in kv.items():
            lines.append(f"{k}={v}")
        lines.append("")
    return "\n".join(lines)


# ---------------------------------------------------------------- MNO Runtime

CSHARP = ROOT / "integration/beta-feature-parity/runtime/UnitRulesData.g.cs"
_FILES = re.compile(r"^([a-z_]+)/\*\.ini$", re.I)
_SKIP = re.compile(r"^\*([A-Za-z0-9_]+)\.ini$")


def _cs(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'


def _cs_list(items):
    return "new string[] { " + ", ".join(_cs(i) for i in items) + " }" if items else "Array.Empty<string>()"


def csharp(rules, source=RULES_FILE):
    """UnitRulesData.g.cs: the same rules for MNO Runtime (UnitRulesRules.cs).
    Only the shapes the Runtime reads are allowed: "<folder>/*.ini" and an
    optional "*<suffix>.ini" to skip."""
    import hashlib
    sha = hashlib.sha256(Path(source).read_bytes()).hexdigest()
    rows = []
    for rule in rules:
        m = _FILES.match(rule["files"])
        if not m:
            raise SystemExit(f"{rule['id']}: files must be '<folder>/*.ini' for MNO Runtime, not {rule['files']!r}")
        skip = rule.get("skip_files", "")
        n = _SKIP.match(skip) if skip else None
        if skip and not n:
            raise SystemExit(f"{rule['id']}: skip_files must be '*<suffix>.ini' for MNO Runtime, not {skip!r}")
        scope = rule.get("scope", {})
        if not scope.get("mno_units", True):
            raise SystemExit(f"{rule['id']}: MNO Runtime cannot tell MNO's own units apart; drop mno_units=false")
        if rule.get("kind") == "merge_list":
            rows.append(
                "\t\t\tUnitRule.MergeList(" + _cs(rule["id"]) + ", " + _cs(rule["summary"]) + ", " + _cs(m.group(1)) + ", "
                + _cs(n.group(1) if n else "") + ", " + str(int(scope.get("in_service_from") or 0)) + ", "
                + ("true" if scope.get("game_units", False) else "false") + ", "
                + _cs(rule["section"]) + ", " + _cs(rule["key"]) + ")")
            continue
        when = rule.get("when", {})
        pairs = [x for kv in rule["set"].items() for x in kv]
        rows.append(
            "\t\t\tnew UnitRule(" + _cs(rule["id"]) + ", " + _cs(rule["summary"]) + ", " + _cs(m.group(1)) + ", "
            + _cs(n.group(1) if n else "") + ", " + str(int(scope.get("in_service_from") or 0)) + ", "
            + ("true" if scope.get("game_units", False) else "false") + ",\n\t\t\t\t"
            + _cs_list(rule["sections"]) + ", " + _cs_list(rule.get("skip_sections", [])) + ",\n\t\t\t\t"
            + _cs_list(when.get("has", [])) + ", " + _cs_list(when.get("lacks", [])) + ",\n\t\t\t\t"
            + _cs_list(pairs) + ")")
    return ("// <auto-generated>\n"
            "// From integration/unit-rules/rules.json by integration/unit-rules/unit_rules.py csharp.\n"
            "// Do not edit: change rules.json and run the command again (tools/tests/test_unit_rules.py checks).\n"
            "// </auto-generated>\n"
            "using System;\n\n"
            "namespace Sest.RuntimeFixes;\n\n"
            "internal static class UnitRulesData\n{\n"
            f"\tinternal const string Format = {_cs(FORMAT)};\n\n"
            f"\tinternal const string RulesSha256 = {_cs(sha)};\n\n"
            "\tinternal static UnitRule[] Rules()\n\t{\n\t\treturn new UnitRule[]\n\t\t{\n"
            + ",\n".join(rows) + "\n\t\t};\n\t}\n}\n")


# ---------------------------------------------------------------- command line

def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n", 1)[0])
    sub = ap.add_subparsers(dest="cmd", required=True)
    r = sub.add_parser("reach", help="list every unit each rule reaches in the captured mods")
    r.add_argument("--json")
    w = sub.add_parser("patches", help="write the #!extend patches into a pack folder")
    w.add_argument("pack", help="pack folder (its <dir>_overwrite folders get the patches)")
    w.add_argument("--suffix", default="UnitRules_SEST")
    c = sub.add_parser("csharp", help="write UnitRulesData.g.cs for MNO Runtime")
    c.add_argument("--check", action="store_true", help="fail when the file is out of date")
    args = ap.parse_args(argv)
    rules = load_rules()
    if args.cmd == "csharp":
        text = csharp(rules)
        if args.check:
            ok = CSHARP.is_file() and CSHARP.read_text(encoding="utf-8") == text
            print(f"{CSHARP.relative_to(ROOT)}: {'up to date' if ok else 'OUT OF DATE (run unit_rules.py csharp)'}")
            return 0 if ok else 1
        CSHARP.write_text(text, encoding="utf-8", newline="\n")
        print(f"wrote {CSHARP.relative_to(ROOT)} ({len(rules)} rule(s))")
        return 0
    layers = Layers()
    hits, left = reach(rules, layers)
    if args.cmd == "patches":
        pack = Path(args.pack)
        n = 0
        by_rel = OrderedDict()
        for rule in rules:
            if rule.get("kind") == "merge_list":
                continue    # a patch could only freeze the list again: load time only
            for rel, change in hits[rule["id"]].items():
                by_rel.setdefault(rel, []).append((rule, change))
        for rel, items in by_rel.items():
            body = []
            for rule, change in items:
                body.append(patch_text(rule, rel, change))
            text = body[0] if len(body) == 1 else body[0] + "\n".join(b.split("\n", 1)[1] for b in body[1:])
            out = pack / patch_name(rel, args.suffix)
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_text(text, encoding="utf-8", newline="\n")
            n += 1
        print(f"wrote {n} patch file(s) under {pack}")
        return 0
    for rule in rules:
        h = hits[rule["id"]]
        n_sec = sum(len(c) for c in h.values())
        by_tok = {}
        for rel in h:
            by_tok[layers.whole(rel)[0]] = by_tok.get(layers.whole(rel)[0], 0) + 1
        print(f"{rule['id']}: {len(h)} units, {n_sec} sections; left alone {len(left[rule['id']])}")
        for tok, n in sorted(by_tok.items(), key=lambda x: -x[1]):
            print(f"   {n:4d}  {tok}")
    if args.json:
        Path(args.json).write_text(json.dumps({"hits": hits, "left": left}, indent=1), encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
