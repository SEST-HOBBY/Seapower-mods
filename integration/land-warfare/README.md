# Land warfare

The land war of Global Command Operations (GCO), each nation's ground forces and
a census of land units. The ground forces are in MNO since 1.2.3. The land war
of `theatres.json` comes with MNO 1.2.9. It ran in Dynamic Campaign Mod's (DCM's)
own campaign simulation ("What was tried" below) and then in the game, see the
play test in `docs/releases/1.2.9/README.md`.

    python3 integration/land-warfare/land_warfare.py check
    python3 integration/land-warfare/land_warfare.py apply CAMPAIGN.json --out NEW.json
    python3 integration/land-warfare/land_warfare.py countries --out COUNTRIES.json
    python3 integration/land-warfare/land_warfare.py census
    python3 integration/land-warfare/land_warfare.py sources

## What is here

| File | What it holds |
| --- | --- |
| `theatres.json` | The land war: 15 countries, 7 fronts, 20 armies, the corps and 158 formations with their garrison towns, reserves, supply and pace. Format `mno-land-theatre/2`. |
| `forces.json` | For 37 nations, the land units that stand for their garrison, air defence and troops, with how close each is to what the nation fields and where that was checked. Format `mno-land-forces/1`. |
| `land_warfare.py` | The checks, the compiler to DCM's campaign keys and to the country list of the land grid, the census and the source look-up. |
| `headless/LandWarRun.cs` | Runs the land war in DCM's own simulation, without the game. |

## The land war

| Front | Countries | From the first day |
| --- | --- | --- |
| Korea | South Korea, North Korea | yes |
| High North | Norway, Sweden, Finland, Russia | yes |
| Karelia | Finland, Russia | yes |
| Baltic | Estonia, Latvia, Lithuania, Poland, Russia, Belarus | yes |
| Taiwan, Hokkaido, Nansei Islands | Taiwan, Japan | when troops land |

DCM opens a front at once where one region holds land of both sides, and one
that lies wholly in one country when an enemy lands there. Finland takes the
side of Norway, the Baltic states that of Poland and Belarus that of Russia:
they have no forces of their own at sea in GCO.

140 of the 158 formations are real ones, each with the English Wikipedia article
and the words in it that support it. The other 18 are marked as stand-ins. The
quality and cohesion of each army, the supply values and the pace of the fronts
are MNO's own judgement. The pace (45 to 240 days for a clearly superior side to
overrun a front or country) is slower than the 30 to 45 days of DCM's campaigns
of 1972 to 1985: at that pace Belarus lost half its land in five days.

**The player's own Red and Blue.** `runtime/WorldSidesRules.cs` gives every
country, corps, formation, reserve and port the side of its nation; a neutral's
are left out, and so are guests on soil that is not their side's (`host`).
`runtime/WorldLand.cs` gives the baked cells the same sides, and nobody marches
through a neutral.

