MNO GALLERY

The photo gallery of Modern Naval Operations (MNO): the real photographs MNO
uses for its units, with their credits, the units each one pictures in the
game, and an index of the units and weapons in the collection.

HOW TO OPEN IT
1. In Sea Power's Mod Manager, select Modern Naval Operations and press
   Open Folder (or browse to MNO's Workshop folder, 3849057685).
2. Double-click Open MNO Encyclopedia.cmd in the mod root on Windows.
   Alternatively, open the Gallery folder.
3. Double-click gallery.html. It opens in your web browser and works offline.

WHAT THE NUMBERS MEAN
The top of gallery.html counts what this folder holds when the page opens,
so its numbers always match the installed version:
- Real photographs: the photographs in images/, each counted once and
  credited in PHOTO_CREDITS.txt.
- Units shown by a photo of their own type: units whose encyclopedia
  picture is a photograph of that ship, aircraft or vehicle itself, or of
  its exact variant.
- Units shown by a photo of a related class: units that have no photograph
  of their own yet, so their picture shows a sister ship or a related
  variant and says "Class photo". A photograph can picture several units
  (every ship of a class, every variant of an aircraft), so these units
  share photographs; the line under the numbers says how many, and which
  photograph is shared most.
- Unit and weapon records: the entries in the unit index (see below).
The Encyclopedia tab lists every one of those units and shows its picture as
the game draws it.

PRINT A UNIT, OR SAVE IT AS A PDF
In the Compendium, Print / PDF (or Ctrl+P) puts the unit on show on one page,
A4 or US Letter: photograph, figures, sensors, weapons and loadouts. Long lists
are shortened to fit, with a line that says how many are left out. "Loadout on
the PDF" chooses one loadout to be listed in full.

YOUR LOADOUTS
Aircraft loadouts you made and ship loadouts you saved in the game are in the
Your loadouts tab, and can be chosen for the unit's PDF. They come with the
page when you open the gallery from the game (Ctrl+F1 or the MNO Gallery
button); the game then writes them to my-loadouts.js in this folder.

IN THE GAME
The same photographs appear in the game in two places:
- the encyclopedia: each unit in the Encyclopedia tab shows its photograph,
  with the credit on the picture (MNO's ui/profiles folder);
- every MNO mission briefing: a RECOGNITION section at the end of the
  briefing text shows the classes of your own forces and the expected
  opposition, with credits.

WHAT IS IN IT
gallery.html          Photographs, encyclopedia pictures, unit index,
                      collection and systems.
visual_overhaul.html  Flags and loading-screen backgrounds.
PHOTO_CREDITS.txt     Creator, licence, source and changes for every photograph.
VISUAL_CREDITS.txt    The same for the flags and backgrounds.
encyclopedia.js       The units with an encyclopedia photo, and the photograph
                      each one shows.
specs.js              The figures the Compendium, Weapons & Sensors and Weapon
                      Ranges tabs show, read from the unit files the game
                      loads when MNO is built (see THE SPEC SHEET below).
horizon-1920.jpg      The page header backdrop: drawn, not photographed
                      (VISUAL_CREDITS.txt).
data/                 The unit index as spreadsheets (CSV).

THE SPEC SHEET
specs.js is written from the winning copy of every unit, round and sensor
file in the build's load order, MNO's own stat fixes included. Ranges are in
nautical miles and speeds in knots, as the game's files give them (gun
ranges in metres and sensor ranges in kilometres are converted). Weapon
Ranges charts missiles, torpedoes, bombs and rockets only. Select Strategic
/ Ballistic for weapons with a listed range of at least 2,000 nautical miles. Task Force points
come from the campaigns' rosters and GCO points from MNO's GCO campaigns;
where campaigns price a unit differently, the range is shown. Mods you add
yourself are not in it.

THE UNIT INDEX
The Unit index, Collection and Systems tabs and the spreadsheets in data/
were compiled on 5 October 2026 against the 190 Workshop mods the collection
had then, plus MNO. Mods added to the collection since are not indexed yet;
the Encyclopedia tab and the counts at the top are current.

ABOUT THE PHOTOS
Only real photographs are used. No AI imagery. Each photograph keeps its own
licence (public domain, CC0, CC BY, CC BY-SA or OGL); the credits files give
the creator, licence and source page for each one, and they must stay with
the photographs if you pass them on. Photographs supplied by the MNO author
carry the credit the author recorded.

Not every unit has a photograph yet. Many use a photograph of the same
class, an earlier variant or a related system, and each one says which.
