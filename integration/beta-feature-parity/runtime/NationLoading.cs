using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;
using SeaPower;
using Path = System.IO.Path;

namespace Sest.RuntimeFixes;

// Loading screens that follow the player's nation (owner, 31 Dec 2026: "a pack
// for loading screens that will follow the nation selected if you're loading
// into specific campaigns or scenarios related to commanders of specific
// nations", from "what we have already for real live photos").
//
// The game shows one picture per loading screen, drawn at random from every
// ui/backgrounds picture (LoadScreen.ChangeBackground). After that draw, when
// the load is a mission's - a scenario, a mission of any campaign, a Global
// Command Operations battle, a saved game - this reads whose mission it is and
// shows one of that nation's photographs from the MNO Gallery instead
// (Gallery/loading_nations.tsv: the photographs the pack already ships, sorted
// by nation). Going back to the campaign after the mission keeps the nation.
//   * Whose mission: the file's own [Mission] PlayerTaskforce and
//     <side>_Nation; without one the list knows, the nation most of the
//     player's ships and aircraft belong to, by the game's own unit files.
//   * A nation without photographs, the start of the game, the menu, the
//     editor and the encyclopedia keep the game's draw (MNO's general set).
//   * A nation with one or two photographs takes turns with the game's draw.
// Nothing of the game's is replaced: when anything here fails, the picture the
// game drew stays, with one line in the log.
internal static class NationLoading
{
    private const string HarmonyId = "io.github.sest-hobby.nation-loading";
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static Dictionary<string, List<string>> pools;
    private static readonly Dictionary<string, int> last = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, int> shown = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> unitNations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);
    private static readonly Random random = new Random();
    private static string gallery, pending, remembered;
    private static FieldInfo description, cacheKeys;

    internal static void Start(Assembly game, bool enabled, string pack)
    {
        if (!enabled) { Api.Log("Loading screens by nation are off ([Runtime] NationLoadingScreens=0)"); return; }
        try
        {
            gallery = Path.Combine(Path.GetFullPath(pack), "Gallery");
            var all = NationLoadingRules.Parse(File.ReadAllText(Path.Combine(gallery, NationLoadingRules.List)));
            pools = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in all)
            {
                var there = kv.Value.Where(f => File.Exists(Path.Combine(gallery, f))).ToList();
                if (there.Count > 0) pools[kv.Key] = there;
            }
            if (pools.Count == 0) throw new FileNotFoundException("no photograph of " + NationLoadingRules.List + " is in " + gallery);
            Hook(game);
            Api.Log("Loading screens by nation installed: " + pools.Values.Sum(p => p.Count) + " MNO Gallery photographs for " + pools.Count + " nations");
        }
        catch (Exception ex) { pools = null; Api.LogFailure("Loading screens by nation not installed; the game draws its loading pictures as before", ex); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Hook(Assembly game)
    {
        MethodInfo[] at = Find(game);
        Api.Hooks(at[0], typeof(NationLoading), nameof(BeforeLoad), null, HarmonyId);
        Api.Postfix(at[1], typeof(NationLoading), nameof(AfterBackground), HarmonyId);
    }

    // The game's members this stands on, all or none: where a loading screen
    // starts with its steps, where it draws its picture, the picture itself
    // and a step's name. The set of pictures the game forgets after a load is
    // used when it is there (an older build without it keeps the photograph
    // in memory until the game clears its pictures).
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static MethodInfo[] Find(Assembly game)
    {
        Type screen = typeof(LoadScreen);
        MethodInfo starts = screen.GetMethod("ExecuteLoadScreen", All, null, new[] { typeof(List<LoadAction>) }, null) ?? throw new MissingMethodException(screen.FullName, "ExecuteLoadScreen");
        MethodInfo draws = screen.GetMethod("ChangeBackground", All, null, Type.EmptyTypes, null) ?? throw new MissingMethodException(screen.FullName, "ChangeBackground");
        PropertyInfo picture = screen.GetProperty("BackgroundImage", All);
        if (picture == null || !picture.CanWrite || picture.PropertyType != typeof(TextureSource)) throw new MissingMemberException(screen.FullName, "BackgroundImage (a TextureSource that can be set)");
        description = typeof(LoadAction).GetField("description", All);
        if (description == null || description.FieldType != typeof(string)) throw new MissingFieldException(typeof(LoadAction).FullName, "description");
        if (typeof(Globals).GetProperty("currentMissionFilePath", All)?.PropertyType != typeof(string)) throw new MissingMemberException(typeof(Globals).FullName, "currentMissionFilePath");
        cacheKeys = screen.GetField("loadingBackgroundCacheKeys", All);
        if (cacheKeys != null && cacheKeys.FieldType != typeof(HashSet<string>)) cacheKeys = null;
        return new[] { starts, draws };
    }

    // A loading screen starts: what it is for, and so whose pictures it gets.
    internal static void BeforeLoad(List<LoadAction> coroutines)
    {
        pending = null;
        if (pools == null) return;
        try
        {
            var steps = new List<string>();
            if (coroutines != null) foreach (LoadAction step in coroutines) steps.Add(description.GetValue(step) as string);
            switch (NationLoadingRules.KindOf(steps))
            {
                case NationLoadingRules.Kind.Mission: pending = remembered = OfMission(Globals.currentMissionFilePath); break;
                case NationLoadingRules.Kind.Campaign: pending = remembered; break;
                default: remembered = null; break;
            }
        }
        catch (Exception ex) { pending = null; Once("before", "a loading screen keeps the game's picture", ex); }
    }

    // The game has drawn its picture: the nation's own goes in its place.
    internal static void AfterBackground(LoadScreen __instance)
    {
        string nation = pending;
        if (nation == null || pools == null || __instance == null) return;
        try
        {
            if (!pools.TryGetValue(nation, out List<string> pool)) return;
            shown.TryGetValue(nation, out int times);
            shown[nation] = times + 1;
            if (!NationLoadingRules.Shows(pool.Count, times)) return;
            int at = NationLoadingRules.Next(pool.Count, last.TryGetValue(nation, out int before) ? before : -1, random.Next());
            if (at < 0) return;
            string path = Path.GetFullPath(Path.Combine(gallery, pool[at]));
            TextureSource photo = Singleton<ResourceLoader>.Instance.getNoesisTextureSourceResource(path, suppressError: true);
            if (photo == null) { Once("read:" + pool[at], "a photograph could not be read (" + pool[at] + "); the game's picture stays", null); return; }
            last[nation] = at;
            // Forgotten with the game's own loading pictures when the load is over.
            (cacheKeys?.GetValue(__instance) as HashSet<string>)?.Add(NationLoadingRules.CacheKey(path));
            __instance.BackgroundImage = photo;
            Api.Log("Loading screen: " + nation + ", " + pool[at]);
        }
        catch (Exception ex) { Once("after", "a loading screen keeps the game's picture", ex); }
    }

    // Whose mission the file is, as a nation with photographs, or null.
    private static string OfMission(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        if (Path.GetFileNameWithoutExtension(path).Equals("EncyclopediaMission", StringComparison.OrdinalIgnoreCase)) return null;
        var reader = new NationLoadingRules.MissionReader(pools.ContainsKey);
        using (var file = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
        {
            string line;
            while ((line = file.ReadLine()) != null) if (reader.Feed(line)) break;
        }
        reader.End();
        string declared = reader.Declared;
        if (declared != null && pools.ContainsKey(declared)) return Key(declared);
        string most = NationLoadingRules.Majority(reader.Units.Select(u => u.Nation ?? OfUnit(u.Folder, u.Type)), pools.ContainsKey);
        return most == null ? null : Key(most);
    }

    // The nation as the list spells it.
    private static string Key(string nation) => pools.Keys.FirstOrDefault(k => k.Equals(nation, StringComparison.OrdinalIgnoreCase)) ?? nation;

    // A ship's or aircraft's nation by the game's own files (vessels/x_variants.ini,
    // aircraft/x_squadrons.ini, [Default] Nation), as the game reads it.
    private static string OfUnit(string folder, string type)
    {
        string id = folder + "/" + type;
        if (unitNations.TryGetValue(id, out string known)) return known;
        string nation = null;
        try
        {
            IniHandler ini = Utils.openIniFile("/" + folder, "/" + type + (folder == "vessels" ? "_variants.ini" : "_squadrons.ini"), logErrors: false);
            nation = ini?.readValue("Default", "Nation", string.Empty, performLogging: false);
            if (string.IsNullOrWhiteSpace(nation)) nation = null;
        }
        catch (Exception ex) { Once("unit", "a unit's nation could not be read from the game's files", ex); }
        return unitNations[id] = nation;
    }

    private static void Once(string key, string what, Exception ex)
    {
        if (!said.Add(key)) return;
        if (ex == null) Api.Log("Loading screens by nation: " + what);
        else Api.LogFailure("Loading screens by nation: " + what, ex);
    }
}
