using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using AnchorChain;

namespace Sest.RuntimeFixes;

// Shared by the GCO Career features added on 16 Dec 2026 (WorldStartChart,
// WorldRestation): each binds Dynamic Campaign Mod when its assembly is
// there, as WorldSideChoice does on its own: at once if DCM is loaded, else
// when its assembly loads, with GameMain.Update every 2 s as the fallback.
// One bootstrap postfix serves every feature waiting here.
internal static class DcmAttach
{
    // Global Command Operations and the campaigns cut from it (Northern Flank,
    // Northern Sea Route): the one list in GcoCampaigns.cs. The legacy World
    // Sandbox draft is not one of them.
    internal static bool IsGco(string id) => GcoCampaigns.Is(id);

    private sealed class Waiter
    {
        internal string Feature;
        internal Action<Assembly> Bind;
        internal Action<Exception> Fail;
        internal bool MainThread;
    }

    private static readonly List<Waiter> waiting = new List<Waiter>();
    private static bool hooked;
    private static double nextTry;
    private static int mainThread;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // bind runs once, with DCM's assembly; an exception from it goes to fail.
    // onMainThread: a feature that hooks StartScreen.Show. Compiling it runs
    // StartPainter's static constructor from DCM 1.0.7, which asks Unity for
    // the game's folder, so it waits for the thread When was called on.
    internal static void When(Assembly native, string feature, Action<Assembly> bind, Action<Exception> fail, bool onMainThread = false)
    {
        mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
        var w = new Waiter { Feature = feature, Bind = bind, Fail = fail, MainThread = onMainThread };
        var a = Find();
        if (a != null) { Run(w, a); return; }
        waiting.Add(w);
        if (hooked) return;
        hooked = true;
        AppDomain.CurrentDomain.AssemblyLoad += Loaded;
        Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(DcmAttach), nameof(Poll), "io.github.sest-hobby.dcm-attach.bootstrap");
    }

    private static Assembly Find() => Find("DynamicCampaignMod.Core.Sim.Promotions");

    // Dynamic Campaign Mod's own assembly, or null while it is not loaded. A
    // fork of DCM that keeps DCM's type names can load beside it: Pacific 2027
    // (Workshop 3820272150) is published as a fork of DCM's code that runs with
    // DCM ticked (18 Dec 2026). The first assembly that carries the marker
    // type could be the fork, whose image no GCO feature was reviewed against,
    // which would switch every GCO feature off with DCM itself installed. So:
    // a reviewed image (data/dcm-images.json) first, else the assembly named
    // as DCM's is; an assembly of another name alone is a fork loaded ahead of
    // DCM, and the features wait for DCM. With DCM alone this is the first
    // match, as before.
    internal const string AssemblyName = "DynamicCampaignMod";

    internal static Assembly Find(string marker)
    {
        var candidates = new List<Assembly>();
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t;
            try { t = a.GetType(marker, false); }
            catch { continue; }
            if (t != null) candidates.Add(a);
        }
        if (candidates.Count == 0) return null;
        if (candidates.Count == 1 && candidates[0].GetName().Name == AssemblyName) return candidates[0];
        Assembly pick = candidates.FirstOrDefault(a => DcmImages.IsReviewed(Sha(a)))
            ?? candidates.FirstOrDefault(a => a.GetName().Name == AssemblyName);
        string seen = string.Join(", ", candidates.Select(a => a.GetName().Name + " " + DcmImages.Name(Sha(a))));
        if (told.Add(seen + "|" + (pick?.FullName ?? "")))
            Api.Log(pick == null
                ? "Dynamic Campaign Mod: only " + seen + " carries its types so far; GCO features wait for " + AssemblyName
                : "Dynamic Campaign Mod: " + candidates.Count + " loaded assemblies carry its types (" + seen + "); GCO binds "
                  + pick.GetName().Name + " " + DcmImages.Name(Sha(pick)));
        return pick;
    }

    private static readonly Dictionary<Assembly, string> shas = new Dictionary<Assembly, string>();
    private static readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);

    // SHA-256 of the assembly's file as published; empty when it has none.
    internal static string Sha(Assembly a)
    {
        if (shas.TryGetValue(a, out var known)) return known;
        string sha = "";
        try
        {
            string path = BetaAssemblyPolicy.OriginalLocation(a);
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                sha = Api.FileSha256Hex(path);
        }
        catch { sha = ""; }
        shas[a] = sha;
        return sha;
    }

    private static void Run(Waiter w, Assembly a)
    {
        try { w.Bind(a); }
        catch (Exception ex) { w.Fail(ex); }
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        if (waiting.Count > 0 && args.LoadedAssembly.GetType("DynamicCampaignMod.Core.Sim.Promotions", false) != null) { nextTry = 0; Poll(); }
    }

    internal static void Poll()
    {
        if (waiting.Count == 0 || Now < nextTry) return;
        nextTry = Now + 2;
        Assembly a;
        try { a = Find(); }
        catch (Exception ex) { foreach (var w in waiting) w.Fail(ex); waiting.Clear(); return; }
        if (a == null) return;
        bool main = System.Threading.Thread.CurrentThread.ManagedThreadId == mainThread;
        var ready = waiting.Where(w => main || !w.MainThread).ToList();
        waiting.RemoveAll(ready.Contains);
        if (waiting.Count == 0) AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        foreach (var w in ready) Run(w, a);
    }

    // Null when the feature may run on the loaded DCM image: a reviewed one
    // (data/dcm-images.json), or a newer one that still fits the feature
    // (DcmFit.cs, data/dcm-contracts.json). Every GCO feature asks here.
    internal static string Refusal(Assembly a, string feature)
    {
        string path = BetaAssemblyPolicy.OriginalLocation(a);
        return DcmFit.Refusal(path, Api.FileSha256Hex(path), feature);
    }

    internal static string Version(Assembly a)
    {
        return DcmImages.Name(Api.FileSha256Hex(BetaAssemblyPolicy.OriginalLocation(a)));
    }
}
