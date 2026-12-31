using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Sest.RuntimeFixes;

// A face for the commander of a Task Force campaign (TaskForcePortrait.cs):
// the rules (TaskForcePortraitRules: a nation's faces, the one shown first,
// the saved one, the step round, the first name that goes with a face), the
// option, the faces every nation an MNO campaign offers has in the
// pack, the real hooks on the game's real code, and every member of the game,
// the interface engine and Unity the feature uses. Args: flat references,
// candidate SEST.RuntimeFixes.dll, sest_runtime.ini, the pack's
// gco_commanders folder, the folder of the campaigns, [another build's
// Seapower-Scripts.dll].
// Drawing the window needs the engine's native library: not run here.
static class TaskForcePortraitTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static Tuple<string, string, bool> F(string navy, string file, bool woman = false) => Tuple.Create(navy, file, woman);

    static void Rules()
    {
        var all = new List<Tuple<string, string, bool>>
        {
            F("ran", "mno_ran_01.jpg"), F("ran", "mno_ran_02.jpg"), F("usn", "mno_usn_01.jpg"), F("ran", "mno_ran_03.jpg", true),
            F("ran", "mno_ran_02.jpg"), F("ran", "../evil.jpg"), F("ran", "usn_01.png"), F("ran", null), null, F("rtn", "mno_rtn_01.jpg", true),
        };
        var ran = TaskForcePortraitRules.Pool(all, "Australia");
        Check(ran.Select(f => f.File).SequenceEqual(new[] { "mno_ran_01.jpg", "mno_ran_02.jpg", "mno_ran_03.jpg" }) && ran[2].Woman && !ran[0].Woman,
            "a nation's faces are its navy's, each once, in order, and only MNO's own file names");
        Check(TaskForcePortraitRules.Pool(all, " australia ").Count == 3 && TaskForcePortraitRules.Pool(all, "Atlantis").Count == 0
            && TaskForcePortraitRules.Pool(all, null).Count == 0 && TaskForcePortraitRules.Pool(null, "Australia").Count == 0, "the nation is read whatever its case; an unknown one has no face");
        Check(TaskForcePortraitRules.NavyOf("Russia") == "soviet" && TaskForcePortraitRules.NavyOf("NewZealand") == "rnzn" && TaskForcePortraitRules.NavyOf("South_Korea") == "rokn", "nations by the game's own names");

        int first = TaskForcePortraitRules.First(ran, "Morgan Reid");
        Check(first >= 0 && first < 2 && first == TaskForcePortraitRules.First(ran, " morgan reid "), "the first face is a man's and the same for a name");
        Check(Enumerable.Range(0, 40).Select(i => TaskForcePortraitRules.First(ran, "Name " + i)).Distinct().Count() == 2, "other names get other faces");
        Check(TaskForcePortraitRules.First(TaskForcePortraitRules.Pool(all, "Thailand"), "x") == 0, "a navy with only women's faces shows one of them");
        Check(TaskForcePortraitRules.First(new List<TaskForcePortraitRules.Face>(), "x") == -1 && TaskForcePortraitRules.First(null, "x") == -1, "no faces, none shown");

        Check(TaskForcePortraitRules.Saved(ran, "mno_ran_03.jpg", "Morgan Reid") == 2, "the saved face is shown");
        foreach (string bad in new[] { null, "", "mno_usn_01.jpg", "mno_ran_09.jpg", "..\\mno_ran_01.jpg", "C:/x/mno_ran_01.jpg" })
            Check(TaskForcePortraitRules.Saved(ran, bad, "Morgan Reid") == first, "a save without a face of this nation shows the name's own: " + bad);

        Check(TaskForcePortraitRules.Step(0, 3, 1) == 1 && TaskForcePortraitRules.Step(2, 3, 1) == 0 && TaskForcePortraitRules.Step(0, 3, -1) == 2
            && TaskForcePortraitRules.Step(-1, 3, 1) == 1 && TaskForcePortraitRules.Step(0, 0, 1) == -1, "one face on or back, round the pool");
        Check(TaskForcePortraitRules.Count(1, 7) == "2 / 7" && TaskForcePortraitRules.Count(-1, 7) == "" && TaskForcePortraitRules.Count(0, 0) == "", "the count under the picture");

        Check(TaskForcePortraitRules.FirstOf("Charles Robinson") == "Charles" && TaskForcePortraitRules.FirstOf(" Reid ") == "Reid" && TaskForcePortraitRules.FirstOf(null) == "", "the first word of a whole name");
        Check(TaskForcePortraitRules.WithFirst("Charles Robinson", "Alison") == "Alison Robinson" && TaskForcePortraitRules.WithFirst("Jan van der Berg", "Fiona") == "Fiona van der Berg"
            && TaskForcePortraitRules.WithFirst("Reid", "Kerryn") == "Kerryn", "a whole name with another first name");
        Check(TaskForcePortraitRules.SamePath("/a/B/campaign.ini", "/a/b/x/../campaign.ini") && !TaskForcePortraitRules.SamePath("/a/b/campaign.ini", "/a/c/campaign.ini")
            && !TaskForcePortraitRules.SamePath(null, "/a") && !TaskForcePortraitRules.SamePath("", ""), "one campaign file under two spellings");

        var women = new List<string> { "Alison", "Fiona", "Kerryn" };
        string hers = TaskForcePortraitRules.FirstName(ran[2], women, "Morgan", null, null, false);
        Check(women.Contains(hers) && hers == TaskForcePortraitRules.FirstName(ran[2], women, "Other", null, null, false), "a woman's face takes a woman's first name, the same one each time");
        Check(TaskForcePortraitRules.FirstName(ran[2], women, "Typed", null, null, true) == null && TaskForcePortraitRules.FirstName(ran[0], women, hers, hers, "Morgan", true) == null, "a typed name is never changed");
        Check(TaskForcePortraitRules.FirstName(ran[2], null, "Morgan", null, null, false) == null && TaskForcePortraitRules.FirstName(ran[2], new List<string>(), "Morgan", null, null, false) == null, "a navy without women's names keeps the name");
        Check(TaskForcePortraitRules.FirstName(ran[0], women, hers, hers, "Morgan", false) == "Morgan", "back on a man's face, the name that was there returns");
        Check(TaskForcePortraitRules.FirstName(ran[0], women, "Morgan", null, null, false) == null && TaskForcePortraitRules.FirstName(ran[0], women, "Drawn", hers, "Morgan", false) == null
            && TaskForcePortraitRules.FirstName(null, women, "Morgan", null, null, false) == null, "a man's face leaves a name it did not give");
        Check(TaskForcePortraitRules.Key == "SestTaskForceCommanderPortrait", "the saved value's name is part of every save made with it");
    }

    // On when the line is absent (RuntimeFixesMod.cs gives "1"); listed, it is listed once and as on.
    static void Options(string ini)
    {
        var lines = File.ReadAllLines(ini).Select(l => l.Trim()).Where(l => l.StartsWith("TaskForcePortraits=", StringComparison.Ordinal)).ToList();
        Check(lines.Count == 0 || (lines.Count == 1 && lines[0] == "TaskForcePortraits=1"), "TaskForcePortraits is on in " + ini);
    }

    // The shipped manifest, read by the runtime's own reader, against the
    // pictures in the pack and the nations MNO's campaigns let a commander have.
    static int Faces(Assembly rt, string folder, string campaigns)
    {
        Type commanders = rt.GetType("Sest.RuntimeFixes.WorldCommanders", true);
        object manifest;
        try { manifest = commanders.GetMethod("Parse", All).Invoke(null, new object[] { File.ReadAllText(Path.Combine(folder, "manifest.json")) }); }
        catch (TargetInvocationException e) { throw e.InnerException; }
        var all = new List<Tuple<string, string, bool>>();
        foreach (object p in (IEnumerable)manifest.GetType().GetField("Portraits", All).GetValue(manifest))
        {
            Func<string, object> get = n => p.GetType().GetField(n, All).GetValue(p);
            all.Add(Tuple.Create((string)get("Navy"), (string)get("File"), (bool)get("Woman")));
        }
        var womenOf = (IDictionary)manifest.GetType().GetField("Women", All).GetValue(manifest);
        Check(all.Count >= 250, "the pack's manifest lists its faces: " + all.Count);   // 269 since 23 navies have real photographs (31 Dec 2026)
        var navies = new HashSet<string>(all.Select(f => f.Item1));
        foreach (string nation in TaskForcePortraitRules.Nations)
            Check(navies.Contains(TaskForcePortraitRules.NavyOf(nation)), nation + "'s navy " + TaskForcePortraitRules.NavyOf(nation) + " has faces in the manifest");
        foreach (string navy in navies)
            Check(TaskForcePortraitRules.Nations.Any(n => TaskForcePortraitRules.NavyOf(n) == navy), "navy " + navy + " with faces is some nation's");

        var offered = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(campaigns, "commander_settings.ini", SearchOption.AllDirectories))
            foreach (string line in File.ReadAllLines(file))
                if (line.StartsWith("CommanderNations=", StringComparison.Ordinal))
                    foreach (string nation in line.Substring(line.IndexOf('=') + 1).Split('|')) if (nation.Trim() != "") offered.Add(nation.Trim());
        Check(offered.Count >= 15, "the campaigns' commander nations were read: " + offered.Count);
        foreach (string nation in offered)
        {
            var pool = TaskForcePortraitRules.Pool(all, nation);
            Check(pool.Count >= 3, "a commander of " + nation + " has faces to choose from: " + pool.Count);
            foreach (var face in pool) Check(File.Exists(Path.Combine(folder, face.File)), face.File + " is in the pack");
            Check(TaskForcePortraitRules.First(pool, "Any Name") >= 0, nation + " shows a face before any is chosen");
            if (pool.Any(f => f.Woman)) Check(womenOf.Contains(TaskForcePortraitRules.NavyOf(nation)), nation + "'s women's faces have women's names");
        }
        return offered.Count;
    }

    // The real hooks on the game's real code. The window's own start is found
    // and checked, not hooked: its class cannot start without the engine's
    // native library (WindowFadeTests does the same).
    static void Hooks(Assembly rt, Assembly game, string flat)
    {
        Type feature = rt.GetType("Sest.RuntimeFixes.TaskForcePortrait", true), api = rt.GetType("Sest.RuntimeFixes.Api", true);
        var harmony = Assembly.LoadFrom(Path.Combine(flat, "0Harmony.dll")).GetType("HarmonyLib.Harmony", true);
        Func<MethodBase, bool> hooked = m => harmony.GetMethod("GetPatchInfo").Invoke(null, new object[] { m }) != null;
        MethodInfo[] at;
        try { at = (MethodInfo[])feature.GetMethod("Find", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw e.InnerException; }
        Type model = game.GetType("SeapowerUI.ViewModels.LinearCampaignTaskForceServiceRecordViewModel", true), window = game.GetType("SeapowerUI.Window", true);
        Check(at.Length == 6 && at.All(m => m != null), "all six places of the game are found");
        Check(at[0].DeclaringType == window && !at[0].IsStatic && at[0].ReturnType == typeof(void) && at[0].GetParameters().Length == 0, "the window's own start");
        var after = feature.GetMethod("AfterWindow", All).GetParameters();
        Check(after.Length == 1 && after[0].Name == "__instance" && after[0].ParameterType == window, "the hook on it takes the window");
        Action<MethodInfo, string, string, string> hook = (target, before, then, end) =>
        {
            try { api.GetMethod("Hooks", All).Invoke(null, new object[] { target, feature, before, then, "test.task-force-portrait", end, null }); }
            catch (TargetInvocationException e) { throw e.InnerException; }
        };
        hook(at[1], "BeforeNamed", "AfterNamed", "NamedEnds"); hook(at[2], "BeforeNamed", "AfterNamed", "NamedEnds");
        hook(at[3], null, "AfterCommitted", null); hook(at[4], null, "AfterHeight", null); hook(at[5], null, "AfterHeight", null);
        Check(at.Skip(1).All(m => m.DeclaringType == model && hooked(m)), "the five places of the Service Record are hooked");
        Check(at[1].Name == "RandomizeCommanderName" && at[2].Name == "ApplyDefaultCommanderName", "a name the game draws is known as the game's");
        Check(at[3].Name == "WriteCommittedNationDisplayData", "the face goes into the save with the confirmed commander");
        Check(at[4].Name == "get_ServiceRecordWindowHeight" && at[5].Name == "get_ServiceRecordWindowMinHeight", "the window has room for the face");
        Check(feature.GetField("campaignNow", All).GetValue(null) is FieldInfo now && now.GetValue(null) == null, "no campaign is made to look for one");
        try { Check(feature.GetMethod("Kept", All).Invoke(null, null) == null, "without a campaign there is nothing kept"); }
        catch (TargetInvocationException e) { throw e.InnerException; }
        // A commander written with no setup open: the save is left as the game writes it.
        var data = new Dictionary<string, string>();
        at[3].Invoke(null, new object[] { data, null });
        Check(!data.ContainsKey(TaskForcePortraitRules.Key), "no face is written when none was chosen");

        // The campaign's start page (Campaigns menu, "Commander Setup"): where the game makes the commander.
        Type start = rt.GetType("Sest.RuntimeFixes.TaskForceStartFace", true);
        MethodInfo[] on;
        try { on = (MethodInfo[])start.GetMethod("Find", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw e.InnerException; }
        Type setup = game.GetType("SeapowerUI.ViewModels.LinearCampaignTaskForceCampaignSetupViewModel", true);
        Check(on.Length == 5 && on.All(m => m != null), "all five places of the start page are found");
        Check(on[0].Name == "set_CampaignSetup" && on[0].DeclaringType == game.GetType("SeapowerUI.ViewModels.CampaignMenuViewModel", true), "the menu taking a campaign's setup");
        Check(on[1].Name == "RandomizeCommanderName" && on[2].Name == "SetSelectedNation" && on[1].DeclaringType == setup && on[2].DeclaringType == setup, "a name the start page draws is known as the game's");
        Check(on[3].Name == "StageForCampaign" && on[3].DeclaringType == setup, "Play stages the commander");
        Check(on[4].Name == "SeedPersistentDataForNewCampaign" && on[4].IsStatic, "the new campaign's saved data is filled");
        Action<MethodInfo, string, string, string> second = (target, before, then, end) =>
        {
            try { api.GetMethod("Hooks", All).Invoke(null, new object[] { target, start, before, then, "test.task-force-portrait-start", end, null }); }
            catch (TargetInvocationException e) { throw e.InnerException; }
        };
        // The menu's own class is a Noesis object: like the window, it can't be hooked without the engine.
        var pickedBy = start.GetMethod("AfterPicked", All).GetParameters();
        Check(pickedBy.Length == 1 && pickedBy[0].Name == "__instance", "the hook on the menu takes the menu");
        second(on[1], "BeforeNamed", "AfterNamed", "NamedEnds"); second(on[2], "BeforeNamed", "AfterNamed", "NamedEnds");
        second(on[3], null, "AfterStaged", null); second(on[4], null, "AfterSeeded", null);
        Check(on.Skip(1).All(hooked), "the four places of the start page's setup are hooked");
        var seededBy = start.GetMethod("AfterSeeded", All).GetParameters();
        var seeds = on[4].GetParameters();
        Check(seeds.Length == 3 && seededBy.Length == 3 && seededBy[0].Name == "__1" && seededBy[0].ParameterType == seeds[1].ParameterType
            && seededBy[1].Name == "__2" && seededBy[1].ParameterType == seeds[2].ParameterType && seededBy[2].Name == "__result", "the hook takes the campaign's file, its data and the game's answer");
        // Staged by Play, then seeded: only the campaign that was staged gets the face, once.
        start.GetField("stagedPath", All).SetValue(null, Path.Combine(Path.GetTempPath(), "mno", "campaign.ini"));
        start.GetField("stagedFile", All).SetValue(null, "mno_ran_02.png");
        var seed = start.GetMethod("AfterSeeded", All);
        var other = new Dictionary<string, string>(); var mine = new Dictionary<string, string>(); var again = new Dictionary<string, string>();
        seed.Invoke(null, new object[] { Path.Combine(Path.GetTempPath(), "other", "campaign.ini"), other, true });
        seed.Invoke(null, new object[] { Path.Combine(Path.GetTempPath(), "mno", "campaign.ini"), mine, false });
        Check(other.Count == 0 && mine.Count == 0, "another campaign, or one the game did not fill, gets no face");
        seed.Invoke(null, new object[] { Path.Combine(Path.GetTempPath(), "mno", "sub", "..", "campaign.ini"), mine, true });
        seed.Invoke(null, new object[] { Path.Combine(Path.GetTempPath(), "mno", "campaign.ini"), again, true });
        Check(mine.Count == 1 && mine[TaskForcePortraitRules.Key] == "mno_ran_02.png" && again.Count == 0, "the staged campaign gets the face chosen on the start page, once");
    }

    static int Members(string flat, string runtime, string otherGame)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(flat);
        using (var mod = AssemblyDefinition.ReadAssembly(runtime, new ReaderParameters { AssemblyResolver = resolver }))
        {
            var type = mod.MainModule.GetType("Sest.RuntimeFixes.TaskForcePortrait");
            var startType = mod.MainModule.GetType("Sest.RuntimeFixes.TaskForceStartFace");
            var bodies = new[] { type, startType }.Concat(type.NestedTypes).Concat(startType.NestedTypes).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
            var used = bodies.SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MethodReference>()
                .Where(m => m.DeclaringType.Scope is AssemblyNameReference a && (a.Name.StartsWith("Noesis") || a.Name.StartsWith("Unity") || a.Name == "Seapower-Scripts"))
                .GroupBy(m => m.FullName).Select(g => g.First()).ToList();
            foreach (var member in used) Check(member.Resolve() != null, "there is a " + member.FullName);
            Check(used.Any(m => m.Name == "getNoesisTextureSourceResource"), "a face is read by the game's own picture loader");
            var strings = bodies.SelectMany(m => m.Body.Instructions).Where(i => i.Operand is string).Select(i => (string)i.Operand).ToList();
            foreach (string file in new[] { Path.Combine(flat, "Seapower-Scripts.dll"), otherGame }.Where(f => f != null))
                using (var game = ModuleDefinition.ReadModule(file, new ReaderParameters { AssemblyResolver = resolver }))
                {
                    var setup = game.GetType("SeapowerUI.ViewModels.LinearCampaignTaskForceCampaignSetupViewModel");
                    Check(setup != null && setup.IsPublic, "the start page's setup in " + file);
                    foreach (string name in new[] { "RandomizeCommanderName", "SetSelectedNation", "StageForCampaign" })
                        Check(setup.Methods.Count(m => m.Name == name) == 1, setup.Name + "." + name + " in " + file);
                    Check(setup.Fields.Any(f => f.Name == "_campaignPath" && f.FieldType.FullName == "System.String"), setup.Name + "._campaignPath in " + file);
                    foreach (string name in new[] { "CommanderName", "SelectedNation", "CanBegin", "IsCommanderEnabled" })
                        Check(setup.Properties.Any(p => p.Name == name && p.GetMethod.IsPublic), setup.Name + "." + name + " in " + file);
                    Check(setup.Properties.Single(p => p.Name == "CommanderName").SetMethod?.IsPublic == true, "the start page's name can be given in " + file);
                    var menu = game.GetType("SeapowerUI.ViewModels.CampaignMenuViewModel");
                    Check(menu != null && menu.Properties.Any(p => p.Name == "CampaignSetup" && p.PropertyType.FullName == setup.FullName && p.SetMethod != null), "the menu's CampaignSetup in " + file);
                    var seeding = game.GetType("SeapowerUI.ViewModels.LinearCampaignTaskForceDifficultyRules");
                    Check(seeding != null && seeding.Methods.Count(m => m.Name == "SeedPersistentDataForNewCampaign" && m.IsStatic && m.Parameters.Count == 3
                        && m.Parameters[1].ParameterType.FullName == "System.String") == 1, "SeedPersistentDataForNewCampaign in " + file);
                    Check(game.GetType("SeapowerUI.CampaignMenuView")?.Fields.Any(f => f.Name == "Instance" && f.IsStatic) == true, "the Campaigns menu's view in " + file);
                    var model = game.GetType("SeapowerUI.ViewModels.LinearCampaignTaskForceServiceRecordViewModel");
                    Check(model != null && model.IsPublic, "the Service Record's view model in " + file);
                    foreach (string name in new[] { "RandomizeCommanderName", "ApplyDefaultCommanderName", "WriteCommittedNationDisplayData", "NotifyPropertyChanged" })
                        Check(model.Methods.Count(m => m.Name == name) == 1 && strings.Contains(name), model.Name + "." + name + " in " + file);
                    foreach (string name in new[] { "ServiceRecordWindowHeight", "ServiceRecordWindowMinHeight" })
                        Check(model.Properties.Any(p => p.Name == name && p.PropertyType.FullName == "System.Single") && strings.Contains(name), model.Name + "." + name + " in " + file);
                    foreach (string name in new[] { "SelectedNationName", "CommanderFullName", "FirstName", "IsCommitted", "CanEditCommander" })
                        Check(model.Properties.Any(p => p.Name == name && p.GetMethod.IsPublic), model.Name + "." + name + " in " + file);
                    Check(model.Properties.Single(p => p.Name == "FirstName").SetMethod?.IsPublic == true, "the first name can be given in " + file);
                    var written = model.Methods.Single(m => m.Name == "WriteCommittedNationDisplayData");
                    Check(written.IsStatic && written.Parameters.Count == 2 && written.Parameters[0].ParameterType.FullName.StartsWith("System.Collections.Generic.IDictionary`2<System.String,System.String>"), "the confirmed commander is written into the campaign's data in " + file);
                    // The face must be in before the game saves.
                    var commit = model.Methods.Single(m => m.Name == "CommitCommander").Body.Instructions.Select(i => (i.Operand as MethodReference)?.Name).ToList();
                    Check(commit.IndexOf("WriteCommittedNationDisplayData") >= 0 && commit.IndexOf("SaveCampaignPersistentData") > commit.IndexOf("WriteCommittedNationDisplayData"), "the game saves after it has written the commander in " + file);
                    var campaign = game.GetType("SeaPower.LinearCampaign");
                    Check(campaign?.Properties.Any(p => p.Name == "PersistentData" && p.PropertyType.FullName == "System.Collections.Generic.Dictionary`2<System.String,System.String>") == true, "the campaign's saved data in " + file);
                    Check(campaign.Methods.Count(m => m.Name == "SaveCampaignPersistentData" && !m.HasParameters) == 1, "the campaign's save call in " + file);
                    Check(game.GetType("SeaPower.Singleton`1").Fields.Any(f => f.Name == "_instance" && f.IsStatic), "the open campaign's field in " + file);
                    var window = game.GetType("SeapowerUI.Window");
                    Check(window.Methods.Count(m => m.Name == "OnInitialized" && !m.HasParameters) == 1, "the window's start in " + file);
                    // The game calls it from the window's Loaded event: the view model and the contents are there.
                    var callers = new[] { window }.Concat(window.NestedTypes).SelectMany(t => t.Methods).Where(m => m.HasBody && m.Name != "OnInitialized"
                        && m.Body.Instructions.Any(i => (i.Operand as MethodReference)?.Name == "OnInitialized")).ToList();
                    Check(callers.Count == 1, "one caller of the window's start in " + file);
                    var made = window.Methods.Single(m => m.Name == ".ctor" && !m.HasParameters).Body.Instructions;
                    int at = Enumerable.Range(0, made.Count).First(i => (made[i].Operand as MethodReference)?.Name == callers[0].Name);
                    Check((made.Skip(at).Select(i => i.Operand).OfType<MethodReference>().Skip(1).First(m => m.Name.StartsWith("add_")).Name) == "add_Loaded", "a window starts when it has loaded in " + file);
                }
            return used.Count;
        }
    }

    static int Main(string[] args)
    {
        try
        {
            string flat = Path.GetFullPath(args[0]);
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string file = Path.Combine(flat, new AssemblyName(e.Name).Name + ".dll");
                return File.Exists(file) ? Assembly.LoadFrom(file) : null;
            };
            Rules();
            Options(args[2]);
            string other = args.Length > 5 ? args[5] : null;
            int members = Members(flat, args[1], other);
            var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
            var game = Assembly.LoadFrom(Path.Combine(flat, "Seapower-Scripts.dll"));
            int nations = Faces(rt, args[3], args[4]);
            Hooks(rt, game, flat);
            Console.WriteLine("PASS Task Force commander faces: " + checks + " checks, " + nations + " commander nations with faces, " + members + " members of the game, the engine and Unity resolved" + (other != null ? ", both builds" : ""));
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex is TargetInvocationException ? ex.InnerException.ToString() : ex.ToString()); return 1; }
    }
}
