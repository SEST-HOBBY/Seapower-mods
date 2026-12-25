using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using SeaPower;
using SeapowerUI.ViewModels;
using Sest.RuntimeFixes;

// Runtime 1.19 AirfieldPreparation: an airfield's own aircraft in a campaign
// mission's planning screen.
// 1. The rules (AirfieldPreparationRules), every case.
// 2. The binding and the eleven hooks against the game assembly given, each
//    injected parameter matched by Harmony's rules.
// 3. Every mission of MNO's standard campaigns: which player airfields have
//    aircraft of their own, and that the game's own code counts the same.
// 4. The whole way with the game's own code on a real mission: the window is
//    filled, a flight is readied and saved, and the mission that starts has
//    it; with nothing set the mission is unchanged; the player's own aircraft
//    keep the staging airfield.
// Unity, the unit library's text and the campaign's files are stand-ins; what
// the player sees is the PC test's. Args: flat references, candidate
// SEST.RuntimeFixes.dll, MNO's campaigns folder.
// Starts first and names no game type, so that the game's code is loaded from
// a folder whose Unity library answers outside the game.
static class AirfieldPreparationStart
{
    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        string temp = Path.Combine(Path.GetTempPath(), "SEST-airfields-" + Guid.NewGuid().ToString("N"));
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
    static void Go(string folder, string[] args) => AirfieldPreparationTests.Run(folder, args);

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

static class AirfieldPreparationTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Models = "SeapowerUI.ViewModels.";
    static int checks;
    static Assembly rt, game;
    static string temp;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    public static void Run(string refs, string[] args)
    {
        temp = refs;
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        Hooks();
        Fixture();
        string census = Missions(Path.GetFullPath(args[2]));
        Whole(Path.GetFullPath(args[2]));
        Console.WriteLine("Airfield preparation: " + checks + " checks passed (rules; eleven hooks and the game's members on Seapower-Scripts " + Sha(Path.Combine(refs, "Seapower-Scripts.dll")).Substring(0, 8) + "; " + census
            + "; the game's own window, saved plan and mission writer on Southern Watch O7); stand-in unit library, no Unity, nothing drawn, no PC gameplay claim.");
    }

