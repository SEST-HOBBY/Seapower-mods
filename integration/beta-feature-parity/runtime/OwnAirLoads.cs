using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using SeaPower;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// The player's own aircraft loadouts (owner, 1 Jan 2027, on saved loadouts and
// swapping: "To do this for aircraft, that's what I was meaning"). The game's
// stores editor leaves aircraft out: a hardpoint can only hang what one of the
// loadouts in the aircraft's file names, and 394 of 1,135 aircraft have two or
// fewer. So a loadout made here becomes one more loadout of the aircraft, in
// the game's memory of its file (no file of the game or of a mod is written).
// From there every part of the game and Dynamic Campaign Mod (DCM) has it as
// it has the author's: flight decks, the mission editor, Task Force campaigns,
// GCO's bases and stocks, saves.
//
// What may hang where: OwnAirLoadsRules.cs. The window: OwnAirLoadsView.cs.
// The loads are kept in own-aircraft-loadouts.txt beside MNO's window places.
// A deleted one is only put out of reach (a service year no mission has): a
// save or mission that uses it still finds it, where the game would stop.
// OwnAircraftLoadouts=0 in [Runtime] leaves it all out. Fails closed.
internal static class OwnAirLoads
{
    private const string HarmonyId = "io.github.sest-hobby.own-air-loads";
    private static readonly object gate = new object();
    private static List<OwnAirLoadsRules.Load> loads = new List<OwnAirLoadsRules.Load>();
    private static Dictionary<string, List<OwnAirLoadsRules.Load>> byUnit = new Dictionary<string, List<OwnAirLoadsRules.Load>>(StringComparer.OrdinalIgnoreCase);
    private static MethodInfo getData, getPath;
    private static FieldInfo loadoutCache;
    private static bool broken;     // the file could not be read: it is not written over

    internal static string FilePath => Path.Combine(MnoWindow.Folder, "own-aircraft-loadouts.txt");

    internal static void Start(Assembly game)
    {
        try
        {
            Type ini = typeof(IniHandler);
            getData = Api.Method(ini, "get_Data", typeof(Dictionary<string, Dictionary<string, string>>));
            getPath = Api.Method(ini, "getFilePath", typeof(string));
            loadoutCache = typeof(Utils).GetField("_loadoutCache", Api.All);
            if (!(loadoutCache?.GetValue(null) is IDictionary)) throw new MissingFieldException("SeaPower.Utils", "_loadoutCache");
            Read();
            Api.Postfix(LoadoutMerge.Target(game), typeof(OwnAirLoads), nameof(Opened), HarmonyId);
            Api.Postfix(Api.Method(typeof(Loadout), "get_DisplayName", typeof(string)), typeof(OwnAirLoads), nameof(AfterDisplayName), HarmonyId);
            var converter = Api.Type(game, "SeapowerUI.LoadoutNameConverter").GetMethod("Convert", Api.All);
            if (converter != null) Api.Postfix(converter, typeof(OwnAirLoads), nameof(AfterConvert), HarmonyId);
            Api.Hooks(Api.Method(typeof(LanguageResourceHandler), "getText", typeof(string), typeof(string), typeof(string), typeof(bool), typeof(bool)), typeof(OwnAirLoads), nameof(BeforeText), null, HarmonyId);
            // Aircraft read before this plugin started.
            if (byUnit.Count > 0 && ini.GetField("_cacheWithoutExtension", Api.All)?.GetValue(null) is IDictionary cached)
                foreach (object handler in cached.Values.Cast<object>().ToList()) Opened(handler, true, getPath.Invoke(handler, null) as string);
            LoadoutLists.Aircraft = true;
            Api.Log("own aircraft loadouts installed: " + loads.Count(l => !l.Deleted) + " saved");
        }
        catch (Exception ex) { Api.LogFailure("own aircraft loadouts unavailable", ex); }
    }

    private static void Read()
    {
        try { if (File.Exists(FilePath)) loads = OwnAirLoadsRules.Parse(File.ReadAllText(FilePath)); }
        catch (Exception ex) { broken = true; Api.LogFailure("own aircraft loadouts: the file could not be read and is left as it is", ex); }
        Index();
    }

