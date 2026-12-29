#!/usr/bin/env python3
"""Build data-only Combat Cost Tracker compatibility; never patch its DLL.

    python3 integration/combat-costs/build_pack.py          # the pack, coverage.json and,
                                                            # when SEST_Campaign is built,
                                                            # the cost list
    python3 integration/combat-costs/build_pack.py --list   # the cost list only

The cost list (docs/combat-costs/cost-list.md and .csv) reads SEST_Campaign's
built missions, and SEST_Campaign builds after this pack, so tools/build_all.py
runs --list once every pack is built.
"""
import argparse
import json
import re
from pathlib import Path
import shutil
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration"))
from common.costs import (_build, cost_list, render_catalog, CAMPAIGN, KINDS)  # noqa: E402
from common.cost_completion import build_complete, render_complete, render_config, reports  # noqa: E402

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import own_prices  # noqa: E402
OUT = HERE / "SEST_Combat_Costs"
REPORT = ROOT / "docs/combat-costs"


def write(path, text):
    """UTF-8 with LF on every platform: source titles are not all ASCII."""
    path.write_bytes(text.encode("utf-8"))


def inputs():
    return (json.loads((HERE / "mappings.json").read_text(encoding="utf-8")),
            json.loads((HERE / "research.json").read_text(encoding="utf-8")))


def write_list(mappings, research, built=None):
    built = built or build_complete(ROOT, mappings)
    md, table = reports(built[0])
    REPORT.mkdir(parents=True, exist_ok=True)
    write(REPORT / "cost-list.md", md)
    write(REPORT / "cost-list.csv", table)
    backlog=REPORT / "not-yet-confirmed.md"
    if backlog.exists():
        ids=re.findall(r'^\| `([^`]+)`',backlog.read_text(encoding="utf-8"),re.M)
        rows={r["id"].casefold():r for r in built[0]["completion"]["rows"]}
        lines=["# Original research backlog: installed price crosswalk","",
               f"{len(ids)} original rows; {len(set(ids))} unique references. Original research decisions are retained in not-yet-confirmed.md and research.json. Coverage does not confirm a candidate price: preserved checked values and model estimates are distinguished below.","",
               "| Reference | Kind | Historical USD | Current USD | Historical method | Current method |","|---|---|---:|---:|---|---|"]
        # A reference whose mod left the collection (AVIC HARBIN Z-21, removed
        # from the Workshop on 17 Dec 2026) has no installed row any more; it
        # is listed as retired instead of stopping the build.
        retired=[]
        for uid in sorted(set(ids)):
            row=rows.get(uid.casefold())
            if row is None:
                retired.append(uid)
                continue
            lines.append(f"| `{uid}` | {row['kind']} | {row['historical']} | {row['current']} | {row['field_methods']['historical']} | {row['field_methods']['current']} |")
        if retired:
            lines += ["", "Retired references (no installed mod defines them any more): "
                      + ", ".join(f"`{u}`" for u in retired) + "."]
        write(REPORT / "backlog-resolution.md","\n".join(lines)+"\n")
    print("cost list:", md.count("\n"), "lines,", table.count("\n") - 1, "CSV rows")


