"""Read and rewrite a unit ini's [SensorSystemN] list by structure.

Sea Power reads sensors with a plain loop: for i in 1..NumberOfSensorSystems
it opens [SensorSystem{i}] (or [SensorSystem{i}_{nation}]).  A block whose
number is above the count is never read, and a missing number inside the
count logs "Unknown sensor system type ''" (checked in Seapower-Scripts
0.9.3-261204b, ObjectBaseLoader.loadSensorSystems).

Builders that add or drop sensors used to patch fixed numbers
("[SensorSystem7] #GPS" -> 6), which broke whenever an author renumbered
their list.  This module instead:

  * reads every [SensorSystemN] block in the [---- Sensor Systems ----] area,
  * lets the builder keep, drop or insert blocks as whole units,
  * renumbers them 1..n with no gaps, sets NumberOfSensorSystems=n,
  * rewrites every reference by number (AssociatedSensorN=, AssociatedSensors=
    and <loadout>_SensorsToRemove=) through the old->new mapping, so weapons
    keep pointing at the same physical sensor.

Pure text in, text out; no game code involved.
"""

from __future__ import annotations

import re
import sys
from dataclasses import dataclass

_BLOCK = re.compile(
    r"(?ms)^\[SensorSystem(\d+)\]([^\n]*)\n(.*?)(?=^\[|^#{3,}|\Z)"
)
_COUNT = re.compile(r"(?m)^NumberOfSensorSystems=(\d+)[ \t]*$")


@dataclass
class Sensor:
    old: int | None      # number in the source file; None for a new block
    comment: str         # text after the header, e.g. " #Radar"
    body: str            # lines after the header, up to the next section

    def value(self, key: str) -> str | None:
        match = re.search(rf"(?m)^{re.escape(key)}=([^\r\n]*)$", self.body)
        return match.group(1).strip() if match else None

    def render(self, number: int) -> str:
        body = self.body if self.body.endswith("\n\n") else self.body.rstrip("\n") + "\n\n"
        return f"[SensorSystem{number}]{self.comment}\n{body}"


def read(text: str, source: str) -> tuple[list[Sensor], int]:
    """All sensor blocks in file order, plus the declared count."""
    count = _COUNT.findall(text)
    if len(count) != 1:
        sys.exit(f"{source}: expected one NumberOfSensorSystems, found {len(count)}")
    blocks = [Sensor(int(m.group(1)), m.group(2), m.group(3)) for m in _BLOCK.finditer(text)]
    numbers = [b.old for b in blocks]
    if len(set(numbers)) != len(numbers):
        sys.exit(f"{source}: duplicate [SensorSystemN] numbers {numbers}")
    return blocks, int(count[0])


def gaps(blocks: list[Sensor], declared: int) -> list[str]:
    """Human-readable problems the game would hit with this list as-is."""
    numbers = {b.old for b in blocks}
    problems = [f"[SensorSystem{n}] is missing but NumberOfSensorSystems={declared}"
                for n in range(1, declared + 1) if n not in numbers]
    problems += [f"[SensorSystem{n}] is above NumberOfSensorSystems={declared} and never loads"
                 for n in sorted(numbers) if n > declared]
    return problems


def write(text: str, blocks: list[Sensor], source: str,
          merge: dict[int, int] | None = None) -> str:
    """Replace the sensor list with ``blocks`` numbered 1..n.

    ``merge`` maps an old number that was dropped to the old number of the
    block that now does its job (two ALQ-99 pods -> one ALQ-249), so
    references to it follow; references to other dropped numbers are removed.
    """
    mapping = {b.old: i for i, b in enumerate(blocks, 1) if b.old is not None}
    for gone, into in (merge or {}).items():
        if into not in mapping:
            sys.exit(f"{source}: merge target SensorSystem{into} is not kept")
        mapping[gone] = mapping[into]

    if "AssociatedSensorsReplace=" in text:
        sys.exit(f"{source}: AssociatedSensorsReplace is not renumbered by this helper yet")
    spans = [m.span() for m in _BLOCK.finditer(text)]
    if not spans:
        sys.exit(f"{source}: no [SensorSystemN] blocks")
    start, end = spans[0][0], spans[-1][1]
    between = text[start:end]
    for m in reversed(list(_BLOCK.finditer(between))):
        between = between[:m.start()] + between[m.end():]
    if between.strip():
        sys.exit(f"{source}: unexpected text between sensor blocks: {between.strip()[:80]!r}")
    rendered = "".join(b.render(i) for i, b in enumerate(blocks, 1))
    text = text[:start] + rendered + text[end:]
    text = _COUNT.sub(f"NumberOfSensorSystems={len(blocks)}", text, count=1)
    return remap_references(text, mapping)


def remap_references(text: str, mapping: dict[int, int]) -> str:
    def one(number: str) -> str | None:
        new = mapping.get(int(number))
        return None if new is None else str(new)

    def sensors_list(match: re.Match) -> str:
        names = []
        for name in match.group(2).split(","):
            name = name.strip()
            num = re.fullmatch(r"SensorSystem(\d+)", name)
            mapped = one(num.group(1)) if num else None
            if num and mapped is None:
                continue
            item = f"SensorSystem{mapped}" if num else name
            if item not in names:
                names.append(item)
        return match.group(1) + ",".join(names)

    def single(match: re.Match) -> str:
        mapped = one(match.group(2))
        return f"{match.group(1)}{mapped}" if mapped else f"#{match.group(0)}"

    def remove_list(match: re.Match) -> str:
        kept = []
        for item in match.group(2).split(","):
            mapped = one(item.strip()) if item.strip().isdigit() else None
            if mapped and mapped not in kept:
                kept.append(mapped)
        return match.group(1) + ",".join(kept)

    text = re.sub(r"(?m)^(AssociatedSensors=)([^\r\n#/]*)", sensors_list, text)
    text = re.sub(r"(?m)^(AssociatedSensor\d+=SensorSystem)(\d+)", single, text)
    text = re.sub(r"(?m)^(\w+_SensorsToRemove=)([\d, ]+)", remove_list, text)
    return text
