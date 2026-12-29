#!/usr/bin/env python3
"""Build the SEST Replenishment At Sea pack: turn on the game's dormant
ship-to-ship supply system and make it reach the modern fleet.

Sea Power ships the whole mechanic and leaves it switched off. Outside
RE-power, the only `[SupplySystem1]` block on any hull in vanilla or in the
exported Workshop mods is the commented one on the Sacramento
(mods-source/_vanilla/original/vessels/usn_aoe_sacramento.ini:298-316); the
three suppliers that actually work are land units running TruckSupplySystem.
Workshop item 3605013271, "RE-power: naval resupply in the missile age",
uncomments that block on the stock auxiliaries, and its own description
records where that stops: "Most guns and AA missiles can be replenished
without any issue, but most Anti-ship missiles and torpedoes cannot."

That sentence is the whole design brief for this pack, because there are two
separate reasons for it and neither is fixed by enabling the block:

  1. THE CATEGORY GATE. Ammunition carrying `SupplyCategory=X` can only be
     transferred by a supplier that lists `AccountableAmmunitionCategory_N=X`.
     Guns and point-defence SAMs carry no category, so they flow freely; every
     Harpoon, every ship torpedo and every SS-N-12/19/22 carries one. Vanilla
     stocks those categories on flight decks only, so `SovietAdvancedASM` is
     an outright orphan - stocked by zero suppliers anywhere - which makes the
     Soviet heavy anti-ship missiles unreplenishable by construction.

  2. THE LAUNCHER GATE. A launcher fed by an `AssociatedMagazine=` refills
     when its magazine does. A launcher holding a bare `Ammunition=` - a
     sealed canister, a deck rail, a fixed tube - is one-shot forever unless
     it carries `ReloadableWithoutMagazine=True`. Vanilla states the rule on
     the Long Beach's Mk141 Harpoon canisters, which set it False. Across
     vanilla and every exported mod the flag is set True only on land SAM
     TELs. No vessel anywhere sets it.

Gate 2 is far more expensive than it looks. Red Storm Arsenal - the largest
mod in the collection - models every Mk41 cell as its own launcher with a bare
`Ammunition=` line, so without this pack not one VLS round on any of its
hulls could ever be replenished, however many oilers were alongside.

And there is a third problem the mod cannot solve either: the collection has
twelve replenishment-capable hulls and all but two are Cold War. A 2025 task
force had nothing to replenish FROM, so this pack adds eight modern auxiliaries
as new unit ids cloned from vanilla donors, the way integration/ran-fleet
clones its European donors. The donors are untouched and both ships coexist.

What this builder emits, in four stages:

  1. Suppliers   - fifteen upstream hulls get a tuned [SupplySystem1]: ten
                   auxiliaries and five merchant ships.
  2. Clones      - eight new modern auxiliaries, five BLUE and three RED, with variants and names.
  3. Ammunition  - every heavy ship/sub-launched missile gets one of two new
                   SEST_ categories so it is counted rather than free. Which
                   rounds those are is DERIVED from mods-source on each build,
                   not listed: a hand-written list caught the dash-named
                   vanilla and Euromod ids and missed Red Storm Arsenal's whole
                   underscore-named parallel family. Plus 4 rounds whose
                   vanilla AmmoPoints/SupplyCategory a stats stub strips.
  4. Launchers   - `ReloadableWithoutMagazine=True` on every bare launcher of
                   every modern hull, which is what makes stages 1-3 matter.

The tuning table lives in integration/common/ras.py, shared with
integration/ran-fleet/build_fleet.py, integration/jmsdf-mogami/build_patch.py
and integration/allied-fixes/build_patch.py so the hulls those packs own get
identical treatment without two packs ever shipping the same path. The same
goes for the metered rounds SEST Collection Fixes and SEST Intercept Model
ship: their builders tag them with ras.tag_ammunition, and stage_ammunition
here checks the tags against the rule.

Usage (repo root):  python3 integration/replenishment/build_patch.py
"""
import collections
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODS = ROOT / "mods-source"
VANILLA = MODS / "_vanilla" / "original"
OUT = Path(__file__).resolve().parent / "SEST_Replenishment"

sys.path.insert(0, str(ROOT / "integration"))
sys.path.insert(0, str(ROOT / "integration" / "mission-seeds"))
from common.ras import (                                          # noqa: E402
    CLONES, METER_CATEGORIES, METER_EXEMPT,
    METER_LAND_IGNORED, METER_THRESHOLD,
    FREE_ROUND_ACCEPTED, RELOAD_LINE, RESTORE_ROUNDS, STORE_FIXES, SUPPLIERS,
    _WEAPON_BLOCK, apply_airgroup_fix, apply_hull_repair, apply_refit, apply_store_fix, insert_supply_block,
    make_reloadable, tag_ammunition)
from common import unrep_fittings                                 # noqa: E402
from common import unrep_rounds                                   # noqa: E402
from refine_civ_traffic import winning_file                       # noqa: E402

# Stage 4's rule (integration/unit-rules): the launcher fix as a rule about
# what a unit is, written as key-level #!extend patches instead of whole-file
# copies. The folder has a dash, so it is loaded by path.
import importlib.util                                             # noqa: E402
_spec = importlib.util.spec_from_file_location(
    "mno_unit_rules", ROOT / "integration" / "unit-rules" / "unit_rules.py")
unit_rules = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(unit_rules)
RELOAD_RULE = "reload-at-sea"
# vessels_overwrite/<hull>_Reload_SEST.ini, beside this pack's <hull>_UNREP_SEST.ini.
RELOAD_PATCH_SUFFIX = "Reload_SEST"
# The hull sizes the game measured for the hulls MNO 1.2.2 shipped as whole
# copies (measured-sizes.json), written as fill-in files
# vessels_overwrite/<hull>_Sizes_SEST.ini for the hulls whose author gives none.
SIZES_FILE = Path(__file__).resolve().parent / "measured-sizes.json"
SIZES_FORMAT = "mno-measured-sizes/1"
SIZES_PATCH_SUFFIX = "Sizes_SEST"
# rel -> [[round id, ...] per launcher] for the launchers the rule's patches
# flag, so the reports that used to read the flag out of this pack's whole
# copies still count them (free_to_replenish, the headline).
RULE_FLAGGED = {}

# Hulls whose supply block is emitted by ANOTHER pack's builder, from the same
# shared table. Listed here so this builder can prove it is not about to ship a
# colliding path: two packs shipping different bytes at one unit path is an
# unconditional consolidation failure.
FOREIGN_SUPPLIERS = {"ran_aor_supply"}

# Stage 4's REPAIR scope. Until December 2026 this list was the whole
# of stage 4: every hull of these mods with a bare launcher was shipped as a
# tier-0 whole-file copy with the reload flag added, about 350 files, each
# frozen at the day it was copied (an author's later update never reached the
# player). The flag now comes from the unit rule "reload-at-sea"
# (integration/unit-rules/rules.json: hulls of any mod and any era, listed
# or not) as key-level #!extend patches, and MNO Runtime applies the
# same rule at load time to hulls no patch names. What this list still decides
# is where the hand-written REPAIRS are looked for (a mistyped store, a
# dropped air group unit, the HULL_REPAIRS lines): a hull that needs one is
# still shipped whole, flag included, because a repair replaces lines.
MODERN_SOURCES = {
    "3390330875": "Modern US Navy",
    "3606774881": "U.S. Navy 2027 Capabilities",
    "3413868677": "Red Storm Arsenal",
    # Euromod Main (3629144864) is not here: it is a weapons and sensors
    # framework and ships no vessels/ directory at all.
    "3599752717": "Euromod - Modern British Navy",
    "3444379330": "Euromod - Modern Dutch Navy",
    "3575847216": "Euromod - Modern German Navy",
    "3642656500": "Euromod - Modern Nordic Navy",
    "3488139470": "Euromod - Modern Italian Navy",
    "3695809489": "Euromod - Modern JMSDF",
    "3731208477": "Euromod - Modern Spanish Navy",
    "3630495619": "Euromod - Cold War Spanish Navy",
    "3789208859": "Euromod - South Korea Navy",
    "3456859157": "Mogami-class Frigate",
    "3417801942": "Chinese Navy (PLAN)",
    "3775128499": "PLAN Pack",
    "3597650470": "Russian Navy 21",
    "3406985435": "Kirov-class (Pyotr Velikiy Upgrade)",
    "3468260539": "Russian Submarines",
    "3594891803": "PLAN Submarines",
    "3433957933": "Virginia-, Seawolf-, and Ohio-class Submarines",
    "3461044389": "Gerald R. Ford-class CVN",
    # Ships three files and no hull: _info, a language file and
    # usn_cvn_nimitz_variants.ini. It adds named ships to the base Nimitz,
    # which comes from Flight Deck Ops. Kept listed so it is covered the day
    # it does ship a hull; contributes nothing until then.
    "3432592449": "Nimitz Expanded",
    "3486502935": "Type 003 Fujian / Type 004 CVN",
    "3774572038": "PLAN Type 071 LPD",
    "3774859959": "PLAN Type 001 Liaoning",
    "3438479626": "1143.5 Kuznetsov",
    # The Philippine and Thai navies (October 2026, for SEST Sulu Line):
    # without these their canister launchers never reload, and that
    # campaign's resupply is its whole point.
    "3812454152": "Euromod - Philippine Navy",
    "3752415457": "Philippines: The Luzon Line",
    "3711297532": "Thailand: The Siam Shield",
    # Not here, each deliberately: the Charles de Gaulle & Modern French Navy
    # pack (3567256221) is catalogued "wip", and forking a work-in-progress
    # mod's hulls at tier 0 would freeze whatever state its author left them
    # in; the Italian Navy Mod (3505420313) is Cold War only.
}