    private static void Index() =>
        byUnit = loads.GroupBy(l => l.Unit, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

    // Every ini the game opens passes here: out at the first test for nearly all.
    internal static void Opened(object __instance, bool applyModifiers, string ____filePath)
    {
        if (!applyModifiers || byUnit.Count == 0 || __instance == null || !LoadoutMergeRules.IsAircraftFile(____filePath) ||
            !byUnit.TryGetValue(Path.GetFileNameWithoutExtension(____filePath.Replace('\\', '/')), out var mine)) return;
        try
        {
            if (!(getData.Invoke(__instance, null) is Dictionary<string, Dictionary<string, string>> data)) return;
            lock (gate)
                foreach (var load in mine)
                {
                    if (data.TryGetValue("WeaponSystems", out var all) && all.TryGetValue("AvailableLoadouts", out string list) && list.Split(',').Contains(load.Key)) continue;
                    string why = OwnAirLoadsRules.Apply(data, load, out int dropped);
                    if (why != null) Api.Log("own loadout " + load.Name + " of " + load.Unit + " left out: " + why);
                    else if (dropped > 0) Api.Log("own loadout " + load.Name + " of " + load.Unit + ": " + dropped + " places back to " + load.Base + "; the aircraft no longer carries that weapon there");
                }
        }
        catch (Exception ex) { Api.LogFailure("own aircraft loadouts skipped " + ____filePath, ex); }
    }

    // For the campaign's commanders (OwnAirLoadsStaff.cs).
    internal static bool Any => byUnit.Count > 0;
    internal static OwnAirLoadsRules.Load Known(string key) => key == null || !key.StartsWith(OwnAirLoadsRules.KeyStart, StringComparison.Ordinal) ? null : loads.FirstOrDefault(l => l.Key == key);

    private static string NameOf(string key)
    {
        if (key == null || !key.StartsWith(OwnAirLoadsRules.KeyStart, StringComparison.Ordinal)) return null;
        var load = loads.FirstOrDefault(l => l.Key == key);
        return load == null ? null : load.Deleted ? load.Name + " (deleted)" : load.Name;
    }
    internal static void AfterDisplayName(Loadout __instance, ref string __result) { if (NameOf(__instance?.Name) is string name) __result = name; }
    internal static void AfterConvert(object __0, ref object __result) { if (NameOf(__0 as string) is string name) __result = name; }

    // The line of a flight deck's task asks the language file for a loadout's name.
    internal static bool BeforeText(string __0, string __1, ref string __result)
    {
        if (__0 != "LoadoutNames" || !(NameOf(__1) is string name)) return true;
        __result = name;
        return false;
    }

    // ---- for the window

    internal static IniHandler Ini(string unit) => Utils.openIniFile("/aircraft", "/" + unit + ".ini", logErrors: false);
    internal static Dictionary<string, Dictionary<string, string>> Data(IniHandler ini) => (Dictionary<string, Dictionary<string, string>>)getData.Invoke(ini, null);
    internal static List<OwnAirLoadsRules.Load> Of(string unit) => byUnit.TryGetValue(unit, out var mine) ? mine.Where(l => !l.Deleted).ToList() : new List<OwnAirLoadsRules.Load>();

    // A new load or a changed one goes into the file, then the game. Null when
    // done, else why not.
    internal static string Save(OwnAirLoadsRules.Load load)
    {
        if (broken) return "The file of your loadouts could not be read, so nothing is written over it.";
        var ini = Ini(load.Unit);
        if (ini == null) return "The aircraft's file could not be read.";
        lock (gate)
        {
            // A key is the aircraft's for good: the names of two mixed up in DCM's lists help nobody.
            if (string.IsNullOrEmpty(load.Key)) load.Key = OwnAirLoadsRules.KeyFor(load.Name, loads.Select(l => l.Key));
            var next = loads.Where(l => l.Key != load.Key).Concat(new[] { load }).ToList();
            string why = OwnAirLoadsRules.Apply(Data(ini), load, out _);
            if (why != null) return "Not saved: " + why + ".";
            Directory.CreateDirectory(MnoWindow.Folder);
            string temp = FilePath + ".new";
            File.WriteAllText(temp, OwnAirLoadsRules.Encode(next));
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null); else File.Move(temp, FilePath);
            loads = next;
            Index();
        }
        // What the game worked out from the old list.
        ((IDictionary)loadoutCache.GetValue(null)).Clear();
        var sop = Utils.GetSOP("aircraft", load.Unit);
        if (sop?._loadouts != null && Utils.GetLoadouts(ini).TryGetValue(load.Key, out var made)) sop._loadouts[load.Key] = made;
        return null;
    }

    internal static Loadout Fresh(string unit, string key) => Ini(unit) is IniHandler ini && Utils.GetLoadouts(ini).TryGetValue(key, out var made) ? made : null;

    // Into a list on the screen: in its old place, or at the end; out when deleted.
    internal static Loadout Show(IList list, string unit, OwnAirLoadsRules.Load load)
    {
        if (!load.Deleted) return Into(list, load.Key, Fresh(unit, load.Key));
        for (int i = list.Count - 1; i >= 0; i--) if ((list[i] as Loadout)?.Name == load.Key) list.RemoveAt(i);
        return null;
    }

