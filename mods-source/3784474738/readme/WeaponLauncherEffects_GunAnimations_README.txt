Gun and CIWS animations

Launcher effects plays existing model animations for opening, closing and reloading. Extended Guidance is optional.

Steps

1. Enable Launcher effects. Open the unit INI or its override.
2. Add the animation keys to an existing [WeaponSystemN] of type Gun or CIWS. Replace the names with your clips.
3. Restart and check that each clip finishes in the correct pose.

[WeaponSystem5]
Type=Gun
SystemName=YourGun
OpenSystemAnimation=Gun_Open
CloseSystemAnimation=Gun_Close
LoadAmmunitionAnimation=Gun_Reload

Use finite transform sequences with valid objects. Avoid loops, spawn callbacks and competing recoil or aiming tracks. The opening clip must finish before firing. Closing waits for the idle rest pose. Without a closing clip the model stays open. Reload plays once per magazine and follows the game timer.