INFO_INI = """[Language_en]
Name=SEST Replenishment At Sea
Description=Working Replenishment At Sea for the modern fleet, alongside RE-power (3605013271). Ten upstream auxiliaries (Sacramento, Kilauea, T2, Boris Chilikin, Kazbek, Don tender, Delvar, Sealift Pacific, Algol, Teide) five merchant ships (the C8 and Seabee barge carriers, two Ro-Ros and the Soviet Mercur container ship) and two Philippine and Thai hulls (the LPD BRP Tarlac and the oiler HTMS Chula) get a tuned supply system using RE-power's field-proven SystemName=TruckSupplySystem. Each is forked from VANILLA (the Teide, which vanilla does not ship, from the Cold War Spanish pack) and given nothing but that block (and, on the Don, the reload flag for its two chaff launchers), so none of RE-power's other edits to those hulls - deleted optics, altered armour and acceleration - ride along under this pack's name. Eight modern replenishment ships arrive as new unit ids cloned from vanilla donors, five BLUE and three RED: Supply-class T-AOE, Lewis and Clark T-AKE, Henry J. Kaiser T-AO, JMSDF Mashuu, RFA Tide, PLAN Type 901 Fuyu, PLAN Type 903A Fuchi and Project 23130 Akademik Pashin. Each clone is refitted to its own navy and decade rather than wearing its 1960s donor's fit - Artisan and Sea Ceptor on the Tide, OPS-48 and NOLQ-2 on the Mashuu, Type 382/364 radar and twin Type 730 on the Fuyu - and they group in the editor under Replenishment (BLUE) and Replenishment (RED). Every supplier targets Vessel,Submarine so a boat can rearm; heavy strike and area-SAM rounds are metered by two counted SEST_ categories, derived from the data on each build rather than hand-listed, with per-hull MaxAmmoPoints ceilings deciding what each class of auxiliary can pass. Four rounds whose vanilla AmmoPoints and SupplyCategory a stats stub strips get exactly those two keys back, and six ammunition references upstream mistyped are repaired in place - launchers that had no round at all. Most importantly, ReloadableWithoutMagazine=True lands on every bare launcher of every modern hull, the Philippine and Thai navies' included - deck canisters, fixed tubes and Red Storm Arsenal's per-cell Mk41 VLS - because a launcher with no magazine and no such flag can never be reloaded, which is why anti-ship missiles and torpedoes do not replenish today. Must sit ABOVE every ship mod, RE-power included; this pack wins the hulls both touch and leaves RE-power's merchant suppliers to work below it.

[Compatibility]
ApproximateVersion=0.9.3
"""


# ---------------------------------------------------------------------------
# Load-order resolution.

def load_order_rank():
    tokens = [l.strip() for l in (ROOT / "data" / "load-order.tokens.txt")
              .read_text(encoding="utf-8").splitlines()
              if l.strip() and not l.startswith("#")]
    return {t: i for i, t in enumerate(tokens)}


RANK = load_order_rank()


def supplier_source(unit, source):
    """The copy of a supplier hull this pack forks: VANILLA, deliberately.

    This is the one place the pack does NOT fork the load-order winner, and it
    is a reversal. RE-power wins nine of the ten supplier hulls, and the first
    version of this function forked its copy on the same principle
    winning_ammo() follows - fork what the player actually sees. That rested on
    a claim written into the old docstring, that RE-power's "only change is the
    supply block this pack replaces anyway".

    Measured, that claim is false. Diffing RE-power against vanilla, outside the
    supply block: 26 changed lines on the Sacramento, 21 on the Kilauea, 16 on
    the Boris Chilikin. It DELETES the whole [OpticalView] section (no
    binoculars), drops ArmorType from Minor to None, raises
    MaxAccelerationFactor from 0.21 to 2.4, retunes LinearDrag and the noise
    figures, and removes CavitationSpeed and Prairie.

    Forking that copy meant re-publishing every one of those edits at tier 0,
    under this pack's name, on hulls whose only reason to be here is a supply
    block. So: fork vanilla (or, for the Teide, the mod that is its only
    source), add the supply block, and inherit nothing else. RE-power still
    loads underneath for the fourteen merchant hulls this pack does not touch,
    which is where its own work is untouched.

    `source` is the copy validate() proved exists.
    """
    base = VANILLA if source == "vanilla" else MODS / source
    return base / "vessels" / f"{unit}.ini"


_FLAG_TOKENS = None


def resolve_flag(flag):
    """A flag texture name, resolved the same way a system name is.

    Textures are not .ini sections, so they cannot be looked up in an index -
    but a texture that no file anywhere NAMES is a texture no mod ships, and
    that is a usable proxy. Exactly one clone needs it: the Akademik Pashin
    wants RFN_Flag, the modern Russian ensign, which lives in Russian Navy 21
    (3597650470) and not in vanilla. Without the fallback a player without that
    mod gets a 2021 ship flying nothing; with it they get the Soviet ensign,
    which is wrong but visible.

    A plain string is passed straight through - seven of the eight clones fly
    a flag vanilla ships.
    """
    global _FLAG_TOKENS
    if isinstance(flag, str):
        return flag
    if _FLAG_TOKENS is None:
        _FLAG_TOKENS = set()
        for path in list(MODS.glob("*/vessels/*_variants.ini")) + \
                    list(VANILLA.glob("vessels/*_variants.ini")):
            _FLAG_TOKENS.update(re.findall(r"^FlagTexture=(\S+)", read(path), re.M))
    for name in flag:
        if name in _FLAG_TOKENS:
            return name
    sys.exit(f"none of the flag textures {flag} is referenced anywhere in the "
             "collection - the last entry must be one vanilla ships")


_SYSTEM_INDEX = None


def system_index():
    """Every system name vanilla or an exported mod defines, and who defines it.

    Sensors, weapons, modules and cargo all live in systems/*.ini as plain
    section headers, and - unlike a unit file - these MERGE key by key rather
    than one mod winning the whole file. So a name is available if ANY exported
    mod defines it; there is no load-order winner to resolve, which is why this
    returns every owner rather than the top one.

    Built once and cached: it is 1979 names across 130-odd files.
    """
    global _SYSTEM_INDEX
    if _SYSTEM_INDEX is None:
        idx = collections.defaultdict(set)
        for path in list(MODS.glob("*/systems/*.ini")) + list(VANILLA.glob("systems/*.ini")):
            mod = "vanilla" if VANILLA in path.parents else path.parts[-3]
            for m in re.finditer(r"^\[([^\]\n]+)\]", read(path), re.M):
                idx[m.group(1)].add(mod)
        _SYSTEM_INDEX = idx
    return _SYSTEM_INDEX


def resolve_system(prefs, unit_id, slot):
    """First name in `prefs` the collection actually defines.

    The refit table names the radar it WANTS first and falls back through to
    something vanilla defines, so a player who does not run Red Storm Arsenal
    or Euromod gets a working ship rather than a hull whose SystemName points
    at nothing. Nothing else in the pack degrades this way because nothing else
    references a systems/ definition - the launcher fix edits a key in place
    and the metering edits a category the pack itself defines.

    Two namespaces, and they are NOT the same lookup. A system name is a
    section header in systems/*.ini; a magazine round is a FILE in
    ammunition/. Checking a round against the systems index was the first
    version of this and it rejected every round in the table - correctly, and
    for entirely the wrong reason. The "@" prefix on a magazine slot is what
    picks the lookup.

    Falling off the end is a table bug, not a user's missing mod: every list
    is required to end in a name vanilla itself carries.
    """
    if slot.startswith("@"):
        available = lambda n: winning_file(f"ammunition/{n}.ini") is not None
        what = "ammunition file"
    else:
        idx = system_index()
        available = lambda n: n in idx
        what = "systems/ definition"
    for name in prefs:
        if available(name):
            return name
    sys.exit(f"{unit_id}: refit slot {slot} lists {prefs} and the collection has no "
             f"{what} for any of them - every preference list must end in a name "
             "vanilla itself carries")


_AMMO_INDEX = None


