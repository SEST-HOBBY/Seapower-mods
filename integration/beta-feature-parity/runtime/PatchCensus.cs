using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Sest.RuntimeFixes;

// Which mods change which game methods, as Harmony itself records it: the
// runtime side of MNO's compatibility audit (integration/compat-scan reads the
// DLLs before anyone plays; this sees every patch actually applied, the
// manual Harmony.Patch calls and deferred patches included).
//
// Once per session, 20 s of real time after the first mission has loaded
// (every mod has patched by then; DCM's deferred patches run at its first
// campaign screen), it writes LocalLow\Triassic Games\Sea Power\SEST\
// patch-census.txt: every patched game method with each prefix, postfix,
// transpiler, finalizer and IL manipulator, its Harmony owner id, priority
// and the assembly the patch lives in; then the methods two or more owners
// share, marked where a prefix returns bool (under HarmonyX every prefix
// still runs, but only the original is skipped, so a skipping prefix that runs
// first replaces the method for every later prefix's assumptions) or where
// two transpilers rewrite the same IL. One log line sums it up and names the
// shared methods MNO's own patches are among.
// [Runtime] PatchCensus=0 leaves it out. Reads only; never throws.
internal static class PatchCensus
{
    private const string HarmonyId = "io.github.sest-hobby.patch-census";
    private static bool installed, done;
    private static MethodInfo sceneExists, sceneInstance, loadingDone;
    private static double due = double.NaN;
    private static string path;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal sealed class Entry
    {
        internal string Method, Kind, Owner, Assembly;
        // Where the patch method's assembly was loaded from ("" for one loaded from bytes).
        internal string Location = "";
        internal int Priority;
        internal bool Skips;
    }

