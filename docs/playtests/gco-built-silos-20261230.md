# Silos built in GCO: what to look at in the game

The Construction Extension's silos and launchers under GCO's nuclear rules (`runtime/BuilderNuclear.cs`). Tested on the
add-on's real code without the game, not run in the game. Use a GCO campaign as Theatre Commander, or a Career of the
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