def compatibility_text(result):
    if "completion" in result:
        lines = ["SEST COMPLETE COMBAT COST COVERAGE", "",
                 "All resolved collection/vanilla weapons, ships, aircraft and land references have explicit prices.",
                 "Existing usable prices are preserved. Missing values, including author blanks, receive labelled SEST estimates.",
                 "These are gameplay replacement-cost estimates, not independently confirmed contract quotations.",
                 "No Task Force acquisition points or ammo_prices.csv score is treated as USD.",
                 "Historical model values use a configured service-year CPI backcast when a year exists; otherwise",
                 "the catalog explicitly uses a 2026 replacement proxy. The 2026 CPI is a Q2-based estimate.",
                 "Ranges are sensitivity bands, not statistical confidence intervals.",
                 "Pods/tanks price hardware; their rounds, fuel and host platform are separate.",
                 "Personnel, visual helpers, transfers and simulated processes have explicit included/non-procured dispositions.",
                 "Without Combat Cost Tracker, sest_*_own_costs.ini give MNO's own prices, marked public figure or estimate.",
                 "Land prices are for SEST's own debrief accounting; Combat Cost Tracker itself does not capture land losses.",
                 "Ammunition, aircraft, ground losses and remaining inventories have separate accounting boundaries.",
                 "See docs/combat-costs/README.md for runtime support and PC acceptance; a data audit is not a gameplay test.", ""]
        for kind,data in result["coverage"].items():
            lines.append(f"{kind}: {data['eligible']} references, {data['historical_known']} historical and {data['current_known']} current prices")
        lines += ["", "The generated cost-list.md, cost-list.csv and coverage.json give every reference, price and provenance.",
                  "Source policy: integration/combat-costs/coverage-policy.json. Rebuild after new Workshop/vanilla exports."]
        return "\n".join(lines)+"\n"
    lines = ["SEST COMBAT COST COMPATIBILITY", "", "Requires enabled Combat Cost Tracker and Anchor Chain, then a full game restart.",
             "Only cost catalogs are extended; no weapon, aircraft or ship performance changes.",
             "Mapped values copy the tracker's existing USD estimates exactly; they are not new procurement quotes.",
             "SEST researched estimates are SEST's own figures, not the author's: each names its method,",
             "reference/source year and sources below and in the catalog comment above its section.",
             "Source reference years remain the source's years; CurrentYearCost is independent.",
             "Task Force purchase points and ammo_prices.csv scores are never treated as USD.",
             "No global price preference, category visibility, overlay scale or currency is changed.",
             "Native tracking covers expended ammunition, vessels and aircraft; land-platform loss pricing is unsupported.",
             "The full list of SEST's units and their prices is docs/combat-costs/cost-list.md in the SEST repository.", ""]
    for kind, data in result["coverage"].items():
        estimates = sum(1 for e in result["entries"] if e["kind"] == kind and e.get("estimate"))
        lines.append(f"{kind}: {len(result['extensions'][kind])} compatibility entries "
                     f"({estimates} SEST researched estimates); "
                     f"SEST-priced historical/current {data['sest_historical_known']}/{data['sest_current_known']} "
                     f"of {data['sest_eligible']} eligible references.")
    lines += ["", "REVIEWED / NORMALIZED MAPPINGS"]
    for e in result["entries"]:
        if e.get("estimate"):
            continue
        values = ", ".join(k + "=" + (v or "unknown") for k, v in e["fields"].items())
        lines += [f"{e['kind']} {e['target']} <- {e['source'] or 'unknown'}: {values}", "  " + e["basis"]]
    lines += ["", "SEST RESEARCHED ESTIMATES"]
    for e in result["entries"]:
        if not e.get("estimate"):
            continue
        est = e["estimate"]
        values = ", ".join(k + "=" + (v or "unknown") for k, v in e["fields"].items())
        how = []
        for label, year in (("historical", "reference year"), ("current", "source year")):
            how.append(f"{label}: {est[label + '_method']}, {year} {est[label + '_year']}"
                       if est.get(label) else f"{label}: unknown")
        lines += [f"{e['kind']} {e['target']}: {values}", "  " + e["basis"], "  " + "; ".join(how)]
        lines += ["  Source: " + s["title"] + " - " + s["url"] for s in e["sources"]]
    lines += ["", "SEST REFERENCES STILL INCOMPLETE"]
    for kind, data in result["coverage"].items():
        for e in data["unknown"]:
            if e["owner"].startswith("SEST_"):
                modes = "/".join(k for k in ("historical", "current") if e[k + "_unknown"])
                lines.append(f"{kind} {e['id']}: {modes}")
    return "\n".join(lines) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--list", action="store_true",
                        help="write only docs/combat-costs/cost-list.md and .csv")
    args = parser.parse_args()
    mappings, research = inputs()
    if args.list:
        write_list(mappings, research)
        return
    built = build_complete(ROOT, mappings)
    result = built[0]
    if OUT.exists():
        shutil.rmtree(OUT)
    (OUT / "systems").mkdir(parents=True)
    for kind in result["extensions"]:
        write(OUT / "systems" / f"sest_{kind}_costs.ini", render_complete(kind, result))
    policy = json.loads((HERE / "coverage-policy.json").read_text(encoding="utf-8"))
    for kind, groups in own_prices.build(ROOT, result, policy).items():
        write(OUT / "systems" / own_prices.filename(kind), own_prices.render(kind, groups))
        print(kind, sum(len(items) for _, items in groups), "own prices for a game without the tracker")
    write(OUT / "systems" / "sest_cost_visibility.ini", render_config(ROOT, result))
    write(OUT / "_info.ini",
          "[Language_en]\nName=SEST Combat Cost Compatibility\n"
          "Description=Complete cost coverage for resolved collection weapons, expendables, pods, tanks, "
          "ships, aircraft and land platforms. Existing prices are preserved; missing prices use labelled "
          "SEST family comparisons and rough replacement estimates.\n\n"
          "[Compatibility]\nApproximateVersion=0.9.3\n")
    REPORT.mkdir(parents=True, exist_ok=True)
    write(REPORT / "coverage.json", json.dumps(result, indent=2) + "\n")
    write(OUT / "COST-COMPATIBILITY.txt", compatibility_text(result))
    for kind, data in result["coverage"].items():
        print(kind, len(result["extensions"][kind]), "new entries;", data["historical_known"], "/", data["eligible"], "historical known")
    if (ROOT / CAMPAIGN / "missions").is_dir() and (ROOT / CAMPAIGN / "campaigns").is_dir():
        write_list(mappings, research, built)
    else:
        print("cost list skipped: SEST_Campaign is not built yet; tools/build_all.py writes it after the campaign")


if __name__ == "__main__":
    main()
