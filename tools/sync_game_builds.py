#!/usr/bin/env python3
"""Write data/game-builds.json into the C# that checks the game build.

MNO used to pin one Seapower-Scripts.dll hash in each plugin and in the
compat pack (seven places in C#, more in scripts), so every game update
turned every SEST feature off until each pin was edited by hand. The
reviewed builds now live in data/game-builds.json alone; this tool writes
them, unchanged, into one small generated file per C# assembly that needs
them:

  integration/beta-anchorchain/source/AssemblyPolicy.GameBuilds.cs
      compat pack claims (MNO Loader links it) and the adapters' native check
  integration/beta-feature-parity/runtime/GameBuilds.cs   SEST Runtime Fixes
  integration/beta-feature-parity/ui/GameBuilds.cs        SEST UI Follow-up
  integration/beta-feature-parity/identify/GameBuilds.cs  SEST Identify Paths

The same goes for the Dynamic Campaign Mod images the GCO features were
reviewed against (data/dcm-images.json), written as a DcmImages class into

  integration/beta-feature-parity/runtime/DcmImages.cs    SEST Runtime Fixes
  integration/beta-feature-parity/ui/DcmImages.cs         SEST UI Follow-up

together with what each GCO feature needs from an image that is not on that
list yet (data/dcm-contracts.json, fingerprints written by
tools/dcm_contracts.py), written as a DcmContracts class into

  integration/beta-feature-parity/runtime/DcmContracts.cs SEST Runtime Fixes

and for the other authors' mods whose internals SEST binds (Pop-Out Windows,
Group Manager, Contact Log, Combat Cost Tracker, ...: data/author-images.json),
written as an AuthorImages class into

  integration/beta-feature-parity/runtime/AuthorImages.cs    SEST Runtime Fixes
  integration/beta-feature-parity/ui/AuthorImages.cs         SEST UI Follow-up
  integration/beta-feature-parity/identify/AuthorImages.cs   SEST Identify Paths

    python3 tools/sync_game_builds.py          # write the files
    python3 tools/sync_game_builds.py --check  # exit 1 if any is out of date

The output is deterministic (no time stamp), so an unchanged list writes the
same bytes; tools/tests/test_game_builds.py runs --check.
"""
import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "data" / "game-builds.json"

# (file, namespace, class declaration, visibility of the class)
TARGETS = [
    ("integration/beta-anchorchain/source/AssemblyPolicy.GameBuilds.cs", "AnchorChain",
     "public static partial class BetaAssemblyPolicy"),
    ("integration/beta-feature-parity/runtime/GameBuilds.cs", "Sest.RuntimeFixes",
     "internal static class GameBuilds"),
    ("integration/beta-feature-parity/ui/GameBuilds.cs", "Sest.UiFixes",
     "internal static class GameBuilds"),
    ("integration/beta-feature-parity/identify/GameBuilds.cs", "Sest.IdentifyDataPaths",
     "internal static class GameBuilds"),
]

DCM_SOURCE = ROOT / "data" / "dcm-images.json"
DCM_TARGETS = [
    ("integration/beta-feature-parity/runtime/DcmImages.cs", "Sest.RuntimeFixes"),
    ("integration/beta-feature-parity/ui/DcmImages.cs", "Sest.UiFixes"),
]

CONTRACT_SOURCE = ROOT / "data" / "dcm-contracts.json"
CONTRACT_TARGET = ("integration/beta-feature-parity/runtime/DcmContracts.cs", "Sest.RuntimeFixes")

AUTHOR_SOURCE = ROOT / "data" / "author-images.json"
AUTHOR_TARGETS = [
    ("integration/beta-feature-parity/runtime/AuthorImages.cs", "Sest.RuntimeFixes"),
    ("integration/beta-feature-parity/ui/AuthorImages.cs", "Sest.UiFixes"),
    ("integration/beta-feature-parity/identify/AuthorImages.cs", "Sest.IdentifyDataPaths"),
]

AUTHOR_CONTRACT_SOURCE = ROOT / "data" / "author-contracts.json"
AUTHOR_CONTRACT_TARGET = ("integration/beta-feature-parity/runtime/AuthorContracts.cs", "Sest.RuntimeFixes")

HEX64 = re.compile(r"^[0-9a-f]{64}$")
IDENT = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")


