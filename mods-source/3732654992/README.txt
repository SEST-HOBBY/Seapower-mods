REDFOR Main Menu
================

Replaces the Sea Power main menu background video with the REDFOR MOD artwork.

Requirements
- BepInEx + Anchor Chain (Steam Workshop 3380210757), ticked in the Mod Manager.

Install
1. Put this "REDFOR Main Menu" folder in:
   Sea Power\Sea Power_Data\StreamingAssets\
2. Start the game, open MOD MANAGER, tick "REDFOR Main Menu", and restart the game.
   (Anchor Chain only loads code from ticked mods, and only at startup.)

Customise
- Swap main_menu_background.jpg for any PNG or JPG (keep the name, or change Image= in settings.ini).
- settings.ini: Align=Right/Center/Left/Fill, Backdrop=true/false, BackdropBrightness=0..1.

How it works
The main menu video is built into the game files, so a plain file swap can't change it.
RedforMenuBackground.dll waits for the main menu, stops the video, and puts the picture in its place.
The menu buttons, tips and logos stay on top as usual.

Troubleshooting
Look for "REDFOR Menu Background" lines in Sea Power\BepInEx\LogOutput.log.

Files
- RedforMenuBackground.dll   the plugin
- main_menu_background.jpg   the picture
- settings.ini               options
- _info.ini                  mod name for the Mod Manager
- source\                    code and build.ps1 (only needed to change the plugin; no SDK required)
