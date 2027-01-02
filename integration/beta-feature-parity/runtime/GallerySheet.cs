using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SeaPower;
using Path = System.IO.Path;

namespace Sest.RuntimeFixes;

// The player's own loadouts on the gallery's pages and its printed sheet
// (owner, 2 Jan 2027, on the encyclopedia's PDF: "it would be also cool if it
// would incorporate some stuff to do with this custom loadout and encyclopedia
// crossover"). A page in a browser cannot look into the game's folders, so each
// time the gallery is opened from the game, what is saved (OwnAirLoads.cs,
// SavedLoadouts.cs) is written beside the page as my-loadouts.js. Steam does
// not know that file and leaves it alone. Nothing saved and no such file: none
// is made. Whatever goes wrong here, the gallery opens all the same.
internal static class GallerySheet
{
    private static MethodInfo data;

    internal static void Write(string page)
    {
        try
        {
            string file = Path.Combine(Path.GetDirectoryName(page), GallerySheetRules.FileName);
            var entries = Entries();
            string was = File.Exists(file) ? File.ReadAllText(file) : null;
            if (was == null && entries.Count == 0) return;
            string now = GallerySheetRules.Script(entries, OwnAirLoads.AmmoName);
            if (now == was) return;
            File.WriteAllText(file, now);
            Api.Log("gallery: " + entries.Count + " of your own loadouts handed to its page");
        }
        catch (Exception ex) { Api.LogFailure("the gallery opens without your own loadouts", ex); }
    }

    // From the files, so that they are there with either feature switched off.
    private static List<GallerySheetRules.Entry> Entries()
    {
        var entries = new List<GallerySheetRules.Entry>();
        data ??= Api.Method(typeof(IniHandler), "get_Data", typeof(Dictionary<string, Dictionary<string, string>>));
        if (File.Exists(OwnAirLoads.FilePath))
            foreach (var load in OwnAirLoadsRules.Parse(File.ReadAllText(OwnAirLoads.FilePath)))
            {
                if (load.Deleted) continue;
                try
                {
                    var ini = OwnAirLoads.Ini(load.Unit);
                    var entry = ini == null ? null : GallerySheetRules.Aircraft((Dictionary<string, Dictionary<string, string>>)data.Invoke(ini, null), load);
                    if (entry != null) entries.Add(entry);
                }
                catch (Exception ex) { Api.LogFailure("gallery: own loadout " + load.Name + " of " + load.Unit + " left out", ex); }
            }
        if (File.Exists(SavedLoadouts.FilePath))
            foreach (var saved in SavedLoadoutsRules.Parse(File.ReadAllText(SavedLoadouts.FilePath))) entries.Add(GallerySheetRules.Ship(saved));
        return entries;
    }
}
