# Missiles in flight on the network

`NetworkGuidance=1` in `sest_runtime.ini` (on by default, both game versions). Code: `integration/beta-feature-parity/runtime/MissileNetwork.cs`, rules and weapon list in `MissileNetworkRules.cs`, test `tests/MissileNetworkTests.cs`.

## What the game already does

Every unit's contacts go into its side's picture once a second, with no limit of distance, and allied sides can share theirs (`TaskforceManager`, `PlottingTable`, `SharedSensorPicture`; the same on 0.9.3-261116 and 0.9.3-261216b). A ship can fire at a surface contact another unit holds. MNO adds nothing there.

A missile in flight does not use that picture. It reckons on from where its target was heading at launch, or its own launcher's radar tells it, and when that link is gone it reckons on from there.

## What MNO adds

A modern missile with a published link in flight is told where its target is every 2 seconds of game time while

- its launcher does not guide it (the launcher's own link goes first, and has the game's ten seconds to come back where the game gives them);
- a ship, aircraft or ground unit of its side with a data link tier of 4 or 5 holds the target live on radar, by eye or on camera;
- one of those is in radio line of sight of the missile, 1.23 x (sqrt(h1) + sqrt(h2)) nm with heights in feet and 100 ft for a ship's aerial. Families marked "satellite" need none.

Otherwise it flies on from the last update. Seekers, decoys, jamming and hit chances are the game's. The target is never changed. All sides follow the same rule. No new data goes into a save.

## Other authors' guidance goes first

- **Euromod's SATCOM** (Euromod - Anchorchain Expansion Pack, 3784474738, on by default) gives a weapon file with `MidCourseCorrection=4` a satellite link of its own: the missile flies to a fixed point, worked out at launch, until the player gives it a new target. MNO leaves every such missile to it, in the final approach too. In MNO's required mods that is, of the weapons below: `usn_rgm-109e`, `usn_rgm-109e5`, `usn_rgm-109e5a`, `usn_rgm-109e5b`, `usn_ugm-109e`, `usn_ugm-109e5`, `usn_ugm-109e5a`, `usn_ugm-109e5b` and `usn_agm-158c-3` (Expansion Pack), `usn_rgm-109m` and `usn_agm-84n` (U.S. Navy 2027 Capabilities), `usn_jsm` and `b-2_lrasm_ER` (F-35C Alt. Loadouts). It is told by the kind of link, not by this list, so an author's later change counts at once. With Euromod's SATCOM switched off the game knows no link 4, and MNO's updates reach these missiles.
- **Euromod's Extended Guidance** reckons for itself where a missile in flight has its target. MNO Loader leaves it out. Where it runs all the same, or any other mod that hooks the same place (`Missile.CalcEstimatedTargetPosition`), MNO's network guidance is off for that session and the log names that mod.
- A launcher's own data link (`MidCourseCorrection` 1 and 3) goes first, as said above.

MNO 1.2.15 did not have the first two rules: there, one of those thirteen missiles could turn towards the target's real place after its seeker had switched on and before it locked.

## The weapons, and where the link is published

Known by the ammunition file's name, so any mod's version of the weapon has it.

