# Ending a mission when you choose (Runtime 1.10, MissionEndChoice): PC tests, 18 Dec 2026

Game 0.9.3-261216b (Steam beta), Keel, MNO 1.1.1 from the Workshop with the Runtime
swapped in (all three Keel-flavour DLLs together). Mission: Southern Watch 05 - Weapons Free,
test copy: Trigger8 ("Objective met") fires on Trigger4 so the end point comes at once, and
the Deadline (Trigger2, Time condition) set short. Published 1.1.1 files put back after each
test and the Workshop folder checked against edition-1.1.1-postbake-PC.sha256 (5,601 OK).

## Test 1 (Runtime 1.10.0, 4be32871 + 1.1.1 merge), Deadline 300 s

- Closing the start message fires 'Objective met'. The game's own Outro popup ("Operation
  complete.") shows the objectives (Completed / Completed / In Progress), the MNO note, and
  Continue playing / Exit mission.
- Continue playing keeps the mission running; the shared exit trigger is held
  ("'Mission exit' asked again to end the mission; held").
- The pause menu reads End Mission; it opens the After Action Report with Back enabled, and
  Back returns to the mission.
- After continuing (x10) the player's forces sank the enemy ships: report "Decisive Victory",
  score 605 (Victory and 450 at the end point).
- FOUND: the Deadline (time-bound) re-enabled the held exit trigger after the end point, but
  the trigger had already fired once (_completed), so the mission ran on past its time limit.

## Fix (b3624573)

A held exit trigger that another trigger enabled is re-armed (_completed = false,
Disabled = true), so the next enable fires it and the time limit ends the mission.
Objectives already completed, failed or cancelled at the end point stay so; the verdict
message of a later outcome trigger is left out. MissionEndChoiceTests: 99 checks.

## Test 2 (Runtime 1.10.1 = this branch + combat costs fix, branch v7l8k3), Deadline 1500 s

- Outro popup with the new wording (objectives already decided stay as they are).
- Log: "'Mission exit' waits again until a trigger enables it (a time limit then ends the
  mission)".
- At 1500 s: "'Deadline' would have set the result after the end point; kept result Victory,
  its message left out", "'Deadline' left the objectives already decided as they are",
  "'Mission exit' ends the mission on a time limit (result Victory)".
- After Action Report: Decisive Victory, score 599, Back disabled (the game's own end), the
  open objective "Bring your ship out with anti-ship rounds left" Failed at mission end.
- No exceptions from the Runtime. Pre-existing Keel errors unchanged (CLE / LoadoutManager
  IL compile error on FlightDeck.LoadStateFromFile, XQ58 Drone Control).

## Game fact found on the way (not changed here)

IniHandler.saveFile rewrites a changed key with `line.Replace(oldValue, newValue)` on the
whole line. MissionDebriefViewModel.SaveScenarioScore writes [MissionScore] through it, so a
mission whose file name contains the old score's text gets its key corrupted: with an old
score of 0, "Southern Watch 05 - Weapons Free.ini=0" became
"Southern Watch 6055 - Weapons Free.ini=605", and the scenario list shows High Score 0.
