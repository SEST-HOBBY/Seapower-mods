using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

// GCO's start window on Dynamic Campaign Mod 1.0.7 (WorldStartPages), with
// DCM's real start map and painter on the shipped GCO campaign, no Unity:
// 1. A drag, the wheel and the reset: the view that is asked for, that DCM
//    lays out exactly that view with base names apart, that a later view asked
//    for while one is being painted wins, and that DCM's own view comes back.
// 2. Every strength and flaw the Officer step can offer has its line.
// The window itself (the mouse, the words on the page) is only seen in the game.
static class WorldStartPagesTests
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
    static object Call(object target, Type type, string method, params object[] args)
    {
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null || p.ParameterType.IsInstanceOfType(a)).All(ok => ok));
        try { return m.Invoke(target, args); }
        catch (TargetInvocationException ex) { throw new Exception(method + ": " + ex.InnerException, ex.InnerException); }
    }
    static bool Near(double a, double b, double by = 1e-6) => Math.Abs(a - b) <= by;

    // What Unity and Noesis do themselves, which are not here.
    static bool Folder(ref string __result) { __result = Path.GetTempPath(); return false; }
    static bool Nothing() => false;
    static ManualResetEventSlim gate = new ManualResetEventSlim(true);
    static bool Paint(ref int[] __result) { gate.Wait(); __result = new int[0]; return false; }
    static bool Land(ref object __result) => false;
    static object picture;
    static bool Upload(ref Noesis.ImageSource __result) { __result = (Noesis.ImageSource)picture; return false; }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Run(rt, args);
    }

    static void Run(Assembly rt, string[] args)
    {
        var pages = rt.GetType("Sest.RuntimeFixes.WorldStartPages", true);
        bool steps = (bool)Call(null, pages, "Bind", dcm);
        if (!steps)
        {
            Console.WriteLine("World start pages: this Dynamic Campaign Mod has the one-page start screen and the feature stands down. 0 checks passed here.");
            return;
        }
        object definition = Call(null, T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
        var me = typeof(WorldStartPagesTests);
        var stand = new HarmonyLib.Harmony("test.stand-ins");
        void Stub(MethodBase m, string with) => stand.Patch(m, new HarmonyLib.HarmonyMethod(me.GetMethod(with, All)));
        foreach (string folder in new[] { "streamingAssetsPath", "persistentDataPath" }) Stub(typeof(UnityEngine.Application).GetProperty(folder).GetGetMethod(), "Folder");
        Stub(typeof(Noesis.Geometry).GetMethod("Parse", new[] { typeof(string) }), "Nothing");
        Stub(T("UI.Start.StartSea").GetMethod("InkOf", All), "Nothing");
        Stub(T("UI.Kit.ChartTexture").GetMethod("PaintColours", All), "Upload");
        var heights = T("Core.Geo.Heightmap");
        object flat = Call(null, heights, "Made", Activator.CreateInstance(T("Core.Data.GeoBounds")), (Func<double, double, short>)((a, b) => 0));
        land = flat;
        Stub(heights.GetMethod("Load", All), "Loaded");
        Stub(dcm.GetTypes().Single(t => t.Name == "TheatreRelief").GetMethods(All).Single(m => m.Name == "Paint"), "Paint");
        picture = FormatterServices.GetUninitializedObject(typeof(Noesis.BitmapImage));
        GC.SuppressFinalize(picture);

        // ---- the shape of a moved view
        var viewType = pages.GetNestedType("View", All);
        object View(double a, double b, double c, double d)
        {
            object v = Activator.CreateInstance(viewType);
            foreach (var (n, x) in new[] { ("LatMin", a), ("LatMax", b), ("LonMin", c), ("LonMax", d) }) viewType.GetField(n, All).SetValue(v, x);
            return v;
        }
        double[] D(object v) => new[] { "LatMin", "LatMax", "LonMin", "LonMax" }.Select(n => (double)Get(v, n)).ToArray();
        object Moved(object v, double s, double x, double y) => pages.GetMethod("Moved", All).Invoke(null, new object[] { v, s, x, y, 1000, 800, 800 });
        object square = View(-20, 20, 100, 150);
        Check(D(Moved(square, 1, 0, 0)).Zip(D(square), (p, q) => Near(p, q)).All(k => k), "nothing moved, nothing changed");
        var east = D(Moved(square, 1, -200, 0));
        Check(Near(east[2], 110) && Near(east[3], 160) && Near(east[0], -20), "a drag to the left by a fifth shows a fifth further east");
        var north = D(Moved(square, 1, 0, 80));
        Check(Near((north[0] + north[1]) / 2, 4) && Near(north[1] - north[0], 40), "a drag down by a tenth shows a tenth further north");
        var near = D(Moved(square, 2, -500, -400));
        Check(Near(near[1] - near[0], 20) && Near(near[3] - near[2], 25) && Near((near[2] + near[3]) / 2, 125), "twice as near round the middle keeps the middle");
        foreach (double y in new[] { -1e5, -900, 900, 1e5 })
            foreach (double x in new[] { -1e5, 0, 1e5 })
                foreach (double s in new[] { 0.01, 0.3, 1, 8, 1000 })
                {
                    var v = D(Moved(square, s, x, y));
                    Check(v[0] >= -85 - 1e-9 && v[1] <= 85 + 1e-9 && v[1] - v[0] <= 80 + 1e-9 && v[3] - v[2] <= 350 + 1e-9 && v[3] > v[2] && v[1] > v[0] && Math.Abs((v[2] + v[3]) / 2) <= 180 + 1e-9,
                        "the view stays on the globe: " + string.Join(" ", v));
                }

        // ---- DCM's own map and painter
        Call(null, pages, "Hook");
        object painter = Activator.CreateInstance(T("UI.Start.StartPainter"), "test");
        var mapType = T("UI.Start.StartTheatreMap");
        object map = mapType.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { definition, null, "blue", painter });
        const int W = 1261, H = 898, P = H + 36;
        object button = Activator.CreateInstance(T("UI.Start.StartTheatre").GetNestedType("Box", All), W - 161.0, 14.0, 128.0, 26.0);
        mapType.GetMethod("Lay", All).Invoke(map, new[] { W, H, P, button });
        var places = new List<double[]>();
        var handType = pages.GetNestedType("MapHand", All);
        object hand = handType.GetConstructors(All).Single().Invoke(new object[] { map, (Action<double, double, double>)((s, x, y) => places.Add(new[] { s, x, y })) });
        bool Ready() => (bool)Get(hand, "Ready");
        bool Waits() => (bool)Get(hand, "Waiting");
        void Settle() { for (int i = 0; i < 6000 && (Waits() || Get(map, "_picture") == null); i++) { Call(hand, handType, "Tick"); Call(map, mapType, "Refresh"); Thread.Sleep(5); } }
        double[] Laid() => D(Call(null, pages, "Read", Get(map, "Frame")));
        List<string> Names() => ((IEnumerable)Get(map, "Marks")).Cast<object>().Select(m => (string)Get(m, "Name")).ToList();

        Check(!Ready(), "nothing moves before the first picture");
        Settle();
        Check(Ready(), "the first picture is there");
        var home = Laid();
        var homeNames = Names();
        Check(homeNames.Count > 5, "DCM's own view names bases");

        Call(hand, handType, "Shift", -400.0, 100.0);
        Check(Laid().SequenceEqual(home) && places.Last().SequenceEqual(new[] { 1.0, -400, 100 }), "a drag only shifts what is drawn");
        gate.Reset();
        handType.GetMethod("Ask", All, null, Type.EmptyTypes, null).Invoke(hand, null);
        Call(hand, handType, "Tick");
        Check(Waits() && Laid().SequenceEqual(home) && Get(map, "_picture") != null, "the old picture stays while the new one is painted");
        // Another drag before it is ready: only the last view counts.
        Call(hand, handType, "Shift", -200.0, 0.0);
        handType.GetMethod("Ask", All, null, Type.EmptyTypes, null).Invoke(hand, null);
        gate.Set();
        Settle();
        var moved = Laid();
        Check(!Waits() && Near((moved[2] + moved[3]) / 2, (home[2] + home[3]) / 2 + 600.0 / W * (home[3] - home[2]), 1e-6) && moved[1] > home[1], "the last view asked for is laid out");

        // DCM's refresh may take the finished painting before our tick sees it: the view must still be laid out.
        Call(hand, handType, "Shift", -50.0, 0.0);
        handType.GetMethod("Ask", All, null, Type.EmptyTypes, null).Invoke(hand, null);
        for (int i = 0; i < 2000 && Get(painter, "Picture") == null; i++) Thread.Sleep(5);
        Check(Waits() && Get(painter, "_pixels") == null, "the painting was taken before the tick");
        Call(hand, handType, "Tick");
        Check(!Waits() && Laid()[2] > moved[2], "a painting taken by another reader is laid out all the same");
        Call(hand, handType, "Shift", 50.0, 0.0);
        handType.GetMethod("Ask", All, null, Type.EmptyTypes, null).Invoke(hand, null);
        Settle();
        Check(places.Last().SequenceEqual(new[] { 1.0, 0, 0 }) && Get(map, "_picture") != null, "and the picture stands where it was put");
        var there = Names();
        Check(!there.SequenceEqual(homeNames), "other bases are named there");

        // Round the globe: names stay apart, and no turn of the globe hides a base (the campaign writes these from 122 to -76 degrees, past 180).
        int named = 0;
        var seen = new HashSet<string>();
        for (int i = 0; i < 14; i++)
        {
            Call(hand, handType, "Shift", -700.0, i % 4 < 2 ? 120.0 : -120.0);
            handType.GetMethod("Ask", All, null, Type.EmptyTypes, null).Invoke(hand, null);
            Settle();
            var v = Laid();
            var marks = ((IEnumerable)Get(map, "Marks")).Cast<object>().ToList();
            named += marks.Count;
            seen.UnionWith(Names());
            var boxes = marks.Select(m => { double l = (float)Get(m, "Left"), t = (float)Get(m, "Top"), n = l + (float)Get(m, "NameLeft"); return (l: Math.Min(l, n), t, r: Math.Max(l + 18, n + (float)Get(m, "NameWidth")), b: t + 18); }).ToList();
            for (int a = 0; a < boxes.Count; a++)
            {
                Check(boxes[a].l >= 0 && boxes[a].r <= W && boxes[a].t >= 0 && boxes[a].b <= H, "a base stands inside the picture");
                for (int b = 0; b < a; b++)
                    Check(boxes[a].l >= boxes[b].r || boxes[b].l >= boxes[a].r || boxes[a].t >= boxes[b].b || boxes[b].t >= boxes[a].b, "two bases touch");
            }
        }
        foreach (string far in new[] { "Yokosuka Naval Base", "Joint Base Pearl Harbor-Hickam", "Naval Base San Diego", "Naval Station Norfolk", "Toulon Naval Base", "Karachi Naval Dockyard" })
            Check(seen.Contains(far), "the way round the globe passes " + far);

        // The wheel keeps the place under the mouse.
        Call(hand, handType, "Home"); Settle();
        Check(Laid().Zip(home, (p, q) => Near(p, q)).All(k => k) && Names().SequenceEqual(homeNames), "the reset is DCM's own view");
        int before = places.Count;
        Call(hand, handType, "Home");
        Check(!Waits() && places.Count > before, "a second reset has nothing to wait for");
        double lonAt = home[2] + 300.0 / W * (home[3] - home[2]);
        Call(hand, handType, "Zoom", 1.25, 300.0, H / 2.0); Settle();
        var nearer = Laid();
        Check(Near(nearer[1] - nearer[0], (home[1] - home[0]) / 1.25, 1e-6) && Near(nearer[2] + 300.0 / W * (nearer[3] - nearer[2]), lonAt, 1e-6), "the wheel zooms round the mouse");
        for (int i = 0; i < 30; i++) Call(hand, handType, "Zoom", 1.25, 300.0, 300.0);
        Settle();
        Check(Near(((double[])Laid())[1] - Laid()[0], 6.0 * H / P, 1e-6), "and stops at its nearest");

        // Another window size: DCM lays its own view out, and the hand starts from there.
        mapType.GetMethod("Lay", All).Invoke(map, new[] { 699, 516, 552, Activator.CreateInstance(button.GetType(), 699 - 161.0, 14.0, 128.0, 26.0) });
        var small = Laid();
        Settle();
        Check(Ready() && !Waits() && Laid().SequenceEqual(small), "a new window size starts from DCM's own view");
        // Another map (the Recap step's) never sees the moved view.
        object recap = mapType.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { definition, null, "blue", null });
        mapType.GetMethod("Lay", All).Invoke(recap, new[] { W, H, P, button });
        Check(D(Call(null, pages, "Read", Get(recap, "Frame"))).Zip(home, (p, q) => Near(p, q)).All(k => k), "the Recap step keeps DCM's view");

        // ---- strengths and flaws
        object book = Call(null, T("Core.Data.CommanderBook"), "Load", Path.GetFullPath(args[4]));
        var traits = ((IEnumerable)Call(null, T("Core.Sim.PlayerCommander"), "Traits", book)).Cast<object>().ToList();
        foreach (object t in traits)
        {
            string note = (string)Call(null, pages, "Note", (string)Get(t, "id"));
            Check(note.Length > 10 && char.IsUpper(note[0]) && note.EndsWith("."), Get(t, "id") + " has its line: " + note);
            Check(note.Length <= 60, Get(t, "id") + ": two lines at most: " + note);
        }
        Check(traits.Count(t => (string)Get(t, "kind") == "flaw") > 3 && traits.Count(t => (string)Get(t, "kind") != "flaw") > 5, "both lists were read");
        Check((string)pages.GetMethod("Note", All).Invoke(null, new object[] { "" }) == "" && (string)pages.GetMethod("Note", All).Invoke(null, new object[] { null }) == "", "no flaw, no line");
        Console.WriteLine("World start pages: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + " (" + traits.Count + " strengths and flaws; "
            + named + " base names round the globe); no Unity, nothing drawn, no PC gameplay claim.");
        Environment.Exit(0);
    }

    static object land;
    static bool Loaded(ref object __result) { __result = land; return false; }
}
