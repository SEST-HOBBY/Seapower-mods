using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Sest.RuntimeFixes;

// Continue and Load on the first page of GCO's start window, for every saved
// game of GCO.
//
// "Choose nations" (WorldSideChoice.cs) gives each line-up a campaign id of
// its own, and Dynamic Campaign Mod keeps the saves of each id in a folder of
// its own. GCO's page is opened for GCO's own sides, so its first page said
// "No save of this campaign yet." to a player whose career has other sides,
// until New game and "Your saves: ..." were clicked (seen on 27 December 2026).
//
// - The list the first page asks for (Saves.ListOffFrame, only while that page
//   is being made) also gets the saves in the other line-ups' folders, newest
//   first. Continue takes the newest of all.
// - A save of another line-up than the page's is loaded with the campaign of
//   its own line-up (Saves.LoadUnder), as "Your saves: ..." does.
// - Such a save says whose sides it has, on Continue and in the list.
//
// Nothing is moved or written, and the save window inside a campaign is not
// touched. DCM 1.0.7 and later, with the nation list; WorldAllSaves=0 leaves
// the page as DCM fills it.
internal static class WorldSavedGames
{
    private const string HarmonyId = "io.github.sest-hobby.world-saved-games";
    internal static bool Wanted = true;
    private static bool installed, stopped;
    private static MethodInfo folderOf, listIn, merge;
    private static FieldInfo header, campaignId, savedAt, runSaves;

    // The page's own words follow this.
    internal static bool On => installed && !stopped;

    internal static void Install(Assembly a)
    {
        if (!Wanted || installed || stopped) return;
        try
        {
            Bind(a, out var list, out var load, out var line, out var run);
            Api.Hooks(load, typeof(WorldSavedGames), nameof(BeforeLoad), null, HarmonyId);
            Api.Postfix(list, typeof(WorldSavedGames), nameof(AfterList), HarmonyId);
            Api.Postfix(line, typeof(WorldSavedGames), nameof(AfterContinue), HarmonyId);
            Api.Postfix(run, typeof(WorldSavedGames), nameof(AfterRunName), HarmonyId);
            installed = true;
            Api.Log("GCO saved games: the first page lists the saves of every choice of nations");
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Bind(Assembly a, out MethodInfo list, out MethodInfo load, out MethodInfo line, out MethodInfo run)
    {
        Type definition = a.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true), saves = a.GetType("DynamicCampaignMod.Game.Session.Saves", true),
            entry = a.GetType("DynamicCampaignMod.Core.State.SaveEntry", true), head = a.GetType("DynamicCampaignMod.Core.State.CampaignSave", true).GetNestedType("Header", Api.All),
            names = a.GetType("DynamicCampaignMod.Core.Sim.SaveList", true), group = names.GetNestedType("Run", Api.All), entries = typeof(List<>).MakeGenericType(entry);
        list = Need(saves, "ListOffFrame", typeof(Task<>).MakeGenericType(entries), definition);
        load = Need(saves, "LoadUnder", typeof(bool), entry, definition, typeof(Action<string>));
        line = Need(names, "Continue", typeof(string), head, definition, typeof(DateTime));
        run = Need(names, "RunName", typeof(string), group, definition);
        folderOf = Need(saves, "FolderOf", typeof(string), definition);
        listIn = Need(saves, "ListIn", entries, typeof(string));
        header = Need(entry, "Header", head);
        campaignId = Need(head, "CampaignId", typeof(string));
        savedAt = Need(head, "SavedAt", typeof(DateTime));
        runSaves = Need(group, "Saves", entries);
        merge = typeof(WorldSavedGames).GetMethod(nameof(Merge), Api.All).MakeGenericMethod(entry);
    }

    private static MethodInfo Need(Type type, string name, Type returns, params Type[] takes)
    {
        var m = type.GetMethod(name, Api.All, null, takes, null);
        return m != null && m.IsStatic && m.ReturnType == returns ? m : throw new MissingMethodException("captured " + type.Name + "." + name);
    }

    private static FieldInfo Need(Type type, string name, Type of) =>
        type.GetField(name, Api.All) is FieldInfo f && f.FieldType == of ? f : throw new MissingFieldException("captured " + type.Name + "." + name);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO saved games: the first page lists only the saves of the sides it stands on; the others are under New game, \"Your saves\"", ex);
    }

    private static string IdOf(object head) => head == null ? null : campaignId.GetValue(head) as string;

    // The folders of GCO's other line-ups, and of GCO's own sides, beside this one.
    internal static List<string> Others(string here) =>
        Directory.GetParent(here) is DirectoryInfo root && root.Exists
            ? root.GetDirectories().Where(d => d.Name != System.IO.Path.GetFileName(here) && WorldSideChoice.CanMake(d.Name)).Select(d => d.FullName).ToList()
            : new List<string>();

    internal static void AfterList(object __0, ref object __result)
    {
        if (stopped || !WorldSideChoice.MakingPage(__0)) return;
        try
        {
            WorldSideChoice.Read(__0);
            var others = Others((string)folderOf.Invoke(null, new[] { __0 }));
            if (others.Count > 0) __result = merge.Invoke(null, new[] { __result, others });
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Off the game's thread, as DCM reads its own list. A folder that cannot
    // be read is left out; if DCM's own cannot be read, the page says so.
    private static async Task<List<T>> Merge<T>(Task<List<T>> own, List<string> folders)
    {
        var all = new List<T>(await own.ConfigureAwait(false));
        await Task.Run(() =>
        {
            foreach (string folder in folders)
            {
                try { all.AddRange((List<T>)listIn.Invoke(null, new object[] { folder })); }
                catch (TargetInvocationException ex) { Api.Log("GCO saved games: " + System.IO.Path.GetFileName(folder) + " not listed: " + ex.InnerException?.Message); }
            }
        }).ConfigureAwait(false);
        return all.OrderByDescending(e => header.GetValue(e) is object h ? (DateTime)savedAt.GetValue(h) : DateTime.MinValue).ToList();
    }

    // The page's campaign gives way to the save's own; false when that one
    // cannot be made any more, and the page then says so in DCM's words.
    internal static bool BeforeLoad(object __0, ref object __1, Action<string> __2, ref bool __result)
    {
        string id = null;
        try
        {
            id = IdOf(header.GetValue(__0));
            if (!WorldSideChoice.Another(__1, id)) return true;
            __1 = WorldSideChoice.MakeFor(__1, id);
            return true;
        }
        catch (Exception ex)
        {
            Api.LogFailure("GCO saved games: the sides of " + id + " cannot be made for this save", ex);
            __2?.Invoke("its choice of nations can't be made: " + ex.Message);
            __result = true;
            return false;
        }
    }

    // Without a word before them: the row holds about 65 letters, and only its tooltip has the rest.
    internal static void AfterContinue(object __0, object __1, ref string __result)
    {
        if (Sides(__0, __1) is string sides) __result += " " + sides + ".";
    }

    internal static void AfterRunName(object __0, object __1, ref string __result)
    {
        if (stopped) return;
        try
        {
            object newest = (runSaves.GetValue(__0) as IList)?.Cast<object>().FirstOrDefault();
            if (newest != null && Sides(header.GetValue(newest), __1) is string sides) __result += " · " + sides;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Null for a save with the sides the page stands on, and in a campaign.
    private static string Sides(object head, object definition)
    {
        if (stopped) return null;
        try { return WorldSideChoice.TitleOf(definition, IdOf(head)); }
        catch (Exception ex) { Stop(ex); return null; }
    }
}