    // A flight deck, in battle or in the mission editor. What is launched is found
    // in the aircraft's own list by the very object that was picked, after the
    // aircraft was taken from its squadron: so the list on the screen is filled
    // again from that list, by the window itself, and never by a second copy.
    // Aircraft waiting to launch know their loadout by its place in the list:
    // nothing is taken out, a deleted one stays there out of reach by its year.
    // False: not such a window.
    internal static bool ShowOnDeck(object model, string unit, OwnAirLoadsRules.Load load, out Loadout made)
    {
        made = null;
        var type = model?.GetType().GetProperty("SelectedAircraftType", Api.All)?.GetValue(model, null) as VehicleTypeOnBoard;
        var fill = model?.GetType().GetMethod("GetAvailableLoadouts", Api.All, null, Type.EmptyTypes, null);
        if (type?._loadouts == null || fill == null || !string.Equals(type._fileName, unit, StringComparison.OrdinalIgnoreCase)) return false;
        made = Into(type._loadouts, load.Key, Fresh(unit, load.Key));
        // How many the deck's stores are good for; 0 until it is asked.
        if (model is FlightDeckViewModel deck) deck.FlightDeck?.UpdateLoadoutsAvailability();
        fill.Invoke(model, null);
        if (load.Deleted) made = null;
        return true;
    }

    internal static Loadout Into(IList list, string key, Loadout made)
    {
        if (made == null) return null;
        for (int i = 0; i < list.Count; i++) if ((list[i] as Loadout)?.Name == key) { list[i] = made; return made; }
        list.Add(made);
        return made;
    }

    // DCM keeps its own list of an aircraft's loadouts for the campaign. The
    // panel's own reader reads the one again, and the new line goes into it.
    internal static bool ShowInCampaign(object panel, string unit, OwnAirLoadsRules.Load load)
    {
        object sim = panel.GetType().GetField("_sim", Api.All)?.GetValue(panel);
        object catalog = sim == null ? null : sim.GetType().GetProperty("Catalog", Api.All)?.GetValue(sim, null) ?? sim.GetType().GetField("Catalog", Api.All)?.GetValue(sim);
        var read = catalog?.GetType().GetMethod("LoadAircraft", Api.All, null, new[] { typeof(string) }, null);
        var known = catalog?.GetType().GetMethod("Aircraft", Api.All, null, new[] { typeof(string) }, null);
        if (read == null || known == null) return false;
        IList Loadouts(object spec) => (IList)(spec.GetType().GetField("Loadouts", Api.All)?.GetValue(spec) ?? spec.GetType().GetProperty("Loadouts", Api.All)?.GetValue(spec, null));
        string Name(object l) => (string)l.GetType().GetField("Name", Api.All).GetValue(l);
        var now = Loadouts(known.Invoke(catalog, new object[] { unit }));
        var made = Loadouts(read.Invoke(catalog, new object[] { unit })).Cast<object>().FirstOrDefault(l => Name(l) == load.Key);
        int at = now.Cast<object>().ToList().FindIndex(l => Name(l) == load.Key);
        if (load.Deleted) made = null;      // stays known to flights that carry it
        else if (made == null) return false;
        else if (at >= 0) now[at] = made; else now.Add(made);
        if (load.Deleted && at >= 0) now[at].GetType().GetField("Year", Api.All)?.SetValue(now[at], OwnAirLoadsRules.Retired);
        if (made != null) panel.GetType().GetField("_loadout", Api.All)?.SetValue(panel, load.Key);
        panel.GetType().GetField("_built", Api.All)?.SetValue(panel, false);
        panel.GetType().GetMethod("Refresh", Api.All, null, Type.EmptyTypes, null)?.Invoke(panel, null);
        return true;
    }

    // ---- words

    internal static string Weapon(IniHandler ini, Dictionary<string, Dictionary<string, string>> data, string system, string what)
    {
        if (string.IsNullOrEmpty(what)) return "Nothing";
        var parts = what.Split('|');
        string file = parts[0];
        if (file.StartsWith("DateBased_", StringComparison.Ordinal)) file = Utils.ResolveDateBasedAmmo(ini, file) is string dated && dated.Length > 0 ? dated : file;
        int count = 1;
        if (parts.Length > 1 && data.TryGetValue(system, out var section) && section.TryGetValue(parts[1].Trim() + "Positions", out string positions)) count = Math.Max(1, positions.Split('|').Length);
        var pod = Utils.openIniFile("/ammunition", "/" + file + ".ini", logErrors: false);
        if (pod != null && pod.readValue("General", "Type", "", performLogging: false).Equals("container", StringComparison.OrdinalIgnoreCase) && pod.readValue("Ammunition", "Ammunition", "", performLogging: false) is string inside && inside.Length > 0)
        {
            count *= Math.Max(1, pod.readValue("Ammunition", "NumberOfAttachments", 1, performLogging: false));
            file = inside;
        }
        string name = AmmoName(file);
        return count > 1 ? count + " x " + name : name;
    }

    internal static string AmmoName(string file) =>
        Singleton<UnitMetadataProvider>.Instance?.AmmunitionData != null && Singleton<UnitMetadataProvider>.Instance.AmmunitionData.TryGetValue(file, out var a) && !string.IsNullOrEmpty(a.DisplayedName) ? a.DisplayedName : file;
}
