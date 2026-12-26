# Freezes with many units: play test

What to find out: how much of the once-a-second freeze is the units' target
checks and missile range work, and how much `RangeMemo` and `SpreadUnitChecks`
take off.

Run A, 26 December 2026, the owner's save, 42 units, 1x: 864 checks took 9 ms
in 30 s, so the checks themselves cost next to nothing. 1,810 missile range
questions took 14.2 s, about 8 ms each, asked for outside the timed checks.

Reported on 26 December 2026 with MNO 1.2.8 on the public beta: a Global
Command Operations battle in the Eastern Mediterranean, 43 contacts rising to
130, S-400 sites in play. 9 to 16 frames a second at 1x; 10 to 12 steps of 1.5
to 2.8 s in every 30 s, about one per game second.

## Runs

Use a battle with many aircraft and long-range air defence sites, from the same
save each time, at 1x, for three minutes, on the same screen layout.

| Run | `RangeMemo` | `SpreadUnitChecks` |
|---|---|---|
| A, the game's own way | 0 | 0 |
| B | 1 | 0 |
| C, as MNO sets it | 1 | 1 |

Restart the game after changing `sest_runtime.ini`.

## What to read

- `unit target checks:` in the log, every 30 s: time of the checks, the worst
  step, steps over 100 ms, how many range questions were reused, and the time
  spent working out the rest.
- `missile range work by weapon:`, after it: the weapons the time went on, and
  for the slow answers which part of the game asked (two methods, the asker and
  its caller).
- `Stutter cost a frame`: `SeaPower.GameMain.FixedUpdate` and its parts
  (`AI.OnFixedUpdate`, `TaskforceManager.OnFixedUpdate`, the two `JobPerformer`
  lines, `RollingReplayManager.OnFixedStep`, `GameFixedUpdater.fixedUpdate`).
- `Frame pacing`: frames a second and the longest frame.

- [ ] A: the checks' time explains most of `GameMain.FixedUpdate`. If not, the
      cause is another part, and the lines above name it.
- [ ] B and C: less time, more than half of the range questions reused.
- [ ] C: the worst step is a good deal shorter than in B.
- [ ] Ships, sites and aircraft open fire at about the same range as in A.
- [ ] A save loads, and a second battle in the same session starts, without a
      "stopped" line from the unit target checks.
- [ ] The default game version starts with the line "unit target checks" or the
      one that says they are left as the game has them.
