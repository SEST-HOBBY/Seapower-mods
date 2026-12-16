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
    // Global Command Operations and the campaigns built on it (Northern
    // Flank: sest.world_sandbox_2028.northern_flank). The legacy
    // sest.world_sandbox_2028 (no suffix) is not one of them.
    internal const string GcoId = "sest.world_sandbox_2028.regional";
    internal const string GcoFamily = "sest.world_sandbox_2028.";

    internal static bool IsGco(string id) => id != null && id.StartsWith(GcoFamily, StringComparison.Ordinal);

    private sealed class Waiter
    {
        internal string Feature;
        internal Action<Assembly> Bind;
        internal Action<Exception> Fail;
    }

    private static readonly List<Waiter> waiting = new List<Waiter>();
    private static bool hooked;
    private static double nextTry;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // bind runs once, with DCM's assembly; an exception from it goes to fail.
    internal static void When(Assembly native, string feature, Action<Assembly> bind, Action<Exception> fail)
    {
        var w = new Waiter { Feature = feature, Bind = bind, Fail = fail };
        var a = Find();
        if (a != null) { Run(w, a); return; }
        waiting.Add(w);
        if (hooked) return;
        hooked = true;
        AppDomain.CurrentDomain.AssemblyLoad += Loaded;
        Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(DcmAttach), nameof(Poll), "io.github.sest-hobby.dcm-attach.bootstrap");
    }

    private static Assembly Find() =>
        AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetType("DynamicCampaignMod.Core.Sim.Promotions", false) != null);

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
        var ready = waiting.ToList();
        waiting.Clear();
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        foreach (var w in ready) Run(w, a);
    }

    // Null when the loaded DCM image is a reviewed one (data/dcm-images.json).
    internal static string Refusal(Assembly a, string feature)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(BetaAssemblyPolicy.OriginalLocation(a)))
            return DcmImages.Refusal(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(), feature);
    }

    internal static string Version(Assembly a)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(BetaAssemblyPolicy.OriginalLocation(a)))
            return DcmImages.Name(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant());
    }
}
