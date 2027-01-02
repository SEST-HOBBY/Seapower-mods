SEST MENU BACKGROUND

What this folder does: it plays the SEST film behind Sea Power's main menu
in place of the game's own, and shows SEST photographs in place of every
other backdrop picture: loading screens and the backdrops behind the
scenario, campaign and Mod Manager pages. Scenario, campaign and briefing
pictures and maps stay as their authors made them.

  SEST.MenuBackground.dll  the plugin. Keel starts it when the game
                           starts; see SEST-PROFILES.txt at the top of
                           this item.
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

Without Keel the plugin never runs and the menu is the game's own.
If the film cannot be played, the plugin puts the game's own film back.
Source: integration/menu-background/ in github.com/SEST-HOBBY/Seapower-mods

SEST's other plugins share this folder:

  SEST.RuntimeFixes.dll    SEST Runtime 1.39.1. SEST_RUNTIME_README.txt
  SEST_RUNTIME_README.txt  says what it does; sest_runtime.ini turns its
  sest_runtime.ini         corrections off one at a time.
  editor-places            lists of places SEST Runtime shows on the
                           mission editor's map: naval bases, air bases,
                           key cities, straits and other strategic
                           points, and the world's capitals, large
                           cities, ports and major airports (Natural
                           Earth, public domain). A list of your own in
                           that folder is shown too (EditorWorldPlaces
                           in sest_runtime.ini).
  MNO.GroundWar.dll        MNO Ground War 1.1.0: troops by road, rail and
  ground                   air to real places all over the world in Global
                           Command Operations (F11, Orders). The folder
                           holds its roads, places and battalions, made
                           from Natural Earth and OurAirports (public
                           domain). GroundWar=0 in sest_runtime.ini turns
                           it off. It works only beside the
                           SEST.RuntimeFixes.dll it came with.
  SEST.ContactsFix.dll     SEST UI Follow-up 1.6.1. It has MNO's own
                           layout for the Formation Manager. With Contact
                           Log on, that mod's window no longer opens or
                           closes on the time-control keys. The live F11 cost report
                           reuses each mission's price lists instead of
                           rereading them twice a second; Quick Load moves
                           (below). It turns off the [SEST Pictures] log
                           whatever sest_menu.ini says. It rewrites the
                           AIRCRAFT AND UNIT PREPARATION popup as four
                           numbered steps with a Start preparation button.
                           Three parts need Pop-Out Windows and stay
                           off without it: the corrected Contacts pop-out;
                           Group Manager's Enhanced UI / MNO UI /
                           Stock UI switch; and the camera compass, which it moves
                           with the 3D view - to the unit camera on another
                           monitor when that view is detached, or into the
                           3D picture-in-picture over the full-screen map.
                           Popping Contacts, Group Manager or the
                           Coordinated Strike F8 panel out into a desktop
                           window of its own needs Pop-Out Windows 2.0.1
                           to 2.2.0. It writes timing lines to Player.log
                           every 30 seconds. Each bridge checks the author
                           code it touches and stays off on a version MNO
                           has not reviewed.
  SEST.IdentifyDataPaths.dll  SEST Identify Data Paths 1.1.0, the data-path
                           bridge for Identify Expanded.

Quick Load moves to Ctrl+F9 where Contact Log is on. Each time the
game loads its key bindings, a Quick Load key of F9 alone (the game's
default) becomes Ctrl+F9; any other Quick Load key is kept. F9 alone then
no longer quick-loads. It opens Contacts only if you set Contact Log's key
to F9 yourself (ToggleWindow under [Input] in
BepInEx\config\com.seapower.contactlog.cfg). Pressing
Accept in the game's Options saves Ctrl+F9 in the game's controls.ini, and
it stays there after the pack or Contact Log is removed: then set Quick Load
back to F9 in Options if you want it.
Source: integration/beta-feature-parity/ and integration/mno-loader/ in
github.com/SEST-HOBBY/Seapower-mods.
