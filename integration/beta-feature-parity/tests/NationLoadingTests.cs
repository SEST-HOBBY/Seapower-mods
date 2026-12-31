using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Sest.RuntimeFixes;

// Loading screens that follow the player's nation (NationLoading.cs): the
// rules (NationLoadingRules: the list of photographs, what a loading screen is
// for, whose mission a file is, the next photograph), the option, the shipped
// list against the Gallery's pictures, MNO's own missions read by the real
// reader, the real hooks on the game's real code, and every member of the
// game, the interface engine and Unity the feature uses. Args: flat
// references, candidate SEST.RuntimeFixes.dll, sest_runtime.ini, the pack's
// Gallery folder, the pack's missions folder, [another build's
// Seapower-Scripts.dll].
// Showing a picture needs the engine's native library: not run here.
static class NationLoadingTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static NationLoadingRules.MissionReader Read(string text, Func<string, bool> known)
    {
        var reader = new NationLoadingRules.MissionReader(known);
        foreach (string line in text.Split('\n')) if (reader.Feed(line)) break;
        reader.End();
        return reader;
    }

    static void Rules()
    {
        var pools = NationLoadingRules.Parse("# a note\nAustralia\timages/ships/hobart.jpg\r\naustralia\timages/ships/anzac.jpg\nAustralia\timages/ships/hobart.jpg\n"
            + "USA\timages/aircraft/f35c.jpg\nRussia\timages/ships/kirov.jpg\nUS\t../evil.jpg\nUS\timages/../evil.jpg\nUS\tC:/x.jpg\nUS\timages/a.exe\n"
            + "Japan\n\tx\nJapan\timages/ships/maya.jpg\textra\nNew Zealand\timages/ships/te_kaha.png\n");
        Check(pools.Count == 4 && pools["AUSTRALIA"].SequenceEqual(new[] { "images/ships/hobart.jpg", "images/ships/anzac.jpg" }), "a nation's photographs, each once, whatever the case");
        Check(pools["US"].SequenceEqual(new[] { "images/aircraft/f35c.jpg" }) && pools.ContainsKey("Soviet") && pools.ContainsKey("NewZealand"), "other names of a nation are the game's; only pictures under images/ are taken");
        Check(NationLoadingRules.Parse(null).Count == 0 && NationLoadingRules.Parse("").Count == 0, "no list, no photographs");
        Check(NationLoadingRules.Canon(" usa ") == "US" && NationLoadingRules.Canon("Russia") == "Soviet" && NationLoadingRules.Canon("South Korea") == "South_Korea"
            && NationLoadingRules.Canon("Meridian") == "Meridian" && NationLoadingRules.Canon(" ") == null && NationLoadingRules.Canon(null) == null, "nations by any of their names");

        Func<string[], NationLoadingRules.Kind> kind = s => NationLoadingRules.KindOf(s);
        Check(kind(new[] { "PreloadInis", "LoadMission", "CompleteLoadingMission", "DEM Data", "Terrain Chunks" }) == NationLoadingRules.Kind.Mission, "a mission's load");
        Check(kind(new[] { "UnloadCampaign", "LoadCampaignAssets", "LoadCampaignData" }) == NationLoadingRules.Kind.Campaign, "a campaign's load");
        Check(kind(new[] { "UnloadMission", "Updating campaign mission result", "Finalising campaign return" }) == NationLoadingRules.Kind.Campaign, "the way back to the campaign");
        Check(kind(new[] { "UnloadOldMission", "LoadMission" }) == NationLoadingRules.Kind.Mission, "a mission after a mission");
        foreach (var other in new[] { new[] { "UnloadMission" }, new[] { "UnloadCampaign" }, new[] { "UnloadCampaign", "OpenMissionEditor" }, new[] { "ValidateFiles", "LoadMainMenu" },
            new[] { "SettingGameToPlay", "OpenEncyclopedia" }, new string[0], new string[] { null } })
            Check(kind(other) == NationLoadingRules.Kind.Other, "not a mission's or a campaign's load: " + string.Join(",", other));
        Check(NationLoadingRules.KindOf(null) == NationLoadingRules.Kind.Other, "no steps");

        Func<string, bool> known = n => pools.ContainsKey(n);
        var named = Read("[File]\nSaveFile=True\n[Mission]\nPlayerTaskforce=Taskforce2\nTaskforce1_Nation=China\nTaskforce2_Nation=australia\n[Taskforce2Vessel1]\nType=ran_ffh_anzac\n", known);
        Check(named.Declared == "australia" && named.Units.Count == 0 && pools.ContainsKey(named.Declared), "the player's side and its nation from [Mission]; the units are not read");
        var first = Read("[Mission]\nTaskforce1_Nation=USA\nTaskforce2_Nation=Russia\n[Environment]\n", known);
        Check(first.Player == "Taskforce1" && first.Declared == "US", "without PlayerTaskforce the first side is the player's");
        var blue = Read("[Mission]\nPlayerTaskforce=Taskforce1\nTaskforce1_Nation=Blue\n[Taskforce1Vessel1]\nType=ran_ffh_anzac\n[Taskforce1Vessel2]\nType=usn_ddg_burke,variant\nNation=Australia\n"
            + "[Taskforce2Vessel1]\nType=ru_cg_kirov\n[Taskforce1Aircraft1]\nType=raaf_f35a\n[Taskforce1Helicopter3]\nType=mh60r\n[Taskforce1LandUnit1]\nType=truck\n[Taskforce1Submarine1]\nType=..\\evil\n"
            + "[NeutralVessel1]\nType=civ\n[Taskforce1_Objectives]\nType=x\n", known);
        Check(blue.Declared == "Blue" && blue.Units.Select(u => u.Folder + "/" + u.Type + "/" + u.Nation).SequenceEqual(new[]
            { "vessels/ran_ffh_anzac/", "vessels/usn_ddg_burke/Australia", "aircraft/raaf_f35a/", "aircraft/mh60r/" }), "a nation without photographs: the player's own ships and aircraft are collected");
        var none = Read("[Environment]\nTime=1\n[Mission]\nPlayerTaskforce=Taskforce1\n[Taskforce1Vessel1]\nType=jmsdf_ddg_maya\n", known);
        Check(none.Declared == null && none.Units.Count == 1 && none.Units[0].Type == "jmsdf_ddg_maya", "no nation named: the units are collected");
        var many = Read("[Mission]\n" + string.Concat(Enumerable.Range(1, 60).Select(i => "[Taskforce1Vessel" + i + "]\nType=u" + i + "\n")), known);
        Check(many.Units.Count == NationLoadingRules.MissionReader.MaxUnits, "no more units are read than are needed");
        var before = Read("[Taskforce1Vessel1]\nType=early\n[Notes]\nx=y\n", known);
        Check(before.Declared == null && before.Units.Count == 0, "a file without [Mission] names nobody");
        var endless = new NationLoadingRules.MissionReader(known);
        int fed = 0; while (!endless.Feed("x=y")) fed++;
        Check(fed == NationLoadingRules.MissionReader.MaxLines, "a file that never says is given up on");

        Check(NationLoadingRules.Majority(new[] { "China", "Australia", null, "USA", "australia", "Atlantis", "US" }, known) == "Australia", "the nation most of the force belongs to; the first wins a tie");
        Check(NationLoadingRules.Majority(new[] { "Atlantis", null, "" }, known) == null && NationLoadingRules.Majority(null, known) == null
            && NationLoadingRules.Majority(new[] { "US" }, null) == null, "a force of nations without photographs has none");

        Check(NationLoadingRules.Shows(3, 0) && NationLoadingRules.Shows(3, 1) && NationLoadingRules.Shows(40, 7), "a nation with photographs enough has every load");
        Check(NationLoadingRules.Shows(1, 0) && !NationLoadingRules.Shows(1, 1) && NationLoadingRules.Shows(2, 2) && !NationLoadingRules.Shows(2, 3) && !NationLoadingRules.Shows(0, 0), "one or two photographs take turns with the game's draw");
        Check(NationLoadingRules.Next(5, -1, 7) == 2 && NationLoadingRules.Next(5, 2, 7) == 3 && NationLoadingRules.Next(5, 4, 4) == 0 && NationLoadingRules.Next(1, 0, 9) == 0
            && NationLoadingRules.Next(0, -1, 3) == -1 && NationLoadingRules.Next(5, -1, -3) >= 0, "the next photograph is not the last one shown");
        Check(Enumerable.Range(0, 200).Select(i => NationLoadingRules.Next(7, -1, i * 31)).Distinct().Count() == 7, "every photograph has its turn");
        Check(NationLoadingRules.CacheKey("C:\\Mods\\Gallery/images/Ships/A.JPG") == "c:/mods/gallery/images/ships/a.jpg" && NationLoadingRules.CacheKey("/x/Y") == "x/y" && NationLoadingRules.CacheKey(null) == "", "the game's own key of a cached picture");
        Check(NationLoadingRules.List == "loading_nations.tsv" && NationLoadingRules.Enough == 3, "the list's name and the size of a full set");
    }

    // On when the line is absent (RuntimeFixesMod.cs gives "1"); listed, it is listed once and as on.
    static void Options(string ini)
    {
        var lines = File.ReadAllLines(ini).Select(l => l.Trim()).Where(l => l.StartsWith("NationLoadingScreens=", StringComparison.Ordinal)).ToList();
        Check(lines.Count == 0 || (lines.Count == 1 && lines[0] == "NationLoadingScreens=1"), "NationLoadingScreens is on in " + ini);
    }

    // The shipped list, read by the runtime's own reader, against the Gallery.
    static Dictionary<string, List<string>> Shipped(string gallery)
    {
        string text = File.ReadAllText(Path.Combine(gallery, NationLoadingRules.List));
        var pools = NationLoadingRules.Parse(text);
        int rows = text.Split('\n').Count(l => l.Trim().Length > 0 && l[0] != '#');
        Check(pools.Values.Sum(p => p.Count) == rows && rows >= 300, "every line of the shipped list is a photograph: " + rows);
        foreach (var kv in pools)
        {
            Check(NationLoadingRules.Canon(kv.Key) == kv.Key, kv.Key + " is the game's own name of the nation");
            foreach (string file in kv.Value) Check(File.Exists(Path.Combine(gallery, file)), file + " is in the Gallery");
        }
        foreach (string nation in new[] { "US", "Soviet", "China", "UK", "Australia", "France", "Japan" })
            Check(pools.ContainsKey(nation) && pools[nation].Count >= 12, nation + " has a set of its own");
        string credits = File.ReadAllText(Path.Combine(gallery, "PHOTO_CREDITS.txt"));
        Check(credits.Length > 10000, "the Gallery's credits are beside the photographs");
        return pools;
    }

    // MNO's own missions through the real reader: the ones that name a nation
    // with photographs get that nation's.
    static int Missions(Assembly rt, string missions, Dictionary<string, List<string>> pools)
    {
        Type feature = rt.GetType("Sest.RuntimeFixes.NationLoading", true);
        feature.GetField("pools", All).SetValue(null, pools);
        MethodInfo of = feature.GetMethod("OfMission", All);
        Func<string, string> whose = path => { try { return (string)of.Invoke(null, new object[] { path }); } catch (TargetInvocationException e) { throw e.InnerException; } };
        int named = 0, files = 0;
        foreach (string file in Directory.GetFiles(missions, "*.ini", SearchOption.AllDirectories))
        {
            string[] lines = File.ReadAllLines(file);
            string player = lines.Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("PlayerTaskforce=", StringComparison.Ordinal))?.Substring(16).Trim();
            if (player == null) continue;
            files++;
            string said = lines.Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(player + "_Nation=", StringComparison.Ordinal))?.Substring(player.Length + 8).Trim();
            string canon = NationLoadingRules.Canon(said);
            if (canon == null || !pools.ContainsKey(canon)) continue;
            Check(string.Equals(whose(file), canon, StringComparison.OrdinalIgnoreCase), Path.GetFileName(file) + " is " + canon + "'s");
            named++;
        }
        Check(files >= 20 && named >= 10, "MNO's missions were read: " + named + " of " + files + " name a nation with photographs");
        Check(whose(null) == null && whose(Path.Combine(missions, "no such mission.ini")) == null, "no file, no nation");

        string dir = Path.Combine(Path.GetTempPath(), "sest-nation-loading-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string save = Path.Combine(dir, "battle.sav"), blue = Path.Combine(dir, "blue.ini"), museum = Path.Combine(dir, "EncyclopediaMission.ini");
            File.WriteAllText(save, "\r\n[File]\r\nSaveFile=True\r\n[Mission]\r\nPlayerTaskforce=Taskforce1\r\nTaskforce1_Nation=us\r\nTaskforce2_Nation=china\r\n[Taskforce1Vessel1]\r\nType=x\r\n");
            Check(whose(save) == "US", "a GCO battle's save, with the nation in small letters, is the US's");
            // The units' own Nation= decides when the side's is not a real nation; the game's files are not asked here.
            File.WriteAllText(blue, "[Mission]\nPlayerTaskforce=Taskforce1\nTaskforce1_Nation=Blue\n[Taskforce1Vessel1]\nType=a\nNation=Japan\n[Taskforce1Vessel2]\nType=b\nNation=Japan\n[Taskforce1Aircraft1]\nType=c\nNation=USA\n");
            Check(whose(blue) == "Japan", "a side called Blue is the nation of most of its units");
            File.WriteAllText(museum, "[Mission]\nPlayerTaskforce=Taskforce1\nTaskforce1_Nation=US\n");
            Check(whose(museum) == null, "the encyclopedia is nobody's mission");
        }
        finally { Directory.Delete(dir, true); feature.GetField("pools", All).SetValue(null, null); }
        return named;
    }

    // The real hooks on the game's real code.
    static void Hooks(Assembly rt, Assembly game, string flat)
    {
        Type feature = rt.GetType("Sest.RuntimeFixes.NationLoading", true), api = rt.GetType("Sest.RuntimeFixes.Api", true);
        var harmony = Assembly.LoadFrom(Path.Combine(flat, "0Harmony.dll")).GetType("HarmonyLib.Harmony", true);
        Func<MethodBase, bool> hooked = m => harmony.GetMethod("GetPatchInfo").Invoke(null, new object[] { m }) != null;
        MethodInfo[] at;
        try { at = (MethodInfo[])feature.GetMethod("Find", All).Invoke(null, new object[] { game }); }
        catch (TargetInvocationException e) { throw e.InnerException; }
        Type screen = game.GetType("SeaPower.LoadScreen", true), step = game.GetType("SeaPower.LoadAction", true);
        Check(at.Length == 2 && at.All(m => m != null && m.DeclaringType == screen), "both places of the loading screen are found");
        Check(at[0].Name == "ExecuteLoadScreen" && typeof(IEnumerator).IsAssignableFrom(at[0].ReturnType) && at[0].GetParameters().Single().Name == "coroutines", "a loading screen's start, with its steps");
        Check(at[1].Name == "ChangeBackground" && at[1].ReturnType == typeof(void) && !at[1].IsStatic, "the game's draw of a picture");
        var before = feature.GetMethod("BeforeLoad", All).GetParameters();
        Check(before.Length == 1 && before[0].Name == "coroutines" && before[0].ParameterType == typeof(List<>).MakeGenericType(step) && feature.GetMethod("BeforeLoad", All).ReturnType == typeof(void), "the hook before a load takes the steps and lets the game go on");
        var after = feature.GetMethod("AfterBackground", All).GetParameters();
        Check(after.Length == 1 && after[0].Name == "__instance" && after[0].ParameterType == screen, "the hook after the draw takes the loading screen");
        Check(feature.GetField("cacheKeys", All).GetValue(null) is FieldInfo keys && keys.DeclaringType == screen, "the photograph is forgotten with the game's own loading pictures");
        Action<MethodInfo, string, string> hook = (target, first, then) =>
        {
            try { api.GetMethod("Hooks", All).Invoke(null, new object[] { target, feature, first, then, "test.nation-loading", null, null }); }
            catch (TargetInvocationException e) { throw e.InnerException; }
        };
        hook(at[0], "BeforeLoad", null); hook(at[1], null, "AfterBackground");
        Check(at.All(hooked), "both places are hooked");
        // With no list read, both hooks leave everything alone.
        try
        {
            feature.GetMethod("BeforeLoad", All).Invoke(null, new object[] { null });
            feature.GetMethod("AfterBackground", All).Invoke(null, new object[] { null });
        }
        catch (TargetInvocationException e) { throw e.InnerException; }
        Check(feature.GetField("pending", All).GetValue(null) == null, "without the list no load has a nation");
    }

    static int Members(string flat, string runtime, string otherGame)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(flat);
        using (var mod = AssemblyDefinition.ReadAssembly(runtime, new ReaderParameters { AssemblyResolver = resolver }))
        {
            var type = mod.MainModule.GetType("Sest.RuntimeFixes.NationLoading");
            var bodies = new[] { type }.Concat(type.NestedTypes).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
            var used = bodies.SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MethodReference>()
                .Where(m => m.DeclaringType.Scope is AssemblyNameReference a && (a.Name.StartsWith("Noesis") || a.Name.StartsWith("Unity") || a.Name == "Seapower-Scripts"))
                .GroupBy(m => m.FullName).Select(g => g.First()).ToList();
            foreach (var member in used) Check(member.Resolve() != null, "there is a " + member.FullName);
            Check(used.Any(m => m.Name == "getNoesisTextureSourceResource") && used.Any(m => m.Name == "set_BackgroundImage") && used.Any(m => m.Name == "get_currentMissionFilePath")
                && used.Any(m => m.Name == "openIniFile") && used.Any(m => m.Name == "readValue"), "the photograph is read by the game's own loader, and a unit's nation by the game's own reader");
            foreach (string file in new[] { Path.Combine(flat, "Seapower-Scripts.dll"), otherGame }.Where(f => f != null))
                using (var game = ModuleDefinition.ReadModule(file, new ReaderParameters { AssemblyResolver = resolver }))
                {
                    foreach (var member in used.Where(m => m.DeclaringType.Scope is AssemblyNameReference a && a.Name == "Seapower-Scripts"))
                    {
                        var owner = game.GetType(member.DeclaringType.Resolve().FullName);
                        Check(owner != null && owner.Methods.Any(m => m.Name == member.Name && m.Parameters.Count == member.Parameters.Count
                            && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(member.Resolve().Parameters.Select(p => p.ParameterType.FullName))), member.FullName + " in " + file);
                    }
                    var screen = game.GetType("SeaPower.LoadScreen");
                    Check(screen.Methods.Count(m => m.Name == "ChangeBackground" && !m.HasParameters) == 1, "the draw in " + file);
                    var start = screen.Methods.Single(m => m.Name == "ExecuteLoadScreen");
                    Check(start.Parameters.Count == 1 && start.Parameters[0].Name == "coroutines" && start.Parameters[0].ParameterType.FullName == "System.Collections.Generic.List`1<SeaPower.LoadAction>", "the start in " + file);
                    Check(screen.Properties.Any(p => p.Name == "BackgroundImage" && p.SetMethod?.IsPublic == true && p.PropertyType.FullName == "Noesis.TextureSource"), "the picture in " + file);
                    Check(screen.Fields.Any(f => f.Name == "loadingBackgroundCacheKeys" && f.FieldType.FullName == "System.Collections.Generic.HashSet`1<System.String>"), "the pictures forgotten after a load in " + file);
                    Check(game.GetType("SeaPower.LoadAction").Fields.Any(f => f.Name == "description" && f.FieldType.FullName == "System.String"), "a step's name in " + file);
                    // The game draws its picture as the load starts, inside the loading screen's own routine.
                    var routine = screen.NestedTypes.Single(t => t.Name.Contains("ExecuteLoadScreen"));
                    Check(routine.Methods.Single(m => m.Name == "MoveNext").Body.Instructions.Any(i => (i.Operand as MethodReference)?.Name == "ChangeBackground"), "the draw is made as the load starts in " + file);
                    // The names of the steps the kinds of load are told by.
                    var strings = game.Types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody)
                        .SelectMany(m => m.Body.Instructions).Where(i => i.Operand is string).Select(i => (string)i.Operand).ToList();
                    foreach (string name in new[] { "LoadMission", "LoadCampaignData", "LoadCampaignAssets" }) Check(strings.Contains(name), "the step " + name + " in " + file);
                    var mission = game.GetType("SeaPower.SaveLoadManager").Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Where(i => i.Operand is string).Select(i => (string)i.Operand).ToList();
                    Check(mission.Contains("_Nation") && mission.Contains("Mission"), "a save names its sides' nations in " + file);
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
            var pools = Shipped(args[3]);
            int photographs = pools.Values.Sum(p => p.Count), nations = pools.Count;
            int missions = Missions(rt, args[4], pools);
            Hooks(rt, game, flat);
            Console.WriteLine("PASS loading screens by nation: " + checks + " checks, " + photographs + " photographs for " + nations + " nations, " + missions + " MNO missions told by nation, "
                + members + " members of the game, the engine and Unity resolved" + (other != null ? ", both builds" : ""));
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex is TargetInvocationException ? ex.InnerException.ToString() : ex.ToString()); return 1; }
    }
}
