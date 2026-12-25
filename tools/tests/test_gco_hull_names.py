"""Named ships of Global Command Operations are hulls the game has, or declared.

Dynamic Campaign Mod logged "campaign.json names 83 ships the game has no hull
of" at every GCO start (play test, 25 Dec 2026): most were the right ship
spelled another way. integration/world-sandbox/hull_name_match.py models the
mod's matching rule and respells them; these tests hold the rule and the file.
"""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "integration" / "world-sandbox"))
import hull_name_match as hnm  # noqa: E402

CAMPAIGN = ROOT / ("integration/world-sandbox/SEST_World_Campaign/dynamic_campaigns/"
                   "sest-world-regions-2028/campaign.json")


def campaign():
    return json.loads(CAMPAIGN.read_text(encoding="utf-8"))


def test_the_mods_own_rule():
    # CampaignDefinition.ShipNamed: whole name, short name, without the last
    # word, without the first word. Nothing looser.
    assert hnm.ship_named("Akizuki DD-115", "Akizuki", "Akizuki DD-115")
    assert hnm.ship_named("Akizuki DD-115", "Akizuki", "akizuki")
    assert hnm.ship_named("CVN-71 Theodore Roosevelt", "Roosevelt", "Theodore Roosevelt")
    assert hnm.ship_named("Gerald R. Ford CVN-78", "Ford", "Gerald R. Ford")
    assert not hnm.ship_named("Akizuki DD-115", "Akizuki", "DD-115 Akizuki")
    assert not hnm.ship_named("Vasily Bykov 368", "Bykov", "Vasily Bykov (368)")


def test_one_ship_written_two_ways():
    assert hnm.same_ship("Kirishima DDG-174", "DDG-174 Kirishima")
    assert hnm.same_ship("Ch\u014dkai DDG-176", "DDG-176 Chokai")
    assert hnm.same_ship("(F33) Nilgiri", "INS Nilgiri")
    assert hnm.same_ship("Warramunga (MH-60R) FFH-152", "Warramunga FFH-152")
    assert hnm.same_ship("Yuan Zheng 64 Hao", "Yuan Zheng 64 Hao (364)")
    assert hnm.same_ship("P42 Rayo", "Rayo (P-42)")
    # Another ship of the class is never the same ship.
    assert not hnm.same_ship("DDG-62 Fitzgerald", "DDG-61 Ramage")
    assert not hnm.same_ship("Yuan Zheng 65 Hao", "Yuan Zheng 64 Hao (364)")
    assert not hnm.same_ship("Natori FFM-9", "FFM-6 Natori")
    assert hnm.same_ship("Natori FFM-9", "FFM-6 Natori", numbers=False)
    assert hnm.near_ship("\u014cmi AOE-426", "AOE-426 Oumi")
    assert not hnm.near_ship("Mash\u016b AOE-425", "AOE-426 Oumi")


def test_hulls_follow_the_service_years():
    # The Nimitz file retires CVN-68 after 2027: in 2028 the mod does not offer it.
    names_2028 = [h[1] for h in hnm.game_hulls("usn_cvn_nimitz_2025", 2028)]
    names_2026 = [h[1] for h in hnm.game_hulls("usn_cvn_nimitz_2025", 2026)]
    assert "CVN-68 Nimitz" in names_2026
    assert "CVN-68 Nimitz" not in names_2028
    assert "CVN-71 Theodore Roosevelt" in names_2028


def test_every_named_ship_is_a_hull_or_declared():
    assert hnm.unmatched(campaign()) == []


def test_stand_ins_are_ships_a_surface_force_names():
    # Dynamic Campaign Mod refuses a campaign whose "standIns" names anything else.
    c = campaign()
    named = set()
    for f in c["forces"]:
        if f.get("type", "Surface") != "Surface":
            continue
        for u in f["units"]:
            m = hnm.SPEC.match(u)
            if m and m.group("names"):
                named.update(f"{m.group('uid')} named {n}" for n in m.group("names").split("; "))
    stand_ins = c.get("standIns", [])
    assert stand_ins and len(stand_ins) == len(set(stand_ins))
    assert set(stand_ins) <= named
    # A declared stand-in really has no hull: declaring a ship the game has
    # would hide a spelling slip.
    year = int(c["start"][:4])
    for entry in stand_ins:
        uid, name = entry.split(" named ", 1)
        assert not any(hnm.ship_named(h[1], h[2], name) for h in hnm.game_hulls(uid, year)), entry


def test_the_pass_changes_nothing_the_second_time():
    c = campaign()
    again, sidecar, report = hnm.apply(json.loads(json.dumps(c)))
    assert again == c
    assert sidecar is None and report["respelled"] == []


def test_the_ships_the_log_named_now_have_their_hulls():
    text = CAMPAIGN.read_text(encoding="utf-8")
    c = campaign()
    units = [u for f in c["forces"] for u in f["units"]]
    assert any(u.startswith("ran_ffh_anzac") and "Warramunga (MH-60R) FFH-152" in u for u in units)
    assert any(u.startswith("ran_ffh_anzac") and "Toowoomba (MH-60R) FFH-156" in u for u in units)
    assert "Warramunga FFH-152\"" not in text
    # Out of service or never in the class file: declared, not renamed.
    assert "usn_cvn_nimitz_2025 named CVN-68 Nimitz" in c["standIns"]
    assert "usn_cg_bunker_hill_vls_2024 named CG-64 Gettysburg" in c["standIns"]