def winning_ammo(ammo_id):
    """The copy of an ammunition file the game actually loads.

    Unit files are whole-file overrides and the Mod Manager reads
    top-priority-first, so the mod with the lowest index in
    data/load-order.tokens.txt wins; vanilla loses to every mod. Forking the
    wrong copy would silently ship the wrong kinematics under the right
    category name, so the resolution is computed rather than hard-coded.

    Lookup is CASE-FOLDED: the game runs on case-insensitive NTFS, and units
    reference rounds in a different case than the filename (the Visby hangs
    swe_RBS15_mk4; the file is swe_rbs15_mk4.ini). A case-exact glob would
    silently drop those rounds from every derivation here.
    """
    global _AMMO_INDEX
    if _AMMO_INDEX is None:
        _AMMO_INDEX = {}
        for path in MODS.glob("*/ammunition/*.ini"):
            mod = path.parent.parent.name
            if mod == "_vanilla":
                continue
            _AMMO_INDEX.setdefault(path.stem.lower(), []).append(
                (RANK.get(mod, 10 ** 6), mod, path))
        for path in VANILLA.glob("ammunition/*.ini"):
            _AMMO_INDEX.setdefault(path.stem.lower(), []).append(
                (10 ** 7, "vanilla", path))
    found = _AMMO_INDEX.get(ammo_id.lower())
    if not found:
        return None, None
    # A file that opens with #!extend or #!prepend is not a copy of the round:
    # the game lays it over the whole file below it (AEP's 17 Nov 2026
    # plan_hq-10.ini is ten lines of guidance and model keys on Fujian's
    # round). The copy the game loads is the first whole file; the layers
    # above it are read by ammo_facts() for any key they restate.
    ranked = sorted(found)
    for _, mod, path in ranked:
        if not _is_layer(read(path)):
            return mod, path
    _, mod, path = ranked[0]
    return mod, path


def _is_layer(text):
    """True for a file whose first directive is #!extend or #!prepend."""
    for line in text.splitlines():
        stripped = line.strip().lstrip("\ufeff")
        if not stripped:
            continue
        if re.match(r"#!(extend|prepend)\s", stripped):
            return True
        if not stripped.startswith("#"):
            return False
    return False


def _general(text):
    """The body of [General]; the whole text for a file that has no such
    section header (a few rounds open with their keys)."""
    m = re.search(r"^\[General\][^\n]*\n(.*?)(?=^\[|\Z)", text, re.M | re.S)
    if m:
        return m.group(1)
    first = re.search(r"^\[", text, re.M)
    return text[:first.start()] if first and first.start() else ("" if first else text)


def ammo_layers(ammo_id):
    """The #!extend / #!prepend files the game lays over the round's whole
    file, highest priority first."""
    winning_ammo(ammo_id)
    out = []
    for _, _mod, path in sorted(_AMMO_INDEX.get(ammo_id.lower(), [])):
        text = read(path)
        if not _is_layer(text):
            break
        out.append(text)
    return out


# surrogateescape, not the usual errors="replace". This pack ships some four
# hundred whole-file overrides, so every byte it does not deliberately change must
# survive the round trip - and three upstream files are not valid UTF-8:
#
#   3629144864/ammunition/usn_rgm-109e5a.ini  0xFF inside a mangled line,
#                                             plus two real NUL bytes
#   3575847216/vessels/ger_ffg_f124.ini       0xA0 (non-breaking space) in
#   3575847216/vessels/ger_ffg_f124_ASMD.ini  a sensor label comment
#
# errors="replace" turns each of those bytes into U+FFFD and writes back three
# bytes of garbage - a silent edit to somebody else's file. surrogateescape
# smuggles them through unchanged as long as the same codec writes them out.
# BOMs are read as a leading U+FEFF and written back rather than stripped, for
# the same reason; none of the files copied here has one today.
CODEC = dict(encoding="utf-8", errors="surrogateescape")


FIRE_PLACE = ("FirePosition=0,0.0.064,", "FirePosition=0,0.064,")


def read(path):
    text = path.read_text(**CODEC)
    # The base game's T2 tanker and every hull made from it give a fire's place
    # as "0,0.0.064,-0.21". The Spanish Navy mod corrected its Teide on 27 Dec 2026.
    return text.replace(*FIRE_PLACE)


def write(rel, text):
    # newline="\n" explicitly, not the default. Path.write_text leaves newline
    # translation on, so on Windows every "\n" would go out as "\r\n" and a
    # rebuild there would diff every file against a Linux build.
    # .gitattributes pins pack output to LF; this makes the builder agree with
    # it on every platform. It is also why the one genuinely CRLF upstream file
    # (3629144864/ammunition/usn_rgm-109e5a.ini) ships as LF: that
    # normalisation is deliberate, and it is the only byte change this pack
    # makes that is not a line it inserted.
    target = OUT / rel
    target.parent.mkdir(parents=True, exist_ok=True)
    with target.open("w", newline="\n", **CODEC) as fh:
        fh.write(text)


# ---------------------------------------------------------------------------
# Which rounds get metered. See METER_THRESHOLD in common/ras.py for the rule.

def _alias_target(text):
    # The directive may sit below a comment banner: Euromod's October 2026
    # Russian SAM stubs (rfn_40n6, rfn_48n6m and more) open with three '#====='
    # lines and put '#!alias' on line 5. Reading only the first line made them
    # rounds with no price, type or role, and the metering silently dropped
    # them. The same rule as integration/mission-seeds/build_land_defence.py.
    for line in text.splitlines():
        stripped = line.strip().lstrip("\ufeff")
        if not stripped:
            continue
        m = re.match(r"#!alias\s+(\S+)", stripped)
        if m or not stripped.startswith("#"):
            return m.group(1) if m else None
    return None


def ammo_facts(ammo_id, _seen=None):
    """(AmmoPoints, Type, TargetType, has_category) for the copy the game loads.

    Follows `#!alias ammunition/<file>` for any key the alias does not restate
    - 90 ammunition files in the export are aliases, and 21 of them restate
    AmmoPoints while inheriting everything else.
    """
    _seen = _seen or set()
    mod, path = winning_ammo(ammo_id)
    if not path or ammo_id in _seen:
        return None
    _seen.add(ammo_id)
    text = read(path)
    # These four keys live in [General]. A layer's value replaces the whole
    # file's, but only its [General]: AEP's layers carry Type=StageExhaust
    # under [Launch_MainMotor] and Type=None under a fin section, and read
    # section-blind those made the HHQ-9B and 48N6E1 look like no missile.
    sources = [_general(source) for source in ammo_layers(ammo_id) + [text]]
    def key(name):
        for source in sources:
            m = re.search(rf"^{name}\s*=\s*([^\s/]+)", source, re.M)
            if m:
                return m.group(1)
        return None
    points, kind, target = key("AmmoPoints"), key("Type"), key("TargetType")
    has_cat = any(re.search(r"^SupplyCategory\s*=", source, re.M) for source in sources)
    target_file = _alias_target(text)
    if target_file and not (points and kind and target):
        parent = ammo_facts(Path(target_file).stem, _seen)
        if parent:
            points = points or parent[0]
            kind = kind or parent[1]
            target = target or parent[2]
            has_cat = has_cat or parent[3]
    return points, kind, target, has_cat


_ALIAS_CHILDREN = None


def alias_descendants(ammo_id):
    """Every ammunition id that inherits, directly or transitively, from this
    one via `#!alias`.

    Inheritance flows FROM the alias target TO the alias file, so tagging a
    parent tags every descendant that does not restate SupplyCategory itself.
    A descendant carried by an aircraft or land unit therefore vetoes tagging
    its parent, exactly as direct carriage does.
    """
    global _ALIAS_CHILDREN
    if _ALIAS_CHILDREN is None:
        _ALIAS_CHILDREN = {}
        for path in list(MODS.glob("*/ammunition/*.ini")) + list(VANILLA.glob("ammunition/*.ini")):
            target = _alias_target(read(path))
            if target:
                _ALIAS_CHILDREN.setdefault(Path(target).stem.lower(), set()).add(path.stem)
    out, queue = set(), [ammo_id.lower()]
    while queue:
        for child in _ALIAS_CHILDREN.get(queue.pop(), ()):
            if child not in out:
                out.add(child)
                queue.append(child.lower())
    return out


def ship_referenced():
    """Every ammunition id some vessel actually carries."""
    carried = set()
    for path in list(MODS.glob("*/vessels/*.ini")) + list(VANILLA.glob("vessels/*.ini")):
        carried |= set(re.findall(r"^Ammunition\d*=(\S+)", read(path), re.M))
    return carried


def land_carried():
    """Ammunition ids a land unit carries.

    The three vanilla land suppliers stock no accountable categories at all, so
    tagging a round they service removes the only supply path the game ships
    working. Red Storm Arsenal's usa_tomahawk_launcher fires usn_rgm-109b.
    """
    carried = set()
    for path in list(MODS.glob("*/land_units/*.ini")) + list(VANILLA.glob("land_units/*.ini")):
        carried |= set(re.findall(r"^Ammunition\d*=(\S+)", read(path), re.M))
    return carried


