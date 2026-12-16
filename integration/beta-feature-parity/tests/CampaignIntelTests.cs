using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// Campaign intel (runtime/CampaignIntel.cs, runtime/CampaignIntelPicture.cs):
// the Situation screen's rows from sest_intel.ini and the campaign variables.
// Three parts. The pure picture rules, compiled in. The game members the
// adapter depends on, pinned with Cecil so a game build that moves one fails
// here first. And the adapter itself, bound to the captured game image and
// run over rows built with the game's own record constructor.
// Args: flat references folder, candidate SEST.RuntimeFixes.dll.
static class CampaignIntelTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static readonly string[] Sample =
    {
        "; generated",
        "[Intel]", "Format=1", "Default=Known", "",
        "[Entries]",
        "; Nation|Type=Start;Level:Variable,...",
        "PLAN|plan_cv_type_003=Hidden;Class:SWSatFujian,Known:SWSeenPLANPlanCvType003",
        "Russia|wp_ssn_akula=Hidden;Known:SWSeenRussiaWpSsnAkula",
        "Meridian Maritime Group|ir_fab_boghammar=Class;Known:SWSeenMeridianMaritimeGroupIrFabBoghammar",
        "Broken|line",
        "Bad|raise=Hidden;Seen",
    };

    static void Picture()
    {
        var problems = new List<string>();
        IntelPicture p = IntelPicture.Parse(Sample, problems);
        Check(p != null && p.Count == 3, "three entries parse");
        Check(problems.Count == 2, "the two malformed lines are reported, not guessed at: " + string.Join("; ", problems));
        Check(IntelPicture.Parse(new[] { "[Intel]", "Format=2", "[Entries]", "PLAN|x=Hidden" }) == null, "another format is ignored");
        Check(IntelPicture.Parse(new[] { "[Entries]", "PLAN|x=Hidden" }) == null, "no [Intel] Format line, no picture");
        Func<string, bool> none = v => false;
        Check(p.Decide("PLAN", "plan_cv_type_003", "Available", 0, none) == IntelLevel.Hidden, "the carrier starts hidden");
        Check(p.Decide("plan", "PLAN_CV_TYPE_003", "Available", 0, none) == IntelLevel.Hidden, "nation and type match without case");
        Check(p.Decide("PLAN", "plan_cv_type_003", "Available", 0, v => v == "SWSatFujian") == IntelLevel.Class, "a satellite pass raises it to class");
        Check(p.Decide("PLAN", "plan_cv_type_003", "Available", 0, v => true) == IntelLevel.Known, "the highest true raise wins");
        Check(p.Decide("Russia", "wp_ssn_akula", "Fielded", 0, none) == IntelLevel.Class, "fielded is at least class");
        Check(p.Decide("Russia", "wp_ssn_akula", "Destroyed", 0, none) == IntelLevel.Known, "destroyed is known");
        Check(p.Decide("Meridian Maritime Group", "ir_fab_boghammar", "Available", 2, none) == IntelLevel.Known, "confirmed losses are known");
        Check(p.Decide("Meridian Maritime Group", "ir_fab_boghammar", "Available", 0, none) == IntelLevel.Class, "a class start stays class");
        Check(p.Decide("PLAN", "plan_type_054a_p5", "Available", 0, none) == IntelLevel.Known && !p.Lists("PLAN", "plan_type_054a_p5"), "an unlisted entry is the default, known");
        Check(IntelPicture.VariableIsTrue("True,0,") && IntelPicture.VariableIsTrue("true") && !IntelPicture.VariableIsTrue("False,0,") && !IntelPicture.VariableIsTrue(""), "the state's True,0, form");
    }

    static string Sig(MethodReference m) => m.ReturnType.FullName + "(" + string.Join(",", m.Parameters.Select(x => x.ParameterType.FullName)) + ")";

    static void Contracts(string refs)
    {
        var module = ModuleDefinition.ReadModule(Path.Combine(refs, "Seapower-Scripts.dll"));
        const string G = "SeapowerUI.ViewModels.DynamicUnitGeneration";
        TypeDefinition gen = module.GetType(G);
        Check(gen != null, G);
        TypeDefinition rec = gen.NestedTypes.SingleOrDefault(t => t.Name == "TheaterSituationRecord");
        Check(rec != null, G + "/TheaterSituationRecord");
        string list = "System.Collections.Generic.IReadOnlyList`1<" + G + "/TheaterSituationRecord>";
        MethodDefinition read = gen.Methods.SingleOrDefault(m => m.Name == "ReadTheaterSituation");
        Check(read != null && read.IsStatic && Sig(read) == list + "(SeaPower.IniHandler,SeaPower.IniHandler)", "ReadTheaterSituation(campaign, state) " + (read == null ? "" : Sig(read)));
        // It builds every row with the 18-parameter constructor the adapter calls.
        string ctor = "System.Void(System.String,System.String,System.String,System.String,System.String," + G + "/Kind,System.Boolean,System.Boolean,System.Boolean,System.String,System.Int32,System.Int32,System.String,System.String,System.String,System.Int32,System.String,System.String)";
        Check(rec.Methods.Count(m => m.IsConstructor && Sig(m) == ctor) == 1, "TheaterSituationRecord .ctor " + ctor);
        Check(read.Body.Instructions.Any(i => i.OpCode.Code == Code.Newobj && i.Operand is MethodReference r && r.DeclaringType.Name == "TheaterSituationRecord" && Sig(r) == ctor), "ReadTheaterSituation constructs its rows with that constructor");
        // The Situation screen reads its rows from it, and shows a hidden row as unknown.
        TypeDefinition vm = module.GetType("SeapowerUI.ViewModels.LinearCampaignEnemyTheaterSituationViewModel");
        Check(vm != null && vm.Methods.Any(m => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "ReadTheaterSituation")), "the Situation view model calls ReadTheaterSituation");
        TypeDefinition row = module.GetType("SeapowerUI.ViewModels.LinearCampaignEnemyTheaterSituationRow");
        foreach (string name in new[] { "CreateNamed", "CreateReusable" })
        {
            MethodDefinition m = row?.Methods.SingleOrDefault(x => x.Name == name);
            Check(m != null && m.Body.Instructions.Any(i => i.Operand is FieldReference f && f.Name == "IsHidden"), name + " reads IsHidden");
        }
        Check(rec.Fields.Any(f => f.Name == "ShowOnlyClassName") && rec.Fields.Any(f => f.Name == "IsHidden"), "the record's two flags");
        TypeDefinition ini = module.GetType("SeaPower.IniHandler");
        Check(ini != null && ini.Methods.Any(m => m.Name == "getFilePath" && Sig(m) == "System.String()"), "IniHandler.getFilePath()");
        // The static half: a roster entry's Hide tag is what ReadTheaterSituation hides by.
        Check(read.Body.Instructions.Any(i => i.Operand is string s && s == "Hide"), "ReadTheaterSituation reads the Hide tag");
    }

    static object Record(ConstructorInfo ctor, Type kind, string nation, string type, string kindName, bool classOnly, bool hidden, string status, int kills)
    {
        return ctor.Invoke(new object[] { "Taskforce2", nation, "SurfacePersistent", type, "Variant1", Enum.Parse(kind, kindName), false, classOnly, hidden, status, kills, 3, "last", "", type + "_Variant1", -1, "", "" });
    }

    static void Adapter(string refs, string runtime)
    {
        Assembly game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Assembly rt = Assembly.LoadFrom(runtime);
        Type intel = rt.GetType("Sest.RuntimeFixes.CampaignIntel", true);
        MethodInfo target;
        try { target = (MethodInfo)intel.GetMethod("Bind", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw e.InnerException; }
        Check(target.Name == "ReadTheaterSituation", "Bind returns ReadTheaterSituation");
        Type rec = game.GetType("SeapowerUI.ViewModels.DynamicUnitGeneration+TheaterSituationRecord", true);
        Type kind = game.GetType("SeapowerUI.ViewModels.DynamicUnitGeneration+Kind", true);
        ConstructorInfo ctor = (ConstructorInfo)intel.GetField("record", All).GetValue(null);

        string dir = Path.Combine(Path.GetTempPath(), "sest-intel-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // IniHandler cannot be made outside the game (its type initialiser asks
            // Unity for StreamingAssets): Postfix passes Apply what it reads from
            // the two handlers, getFilePath() and Data, both pinned above.
            string campaign = Path.Combine(dir, "campaign.ini");
            var rows = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(rec));
            rows.Add(Record(ctor, kind, "PLAN", "plan_cv_type_003", "Surface", true, true, "Available", 0));         // static Hide, still unknown
            rows.Add(Record(ctor, kind, "Russia", "wp_ssn_akula", "Submarine", false, true, "Destroyed", 0));        // static Hide, sunk
            rows.Add(Record(ctor, kind, "Meridian Maritime Group", "ir_fab_boghammar", "Surface", false, false, "Available", 0));
            rows.Add(Record(ctor, kind, "PLAN", "plan_type_054a_p5", "Surface", true, false, "Available", 0));       // not listed
            MethodInfo apply = intel.GetMethod("Apply", All);
            Check((int)apply.Invoke(null, new object[] { campaign, null, rows }) == 0, "no sest_intel.ini: rows as the game built them");

            File.WriteAllLines(Path.Combine(dir, "sest_intel.ini"), Sample);
            object before = rows[2];
            int changed = (int)apply.Invoke(null, new object[] { campaign, null, rows });
            Func<int, string, object> get = (n, f) => rec.GetField(f, All).GetValue(rows[n]);
            Check(changed == 2, "two rows change: the sunk Akula and the class-only Boghammar (" + changed + ")");
            Check((bool)get(0, "IsHidden"), "the carrier stays hidden");
            Check(!(bool)get(1, "IsHidden") && !(bool)get(1, "ShowOnlyClassName"), "the sunk Akula is known by name");
            Check(!(bool)get(2, "IsHidden") && (bool)get(2, "ShowOnlyClassName") && !ReferenceEquals(before, rows[2]), "the Boghammar starts class-only");
            Check((bool)get(3, "ShowOnlyClassName") && !(bool)get(3, "IsHidden"), "an unlisted row keeps the nation's own class-only flag");
            foreach (string f in new[] { "Roster", "Pool", "Variant", "Status", "LastKnownPosition", "CampaignTag", "LastMissionIndex", "RemainingAircraft", "Kind" })
                Check(Equals(get(1, f), rec.GetField(f, All).GetValue(Record(ctor, kind, "Russia", "wp_ssn_akula", "Submarine", false, true, "Destroyed", 0))), "a rebuilt row keeps " + f);

            // The state's variables, as the save holds them.
            MethodInfo trueVars = intel.GetMethod("TrueVariables", All);
            var state = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Mission_2_CampaignVariables"] = new Dictionary<string, string> { ["SWSatFujian"] = "True,0," },
                ["Mission_1_CampaignVariables"] = new Dictionary<string, string> { ["Old"] = "True,0," },
            };
            var vars = (HashSet<string>)trueVars.Invoke(null, new object[] { state });
            Check(vars.SetEquals(new[] { "SWSatFujian" }), "without [CampaignVariables], the latest mission's section");
            state["CampaignVariables"] = new Dictionary<string, string> { ["SWSatFujian"] = "False,0,", ["SWSeenRussiaWpSsnAkula"] = "True,0," };
            vars = (HashSet<string>)trueVars.Invoke(null, new object[] { state });
            Check(vars.SetEquals(new[] { "SWSeenRussiaWpSsnAkula" }), "[CampaignVariables] wins when it is there");

            // A satellite pass in the state raises the carrier to class.
            rows[0] = Record(ctor, kind, "PLAN", "plan_cv_type_003", "Surface", true, true, "Available", 0);
            state["CampaignVariables"]["SWSatFujian"] = "True,0,";
            Check((int)apply.Invoke(null, new object[] { campaign, state, rows }) >= 1 && !(bool)get(0, "IsHidden") && (bool)get(0, "ShowOnlyClassName"),
                "SWSatFujian true: the carrier shows class only");

            // The postfix swallows nothing silently: a non-list result is ignored, a failure stops it.
            intel.GetMethod("Postfix", All).Invoke(null, new object[] { null, null, null });
            Check(!(bool)intel.GetField("stopped", All).GetValue(null), "a null result is not a failure");
        }
        finally { Directory.Delete(dir, true); }

        // Harmony takes the postfix as written (__0, __1, object __result) on the real method.
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        try { intel.GetMethod("Install", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw e.InnerException; }
        Check(HarmonyLib.Harmony.GetPatchInfo(target)?.Postfixes.Any(p => p.owner == "io.github.sest-hobby.campaign-intel") == true, "the postfix is on ReadTheaterSituation");
    }

    static int Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]), runtime = Path.GetFullPath(args[1]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Picture();
        int pure = checks;
        Contracts(refs);
        int pins = checks - pure;
        Adapter(refs, runtime);
        Console.WriteLine("Campaign intel checks passed: " + pure + " picture rules, " + pins + " game contracts, " + (checks - pure - pins) + " adapter assertions");
        return 0;
    }
}
