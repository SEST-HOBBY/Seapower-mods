# SATCOM in Sea Power

SATCOM adds a link status to supported game entries. The stored position can become outdated as a scenario progresses.

## Steps

1. Enable **SATCOM** and restart Sea Power.
2. Check the in-game status panel for `Link to SATCOM` on a configured entry.
3. For custom content, review the separate `[General]` and `[Guidance]` sections below. Restart and use a fresh instance after editing.

```ini
[General]
Retargetable=True

[Guidance]
MidCourseCorrection=4
```

`Retargetable` is optional. Restore the original `MidCourseCorrection` value to undo the change.