def metered_rounds():
    """-> (tagged, skipped, orphans, unpriced) - the four audit lists.

    tagged:   [(ammo_id, category, mod)] rounds that get a SEST_ category.
    skipped:  [(ammo_id, why)] rounds meeting every criterion except that an
              aircraft or land unit (or an alias descendant of theirs) carries
              them, or an explicit METER_EXEMPT entry.
    orphans:  heavy uncategorised missiles NO vessel carries - informative
              only, nothing is written for them.
    unpriced: ship/sub-carried missiles with no usable AmmoPoints anywhere in
              their alias chain. They cost nothing and can never be metered;
              inventing a price here would change every magazine that holds
              them, so they are reported, not repaired.
    """
    on_aircraft = {a.lower() for a in aircraft_carried()}
    on_land = {a.lower() for a in land_carried()} - METER_LAND_IGNORED
    carried = ship_referenced()
    tag, skip, orphans, unpriced = [], [], [], []

    def qualifies(ammo_id):
        facts = ammo_facts(ammo_id)
        if not facts:
            return None
        points, kind, target, has_cat = facts
        if kind != "Missile" or target not in METER_CATEGORIES or has_cat:
            return None
        try:
            cost = float(points)
        except (TypeError, ValueError):
            return "unpriced"
        return METER_CATEGORIES[target] if cost > METER_THRESHOLD else None

    judged = set()
    for ref in sorted(carried):
        # One verdict per ROUND, not per spelling. Units reference rounds in
        # more than one case - usn_ddg_burke_f3_concept hangs usn_rim-161D,
        # everything else usn_rim-161d - and the game, on case-insensitive
        # NTFS, reads both as one file. Judging each spelling would tag the
        # round twice and write two outputs that collide on the player's disk.
        # The id kept is the winning file's own stem, so the output overrides
        # the file it forks under that file's exact name.
        _, path = winning_ammo(ref)
        if path is None or path.stem.lower() in judged:
            continue
        judged.add(path.stem.lower())
        ammo_id = path.stem
        verdict = qualifies(ammo_id)
        if verdict == "unpriced":
            unpriced.append(ammo_id)
            continue
        if not verdict:
            continue
        if ammo_id in METER_EXEMPT:
            skip.append((ammo_id, METER_EXEMPT[ammo_id]))
            continue
        family = {ammo_id.lower()} | {d.lower() for d in alias_descendants(ammo_id)}
        if family & on_aircraft:
            skip.append((ammo_id, "carried by an aircraft (directly or via an alias "
                                  "descendant) - tagging would break deck rearming"))
            continue
        if family & on_land:
            skip.append((ammo_id, "carried by a land unit (directly or via an alias "
                                  "descendant) - the land suppliers stock no categories, "
                                  "so tagging removes its only supply path"))
            continue
        mod, _ = winning_ammo(ammo_id)
        tag.append((ammo_id, verdict, mod))

    # Heavy uncategorised missiles nothing at sea carries - candidates the
    # rule would tag the day a vessel arrives carrying one.
    tagged_or_skipped = {a.lower() for a, _, _ in tag} | {a.lower() for a, _ in skip}
    carried_fold = {c.lower() for c in carried}
    for key in sorted(_AMMO_INDEX or {}):
        if key in carried_fold or key in tagged_or_skipped:
            continue
        if key in on_aircraft or key in on_land:
            continue                      # an air or land weapon, not an orphan
        if qualifies(key) in METER_CATEGORIES.values():
            orphans.append(key)
    return tag, skip, orphans, unpriced


# ---------------------------------------------------------------------------
# Validation. Everything that could have moved upstream is checked before a
# single file is written, so a stale mods-source export fails loudly instead of
# shipping a half-applied pack.

def aircraft_carried():
    """Every ammunition id that hangs on an aircraft station, anywhere.

    Tagging a round with a SupplyCategory it did not have makes it
    unreplenishable by any supplier that does not stock that category -
    INCLUDING every carrier and airbase flight deck. So the tagging must touch
    only rounds no aircraft carries. This is recomputed on every build because
    a future mod could hang one of these on a pylon.
    """
    carried = set()
    for path in list(MODS.glob("*/aircraft/*.ini")) + list(VANILLA.glob("aircraft/*.ini")):
        text = read(path)
        for m in re.finditer(r"^Station\d+\s*=\s*([^\n]*)", text, re.M):
            for token in re.split(r"[,|]", m.group(1).split("//")[0]):
                token = token.strip()
                if token:
                    carried.add(token)
    return carried


def free_to_replenish():
    """Launchers this pack opened whose round costs the supplier nothing.

    Gate 5 is this pack's doing: before it, these launchers could not be
    reloaded at all. Now they can - and for a round carrying neither
    AmmoPoints nor a SupplyCategory, NO gate can ration the transfer. Gate 3
    compares against a price that is not there and gate 4 against a category
    that is not there.

    The metering cannot reach them either, by construction: METER_THRESHOLD is
    a price, so a round with no price can never be tagged. And there is no
    other signal to size them by - the rounds below carry no Mass key either,
    so a rule would have to be a hand-written list, which is precisely what
    this pack learned not to do.

    So it is reported rather than fixed: upstream never priced these rounds,
    and setting another mod's prices is not this pack's job. Printed every
    build so the number cannot drift unnoticed.
    """
    seen, launchers, rounds = {}, 0, set()
    for f in sorted(list(OUT.glob("vessels/*.ini")) + list(OUT.glob("submarines/*.ini"))):
        text = read(f)
        for m in _WEAPON_BLOCK.finditer(text):
            block = m.group(0)
            if RELOAD_LINE.strip() not in block:
                continue
            for a in re.finditer(r"^Ammunition\d*=(\S+)", block, re.M):
                rid = a.group(1)
                if rid not in seen:
                    own = OUT / "ammunition" / f"{rid}.ini"
                    if own.exists() and re.search(r"^(AmmoPoints|SupplyCategory)\s*=",
                                                  read(own), re.M):
                        seen[rid] = True          # this pack priced or metered it
                    else:
                        facts = ammo_facts(rid)
                        seen[rid] = facts is None or bool(facts[0]) or bool(facts[3])
                if not seen[rid]:
                    launchers += 1
                    rounds.add(rid)
    # ... and the launchers the rule's patches flag (stage_rule_patches).
    for rel in sorted(RULE_FLAGGED):
        for held in RULE_FLAGGED[rel]:
            for rid in held:
                if rid not in seen:
                    own = OUT / "ammunition" / f"{rid}.ini"
                    if own.exists() and re.search(r"^(AmmoPoints|SupplyCategory)\s*=",
                                                  read(own), re.M):
                        seen[rid] = True
                    else:
                        facts = ammo_facts(rid)
                        seen[rid] = facts is None or bool(facts[0]) or bool(facts[3])
                if not seen[rid]:
                    launchers += 1
                    rounds.add(rid)
    return launchers, sorted(rounds)


def free_round_check():
    """No supplier may carry a round that is free to replenish.

    A round with no AmmoPoints costs the giving ship's pool NOTHING, so it
    refills without bound - the one shape in this mechanic that is genuinely
    unlimited rather than merely generous. That matters most on a supplier,
    because a supplier is a receiver too, so a pair of them keep each other
    topped up at zero cost forever.

    This exists because the refit reaches into exactly these magazines and
    nearly opened the hole twice: usn_rim-162 would have won the ESSM list on
    name and carries no AmmoPoints, and BOTH Chinese 30 mm rounds are unpriced
    on a magazine holding twenty thousand shells. Neither would have shown up
    in any other gate - the file is valid, the round exists, the fidelity check
    passes. Only the price is missing.

    Measured before this was written: of the 30 units in the whole collection
    with a live supply block, not one carries an unpriced round in its own
    magazine. FREE_ROUND_ACCEPTED is where a deliberate exception is argued.

    Runs AFTER the stages, not in validate(): validate() runs first, so it
    would have been reading the PREVIOUS build's files and passing or failing
    on output that no longer exists. It caught its own first version doing
    exactly that.
    """
    problems = []
    # A round a sibling SEST pack ships is the copy the game loads - every
    # SEST pack sits above every mod - so its price is the one that counts.
    # winning_ammo() reads mods-source only; without this, SEST Collection
    # Fixes restoring vanilla's priced usn_cal_40mm over The Royal Navy's
    # unpriced copy would still read as a free round here.
    owned = foreign_paths()
    for unit in list(SUPPLIERS) + list(CLONES):
        if unit in FOREIGN_SUPPLIERS:
            continue
        path = OUT / "vessels" / f"{unit}.ini"
        if not path.exists():          # first build, nothing emitted yet
            continue
        # live_ammunition() rather than a [WeaponMagazine*] scan: the first
        # version of this check looked only at magazine sections and only at
        # slot Ammunition1, and would have missed three real holdings on the
        # Don alone - its two chaff launchers carry a bare Ammunition= inside
        # [WeaponSystem10]/[WeaponSystem11], and its noisemakers live in
        # [NoisemakerMagazine], which does not match the name. All three
        # happen to be priced, so nothing escaped; a free one would have.
        # live_ammunition already walks every section and honours
        # NumberOfAmmunitionTypes, so it costs nothing to be exhaustive.
        for rid in sorted(live_ammunition(read(path))):
            sibling = owned.get(f"ammunition/{rid}.ini".lower())
            if sibling and re.search(r"^AmmoPoints\s*=\s*[\d.]*[1-9]", read(sibling), re.M):
                continue
            facts = ammo_facts(rid)
            if facts is None:
                # resolves to no file at all - a dangling store, which
                # check_dependencies owns. Not a pricing question.
                continue
            if facts[0]:
                continue
            if (unit, rid) in FREE_ROUND_ACCEPTED:
                continue
            problems.append(
                f"{unit}: it carries {rid}, which resolves but has no AmmoPoints "
                "anywhere in its alias chain - it would replenish for free and never "
                "touch a supplier's pool. Pick a priced round in the refit table, or "
                "argue the exception in FREE_ROUND_ACCEPTED")
    return problems


