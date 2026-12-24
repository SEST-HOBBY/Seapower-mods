# LRASM long shot: test scenario

A cut-down copy of the 24 Dec 2026 career battle (battle 2155), kept to the
one shot that failed there: 48 AGM-158C-3 fired from 170 nm at a group of six
Chinese ships that reversed course a few minutes after launch. In the battle
all 48 flew past (see the stat-fix note of 24 Dec in
`integration/stat-fixes/extra-fixes.tsv`). MNO 1.2.5 widened the seeker; this
scenario is the check that the wider seeker finds the group. It has not been
run in the game yet.

## What is in it

- Date, time, sea state, cloud and map centre of the battle.
- The same six ships, in the same places, heading 265 at 18 kn on the same
  13.6 nm patrol track. The lead is 1.2 nm from the western turn point, so the
  group turns to about 083 some four minutes after the start.
- Eight F-15EX (`usaf_f-15ex_SEII`, loadout `AntiShip`, six `dts_agm-158c-3`
  each) at 20,000 ft, 170 nm from the lead ship on bearing 128 to 130, where
  the ships first saw the missiles in the battle.
- One E-3G, radar on, 195 nm out, and `SpottedBy=Taskforce1` on the ships, so
  the ships are on the map from the first second. Neither was in the battle.
- No other units: no escorting aircraft, no allies, no neutral shipping.

## How to run it

1. Copy the folder `MNO Test - LRASM long shot` into the game's
   `user\missions\` folder (or any mod's `missions` folder).
2. Start it from the scenario list. Stay paused.
3. Give the eight F-15EX the six ships as targets, as in the battle (eight
   missiles a ship), and fire everything. Unpause. The flight takes about
   24 minutes of game time.
4. Afterwards copy `Sea Power_Data\Logs\*_sessionEventLog_*.html`.

## What to read in the event log

| | Battle (1.2.4) | Expected with 1.2.5 |
| --- | --- | --- |
| "target lost: yaw-to-aimpoint" lines for `dts_agm-158c-3` | 48 | few or none |
| Seeker locks | 0 | most missiles |
| Hits or interceptions | 0 and 0 | some of each (the ships shoot back) |

The expectation is a calculation, not a result. With no link the missile
flies to where the ship would be had it kept its launch course: after 24
minutes that point is about 12 nm from the ships. The old seeker came on
14 nm from that point with the ships about 57 degrees off the nose, outside
what it can look at. The 1.2.5 seeker comes on at 25 nm with the ships about
27 degrees off the nose and 18 nm away, inside its 45 degrees and 25 nm.

For the old behaviour, run the same scenario with MNO 1.2.4, or with the four
`*agm-158c*_SEST_stat.ini` files moved out of
`SEST_Stat_Fixes\ammunition_overwrite`.
