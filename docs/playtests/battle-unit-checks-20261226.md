# Freezes with many units: play test

What to find out: whether `RangeMemo` keeps the missile range work down through
a whole battle. The version tested in run E below has not been run in the game.

Reported on 26 December 2026 with MNO 1.2.8 on the public beta: a Global
Command Operations battle in the Eastern Mediterranean, 43 contacts rising to
130, S-400 sites in play, 9 to 16 frames a second at 1x.

## Runs so far

The owner's save, 42 units, 1x, no orders given, 26 December 2026. Seconds of
missile range work in each 30 s, from the first window on:

| Run | Build | Range work |
|---|---|---|
| A | `RangeMemo=0` | 4.7, 11.3, 14.2, 13.9 |
| B | like shots share an answer | 1.9, 1.5, 9.0, 10.4, 15.5 |
| D | and 0.25 s near the edge of the range | 1.9, 1.2, 8.4, 9.6, 11.1, 13.3, 9.3, 8.4, 6.4 |

In run D two missiles, `wp_40n6` and `wp_48n6e3`, took about nine tenths of it,
at 25 to 40 ms an answer. Euromod's Expansion Pack (3784474738) gives both one
motor stage, and its Multi-Stage Missiles runs the game's climb search for
staged missiles outside the game's compiled code.

The units' own target checks took 9 to 15 ms in 30 s, so spreading them over the
second was dropped (`SpreadUnitChecks` is gone).

## Run E

The same save, 1x, no orders, at least five minutes, `RangeMemo=1`.

- `missile range work:` in the log, every 30 s: how many answers were asked for,
  reused for like shots, reused for the same target, reused more in full frames,
  the time of the rest, and the worst frame.
- `missile range work by weapon:` the weapons, and who asked for the slow ones.
- `Frame pacing`: frames a second and the longest frame.

- [ ] Range work stays well under run D's in every window.
- [ ] The longest frame is shorter than in run D.
- [ ] Sites, ships and aircraft open fire at about the same range as in run A.
      An answer within 3 per cent of the target's distance is at most 0.25 s old
      (1 s in a full frame), within 10 per cent 1.5 s (6 s), farther off 3 to 6 s
      (8 s). A new target's first answer is worked out, unless a like shot has one
      more than 10 per cent away from the target's distance.
- [ ] A save loads, and a second battle in the same session starts, without a
      "stopped" line from the missile range work.
- [ ] The default game version starts with the line "missile range work: answers"
      or the one that says it is left as the game has it.
