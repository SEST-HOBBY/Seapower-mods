"""Read a unit file the way Sea Power 0.9.3 assembles it from every mod layer.

`winning_file` (integration/mission-seeds/refine_civ_traffic.py) answers which
copy of a path loads. Since 0.9.2 that is no longer the whole answer: the game
also applies modifier files. Read from the 261130 `Seapower-Scripts.dll`
(`IniHandler.open`, `ReadFileToIni`, `ScanForModifierFiles`):

  1. every `#!extend <target>` file of every root-mounted layer is read FIRST,
     layers in Mod Manager order and, inside a layer, in the order the folder
     scan lists them;
  2. then the winning file itself;
  3. then its `#!copy` sources, then every `#!prepend` file;
  4. then each `#!alias` base, read raw (the base's own extends are NOT
     applied to an alias), chains followed.

Across those files a section merges and the FIRST value of a key wins. Inside
one file a repeated section is ignored. A line is a comment when it starts
with //, # or ; and anything after ;, // or # is cut off. A section whose name
starts with a space, =, - or * is not a section (the `[---- Loadouts ----]`
banners).

The consequence that matters for loadouts: an extend that sets
`[WeaponSystems] AvailableLoadouts` replaces the list of the winning file, so
two mods (or a mod and a SEST fork) that each add loadouts by repeating the
list hide each other's. `effective()` shows the list the game will use, and
`sources()` says which file set each key.

    sys.path.insert(0, str(ROOT / "integration"))
    from common.effective_ini import effective, layer_roots
"""
import functools
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODS = ROOT / "mods-source"
VANILLA = MODS / "_vanilla" / "original"
sys.path.insert(0, str(ROOT / "integration" / "mission-seeds"))
from refine_civ_traffic import load_order, sest_sources  # noqa: E402

SECTION = re.compile(r"^\[(.+)\]")
COMMENT = re.compile(r"^(//|#|;)")
CUT = re.compile(r";|//|#")
DIRECTIVE = re.compile(r"^#!(extend|prepend|alias|copy)\b\s*(.*)$")


def layer_roots(exclude=()):
    """Every mod folder the game mounts at its root, highest priority first.

    SEST packs stand in for the consolidated SEST token (as sest_sources
    explains); the Workshop mods follow in the canonical order, then the
    exported mods the order does not list yet, then the game's own files.
    `exclude` drops layers by folder (a pack reading the collection without
    its own previous output).
    """
    skip = {Path(p).resolve() for p in exclude}
    out = []
    for token in load_order():
        if token.startswith("SEST_"):
            out += [p for p in sest_sources() if p.resolve() not in skip]
            continue
        d = MODS / token
        if d.is_dir() and d.resolve() not in skip:
            out.append(d)
    listed = set(out)
    for d in sorted(p for p in MODS.iterdir() if p.is_dir() and p.name[0].isdigit()):
        if d not in listed and d.resolve() not in skip:
            out.append(d)
    out.append(VANILLA)
    return out


@functools.lru_cache(maxsize=None)
def _lines(path):
    return Path(path).read_text(encoding="utf-8", errors="replace").splitlines()


def header_directives(path):
    """(kind, [targets]) for each directive line above the first section."""
    out = []
    for raw in _lines(str(path)):
        s = raw.strip()
        if s.startswith("["):
            break
        m = DIRECTIVE.match(s)
        if m:
            out.append((m.group(1), [t.strip().replace("\\", "/") for t in m.group(2).split(",")
                                     if t.strip()]))
    return out


@functools.lru_cache(maxsize=None)
def _ci_files(root):
    """Lowercased relative path -> real path, every .ini of one layer."""
    r = Path(root)
    return {p.relative_to(r).as_posix().lower(): p for p in r.rglob("*.ini")}


def _resolve(root, relpath):
    return _ci_files(str(root)).get(relpath.lower())


