# Play test: GCO land war with the two land add-ons

Branch `sest-dev/project-thread-2kavl1`, 26 December 2026. Played on 26 December;
the results are in `docs/releases/1.2.9/README.md`. Needed: a build of SEST.RuntimeFixes from this branch, the
GCO folder of this branch (`campaign.json` and the three `land_*.bin` belong
together) and, for part 2, Expanded Ground Forces (3847479552) and the
Construction Extension (3849094699) ticked. Always a NEW campaign: saves of the
old land war keep their old cells.

## 1. The land war alone

1. Start GCO, any Career post. The log says "GCO land war installed" and must not
   say "baked from an older campaign.json" or "GCO land war sides stopped".
2. Open the land map: fronts in Korea, High North, Karelia and Baltic, divisions
   of 17 armies, no division in the sea or on the wrong side.
3. Run two days. The front lines move a little, no country collapses. Note the
   seconds a campaign day takes, against 1.2.8.
4. "Choose nations" with Poland neutral: Poland and the Baltic states are nobody's,
   no division stands there and no front runs through them.
5. "Choose nations" with Norway on Red: Finland is Red too and Karelia is quiet.

## 2. With both add-ons, once as Blue and once as Red

For the update after 1.2.9. Needs the MNO Loader built from this branch as well
as SEST.RuntimeFixes, and Dynamic Campaign Mod 1.0.7. Keel asks its Trust question
for the new MNO Loader once.

Windows first (they failed in the run of 26 December):

- Keel's report: "Construction" is adapted by MNO Loader, on both game versions.
- Left bar: no magenta square; the add-ons' rows have an icon, and a name when the
  bar opens; "Divisions" stands under Fronts. All rows fit at 1920x1080.
- Open and close every Construction window (Installations, Garrison, Power grid,
  Economy ledger, Supply, Trade, Defence rules, Overview, Guide). Each fits the
  screen and scrolls.
- "Divisions" opens "Your divisions", closes it again, and is lit while it is open.
- Base window: Aircraft, Ships, Supply and Overview with Construction's additions.
- Options: the Builder page opens from its tab, scrolls, and goes when another page
  is chosen. "NATO icons" has its note.
- Shipyard: points, text and the Request button are there on every tab; on Ground
  the "Open division manager" button stands under them and works.
- The log has no "left as the add-on makes them".

For the update after 1.2.10 (run outside the game only):

- Shipyard, a division: the card shows Attack, Defense, Armor, Organization, Manpower
  and "Goes to", no ship's speed or guns. The list under it has the fronts, then
  "Nation: ..." rows. A front is marked when pressed and stands in the card's title;
  a nation changes the values and the price, and the division stays selected. Try it
  in Career below fleet level too. Request it: it goes to the chosen front.
- Names: "German", "Russian", "Estonian" divisions, not "West German" or "Russia".
- A new campaign with Construction: no row of "Enemy spotted" messages in the first
  hour. Later ones still come.

Then the war:

1. New Campaign shows the add-ons' options. Leave "pre-generate all" off.
2. The log says "GCO construction sites installed" and "Ground forces: musters at"
   with 20 nations and no "no capital or home yard".
3. The map shows plants, dams and cities, also in Finland, Belarus and Saudi
   Arabia. After the first hour no Turkish dam is called "Captured".
4. Shipyard, "Ground forces": buy one division for the own side. It musters at the
   capital and arrives at the front it was sent to.
5. Build one work (a bunker or radar) near a base; it is finished after its time.
6. "Pre-generate land war" on: works stand along all four fronts, on both sides.
7. After a day the enemy has built something. Seconds a campaign day takes, with
   and without Construction: about twice as long was measured outside the game.
8. Save, load, run on.

Do both parts on the default game version and on the Public Beta. Only after a
pass on both do the two add-ons become Required Items (owner's card, 22 December).