def load():
    data = json.loads(SOURCE.read_text(encoding="utf-8"))
    if data.get("format") != 1:
        sys.exit(f"{SOURCE}: format must be 1")
    builds = data.get("builds") or []
    seen = set()
    for b in builds:
        sha = b.get("seapower_scripts_sha256", "")
        if not HEX64.match(sha):
            sys.exit(f"{SOURCE}: {b.get('version')}: not a full lowercase SHA-256")
        if sha in seen:
            sys.exit(f"{SOURCE}: {sha} listed twice")
        if b.get("status") not in ("reviewed", "played"):
            sys.exit(f"{SOURCE}: {b.get('version')}: status must be reviewed or played")
        if not re.match(r"^\d+\.\d+\.\d+-\w+$", b.get("version", "")):
            sys.exit(f"{SOURCE}: {b.get('version')!r} is not a game version like 0.9.3-261204b")
        seen.add(sha)
    if not builds:
        sys.exit(f"{SOURCE}: no builds")
    return builds


def render(namespace, declaration, builds):
    rows = "\n".join(f'        "{b["seapower_scripts_sha256"]}", // {b["version"]} ({b["status"]} {b["reviewed"]})'
                     for b in builds)
    names = "\n".join(f'        "{b["version"]}",' for b in builds)
    prefix = "GameBuild" if declaration.startswith("public static partial class BetaAssemblyPolicy") else ""
    return f"""// <auto-generated> by tools/sync_game_builds.py from data/game-builds.json. Do not edit:
// add a build there and run the tool. </auto-generated>
using System;

namespace {namespace};

{declaration}
{{
    // SHA-256 of Sea Power_Data/Managed/Seapower-Scripts.dll for every build
    // MNO's code was reviewed on, oldest first.
    internal static readonly string[] Reviewed{prefix}Hashes = {{
{rows}
    }};

    internal static readonly string[] Reviewed{prefix}Versions = {{
{names}
    }};

    internal static bool IsReviewed{prefix}(string sha256) =>
        Array.IndexOf(Reviewed{prefix}Hashes, (sha256 ?? "").Trim().ToLowerInvariant()) >= 0;

    // "0.9.3-261204b" for a reviewed build, else the hash's first 8 digits.
    internal static string {prefix}Name(string sha256)
    {{
        int i = Array.IndexOf(Reviewed{prefix}Hashes, (sha256 ?? "").Trim().ToLowerInvariant());
        return i >= 0 ? Reviewed{prefix}Versions[i] : (sha256 ?? "").Length >= 8 ? sha256.Substring(0, 8) : "(none)";
    }}
}}
"""


def load_dcm():
    data = json.loads(DCM_SOURCE.read_text(encoding="utf-8"))
    if data.get("format") != 1:
        sys.exit(f"{DCM_SOURCE}: format must be 1")
    images = data.get("images") or []
    seen = set()
    for i in images:
        sha = i.get("sha256", "")
        if not HEX64.match(sha):
            sys.exit(f"{DCM_SOURCE}: {i.get('version')}: not a full lowercase SHA-256")
        if sha in seen:
            sys.exit(f"{DCM_SOURCE}: {sha} listed twice")
        if i.get("status") not in ("reviewed", "played"):
            sys.exit(f"{DCM_SOURCE}: {i.get('version')}: status must be reviewed or played")
        if not re.match(r"^\d+\.\d+\.\d+$", i.get("version", "")):
            sys.exit(f"{DCM_SOURCE}: {i.get('version')!r} is not a version like 1.0.5")
        withheld = i.get("withheld", {})
        if not isinstance(withheld, dict) or any(not isinstance(k, str) or not isinstance(v, str) or not k.strip() or not v.strip()
                                                 or '"' in k + v or "\\" in k + v for k, v in withheld.items()):
            sys.exit(f"{DCM_SOURCE}: {i.get('version')}: withheld must map a feature's name to the reason, in plain text")
        seen.add(sha)
    if not images:
        sys.exit(f"{DCM_SOURCE}: no images")
    return images


