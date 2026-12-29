#!/usr/bin/env python3
"""MNO's own price for every reference that only Combat Cost Tracker prices.

own-prices.txt is the table; build_pack.py writes the lists. They are files of
their own (no #!extend), so the tracker's catalogs never see them, and the
Runtime plugin reads them last.
"""
from decimal import Decimal
from pathlib import Path
import re
import urllib.parse

from common import costs
from common.cost_completion import CATEGORY_RE, Definitions, cpi, info, select_model

TABLE = Path(__file__).resolve().parent / "own-prices.txt"
SCALE = {"k": 10**3, "M": 10**6, "B": 10**9}
KINDS = ("weapon", "vessel", "aircraft")


def usd(text):
    return Decimal(text[:-1]) * SCALE[text[-1]] if text[-1] in SCALE else Decimal(text)


def three_digits(amount):
    return str(int(Decimal(f"{amount:.3g}")))


def rules(path=TABLE):
    out = []
    for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if not line or line.startswith("#"):
            continue
        parts = line.split("|", 7)
        if len(parts) != 8:
            raise ValueError(f"own-prices.txt:{number}: 8 fields expected")
        kind, amount, year, basis, category, label, article, pattern = parts
        if kind not in KINDS or basis not in ("S", "E") or (basis == "S") != bool(article):
            raise ValueError(f"own-prices.txt:{number}: kind, basis or article")
        if (kind == "weapon") != bool(category) or category and not CATEGORY_RE.fullmatch(category):
            raise ValueError(f"own-prices.txt:{number}: category")
        out.append({"line": number, "kind": kind, "usd": usd(amount), "year": int(year), "sourced": basis == "S",
                    "category": category, "label": label, "article": article, "pattern": re.compile(pattern)})
    return out


def build(root, result, policy):
    """{kind: [(rule, [(id, fields), ...]), ...]} for what MNO's lists leave open without the tracker."""
    table, defs, out = rules(), Definitions(root), {}
    now = Decimal(str(policy["cpi_current_estimate"]))
    for kind in KINDS:
        historical, category_key = info(kind)[2:]
        listed = {uid: {k.casefold(): v for k, v in fields.items()} for uid, fields in result["extensions"][kind].items()}
        groups = {}
        for row in result["completion"]["rows"]:
            uid = row["id"].casefold()
            if row["kind"] != kind:
                continue
            sections = defs.sections(kind, uid)
            own = sections.get("general", {})
            missing = [f for f in (historical, "CurrentYearCost") if costs.price(costs.resolve_field(own, listed, uid, f)) is None]
            if not missing:
                continue
            rule = next((r for r in table if r["kind"] == kind and r["pattern"].search(uid)), None)
            if rule is None:
                # A unit newer than the table: MNO's rough model for its role.
                name = select_model(kind, uid, sections)[0]
                model = policy["models"][name]
                rule = {"line": 10**6, "usd": Decimal(str(model["usd"])), "year": policy["price_year"], "sourced": False,
                        "category": model["category"], "label": "MNO's rough model for its role: " + name, "article": ""}
            year = min(rule["year"], policy["price_year"])
            price = {historical: str(int(rule["usd"])), "CurrentYearCost": three_digits(rule["usd"] * now / cpi(year, policy))}
            fields = {}
            for field in missing:
                fields[field] = price[field]
                if field.casefold() in own:
                    fields["Override" + field] = "True"
            if kind == "weapon":
                category = costs.resolve_field(own, listed, uid, "Category", category_key)
                if not category or not CATEGORY_RE.fullmatch(category) or category.casefold() == "ignore":
                    fields["Category"] = rule["category"]
                    if category_key.casefold() in own:
                        fields["OverrideCategory"] = "True"
            groups.setdefault((rule["line"], rule["label"]), (rule, []))[1].append((row["id"], fields))
        out[kind] = [groups[key] for key in sorted(groups)]
    return out


def render(kind, groups):
    lines = ["; MNO's own prices, used only where Combat Cost Tracker's lists give none.",
             "; Prices are USD: " + info(kind)[2] + " in the year named, CurrentYearCost in 2026 dollars.",
             "; MNO's rough estimates and public figures, not taken from the tracker's lists.",
             "; Table and rules: integration/combat-costs/own-prices.txt", ""]
    for rule, items in groups:
        lines.append(f"; {rule['label']} ({rule['year']})")
        if rule["sourced"]:
            lines.append("; Public figure: https://en.wikipedia.org/wiki/" + urllib.parse.quote(rule["article"].replace(" ", "_")))
        else:
            lines.append("; MNO estimate")
        for uid, fields in items:
            lines += [f"[{uid}]", *(f"{k}={v}" for k, v in fields.items()), ""]
    return "\n".join(lines).rstrip() + "\n"


def filename(kind):
    return f"sest_{kind}_own_costs.ini"