    internal static void Start(Assembly game, string folder)
    {
        try
        {
            path = Path.Combine(folder, "patch-census.txt");
            var scene = Api.Type(game, "SeaPower.SceneCreator");
            var s = Api.Type(game, "SeaPower.Singleton`1").MakeGenericType(scene);
            sceneExists = Api.Method(s, "InstanceExists", typeof(bool), typeof(bool));
            sceneInstance = Api.Method(s, "get_Instance", scene);
            loadingDone = Api.Method(scene, "get_IsLoadingDone", typeof(bool));
            Api.Postfix(Api.Method(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void)), typeof(PatchCensus), nameof(Tick), HarmonyId);
            installed = true;
        }
        catch (Exception e) { done = true; Api.LogFailure("patch census not installed", e); }
    }

    internal static void Tick()
    {
        if (!installed || done) return;
        try
        {
            if (double.IsNaN(due))
            {
                if (!(bool)sceneExists.Invoke(null, new object[] { false }) || !(bool)loadingDone.Invoke(sceneInstance.Invoke(null, null), null)) return;
                due = Now + 20;
                return;
            }
            if (Now < due) return;
            done = true;
            var entries = Collect();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Report(entries, out string summary), new UTF8Encoding(false));
            Api.Log("patch census: " + summary + "; " + path);
        }
        catch (Exception e) { done = true; Api.LogFailure("patch census skipped", e); }
    }

    // Every applied patch, through HarmonyLib.Harmony.GetAllPatchedMethods and GetPatchInfo.
    internal static List<Entry> Collect()
    {
        var harmony = Api.FindType("HarmonyLib.Harmony");
        var all = harmony.GetMethod("GetAllPatchedMethods", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null)
                  ?? throw new MissingMethodException("Harmony.GetAllPatchedMethods");
        var info = harmony.GetMethod("GetPatchInfo", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(MethodBase) }, null)
                   ?? throw new MissingMethodException("Harmony.GetPatchInfo");
        var list = new List<Entry>();
        foreach (MethodBase m in (IEnumerable)all.Invoke(null, null))
        {
            object patches = info.Invoke(null, new object[] { m });
            if (patches == null) continue;
            string name = (m.DeclaringType?.FullName ?? "?") + "::" + m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")";
            foreach (var (kind, word) in new[] { ("Prefixes", "prefix"), ("Postfixes", "postfix"), ("Transpilers", "transpiler"), ("Finalizers", "finalizer"), ("ILManipulators", "ilmanipulator") })
            {
                var member = (MemberInfo)patches.GetType().GetField(kind) ?? patches.GetType().GetProperty(kind);
                object value = member is FieldInfo f ? f.GetValue(patches) : (member as PropertyInfo)?.GetValue(patches, null);
                if (!(value is IEnumerable items)) continue;
                foreach (object p in items)
                {
                    var t = p.GetType();
                    var pm = t.GetProperty("PatchMethod")?.GetValue(p, null) as MethodInfo;
                    list.Add(new Entry
                    {
                        Method = name,
                        Kind = word,
                        Owner = t.GetField("owner")?.GetValue(p) as string ?? "?",
                        Priority = t.GetField("priority")?.GetValue(p) is int pr ? pr : 400,
                        Assembly = pm?.DeclaringType?.Assembly.GetName().Name ?? "?",
                        Location = LocationOf(pm?.DeclaringType?.Assembly),
                        Skips = kind == "Prefixes" && pm != null && pm.ReturnType == typeof(bool),
                    });
                }
            }
        }
        return list;
    }

    internal static string LocationOf(Assembly assembly)
    {
        try { return assembly?.Location ?? ""; }
        catch (NotSupportedException) { return ""; }
    }

    internal static bool Ours(Entry e) => e.Owner.StartsWith("io.github.sest-hobby", StringComparison.Ordinal) || e.Assembly.StartsWith("SEST.", StringComparison.Ordinal);

    // The text file and a one-line summary (pure; tested).
    internal static string Report(List<Entry> entries, out string summary)
    {
        var sb = new StringBuilder();
        var byMethod = entries.GroupBy(e => e.Method).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        var shared = byMethod.Where(g => g.Select(e => e.Assembly).Distinct().Count() > 1).ToList();
        var risky = shared.Where(g => g.Any(e => e.Skips) || g.Count(e => e.Kind == "transpiler") > 1).ToList();
        var oursShared = shared.Where(g => g.Any(Ours) && g.Any(e => !Ours(e))).ToList();
        sb.AppendLine("MNO patch census, " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture));
        sb.AppendLine(byMethod.Count + " patched methods, " + entries.Count + " patches, from " + entries.Select(e => e.Assembly).Distinct().Count() + " assemblies.");
        sb.AppendLine();
        sb.AppendLine("== Methods two or more mods patch (" + shared.Count + "; " + risky.Count + " with a bool prefix or two transpilers) ==");
        foreach (var g in shared)
        {
            bool r = risky.Contains(g);
            sb.AppendLine((r ? "! " : "  ") + g.Key);
            foreach (var e in g.OrderBy(e => e.Kind, StringComparer.Ordinal).ThenByDescending(e => e.Priority))
                sb.AppendLine("      " + e.Kind + (e.Skips ? " (bool)" : "") + " priority " + e.Priority + "  " + e.Assembly + "  [" + e.Owner + "]");
        }
        // P-7 (compatibility review G1): every Dynamic Campaign Mod method that two
        // or more assemblies patch, MNO's own patches marked, so a profile with
        // DCM Expanded Ground Forces or Construction Extension (G2) shows where
        // an add-on and MNO meet on DCM's code.
        var dcm = DcmTargetConflicts(entries);
        sb.AppendLine();
        sb.AppendLine("== DCM-target conflicts: Dynamic Campaign Mod methods two or more assemblies patch (" + dcm.Count + "; " + dcm.Count(g => g.Any(Ours)) + " with MNO's own; * = MNO patches it) ==");
        foreach (var g in dcm)
        {
            sb.AppendLine((g.Any(Ours) ? "* " : "  ") + g.Key);
            foreach (var e in g.OrderBy(e => e.Kind, StringComparer.Ordinal).ThenByDescending(e => e.Priority))
                sb.AppendLine("      " + (Ours(e) ? "MNO " : "    ") + e.Kind + (e.Skips ? " (bool)" : "") + " priority " + e.Priority + "  " + e.Assembly + "  [" + e.Owner + "]");
        }
        sb.AppendLine();
        sb.AppendLine("== Every patch, by method ==");
        foreach (var g in byMethod)
        {
            sb.AppendLine(g.Key);
            foreach (var e in g) sb.AppendLine("      " + e.Kind + (e.Skips ? " (bool)" : "") + " " + e.Priority + "  " + e.Assembly + "  [" + e.Owner + "]");
        }
        summary = byMethod.Count + " patched methods, " + shared.Count + " shared by two or more mods, " + risky.Count + " of them with a bool prefix or two transpilers" +
                  (oursShared.Count == 0 ? "; MNO shares none" : "; MNO shares " + oursShared.Count + ": " + string.Join(", ", oursShared.Take(8).Select(g => g.Key.Split('(')[0])) + (oursShared.Count > 8 ? ", ..." : "")) +
                  "; DCM-target conflicts " + dcm.Count;
        return sb.ToString();
    }

    // The Dynamic Campaign Mod methods (declared in its namespace) that two or
    // more assemblies patch, by method name.
    internal static List<IGrouping<string, Entry>> DcmTargetConflicts(List<Entry> entries) =>
        entries.Where(e => e.Method != null && e.Method.StartsWith("DynamicCampaignMod.", StringComparison.Ordinal)).GroupBy(e => e.Method)
            .Where(g => g.Select(e => e.Assembly).Distinct().Count() > 1).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
}