def render_dcm(namespace, images):
    rows = "\n".join(f'        "{i["sha256"]}", // {i["version"]} ({i["status"]} {i["reviewed"]})' for i in images)
    names = "\n".join(f'        "{i["version"]}",' for i in images)
    held = "\n".join(f'        "{i["sha256"]}|{feature}|{reason}",'
                     for i in images for feature, reason in sorted(i.get("withheld", {}).items()))
    return f"""// <auto-generated> by tools/sync_game_builds.py from data/dcm-images.json. Do not edit:
// add an image there and run the tool. </auto-generated>
using System;

namespace {namespace};

// The Dynamic Campaign Mod images the GCO features were reviewed against.
internal static class DcmImages
{{
    // SHA-256 of DynamicCampaignMod.dll as published, oldest first.
    internal static readonly string[] ReviewedHashes = {{
{rows}
    }};

    internal static readonly string[] ReviewedVersions = {{
{names}
    }};

    // "hash|feature|reason": features not carried over to an image that is
    // otherwise reviewed. Dynamic Campaign Mod keeps its own behaviour there.
    internal static readonly string[] Withheld = {{
{held}
    }};

    // The reason a feature is withheld on this image, or null.
    internal static string WithheldReason(string sha256, string feature)
    {{
        string start = (sha256 ?? "").Trim().ToLowerInvariant() + "|" + feature + "|";
        foreach (string row in Withheld)
            if (row.StartsWith(start, StringComparison.Ordinal)) return row.Substring(start.Length);
        return null;
    }}

    internal static bool IsReviewed(string sha256) =>
        Array.IndexOf(ReviewedHashes, (sha256 ?? "").Trim().ToLowerInvariant()) >= 0;

    // "1.0.5" for a reviewed image, else the hash's first 8 digits.
    internal static string Name(string sha256)
    {{
        int i = Array.IndexOf(ReviewedHashes, (sha256 ?? "").Trim().ToLowerInvariant());
        return i >= 0 ? ReviewedVersions[i] : (sha256 ?? "").Length >= 8 ? sha256.Substring(0, 8) : "(none)";
    }}

    // For log lines: "1.0.4 (b816459d), 1.0.5 (c6b7b7b1)".
    internal static string Listed() =>
        string.Join(", ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, ReviewedHashes.Length),
            i => ReviewedVersions[i] + " (" + ReviewedHashes[i].Substring(0, 8) + ")"));

    // Null when the image is reviewed, else the reason a feature stays off.
    internal static string Refusal(string sha256, string feature) => !IsReviewed(sha256)
        ? feature + " requires a reviewed Dynamic Campaign Mod image (" + Listed() + "); this one is " + Name(sha256)
          + ", so Dynamic Campaign Mod runs as its author ships it"
        : WithheldReason(sha256, feature) is string reason
            ? feature + " is not carried over to Dynamic Campaign Mod " + Name(sha256) + " (" + reason + ")"
            : null;
}}
"""


def load_contracts(images):
    data = json.loads(CONTRACT_SOURCE.read_text(encoding="utf-8"))
    if data.get("format") != 1:
        sys.exit(f"{CONTRACT_SOURCE}: format must be 1")
    features, prints = data.get("features") or {}, data.get("images") or {}
    for name, f in features.items():
        if '"' in name or "|" in name or not f.get("does"):
            sys.exit(f"{CONTRACT_SOURCE}: {name}: needs a plain name and what it does")
        for m in f.get("unchanged", []):
            if not re.match(r"^[\w.]+(/\w+)*::\.?\w+$", m) or m.startswith("DynamicCampaignMod."):
                sys.exit(f"{CONTRACT_SOURCE}: {name}: {m!r} is not Namespace.Type::Method without the leading DynamicCampaignMod.")
    listed = {i["version"] for i in images}
    if set(prints) != listed:
        sys.exit(f"{CONTRACT_SOURCE}: fingerprints for {sorted(set(prints) ^ listed)} are missing or not on the reviewed list "
                 "(run tools/dcm_contracts.py --write with that DLL)")
    named = {m for f in features.values() for m in f.get("unchanged", [])}
    for version, rows in prints.items():
        if set(rows) != named:
            sys.exit(f"{CONTRACT_SOURCE}: {version}: {sorted(set(rows) ^ named)[:3]} differ from the methods the features name "
                     "(run tools/dcm_contracts.py --write with every reviewed DLL)")
        if any(v is not None and not re.match(r"^[0-9a-f]{16}$", v) for v in rows.values()):
            sys.exit(f"{CONTRACT_SOURCE}: {version}: a fingerprint is 16 hex digits, or null when the image does not have the method")
    return features, prints


