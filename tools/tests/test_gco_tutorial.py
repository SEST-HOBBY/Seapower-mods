"""GCO's tutorial data (integration/world-sandbox/sest-tutorial.json) against the
campaign, the unit files and Dynamic Campaign Mod's own tutorial.

That every lesson can be played to its end is tested on Dynamic Campaign Mod
itself: integration/beta-feature-parity/tests/WorldTutorialTests.cs.
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "integration" / "world-sandbox"), str(ROOT / "integration" / "campaign")]
import build_pack as bp  # noqa: E402
import hull_name_match  # noqa: E402
import world_tutorial as wt  # noqa: E402

PACK = ROOT / "integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028"
THEIRS = ROOT / "mods-source/3813157776/dynamic_campaigns/black_sea_1985_tutorial/campaign.json"
DOC = wt.load()
CAMPAIGN = json.loads((PACK / "campaign.json").read_text(encoding="utf-8-sig"))


def test_the_lessons_fit_the_world():
    assert wt.check(DOC, CAMPAIGN, lambda uid: bp.unit_file(uid)[1] is not None, wt._loadouts) == []


def test_a_change_in_the_world_is_noticed():
    # A base renamed in GCO, a force of the same name, a loadout its author drops.
    renamed = json.loads(json.dumps(CAMPAIGN).replace('"reg_rus_alkhadim"', '"reg_rus_moved"'))
    assert any("reg_rus_alkhadim" in e for e in wt.check(DOC, renamed))
    taken = dict(CAMPAIGN, forces=CAMPAIGN["forces"] + [DOC["forces"][0]])
    assert any("GCO has a force of that name" in e for e in wt.check(DOC, taken))
    assert any("no loadout StrikeJASSM" in e for e in wt.check(DOC, CAMPAIGN, loadouts=lambda uid: {"ASW", "AntiShip"}))


def test_the_copy_in_the_pack_is_the_source():
    assert (PACK / wt.FILE_NAME).read_bytes() == wt.SOURCE.read_bytes()


def test_the_ships_get_their_hulls():
    made = wt.laid_over(CAMPAIGN, DOC)
    mine = {f["name"] for f in DOC["forces"]}
    assert [x for x in hull_name_match.unmatched(made) if x[2] in mine] == []


def test_no_ship_sails_twice():
    named = [n.strip() for f in wt.laid_over(CAMPAIGN, DOC)["forces"] for u in f["units"] if " named " in u for n in u.split(" named ")[1].split(";")]
    mine = {n.strip() for f in DOC["forces"] for u in f["units"] if " named " in u for n in u.split(" named ")[1].split(";")}
    assert {n: named.count(n) for n in mine} == dict.fromkeys(mine, 1)


def test_the_set_up_page_shows_whole_lines():
    # Dynamic Campaign Mod's set-up page does not wrap these and cuts them at
    # its column's edge. In 1.2.15 a line of 76 characters fitted, 89 did not.
    start = DOC["lessons"]["start"]
    lines = start["lines"] + [start["count"].replace("{n}", "Fourteen")]
    assert [x for x in lines if len(x) > 78] == []


def test_the_words_are_our_own():
    # Six words in a row that Dynamic Campaign Mod's tutorial has too may only
    # be a path through its menus or the place of a button.
    def words(text):
        return re.findall(r"[a-z0-9'-]+", text.lower())
    theirs = set()
    block = json.loads(THEIRS.read_text(encoding="utf-8-sig"))
    for key in ("description", "story", "lessons"):
        for _, text in wt.texts(block.get(key, {})):
            w = words(text)
            theirs |= {tuple(w[i:i + 6]) for i in range(len(w) - 5)}
    buttons = re.compile(r"on the left bar|mission escort and cover|escort and cover cover a|and cover cover a (lane|landing)")
    shared = {(where, " ".join(w[i:i + 6])) for where, text in wt.texts(DOC) for w in [words(text)]
              for i in range(len(w) - 5) if tuple(w[i:i + 6]) in theirs}
    assert {x for x in shared if not buttons.search(x[1])} == set()
