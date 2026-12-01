SEST MENU BACKGROUND

What this folder does: it plays the SEST film behind Sea Power's main menu
in place of the game's own, and shows SEST photographs in place of every
other backdrop picture: loading screens and the backdrops behind the
scenario, campaign and Mod Manager pages. Scenario, campaign and briefing
pictures and maps stay as their authors made them.

  SEST.MenuBackground.dll  the plugin. The verified existing Anchor Chain
                           profile starts it when the game starts. Use the
                           Companion Kit migration guide for installation.
  sest_menu.mp4            the film: eleven SEST Gallery photographs,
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

The current R16 plugins also share this folder:

  SEST.RuntimeFixes.dll    receipt-matched R16 runtime features. SEST_RUNTIME_README.txt
  SEST_RUNTIME_README.txt  says what it does; sest_runtime.ini turns its
  sest_runtime.ini         corrections off one at a time.
  SEST.ContactsFix.dll     receipt-matched R16 UI features for Contact
                           Log: its window no longer opens or closes on the
                           time-control keys; the live F11 cost report
                           reuses each mission's price lists instead of
                           rereading them twice a second; Quick Load moves
                           (below). It turns off the [SEST Pictures] log
                           whatever sest_menu.ini says. It rewrites the
                           AIRCRAFT AND UNIT PREPARATION popup as four
                           numbered steps with a Start preparation button.
                           Three parts need receipt-matched Pop-Out Windows and stay
                           off without it: the corrected Contacts pop-out;
                           the receipt-matched Group Manager's Stock UI / Enhanced UI
                           switch; and the camera compass, which it moves
                           with the 3D view - to the unit camera on another
                           monitor when that view is detached, or into the
                           3D picture-in-picture over the full-screen map.
                           Popping Contacts, Group Manager or the
                           Coordinated Strike F8 panel out into a desktop
                           window of its own needs receipt-matched Pop-Out
                           Windows 2.0.1. It writes timing lines to
                           Player.log every 30 seconds. It works only
                           beside the exact runtime and external reference
                           files verified by the Companion Kit for Sea Power
                           0.9.3 Build 261130. Each bridge keeps its checks
                           for unknown or unavailable author APIs.
  SEST.IdentifyDataPaths.dll  the current receipt-matched data-path bridge.

Quick Load moves to Ctrl+F9 where SEST UI Follow-up is on. Each time the
game loads its key bindings, a Quick Load key of F9 alone (the game's
default) becomes Ctrl+F9; any other Quick Load key is kept. F9 alone then
no longer quick-loads. It opens Contacts only if you set Contact Log's key
to F9 yourself (ToggleWindow under [Input] in
BepInEx\config\com.seapower.contactlog.cfg); migration preserves that setting. Pressing
Accept in the game's Options saves Ctrl+F9 in the game's controls.ini, and
it stays there after the pack or Contact Log is removed: then set Quick Load
back to F9 in Options if you want it.
Source: integration/beta-feature-parity/ for the current R16 runtime/UI candidate.