    static string Sha(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static Dictionary<string, string> D(params string[] kv)
    {
        var d = new Dictionary<string, string>();
        for (int i = 0; i < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
        return d;
    }
    static string Join(IEnumerable<KeyValuePair<string, int>> rows) => string.Join(" ", rows.Select(r => r.Key + "=" + r.Value));

    static void Rules()
    {
        Func<string, bool> known = t => t.StartsWith("usaf_") || t.StartsWith("raaf_");
        var own = D("Type", "airfield_small_1", "CustomAirGroup", "True", "usaf_f-16", "Squadron1,8", "raaf_f-35a", "Squadron3,4,Veteran|Default,2|Squadron4,0", "Radius", "Default,5", "Heading", "90", "AddAircraft", "usaf_kc-46|Squadron1,2/usaf_f-16|Squadron1,1|Squadron2,3/bad|x");
        Check(Join(AirfieldPreparationRules.Aircraft(own, new[] { new KeyValuePair<string, int>("raaf_p-8|Default", 9) }, known)) == "usaf_f-16|Squadron1=9 raaf_f-35a|Squadron3=4 raaf_f-35a|Default=2 usaf_kc-46|Squadron1=2 usaf_f-16|Squadron2=3",
            "the mission's own group, with AddAircraft, no unit-file group, no other keys");
        Check(Join(AirfieldPreparationRules.Aircraft(D("Type", "airbase"), new[] { new KeyValuePair<string, int>("raaf_p-8|Default", 9) }, known)) == "raaf_p-8|Default=9", "without one, the unit file's group");
        Check(AirfieldPreparationRules.Aircraft(D("Type", "airbase", "usaf_f-16", "Squadron1,8"), null, known).Count == 0, "a group line counts only with CustomAirGroup=True, as in the game");
        Check(Join(AirfieldPreparationRules.Rows("Random,3")) == "Default=3", "the game loads a Random squadron into Default");
        foreach (string bad in new[] { null, "", "90", "Circle,5", "Squadron1", "Squadron1,x" }) Check(AirfieldPreparationRules.Rows(bad) == null, "not a group line: " + bad);

        var mission = new Dictionary<string, Dictionary<string, string>>
        {
            ["Mission"] = D("PlayerTaskforce", "Taskforce1", "NumberOfTaskforce1LandUnits", "7"),
            ["Taskforce1LandUnit1"] = D("Type", "a"), ["Taskforce1LandUnit2"] = D("Type", "a", "Disabled", "True"), ["Taskforce1LandUnit3"] = D("Type", "a", "FlightDeckDisabled", "true"),
            ["Taskforce1LandUnit4"] = D("Type", "a", "SpawnChance", "0.5"), ["Taskforce1LandUnit5"] = D("Type", "a", "SpawnChance", "1"), ["Taskforce1LandUnit6"] = D("Location", "0,0"),
            ["Taskforce1LandUnit8"] = D("Type", "a"), ["Taskforce2LandUnit1"] = D("Type", "a")
        };
        Check(string.Join(",", AirfieldPreparationRules.PlayerLandUnits(mission)) == "Taskforce1LandUnit1,Taskforce1LandUnit5", "the player's airfields that are sure to be there and working");
        mission["Mission"]["PlayerTaskforce"] = "Taskforce2"; mission["Mission"]["NumberOfTaskforce2LandUnits"] = "1";
        Check(string.Join(",", AirfieldPreparationRules.PlayerLandUnits(mission)) == "Taskforce2LandUnit1", "the player's side is the mission's");

        Func<int, string[], bool> filled = (n, r) => AirfieldPreparationRules.GameFillsStagingAirfield(n, r.Select(x => x.Split('=')).Select(x => new KeyValuePair<string, int>(x[0], int.Parse(x[1]))));
        Check(!filled(0, new string[0]) && filled(4, new string[0]) && !filled(4, new[] { "a|=4" }) && filled(4, new[] { "a|=2", "a|ship=9" }), "the player's own aircraft fill the staging airfield when any are left");
        Check(AirfieldPreparationRules.Delay(3, 4, false, 0, () => 900) == 0 && AirfieldPreparationRules.Delay(4, 4, false, 0, () => 900) == 900 && AirfieldPreparationRules.Delay(4, 4, false, 0, () => 0) == 1 && AirfieldPreparationRules.Delay(5, 4, true, 60, () => 900) == 60,
            "four flights ready, the next half way, a flight the mission set keeps its own time");
        Check(string.Join(",", AirfieldPreparationRules.PlannedHosts(new[] { "TaskForceMode_Mission3_CampaignAirbasePrep_mno_Taskforce1LandUnit2", "TaskForceMode_Mission3_CampaignAirbasePrep_Guam", "TaskForceMode_Mission31_CampaignAirbasePrep_mno_Taskforce1LandUnit4", "TaskForceMode_Mission3_AirbasePrep" }, 3)) == "Taskforce1LandUnit2",
            "only this mission's plans, only MNO's");
    }

    static Type Feature => rt.GetType("Sest.RuntimeFixes.AirfieldPreparation", true);
    static object Call(string name, params object[] a)
    {
        try { return Feature.GetMethod(name, All).Invoke(null, a); }
        catch (TargetInvocationException e) { throw new Exception(name + ": " + e.InnerException, e.InnerException); }
    }

    static void Hooks()
    {
        Call("Bind", game);
        var targets = (Array)Call("Targets", game);
        Check(targets.Length == 11, "eleven hooks");
        foreach (object row in targets)
        {
            var target = (MethodInfo)row.GetType().GetField("Item1").GetValue(row);
            for (int k = 2; k <= 4; k++)
            {
                string name = (string)row.GetType().GetField("Item" + k).GetValue(row);
                if (name == null) continue;
                var patch = Feature.GetMethod(name, All);
                Check(patch != null && patch.IsStatic && (patch.ReturnType == typeof(void) || (k == 2 && patch.ReturnType == typeof(bool))), "AirfieldPreparation." + name);
                foreach (var p in patch.GetParameters())
                {
                    Type pt = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
                    string where = name + "(" + p.Name + ") on " + target.DeclaringType.Name + "." + target.Name;
                    if (p.Name == "__instance") { Check(!target.IsStatic && pt.IsAssignableFrom(target.DeclaringType), where); continue; }
                    if (p.Name == "__result") { Check(pt == target.ReturnType, where); continue; }
                    var tp = target.GetParameters().SingleOrDefault(x => x.Name == p.Name);
                    Check(tp != null, where + " exists in the game");
                    Type tt = tp.ParameterType.IsByRef ? tp.ParameterType.GetElementType() : tp.ParameterType;
                    Check(p.ParameterType.IsByRef ? pt == tt && tp.ParameterType.IsByRef : pt.IsAssignableFrom(tt), where);
                }
            }
        }
    }

    // ----- stand-ins -----

    static readonly Harmony fixture = new Harmony("sest.tests.airfields");
    static IniHandler campaignIni, stateIni, authoredIni;
    static LinearCampaignTaskForceSnapshot force = LinearCampaignTaskForceSnapshot.Empty;
    static IReadOnlyDictionary<string, int> reserved = new Dictionary<string, int>();
    static string[] LoadsOf(string type) => type == "usaf_f-16cm-bl52d" ? new[] { "Empty", "AirToAir", "SEAD", "Strike", "Default" } : new[] { "Default", "Strike" };

    static void Replace(MethodBase target, string with) => fixture.Patch(target ?? throw new Exception("no target for " + with), prefix: new HarmonyMethod(typeof(AirfieldPreparationTests).GetMethod(with, All)));
    static MethodInfo M(string type, string name, int count = -1) => game.GetType(type, true).GetMethods(All).Single(m => m.Name == name && (count < 0 || m.GetParameters().Length == count));
    static bool Skip() => false;
    static bool CampaignIs(ref IniHandler __result) { __result = campaignIni; return false; }
    static bool StateIs(ref IniHandler __result) { __result = stateIni; return false; }
    static bool AuthoredIs(ref IniHandler __result) { __result = authoredIni; return false; }
    static bool ForceIs(ref LinearCampaignTaskForceSnapshot __result) { __result = force; return false; }
    static bool ReservedIs(ref IReadOnlyDictionary<string, int> __result) { __result = reserved; return false; }
    static bool Yes(ref bool __result) { __result = true; return false; }
    static bool Words(string fallback, ref string __result) { __result = fallback; return false; }
    static bool Text(string key, ref string __result) { __result = key; return false; }
    static bool Unit(string unitType, string variantReference, ref string displayName, ref string variantDisplayName, ref string className, ref string typeName, ref string typeAbbreviation, ref string nation, ref string nationFlag, ref string description, ref int serviceEntryYear, ref int serviceExitYear)
    {
        displayName = unitType; variantDisplayName = unitType + " " + variantReference;
        className = typeName = typeAbbreviation = nation = nationFlag = description = "";
        serviceEntryYear = serviceExitYear = 0;
        return false;
    }
    static bool LoadoutsAre(string unitType, ref System.Collections.ObjectModel.ReadOnlyCollection<LinearCampaignTaskForceLoadoutOption> __result)
    {
        __result = LoadsOf(unitType).Select(n => { var o = (LinearCampaignTaskForceLoadoutOption)FormatterServices.GetUninitializedObject(typeof(LinearCampaignTaskForceLoadoutOption)); Set(o, "Reference", n); Set(o, "DisplayName", n); return o; }).ToList().AsReadOnly();
        return false;
    }
    static bool CallsignsAre(ref IEnumerable<string> __result) { __result = new[] { "VIPER" }; return false; }

    static void Set(object o, string name, object value)
    {
        for (Type t = o as Type ?? o.GetType(); t != null; t = t.BaseType)
            foreach (string n in new[] { name, "<" + name + ">k__BackingField" })
                if (t.GetField(n, All) is FieldInfo f) { f.SetValue(o is Type ? null : o, value); return; }
        throw new MissingFieldException(name);
    }
    static object Get(object o, string name)
    {
        for (Type t = o.GetType(); t != null; t = t.BaseType)
        {
            if (t.GetProperty(name, All) is PropertyInfo p) return p.GetValue(o, null);
            if (t.GetField(name, All) is FieldInfo f) return f.GetValue(o);
        }
        throw new MissingMemberException(name);
    }
    static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    static readonly Dictionary<(string, string), (int, SimpleObjectParameters)> units = new Dictionary<(string, string), (int, SimpleObjectParameters)>();

    static void Fixture()
    {
        Set(game.GetType("SeaPower.Log", true), "_logLevel", System.Enum.ToObject(game.GetType("SeaPower.LogLevel", true), 0));
        // The game's Unity objects are not there; what asks for one while its
        // classes start is told that the game is closing.
        Set(typeof(Singleton), "Quitting", true);
        Replace(M("SeaPower.DamageValues", "getArmorVsPenValues"), "Skip");
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Globals).TypeHandle);
        Set(typeof(Singleton), "Quitting", false);
        Replace(M(Models + "LinearCampaignTaskForceModeRules", "OpenCampaignIni"), "CampaignIs");
        Replace(M(Models + "LinearCampaignTaskForceModeRules", "OpenCampaignStateIni"), "StateIs");
        Replace(M(Models + "LinearCampaignAirfieldAssessmentDefinition", "ExistingState"), "StateIs");
        Replace(M(Models + "LinearCampaignTaskForceMissionGenerator", "OpenAuthoredMission"), "AuthoredIs");
        Replace(M(Models + "LinearCampaignTaskForceMissionGenerator", "GetAirTaskingReservations"), "ReservedIs");
        Replace(M(Models + "LinearCampaignMapViewModel", "GetSelectedMissionTaskForceSnapshot"), "ForceIs");
        Replace(M(Models + "LinearCampaignMapViewModel", "GetSelectedMissionDeploymentSnapshot"), "ForceIs");
        Replace(M(Models + "LinearCampaignMapViewModel", "get_IsTaskForceModeCampaign"), "Yes");
        Replace(M(Models + "LinearCampaignTaskForceBuilderRosterItem", "ResolveMetadata"), "Unit");
        Replace(M(Models + "LinearCampaignTaskForceUnitLookup", "GetUnlockedLoadoutOptions", 2), "LoadoutsAre");
        Replace(M(Models + "LinearCampaignTaskForceAirbasePrepViewModel", "L", 2), "Words");
        Replace(M(Models + "LinearCampaignTaskForceAirbasePrepViewModel", "ResolveCallsigns"), "CallsignsAre");
        var provider = Bare<UnitMetadataProvider>();
        Set(provider, "_started", true);
        Set(provider, "UnitData", units);
        Set(typeof(Singleton<UnitMetadataProvider>), "_instance", provider);
        var language = Bare<LanguageResourceHandler>();
        Set(typeof(Singleton<FileManager>), "_instance", Bare<FileManager>());
        Replace(typeof(Utils).GetMethod("openIniFile", new[] { typeof(string), typeof(string), typeof(bool), typeof(bool) }), "FromTheFolder");
        Set(typeof(Singleton<LanguageResourceHandler>), "_instance", language);
        foreach (var get in typeof(LanguageResourceHandler).GetMethods(All).Where(m => m.Name == "getText" && m.ReturnType == typeof(string) && m.GetParameters().Any(p => p.Name == "key"))) Replace(get, "Text");
        Type campaign = game.GetType("SeaPower.LinearCampaign", true);
        Set(typeof(Singleton<>).MakeGenericType(campaign), "_instance", FormatterServices.GetUninitializedObject(campaign));
        // Reads the campaign's folder for the airbases a campaign may define; MNO's define none.
        Replace(M(Models + "LinearCampaignAirbaseRuntime", "ValidateCompletion"), "Yes");
        Replace(M("SeaPower.LinearCampaign", "SaveCampaignPersistentData"), "Skip");
        Replace(M("SeaPower.IniHandler", "saveFile"), "Skip");
    }