def render_contracts(namespace, images, features, prints):
    cases, methods = [], []
    for name, f in features.items():
        need = f.get("unchanged", [])
        methods.append(f'        ["{name}"] = new string[] {{' + "".join(f'\n            "DynamicCampaignMod.{m}",' for m in need) + ("\n        }," if need else " },"))
        rows = []
        for i in images:
            got = [prints[i["version"]][m] for m in need]
            if name in i.get("withheld", {}) or None in got:
                continue
            rows.append(f'\n            new Row("{i["version"]}"' + "".join(f', "{g}"' for g in got) + "),")
        cases.append(f'        ["{name}"] = new Row[] {{' + "".join(rows) + "\n        },")
    body, table = "\n".join(methods), "\n".join(cases)
    return f"""// <auto-generated> by tools/sync_game_builds.py from data/dcm-contracts.json and
// data/dcm-images.json. Do not edit: change those and run the tool. </auto-generated>
using System;
using System.Collections.Generic;

namespace {namespace};

// What each GCO feature needs from a Dynamic Campaign Mod image that is not on
// the reviewed list (DcmFit.cs reads it).
internal static class DcmContracts
{{
    internal sealed class Row
    {{
        internal readonly string Version;
        internal readonly string[] Prints;
        internal Row(string version, params string[] prints) {{ Version = version; Prints = prints; }}
    }}

    // Feature -> the methods whose code it depends on.
    private static readonly Dictionary<string, string[]> needs = new Dictionary<string, string[]>(StringComparer.Ordinal) {{
{body}
    }};

    // Feature -> those methods' fingerprints in each image the feature was
    // reviewed on and runs on, oldest first, in the order above.
    private static readonly Dictionary<string, Row[]> rows = new Dictionary<string, Row[]>(StringComparer.Ordinal) {{
{table}
    }};

    internal static IEnumerable<string> Features => needs.Keys;

    // Null for a feature the list does not know.
    internal static string[] Methods(string feature) => needs.TryGetValue(feature, out var found) ? found : null;

    internal static Row[] Rows(string feature) => rows.TryGetValue(feature, out var found) ? found : null;
}}
"""


def load_authors():
    data = json.loads(AUTHOR_SOURCE.read_text(encoding="utf-8"))
    if data.get("format") != 1:
        sys.exit(f"{AUTHOR_SOURCE}: format must be 1")
    mods = data.get("mods") or []
    names, seen = set(), set()
    for m in mods:
        name = m.get("assembly", "")
        if not IDENT.match(name) or name in names:
            sys.exit(f"{AUTHOR_SOURCE}: {name!r}: an assembly name must be a C# identifier, listed once")
        if not re.match(r"^\d+$", m.get("workshop", "")) or not m.get("name"):
            sys.exit(f"{AUTHOR_SOURCE}: {name}: needs its display name and Workshop id")
        names.add(name)
        if not m.get("images"):
            sys.exit(f"{AUTHOR_SOURCE}: {name}: no images")
        for i in m["images"]:
            sha = i.get("sha256", "")
            if not HEX64.match(sha):
                sys.exit(f"{AUTHOR_SOURCE}: {name} {i.get('version')}: not a full lowercase SHA-256")
            if (name, sha) in seen:
                sys.exit(f"{AUTHOR_SOURCE}: {name}: {sha} listed twice")
            if i.get("status") not in ("reviewed", "played") or not i.get("version") or not re.match(r"^\d{4}-\d{2}-\d{2}$", i.get("reviewed", "")):
                sys.exit(f"{AUTHOR_SOURCE}: {name} {i.get('version')}: needs a version, status reviewed or played, and a reviewed date")
            seen.add((name, sha))
    if not mods:
        sys.exit(f"{AUTHOR_SOURCE}: no mods")
    return mods


