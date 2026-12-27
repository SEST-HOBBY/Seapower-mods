using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// Runtime 1.27 BaseAlerts: the words and the saved form (BaseAlertRules, every
// case), the game's destruction path and the four places it hooks on (on each
// game assembly given), the names Harmony matches, and the save and campaign
// debrief callbacks run with the game's own ini and debrief classes.
// Args: flat references, candidate SEST.RuntimeFixes.dll, campaigns folder,
// then other builds' Seapower-Scripts.dll. No Unity: the line on the screen is
// the PC test's.
// Starts first and names no game type, so that the game's code is loaded from
// a folder whose Unity library answers outside the game.
// The same start as AirfieldPreparationTests.
static class BaseAlertStart
{
    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        string temp = Path.Combine(Path.GetTempPath(), "SEST-base-alerts-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        try
        {
            StandInUnity(refs, temp);
            string mono = Path.GetDirectoryName(typeof(object).Assembly.Location);
            foreach (string dll in Directory.GetFiles(refs, "*.dll"))
            {
                // The base class library is Mono's own.
                string name = Path.GetFileName(dll), copy = Path.Combine(temp, name);
                if (File.Exists(copy) || File.Exists(Path.Combine(mono, name)) || File.Exists(Path.Combine(mono, "Facades", name))) continue;
                File.Copy(dll, copy);
            }
            refs = temp;
            Go(temp, args);
        }
        finally { Directory.Delete(temp, true); }
    }

    // Apart from Main, which Mono compiles before it runs.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Go(string folder, string[] args) => BaseAlertTests.Run(folder, args);

    // Unity's core library with the engine calls this test meets answered in
    // the library itself: outside the game its Object type cannot start.
    static void StandInUnity(string refs, string temp)
    {
        string copy = Path.Combine(temp, "UnityEngine.CoreModule.dll");
        using (var module = Mono.Cecil.ModuleDefinition.ReadModule(Path.Combine(refs, "UnityEngine.CoreModule.dll")))
        {
            Action<Mono.Cecil.MethodDefinition, Mono.Cecil.Cil.OpCode[], string> body = (method, codes, text) =>
            {
                method.Body = new Mono.Cecil.Cil.MethodBody(method);
                var il = method.Body.GetILProcessor();
                if (text != null) il.Emit(Mono.Cecil.Cil.OpCodes.Ldstr, text);
                foreach (var code in codes) il.Emit(code);
                il.Emit(Mono.Cecil.Cil.OpCodes.Ret);
            };
            // Every other engine call answers nothing, nor do the wrappers that
            // hand it text, which this Mono can't compile.
            foreach (var native in module.GetTypes().SelectMany(t => t.Methods).Where(m => (m.IsInternalCall || (m.HasBody && m.Body.Instructions.Any(i => i.Operand is Mono.Cecil.MethodReference r && r.Name == "GetPinnableReference")))
                && !m.IsConstructor && !m.ReturnType.IsByReference).ToList())
            {
                native.IsInternalCall = false;
                native.Body = new Mono.Cecil.Cil.MethodBody(native) { InitLocals = true };
                var il = native.Body.GetILProcessor();
                if (native.ReturnType.MetadataType != Mono.Cecil.MetadataType.Void)
                {
                    var answer = new Mono.Cecil.Cil.VariableDefinition(native.ReturnType);
                    native.Body.Variables.Add(answer);
                    il.Emit(Mono.Cecil.Cil.OpCodes.Ldloc, answer);
                }
                il.Emit(Mono.Cecil.Cil.OpCodes.Ret);
            }
            var none = new Mono.Cecil.Cil.OpCode[0];
            var same = new[] { Mono.Cecil.Cil.OpCodes.Ldarg_0, Mono.Cecil.Cil.OpCodes.Ldarg_1, Mono.Cecil.Cil.OpCodes.Ceq };
            var unity = module.GetType("UnityEngine.Object");
            body(unity.Methods.Single(m => m.Name == ".cctor"), none, null);
            body(unity.Methods.Single(m => m.Name == "op_Equality"), same, null);
            body(unity.Methods.Single(m => m.Name == "op_Inequality"), same.Concat(new[] { Mono.Cecil.Cil.OpCodes.Ldc_I4_0, Mono.Cecil.Cil.OpCodes.Ceq }).ToArray(), null);
            var application = module.GetType("UnityEngine.Application");
            foreach (string folder in new[] { "streamingAssetsPath", "persistentDataPath", "dataPath", "temporaryCachePath" }) body(application.Methods.Single(m => m.Name == "get_" + folder), none, temp);
            // The log goes to the console, where the test reads it.
            var write = module.ImportReference(typeof(Console).GetMethod("WriteLine", new[] { typeof(object) }));
            foreach (var log in module.GetType("UnityEngine.Debug").Methods.Where(m => (m.Name == "Log" || m.Name == "LogWarning" || m.Name == "LogError") && m.Parameters.Count == 1))
            {
                body(log, new[] { Mono.Cecil.Cil.OpCodes.Ldarg_0 }, null);
                log.Body.GetILProcessor().InsertAfter(log.Body.Instructions[0], log.Body.GetILProcessor().Create(Mono.Cecil.Cil.OpCodes.Call, write));
            }
            module.Write(copy);
        }
    }
}

