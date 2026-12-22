SEST MENU BACKGROUND

What this folder does: it plays the SEST film behind Sea Power's main menu
in place of the game's own, and shows SEST photographs in place of every
other backdrop picture: loading screens and the backdrops behind the
scenario, campaign and Mod Manager pages. Scenario, campaign and briefing
pictures and maps stay as their authors made them.

  SEST.MenuBackground.dll  the plugin. Anchor Chain (installed by SETUP)
                           starts it when the game starts.
  sest_menu.mp4            the film: eleven MNO Gallery photographs,
                           no text, darkened, looping, no sound.
  sest_menu.ini            Enabled=0 turns it all off; Backdrops=0 puts
                           the game's backdrops back;
                           Pictures=0 turns off the [SEST Pictures] lines
                           it writes to Player.log (SEST UI Follow-up,
                           below, turns them off anyway); TileGuard=0
                           turns off the campaign map's tile guard (below).
  MENU_CREDITS.txt         who took each photograph, and the licence.

It also guards the campaign map: after a mission, drawing a map tile while
the mission is still unloading can fail and bring up the game's error box.
The plugin skips that one tile instead.

Without Anchor Chain the plugin never runs and the menu is the game's own.
If the film cannot be played, the plugin puts the game's own film back.
Source: integration/menu-background/ in github.com/SEST-HOBBY/Seapower-mods

SEST's two other plugins share this folder:

  SEST.RuntimeFixes.dll    SEST Runtime Fixes 1.5.0. SEST_RUNTIME_README.txt
  SEST_RUNTIME_README.txt  says what it does; sest_runtime.ini turns its
  sest_runtime.ini         corrections off one at a time.
  editor-places            lists of places SEST Runtime Fixes shows on the
                           mission editor's map: naval bases, air bases,
                           key cities, straits and other strategic
                           points, and the world's capitals, large
                           cities, ports and major airports (Natural
                           Earth, public domain). A list of your own in
                           that folder is shown too (EditorWorldPlaces
                           in sest_runtime.ini).
  SEST.ContactsFix.dll     SEST UI Follow-up 1.4.6, for players of Contact
                           Log: its window no longer opens or closes on the
                           time-control keys; the live F11 cost report
                           reuses each mission's price lists instead of
                           rereading them twice a second; Quick Load moves
                           (below). It turns off the [SEST Pictures] log
                           whatever sest_menu.ini says. It rewrites the
                           AIRCRAFT AND UNIT PREPARATION popup as four
                           numbered steps with a Start preparation button.
                           Three parts need Pop-Out Windows 1.1.3 and stay
                           off without it: the corrected Contacts pop-out;
                           Group Manager 0.2.17's Stock UI / Enhanced UI
                           switch; and the camera compass, which it moves
                           with the 3D view - to the unit camera on another
                           monitor when that view is detached, or into the
                           3D picture-in-picture over the full-screen map.
                           Popping Contacts or Group Manager out to a
                           second screen needs Pop-Out Windows 1.1.3 and a
                           second monitor. It writes timing lines to
                           Player.log every 30 seconds. It works only
                           beside this exact SEST.RuntimeFixes.dll, Contact
                           Log 1.0.1 and Sea Power 0.8.7 (Build 261021);
                           with anything else it writes one "inactive" line
                           to Player.log and changes nothing.

Quick Load moves to Ctrl+F9 where SEST UI Follow-up is on. Each time the
game loads its key bindings, a Quick Load key of F9 alone (the game's
default) becomes Ctrl+F9; any other Quick Load key is kept. F9 alone then
no longer quick-loads. It opens Contacts only if you set Contact Log's key
to F9 yourself (ToggleWindow under [Input] in
BepInEx\config\com.seapower.contactlog.cfg); SETUP does not. Pressing
Accept in the game's Options saves Ctrl+F9 in the game's controls.ini, and
it stays there after the pack or Contact Log is removed: then set Quick Load
back to F9 in Options if you want it.
Source: integration/runtime-fixes/ and integration/ui-followup/
