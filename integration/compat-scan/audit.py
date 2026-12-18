#!/usr/bin/env python3
"""MNO's compatibility audit of the code mods it requires.

Joins the raw tables CompatScan.exe writes (modules.tsv, patches.tsv,
lookups.tsv, missing-refs.tsv) with what MNO already knows about each author
image (by SHA-256):

  - MNO Loader adapters and reviews (integration/beta-anchorchain/source and
    integration/mno-loader/src: an "...Hash" constant an ImageAdapter lists,
    or a reviewed BepInEx pin),
  - the author images SEST's own plugins bind (data/author-images.json,
    data/dcm-images.json) and the reviewed workshop code list
    (data/reviewed-workshop-code.json),

and writes COMPAT-AUDIT.md: per Workshop item what runs, what MNO adapts,
which unresolved references no MNO adapter answers (the author-report list),
and the shared patch targets among the Required Items with a risk note.

    python3 integration/compat-scan/audit.py <scan out dir> <REQUIRED-ITEMS-1.0.txt> <output.md>

Reads only.
"""
import csv
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def tsv(path):
    with open(path, encoding="utf-8") as f:
        return list(csv.DictReader(f, delimiter="\t"))


def pins():
    """sha256 -> list of (what, where) MNO already knows about that image."""
    known = defaultdict(list)
    sources = list((ROOT / "integration/beta-anchorchain/source").glob("*.cs")) + list((ROOT / "integration/mno-loader/src").rglob("*.cs"))
    for f in sources:
        text = f.read_text(encoding="utf-8")
        consts = {m.group(1): m.group(2) for m in re.finditer(r'(\w+)\s*=\s*"([0-9a-f]{64})"', text)}
        adapters = {}
        for m in re.finditer(r'Name\s*=\s*"(\w+)",\s*Hashes\s*=\s*new\[\]\s*\{([^}]*)\}', text):
            for c in re.findall(r"\w+", m.group(2)):
                adapters[c] = m.group(1)
        for name, sha in consts.items():
            if name in adapters:
                known[sha].append(("MNO Loader adapter " + adapters[name], f.name))
        for m in re.finditer(r'\["([0-9a-f]{64})"\]\s*=\s*new\(\)\s*\{\s*WorkshopId\s*=\s*"(\d+)",\s*File\s*=\s*"([^"]+)"', text):
            known[m.group(1)].append(("MNO Loader review (runs as published)", f.name))
    # adapters whose hash constant is declared in another file than the adapter
    all_consts = {}
    for f in sources:
        for m in re.finditer(r'(\w+)\s*=\s*"([0-9a-f]{64})"', f.read_text(encoding="utf-8")):
            all_consts.setdefault(m.group(1), m.group(2))
    for f in sources:
        for m in re.finditer(r'Name\s*=\s*"(\w+)",\s*Hashes\s*=\s*new\[\]\s*\{([^}]*)\}', f.read_text(encoding="utf-8")):
            for c in re.findall(r"\w+", m.group(2)):
                sha = all_consts.get(c)
                if sha and not any(w.startswith("MNO Loader adapter") for w, _ in known[sha]):
                    known[sha].append(("MNO Loader adapter " + m.group(1), f.name))
    arrays = {}
    for f in sources:
        text = f.read_text(encoding="utf-8")
        for m in re.finditer(r'string\[\]\s+(\w+)\s*=\s*\{([^}]*)\}', text):
            arrays[m.group(1)] = re.findall(r"\w+", m.group(2))
    for f in sources:
        text = f.read_text(encoding="utf-8")
        # an adapter whose Hashes is a named array (Campaign261123: Hashes = CampaignHashes)
        for m in re.finditer(r'Name\s*=\s*"(\w+)",\s*Hashes\s*=\s*(\w+)\s*,', text):
            for c in arrays.get(m.group(2), []):
                sha = all_consts.get(c)
                if sha and not any(w == "MNO Loader adapter " + m.group(1) for w, _ in known[sha]):
                    known[sha].append(("MNO Loader adapter " + m.group(1), f.name))
        # the fork's built-in rewrites (AdaptCapturedImage: hash == StrikeHash, IndexOf(CampaignHashes, hash))
        for m in re.finditer(r'hash\s*==\s*(\w+Hash)\b', text):
            sha = all_consts.get(m.group(1))
            if sha:
                known[sha].append(("MNO Loader built-in rewrites", f.name))
        for m in re.finditer(r'Array\.IndexOf\((\w+),\s*hash\)', text):
            for c in arrays.get(m.group(1), []):
                sha = all_consts.get(c)
                if sha:
                    known[sha].append(("MNO Loader built-in rewrites", f.name))
    data = ROOT / "data"
    try:
        for item, files in json.loads((data / "reviewed-workshop-code.json").read_text(encoding="utf-8")).items():
            if isinstance(files, dict):
                for dll, sha in files.items():
                    if isinstance(sha, str):
                        known[sha].append(("reviewed workshop code", "data/reviewed-workshop-code.json"))
    except (OSError, ValueError):
        pass
    for name in ("author-images.json", "dcm-images.json"):
        try:
            text = (data / name).read_text(encoding="utf-8")
        except OSError:
            continue
        for sha in set(re.findall(r"[0-9a-f]{64}", text)):
            known[sha].append(("bound by SEST plugins", "data/" + name))
    return known