def load_author_contracts(mods):
    data = json.loads(AUTHOR_CONTRACT_SOURCE.read_text(encoding="utf-8"))
    if data.get("format") != 1:
        sys.exit(f"{AUTHOR_CONTRACT_SOURCE}: format must be 1")
    listed = {m["assembly"]: {i["sha256"] for i in m["images"]} for m in mods}
    found = data.get("mods") or {}
    if set(found) != set(listed):
        sys.exit(f"{AUTHOR_CONTRACT_SOURCE}: {sorted(set(found) ^ set(listed))} must be the assemblies of data/author-images.json")
    for assembly, mod in found.items():
        features = mod.get("features") or {}
        if not features:
            sys.exit(f"{AUTHOR_CONTRACT_SOURCE}: {assembly}: no features")
        for name, f in features.items():
            if '"' in name or "|" in name or not f.get("does"):
                sys.exit(f"{AUTHOR_CONTRACT_SOURCE}: {assembly}: {name}: needs a plain name and what it does")
            for m in f.get("unchanged", []):
                if not re.match(r"^[\w.]+(/\w+)*::\.?\w+$", m):
                    sys.exit(f"{AUTHOR_CONTRACT_SOURCE}: {assembly}: {name}: {m!r} is not Namespace.Type::Method")
        named = {m for f in features.values() for m in f.get("unchanged", [])}
        for sha, rows in (mod.get("images") or {}).items():
            if sha not in listed[assembly]:
                sys.exit(f"{AUTHOR_CONTRACT_SOURCE}: {assembly}: {sha[:8]} is not on data/author-images.json")
            if set(rows) != named:
                sys.exit(f"{AUTHOR_CONTRACT_SOURCE}: {assembly} {sha[:8]}: {sorted(set(rows) ^ named)[:3]} differ from the methods the features name "
                         "(run tools/author_contracts.py --write with every DLL at hand)")
            if any(v is not None and not re.match(r"^[0-9a-f]{16}$", v) for v in rows.values()):
                sys.exit(f"{AUTHOR_CONTRACT_SOURCE}: {assembly} {sha[:8]}: a fingerprint is 16 hex digits, or null when the image does not have the method")
    return found


def render_author_contracts(namespace, mods, contracts):
    names, needs, table = [], [], []
    recorded = "".join(f'\n        "{sha}",' for m in mods for sha in contracts[m["assembly"]].get("images", {}))
    for m in mods:
        assembly, mod = m["assembly"], contracts[m["assembly"]]
        names.append(f'        ["{assembly}"] = "{m["name"]}",')
        for name, f in mod["features"].items():
            need = f.get("unchanged", [])
            key = f"{assembly}|{name}"
            needs.append(f'        ["{key}"] = new string[] {{' + "".join(f'\n            "{x}",' for x in need) + ("\n        }," if need else " },"))
            rows = []
            for i in m["images"]:
                prints = mod.get("images", {}).get(i["sha256"])
                if prints is None:
                    continue
                got = [prints[x] for x in need]
                if None in got:
                    continue
                label = i["version"].split(",")[0]
                rows.append(f'\n            new Row("{label}"' + "".join(f', "{g}"' for g in got) + "),")
            table.append(f'        ["{key}"] = new Row[] {{' + "".join(rows) + ("\n        }," if rows else " },"))
    return f"""// <auto-generated> by tools/sync_game_builds.py from data/author-contracts.json and
// data/author-images.json. Do not edit: change those and run the tool. </auto-generated>
using System;
using System.Collections.Generic;

namespace {namespace};

// What each SEST feature needs from another author's mod whose image is not on
// the reviewed list (AuthorFit.cs reads it). Keys are "assembly|feature".
internal static class AuthorContracts
{{
    internal sealed class Row
    {{
        internal readonly string Version;
        internal readonly string[] Prints;
        internal Row(string version, params string[] prints) {{ Version = version; Prints = prints; }}
    }}

    private static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal) {{
{chr(10).join(names)}
    }};

    // Feature -> the author's methods it hooks, rewrites or calls.
    private static readonly Dictionary<string, string[]> needs = new Dictionary<string, string[]>(StringComparer.Ordinal) {{
{chr(10).join(needs)}
    }};

    // Feature -> those methods' fingerprints in each reviewed image whose DLL
    // was at hand, oldest first, in the order above.
    private static readonly Dictionary<string, Row[]> rows = new Dictionary<string, Row[]>(StringComparer.Ordinal) {{
{chr(10).join(table)}
    }};

    // The reviewed images whose fingerprints are in the rows above.
    internal static readonly HashSet<string> Recorded = new HashSet<string>(StringComparer.Ordinal) {{{recorded}
    }};

    internal static IEnumerable<string> Keys => needs.Keys;

    internal static string Name(string assembly) => names.TryGetValue(assembly, out var found) ? found : assembly;

    // Null for a feature the list does not know.
    internal static string[] Methods(string key) => needs.TryGetValue(key, out var found) ? found : null;

    internal static Row[] Rows(string key) => rows.TryGetValue(key, out var found) ? found : null;
}}
"""