@functools.lru_cache(maxsize=None)
def _modifier_registry(roots):
    """target (lowercase) -> {'extend': [files], 'prepend': [files]}, game order."""
    reg = {}
    for root in roots:
        files = sorted(_ci_files(str(root)).values(), key=lambda p: p.as_posix().lower())
        for f in files:
            for kind, targets in header_directives(f):
                if kind not in ("extend", "prepend"):
                    continue
                for t in targets:
                    lst = reg.setdefault(t.lower(), {"extend": [], "prepend": []})[kind]
                    if f not in lst:
                        lst.append(f)
    return reg


def winning(relpath, roots):
    for r in roots:
        f = _resolve(r, relpath)
        if f:
            return f
    return None


def parse(path):
    """[(section, [(key, value)])] in file order, game rules, repeats dropped."""
    out, seen, cur = [], set(), None
    for raw in _lines(str(path)):
        s = raw.strip()
        if COMMENT.match(s):
            continue
        s = CUT.split(s, 1)[0].strip()
        m = SECTION.match(s)
        if m:
            name = m.group(1)
            if re.match(r"^[ =\-*]", name) or name in seen:
                cur = None
                continue
            seen.add(name)
            cur = (name, [])
            out.append(cur)
            continue
        if cur is None or "=" not in s:
            continue
        k, v = s.split("=", 1)
        cur[1].append((k.strip(), "=".join(p.strip() for p in v.split("="))))
    return out


class Effective:
    """The merged ini: data[section][key] = value, plus who set each key."""

    def __init__(self):
        self.data = {}
        self.order = []
        self.origin = {}
        self.files = []

    def add_file(self, path):
        self.files.append(path)
        for name, pairs in parse(path):
            sec = self.data.get(name)
            if sec is None:
                sec = self.data[name] = {}
                self.order.append(name)
            for k, v in pairs:
                kl = k.lower()
                if kl not in {x.lower() for x in sec}:
                    sec[k] = v
                    self.origin[(name, kl)] = path

    def get(self, section, key, default=None):
        sec = self.data.get(section)
        if not sec:
            return default
        for k, v in sec.items():
            if k.lower() == key.lower():
                return v
        return default

    def has_section(self, section):
        return section in self.data

    def set_by(self, section, key):
        return self.origin.get((section, key.lower()))


def effective(relpath, exclude=(), extends=True):
    """The unit file `relpath` as the game assembles it, ignoring `exclude` layers.

    Returns an Effective, or None when no layer ships the file.
    """
    roots = tuple(layer_roots(exclude))
    target = winning(relpath, roots)
    if target is None:
        return None
    reg = _modifier_registry(roots).get(relpath.lower(), {"extend": [], "prepend": []})
    eff = Effective()
    if extends:
        for f in reg["extend"]:
            if f != target:
                eff.add_file(f)
    eff.add_file(target)
    queue = []
    for kind, targets in header_directives(target):
        if kind == "copy":
            for t in targets:
                f = winning(t, roots)
                if f:
                    eff.add_file(f)
    if extends:
        for f in reg["prepend"]:
            if f != target:
                eff.add_file(f)
    seen = set()
    for kind, targets in header_directives(target):
        if kind == "alias":
            queue += targets
    while queue:
        t = queue.pop(0)
        if t.lower() in seen:
            continue
        seen.add(t.lower())
        f = winning(t, roots)
        if f is None:
            continue
        eff.add_file(f)
        for kind, targets in header_directives(f):
            if kind == "alias":
                queue += targets
    eff.target = target
    eff.extends = [] if not extends else [f for f in reg["extend"] if f != target]
    return eff


def provider_of(path):
    """A layer's short name: the Workshop id, the SEST pack folder or _vanilla."""
    p = Path(path).resolve()
    try:
        parts = p.relative_to(ROOT).parts
    except ValueError:
        return str(path)
    if parts[0] == "mods-source":
        return parts[1]
    if parts[0] == "integration" and len(parts) > 2:
        return parts[2]
    return parts[0]
