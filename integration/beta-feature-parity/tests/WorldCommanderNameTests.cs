using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;

// WorldCommanderName (owner, 19 Dec 2026: a new face draws a new name until
// the name box is edited). DCM's own rule it copies (Cecil: ChooseNation
// redraws only while _name == _drawnName or nothing is drawn; DrawName keeps
// the drawn name; ChoosePortrait is reached only from a tile click and draws
// nothing itself), the binding on the DCM image given, and the postfix's
// decisions on uninitialised setups with DCM's DrawName counted by a Harmony
// prefix that skips it (DrawName's set_Name reaches DCM's UI, which needs
// Noesis). Args: flat references, candidate SEST.RuntimeFixes.dll,
// DynamicCampaignMod.dll. No Unity: the picker on screen is the PC test's.
static class WorldCommanderNameTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Setup = "DynamicCampaignMod.UI.Start.CareerSetupViewModel";
    static int checks, draws;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static bool CountDraw() { draws++; return false; }
    static Func<string, string, bool> Untouched;
    static string World, NorthernFlank, NorthernSeaRoute;

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        string dcmPath = Path.GetFullPath(args[2]);
        var feature = rt.GetType("Sest.RuntimeFixes.WorldCommanderName", true);
        var untouched = feature.GetMethod("Untouched", All);
        Untouched = (a, b) => (bool)untouched.Invoke(null, new object[] { a, b });
        var gco = rt.GetType("Sest.RuntimeFixes.GcoCampaigns", true);
        World = (string)gco.GetField("World", All).GetValue(null);
        NorthernFlank = (string)gco.GetField("NorthernFlank", All).GetValue(null);
        NorthernSeaRoute = (string)gco.GetField("NorthernSeaRoute", All).GetValue(null);
        Rules();
        Contracts(dcmPath, refs);
        var dcm = Assembly.LoadFrom(dcmPath);
        Behaviour(rt, dcm);
        Console.WriteLine("World commander name: " + checks + " checks passed against Dynamic Campaign Mod " + Version(dcmPath)
            + " (DCM's ChooseNation rule, binding, postfix on stand-in setups with DrawName counted); no Unity, no PC gameplay claim.");
    }

    static string Version(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(path);
        string h = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        return h.StartsWith("b816459d") ? "1.0.4" : h.StartsWith("c6b7b7b1") ? "1.0.5" : h.StartsWith("b0d6664b") ? "1.0.6" : h.Substring(0, 8);
    }

    static void Rules()
    {
        Check(Untouched("Adm. A", "Adm. A"), "the box still holds the drawn name: redraw");
        Check(!Untouched("My Name", "Adm. A"), "the player typed a name: keep it");
        Check(!Untouched("adm. a", "Adm. A"), "ordinal, as DCM's string ==");
        Check(Untouched("", null) && Untouched(null, null), "nothing drawn yet: draw");
        Check(!Untouched(null, "Adm. A"), "an emptied box is an edit: keep it");
    }

    static bool Is(MethodReference m, string type, string name) => m.Name == name && m.DeclaringType.FullName == type;

    static void Contracts(string dcmPath, string refs)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(refs);
        var module = ModuleDefinition.ReadModule(dcmPath, new ReaderParameters { AssemblyResolver = resolver });
        var setup = module.GetType(Setup);
        Check(setup != null, "CareerSetupViewModel exists");
        var name = setup.Fields.Single(f => f.Name == "_name");
        var drawn = setup.Fields.Single(f => f.Name == "_drawnName");
        var drawName = setup.Methods.Single(m => m.Name == "DrawName" && !m.HasParameters);
        var choose = setup.Methods.Single(m => m.Name == "ChoosePortrait");
        var nation = setup.Methods.Single(m => m.Name == "ChooseNation");
        // ChooseNation: (_drawnName == null || _name == _drawnName) -> DrawName().
        var il = nation.Body.Instructions.ToList();
        int i = il.FindIndex(x => x.OpCode == OpCodes.Ldfld && x.Operand is FieldReference f && f.Resolve() == drawn);
        Check(i > 0 && (il[i + 1].OpCode == OpCodes.Brfalse_S || il[i + 1].OpCode == OpCodes.Brfalse), "ChooseNation: no name drawn yet counts as untouched");
        Check(il.Skip(i).Take(8).Count(x => x.OpCode == OpCodes.Ldfld && x.Operand is FieldReference f && (f.Resolve() == name || f.Resolve() == drawn)) >= 3
              && il.Skip(i).Take(8).Any(x => x.Operand is MethodReference m && m.Name == "op_Equality" && m.DeclaringType.FullName == "System.String"),
              "ChooseNation: _name == _drawnName (string ==)");
        Check(il.Count(x => x.Operand is MethodReference m && Is(m, Setup, "DrawName")) == 1, "ChooseNation calls DrawName once, under that test");
        // DrawName: _drawnName = PlayerCommander.DrawName(Navy, ...); Name = _drawnName.
        var d = drawName.Body.Instructions.ToList();
        Check(d.Any(x => x.OpCode == OpCodes.Stfld && x.Operand is FieldReference f && f.Resolve() == drawn)
              && d.Any(x => x.Operand is MethodReference m && m.Name == "set_Name" && m.DeclaringType.FullName == Setup)
              && d.Any(x => x.Operand is MethodReference m && m.Name == "DrawName" && m.DeclaringType.FullName == "DynamicCampaignMod.Core.Sim.PlayerCommander"),
              "DrawName keeps the drawn name in _drawnName and puts it in the box");
        // ChoosePortrait draws nothing itself, and only tile clicks reach it.
        Check(!choose.Body.Instructions.Any(x => x.Operand is MethodReference m && Is(m, Setup, "DrawName")), "ChoosePortrait does not draw a name (so the postfix is what adds it)");
        var callers = module.Types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody &&
            m.Body.Instructions.Any(x => x.Operand is MethodReference c && Is(c, Setup, "ChoosePortrait"))).ToList();
        Check(callers.Count == 2 && callers.All(m => m.Name.Contains("ListModPortraits") || m.Name.Contains("ListMine")),
              "ChoosePortrait is called only from the two portrait-tile clicks: " + string.Join(", ", callers.Select(m => m.FullName)));
        var ctor = setup.Methods.Where(m => m.IsConstructor && !m.IsStatic).ToList();
        Check(ctor.Count == 1 && ctor[0].Parameters[0].ParameterType.FullName == "DynamicCampaignMod.Core.Data.CampaignDefinition", "one constructor, CampaignDefinition first");
    }

    static void Behaviour(Assembly rt, Assembly dcm)
    {
        var feature = rt.GetType("Sest.RuntimeFixes.WorldCommanderName", true);
        feature.GetMethod("Bind", All).Invoke(null, new object[] { dcm, false });
        foreach (string f in new[] { "name", "drawnName", "definitionId", "choosePortrait", "drawName", "constructor" })
            Check(feature.GetField(f, All).GetValue(null) != null, "bound: " + f);
        var opened = feature.GetMethod("Opened", All);
        var chosen = feature.GetMethod("PortraitChosen", All);
        Check(opened.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "__instance", "__0" }), "constructor postfix (object __instance, object __0)");
        Check(chosen.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "__instance" }), "ChoosePortrait postfix (object __instance)");

        var setupType = dcm.GetType(Setup, true);
        var definitionType = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        var harmony = new Harmony("sest.tests.world-commander-name");
        harmony.Patch(setupType.GetMethod("DrawName", All, null, Type.EmptyTypes, null), prefix: new HarmonyMethod(typeof(WorldCommanderNameTests).GetMethod(nameof(CountDraw), All)));
        var name = setupType.GetField("_name", All);
        var drawn = setupType.GetField("_drawnName", All);
        var id = definitionType.GetField("id", All);
        object Definition(string campaign) { var x = FormatterServices.GetUninitializedObject(definitionType); id.SetValue(x, campaign); return x; }
        object Open(string campaign, string current, string drawnName)
        {
            var s = FormatterServices.GetUninitializedObject(setupType);
            name.SetValue(s, current); drawn.SetValue(s, drawnName);
            opened.Invoke(null, new[] { s, Definition(campaign) });
            return s;
        }
        int Pick(object s) { int before = draws; chosen.Invoke(null, new[] { s }); return draws - before; }

        Check(Pick(Open(World, "Adm. A", "Adm. A")) == 1, "GCO, name as drawn: a new face draws a new name");
        Check(Pick(Open(NorthernFlank, "", null)) == 1, "Northern Flank, nothing drawn yet: draws");
        Check(Pick(Open(NorthernSeaRoute, "My Name", "Adm. A")) == 0, "Northern Sea Route, name typed: kept");
        Check(Pick(Open("dcm.pacific_1985", "Adm. A", "Adm. A")) == 0, "another campaign's setup: DCM's own rule (no draw)");
        var never = FormatterServices.GetUninitializedObject(setupType);
        Check(Pick(never) == 0, "a setup whose constructor the postfix did not see: no draw");
        Check(!(bool)feature.GetField("failedOnce", All).GetValue(null), "no fault logged");
        harmony.UnpatchSelf();
    }
}
