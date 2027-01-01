using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

// A citation opened from Dynamic Campaign Mod's Service Record comes up over
// it (CitationFront.cs): the rule for its place among the windows, the members
// of Dynamic Campaign Mod it stands on, that the button, the ribbons and the
// service log all open citations the way it follows, and the hook itself on
// Dynamic Campaign Mod's real code. Args: flat references, candidate
// SEST.RuntimeFixes.dll, DynamicCampaignMod.dll.
// Drawing windows needs the engine's native library: not run here.
static class CitationFrontTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static MethodDefinition M(ModuleDefinition module, string type, string name) =>
        (module.GetType(type) ?? throw new Exception("no " + type)).Methods.Single(m => m.Name == name);
    static bool Says(MethodDefinition m, string text) => m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == text);

    static int Main(string[] args)
    {
        string flat = args[0], candidate = args[1], dcmPath = args[2];
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string file = Path.Combine(flat, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Type front = Assembly.LoadFrom(candidate).GetType("Sest.RuntimeFixes.CitationFront", true);

        MethodInfo rule = front.GetMethod("Front", All);
        int Front(int now, params int[] others) => (int)rule.Invoke(null, new object[] { now, others });
        Check(Front(0, 0, 1) == 2, "the Service Record was clicked (1): the citation goes above it");
        Check(Front(0, 0, 0) == 1 && Front(0, 7, 3) == 8, "above the highest of the others");
        Check(Front(5, 1, 4) == 5, "in front already: left where it is");
        Check(Front(0) == 0 && Front(0, -1) == 0, "alone, or over windows kept behind: left where it is");

        Assembly dcm = Assembly.LoadFrom(dcmPath);
        object[] found = { dcm, null, null };
        var open = (MethodInfo)front.GetMethod("Find", All).Invoke(null, found);
        Check(open.Name == "OpenCareerCitation" && found[1] != null && found[2] != null, "Dynamic Campaign Mod's members are there");

        using (var resolver = new DefaultAssemblyResolver())
        {
            resolver.AddSearchDirectory(flat);
            var module = AssemblyDefinition.ReadAssembly(dcmPath, new ReaderParameters { AssemblyResolver = resolver }).MainModule;
            const string ui = "DynamicCampaignMod.UI.CampaignUI";
            Check(Says(M(module, ui, "OpenCareerCitation"), (string)front.GetField("FromRecord", All).GetRawConstantValue()), "the Service Record's citation window by its key");
            Check(Says(M(module, ui, "ShowAward"), (string)front.GetField("FromAward", All).GetRawConstantValue()), "an award's own window by its key");
            int given = module.GetType(ui).Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
                .Count(i => i.OpCode == OpCodes.Ldftn && ((MethodReference)i.Operand).Name == "OpenCareerCitation");
            Check(given >= 1, "the Service Record is given this method to open citations");
        }

        front.GetMethod("Bind", All).Invoke(null, new object[] { dcm });
        var info = HarmonyLib.Harmony.GetPatchInfo(open);
        Check(info != null && info.Postfixes.Count == 1 && info.Postfixes[0].PatchMethod.Name == "Opened" && info.Prefixes.Count == 0, "one postfix on it");
        Console.WriteLine("citations in front: " + checks + " checks passed");
        return 0;
    }
}
