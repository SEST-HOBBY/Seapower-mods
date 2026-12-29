# Friendly forces in GCO battles: play test

What to find out: whether friendly forces outside the player's command take
orders in a Global Command Operations battle, and whether those on a planned
task still fight under their own commander. Not run in the game yet.

Reported on 26 December 2026 with MNO 1.2.8: a battle 56 nm from RAF Akrotiri
ended in a defeat through INS Keshet and five F-16C, which the player could
not command.

Outside the game, Dynamic Campaign Mod 1.0.7's own code planned that saved
battle: as it ships, the Haifa harbour group (3 units) and Jester 5 (2) are
allies; with this change all are the player's.

Options > Battles > "Command every ally yourself" must be off, or it hides
the change.

## Runs

1. A Career battle with friendly groups nearby that have no task, such as the
   autosave before the battle off Cyprus. On the Deploy tab they read YOURS.
   In the battle, select one of their ships and one aircraft, give each a
   course and a weapon order, and land the aircraft at its own field.
2. A battle beside a friendly convoy or a planned strike. The Deploy tab
   names it with its task; in the battle it is "Allied forces" and moves by
   itself.
3. Finish run 1, open the battle report, save, load. The groups are back under
   their own commanders on the campaign map.
4. Run 1 again with `WorldBattleCommand=0` in `sest_runtime.ini` and a restart:
   the groups are allies again.

## What to read in Player.log

- `command of friendly forces installed on Dynamic Campaign Mod` once at start.
- `command of friendly forces: X of Y friendly units outside your command are
  yours in this battle; N stay with their commanders: ...` before each battle.
- `command of friendly forces unavailable` means that Dynamic Campaign Mod's
  own rule is in force; the line gives the reason.
