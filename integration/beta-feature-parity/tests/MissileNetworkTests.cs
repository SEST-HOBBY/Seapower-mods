using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// Missiles in flight told by their side's picture (MissileNetwork.cs,
// MissileNetworkRules.cs): which weapons have the link, when the launcher's own
// link goes first, who can be heard from where, what a look costs with many
// units and missiles, that the hook goes on the game's own method, and that every
// member of the game it uses is there with the same shape in each game version
// given. Euromod's missiles with a link of Euromod's own are left alone, and all
// of it is off while another mod guides missiles in flight; with a copy of
// Euromod's SATCOM.dll and ExtendedGuidance.dll, that both still are what those
// rules look for. The game's missile code is not run here.
// MissileNetworkTests.exe <flat references> <SEST.RuntimeFixes.dll> [another version's Seapower-Scripts.dll, SATCOM.dll or ExtendedGuidance.dll ...]
static class MissileNetworkTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Run(refs, args);
    }

    // On its own, so that Main is compiled before the references are asked for.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run(string refs, string[] args)
    {
        Weapons(); Launcher(); Others(); Radio(); Cost();
        string runtime = Path.GetFullPath(args[1]);
        var feature = Assembly.LoadFrom(runtime);
        Game(refs, feature);
        StandsBack(feature);
        var euromod = args.Skip(2).Where(a => Path.GetFileName(a) == "SATCOM.dll" || Path.GetFileName(a) == "ExtendedGuidance.dll").ToArray();
        foreach (string game in new[] { Path.Combine(refs, "Seapower-Scripts.dll") }.Concat(args.Skip(2).Except(euromod))) Members(runtime, refs, Path.GetFullPath(game));
        foreach (string plugin in euromod) Euromod(refs, Path.GetFullPath(plugin));
        Console.WriteLine("MissileNetwork: " + checks + " checks passed");
    }

    // File names from the mods MNO is made of.
    static void Weapons()
    {
        foreach (var (id, family) in new[]
        {
            ("usn_aim_120d", "AIM-120D"), ("usaf_aim-120d slm", "AIM-120D"), ("yf23_aim120d_internal", "AIM-120D"), ("usn_aim-120d3_w", "AIM-120D"),
            ("dts_aim-260_w", "AIM-260"), ("yf23_aim260a_internal", "AIM-260"), ("usn_aim_174b", "SM-6 and AIM-174B"), ("usn_rim-174c", "SM-6 and AIM-174B"),
            ("fr_meteor_LQS", "Meteor"), ("mr_gripen_meteor", "Meteor"), ("CCA53536_PL15", "PL-15"), ("plaaf_pl-15_S_LQS", "PL-15"), ("plaaf_j36_pl17", "PL-17"),
            ("ins_barak_8-er", "Barak 8"), ("wp_40n6", "40N6"), ("rfn_40n6e", "40N6"),
            ("usn_agm-158c-3", "LRASM"), ("usn_rgm_158c", "LRASM"), ("b-2_lrasm_ER", "LRASM"), ("usn_agm_84n", "Harpoon Block II+"), ("usn_ugm-84q", "Harpoon Block II+"),
            ("usaf_jsm", "JSM"), ("spa_jsm-sl", "JSM"), ("raaf_agm-154c-1", "JSOW C-1"),
            ("usn_rgm-109e5a", "Tomahawk Block IV and V"), ("usn_rgm-109mst_mw", "Tomahawk Block IV and V"), ("usn_ugm_109e", "Tomahawk Block IV and V"),
            ("plan_yj-18e", "YJ-18"), ("plan_yj18_sub", "YJ-18"), ("JT_YJ12", "YJ-12"), ("plan_cm-302", "YJ-12"), ("plan_yj83kh", "YJ-83 and C-802A"), ("plaaf_c-802ak", "YJ-83 and C-802A"),
            ("tuaf_som-j", "SOM-J"), ("jp_12ssm_705", "Type 12, long range"), ("mm_otomat_mk2_blk4", "Otomat Mk2 Block IV"), ("mm_otomat_mk2e", "Teseo Mk2/E"),
        })
            Check(MissileNetworkRules.Of(id)?.Name == family, id + " is " + family + ", found " + (MissileNetworkRules.Of(id)?.Name ?? "nothing"));
        // Without a published link other units can use: left as the game has them.
        foreach (string id in new[]
        {
            null, "", "usaf_aim-120c7", "usn_aim-120c", "haf_aim-120b", "usn_agm-154c", "f16_agm-154c", "usn_rgm-84l", "agm-84l", "usn_agm_84k", "usn_rgm-109b", "usn_ugm-109b1", "b-2_agm-109b",
            "dts_agm-158b-2", "raaf_agm-158a", "usaf_rd_box158c", "knm_nsm_1a", "ch53sa_nsm_air", "swe_rbs15_mk4", "plan_c_802", "plan_yj-62", "plan_yj21", "plan_yj-17", "plan_hhq-9b", "ins_barak_1", "ch_barak",
            "rfn_3m54", "rfn_3m22", "rfn_kh35u", "wp_48n6e3", "fr_mm-40_block3c", "it_otomat_mk2", "mm_otomat_mk2_blk2", "jmsdf_type17_ssm2", "jp_88ssm_705", "roc_hf-3", "x_yj-125", "x_pl-150", "x_140n6"
        })
            Check(MissileNetworkRules.Of(id) == null, (id ?? "no name") + " has no link here, found " + MissileNetworkRules.Of(id)?.Name);
        Check(MissileNetworkRules.Families.Select(f => f.Name).Distinct().Count() == MissileNetworkRules.Families.Length, "each family once");
        foreach (var f in MissileNetworkRules.Families)
            foreach (string mark in f.Marks) Check(MissileNetworkRules.Plain(mark) == mark && MissileNetworkRules.Of(mark) == f, mark + " leads to " + f.Name + " only");
        Check(MissileNetworkRules.Families.Where(f => f.Satellite).All(f => f.Name.StartsWith("Tomahawk") || f.Name.StartsWith("Type 12") || f.Name.StartsWith("Teseo")), "satellite links are the published ones");
    }

    static void Launcher()
    {
        // No link to the launcher in the file (LRASM and most ship killers), or a missile that has left its group: the network from the start.
        foreach (bool lost in new[] { false, true }) foreach (bool forever in new[] { false, true }) foreach (bool own in new[] { false, true })
            Check(!MissileNetworkRules.LauncherHasIt(false, lost, forever, own), "no launcher link");
        Check(MissileNetworkRules.LauncherHasIt(true, false, false, true) && MissileNetworkRules.LauncherHasIt(true, false, false, false), "a launcher that guides goes first");
        Check(!MissileNetworkRules.LauncherHasIt(true, true, false, true), "lost, and the game lets it go on by itself: the network at once");
        Check(MissileNetworkRules.LauncherHasIt(true, true, false, false), "lost, and the launcher still has its ten seconds");
        Check(!MissileNetworkRules.LauncherHasIt(true, true, true, false), "after the ten seconds the network");
        Check(MissileNetworkRules.Age > 0.0001 && MissileNetworkRules.Age < 0.01, "an update is reckoned on from, not taken as the launcher's");
    }

    const string Satcom = "io.github.euromod.satcom.harmony", Extended = "euromod.extended-guidance", Ours = "io.github.sest-hobby.missile-network";

    // Other authors' guidance goes first.
    static void Others()
    {
        Check(new[] { 0, 1, 2, 3 }.All(kind => !MissileNetworkRules.AuthorsOwnLink(kind)), "the game's own four kinds of link");
        Check(MissileNetworkRules.AuthorsOwnLink(4) && MissileNetworkRules.AuthorsOwnLink(5) && MissileNetworkRules.AuthorsOwnLink(-1), "any other kind is its author's");
        Check(MissileNetworkRules.OtherGuidance(null) == null && MissileNetworkRules.OtherGuidance(new string[0]) == null, "nobody hooks the place");
        Check(MissileNetworkRules.OtherGuidance(new[] { Ours, Satcom, null }) == null, "MNO itself, and Euromod's SATCOM, which keeps to its own missiles");
        Check(MissileNetworkRules.OtherGuidance(new[] { Satcom, Extended }) == Extended, "Extended Guidance");
        Check(MissileNetworkRules.OtherGuidance(new[] { "somebody.else" }) == "somebody.else", "any other author");
    }

    public static void Reckons() { throw new InvalidOperationException("never called"); }
    public static void Hook() { }

    // The feature's own look at who hooks the place, with real hooks on a stand-in.
    static void StandsBack(Assembly runtime)
    {
        var feature = runtime.GetType("Sest.RuntimeFixes.MissileNetwork", true);
        var place = typeof(MissileNetworkTests).GetMethod(nameof(Reckons));
        void Set(string field, object value) => feature.GetField(field, All).SetValue(null, value);
        bool Alone() { Set("alone", false); Set("stopped", false); return (bool)feature.GetMethod("Alone", All).Invoke(null, null); }
        bool Stopped() => (bool)feature.GetField("stopped", All).GetValue(null);
        void Add(string name) => new HarmonyLib.Harmony(name).Patch(place, prefix: new HarmonyLib.HarmonyMethod(typeof(MissileNetworkTests).GetMethod(nameof(Hook))));
        Set("reckoning", place);
        Check(Alone() && !Stopped(), "no hooks: MNO guides");
        Add(Satcom);
        Check(Alone() && !Stopped(), "with SATCOM: MNO guides the rest");
        Add(Extended);
        Check(!Alone() && Stopped(), "with Extended Guidance: MNO's is off");
        new HarmonyLib.Harmony(Extended).UnpatchSelf();
        Check(Alone(), "without it MNO guides again");
        Set("alone", false); Set("reckoning", null);
    }

    // What the rules look for, in Euromod's own files.
    static void Euromod(string refs, string plugin)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(refs);
        using (var theirs = AssemblyDefinition.ReadAssembly(plugin, new ReaderParameters { AssemblyResolver = resolver }))
        {
            var types = theirs.MainModule.Types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).ToArray();
            var texts = new HashSet<string>(types.SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Select(i => i.Operand as string).Where(t => t != null));
            if (Path.GetFileName(plugin) == "SATCOM.dll")
            {
                Check(texts.Contains(Satcom), "SATCOM's Harmony name in " + plugin);
                var links = types.Where(t => t.BaseType?.FullName == "SeaPower.AmmunitionParameters/MidCourseCorrection").ToArray();
                Check(links.Length == 1, "SATCOM's one kind of link in " + plugin);
                var number = links[0].Methods.Single(m => m.Name == "get_Index").Body.Instructions.Select(Number).First(n => n != null);
                Check(MissileNetworkRules.AuthorsOwnLink(number.Value), "its number " + number + " is not one of the game's");
                Console.WriteLine("  Euromod's SATCOM " + theirs.MainModule.Assembly.Name.Version + ": link " + number + ", left to it");
            }
            else
            {
                Check(texts.Contains(Extended) && texts.Contains("CalcEstimatedTargetPosition"), "Extended Guidance hooks the place under its name in " + plugin);
                Console.WriteLine("  Euromod's Extended Guidance " + theirs.MainModule.Assembly.Name.Version + ": MNO's guidance is off while it runs");
            }
        }
    }

    static int? Number(Instruction line)
    {
        switch (line.OpCode.Code)
        {
            case Code.Ldc_I4_M1: return -1;
            case Code.Ldc_I4: return (int)line.Operand;
            case Code.Ldc_I4_S: return (sbyte)line.Operand;
            default: return line.OpCode.Code >= Code.Ldc_I4_0 && line.OpCode.Code <= Code.Ldc_I4_8 ? line.OpCode.Code - Code.Ldc_I4_0 : (int?)null;
        }
    }

    static MissileNetworkRules.Node At(double nm, double feet) => new MissileNetworkRules.Node { X = (float)(nm * MissileNetworkRules.UnitsInNm), Z = 0, Sight = MissileNetworkRules.Sight(feet) };
    static bool Hears(double nm, double feet, double missileFeet) => MissileNetworkRules.Hears(new List<MissileNetworkRules.Node> { At(nm, feet) }, 0, 0, MissileNetworkRules.Sight(missileFeet));

    static void Radio()
    {
        Check(Math.Abs(MissileNetworkRules.RadioNm(100, 10) - 16.2) < 0.1, "a ship and a sea skimmer: 16 nm");
        Check(Math.Abs(MissileNetworkRules.RadioNm(30000, 10) - 216.9) < 0.1, "an aircraft at 30,000 ft and a sea skimmer: 217 nm");
        Check(MissileNetworkRules.RadioNm(-50, 0) == 0, "below the sea is no place to hear from");
        Check(Hears(15, 100, 10) && !Hears(18, 100, 10), "a ship hears a sea skimmer to about 16 nm");
        Check(Hears(200, 30000, 10) && !Hears(230, 30000, 10), "an aircraft to about 217 nm");
        Check(Hears(300, 30000, 40000), "two at height far beyond");
        Check(!MissileNetworkRules.Hears(new List<MissileNetworkRules.Node>(), 0, 0, 1e6f), "nobody on the network");
        Check(Math.Abs(MissileNetworkRules.FeetInUnit - 220.47) < 0.01, "a unit of the game's length is 220.47 ft");
    }

    // The sums of a look for a very large battle: 300 missiles nobody hears, 400
    // units on the network, so none is left out early.
    static void Cost()
    {
        var net = Enumerable.Range(0, 400).Select(i => At(1000 + i, 100)).ToList();
        int heard = 0;
        for (int i = 0; i < 2000; i++) if (MissileNetworkRules.Hears(net, 0, 0, 10)) heard++;
        var watch = Stopwatch.StartNew();
        const int looks = 50;
        for (int look = 0; look < looks; look++) for (int m = 0; m < 300; m++) if (MissileNetworkRules.Hears(net, m, look, 10)) heard++;
        double ms = watch.Elapsed.TotalMilliseconds / looks;
        Check(heard == 0, "nobody hears");
        Check(ms < 5, "300 missiles by 400 units in " + ms.ToString("0.00") + " ms");
        // And who holds what: 60 targets, looked for with each of 400 units in vain.
        var targets = Enumerable.Range(0, 60).Select(i => new object()).ToArray();
        var pictures = Enumerable.Range(0, 400).Select(i => Enumerable.Range(0, 100).ToDictionary(j => new object(), j => j)).ToArray();
        watch.Restart();
        for (int look = 0; look < looks; look++) foreach (object target in targets) foreach (var picture in pictures) if (picture.ContainsKey(target)) heard++;
        double search = watch.Elapsed.TotalMilliseconds / looks;
        Check(heard == 0 && search < 10, "60 targets by 400 units in " + search.ToString("0.00") + " ms");
        Console.WriteLine("  the worst case, 400 units on the network: 300 missiles nobody hears " + ms.ToString("0.00") + " ms a look, 60 targets nobody holds " + search.ToString("0.00") + " ms");
    }

    static void Game(string refs, Assembly runtime)
    {
        var native = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var feature = runtime.GetType("Sest.RuntimeFixes.MissileNetwork", true);
        Check((string)feature.GetMethod("Missing", All).Invoke(null, new object[] { native }) == null, "every member is there");
        Check((string)feature.GetMethod("Missing", All).Invoke(null, new object[] { typeof(string).Assembly }) != null, "a game without them is told apart");
        // The hook itself needs the running game; its two ends are looked at here.
        var update = native.GetType("SeaPower.GameMain", true).GetMethod("Update", All, null, Type.EmptyTypes, null);
        Check(update != null && !update.IsStatic && update.ReturnType == typeof(void), "GameMain.Update()");
        var hook = feature.GetMethod("AfterUpdate", All);
        Check(hook != null && hook.IsStatic && hook.ReturnType == typeof(void) && hook.GetParameters().Length == 0, "the hook on it");
        feature.GetMethod("Start", All).Invoke(null, new object[] { native, false });
        Check(HarmonyLib.Harmony.GetPatchInfo(update) == null, "NetworkGuidance=0 leaves the game alone");
    }

    // What the compiled code asks of the game, name and shape, against a game DLL.
    static void Members(string runtime, string refs, string game)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(refs);
        using (var ours = AssemblyDefinition.ReadAssembly(runtime, new ReaderParameters { AssemblyResolver = resolver }))
        using (var theirs = AssemblyDefinition.ReadAssembly(game, new ReaderParameters { AssemblyResolver = resolver }))
        {
            var feature = ours.MainModule.GetType("Sest.RuntimeFixes.MissileNetwork");
            int found = 0;
            foreach (var method in feature.Methods.Concat(feature.NestedTypes.SelectMany(t => t.Methods)).Where(m => m.HasBody))
                foreach (Instruction line in method.Body.Instructions)
                {
                    if (!(line.Operand is MemberReference member) || member is TypeReference) continue;
                    var owner = member.DeclaringType.GetElementType();
                    if (owner.Scope.Name.Replace(".dll", "") != "Seapower-Scripts") continue;
                    var type = theirs.MainModule.GetType(owner.FullName);
                    Check(type != null, owner.FullName + " in " + game);
                    bool ok = member is FieldReference f ? type.Fields.Any(x => x.Name == f.Name && Shape(x.FieldType) == Shape(f.FieldType) && x.IsPublic)
                        : type.Methods.Any(x => x.Name == member.Name && Shape(x.ReturnType) == Shape(((MethodReference)member).ReturnType) && x.IsPublic
                            && x.Parameters.Select(p => Shape(p.ParameterType)).SequenceEqual(((MethodReference)member).Parameters.Select(p => Shape(p.ParameterType))));
                    Check(ok, member.FullName + " in " + game);
                    found++;
                }
            Check(found > 30, "the feature's own calls were looked at: " + found);
            // The values compiled in must mean the same there.
            foreach (var (name, value) in new[] { ("MaintainHeight", 6), ("TerminalApproach", 14) }) Constant(theirs, "SeaPower.WeaponBase/FlightStage", name, value, game);
            foreach (var (name, value) in new[] { ("IRHoming", 1), ("ActiveRadarHoming", 3) }) Constant(theirs, "SeaPower.AmmunitionParameters/GuidanceType", name, value, game);
            foreach (var (name, value) in new[] { ("Vessel", 1), ("Submarine", 2), ("Aircraft", 3), ("Helicopter", 4) }) Constant(theirs, "SeaPower.ObjectBase/ObjectType", name, value, game);
            foreach (var (name, value) in new[] { ("Visual", 2), ("TVSeeker", 4), ("SearchRadar", 8), ("FCR", 16), ("ARS", 32) }) Constant(theirs, "SeaPower.SensorSystem/SensorTypeSet", name, value, game);
            Console.WriteLine("  " + found + " uses of the game fit " + game);
        }
    }

    static string Shape(TypeReference type) => type is GenericParameter open ? "!" + open.Position : type.FullName;

    static void Constant(AssemblyDefinition game, string type, string name, int value, string where)
    {
        var field = game.MainModule.GetType(type)?.Fields.FirstOrDefault(f => f.Name == name);
        Check(field != null && Convert.ToInt32(field.Constant) == value, type + "." + name + " = " + value + " in " + where);
    }
}
