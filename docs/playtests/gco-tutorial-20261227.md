# Play test: the GCO tutorial

Branch `sest-dev/project-thread-8w512h`, 27 December 2026, for MNO 1.2.15. Not
run in the game yet. Needs Dynamic Campaign Mod 1.0.7 and the new
SEST.RuntimeFixes with `sest-tutorial.json` beside GCO's `campaign.json`.

## 1. The first page, two minutes

1. Campaigns, Global Command Operations. Five rows: New game, Continue, Load,
   Tutorial, Briefing. The campaign's name does not touch the first row.
2. Press Tutorial. The start window opens with "Learn the world war" and the list
   of 14 lessons. Back leads to GCO's own first page, not to the campaign menu.
3. Your own careers are still under Continue and Load of GCO's page.

`Player.log`: "GCO tutorial installed: a row on the first page of Global Command
Operations (GCO)", then "GCO tutorial: start window opened as
sest.world_sandbox_2028.tutorial".

## 2. The lessons, about an hour and a half

Start it and do what the card at the bottom right says. Look at these on the way:

- Every task is ticked soon after you did it. A task that stays open although you
  did it is a fault: note its words.
- Lesson 1, zoomed out to the globe: Souda Bay keeps its symbol, name and orange
  brackets (new on 30 December, with the next three points).
- Lesson 3: BASES in the bottom bar is orange. Press it, click Souda Bay at the top
  of the list: its window opens, the task is ticked, and with the window closed the
  map shows Crete from near enough to see the harbour.
- BASES, type "lask", press Enter: Lask in Poland opens. While you type, the letters
  do not move the map and Space does not start the clock.
- Close it, click a base on the map once, wait, click it again: it opens. A quick
  double-click still does too.
- Lesson 4: the WEATHER window, then the Arctic on the map (60 degrees north).
- Lesson 5: the P-8A finds two missile boats south-east of Crete.
- Lesson 6: PLAY BATTLE. The two destroyers against two Tarantul boats should be a
  battle a beginner wins. After it the campaign's clock is later by the battle's
  length.
- Lesson 7: F11, Combat Costs and Overview tick their tasks.
- Lesson 9: the card waits until the missiles have landed. "RUNWAY OUT" stands at
  Al-Khadim if enough of them got through.
- Lesson 10 is the one to watch. How strong Tobruk's defenders are against one
  landing ship and two destroyers was not measured with the game's own units. If
  the landing is called off almost every time, say so: one more ship in
  `sest-tutorial.json` is a small change.
- Lesson 13 names the cheapest ship and its price.

## 3. After the last lesson

Press Free play. The enemy starts to act, FAST-FORWARD works, and every order is
open. Save, leave and come back: Tutorial, then Continue, has the save. GCO's own
Continue still has your career.