def names(required_path):
    out = {}
    for line in Path(required_path).read_text(encoding="utf-8").splitlines():
        m = re.match(r"\s+(\d{9,11})\s{2}(.+)$", line)
        if m:
            out[m.group(1)] = m.group(2).strip()
    out.setdefault("3849057685", "Modern Naval Operations (MNO)")
    out.setdefault("MNO-Loader-3857664985", "MNO Loader")
    return out


def main():
    if len(sys.argv) != 4:
        print(__doc__)
        return 2
    scan, required, output = Path(sys.argv[1]), sys.argv[2], Path(sys.argv[3])
    modules = tsv(scan / "modules.tsv")
    patches = tsv(scan / "patches.tsv")
    lookups = tsv(scan / "lookups.tsv")
    missing = tsv(scan / "missing-refs.tsv")
    known = pins()
    title = names(required)

    by_item = defaultdict(list)
    for m in modules:
        by_item[m["item"]].append(m)
    adapted_dlls = set()
    lines = []
    w = lines.append
    w("# MNO 1.1 compatibility audit: Required Items with code")
    w("")
    w("Generated by `integration/compat-scan/audit.py` from a CompatScan run. Every code mod among MNO's Required Items, read")
    w("against the captured game assembly. **Status** says what MNO already does about that exact image (by SHA-256);")
    w("**Unresolved** counts compiled references and by-name lookups into the game that no longer resolve.")
    w("An unresolved reference is a *candidate* problem: the mod may guard it (try/catch, a fallback name), and an MNO Loader")
    w("adapter may rewrite it at load. Rows marked **open** have unresolved references and no MNO adapter for that image.")
    w("")
    w("| Item | Mod | DLL | Version | Status | Unresolved | |")
    w("|---|---|---|---|---|---:|---|")
    open_rows = []
    for item in sorted(by_item, key=lambda k: (k.startswith("MNO"), title.get(k, k).lower())):
        for m in by_item[item]:
            status = sorted({k for k, _ in known.get(m["sha256"], [])})
            if not status and item in ("3849057685", "MNO-Loader-3857664985"):
                status = ["MNO's own (built from this repository)"]
            adapted = any(s.startswith("MNO Loader adapter") or s == "MNO Loader built-in rewrites" for s in status)
            if adapted:
                adapted_dlls.add((item, m["dll"]))
            unresolved = int(m["missing_refs"]) + int(m["name_lookups_missing"])
            flag = ""
            if unresolved and not adapted:
                flag = "**open**"
                open_rows.append((item, m))
            ver = m["entry"].split(" ")[-1] if m["entry"] else m["assembly"].split(" ")[-1]
            w("| {} | {} | {} | {} | {} | {} | {} |".format(item, title.get(item, "?"), m["dll"], ver,
                                                           "; ".join(status) or "not reviewed (runs as published)", unresolved, flag))
    w("")
    w("## Open: unresolved references no MNO adapter answers")
    w("")
    w("These are the author-report candidates. Each needs a look at the decompiled code to see whether the mod guards it.")
    w("")
    for item, m in open_rows:
        w("### {} {} ({})".format(item, title.get(item, "?"), m["dll"]))
        w("")
        for r in missing:
            if r["item"] == item and r["dll"] == m["dll"]:
                where = r.get("used_in") or ""
                w("- {}: `{}`{}".format(r["kind"], r["member"], " (used in {})".format(where) if where else ""))
        for r in lookups:
            if r["item"] == item and r["dll"] == m["dll"] and r["status"] not in ("ok", "other assembly"):
                w("- by name ({}): `{}` `{}`".format(r["call"], r["type"], r["name"]))
        w("")
    w("## Shared patch targets among the Required Items")
    w("")
    w("Fixed-target attribute patches only (CompatScan's patches.tsv). A bool prefix that returns false skips the original")
    w("for everyone: under HarmonyX (BepInEx, Keel) the other prefixes and all postfixes still run, so each sees a method")
    w("that did not run. Two transpilers on one method each see the other's rewritten IL. \"Same author\" rows are one")
    w("author's own mods sharing a method, which that author already keeps in step.")
    w("")
    w("| Game method | Items | Kinds | Risk |")
    w("|---|---|---|---|")
    groups = defaultdict(list)
    for p in patches:
        if "<TargetMethod()" in p["target"]:
            continue
        groups[p["target"]].append(p)
    for target in sorted(groups):
        g = groups[target]
        items = sorted({p["item"] for p in g})
        if len(items) < 2:
            continue
        skip = [p for p in g if p["can_skip_original"] == "yes"]
        trans = {p["item"] for p in g if p["kind"] == "transpiler"}
        if skip and len({p["item"] for p in skip}) > 1:
            risk = "several bool prefixes: any one returning false skips the original for all"
        elif skip:
            risk = "bool prefix in " + ", ".join(sorted({p["item"] for p in skip}))
        elif len(trans) > 1:
            risk = "two transpilers"
        else:
            risk = "order only"
        kinds = ", ".join("{} {}".format(title.get(p["item"], p["item"])[:28], p["kind"]) for p in g)
        w("| `{}` | {} | {} | {} |".format(target, len(items), kinds, risk))
    w("")
    output.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("wrote", output, "items", len(by_item), "open", len(open_rows))
    return 0


if __name__ == "__main__":
    sys.exit(main())