static class BaseAlertTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    internal static void Run(string refs, string[] args)
    {
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Words();
        Kept();
        foreach (string build in new[] { Path.Combine(refs, "Seapower-Scripts.dll") }.Concat(args.Skip(3))) Native(refs, build, Path.GetFullPath(args[1]));
        Targets(rt, game);
        Engine();
        Callbacks(rt, game);
        Installed(rt, game);
        Names(args[2]);
        Console.WriteLine("Base alerts: " + checks + " checks passed (words, saved form, " + (args.Length - 2) + " game build(s), save and campaign debrief in the game's own classes); stand-in unit library, no Unity, no PC gameplay claim.");
    }

    static BaseAlertRules.Hit Hit(BaseAlertRules.Kind kind, BaseAlertRules.Side side, bool destroyed, string name) =>
        new BaseAlertRules.Hit { Kind = kind, Side = side, Destroyed = destroyed, Name = name };

    static void Words()
    {
        var enemy = Hit(BaseAlertRules.Kind.AirBase, BaseAlertRules.Side.Enemy, true, "Enclave airfield");
        Check(BaseAlertRules.Alert(enemy, enemy.Name) == "<color=lime>Enemy air base destroyed:</color> Enclave airfield. No aircraft can take off or land there.", "enemy air base");
        Check(BaseAlertRules.ReportLine(enemy) == "Enemy air base destroyed: Enclave airfield", "report line");
        var runway = Hit(BaseAlertRules.Kind.AirBase, BaseAlertRules.Side.Ours, false, "RAAF Base Darwin");
        Check(BaseAlertRules.Alert(runway, runway.Name) == "<color=red>Our runway out:</color> RAAF Base Darwin. No aircraft can take off or land there.", "our runway");
        Check(BaseAlertRules.Alert(Hit(BaseAlertRules.Kind.Port, BaseAlertRules.Side.Allied, true, "Moresby"), "Moresby") == "<color=red>Allied port destroyed:</color> Moresby.", "allied port");
        Check(BaseAlertRules.What(Hit(BaseAlertRules.Kind.OilRig, BaseAlertRules.Side.Neutral, true, "")) == "Neutral oil rig destroyed", "neutral rig");
        foreach (string sub in new[] { "AirBase", "Port", "Installation", "Bridge", "OilRig" }) Check(BaseAlertRules.TryKind(sub, out _), sub + " is told");
        foreach (string sub in new[] { "MobileUnit", "AAA", "SAM", "MissileSite", "Radar", "" }) Check(!BaseAlertRules.TryKind(sub, out _), sub + " is not told");
        Check(BaseAlertRules.Plain(" Bremerton & <Bangor>{x}\n") == "Bremerton and Bangorx" && BaseAlertRules.Plain(null) == "unnamed", "plain names");
        Check(!BaseAlertRules.SafeInMarkup("A & B") && BaseAlertRules.SafeInMarkup("Puerto Princesa (Antonio Bautista Air Base)"), "markup");
    }

    static void Kept()
    {
        var list = new List<BaseAlertRules.Hit>();
        BaseAlertRules.Add(list, Hit(BaseAlertRules.Kind.AirBase, BaseAlertRules.Side.Enemy, false, "A"));
        BaseAlertRules.Add(list, Hit(BaseAlertRules.Kind.AirBase, BaseAlertRules.Side.Enemy, true, "A"));
        Check(list.Count == 1 && list[0].Destroyed, "runway out, then destroyed: one line");
        BaseAlertRules.Add(list, Hit(BaseAlertRules.Kind.AirBase, BaseAlertRules.Side.Enemy, true, "A"));
        Check(list.Count == 2, "two bases of one name stay two");
        BaseAlertRules.Add(list, Hit(BaseAlertRules.Kind.Site, BaseAlertRules.Side.Ours, true, "Pier 4, east; //x #2 é"));
        string text = BaseAlertRules.Write(list);
        Check(text.IndexOfAny(";#/ ".ToCharArray()) < 0, "nothing the game's ini reader cuts at");
        Check(BaseAlertRules.Read(text).SequenceEqual(list), "written and read back");
        Check(BaseAlertRules.Read(null).Count == 0 && BaseAlertRules.Read("D:Moon:Enemy:x,Z,D:7:Enemy:x").Count == 0, "unknown text is left out");
        var grouped = BaseAlertRules.Grouped(list);
        Check(grouped.Count == 2 && grouped[0].Value == "A, A", "debrief: one entry for each kind of news");
    }

    static bool Calls(MethodDefinition m, string type, string name) =>
        m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.DeclaringType.Name == type && r.Name == name);

    // The path the feature hangs on, and every game member its code names.
    static void Native(string refs, string build, string runtime)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(refs);
        var module = ModuleDefinition.ReadModule(build, new ReaderParameters { AssemblyResolver = resolver });
        MethodDefinition M(string type, string name, params string[] p)
        {
            var found = module.GetType(type)?.Methods.Where(m => m.Name == name && (p.Length == 0 || m.Parameters.Select(q => q.Name).SequenceEqual(p))).ToArray();
            Check(found != null && found.Length == 1, type + "." + name + "(" + string.Join(", ", p) + ") in " + build);
            return found[0];
        }
        Check(Calls(M("SeaPower.LandUnit", "OnUpdateEveryFrame"), "ObjectBase", "setDestroyedFlag"), "a land unit is destroyed through setDestroyedFlag");
        M("SeaPower.ObjectBase", "setDestroyedFlag", "score", "eventType");
        Check(Calls(M("SeaPower.BaseSystem", "AddDamage", "damage"), "BaseSystem", "MakeInoperable"), "damage puts a system out");
        Check(!module.GetType("SeaPower.FlightDeck").Methods.Any(m => m.Name == "AddDamage"), "the flight deck takes damage as every system");
        M("SeaPower.SaveLoadManager", "WriteTaskforceAarData", "ini", "taskforce", "sectionName");
        M("SeaPower.SaveLoadManager", "LoadTaskforceAarData", "missionIni", "taskforce", "sectionName");
        const string debrief = "SeapowerUI.ViewModels.LinearCampaignTaskForceDebriefViewModel";
        M(debrief, "WriteDebriefNoticeRows", "campaignStateIni", "campaignIni", "mission");
        M(debrief, "ReadUnlockRows", "campaignStateIni", "missionIndex");
        var save = M(debrief, "SaveDebriefSnapshot");
        var ops = save.Body.Instructions.ToList();
        int cleared = ops.FindIndex(i => i.Operand is MethodReference r && r.Name == "ClearDebriefSnapshot"), wrote = ops.FindIndex(i => i.Operand is MethodReference r && r.Name == "WriteDebriefNoticeRows"),
            saved = ops.FindLastIndex(i => i.Operand is MethodReference r && r.Name == "PersistDebriefSectionsToCurrentCampaignSave");
        Check(cleared >= 0 && cleared < wrote && wrote < saved, "the debrief is cleared, written, then saved");
        Check(M(debrief, "GetDebriefSectionName").Body.Instructions.Where(i => i.OpCode.Code == Code.Ldstr).Select(i => (string)i.Operand).SequenceEqual(new[] { "Mission_", "_TaskForceDebrief" }), "the debrief section's name");

        var ours = ModuleDefinition.ReadModule(runtime, new ReaderParameters { AssemblyResolver = resolver }).GetType("Sest.RuntimeFixes.BaseAlerts");
        foreach (var method in ours.Methods.Concat(ours.NestedTypes.SelectMany(n => n.Methods)).Where(m => m.HasBody))
            foreach (var i in method.Body.Instructions)
            {
                if (!(i.Operand is MemberReference r) || r.DeclaringType == null || !(r is MethodReference || r is FieldReference)) continue;
                var type = r.DeclaringType.GetElementType();
                if (type.Scope.Name.Replace(".dll", "") != "Seapower-Scripts") continue;
                TypeDefinition d = module.GetType(type.FullName);
                bool there = false, open = r.DeclaringType is GenericInstanceType;
                for (; d != null && !there; d = d.BaseType == null ? null : module.GetType(d.BaseType.GetElementType().FullName))
                    there = r is FieldReference f ? d.Fields.Any(x => x.Name == f.Name && (open || x.FieldType.FullName == f.FieldType.FullName))
                        : d.Methods.Any(x => x.Name == r.Name && (open || x.ReturnType.FullName == ((MethodReference)r).ReturnType.FullName && x.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(((MethodReference)r).Parameters.Select(p => p.ParameterType.FullName))));
                Check(there, r.FullName + " in " + build);
            }
    }

    static void Targets(Assembly rt, Assembly game)
    {
        Type alerts = rt.GetType("Sest.RuntimeFixes.BaseAlerts", true);
        foreach (var pair in new Dictionary<string, string[]>
        {
            ["DestroyedTarget"] = new[] { "BeforeDestroyed", "AfterDestroyed" }, ["DamageTarget"] = new[] { "BeforeDamage", "AfterDamage" }, ["SaveTarget"] = new[] { "AfterSave" },
            ["LoadTarget"] = new[] { "AfterLoad" }, ["DebriefWriteTarget"] = new[] { "AfterDebriefWrite" }, ["DebriefReadTarget"] = new[] { "AfterDebriefRead" }
        })
        {
            var target = (MethodInfo)alerts.GetMethod(pair.Key, All).Invoke(null, new object[] { game });
            foreach (string name in pair.Value)
                foreach (var p in alerts.GetMethod(name, All).GetParameters())
                {
                    if (p.Name == "__state") continue;
                    if (p.Name == "__instance") { Check(!target.IsStatic && p.ParameterType.IsAssignableFrom(target.DeclaringType), name + " __instance"); continue; }
                    var native = p.Name == "__1" ? target.GetParameters()[1] : target.GetParameters().SingleOrDefault(q => q.Name == p.Name);
                    Check(native != null && p.ParameterType.IsAssignableFrom(native.ParameterType), name + " " + p.Name);
                }
        }
        alerts.GetField("missionIndex", All).SetValue(null, game.GetType("SeaPower.LinearCampaignMission", true).GetField("_index", All));
        Check(alerts.GetField("missionIndex", All).GetValue(null) != null, "mission index");
        alerts.GetField("active", All).SetValue(null, true);
        alerts.GetField("reportTried", All).SetValue(null, true); // needs the game's window library
    }

    // The hooks as the plugin places them at the start of the game. The closing
    // report's class makes window objects when it is first used, so its hook must
    // not be among them.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Installed(Assembly rt, Assembly game)
    {
        Type alerts = rt.GetType("Sest.RuntimeFixes.BaseAlerts", true);
        alerts.GetMethod("Start", All).Invoke(null, new object[] { game, true });
        var hooked = HarmonyLib.Harmony.GetAllPatchedMethods().Where(m => HarmonyLib.Harmony.GetPatchInfo(m).Owners.Contains("io.github.sest-hobby.base-alerts")).Select(m => m.DeclaringType.Name + "." + m.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        string want = "BaseSystem.AddDamage LinearCampaignTaskForceDebriefViewModel.ReadUnlockRows LinearCampaignTaskForceDebriefViewModel.WriteDebriefNoticeRows ObjectBase.setDestroyedFlag SaveLoadManager.LoadTaskforceAarData SaveLoadManager.WriteTaskforceAarData";
        Check(string.Join(" ", hooked) == want, "hooks at the start: " + string.Join(" ", hooked));
    }

    static bool Skip() => false;

    // As in AirfieldPreparationTests: what asks for a Unity object while the
    // game's classes start is told that the game is closing.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Engine()
    {
        var game = typeof(SeaPower.ObjectBase).Assembly;
        game.GetType("SeaPower.Log", true).GetField("_logLevel", All).SetValue(null, Enum.ToObject(game.GetType("SeaPower.LogLevel", true), 0));
        var quitting = typeof(SeaPower.Singleton).GetProperty("Quitting", All);
        quitting.GetSetMethod(true).Invoke(null, new object[] { true });
        new HarmonyLib.Harmony("base-alert-tests").Patch(game.GetType("SeaPower.DamageValues", true).GetMethod("getArmorVsPenValues", All), new HarmonyLib.HarmonyMethod(typeof(BaseAlertTests).GetMethod("Skip", All)));
        RuntimeHelpers.RunClassConstructor(typeof(SeaPower.Globals).TypeHandle);
        quitting.GetSetMethod(true).Invoke(null, new object[] { false });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Callbacks(Assembly rt, Assembly game)
    {
        Type alerts = rt.GetType("Sest.RuntimeFixes.BaseAlerts", true), iniType = game.GetType("SeaPower.IniHandler", true), sideType = game.GetType("SeaPower.Taskforce", true);
        object Run(string name, params object[] a) => alerts.GetMethod(name, All).Invoke(null, a);
        void Active(string after) => Check((bool)alerts.GetField("active", All).GetValue(null), "still on after " + after);
        int inis = 0;
        object Ini() => Activator.CreateInstance(iniType, All, null, new object[] { "base-alert-test-" + ++inis + ".ini" }, null);
        var write = iniType.GetMethod("writeValue", All, null, new[] { typeof(string), typeof(string), typeof(string) }, null);
        var read = iniType.GetMethod("readValue", All, null, new[] { typeof(string), typeof(string), typeof(string), typeof(bool) }, null);
        string text = BaseAlertRules.Write(new[]
        {
            Hit(BaseAlertRules.Kind.AirBase, BaseAlertRules.Side.Enemy, true, "Enclave airfield"), Hit(BaseAlertRules.Kind.AirBase, BaseAlertRules.Side.Enemy, true, "Biak, north"),
            Hit(BaseAlertRules.Kind.AirBase, BaseAlertRules.Side.Ours, false, "RAAF Base Darwin")
        });

        object side = FormatterServices.GetUninitializedObject(sideType), from = Ini(), to = Ini();
        write.Invoke(from, new object[] { "Taskforce2", BaseAlertRules.SaveKey, text });
        Run("AfterLoad", from, side, "Taskforce2");
        Active("a load");
        Run("AfterSave", to, side, "Taskforce2");
        Active("a save");
        Check((string)read.Invoke(to, new object[] { "Taskforce2", BaseAlertRules.SaveKey, "", false }) == text, "a save made, loaded and made again keeps the bases");
        object fresh = Ini();
        Run("AfterLoad", fresh, side, "Taskforce2");
        Run("AfterSave", fresh, side, "Taskforce2");
        Active("a mission without any");
        Check((string)read.Invoke(fresh, new object[] { "Taskforce2", BaseAlertRules.SaveKey, "none", false }) == "none", "nothing written when no base was hit");

        Units(alerts, () => (string)read.Invoke(Saved(), new object[] { "Taskforce2", BaseAlertRules.SaveKey, "none", false }));
        object Saved() { object ini = Ini(); Run("AfterSave", ini, enemy, "Taskforce2"); Active("a hit base"); return ini; }

        // The closing report and what a campaign's debrief keeps, for all sides.
        var manager = FormatterServices.GetUninitializedObject(game.GetType("SeaPower.TaskforceManager", true));
        manager.GetType().GetField("_taskForces", All).SetValue(manager, new List<SeaPower.Taskforce> { SeaPower.Globals._playerTaskforce, enemy });
        manager.GetType().BaseType.GetField("_instance", All).SetValue(null, manager);
        var lines = new List<SeaPower.MissionManager.MissionObjective>();
        Run("AddRows", lines);
        Check(lines.Select(o => o.Text).SequenceEqual(new[] { "Enemy air base destroyed: Enclave airfield", "Enemy port destroyed: Biak and Co" }) && lines.All(o => o.Status == 1 && !o.IsHidden && o._completedScore == 0f), "the closing report's rows");
        object kept = Ini(), mission = FormatterServices.GetUninitializedObject(game.GetType("SeaPower.LinearCampaignMission", true));
        mission.GetType().GetField("_index", All).SetValue(mission, 5);
        Run("AfterDebriefWrite", kept, mission);
        Active("writing a campaign debrief");
        Check(((string)read.Invoke(kept, new object[] { "Mission_5_TaskForceDebrief", BaseAlertRules.SaveKey, "", false })).StartsWith("D:AirBase:Enemy:Enclave%20airfield,"), "the debrief keeps them");

        Type model = game.GetType("SeapowerUI.ViewModels.LinearCampaignTaskForceDebriefViewModel", true);
        object debrief = FormatterServices.GetUninitializedObject(model);
        var rows = model.GetFields(All).Single(f => f.Name.Contains("<UnlockRows>"));
        rows.SetValue(debrief, Activator.CreateInstance(rows.FieldType));
        object state = Ini();
        write.Invoke(state, new object[] { "Mission_3_TaskForceDebrief", BaseAlertRules.SaveKey, text });
        Run("AfterDebriefRead", debrief, state, 3);
        Active("a campaign debrief");
        var shown = ((IEnumerable)rows.GetValue(debrief)).Cast<object>().ToArray();
        string Of(object row, string name) => row.GetType().GetProperty(name).GetValue(row, null).ToString();
        Check(shown.Length == 2 && Of(shown[0], "HeaderText") == "Enemy air base destroyed" && Of(shown[0], "DisplayName") == "Enclave airfield, Biak, north" && Of(shown[0], "IsPositive") == "True", "debrief: enemy bases");
        Check(Of(shown[1], "HeaderText") == "Our runway out" && Of(shown[1], "DisplayName") == "RAAF Base Darwin" && Of(shown[1], "IsPenalty") == "True", "debrief: ours");
        Run("AfterDebriefRead", debrief, state, 4);
        Active("another mission's debrief");
        Check(((IEnumerable)rows.GetValue(debrief)).Cast<object>().Count() == 2, "another mission's debrief has none of them");
    }

    static SeaPower.Taskforce enemy;
    static bool Hostile(ref SeaPower.RelationsState __result) { __result = SeaPower.RelationsState.Hostile; return false; }

    // The callbacks round the game's own damage and destruction calls, on
    // stand-in units: what is told, and what is not.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Units(Type alerts, Func<string> kept)
    {
        new HarmonyLib.Harmony("base-alert-tests").Patch(typeof(SeaPower.Taskforce).GetMethod("RelationshipTo", All), new HarmonyLib.HarmonyMethod(typeof(BaseAlertTests).GetMethod("Hostile", All)));
        T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
        SeaPower.Globals._playerTaskforce = Blank<SeaPower.Taskforce>();
        enemy = Blank<SeaPower.Taskforce>();
        SeaPower.LandUnit Unit(SeaPower.LandUnitParameters.LandUnitSubType type, string name, bool deco = false)
        {
            var unit = Blank<SeaPower.LandUnit>();
            var parameters = Blank<SeaPower.LandUnitParameters>();
            parameters._landUnitSubType = type;
            parameters._unitRoles = new List<SeaPower.ObjectBaseParameters.UnitRoles>();
            if (deco) parameters._unitRoles.Add(SeaPower.ObjectBaseParameters.UnitRoles.Deco);
            unit._obp = parameters;
            typeof(SeaPower.ObjectBase).GetField("_innerTaskforceValue", All).SetValue(unit, enemy);
            typeof(SeaPower.ObjectBase).GetFields(All).Single(f => f.Name == "<Name>k__BackingField").SetValue(unit, new UniRx.ReactiveProperty<string>(name));
            return unit;
        }
        var destroyedField = typeof(SeaPower.ObjectBase).GetField("isDestroyed", All);
        void Destroy(SeaPower.LandUnit unit, bool score = true, SeaPower.TacView.TCEvent what = SeaPower.TacView.TCEvent.Destroyed)
        {
            object[] before = { unit, false };
            alerts.GetMethod("BeforeDestroyed", All).Invoke(null, before);
            destroyedField.SetValue(unit, true);
            alerts.GetMethod("AfterDestroyed", All).Invoke(null, new object[] { unit, score, what, before[1] });
        }
        void Damage(SeaPower.LandUnit unit, SeaPower.BaseSystem system, bool putsOut)
        {
            if (system.Inoperable == null)
            {
                typeof(SeaPower.BaseSystem).GetFields(All).Single(f => f.Name == "<Inoperable>k__BackingField").SetValue(system, new UniRx.ReactiveProperty<bool>(false));
                system._baseObject = unit;
            }
            object[] before = { system, false };
            alerts.GetMethod("BeforeDamage", All).Invoke(null, before);
            if (putsOut) system.Inoperable.Value = true;
            alerts.GetMethod("AfterDamage", All).Invoke(null, new object[] { system, before[1] });
        }
        var field = Unit(SeaPower.LandUnitParameters.LandUnitSubType.AirBase, "Enclave airfield");
        var deck = Blank<SeaPower.FlightDeck>();
        Damage(field, deck, false);
        Check(kept() == "none", "a runway damaged but in use: nothing told");
        Damage(field, deck, true);
        Damage(field, deck, true);
        Check(kept() == "R:AirBase:Enemy:Enclave%20airfield", "runway out, told once");
        Destroy(field);
        Destroy(field);
        Check(kept() == "D:AirBase:Enemy:Enclave%20airfield", "destroyed, told once, in place of the runway");
        Destroy(Unit(SeaPower.LandUnitParameters.LandUnitSubType.SAM, "S-300 launcher"));
        Destroy(Unit(SeaPower.LandUnitParameters.LandUnitSubType.Port, "Scenery", deco: true));
        Destroy(Unit(SeaPower.LandUnitParameters.LandUnitSubType.Port, "Removed"), score: false);
        var rig = Unit(SeaPower.LandUnitParameters.LandUnitSubType.OilRig, "Rig");
        var rigDeck = Blank<SeaPower.FlightDeck>();
        Damage(rig, rigDeck, true);
        Check(kept() == "D:AirBase:Enemy:Enclave%20airfield", "launchers, scenery, removed units and a rig's helipad are not told");
        Destroy(Unit(SeaPower.LandUnitParameters.LandUnitSubType.Port, "Biak & Co"));
        Check(kept().EndsWith(",D:Port:Enemy:Biak%20and%20Co"), "a port, with a name the markup would trip over");
    }

    // Names MNO's own missions give their bases are shown as links.
    static void Names(string campaigns)
    {
        int named = 0;
        foreach (string file in Directory.GetFiles(campaigns, "*.ini", SearchOption.AllDirectories))
            foreach (string line in File.ReadAllLines(file))
            {
                int at = line.IndexOf("NameOverride=", StringComparison.Ordinal);
                if (at < 0 || line.IndexOf("LandUnit", StringComparison.Ordinal) < 0) continue;
                named++;
                Check(BaseAlertRules.SafeInMarkup(line.Substring(at + 13)), Path.GetFileName(file) + ": " + line);
            }
        Check(named > 0, "missions read");
    }
}