    static int files;
    static IniHandler Open(string path)
    {
        var ini = new IniHandler("sest-airfields-" + (++files) + ".ini");
        string section = null;
        foreach (string raw in path == null ? new string[0] : File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line.StartsWith("//")) continue;
            if (line[0] == '[') { section = line.Substring(1, line.IndexOf(']') - 1); if (!ini.Data.ContainsKey(section)) ini.Data[section] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); continue; }
            int eq = line.IndexOf('=');
            if (section == null || eq < 1) continue;
            string value = line.Substring(eq + 1);
            foreach (string comment in new[] { "//", "#" }) { int at = value.IndexOf(comment, StringComparison.Ordinal); if (at >= 0) value = value.Substring(0, at); }
            ini.Data[section][line.Substring(0, eq).Trim()] = value.Trim();
        }
        return ini;
    }
    static string Dump(IniHandler ini) => string.Join("\n", ini.Data.Select(s => "[" + s.Key + "]\n" + string.Join("\n", s.Value.Select(p => p.Key + "=" + p.Value))));

    static List<(string section, List<KeyValuePair<string, int>> aircraft)> Hosts(IniHandler mission, IniHandler state)
        => ((IEnumerable)Call("Hosts", mission, state)).Cast<object>().Select(h => ((string)Get(h, "Section"), (List<KeyValuePair<string, int>>)Get(h, "Aircraft"))).ToList();

    static readonly System.Text.RegularExpressions.Regex Group = new System.Text.RegularExpressions.Regex(@"^(Squadron\d+|Default|Random),\d+");

    // The unit library as far as this mission needs it: every type an air group
    // line names, and a group of four for the airfields that use their unit file's.
    static int Library(IniHandler mission, string player)
    {
        int fromFile = 0;
        foreach (var unit in mission.Data.Where(s => s.Key.StartsWith(player + "LandUnit") && s.Value.ContainsKey("Type")))
        {
            foreach (var line in unit.Value.Where(l => Group.IsMatch(l.Value))) units[("aircraft", line.Key)] = (1, Bare<SimpleObjectParameters>());
            string type = unit.Value["Type"];
            bool air = type.IndexOf("airbase", StringComparison.OrdinalIgnoreCase) >= 0 || type.IndexOf("airfield", StringComparison.OrdinalIgnoreCase) >= 0;
            var land = Bare<SimpleObjectParameters>();
            units[("aircraft", "test_from_file")] = (1, Bare<SimpleObjectParameters>());
            object info = new VariantInfo();
            Set(info, "OnboardAircraftInfos", air ? new List<OnboardAircraftInfo> { new OnboardAircraftInfo("test_from_file", "Default", 4) } : new List<OnboardAircraftInfo>());
            land._variants = new Dictionary<string, VariantInfo> { ["Default"] = (VariantInfo)info };
            units[("land_units", type)] = (1, land);
            if (air && !(unit.Value.TryGetValue("CustomAirGroup", out var own) && own == "True")) fromFile++;
        }
        return fromFile;
    }

    static string Missions(string campaigns)
    {
        int missions = 0, airfields = 0, aircraft = 0, withoutPrep = 0, own = 0;
        foreach (string file in Directory.GetFiles(campaigns, "campaign.ini", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
        {
            var campaign = Open(file);
            foreach (var row in campaign.Data.Where(s => s.Value.ContainsKey("MissionFile")).ToList())
            {
                string path = Path.Combine(campaigns, "..", row.Value["MissionFile"].Replace('\\', '/'));
                Check(File.Exists(path), row.Value["MissionFile"] + " is there");
                var mission = Open(path);
                string player = mission.Data["Mission"]["PlayerTaskforce"];
                Library(mission, player);
                var hosts = Hosts(mission, Open(null));
                missions++;
                if (hosts.Count == 0) continue;
                airfields += hosts.Count;
                if (!(row.Value.TryGetValue("TaskForceModeAirbasePrepAvailable", out var prep) && prep == "True")) withoutPrep++;
                // The game's own reader of the copy the window gets.
                var listType = Feature.GetNestedType("Host", All);
                var typed = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(listType));
                foreach (object h in (IEnumerable)Call("Hosts", mission, Open(null))) typed.Add(h);
                string before = Dump(mission);
                var copy = (IniHandler)Call("Copy", mission, typed, "campaign-airbase-prep-preview-" + (++files) + ".ini");
                Check(Dump(mission) == before, Path.GetFileName(path) + ": the mission itself is not touched by the planning copy");
                foreach (var host in hosts)
                {
                    var counted = (Dictionary<string, int>)M(Models + "CampaignAirbasePreparation", "HostAircraft").Invoke(null, new object[] { copy, host.section });
                    Check(counted.Count == host.aircraft.Count && host.aircraft.All(a => counted[a.Key] == a.Value), Path.GetFileName(path) + " " + host.section + ": the game counts what MNO found: " + Join(host.aircraft));
                    aircraft += host.aircraft.Where(a => !a.Key.StartsWith("test_")).Sum(a => a.Value);
                    if (mission.Data[host.section].TryGetValue("CustomAirGroup", out var c) && c == "True") own++;
                }
                // No airfield with an air group line is missed.
                foreach (var unit in mission.Data.Where(s => s.Key.StartsWith(player + "LandUnit") && s.Value.TryGetValue("CustomAirGroup", out var c) && c == "True" && s.Value.Values.Any(v => Group.IsMatch(v))))
                    Check(hosts.Any(h => h.section == unit.Key), Path.GetFileName(path) + " " + unit.Key + " has aircraft and is shown");
            }
        }
        Check(missions > 50 && airfields > 20 && own > 0 && withoutPrep > 0, "MNO's campaigns read: " + missions + " missions, " + airfields + " airfields, " + own + " own groups, " + withoutPrep);
        return missions + " missions of MNO's standard campaigns, " + airfields + " player airfields with aircraft in them (" + own + " with a group of the mission's own, " + aircraft + " aircraft), " + withoutPrep + " missions where the game offers no preparation";
    }

    static readonly Type Pair = typeof(List<KeyValuePair<LinearCampaignAirfieldAssessmentDefinition, string>>);

    static (bool result, IniHandler preview, List<KeyValuePair<LinearCampaignAirfieldAssessmentDefinition, string>> hosts) Resolve(LinearCampaignMapViewModel map, bool given = false)
    {
        object[] a = { map, null, new List<KeyValuePair<LinearCampaignAirfieldAssessmentDefinition, string>>(), given };
        Call("AfterResolve", a);
        Check((bool)Feature.GetField("active", All).GetValue(null), "no fault on the way: " + log);
        return ((bool)a[3], (IniHandler)a[1], (List<KeyValuePair<LinearCampaignAirfieldAssessmentDefinition, string>>)a[2]);
    }

    static StringWriter log = new StringWriter();

    static void Whole(string campaigns)
    {
        campaignIni = Open(Path.Combine(campaigns, "sest-southern-watch", "campaign.ini"));
        var row = campaignIni.Data.First(s => s.Value.TryGetValue("MissionFile", out var f) && f.Contains("O7 "));
        int index = int.Parse(row.Key.Substring("Mission".Length));
        string path = Path.Combine(campaigns, "..", row.Value["MissionFile"].Replace('\\', '/'));
        authoredIni = Open(path);
        stateIni = Open(null);
        Library(authoredIni, "Taskforce1");
        var mission = FormatterServices.GetUninitializedObject(game.GetType("SeaPower.LinearCampaignMission", true));
        Set(mission, "_index", index);
        var map = Bare<LinearCampaignMapViewModel>();
        GC.SuppressFinalize(map);
        Set(map, "_selectedMission", mission);
        Set(map, "_landAirbase", Activator.CreateInstance(game.GetType(Models + "LinearCampaignTaskForceAirbaseStagingInfo", true), true));
        Replace(M("SeaPower.LinearCampaignEvent", "get_IsUnlocked"), "Yes");
        var console = Console.Out;
        Console.SetOut(log);
        try
        {
            Call("Start", game, false);
            Check(!(bool)Feature.GetField("active", All).GetValue(null) && !Harmony.GetAllPatchedMethods().Any(m => Harmony.GetPatchInfo(m).Owners.Contains("io.github.sest-hobby.airfield-preparation")) && log.ToString().Contains("AirfieldPreparation=0"), "switched off: nothing patched, one line says so: " + log);
            Call("Start", game, true);
            Check((bool)Feature.GetField("active", All).GetValue(null), "installed, the eleven hooks applied by Harmony: " + log);
            Way(map, mission, index, path);
        }
        finally { Console.SetOut(console); }
        Check(!log.ToString().Contains((string)Feature.GetField("StoppedText", All).GetRawConstantValue()), "nothing stopped: " + log);
    }

    static void WriteFile(string path, params string[] lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(temp, path)));
        File.WriteAllLines(Path.Combine(temp, path), lines);
    }
    // The game's paths start with a slash, which off Windows is a full path.
    static bool FromTheFolder(ref string rootPath, string name, ref IniHandler __result)
    {
        rootPath = temp + rootPath;
        return File.Exists(rootPath + name);
    }

    // Stand-in files, read by the game's own loadout and magazine readers: a
    // strip with 900 points and two torpedoes and no anti-radar missiles.
    static void Arms()
    {
        WriteFile("land_units/airfield_small_1.ini", "[FlightDeck]", "FlightDeck_AmmoCapacity=900/1000   // points", "FlightDeck_NumberOfAccountableAmmunitionCategories=1", "FlightDeck_AccountableAmmunitionCategory_1=AirTorpedo,2/4");
        WriteFile("land_units/airfield_small_1_variants.ini", "[Default]", "Nation=US");
        WriteFile("ammunition/test_aam.ini", "[General]", "Type=Missile", "AmmoPoints=100");
        WriteFile("ammunition/test_bomb.ini", "[General]", "Type=Bomb", "AmmoPoints=50");
        WriteFile("ammunition/test_arm.ini", "[General]", "Type=Missile", "SupplyCategory=ARM");
        WriteFile("aircraft/usaf_f-16cm-bl52d.ini", "[WeaponSystems]", "NumberOfWeaponSystems=1", "AvailableLoadouts=Empty,AirToAir,SEAD,Strike,Default", "[WeaponSystem1]", "Type=Hardpoint", "NumberOfStations=2",
            "[WeaponSystem1Empty]", "ReadyUpTime=30", "[WeaponSystem1Default]", "ReadyUpTime=30", "[WeaponSystem1AirToAir]", "Station1=test_aam", "Station2=test_aam", "[WeaponSystem1SEAD]", "Station1=test_aam", "Station2=test_arm", "[WeaponSystem1Strike]", "Station1=test_bomb", "Station2=test_bomb");
        WriteFile("aircraft/raaf_f-35a.ini", "[WeaponSystems]", "NumberOfWeaponSystems=1", "AvailableLoadouts=Default,Strike", "[WeaponSystem1]", "Type=Hardpoint", "NumberOfStations=2", "[WeaponSystem1Default]", "ReadyUpTime=30", "[WeaponSystem1Strike]", "Station1=test_aam", "Station2=test_bomb");
    }

    static FlightDeck Deck()
    {
        var deck = Bare<FlightDeck>();
        deck._accountableAmmunition = new Dictionary<string, int>();
        deck._accountableAmmunitionCapacity = new Dictionary<string, int>();
        return deck;
    }
    static Dictionary<string, Loadout> LoadoutsOf(string type) => Utils.GetLoadouts(Utils.openIniFile("/aircraft", "/" + type + ".ini"));

    // What the window lets the player ready is what the mission's flight deck
    // can launch, flight by flight.
    static void Stock(LinearCampaignTaskForceAirbasePrepViewModel window, Action<string, string, int> ready)
    {
        Func<string, LinearCampaignTaskForceAirbasePrepAircraftType> pick = type => window.SelectedAircraftType = window.AircraftTypes.First(t => t.UnitType == type);
        Func<string> offered = () => string.Join(",", window.DisplayedLoadouts.Select(l => l.Name));
        var deck = Deck();
        deck.LoadFlightDeckMagazine(Utils.openIniFile("/land_units", "/airfield_small_1.ini"), "FlightDeck");
        Check(deck._currentAmmo == 900 && deck._accountableAmmunition["AirTorpedo"] == 2, "the game reads the strip's stock: " + deck._currentAmmo + "/" + deck._ammoCapacity + " " + string.Join(",", deck._accountableAmmunition));
        Action<string> same = when =>
        {
            foreach (string type in new[] { "usaf_f-16cm-bl52d", "raaf_f-35a" })
            {
                pick(type);
                foreach (var loadout in LoadoutsOf(type).Values)
                {
                    var shown = window.DisplayedLoadouts.FirstOrDefault(l => l.Name == loadout.Name);
                    Check((shown != null) == deck.CanLaunchVehicle(loadout, 1), when + ": " + type + " " + loadout.Name + " is offered when the flight deck can arm it");
                    if (shown == null) continue;
                    window.SelectedLoadout = shown;
                    foreach (int n in window.AssignedVariants.ToList()) { window.Assigned = n; Check(window.ReadyAirVehicle.CanExecute(null) == deck.CanLaunchVehicle(loadout, n), when + ": " + n + " " + type + " " + loadout.Name); }
                }
            }
        };
        Action<string, string, int> take = (type, name, n) => { ready(type, name, n); deck._currentAmmo -= LoadoutsOf(type)[name]._ammoPoints * n; };
        pick("raaf_f-35a"); pick("usaf_f-16cm-bl52d");
        Check(offered() == "Empty,AirToAir,Strike,Default" && window.SelectedLoadout.Name == "AirToAir", "no anti-radar loadout where there are no such missiles, and the first armed one is chosen: " + offered() + " / " + window.SelectedLoadout.Name);
        Check(window.HasAmmunitionBases && window.AmmunitionBases[0].Ammunition.Count == 2, "the airfield's stock is in the window");
        same("nothing readied");
        take("usaf_f-16cm-bl52d", "Strike", 4);
        same("four with bombs");
        pick("raaf_f-35a"); pick("usaf_f-16cm-bl52d");
        window.SelectedLoadout = window.DisplayedLoadouts.First(l => l.Name == "Empty");
        take("raaf_f-35a", "Strike", 2);
        same("200 points left");
        take("raaf_f-35a", "Strike", 1);
        same("50 points left");
        pick("usaf_f-16cm-bl52d");
        Check(offered() == "Empty,Default", "with the stock gone only the unarmed ones are left: " + offered());
        window.FlightDeckStatus[0].RemoveGroupFromFlightDeckCommand.Execute(null);
        deck._currentAmmo += 400;
        same("the bombs given back");

        // An airfield whose files name no stock gets the game's made-up one.
        var vehicles = new TrulyObservableCollection<VehicleTypeOnBoard>();
        foreach (var row in new[] { ("usaf_f-16cm-bl52d", 8), ("raaf_f-35a", 4) })
        {
            var vehicle = Bare<VehicleTypeOnBoard>();
            Set(vehicle, "_loadouts", new System.Collections.ObjectModel.ObservableCollection<Loadout>(LoadoutsOf(row.Item1).Values));
            Set(vehicle, "_numbers", row.Item2);
            vehicles.Add(vehicle);
        }
        var made = Deck();
        made._vehiclesOnBoard = vehicles;
        Set(made, "_elevators", new List<Elevator>());
        // It goes on to the airfield's roles, which are not there.
        try { made.CheckForEmptyHangars(); } catch (NullReferenceException) { }
        var mine = AirfieldPreparationRules.StockFor(new[] { "usaf_f-16cm-bl52d", "raaf_f-35a" }.Select((t, i) => (i == 0 ? 8 : 4, LoadoutsOf(t).Values.Select(l => (l.Name, l._ammoPoints, (IDictionary<string, int>)l._accountableAmmunition)))));
        Check(made._ammoCapacity > 0 && made._ammoCapacity == mine.points && made._accountableAmmunitionCapacity["ARM"] == 8 && mine.counted.Count == 1 && mine.counted["ARM"] == 8, "the same made-up stock: " + made._ammoCapacity + " / " + mine.points);
    }

    static void Way(LinearCampaignMapViewModel map, object mission, int index, string path)
    {
        Arms();
        // The map asks first, then the window opens.
        Feature.GetField("asking", All).SetValue(null, true);
        var asked = Resolve(map);
        Feature.GetField("asking", All).SetValue(null, false);
        Check(asked.result && asked.preview == null && asked.hosts.Count == 3, "Air Ops is offered, without a copy of the mission");
        var opened = Resolve(map);
        Check(opened.result && opened.preview != null && opened.hosts.Select(h => h.Value).SequenceEqual(new[] { "Taskforce1LandUnit1", "Taskforce1LandUnit2", "Taskforce1LandUnit3" }), "the airfields of Southern Watch O7 and its drone team");
        Check(!Resolve(map, true).hosts.Any(), "a campaign with airbases of its own keeps the game's list");
        opened = Resolve(map);

        // The game's window, from its own constructor to its own Ready button.
        var window = new LinearCampaignTaskForceAirbasePrepViewModel(null);
        var host = opened.hosts[1];
        typeof(LinearCampaignTaskForceAirbasePrepViewModel).GetMethod("LoadCampaignAirbase", All).Invoke(window, new object[] { mission, opened.preview, host.Value, host.Key });
        Check(window.AircraftTypes.Count >= 5 && window.AircraftTypes.Any(t => t.UnitType == "usaf_f-16cm-bl52d" && t.Numbers == 8), "the airfield's aircraft are in the window: " + string.Join(" ", window.AircraftTypes.Select(t => t.UnitType + "=" + t.Numbers)));
        Check(window.ReadySlots == 4 && window.InProgressSlots == 2 && !string.IsNullOrEmpty(window.AirbaseName), "four flights ready, two half way at " + window.AirbaseName);
        Action<string, string, int> ready = (type, loadout, n) =>
        {
            window.SelectedAircraftType = window.AircraftTypes.First(t => t.UnitType == type);
            window.SelectedLoadout = window.DisplayedLoadouts.First(l => l.Name == loadout);
            window.Assigned = n;
            Check(window.ReadyAirVehicle.CanExecute(null), "Ready can be pressed for " + n + " " + type);
            window.ReadyAirVehicle.Execute(null);
        };
        string plan = "TaskForceMode_Mission" + index + "_CampaignAirbasePrep_mno_Taskforce1LandUnit2";
        Check(!stateIni.Data.ContainsKey(plan), "nothing is saved before the player sets something");

        // Nothing set: the mission starts as it is.
        var untouched = Open(path);
        string before = Dump(untouched);
        Launch(untouched, index);
        Check(Dump(untouched) == before && !NeedsCopy(untouched, mission), "nothing set: the starting mission is unchanged, and no copy is asked for");

        ready("usaf_f-16cm-bl52d", "Strike", 4);
        ready("usaf_f-16cm-bl52d", "Default", 2);
        ready("raaf_f-35a", "Strike", 2);
        ready("usn_ea-18g", "Default", 1);
        ready("usn_p8", "Default", 1);
        Check(window.FlightDeckStatus.Count == 5 && window.AircraftTypes.First(t => t.UnitType == "usaf_f-16cm-bl52d").Numbers == 2, "five flights, two F-16s left");
        Check(stateIni.Data[plan]["ReadyUpTasks"] == "5" && stateIni.Data[plan]["ReadyUpTask1"].StartsWith("usaf_f-16cm-bl52d,Squadron1,Strike,4,"), "the plan is saved in the campaign: " + stateIni.Data[plan]["ReadyUpTask1"]);

        // It is there again when the window is opened anew.
        var again = Resolve(map);
        var second = new LinearCampaignTaskForceAirbasePrepViewModel(null);
        typeof(LinearCampaignTaskForceAirbasePrepViewModel).GetMethod("LoadCampaignAirbase", All).Invoke(second, new object[] { mission, again.preview, host.Value, host.Key });
        Check(second.FlightDeckStatus.Count == 5, "the flights are there when the window opens again");

        // The mission that starts.
        var starting = Open(path);
        Check(NeedsCopy(starting, mission), "a mission the game starts from its own file gets a copy now");
        Launch(starting, index);
        var field = starting.Data["Taskforce1LandUnit2"];
        Check(field["FlightDeck_ReadyUpTasks"] == "5" && field["FlightDeck_ReadyUpTask1"] == "usaf_f-16cm-bl52d,Squadron1,Strike,4,0" && field["FlightDeck_ReadyUpTask4"].EndsWith(",1,0") && field["FlightDeck_ReadyUpTask5"] == "usn_p8," + field["FlightDeck_ReadyUpTask5"].Split(',')[1] + ",Default,1,900",
            "the mission has the flights, the fifth half way: " + field["FlightDeck_ReadyUpTask1"] + " / " + field["FlightDeck_ReadyUpTask5"]);
        Check(field["usaf_f-16cm-bl52d"] == untouched.Data["Taskforce1LandUnit2"]["usaf_f-16cm-bl52d"], "the airfield's group itself is as the mission wrote it");
        foreach (string key in field.Keys.Where(k => k.StartsWith("FlightDeck_ReadyUpTask") || k == "FlightDeck_SuppressDefaultASWPreparation").ToList()) field.Remove(key);
        Check(Dump(starting) == before, "nothing else in the mission changed");

        // Another mission, and the game's own aircraft in place.
        var other = Open(path);
        Launch(other, index + 1);
        Check(Dump(other) == before, "a plan is for its own mission only");
        var taken = Open(path);
        taken.writeValue("Taskforce1LandUnit2", "CampaignResetAirGroup", true);
        string was = Dump(taken);
        Launch(taken, index);
        Check(Dump(taken) == was, "an airfield the game filled with the player's own aircraft is left to the game");

        // Aircraft the player bought and gave to no ship take the staging airfield.
        campaignIni.Data["Mission" + index]["TaskForceModeMissionGenerationType"] = "Generated";
        force = new LinearCampaignTaskForceSnapshot("TF", new[] { new LinearCampaignTaskForceBuilderRosterItem("aircraft", "usaf_f-16cm-bl52d", "Aircraft", "Squadron1", 0, false, "Default", 4) });
        var left = Resolve(map);
        Check(left.hosts.Count == 2 && left.hosts.All(h => h.Value != "Taskforce1LandUnit1"), "with aircraft of the player's own, the staging airfield stays the game's: " + string.Join(",", left.hosts.Select(h => h.Value)));
        force = LinearCampaignTaskForceSnapshot.Empty;
        Check(Resolve(map).hosts.Count == 3, "without any, all are offered");

        // The player clears the airfield.
        second.ClearCommand.Execute(null);
        var cleared = Open(path);
        Launch(cleared, index);
        Check(stateIni.Data[plan]["ReadyUpTasks"] == "0" && cleared.Data["Taskforce1LandUnit2"]["FlightDeck_ReadyUpTasks"] == "0", "cleared means none ready, as in the game's own window");

        Stock(second, (type, loadout, n) =>
        {
            second.SelectedAircraftType = second.AircraftTypes.First(t => t.UnitType == type);
            second.SelectedLoadout = second.DisplayedLoadouts.First(l => l.Name == loadout);
            second.Assigned = n;
            Check(second.ReadyAirVehicle.CanExecute(null), "Ready can be pressed for " + n + " " + type + " " + loadout);
            second.ReadyAirVehicle.Execute(null);
        });
        Check(!log.ToString().Contains("stopped"), "no fault on the way: " + log);
    }

    // The game's own preparation of a starting mission, with MNO's hook on it.
    static void Launch(IniHandler mission, int index)
    {
        var prepare = typeof(LinearCampaignAirbaseRuntime).GetMethods(All).Single(m => m.Name == "Prepare" && m.GetParameters().Length == 8);
        string plain = Dump(mission);
        object[] preview = { mission, campaignIni, stateIni, null, null, index, true, true }, start = { mission, campaignIni, stateIni, null, null, index, true, false };
        Check((bool)prepare.Invoke(null, preview) && Dump(mission) == plain, "a preview writes nothing");
        Check((bool)prepare.Invoke(null, start), "the game prepares the mission");
    }

    static bool NeedsCopy(IniHandler file, object mission)
    {
        Call("BeforeAuthoredLaunch", mission);
        bool needs = (bool)M(Models + "LinearCampaignTaskForceMissionGenerator", "RequiresJoinTaskForceLaunchCopy").Invoke(null, new object[] { file });
        Call("EndAuthoredLaunch");
        Check(!(bool)M(Models + "LinearCampaignTaskForceMissionGenerator", "RequiresJoinTaskForceLaunchCopy").Invoke(null, new object[] { file }), "outside a start the game's answer stands");
        return needs;
    }
}
