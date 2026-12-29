using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// The Blue/Red choice on Dynamic Campaign Mod's start window (1.0.7 and later:
// the one with steps), with the real StartScreenViewModel and the real start
// map on the shipped GCO campaign, no Unity and nothing drawn:
// 1. WorldSideChoice binds, its PlayerSide prefix is installed, and the model
//    is built for Blue and for Red as StartScreen.Show builds it. The side,
//    the enemy, the options and the Career navies follow the choice, and a
//    rebuilt window returns to the Campaign step with the mode and difficulty.
//    Without the choice Red cannot be reached at all, which is the fault.
// 2. The base names on DCM's own start map: for every GCO start of both sides
//    no name or mark touches another, so MNO's own label fix has nothing to
//    do there (data/dcm-images.json withholds it for that reason).
// The row itself (Noesis) and the click are only drawn in the game.
static class WorldSideChoiceTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static object Get(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType)
        {
            if (t.GetField(name, All) is FieldInfo f) return f.GetValue(value);
            if (t.GetProperty(name, All) is PropertyInfo p) return p.GetValue(value, null);
        }
        throw new MissingMemberException(value.GetType().FullName, name);
    }
    static object Call(Type type, object target, string method, params object[] args)
    {
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null || p.ParameterType.IsInstanceOfType(a)).All(ok => ok));
        try { return m.Invoke(target, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static List<string> Ids(object nations) => ((IEnumerable)nations).Cast<object>().Select(n => (string)Get(n, "Name")).ToList();

    // A save store with nothing in it and a painter that paints nothing.
    sealed class Stand : System.Runtime.Remoting.Proxies.RealProxy
    {
        internal Stand(Type type) : base(type) { }
        public override System.Runtime.Remoting.Messaging.IMessage Invoke(System.Runtime.Remoting.Messaging.IMessage message)
        {
            var call = (System.Runtime.Remoting.Messaging.IMethodCallMessage)message;
            var type = ((MethodInfo)call.MethodBase).ReturnType;
            object answer = null;
            if (typeof(System.Threading.Tasks.Task).IsAssignableFrom(type))
            {
                var list = type.GetGenericArguments()[0];
                answer = typeof(System.Threading.Tasks.Task).GetMethod("FromResult").MakeGenericMethod(list).Invoke(null, new[] { Activator.CreateInstance(list) });
            }
            return new System.Runtime.Remoting.Messaging.ReturnMessage(answer, null, 0, call.LogicalCallContext, call);
        }
    }

    static object Model(Type choice, object definition, bool fitted, List<string> left)
    {
        // Show's two halves around the constructor: BeforeShow opens the
        // window's build, FinishShow ends it.
        choice.GetField("campaign", All).SetValue(null, definition);
        choice.GetField("building", All).SetValue(null, fitted);
        var type = T("UI.Start.StartScreenViewModel");
        var ctor = type.GetConstructors(All).Single(c => !c.IsStatic);
        var args = ctor.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
        args[0] = definition;
        args[Array.FindIndex(ctor.GetParameters(), p => p.Name == "back")] = (Action)(() => left.Add("back"));
        args[Array.FindIndex(ctor.GetParameters(), p => p.Name == "wall")] = (Func<DateTime>)(() => new DateTime(2028, 1, 1));
        foreach (var p in ctor.GetParameters().Where(p => p.ParameterType.IsInterface)) args[p.Position] = new Stand(p.ParameterType).GetTransparentProxy();
        try { return ctor.Invoke(args); }
        catch (TargetInvocationException ex) { throw new Exception("the start window's model: " + ex.InnerException, ex.InnerException); }
        finally { Call(choice, null, "FinishShow", new object[] { null }); }
    }

    static List<string> CareerNavies(object definition, object model)
    {
        // CareerSetupViewModel's own rule: the nations with Career starts whose side is the one the window was built for.
        string side = (string)Get(Get(model, "_options"), "PlayerSideId");
        var starts = T("Core.Sim.CareerStarts");
        return ((IEnumerable)Call(starts, null, "Nations", definition)).Cast<string>()
            .Where(n => (string)Get(Call(starts, null, "SideOf", definition, n), "id") == side).ToList();
    }

    static bool Apart(object a, object b, double gap) => !(bool)Call(a.GetType(), a, "Touches", b, gap);

    static string Map(object definition)
    {
        var chartType = T("UI.Start.StartChart");
        var starts = T("Core.Sim.CareerStarts");
        var map = T("Core.Sim.StartMap");
        var place = T("UI.Start.StartPlace");
        var theatre = T("UI.Start.StartTheatre");
        var box = theatre.GetNestedType("Box", All);
        var circle = chartType.GetNestedType("Circle", All);
        var noCircles = Activator.CreateInstance(typeof(List<>).MakeGenericType(circle));
        var round = chartType.GetMethod("FrameRound", All);
        var layout = chartType.GetMethod("Lay", All);
        int charts = 0, names = 0, marks = 0;
        foreach (string nation in ((IEnumerable)Call(starts, null, "Nations", definition)).Cast<string>())
        {
            string side = (string)Get(Call(starts, null, "SideOf", definition, nation), "id");
            var points = new Dictionary<string, ValueTuple<double, double>>();
            var list = ((IEnumerable)Call(starts, null, "For", definition, nation)).Cast<object>().ToList();
            foreach (var s in list)
                if (Call(map, null, "PointOf", definition, s) is ValueTuple<double, double> at) points[(string)Get(s, "id")] = at;
            // The Start step's map of all the navy's starts, then each start's near map, at the window's least and full sizes.
            foreach (var (only, width, height, margin, span) in new[] { (false, 1162, 898, 46.0, 12.0), (false, 600, 516, 46.0, 12.0) }
                .Concat(points.Keys.Select(_ => (true, 660, 400, 22.0, 6.5))).Select(x => x))
            {
                foreach (var ids in only ? points.Keys.Select(k => new[] { k }) : new[] { points.Keys.ToArray() })
                {
                    object chart = Activator.CreateInstance(chartType, All, null, new[] { definition, null, null, (object)only }, null);
                    chartType.GetField("Side", All).SetValue(chart, side);
                    object frame = round.Invoke(null, new object[] { ids.Select(i => points[i]).ToList(), noCircles, width, height, margin, span });
                    var places = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(place));
                    foreach (string id in ids)
                    {
                        object one = Activator.CreateInstance(place, true);
                        place.GetProperty("Id", All)?.SetValue(one, id, null); place.GetField("Id", All)?.SetValue(one, id);
                        place.GetProperty("Name", All)?.SetValue(one, id, null); place.GetField("Name", All)?.SetValue(one, id);
                        places.Add(one);
                    }
                    Func<string, ValueTuple<double, double>?> where = id => points[id];
                    layout.Invoke(chart, new object[] { frame, width, height, places, where });
                    charts++;
                    // _fixed holds the start marks and names, then each base's mark and name, in pairs.
                    var all = ((IEnumerable)Get(chart, "_fixed")).Cast<object>().ToList();
                    int bases = ((IList)Get(chart, "Marks")).Count * 2, first = all.Count - bases;
                    marks += bases / 2;
                    for (int i = first; i < all.Count; i++)
                    {
                        names++;
                        for (int j = first; j < i; j++)
                            Check((i - first) / 2 == (j - first) / 2 || Apart(all[i], all[j], 0), nation + ": two bases touch on DCM's own start map");
                        for (int j = 0; j < first; j++)
                            Check(Apart(all[i], all[j], 0), nation + ": a base touches a start on DCM's own start map");
                    }
                }
                if (only) break;
            }
        }
        Check(charts > 0 && marks > 0, "the start maps carry bases (" + charts + " maps, " + marks + " bases)");
        return charts + " start maps with " + marks + " named bases, none touching";
    }

    // What Unity and Noesis do themselves, which are not here: the game's folders, the flag pictures, the marks' shapes and the sea names' colour.
    static bool Folder(ref string __result) { __result = Path.GetTempPath(); return false; }
    static bool Nothing() => false;

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            Console.WriteLine("World side choice: this Dynamic Campaign Mod has the one-page start screen; its pins are in BetaApiTests. 0 checks passed here.");
            return;
        }
        object definition = Call(T("Core.Data.CampaignDefinition"), null, "Load", Path.GetFullPath(args[3]));
        var choice = rt.GetType("Sest.RuntimeFixes.WorldSideChoice", true);
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, null, "Bind", dcm);
        Check((bool)Call(choice, null, "IsWorld", definition), "the shipped campaign is one of the GCO campaigns");
        var stand = new HarmonyLib.Harmony("test.stand-ins");
        foreach (string folder in new[] { "streamingAssetsPath", "persistentDataPath" })
            stand.Patch(typeof(UnityEngine.Application).GetProperty(folder).GetGetMethod(), new HarmonyLib.HarmonyMethod(typeof(WorldSideChoiceTests).GetMethod("Folder", All)));
        stand.Patch(T("UI.Kit.UnitImages").GetMethod("Flag", All), new HarmonyLib.HarmonyMethod(typeof(WorldSideChoiceTests).GetMethod("Nothing", All)));
        stand.Patch(typeof(Noesis.Geometry).GetMethod("Parse", new[] { typeof(string) }), new HarmonyLib.HarmonyMethod(typeof(WorldSideChoiceTests).GetMethod("Nothing", All)));
        stand.Patch(T("UI.Start.StartSea").GetMethod("InkOf", All), new HarmonyLib.HarmonyMethod(typeof(WorldSideChoiceTests).GetMethod("Nothing", All)));
        Call(choice, null, "Install");

        var left = new List<string>();
        var sides = ((IEnumerable)Get(definition, "sides")).Cast<object>().ToDictionary(s => (string)Get(s, "id"));
        Check(sides.ContainsKey("blue") && sides.ContainsKey("red"), "the campaign has a blue and a red side");
        // As DCM ships it: the first playable side, and only its navies in a Career.
        object plain = Model(choice, definition, false, left);
        string alone = (string)Get(Get(plain, "_options"), "PlayerSideId");
        var pages = new List<string>();
        var summary = new List<string>();
        foreach (string id in new[] { "red", "blue" })
        {
            string other = id == "red" ? "blue" : "red";
            choice.GetField("chosen", All).SetValue(null, id);
            object model = Model(choice, definition, true, left);
            Check((string)Get(Get(model, "_options"), "PlayerSideId") == id, id + ": Theatre Commander starts with it");
            var own = ((IEnumerable)Get(sides[id], "nations")).Cast<string>().ToList();
            var foe = ((IEnumerable)Get(sides[other], "nations")).Cast<string>().ToList();
            Check(((IList)Get(model, "Side")).Count > 0 && ((IList)Get(model, "Against")).Count > 0 &&
                  Ids(Get(model, "Side")).Intersect(Ids(Get(model, "Against"))).Count() == 0, id + ": the page names its nations against the others");
            var navies = CareerNavies(definition, model);
            Check(navies.Count > 0 && navies.All(own.Contains) && !navies.Any(foe.Contains), id + ": a Career offers its navies: " + string.Join(", ", navies));
            summary.Add(id + " " + navies.Count + " Career navies");
            // Another mode, the other difficulty, a rebuild, and back to the same step.
            foreach (string mode in new[] { "TheatreCommander", "Career" })
            {
                var modeValue = Enum.Parse(T("Core.State.CampaignMode"), mode);
                var hard = Enum.Parse(T("Core.State.Difficulty"), "Hard");
                Call(model.GetType(), model, "ChooseMode", modeValue);
                Call(model.GetType(), model, "ChooseDifficulty", hard);
                var kept = (object[])Call(choice, null, "Choices", model);
                object again = Model(choice, definition, true, left);
                Check(Get(again, "_page").ToString() == "First", "a new window opens on its first page");
                Call(choice, null, "Resume", again, kept[0], kept[1]);
                Check(Get(again, "_page").ToString() == "Campaign" && Equals(Get(Get(again, "_options"), "Mode"), modeValue) &&
                      (Equals(Get(Get(again, "_options"), "Difficulty"), hard) || !(bool)Get(again, "DifficultyOffered")),
                      id + ": the rebuilt window is on the Campaign step with " + mode + " and the chosen difficulty");
            }
            ((Action)Get(model, "_back"))();
            Check(left.Count == 1, "the model's _back is the window's own Back action"); left.Clear();
        }
        choice.GetField("chosen", All).SetValue(null, "red");
        Check((string)Get(Get(Model(choice, definition, false, left), "_options"), "PlayerSideId") == alone, "outside this window's build the prefix changes nothing");
        // The start window of a line-up of the player's own (WorldSidesRules.cs): China with the coalition, India against it.
        var lineup = (Dictionary<string, string>)Call(choice, null, "Lineup", definition);
        lineup["China"] = "blue"; lineup["India"] = "red"; lineup["Japan"] = "neutral";
        object made = Call(choice, null, "Make", Path.GetFullPath(args[3]), lineup);
        Check((bool)Call(choice, null, "IsWorld", made), "a line-up of the player's own is GCO");
        foreach (string id in new[] { "red", "blue" })
        {
            choice.GetField("chosen", All).SetValue(null, id);
            object model = Model(choice, made, true, left);
            var navies = CareerNavies(made, model);
            Check((string)Get(Get(model, "_options"), "PlayerSideId") == id && navies.All(n => lineup[n] == id) && navies.Contains(id == "red" ? "India" : "China") && !navies.Contains("Japan"),
                "the line-up's window for " + id + " offers " + string.Join(", ", navies));
            Call(choice, null, "Resume", model, Get(Get(model, "_options"), "Mode"), Get(Get(model, "_options"), "Difficulty"));
            Check(Get(model, "_page").ToString() == "Campaign", "the line-up's window goes back to the Campaign step");
        }
        string map = Map(definition), theirs = Map(made);
        Console.WriteLine("World side choice: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + " (without it only " + alone + "; "
            + string.Join(", ", summary) + "; " + map + "); no Unity, nothing drawn, no PC gameplay claim.");
    }
}