def validate():
    problems = []

    for unit, spec in SUPPLIERS.items():
        if unit in FOREIGN_SUPPLIERS:
            continue
        src = (VANILLA if spec["source"] == "vanilla" else MODS / spec["source"]) / "vessels" / f"{unit}.ini"
        if not src.exists():
            problems.append(f"supplier hull missing (re-export mods-source?): {src}")

    for unit, clone in CLONES.items():
        mod, donor = clone["donor"]
        base = VANILLA if mod == "vanilla" else MODS / mod
        for suffix in (".ini", "_variants.ini"):
            if not (base / "vessels" / f"{donor}{suffix}").exists():
                problems.append(f"{unit}: donor file missing: {mod}/vessels/{donor}{suffix}")
        if (VANILLA / "vessels" / f"{unit}.ini").exists() or list(MODS.glob(f"*/vessels/{unit}.ini")):
            problems.append(f"{unit}: clone id already exists upstream - pick another id")

    tag, _, _, _ = metered_rounds()
    if not tag:
        problems.append("the metering rule matched no rounds at all - mods-source is "
                        "probably stale or the rule has drifted")

    for ammo_id, stripper in RESTORE_ROUNDS.items():
        vanilla = VANILLA / "ammunition" / f"{ammo_id}.ini"
        if not vanilla.exists():
            problems.append(f"restoration source missing: {vanilla}")
            continue
        good = read(vanilla)
        if not (re.search(r"^AmmoPoints\s*=", good, re.M)
                and re.search(r"^SupplyCategory\s*=", good, re.M)):
            problems.append(f"{ammo_id}: vanilla no longer carries both AmmoPoints and "
                            "SupplyCategory - rebase this restoration")
        stub = MODS / stripper / "ammunition" / f"{ammo_id}.ini"
        if not stub.exists():
            problems.append(f"{ammo_id}: the stripping mod {stripper} no longer ships it - "
                            "rebase, the restoration may be unnecessary")
        elif re.search(r"^SupplyCategory\s*=", read(stub), re.M):
            problems.append(f"{ammo_id}: {stripper} now declares SupplyCategory itself - "
                            "the defect is fixed upstream, drop this restoration")

    from common.ras import UNIT_RENAMES
    for gone, now in UNIT_RENAMES.items():
        if list(MODS.glob(f"*/aircraft/{gone}.ini")) or (VANILLA / "aircraft" / f"{gone}.ini").exists():
            problems.append(f"{gone} is shipped again - drop it from UNIT_RENAMES")
        if not list(MODS.glob(f"*/aircraft/{now}.ini")):
            problems.append(f"{now} (the rename of {gone}) is not shipped - re-check UNIT_RENAMES")

    for mod in MODERN_SOURCES:
        if not (MODS / mod / "vessels").is_dir():
            problems.append(f"modern source has no vessels/ dir: mods-source/{mod}")

    if problems:
        sys.exit("validation failed:\n  " + "\n  ".join(problems))


def sibling_packs():
    """The other SEST packs' build outputs (not the consolidated dist)."""
    return sorted(p for p in (ROOT / "integration").glob("*/SEST_*")
                  if p.is_dir() and p.parent.name != "dist" and p.name != OUT.name)


def foreign_paths():
    """Relative paths already shipped by a sibling SEST pack -> that pack's file.

    consolidate_packs.py fails the build if two packs ship different bytes at
    one path, so this pack must never emit a file another pack owns. The map is
    computed from sibling output rather than listed, which is why this pack
    declares build_after on every pack that owns a vessel or a round it would
    otherwise write. Keys are case-folded, as the game's filesystem is.
    """
    owned = {}
    for pack in sorted((ROOT / "integration").glob("*/SEST_*")):
        if pack.parent.name == "dist" or pack.name == OUT.name:
            continue
        for f in pack.rglob("*.ini"):
            owned[f.relative_to(pack).as_posix().lower()] = f
    return owned


# ---------------------------------------------------------------------------
# Stages.

def stage_suppliers(owned):
    """Ten upstream hulls get a tuned [SupplySystem1]."""
    built = []
    for unit, spec in SUPPLIERS.items():
        if unit in FOREIGN_SUPPLIERS:
            continue
        rel = f"vessels/{unit}.ini"
        if rel.lower() in owned:
            sys.exit(f"{rel} is already shipped by another SEST pack - move this hull's "
                     "supply block into that pack's builder instead")
        text = read(supplier_source(unit, spec["source"]))
        text, _ = insert_supply_block(text, spec, unit)
        # A supplier is a receiver too: an oiler that has taken damage should
        # be able to take its own point-defence rounds back from a sister.
        text, reloadable = make_reloadable(text)
        write(rel, text)
        built.append((unit, spec, reloadable))
    return built


def clone_variants(donor_text, clone, unit):
    """Australian-fleet recipe: keep the donor's [General] block, because the
    texture and reference wiring must match the donor mesh, then emit clean
    national variants with transparent hull numbers.
    """
    general = re.search(r"\[General\].*?(?=\[Default\])", donor_text, re.S)
    if not general:
        sys.exit(f"{unit}: [General] block not found in donor variants")
    head = re.sub(r"^NumberOfVariants=.*$", f"NumberOfVariants={len(clone['hulls'])}",
                  general.group(0).rstrip() + "\n", flags=re.M)
    body = (f"ResourcesHullnumberFolder=textures/Misc/\n"
            f"HullnumberTexture=transparent\n"
            f"ResourcesFlagFolder=ships/materials/textures/\n"
            f"FlagTexture={resolve_flag(clone['flag'])}\n"
            f"Nation={clone['nation']}\n"
            f"ServiceDate={clone['service']}")
    parts = [head, "", "[Default]", body]
    for i in range(1, len(clone["hulls"]) + 1):
        parts += ["", f"[Variant{i}]", body]
    return "\n".join(parts) + "\n"


def stage_clones(owned):
    """Eight new modern auxiliaries, cloned from vanilla donors (the Kaiser's
    donor is the Cold War Spanish pack's Teide)."""
    names = ["[********************* SEST Replenishment At Sea *********************]", ""]
    built = []
    for unit, clone in CLONES.items():
        rel = f"vessels/{unit}.ini"
        if rel.lower() in owned:
            sys.exit(f"{rel} collides with another SEST pack")
        mod, donor = clone["donor"]
        base = VANILLA if mod == "vanilla" else MODS / mod

        # No DisplayClassName rewrite: none of the three donors carries the key
        # (only vanilla vessels/test.ini does, anywhere). The class name comes
        # from Default= in language_en/vessel_names.ini, exactly as it does for
        # every RAN clone in integration/ran-fleet.
        text = read(base / "vessels" / f"{donor}.ini")
        spec = clone["supply"]
        text, _ = insert_supply_block(text, spec, unit)
        text, refitted = apply_refit(text, clone["refit"], resolve_system, unit)
        text, reloadable = make_reloadable(text)
        write(rel, text)

        write(f"vessels/{unit}_variants.ini",
              clone_variants(read(base / "vessels" / f"{donor}_variants.ini"), clone, unit))

        # MNO's own [CT] UNREP fitting for the clone (AGM-114's mod fits the
        # stock ships only): an #!extend file the game ignores and [CT] UNREP
        # reads. Written from scratch (common/unrep_fittings.py), so like the
        # _variants file it has no upstream; check_pack_fidelity counts it.
        fitting = unrep_fittings.path(unit)
        if fitting.lower() in owned:
            sys.exit(f"{fitting} collides with another SEST pack")
        write(fitting, unrep_fittings.render(unit, clone))

        # The bloc rides in the category field of the Type= line, which is what
        # the mission editor groups the list by. It is one string, so "modern
        # supply, RED" and "modern supply, BLUE" become two adjacent blocks
        # instead of eight ships scattered through Fleet Auxiliary. Composed
        # here from hull_code + bloc rather than written out per ship: a
        # hand-written "AOE,Replenishment (BLUE)" on a RED hull is exactly the
        # kind of typo nothing else would catch.
        names += [f"[{unit}]", f"Type={clone['hull_code']},Replenishment ({clone['bloc']})",
                  f"Default={clone['class_name']},{clone['short']}",
                  f"DefaultDescription={clone['desc']}"]
        names += [f"Variant{i}={full},{short}"
                  for i, (full, short) in enumerate(clone["hulls"], start=1)]
        names.append("")
        built.append((unit, clone, reloadable, refitted))

    write("language_en/vessel_names.ini", "\n".join(names))
    return built


_CATEGORY_LINE = re.compile(r"^SupplyCategory\s*=\s*([^\s/]+)", re.M)


def owner_label(path):
    """`SEST_Collection_Fixes` for integration/collection-fixes/SEST_.../x.ini."""
    return next(p.name for p in path.parents if p.name.startswith("SEST_"))


