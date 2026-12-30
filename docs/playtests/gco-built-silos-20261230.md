# Silos built in GCO: what to look at in the game

The Construction Extension's silos and launchers under GCO's nuclear rules (`runtime/BuilderNuclear.cs`). Tested on the
add-on's real code without the game, and run in the game on 30 December 2026 (beta 261216b): see the end. Use a GCO campaign as Theatre Commander, or a Career of the
rank that may order the first use, with "Strategic warfare" and "Nuclear warfare" both on in the add-on's options.

1. Log: "GCO nuclear rules cover the Construction Extension's silos and launchers" once a GCO campaign is open.
2. Build an ICBM silo and open its window: it says "Nuclear weapons are locked (F11, Nuclear)" and has no NUCLEAR or
   MIRV button. F11, Nuclear has the line on built silos.
3. Release (F11, Nuclear, in a Career; or war will at 30 % or less). The buttons appear.
4. Fire at an enemy base. On arrival: one message "Our nuclear strike on ... it got through", the base's runway out for
   720 hours, one use in F11, war will down once by 40 for the enemy and by 60 for us at the first use.
5. The enemy answers about three hours later, once, and does not go on every day.
6. Fire one with several warheads: one use in F11, not one for each warhead.
7. The fallout on the map is the add-on's, as in other campaigns.
8. `WorldBuilderNuclear=0`, or another campaign: the add-on's own rules again.

## Seen in the game, 30 December 2026

A new GCO campaign as Theatre Commander, both options on, the add-on's instant building on, one ICBM silo in Poland.
Our war will was set to 250 of 1,000 in that campaign's own save, to have the release.

- 1 passes. 2 passes: the silo's window says "Nuclear weapons are locked (F11, Nuclear)" and has neither button; F11 has the line.
- 3 passes: the release came with the first hour, NUCLEAR and MIRV appear, the missile can be chosen before that.
- 4 and 6 pass: three warheads on Shaykovka, one message "it got through. Expect an answer in kind.", runway out for 720 hours,
  war will 1,000 to 960 for the enemy and 250 to 190 for us, nothing more for the second and third warhead.
- 5 passes: one missile on Kure 3 to 4 hours later, war will 190 to 150. That the enemy does not go on every day was not waited for.
- The add-on's own launch question still says "we lose 5 per warhead", which is not taken in GCO.
- 7 and 8 were not looked at.