| Weapon | Link in flight | Source |
| --- | --- | --- |
| AIM-120D | two-way, third-party targeting | [Army Recognition](https://www.armyrecognition.com/archives/archives-aerospace-defense/defense-news-aerospace-2025/finland-increases-its-air-superiority-potential-with-405-us-made-aim-120d-3-air-to-air-missiles) |
| AIM-260 | two-way, also from other sensors (expected; not official) | [The Defense Post](https://thedefensepost.com/2026/03/31/aim-260-jatm-guide/) |
| SM-6, AIM-174B | engage on remote through CEC; the AIM-174B is the SM-6 launched from the air, its own link is not described | [Raytheon](https://raytheon.mediaroom.com/2016-03-07-SM-6-shatters-engagement-distance-record), [US Navy](https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/4580875/aim-174b-gunslinger-sm-6-air-launched-configuration/) |
| Meteor | two-way, data from third parties | [Saab](https://saab.com/products/meteor) |
| PL-15 | two-way, led by early warning aircraft | [Wikipedia](https://en.wikipedia.org/wiki/PL-15), citing Wood, Yang and Cliff 2020 |
| PL-17 | two-way, forward observer | [GlobalSecurity](https://www.globalsecurity.org/military/world/china/pl-17.htm) |
| Barak 8 | two-way; one ship guided two ships' missiles, 2019 | [Naval Today](https://www.navaltoday.com/?p=47136) |
| Astra | two-way, launch aircraft or AEW&C | [Wikipedia](https://en.wikipedia.org/wiki/Astra_(missile)) |
| 40N6 | with the A-50 (Russian claims, not confirmed) | [EurAsian Times](https://www.eurasiantimes.com/russias-40n6-ultra-long-range-missile-in-combo-with-a50/) |
| LRASM | weapon data link, updates in flight in tests | [Lockheed Martin](https://news.lockheedmartin.com/2013-11-14-Lockheed-Martin-Conducts-Second-Successful-LRASM-Flight-Test) |
| Harpoon Block II+ and II+ ER | network data link, moving ship hit in 2015 | [NAVAIR](https://www.navair.navy.mil/node/23181) |
| JSM | two-way, Link 16, retargeting | [Airforce Technology](https://www.airforce-technology.com/projects/joint-strike-missile-jsm/) |
| JSOW C-1 | Link 16, moving ships | [NAVAIR](https://www.navair.navy.mil/product/jsow) |
| Tomahawk Block IV and V | satellite | [NAVAIR](https://www.navair.navy.mil/product/Tomahawk) |
| YJ-18 | data link, optional | [Wikipedia](https://en.wikipedia.org/wiki/YJ-18) |
| YJ-12, CM-302 | target updated by data link (stated for the CM-302) | [Wikipedia](https://en.wikipedia.org/wiki/YJ-12) |
| YJ-83, C-802A | data link from helicopters and aircraft | [Deagel](https://www.deagel.com/Offensive%20Weapons/YJ-8/a001830) |
| SOM-J | two-way, retargeting | [Global Military](https://www.globalmilitary.net/missiles/som/) |
| Atmaca | KEMENT link with ships, drones and early warning aircraft | [Yüzde 100 Yerli](https://www.yuzde100yerli.com/en/denizden-karaya-taarruz-donemi-atmaca-kara-hedefini-basariyla-vurdu) |
| Type 12, long range version | satellite | [Naval News](https://www.navalnews.com/?p=36567) |
| Otomat Mk2 Block IV | from the ship, or a ship or helicopter working with it | [MBDA data sheet](https://issuu.com/dellvzla/docs/otomat_mk2_s) |
| Teseo Mk2/E | satellite | [EDR](https://www.edrmagazine.eu/mbda-details-the-status-of-the-teseo-mk2-e-programme) |
| Gabriel V, Blue Spear | two-way, beyond line of sight | [Wikipedia](https://en.wikipedia.org/wiki/Gabriel_(missile)) |

Looked for and not found, so these fly as the game has them: RBS15 Mk3 and Mk4, NSM (Block 1A's changes are not public), Exocet MM40 Block 3c, YJ-62, Kalibr, Oniks, Zircon, Kh-35U, R-37M (its launching aircraft only), JASSM-ER. To add one, put its mark in `MissileNetworkRules.Families` and its source here.

## What it changes, as an estimate

Own geometry, not the game: speeds, seeker reach and seeker angle near the values in the files, 4,000 shots each, a 20 knot ship that sails 13.6 nm legs up and down. The figure is how often the ship comes into the seeker's view. With updates it was 100 % in every case.

| Shot | Without updates |
| --- | --- |
| Harpoon Block II+, 80 / 120 nm | 92 / 82 % |
| YJ-18, 200 / 290 nm | 77 / 54 % |
| Maritime Strike Tomahawk, 200 / 400 nm | 65 / 11 % |
| LRASM, 170 / 300 nm | 100 / 97 % |
| AIM-120D, 80 nm, launcher turns away at 25 / 50 % of the flight, target turns | 72 / 90 % |
| SM-6, 150 nm, the same | 63 / 83 % |

A ship that holds its course is found either way.

## Cost

One look every 2 seconds of game time. The test's worst case, 400 units on the network with 300 missiles nobody hears and 60 targets nobody holds, takes about 3.5 ms a look in Mono outside the game, that is under 0.2 % at normal speed. In the game the log line "network guidance: up to ..." gives the time once a minute of a battle with such missiles.

## Limits

- Only units of the missile's own side pass updates on, not an ally's.
- A missile that has started its search pattern is left to it.
- The update carries the target's exact place, without the error a radar would have. The game's own link does the same. The link cannot be jammed.
- The links of the AIM-260 and the 40N6 are reported, not confirmed.
- The missile's card can still say "connection lost": that is the launcher's own link.