def stage_ammunition(owned):
    """Meter the heavy rounds, and put the four stripped rounds' keys back.

    A metered round another SEST pack already ships is the one case where this
    pack does not write the file. Shipping it too would fail consolidation, and
    forking the upstream copy instead would throw away whatever that pack fixed
    in it. So the owner tags its own copy with common.ras.tag_ammunition, and
    this stage proves the tag is there and is the category the rule derives
    here - a skip that is only allowed when the owner's copy is already
    metered, never a silent hole in the metering. The check runs both ways: a
    sibling round carrying a SEST_ category the rule no longer selects fails
    too, so a tag cannot outlive the reason for it.
    """
    tagged, restored, by_sibling = [], [], []
    tag, skipped, orphans, unpriced = metered_rounds()
    problems = []
    for ammo_id, category, mod in tag:
        rel = f"ammunition/{ammo_id}.ini"
        if rel.lower() in owned:
            theirs = owned[rel.lower()]
            declared = _CATEGORY_LINE.findall(read(theirs))
            if declared != [category]:
                problems.append(
                    f"{rel} is shipped by {owner_label(theirs)}, and the metering rule "
                    f"puts it under {category}, but that pack's copy declares "
                    f"{declared or 'no SupplyCategory'} - tag it in that pack's builder "
                    "with common.ras.tag_ammunition")
                continue
            by_sibling.append((ammo_id, category, owner_label(theirs)))
            continue
        _, path = winning_ammo(ammo_id)
        write(rel, tag_ammunition(read(path), category, ammo_id))
        tagged.append((ammo_id, category, mod))

    selected = {f"ammunition/{a}.ini".lower(): c for a, c, _ in tag}
    for rel, theirs in sorted(owned.items()):
        if not rel.startswith("ammunition/"):
            continue
        for category in _CATEGORY_LINE.findall(read(theirs)):
            if category.startswith("SEST_") and selected.get(rel) != category:
                problems.append(
                    f"{rel} in {owner_label(theirs)} declares SupplyCategory={category}, "
                    "which the metering rule does not select for it - drop the tag, "
                    "or find out why the rule stopped selecting the round")
    if problems:
        sys.exit("metering check failed:\n  " + "\n  ".join(problems))

    for ammo_id, stripper in RESTORE_ROUNDS.items():
        rel = f"ammunition/{ammo_id}.ini"
        if rel.lower() in owned:
            sys.exit(f"{rel} collides with another SEST pack")
        mod, path = winning_ammo(ammo_id)
        text, keys = restore_keys(read(path), read(VANILLA / "ammunition" / f"{ammo_id}.ini"),
                                  ammo_id)
        write(rel, text)
        restored.append((ammo_id, stripper, mod, keys))
    return tagged, by_sibling, restored, skipped, orphans, unpriced


def restore_keys(current, vanilla, ammo_id):
    """Put the two stripped keys back WITHOUT reverting anything else.

    Shipping the vanilla file wholesale is a bigger change than this defect,
    which is exactly two missing [General] keys, so exactly two lines go back,
    into the copy the game actually loads. Where the whole copy is out of date
    (the P-500 and P-700 until 27 Dec 2026) SEST Collection Fixes ships the
    game's file instead (STALE_VANILLA_FILES).
    """
    lines = []
    for key in ("AmmoPoints", "SupplyCategory"):
        if re.search(rf"^{key}\s*=", current, re.M):
            continue
        m = re.search(rf"^{key}\s*=[^\n]*\n", vanilla, re.M)
        if not m:
            sys.exit(f"{ammo_id}: vanilla has no {key} line to restore - rebase")
        lines.append(m.group(0))
    if not lines:
        sys.exit(f"{ammo_id}: nothing left to restore, the winning copy has both keys - "
                 "drop it from RESTORE_ROUNDS")
    general = re.search(r"^\[General\][^\n]*\n", current, re.M)
    if not general:
        sys.exit(f"{ammo_id}: no [General] section to restore the keys into - rebase")
    at = general.end()
    return current[:at] + "".join(lines) + current[at:], [l.split("=")[0] for l in lines]


def dangling_stores(text):
    """Ammunition ids this hull hangs that nothing anywhere defines.

    tools/check_dependencies.py fails the build when a SEST pack ships a file
    naming a store no mod, pack or vanilla file provides - deliberately, so a
    pruned provider fails loudly instead of quietly dropping out of the
    dependency report. Several upstream modern hulls already carry such
    references (usn_rim_162essm, usn_rgm-84, plan_hhq-7a, wp_ss-n-27,
    ita_cal_127mm_vulcano, a handful of amphibious _spawner_ ids, and the
    Visby's swe_RBS15_mk2/mk4 which differ from the real filenames only in
    case). Shipping a tier-0 copy of one of those would make SEST the owner of
    somebody else's broken reference, so those hulls are left alone.

    Resolution goes through the same winning_file() the checker uses, so the
    skip set can never drift out of step with what the gate flags.
    """
    stores = {s.split("|")[0] for s in re.findall(r"^Station\d+=([A-Za-z]\S*)", text, re.M)}
    stores |= live_ammunition(text)

    # DateBased_<slot> is a stock mechanic, not a store: the file declares
    # `DateBased_HWT=0,ger_dm2a4|2035,ger_dm2a5` and then writes
    # `Ammunition1=DateBased_HWT`, so the NAME resolves to whichever round the
    # scenario date selects. Nineteen declarations across the collection use
    # it, vanilla submarines included. integration/allied-fixes already
    # recorded this - "DateBased_ is a vanilla mechanic, used by stock
    # submarines like usn_ssn_permit" - and this function did not know, so it
    # reported the S-80's torpedo room as a dangling reference and skipped the
    # hull. Substitute the real rounds and check those instead.
    for name in [s for s in stores if s.startswith("DateBased_")]:
        stores.discard(name)
        decl = re.search(rf"^{re.escape(name)}=([^\n]*)$", text, re.M)
        if decl:
            for step in decl.group(1).split("|"):
                parts = step.split(",")
                if len(parts) > 1 and parts[1].strip():
                    stores.add(parts[1].strip())
    return sorted(s for s in stores if winning_file(f"ammunition/{s}.ini") is None)


_SECTION = re.compile(r"^\[[^\]\n]*\][^\n]*\n((?:(?!^\[).*(?:\n|$))*)", re.M)


def live_ammunition(text):
    """Ammunition ids the engine will actually read.

    A magazine declares `NumberOfAmmunitionTypes=N` and the engine reads
    Ammunition1..N. Entries past N are dead text - the Han's torpedo room
    declares 3 and lists 4, and that fourth is `wp_ss-n-15`, which nothing
    defines. Counting it made a dead line skip a live hull. Only two files in
    the collection do this, which is exactly why it was worth finding rather
    than guessing at.
    """
    live = set()
    for m in _SECTION.finditer(text):
        body = m.group(1)
        cap = re.search(r"^NumberOfAmmunitionTypes=(\d+)", body, re.M)
        for a in re.finditer(r"^Ammunition(\d*)=(\S+)", body, re.M):
            if cap and a.group(1) and int(a.group(1)) > int(cap.group(1)):
                continue
            live.add(a.group(2))
    return live


def stage_launchers(owned, already_written):
    """The modern hulls that need a REPAIR, shipped whole with the repair and
    `ReloadableWithoutMagazine=True` on every bare launcher. A hull that needs
    no repair is not copied any more: its flag is stage_rule_patches' patch.

    Returns the counts for the whole copies, the repair lists, and `by_rule`:
    {rel: launchers} for the hulls the old whole-copy stage flagged and this
    one leaves to the rule, so main() can say which of them the rule passes by.
    """
    hulls, launchers, by_mod, fixed, unfixable, foreign, by_rule = 0, 0, {}, [], [], [], {}
    for rel, mod, title in modern_hulls():
        if rel in already_written:
            continue
        if rel.lower() in owned:
            # A sibling SEST pack owns this hull, so it must apply the launcher
            # fix in its own builder (ran-fleet and jmsdf-mogami do). Reported
            # rather than dropped, so a pack that has not been wired up yet is
            # visible instead of quietly missing out.
            foreign.append(rel)
            continue
        text = read(MODS / mod / rel)
        # Repair what upstream mistyped, then report whatever is still broken.
        # These hulls used to be SKIPPED outright, which cost them the launcher
        # fix over a reference that was broken with or without this pack: 77
        # launchers on 10 hulls, including the Kansas-class's 20 ESSM cells,
        # sat unreloadable to avoid owning somebody else's typo. Shipping the
        # hull does not make the typo worse, and six of the eleven were a
        # variant letter away from a round the same mod ships.
        text, repaired = apply_store_fix(text, resolve_system, Path(rel).stem)
        if repaired:
            fixed.append((rel, title, repaired))
        # ... and an air group that embarks a unit a mod update dropped
        # (AIRGROUP_FIXES: the Ford's ten usn_mh-60r_26 since 3 Oct 2026).
        text, re_embarked = apply_airgroup_fix(text, Path(rel).stem)
        if re_embarked:
            fixed.append((rel, title, re_embarked))
        # ... and the lines HULL_REPAIRS names (a sonar defined nowhere, an
        # animation file the hull forgot to list).
        text, repaired_lines = apply_hull_repair(text, Path(rel).stem)
        if repaired_lines:
            fixed.append((rel, title, {'repaired': ', '.join(repaired_lines)}))
        broken = dangling_stores(text)
        if broken:
            unfixable.append((rel, title, broken))
        patched, n = make_reloadable(text)
        if not n:
            continue
        if len(patched.splitlines()) - len(text.splitlines()) != n:
            sys.exit(f"{rel}: line delta {len(patched.splitlines()) - len(text.splitlines())} "
                     f"for {n} launchers - the transform is not a pure insertion")
        if not (repaired or re_embarked or repaired_lines):
            by_rule[rel] = n
            continue
        write(rel, patched)
        hulls += 1
        launchers += n
        by_mod[title] = by_mod.get(title, 0) + n
    return hulls, launchers, by_mod, fixed, unfixable, foreign, by_rule


