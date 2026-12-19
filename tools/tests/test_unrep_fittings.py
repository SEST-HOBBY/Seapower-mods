"""MNO's own [CT] UNREP fittings for its eight modern supply ships.

common/unrep_fittings.py writes them in [CT] UNREP's format from public
figures and MNO's own allowances; UnrepHandoffTests checks the built files
against the handoff. These pin the generator: one fitting per clone, the
file name the runtime looks for, the published figures, and pools that stay
inside MNO's own allowance.
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration"))

from common import unrep_fittings as uf  # noqa: E402
from common.ras import CLONES  # noqa: E402

PACK = ROOT / "integration" / "replenishment" / "SEST_Replenishment"
DIST = ROOT / "integration" / "dist" / "SEST_Integration"
RULES = ROOT / "integration" / "beta-feature-parity" / "runtime" / "UnrepHandoffRules.cs"


def sections(text):
    out, current = {}, None
    for line in text.splitlines():
        s = line.strip()
        if not s or s.startswith("#"):
            continue
        if s.startswith("["):
            current = out.setdefault(s[1:s.index("]")], {})
            continue
        key, _, value = s.partition("=")
        assert current is not None, f"key outside a section: {s}"
        current[key.strip()] = value.strip()
    return out


def test_one_fitting_per_clone():
    assert set(uf.FITTINGS) == set(CLONES)


def test_file_name_matches_the_runtime():
    suffix = re.search(r'MnoFittingSuffix = "([^"]+)"', RULES.read_text()).group(1)
    assert suffix == uf.SUFFIX
    assert all(uf.path(u) == f"vessels_overwrite/{u}{suffix}" for u in CLONES)


def test_rendered_files_use_only_unreps_format():
    for unit, clone in CLONES.items():
        text = uf.render(unit, clone)
        assert text.startswith(f"#!extend vessels/{unit}.ini\n")
        assert not any(l.lstrip().startswith(";") for l in text.splitlines()), unit
        got = sections(text)
        assert set(got) == {"UNREP", "UNREPAmmoPools"}, unit
        stores = got["UNREP"]
        assert "CargoFuelCapacityKg" in stores, unit
        for key, value in stores.items():
            kind = key[:-len("CapacityKg")] if key.endswith("CapacityKg") else key[:-len("Kg")]
            assert kind in ("CargoFuel", "AviationFuel", "Water", "Food", "SpareParts"), key
            assert int(value) > 0
            assert stores[kind + "Kg"] == stores[kind + "CapacityKg"], f"{unit}: {kind} starts full"
        assert set(got["UNREPAmmoPools"]) <= set(uf.POOLS), unit
        assert any(line.startswith("# Sources: ") for line in text.splitlines()), unit


def test_pools_stay_inside_mnos_allowance():
    for unit, clone in CLONES.items():
        spec = clone["supply"]
        pools = uf.pools(spec["AmmoCapacity"], spec["MaxAmmoPoints"])
        ammo = sum(v for k, v in pools.items() if k != "Countermeasures")
        assert 0 < ammo <= spec["AmmoCapacity"], unit
        if spec["MaxAmmoPoints"] is not None and spec["MaxAmmoPoints"] < 5000:
            # An oiler gated below Tomahawk size carries no heavy rounds.
            assert not {"Heavy anti-ship missiles", "Land-attack missiles", "Heavyweight torpedoes"} & set(pools), unit


def test_published_figures():
    gal, bbl = uf.US_GAL_L, uf.BBL_L
    supply = uf.FITTINGS["usn_taoe_supply"]["stores"]
    assert supply["CargoFuel"] == round(1965600 * gal * 0.85, -4)    # DFM
    assert supply["AviationFuel"] == round(2620800 * gal * 0.81, -4)  # JP-5
    assert uf.FITTINGS["usn_take_lewis_clark"]["stores"]["CargoFuel"] == round(23450 * bbl * 0.85, -4)
    kaiser = uf.FITTINGS["usn_tao_kaiser"]["stores"]
    assert abs(kaiser["CargoFuel"] / 0.85 + kaiser["AviationFuel"] / 0.81 - 180000 * bbl) < 30000
    tide = uf.FITTINGS["rn_aor_tide"]["stores"]
    assert abs(tide["CargoFuel"] / 0.85 + tide["AviationFuel"] / 0.81 - 19000 * 1000) < 30000
    assert tide["Water"] == 1400 * 1000
    t903 = uf.FITTINGS["plan_aor_type903a"]["stores"]
    assert t903["CargoFuel"] == 10500 * 1000 and t903["Water"] == 250 * 1000
    pashin = uf.FITTINGS["rfn_aor_pashin"]["stores"]
    assert pashin["CargoFuel"] == 5500 * 1000 and pashin["AviationFuel"] == 500 * 1000


def test_built_pack_and_dist_carry_the_rendered_files():
    for unit, clone in CLONES.items():
        want = uf.render(unit, clone).encode("utf-8")
        for root in (PACK, DIST):
            assert (root / uf.path(unit)).read_bytes() == want, f"{root.name}: {unit}"