def render_authors(namespace, mods):
    blocks = []
    for m in mods:
        rows = "\n".join(f'        "{i["sha256"]}", // {i["version"]} ({i["status"]} {i["reviewed"]})' for i in m["images"])
        blocks.append(f"""    // {m["name"]} (Workshop {m["workshop"]}): {m["used_by"]}
    internal static readonly string[] {m["assembly"]} = {{
{rows}
    }};
""")
    every = "\n".join(f'        Entry("{m["assembly"]}", {m["assembly"]}),' for m in mods)
    body = "\n".join(blocks)
    return f"""// <auto-generated> by tools/sync_game_builds.py from data/author-images.json. Do not edit:
// add an image there and run the tool. </auto-generated>
using System;

namespace {namespace};

// The images of other authors' mods whose internals SEST binds, by SHA-256 of
// each DLL as published, oldest first. An image that is not listed leaves the
// SEST feature that binds it off (one log line) and the author's mod as shipped.
internal static class AuthorImages
{{
{body}
    // Every list above as {{ assembly name, hash, hash, ... }}.
    internal static readonly string[][] Every = {{
{every}
    }};

    private static string[] Entry(string assembly, string[] hashes)
    {{
        var row = new string[hashes.Length + 1];
        row[0] = assembly;
        Array.Copy(hashes, 0, row, 1, hashes.Length);
        return row;
    }}
}}
"""


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--check", action="store_true")
    args = ap.parse_args()
    builds = load()
    stale = []
    for rel, namespace, declaration in TARGETS:
        path = ROOT / rel
        text = render(namespace, declaration, builds)
        if path.exists() and path.read_text(encoding="utf-8") == text:
            continue
        if args.check:
            stale.append(rel)
        else:
            path.write_text(text, encoding="utf-8", newline="\n")
            print(f"wrote {rel}")
    images = load_dcm()
    for rel, namespace in DCM_TARGETS:
        path = ROOT / rel
        text = render_dcm(namespace, images)
        if path.exists() and path.read_text(encoding="utf-8") == text:
            continue
        if args.check:
            stale.append(rel)
        else:
            path.write_text(text, encoding="utf-8", newline="\n")
            print(f"wrote {rel}")
    rel, namespace = CONTRACT_TARGET
    text = render_contracts(namespace, images, *load_contracts(images))
    path = ROOT / rel
    if not path.exists() or path.read_text(encoding="utf-8") != text:
        if args.check:
            stale.append(rel)
        else:
            path.write_text(text, encoding="utf-8", newline="\n")
            print(f"wrote {rel}")
    mods = load_authors()
    for rel, namespace in AUTHOR_TARGETS:
        path = ROOT / rel
        text = render_authors(namespace, mods)
        if path.exists() and path.read_text(encoding="utf-8") == text:
            continue
        if args.check:
            stale.append(rel)
        else:
            path.write_text(text, encoding="utf-8", newline="\n")
            print(f"wrote {rel}")
    rel, namespace = AUTHOR_CONTRACT_TARGET
    text = render_author_contracts(namespace, mods, load_author_contracts(mods))
    path = ROOT / rel
    if not path.exists() or path.read_text(encoding="utf-8") != text:
        if args.check:
            stale.append(rel)
        else:
            path.write_text(text, encoding="utf-8", newline="\n")
            print(f"wrote {rel}")
    if stale:
        sys.exit("out of date (run tools/sync_game_builds.py): " + ", ".join(stale))
    print(f"{len(builds)} reviewed build(s): " + ", ".join(b["version"] for b in builds))
    print(f"{len(images)} reviewed Dynamic Campaign Mod image(s): " + ", ".join(i["version"] for i in images))
    print(f"{sum(len(m['images']) for m in mods)} reviewed image(s) of {len(mods)} other authors' mods")


if __name__ == "__main__":
    main()