**Ports of its own.** Four fronts had no port of Blue's on their own ground, so
nothing sent by sea reached the armies: a German division for the Baltic landed
at Karlskrona and stayed in Sweden, and Taiwan, Hokkaido and Okinawa lived on 40
to 50 % supply. `harbours` in `theatres.json` adds Gdynia, Su'ao, Hakodate and
Katsuren (JMSDF Okinawa) as small naval bases fed by convoy. They have no ships
or stocks of their own. A campaign already begun gets them when it is loaded
(DCM's `StateFactory.AddMissingBases`).

**What MNO adds to DCM's land war while it runs** (`runtime/WorldLandWar.cs`):
the thirteen named reinforcements (24 divisions) arrive on their days, the player
chooses the next free division, American ones embark at home, and F11 has a Land
war page. See `integration/beta-feature-parity/README.md`.

### What was tried

`headless/LandWarRun.cs` with DCM 1.0.7, the final land grid, the game's own
heightmap and stand-in ships and aircraft, 26 December 2026: the campaign
starts, all 158 formations stand on land of their own side, and the four fronts
are fought. After ten days Finland had lost 57 of its cells of 25 km, Belarus 31
and Russia 47, with no army broken. The start takes as long as before (12 s). A campaign day took 48 s against 42 s, and 33 s with the faster
sea lane look-up of `WorldLand.cs` (`--runtime`), with the same result.
The enemy's landings on Taiwan and Japan have not been seen.

With the four harbours and `WorldLandWar.cs`, 27 December 2026, six days from
Blue and four from Red, same set-up: a German division sent from Wilhelmshaven
was in the line in Latvia a day later; three American ones left Norfolk and
Puget Sound in convoys of five ships and sailed on through a saved game. After five days
Blue held 1,129 cells of the Baltic front against 1,135 before, 368 of Karelia
against 373 and 783 of the High North against 790. Not seen in the game yet.

## With the two land add-ons

Both are other authors' mods on the Workshop. None of their files may be copied
into this repository or into MNO; what is here works with them and does nothing
without them.

**Expanded Ground Forces (3847479552).** The player buys divisions for the
armies of the own side. A nation can raise them when the campaign gives it
division templates, a formation or reserve, and a place to muster: its capital
on the land grid, else its first home yard. All 20 armies of `theatres.json`
have the three, 80 kinds of division for Blue and 20 for Red. Tallinn, Riga and
Vilnius are marked as capitals for this. France and Australia have no troops at
the front on the first day; each has one reserve division, which is what lets
them raise more.

**Construction Extension (3849094699).** It works for both sides without any
file from the campaign. It opens GCO with the real nuclear plants and dams of
the nations on each side (228 and 485), 59 cities and their power grid. Its
"pre-generate land war" adds 117 works along the four fronts, for both sides.
`runtime/WorldSites.cs` puts two things right that come from GCO's own data:

- Finland, Belarus and the Baltic states are on a side in the land war and are
  not among that side's nations, and the game calls Saudi Arabia "Saudi", so
  their real sites were left out. They are placed now, also with the player's
  own Red and Blue, and a neutral's are not.
- A site outside the land grid goes to the holder of the nearest base when its
  own side has none in reach. Two Turkish dams became Russian on the first day.
  A site the campaign opened with now falls only with a base that served it.

`WorldSites=0` under `[Runtime]` leaves both as the add-on has them.

`LandWarRun --ground-forces <folder> --construction <folder>` runs the add-ons'
own code from an installed copy in the simulation. Seen so, from both sides: the
muster places and division kinds above, the starting sites, Red's commander
building bunkers, radars and point defences near its bases, and works changing
hands with the ground. NOT seen: buying a division, the build windows, vehicles
of the military factory and battles over a site, which need the game.

**Dynamic Campaign Mod 1.0.7** (24 December 2026) rebuilt the campaign's windows,
and both add-ons were made for the version before. MNO mends them on the player's
own computer, on both game versions; nothing of either is copied here or changed
on disk, and an updated add-on is left alone. Played on both game versions on
26 December 2026 (`docs/playtests/gco-land-war-20261226.md`, part 2), except the
last two rows, which have only been run outside the game.

| Add-on | What failed on 1.0.7 | What mends it |
|---|---|---|
| Construction 0.9.2 | its nine windows: `StripWindowViewModel` takes two more arguments | MNO Loader, `KeelReview.Construction.cs` |
| | base window: four tab properties have new names | the same |
| | Builder page: options tabs are a `TabStrip`, `Select` and the comment it looked for are gone | the same, with `MNO.Compat.CampaignAddOns` |
| | magenta rows in the left bar: style `StrategyButton` is now `BarRow` | the same |
| Ground Forces 2.7.1 | Request button, points and text gone: its division manager button became the second child of a `Border`, which shows only the last | MNO Runtime, `GroundOrderLine.cs` |
| | "NATO icons" note asks for the style `Hint`, which is gone | the same |
| | no "Your divisions" button: it looks for headings the left bar no longer has | the same, a row under Fronts |
| | a division's card in the Shipyard shows the ship that stands in for it, with no choice of front or nation. The add-on places sixteen hooks in a row and the second one fails: `TypeLine`, `ShipLines`, `RequestName` and `RequestRow` are gone from `ProcurementViewModel` | MNO Runtime, `GroundCard.cs`: the add-on's own hooks where 1.0.7 still has the method; the nations follow the fronts in one list |
| both in GCO | "West German" and "Russia" divisions; 38 "Enemy spotted" messages in the first hour | MNO Runtime, `GroundNames.cs` and `WorldSites.cs` |

The adapter for Construction asks for the add-on's exact file and for a campaign
mod with the members it moves to; otherwise the add-on loads as published.
`GroundForcesWindows=0` under `[Runtime]` leaves Ground Forces' windows as they are.
The log line "Divisions: the strategy strip's WAR group was not found" is Ground
Forces' own and harmless: it looks for the old left bar.
Both are optional in MNO 1.2.10 and Required Items in the update after it
(`REQUIRED-ITEMS.md`).

**Speed.** In the simulation the first campaign day takes about 70 s with
Construction and 30 s without. The time is spent in the add-on's own scouting
and power grid, which grow with the number of sites. "Pre-generate all" makes
about 7,700 sites in GCO and is not advised.

## What changes for a player

Only the `ground` section of the three GCO campaigns: `garrisons`,
`airDefence` and `troops`. In 1.2.2 and 1.2.3, 27 of the 30 blue nations other
than the United States field its M1, Bradley and Vulcan as their troops, and five
of the six red nations other than China field its ZTZ-99A, ZBD-04A, PGZ-09 and HQ-9. With
`forces.json` applied, 33 of the 38 nations change at least one list: Norway
fields Leopard 2A4 and NASAMS, South Korea the K2, North Korea T-55s, BM-21 and
S-200, Iran T-72M1 and S-300PMU2, Indonesia Leopard 2A4, Marder and NASAMS, and
so on. The garrison sizes, the fronts, the purchase list and every other key
are byte for byte those of 1.2.3. The United States, France, the United
Kingdom and New Zealand keep their lists.

Of the 162 entries of 1.2.3, 116 were systems the nation has in service, 19 the
closest type the pack had, and 27 stand-ins where the pack had nothing of
the kind (no Merkava, Ariete, CV90, K21, PzH 2000 or K9). Each 'in service'
entry names an English Wikipedia article and the words in it that support the
entry; `sources` fetches the articles and found all of them on 22 December
2026. That look-up shows the article names the system for that nation. It is
not a count of vehicles and not a second source.

Two effects on play to watch for in the first test: red air defence is weaker
where it becomes historical (North Korea's S-200 and S-75, Vietnam's
S-300PMU1 and Indonesia's NASAMS in place of the HQ-9), and Turkey's S-400
puts a Russian system on the blue side.

Since 26 December 2026 (after 1.2.9) South Korea fields the K2, K21, K200,
K-SAM Chunma, KM-SAM and K239 of the South Korean Land Unit Pack, and Singapore
is listed. The files of 1.2.3 are kept in `docs/releases/1.2.3/forces.json`.
Batteries a player can buy for a base (Typhon, YJ-12, Bastion-P and
others) are in `world-sandbox/coastal_batteries.py`.

Since 2 January 2027 (after 1.2.26) the lists use the units that had joined the
collection and stood idle: K9, PzH 2000, CAESAR, Type 99, 2S19 and Smerch guns
and rockets, CV90s, Type 10 and Type 96, SAMP/T NG, IRIS-T SLM, Type 03, Tien
Kung III, HQ-22 and Buk-M3. France and the United Kingdom are listed now. Of 211
entries 171 are in service, 21 the closest type and 19 stand-ins. Twenty-six
nations sell batteries of their own. How Dynamic Campaign Mod reads the lists, as
the ground war's author found in its code (1.0.7): garrisons are filled from the
front of the list, up to four; air defence takes the first two at a naval or
air base and the first at a port; troops the first two at a naval base and the
first elsewhere. So the order matters and a long list does not help. Garrisons
and air defence are fixed when a campaign starts: a running one keeps its own.

[UNUSED-UNITS.md](UNUSED-UNITS.md) lists the land units that are still used
nowhere, and why. Measure it again with `tools/audit_unit_use.py`.

The missions of the Task Force campaigns were left alone. The ones about a target on
land have their land units already; in the others more would be scenery that
costs frames. Generated forces are at sea and in the air by their rules
(`generated-forces/force-rules.json`).

Every unit comes from the game or from a mod in the published standard list
(`docs/releases/1.2.2/update/LOAD-ORDER.txt`), and every air-defence launcher
that needs an outside radar has that radar in the same list; `check` refuses
the data otherwise. The land grid files of the campaigns are not touched.

## The census

`census` counts the land units of every mission by side and by what they are
(site, air defence, missile, radar, ground). On this branch: 84 missions, 14
with any enemy land unit, three with tanks or other ground units on either
side. 

Why those 70 missions have none: read one by one, their shores are the
player's own (Pakistan's coast in Makran Line, Australia's and New Zealand's
in Southern Reach and Tasman Shield), or there is no shore (the Southern
Ocean, the open Tasman, the Banda Sea), or the mission is a no-fire encounter
that an armed shore battery would break. The missions whose story has an enemy
ashore (Jolo, the Drone Yard, the Aborlan battery, Rig Seventeen, the Open
Door, Second Ring, Ballistic Shield) already place one. So no mission is
changed here.

## What Dynamic Campaign Mod checks about a land grid

`land_cells.bin` carries a hash of the campaign's bounds, `landGridOrigin`,
straits, `landNations`, every base's id, kind and position, and the key cities.
The `ground` section and the divisions are not in it. How the grid is baked, and
when it has to be baked again: `world-sandbox/land-bake/README.md`.

## Layers

The two data files name nothing of Sea Power or Dynamic Campaign Mod except
unit ids. `land_warfare.py` keeps what knows Dynamic Campaign Mod's format in
one part and what knows Sea Power's files in another. A different host reads
the same two files through its own compiler.

Reuse outside MNO: the two formats and the portable part of the tool are
SEST-DEV's own work, all rights reserved (section 1 of this repository's
`LICENSE.md`), so reuse needs SEST-DEV's written permission. The unit ids, the
unit files they point to and the published campaign files belong to the game
and to the Workshop authors and are not reusable outside MNO. Wikipedia text
is not copied here, only article names.

## Tests

`tools/tests/test_land_warfare.py`, `tools/tests/test_gco_land_map.py`, and in the
review suite `WorldLandTests`, `WorldSitesTests` and `WorldSidesTests`.