def stage_rule_patches(owned, whole, layers=None):
    """`ReloadableWithoutMagazine=True` by the unit rule, as #!extend patches.

    One small file per hull the rule reaches in the captured mods
    (vessels_overwrite/<hull>_Reload_SEST.ini), naming only the launchers
    that have ammunition, no magazine and no reload setting of their own.
    Every other key of the hull stays its author's, so an update of theirs
    reaches the player; MNO Runtime applies the same rule when the game
    reads a hull no patch names (a mod MNO has never seen, a hull added
    since this build).

    The rule is worked out on what the game reads with MNO's other packs
    installed (the sibling SEST packs laid on top of the mods), so a hull a
    sibling ships whole is patched only where that copy leaves a launcher
    bare, and MNO's own new hulls are reached like anyone's. Until the
    December 2026 rule patches a sibling's hull was skipped and reported ("must
    apply the launcher fix itself"); two packs never did (SEST Collection
    Fixes' Barnegat, five hulls of the world campaign).

    Skipped: a hull this pack ships whole (`whole`: suppliers, clones,
    repaired hulls, flag included). Returns (hulls, launchers,
    {mod or pack: launchers}, {rel: reason} for hulls with a bare launcher
    that the rule's scope leaves alone).
    """
    rules = [r for r in unit_rules.load_rules() if r["id"] == RELOAD_RULE]
    if len(rules) != 1:
        sys.exit(f"integration/unit-rules/rules.json has no rule {RELOAD_RULE!r}")
    layers = layers or unit_rules.Layers(tops=sibling_packs())
    hits, left = unit_rules.reach(rules, layers)
    hulls, launchers, by_mod, names = 0, 0, {}, {}
    RULE_FLAGGED.clear()
    ammunition = re.compile(r"Ammunition\d*", re.I)
    for rel, change in hits[RELOAD_RULE].items():
        if rel in whole:
            continue
        name = unit_rules.patch_name(rel, RELOAD_PATCH_SUFFIX)
        if name.lower() in names or name.lower() in owned:
            sys.exit(f"{rel}: its patch {name} is also {names.get(name.lower()) or owned[name.lower()]}'s")
        names[name.lower()] = rel
        write(name, unit_rules.patch_text(rules[0], rel, change))
        merged = layers.merged(rel)
        RULE_FLAGGED[rel] = [[v.split()[0] for k, v in merged[sec].items() if ammunition.fullmatch(k) and v.strip()]
                             for sec in change]
        hulls += 1
        launchers += len(change)
        token = layers.whole(rel)[0]
        by_mod[token] = by_mod.get(token, 0) + len(change)
    return hulls, launchers, by_mod, left[RELOAD_RULE]


def stage_round_pools(owned):
    """Which [CT] UNREP pool each mod round is drawn from (common/unrep_rounds.py).

    Read on what this pack and its siblings ship over the mods, after the
    hulls and rounds are written. Returns ({pool: rounds}, [rounds left])."""
    layers = unit_rules.Layers(tops=[OUT, *sibling_packs()])
    game = {f"ammunition/{f.name}".lower() for f in (VANILLA / "ammunition").glob("*.ini")}
    pools, left = unrep_rounds.plan(layers, game)
    for pool, rounds in pools.items():
        rel = unrep_rounds.path(pool)
        if rel.lower() in owned:
            sys.exit(f"{rel} collides with another SEST pack")
        write(rel, unrep_rounds.render(pool, rounds))
    return {pool: len(rounds) for pool, rounds in pools.items()}, left


def stage_measured_sizes(owned, whole, layers=None):
    """Hull sizes for hulls whose author gives none, as fill-in files.

    When a mod is uploaded, the game measures the 3D model of every unit
    file in it and writes the hull's frontal, side and bottom area and its
    volume into the file. Build 261216 writes them to [Measured] (taking
    [General] sizes out of a file it measures for the first time) and reads
    [General] first, [Measured] second. Build 261116 writes them to
    [General] and reads only [General]. The areas set the hull's sonar echo
    by aspect and how big a target it is for guns, on 261116 also its
    head-on radar size. An author who has not uploaded since the measuring
    came in has neither, and the game then falls back to its older, coarser
    model.

    MNO 1.2.2 shipped 326 of other mods' hulls as whole copies for the reload
    flag, so the game measured them in MNO's upload (on 261216, so into
    [Measured]), and for 136 of them MNO's copy was the only place those
    [Measured] sizes came from. Removing a copy
    (stage_rule_patches) must not take the sizes away. measured-sizes.json
    keeps them, and this stage writes one small "#!prepend" file per hull
    that still needs them. The game reads a prepend file after the hull's own
    files and keeps the first value of a key, so:

      * the fill-in counts only where the author's file gives no size;
      * the day the author uploads with their own measured sizes, theirs are
        used and the fill-in does nothing, with no rebuild of MNO;
      * a size in the author's [General], typed or written by a 261116
        upload, always wins. For those hulls the game reads the author's
        numbers again, as it does without MNO (the fill-in then adds only
        what the author left out);
      * on 261116, which does not read [Measured], a fill-in does nothing.
        MNO's copies gave that build no size either, and hid the author's
        [General] ones, so nothing is lost there and those come back.

    The fill-in files sit in vessels_overwrite/, which the game's upload
    measuring does not scan, so they reach the Workshop as written.

    Skipped: a hull this pack ships whole (the upload measures it). Returns
    ({rel: [sizes the author's files leave out]}, [hulls whose author gives
    all four], [hulls no installed mod has any more]).
    """
    files, filled, own, gone = measured_fill_ins(whole, layers or unit_rules.Layers(tops=sibling_packs()))
    names = {}
    for name, (rel, text) in files.items():
        if name.lower() in names or name.lower() in owned:
            sys.exit(f"{rel}: its fill-in {name} is also {names.get(name.lower()) or owned[name.lower()]}'s")
        names[name.lower()] = rel
        write(name, text)
    return filled, own, gone


def measured_fill_ins(whole, layers):
    """The fill-in files of stage_measured_sizes as a pure function of
    measured-sizes.json and the mods: ({pack path: (rel, text)}, {rel:
    [sizes the author's files leave out]}, [hulls needing none], [hulls
    gone]). tools/check_pack_fidelity.py works them out again with this."""
    table = json.loads(SIZES_FILE.read_text(encoding="utf-8"))
    if table.get("format") != SIZES_FORMAT:
        sys.exit(f"{SIZES_FILE}: format {table.get('format')!r}, expected {SIZES_FORMAT!r}")
    keys = table["keys"]
    files, filled, own, gone = {}, {}, [], []
    about = ["MNO fill-in (integration/replenishment/measured-sizes.json): the sizes the game measured from this",
             "hull's 3D model for MNO 1.2.2. The game reads this file after the hull's own files, so a value here",
             "counts only while the hull's author gives none; the author's own sizes, typed or measured, always win."]
    for rel, sizes in table["hulls"].items():
        if rel in whole:
            continue
        view = layers.merged(rel)
        if view is None:
            gone.append(rel)
            continue
        missing = [k for k in keys if unit_rules.size_in_use(view, k) is None]
        if not missing:
            own.append(rel)
            continue
        name = unit_rules.fill_in_name(rel, SIZES_PATCH_SUFFIX)
        files[name] = (rel, unit_rules.fill_in_text(rel, "Measured", {k: sizes[k] for k in keys}, about))
        filled[rel] = missing
    return files, filled, own, gone


def unused_rounds(ammo_ids):
    """Tagged rounds that no vessel anywhere references.

    Harmless - the tag simply never fires - but a table that silently
    accumulates dead entries stops being reviewable, so the build says which
    ones they are.
    """
    carried = {a.lower() for a in ship_referenced()}
    return [a for a in ammo_ids if a.lower() not in carried]


def modern_hulls():
    """(rel, mod, title) for each modern hull, resolved by LOAD ORDER.

    Six vessel files are shipped by two of these mods at once - plan_cv_fujian
    and the Type 039A/B boats. Iterating the mods and writing as we go would
    fork whichever copy happened to come last, which for the Fujian is the
    Type 003/004 mod even though Chinese Navy (PLAN) outranks it. Forking the
    loser and shipping it at tier 0 would silently replace the hull the player
    actually sees with a different mod's version - the same trap winning_ammo()
    exists to avoid on the ammunition side.
    """
    best = {}
    for mod, title in MODERN_SOURCES.items():
        for path in (MODS / mod / "vessels").glob("*.ini"):
            # A _variants file holds hull numbers, flags and service dates - no
            # [WeaponSystem] section can appear in one, so it can never need the
            # launcher fix. Skipping it is not just tidiness: including them put
            # a load-order LOSER in this list. Nimitz Expanded ships exactly
            # three files, of which the only vessel entry is
            # usn_cvn_nimitz_variants.ini, and Flight Deck Ops (rank 17) ships
            # that same file and outranks it (rank 38). Nothing shipped wrong
            # today because make_reloadable finds nothing to change in a
            # variants file - but the pack was one behaviour change away from
            # forking the loser, which is the defect that cost plan_cv_fujian.
            if path.stem.endswith("_variants"):
                continue
            rel = f"vessels/{path.name}"
            rank = RANK.get(mod, 10 ** 6)
            if rel not in best or rank < best[rel][0]:
                best[rel] = (rank, mod, title)
    return [(rel, mod, title) for rel, (_, mod, title) in sorted(best.items())]


