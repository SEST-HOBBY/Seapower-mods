# Hull damage

Visible dents and debris show where a ship was hit. A fatal torpedo hit can bend a surface ship and expose the interior. Submarines show local dents only.

## Steps

1. Enable **Hull damage** in AC Pack Settings.
2. For custom visuals, edit `[HullDamage]` in `HullDamage.ini`. Keep the INI beside the DLL.
3. Restart Sea Power and check a fresh mission.

## Common settings

| Setting | What it changes |
|---|---|
| `MissileDamage`, `ShellDamage` | Toggle local dents by source. |
| `MinimumShellCaliberMm` | Minimum shell size for dents. Set to 0 to remove the size filter. |
| `MaxLocalHits` | Limit the number of local deformations. |
| `LocalAnimationSeconds` | Use 0 for instant dents or a positive duration for gradual dents. |
| `UseKeelGroove` | Add a recess at the fracture. The hull stays connected. |
| `UseFlyingDebris` | Master debris switch. Choose whole parts with `UseFlyingSubmodels` or fragments with `UseFlyingFragments`. |

For dimensions, limits and defaults, see the comments in `HullDamage.ini`. If the interior geometry reaches its limit, the tear can appear without rooms behind it.
