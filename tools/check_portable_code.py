#!/usr/bin/env python3
"""Keep MNO's game-free code free of the game.

The owner, 25 Dec 2026: MNO's work should line up with future MicroProse
games. What can move to another game is code that knows nothing about this one:
the weather and sea-ice model, the rules, the parsers. MNO Runtime already
keeps much of that in files of its own, but nothing held the line, and one
convenient call into Sea Power or Unity ties a file down without anyone
noticing.

integration/beta-feature-parity/portable-files.txt lists the Runtime files
that must stay game-free. For those files this checks that

  * none names Sea Power, Unity, Harmony, BepInEx or another mod's code, and
    none reaches them by reflection;
  * together they compile as plain .NET Standard 2.0 with no game file present,
    so none leans on an unlisted MNO file that does use the game.

    python3 tools/check_portable_code.py                    # compiles if the .NET SDK is there
    python3 tools/check_portable_code.py --require-compile  # as the release gates run it
    python3 tools/check_portable_code.py --candidates       # also name unlisted files the scan finds clean

If a listed file fails: move the part that needs the game into a file that is
not listed and pass the result in. If the file really has to use the game, take
its line out of the list and say why in the commit. Unlisted files are never a
failure. Nothing here changes what players get: the list is not part of a build.

Exits non-zero on any problem. The compile fetches the reference package
NETStandard.Library from NuGet once and writes only to a temporary folder.
"""
import argparse
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from xml.sax.saxutils import quoteattr

ROOT = Path(__file__).resolve().parents[1]
RUNTIME = ROOT / "integration/beta-feature-parity/runtime"
LIST = ROOT / "integration/beta-feature-parity/portable-files.txt"

# Comments go, strings and character literals stay: a type name in a string is
# how reflection finds the game.
TOKEN = re.compile(r'''(?P<keep>\$?@\$?"(?:[^"]|"")*"|\$?"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])+')'''
                   r"""|(?P<comment>//[^\n]*|/\*.*?\*/)""", re.S)
TIES = [
    ("the game, its engine or a mod framework",
     re.compile(r"\b(?:SeaPower|Unity|UnityEngine|UnityEditor|HarmonyLib|Harmony|AccessTools|HarmonyPatch|BepInEx|"
                r"MonoBehaviour|TMPro|Noesis|AnchorChain|DynamicCampaign|Keel)\b(?=\s*[.;,(\]])")),
    ("reflection", re.compile(r"\bSystem\.Reflection\b|\bMethodInfo\b|\bFieldInfo\b|\bPropertyInfo\b|\bBindingFlags\b|"
                              r"\.Get(?:Method|Field|Property|Type)s?\(\s*[^)\s]|\bActivator\.CreateInstance\b")),
    ("MNO's own bridge to the game", re.compile(r"\bApi\.")),
]
PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <WarningLevel>0</WarningLevel>
  </PropertyGroup>
  <ItemGroup>
{items}
  </ItemGroup>
</Project>
"""
ERROR = re.compile(r"([^/\\\s]+\.cs)\((\d+),\d+\): error (\w+: [^\[\n]*)")


def without_comments(text):
    """The source with comments blanked out, line numbers unchanged."""
    return TOKEN.sub(lambda m: m["keep"] or "\n" * m["comment"].count("\n") or " ", text)


def ties(text):
    """[(line, what it reaches, the text that does)] for one source file."""
    code = without_comments(text)
    return sorted((code.count("\n", 0, m.start()) + 1, what, m.group(0).strip())
                  for what, pattern in TIES for m in pattern.finditer(code))


def listed(path=LIST):
    lines = [line.split("#", 1)[0].strip() for line in path.read_text(encoding="utf-8").splitlines()]
    return [line for line in lines if line]


def source(path):
    return path.read_text(encoding="utf-8-sig")


def scan(names, runtime=RUNTIME):
    problems = [f"{LIST.name}: {n} is listed twice" for n in sorted({n for n in names if names.count(n) > 1})]
    for name in names:
        path = runtime / name
        if not path.is_file():
            problems.append(f"{name}: listed but not there; if it was renamed or split, update {LIST.name}")
            continue
        problems += [f"{name}:{line}: uses {what} ({found})" for line, what, found in ties(source(path))]
    return problems


def compile_alone(names, runtime=RUNTIME):
    """Compile only the listed files, with no game assembly to refer to."""
    with tempfile.TemporaryDirectory(prefix="mno-portable-") as folder:
        items = "\n".join(f"    <Compile Include={quoteattr(str(runtime / n))} />" for n in names)
        project = Path(folder) / "portable.csproj"
        project.write_text(PROJECT.format(items=items), encoding="utf-8")
        run = subprocess.run(["dotnet", "build", str(project), "--nologo", "-v", "q", "-clp:NoSummary"],
                             cwd=folder, capture_output=True, text=True)
    if run.returncode == 0:
        return []
    found = sorted({f"{f}:{line}: {message.strip()}" for f, line, message in ERROR.findall(run.stdout)})
    return found or ["the compiler did not run through:\n" + (run.stdout + run.stderr).strip()[-2000:]]


def main():
    parser = argparse.ArgumentParser(description="Keep MNO's game-free code free of the game.")
    parser.add_argument("--require-compile", action="store_true", help="fail when the .NET SDK is missing")
    parser.add_argument("--candidates", action="store_true", help="name unlisted files the scan finds clean")
    args = parser.parse_args()

    names = listed()
    problems = scan(names)
    compiled = False
    if not problems:
        if shutil.which("dotnet"):
            problems, compiled = compile_alone(names), True
        elif args.require_compile:
            problems = ["the .NET SDK (dotnet) is not installed, so the compile could not run"]
    if args.candidates:
        for path in sorted(RUNTIME.glob("*.cs")):
            if path.name not in names and not ties(source(path)):
                print(f"not listed, and the scan finds no tie: {path.name} (it may still need a file that has one)")
    if problems:
        print("\n".join(problems))
        print(f"\n{len(problems)} problem(s) in code that must stay game-free. Move the part that needs the game into a "
              f"file that is not in {LIST.relative_to(ROOT)}, or take the file off that list and say why.")
        return 1
    how = "compiles without any game file" if compiled else "source scan only, compile skipped: no .NET SDK here"
    print(f"portable code: {len(names)} files are game-free ({how})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
