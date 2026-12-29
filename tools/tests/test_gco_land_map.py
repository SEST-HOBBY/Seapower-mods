"""Dynamic Campaign Mod's land grid fits the Global Command Operations it ships with.

From MNO 1.2.2 to 1.2.5 the item carried the 1.2.2 grid while bases were added,
and the mod logged "the land cells ... were baked from an older campaign.json"
at every start (play test of 25 December 2026).
"""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration" / "world-sandbox"))
import land_map  # noqa: E402

FOLDERS = [
    ROOT / "integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/sest-world-regions-2028",
    ROOT / "integration/dist/SEST_Integration/dynamic_campaigns/sest-world-regions-2028",
]


def test_the_hash_is_the_mods_own():
    # Values printed by DCM 1.0.6's LandMap.CampaignInputsHash (land-bake --hash)
    # for two published campaign files.
    for release, want in (("1.2.2", "96d69ed91b3dd941"), ("1.2.5", "ec9d527135771cd8")):
        path = ROOT / f"docs/releases/{release}/update/dynamic_campaigns/sest-world-regions-2028/campaign.json"
        assert land_map.inputs_hash(json.loads(path.read_text(encoding="utf-8-sig"))) == want


def test_the_land_grid_fits_the_campaign():
    for folder in FOLDERS:
        assert land_map.check(folder) == [], folder


def test_both_copies_are_the_committed_bake():
    for name in land_map.FILES:
        baked = (land_map.BAKED / "sest-world-regions-2028" / name).read_bytes()
        for folder in FOLDERS:
            assert (folder / name).read_bytes() == baked, (folder, name)


def test_no_coordinate_the_game_reads_differently():
    # The game's Mono turned Kadena's 127.769444 into 127.76944399999999, so its
    # hash was not the baked one (play test of 25 December 2026).
    for folder in FOLDERS:
        text = (folder / "campaign.json").read_text(encoding="utf-8-sig")
        assert "127.769444" not in text, folder


def test_a_changed_border_or_heightmap_is_noticed():
    # Dynamic Campaign Mod compares neither, so nothing in the game would say so.
    cells = (land_map.BAKED / "sest-world-regions-2028" / "land_cells.bin").read_bytes()
    made = land_map.stored(cells)
    assert made["heightmap"] == land_map.HEIGHTMAP
    assert made["borders"] == "dae6413636edc9c0"
    assert len(made["countries"]) == 16
    lands = [row["name"] for row in json.loads(land_map.COUNTRIES.read_text(encoding="utf-8"))["countries"] if "(beyond" not in row["name"]]
    assert land_map.own_countries({"landNations": dict.fromkeys(lands, "blue")})
    assert not land_map.own_countries({"landNations": {"South Korea": "blue", "North Korea": "red"}})