def main():
    validate()
    owned = foreign_paths()

    if OUT.exists():
        import shutil
        shutil.rmtree(OUT)

    suppliers = stage_suppliers(owned)
    clones = stage_clones(owned)
    tagged, by_sibling, restored, meter_skips, orphans, unpriced = stage_ammunition(owned)
    written = {f"vessels/{u}.ini" for u, _, _ in suppliers} | \
              {f"vessels/{u}.ini" for u, *_ in clones} | \
              {f"vessels/{u}_variants.ini" for u, *_ in clones}
    hulls, launchers, by_mod, store_fixed, unfixable, foreign, by_rule = stage_launchers(owned, written)
    whole = written | {f.relative_to(OUT).as_posix() for f in OUT.glob("vessels/*.ini")}
    layers = unit_rules.Layers(tops=sibling_packs())
    rule_hulls, rule_launchers, rule_by_mod, rule_left = stage_rule_patches(owned, whole, layers)
    sized, sized_by_author, sized_gone = stage_measured_sizes(owned, whole, layers)

    round_pools, unpooled = stage_round_pools(owned)

    free = free_round_check()
    if free:
        sys.exit("free-round check failed:\n  " + "\n  ".join(free))

    # No systemgroups entry is needed: the emitted SystemName is
    # TruckSupplySystem, which vanilla already localises as "Ammunition
    # supply" (language_en/systemgroups.ini:1140).
    write("_info.ini", INFO_INI)

    supplier_launchers = sum(n for _, _, n in suppliers) + sum(n for _, _, n, _ in clones)
    print(f"built {OUT.relative_to(ROOT)}:")
    print(f"  {len(suppliers)} upstream auxiliaries given a working supply system")
    blocs = collections.Counter(c["bloc"] for _, c, _, _ in clones)
    print(f"  {len(clones)} new modern replenishment hulls cloned "
          f"({sum(len(c['hulls']) for _, c, _, _ in clones)} named ships) - "
          + ", ".join(f"{n} {b}" for b, n in sorted(blocs.items())))
    # The refit is printed per ship rather than counted, because a preference
    # list that fell through to its vanilla tail looks identical to one that
    # got what it asked for - and the difference is whether the player has the
    # mod. Reading the arrows is the only way to see which happened.
    for unit, clone, _, refitted in clones:
        swaps = []
        for slot, hits in refitted.items():
            for _, old, new in hits:
                if old == new:
                    continue
                if not slot.startswith("@"):
                    swaps.append(f"{old}->{new}")
                    continue
                # A magazine swap changes what the ship costs to replenish, so
                # print the price with it. The Mk29 rounds are where this bites:
                # usn_rim-162 would have won the ESSM list on name and carries
                # no AmmoPoints at all, turning a 462-point magazine into a free
                # one. Showing the numbers is what makes a list ordered wrong
                # look wrong.
                was, now = ammo_facts(old), ammo_facts(new)
                wp = was[0] if was and was[0] else "free"
                np_ = now[0] if now and now[0] else "free"
                swaps.append(f"{old}({wp})->{new}({np_})")
        if swaps:
            print(f"      {clone['bloc']:4} {unit:<22} {', '.join(sorted(set(swaps)))}")
        else:
            print(f"      {clone['bloc']:4} {unit:<22} donor fit kept - nothing "
                  "the collection defines improves on it")
    by_category = collections.Counter(c for _, c, _ in tagged)
    print(f"  {len(tagged)} heavy rounds metered ("
          + ", ".join(f"{n} {c}" for c, n in sorted(by_category.items())) + ")")
    if by_sibling:
        print(f"  {len(by_sibling)} more metered in the sibling pack that ships them, "
              "tag verified:")
        for ammo_id, category, pack in by_sibling:
            print(f"      {ammo_id:<24} {category:<18} {pack}")
    for ammo_id, why in meter_skips:
        print(f"      not metered: {ammo_id} - {why}")
    if orphans:
        print(f"  {len(orphans)} heavy uncategorised missile(s) NOTHING carries - "
              f"nothing written, listed so a future mod's arrival is visible: "
              f"{', '.join(orphans)}")
    if unpriced:
        print(f"  {len(unpriced)} ship/sub-carried missile(s) have no usable AmmoPoints "
              f"anywhere in their alias chain - they cost nothing and cannot be metered; "
              f"prices are the upstream mods' to set, not this pack's:")
        for i in range(0, len(unpriced), 6):
            print("      " + ", ".join(unpriced[i:i + 6]))
    print(f"  {len(restored)} rounds had their stripped keys put back:")
    for ammo_id, stripper, mod, keys in restored:
        print(f"      restored {'+'.join(keys)} on {ammo_id} in the {mod} copy "
              f"(stripped by {stripper})")
    # Count hulls that ACTUALLY received a flag, not every hull this pack wrote.
    # "hulls + len(suppliers) + len(clones)" added all 18 auxiliaries whether or
    # not make_reloadable found anything on them - and it finds something on
    # exactly one, the Don's two chaff launchers. That overstated the headline by
    # 17 and the docs inherited it. Same conflation as the old "280 modern hulls".
    flagged = sum(1 for f in OUT.rglob("*.ini")
                  if f.parent.name in ("vessels", "submarines")
                  and RELOAD_LINE.strip() in read(f))
    print(f"  {launchers + supplier_launchers + rule_launchers} launchers made reloadable across "
          f"{flagged + rule_hulls} hulls:")
    packs = sorted(t for t in rule_by_mod if t.startswith("SEST"))
    print(f"      {rule_launchers:>5} on {rule_hulls} hulls of {len(rule_by_mod) - len(packs)} mods"
          + (f" and {len(packs)} MNO pack(s) ({', '.join(packs)})" if packs else "")
          + f" by the unit rule '{RELOAD_RULE}', as key-level patches "
          f"(vessels_overwrite/*_{RELOAD_PATCH_SUFFIX}.ini); the hull files stay their authors'")
    print(f"      {launchers + supplier_launchers:>5} on {flagged} hulls this pack ships whole "
          "(its supply ships, and hulls with a repair)")
    for title, n in sorted(by_mod.items(), key=lambda kv: -kv[1])[:5]:
        print(f"            {n:>5} {title}")
    print(f"  {sum(round_pools.values())} mod rounds given their [CT] UNREP pool: "
          + ", ".join(f"{n} {pool}" for pool, n in round_pools.items()))
    if unpooled:
        print(f"      left without one: {', '.join(unpooled)}")
    # A hull the whole-copy stage used to flag and the rule's scope passes by
    # keeps its author's launchers as they are. Never silent.
    passed = sorted(rel for rel in by_rule if rel not in RULE_FLAGGED)
    if passed:
        print(f"  {len(passed)} hull(s) with a bare launcher that the rule leaves to their authors:")
        for rel in passed:
            print(f"      {rel:<44} {rule_left.get(rel, 'no launcher the rule matches')}")
    partly = sorted(rel for rel, missing in sized.items() if len(missing) < 4)
    print(f"  {len(sized)} hulls given the sizes the game measured for MNO 1.2.2, as fill-in files "
          f"(vessels_overwrite/*_{SIZES_PATCH_SUFFIX}.ini) that count only where the author gives none")
    if partly:
        print(f"      {len(partly)} of them only for what the author leaves out; the sizes in the author's "
              f"own file are used: {', '.join(Path(r).stem for r in partly)}")
    if sized_by_author:
        print(f"      {len(sized_by_author)} more hull(s) of the table need none, the author's file gives all four: "
              f"{', '.join(Path(r).stem for r in sorted(sized_by_author))}")
    if sized_gone:
        print(f"      {len(sized_gone)} hull(s) of the table are in no captured mod any more: "
              f"{', '.join(Path(r).stem for r in sorted(sized_gone))}")
    orphans = unused_rounds([r for r, _, _ in tagged + by_sibling])
    if orphans:
        print(f"  {len(orphans)} metered round(s) no vessel in the collection carries "
              f"- tagging them is forward-looking, not active: {', '.join(orphans)}")
    n_free, free_rounds = free_to_replenish()
    if n_free:
        print(f"  {n_free} of those launchers hold a round with NEITHER AmmoPoints NOR a "
              f"SupplyCategory ({len(free_rounds)} distinct), so nothing can ration the "
              "transfer - upstream never priced them and the metering rule is price-gated:")
        for i in range(0, len(free_rounds), 6):
            print("      " + ", ".join(free_rounds[i:i + 6]))
    if foreign:
        print(f"  {len(foreign)} modern hull(s) a sibling SEST pack ships whole; the rule's patch "
              f"covers any launcher that copy leaves bare: {', '.join(foreign)}")
    if store_fixed:
        n = sum(len(r) for _, _, r in store_fixed)
        print(f"  {n} broken upstream store reference(s) repaired on "
              f"{len(store_fixed)} hull(s) - the weapon had no round at all:")
        for rel, title, repaired in store_fixed:
            arrows = ", ".join(f"{a}->{b}" for a, b in sorted(repaired.items()))
            print(f"      {rel:<44} {arrows}  ({title})")
    if unfixable:
        # Never silent. These hulls ARE patched - the launcher fix is worth
        # having either way - but the named store still resolves to nothing, so
        # that weapon carries no round in game. Upstream's to fix, ours to say.
        print(f"  {len(unfixable)} hull(s) still name a store nothing defines. Patched "
              "anyway; the weapon holding it has no round, with or without this pack:")
        for rel, title, broken in unfixable:
            print(f"      {rel:<44} {', '.join(broken)}  ({title})")


if __name__ == "__main__":
    main()
