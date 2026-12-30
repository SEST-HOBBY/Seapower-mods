# The clock of slow battles (ClockCatchUp)

On (ClockCatchUp=2) since 1.2.19; measured in the game on 30 December 2026 (below). ClockCatchUp=0 turns it off. In the saved "GCO battle 30 Dec 0214Z (lag)" at normal speed:

1. The log has "clock of slow battles: up to 2 steps a frame at normal speed (ClockCatchUp=2)".
2. Compare frames a second and mission seconds a second with 0 and 2. Before: about 16 frames and 0.53.
   Worked out from the measured times, not run: about 13 frames and 0.87.
3. 10x and pause are the same with both.

## Measured, 30 December 2026 (1.2.19 as published, public beta 261216b)

A fresh game for each run, the saved battle loaded, normal speed, nothing touched; about 50 seconds to settle, then two windows of 48 seconds, read from the mission clock.

| ClockCatchUp | Mission seconds in 48 s | A second |
|---|---|---|
| 0 | 27, 26 | 0.55 |
| 2 | 37, 38 | 0.78 |

The log had the line of step 1 in the run with 2 and "as the game has it (ClockCatchUp=0)" in the other. Frames a second, 10x and pause were not measured.
