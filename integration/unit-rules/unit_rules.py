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

THE GAME'S MERGE, AS MODELLED HERE (Seapower-Scripts 261216 IniHandler.open,
read 19 Dec 2026 for the loadout merge; LoadoutMergeRules.cs says the same):

  * Layers are the Mod Manager list, top first, then the game's own files.
    A whole file comes from the top layer that has it.
  * Every layer's "#!extend <path>" files are read first, top layer first,
    then the winning whole file, then its "#!prepend" files. Each key keeps
    the FIRST value it meets, so a patch sets only the keys it names.
  * An "#!alias <target>" file is read on top of its target's winning whole
    file as shipped: patches on the alias path apply, patches on the target
    path do not reach it. So a patch must name the alias path itself, and is
    worked out here on the alias file's merged view (its target's launchers
    included).
  * A line is cut at "//" or "#"; ";" starts a comment only at line start.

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

_DIRECTIVE = re.compile(r"^\ufeff?\s*#!(extend|alias|prepend|copy)\s+(\S.*?)\s*$", re.I)
_SECTION = re.compile(r"^\[([^\]]+)\]")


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


def directive(text):
    """("extend"|"alias"|"prepend"|"copy", target) from a file's first line, or (None, None)."""
    first = text.split("\n", 1)[0]
    m = _DIRECTIVE.match(first)
    if not m:
        return None, None
    return m.group(1).lower(), m.group(2).strip().replace("\\", "/")


def parse(text):
    """OrderedDict section -> OrderedDict key -> value. Within one file the
    first value of a key is kept, as the game keeps it across files."""
    out = OrderedDict()
    cur = None
    for raw in text.splitlines():
        if raw.lstrip().startswith("#!"):
            continue
        line = strip_comment(raw)
        if not line:
            continue
        m = _SECTION.match(line)
        if m:
            cur = out.setdefault(m.group(1).strip(), OrderedDict())
            continue
        if cur is not None and "=" in line:
            k, v = line.split("=", 1)
            cur.setdefault(k.strip(), v.strip())
    return out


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
        self._extends = {}    # rel.lower() -> [path, ...] top layer first
        self._prepends = {}
        self._parsed = {}
        for token, base in self.layers:
            for sub in self.UNIT_DIRS:
                d = base / sub
                if not d.is_dir():
                    continue
                for f in sorted(d.glob("*.ini")):
                    text = read(f)
                    kind, target = directive(text)
                    if kind == "extend":
                        self._extends.setdefault(target.lower(), []).append(f)
                    elif kind == "prepend":
                        self._prepends.setdefault(target.lower(), []).append(f)
                    elif not sub.endswith("_overwrite"):
                        rel = f"{sub}/{f.name}"
                        self._whole.setdefault(rel.lower(), (token, f, rel))

    def _p(self, path):
        if path not in self._parsed:
            self._parsed[path] = parse(read(path))
        return self._parsed[path]

    def whole(self, rel):
        """(token, path, rel) of the winning whole file, or None."""
        return self._whole.get(rel.lower())

    def units(self, pattern):
        """Relative paths (as spelt by their winning file) matching a glob."""
        return sorted(rel for (_tok, _p, rel) in self._whole.values()
                      if fnmatch.fnmatch(rel.lower(), pattern.lower()))

    def patches_on(self, rel):
        return list(self._extends.get(rel.lower(), ()))

    def merged(self, rel, _depth=0):
        """What the game reads for `rel`: patches, the winning file (an alias
        file on top of its target as shipped), then prepends; first value wins."""
        hit = self.whole(rel)
        if not hit or _depth > 8:
            return None
        sources = [self._p(p) for p in self._extends.get(rel.lower(), ())]
        sources.append(self._p(hit[1]))
        kind, target = directive(read(hit[1]))
        if kind == "alias":
            base = self.whole(target)
            if base:
                sources.append(self._as_shipped(target, _depth + 1))
        sources += [self._p(p) for p in self._prepends.get(rel.lower(), ())]
        return combine(sources)

    def _as_shipped(self, rel, depth):
        hit = self.whole(rel)
        if not hit:
            return OrderedDict()
        own = self._p(hit[1])
        kind, target = directive(read(hit[1]))
        if kind == "alias" and depth <= 8:
            return combine([own, self._as_shipped(target, depth + 1)])
        return own


def combine(sources):
    out = OrderedDict()
    for src in sources:
        for sec, kv in src.items():
            dst = out.setdefault(sec, OrderedDict())
            for k, v in kv.items():
                dst.setdefault(k, v)
    return out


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
        kind, target = directive(read(hit[1])) if hit else (None, None)
        rel = target if kind == "alias" else None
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
    files = layers.patches_on(rel) + [hit[1]] + list(layers._prepends.get(rel.lower(), ()))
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
