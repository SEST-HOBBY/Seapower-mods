using System;
using System.IO;
using System.Linq;
using System.Reflection;

// GCO's features bind Dynamic Campaign Mod by a type of DCM's they look for
// in the loaded assemblies (runtime/DcmAttach.Find). A fork of DCM's code
// that keeps its type names can load beside DCM: Pacific 2027 (Workshop
// 3820272150) is published as such a fork and runs with DCM ticked
// (18 Dec 2026). This loads a stand-in fork (an assembly of another name
// that defines every marker type the features look for) first, then the DCM
// image under review, and checks that every feature's lookup waits while
// only the fork is loaded and then takes DCM, never the fork.
//   mono DcmForkTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <stand-in fork dll>
static class DcmForkTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static TextWriter console;
    static StringWriter log;

    // The marker types the GCO features pass to DcmAttach.Find (one each).
    static readonly string[] Markers =
    {
        "DynamicCampaignMod.Core.Sim.Promotions",           // DcmAttach (start chart, restation)
        "DynamicCampaignMod.Game.Session.CampaignSession",  // campaign ice, climate, operations, storms
        "DynamicCampaignMod.UI.Start.StartScreen",          // side choice
        "DynamicCampaignMod.Core.Sim.Admiralty",            // cable tap
        "DynamicCampaignMod.Core.Data.CommanderBook",       // commander book, Russian navy
        "DynamicCampaignMod.Core.Data.CampaignDefinition",  // commanders
    };

    static void Check(bool ok, string why)
    {
        checks++;
        if (!ok)
        {
            Console.SetOut(console);
            Console.WriteLine(log.ToString());
            throw new Exception("FAILED: " + why);
        }
    }

    static Assembly Find(Type attach, string marker)
    {
        var m = attach.GetMethod("Find", All, null, new[] { typeof(string) }, null) ?? throw new MissingMethodException(attach.FullName, "Find");
        try { return (Assembly)m.Invoke(null, new object[] { marker }); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        var attach = rt.GetType("Sest.RuntimeFixes.DcmAttach", true);
        string name = (string)attach.GetField("AssemblyName", All).GetValue(null);
        Check(name == "DynamicCampaignMod", "DCM's assembly name is DynamicCampaignMod, not " + name);

        foreach (var m in Markers) Check(Find(attach, m) == null, "nothing is found before anything carrying " + m + " is loaded");

        var fork = Assembly.LoadFrom(Path.GetFullPath(args[3]));
        Check(fork.GetName().Name != name, "the stand-in fork has a name of its own");
        foreach (var m in Markers)
        {
            Check(fork.GetType(m, false) != null, "the stand-in fork defines " + m);
            Check(Find(attach, m) == null, "with only the fork loaded, " + m + " finds nothing and the features wait");
        }
        Check(log.ToString().Contains("GCO features wait for DynamicCampaignMod"), "the wait is logged");

        var dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Check(dcm.GetName().Name == name, "the image under review is named " + name);
        foreach (var m in Markers)
        {
            if (dcm.GetType(m, false) == null) continue; // a marker this image lacks is the features' own review
            Check(Find(attach, m) == dcm, "with the fork loaded first, " + m + " finds DCM, not the fork");
            Check(Find(attach, m) == dcm, "and again for " + m + " (cached hash)");
        }
        int found = Markers.Count(m => dcm.GetType(m, false) != null);
        Check(found >= 5, "the image carries the features' marker types (" + found + " of " + Markers.Length + ")");
        Check(log.ToString().Contains("2 loaded assemblies carry its types"), "binding beside a fork is logged");
        Check(log.ToString().Split('\n').Count(l => l.Contains("2 loaded assemblies carry its types")) == 1, "the line is written once, not per lookup");

        Console.SetOut(console);
        if (Environment.GetEnvironmentVariable("SEST_DCMFORK_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("DCM beside a fork: " + checks + " checks passed; stand-in fork, no Unity, no PC gameplay claim.");
    }
}
