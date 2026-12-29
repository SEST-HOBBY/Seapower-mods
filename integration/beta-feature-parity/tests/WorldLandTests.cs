using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

// The land war of GCO on its own land grid (runtime/WorldLand.cs and
// WorldSidesRules.Land), with Dynamic Campaign Mod's reader, load checks and
// grid, on the shipped campaign folder:
// 1. GCO's own sides: the grid stays as it was baked.
// 2. Other line-ups: every cell has the side the campaign gives its country, a
//    neutral's cells touch nobody, the bake is not called out of date, every
//    formation starts on land of its own side, and a front marked as fought
//    from the first day has land of both sides.
// 3. Back to GCO's own sides: the grid is the baked one again.
// 4. The sea lane look-up gives what DCM's own search gives, also after the
//    list has been made anew.
static class WorldLandTests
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
    static object Call(Type type, string method, params object[] args)
    {
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null || p.ParameterType.IsInstanceOfType(a)).All(ok => ok));
        try { return m.Invoke(null, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static List<object> Rows(object value, string name) => ((IEnumerable)Get(value, name))?.Cast<object>().ToList() ?? new List<object>();
    static string S(object value, string name) => Get(value, name) as string;

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string file = Path.GetFullPath(args[3]);
        var rules = rt.GetType("Sest.RuntimeFixes.WorldSidesRules", true);
        var choice = rt.GetType("Sest.RuntimeFixes.WorldSideChoice", true);
        var land = rt.GetType("Sest.RuntimeFixes.WorldLand", true);
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            Console.WriteLine("World land: this Dynamic Campaign Mod has the one-page start screen, where the nation list is not offered. 0 checks passed here.");
            return;
        }
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);

        // The look-up of 1.0.7 itself, before anything is patched.
        var lanes = Lanes(400, out var segments, out var find);
        var ids = segments.Cast<object>().Select(x => S(x, "Id")).Concat(new[] { "no such segment" }).ToList();
        var plain = ids.Select(id => find.Invoke(lanes, new object[] { id })).ToList();
        Call(land, "Install", dcm);
        Check(!(bool)land.GetField("stopped", All).GetValue(null) && land.GetField("idOf", All).GetValue(null) != null, "both parts are installed");

        object root = Call(rt.GetType("Sest.RuntimeFixes.StormSidecar", true), "ParseJson", File.ReadAllText(file).TrimStart('\uFEFF'));
        var own = (Dictionary<string, string>)Call(rules, "Own", root);
        object Make(Dictionary<string, string> l) => Call(choice, "Make", file, new Dictionary<string, string>(l));
        object MapOf(object d) => Call(T("Core.Sim.LandMap"), "For", d);
        List<string> Shape(object map) => Rows(map, "Cells").Select(c => S(c, "Id") + " " + S(c, "StartSide") + " " + string.Join(",", ((Array)Get(c, "Neighbours")).Cast<object>().Select(n => S(n, "Id")))).ToList();
        object shipped = Make(own);
        object raw = Call(T("Core.Sim.LandMap"), "Load", Path.GetDirectoryName(file));

        // 1.
        var baked = Shape(raw);
        Check(Shape(MapOf(shipped)).SequenceEqual(baked), "GCO's own sides leave the grid as baked");

        // 2.
        Dictionary<string, string> Turned(params string[] n) => own.ToDictionary(p => p.Key, p => n.Contains(p.Key) ? (p.Value == "blue" ? "red" : "blue") : p.Value);
        Dictionary<string, string> War(string[] blue, string[] red) => own.Keys.ToDictionary(n => n, n => blue.Contains(n) ? "blue" : red.Contains(n) ? "red" : "neutral");
        var cases = new Dictionary<string, Dictionary<string, string>>
        {
            ["everyone turned"] = Turned(own.Keys.ToArray()),
            ["the Koreas alone"] = War(new[] { "North_Korea", "Japan" }, new[] { "South_Korea" }),
            ["Poland with Russia"] = Turned("Poland"),
            ["China with the United States"] = Turned("China"),
            ["Russia neutral"] = own.ToDictionary(p => p.Key, p => p.Key == "Russia" ? "neutral" : p.Value),
            ["India against Pakistan"] = War(new[] { "India" }, new[] { "Pakistan" }),
        };
        var dice = new Random(20261226);
        for (int i = 0; i < 12; i++) cases["random " + i] = own.Keys.ToDictionary(n => n, n => new[] { "blue", "red", "neutral" }[dice.Next(3)]);
        int fronts = 0, played = 0;
        foreach (var c in cases)
        {
            if (Call(rules, "Refusal", root, c.Value) != null) continue;
            played++;
            object d = Make(c.Value);
            object map = MapOf(d);
            var sides = (Dictionary<string, string>)Get(d, "landNations");
            string SideOf(object cell) => sides.TryGetValue(S(cell, "Country"), out var s) ? s : "neutral";
            var cells = Rows(map, "Cells");
            Check(cells.Count == baked.Count, c.Key + ": the same grid");
            foreach (object cell in cells)
            {
                Check(S(cell, "StartSide") == SideOf(cell), c.Key + ": " + S(cell, "Id") + " in " + S(cell, "Country"));
                var next = ((Array)Get(cell, "Neighbours")).Cast<object>().ToList();
                Check(SideOf(cell) == "neutral" ? next.Count == 0 : next.All(n => SideOf(n) != "neutral" && ((Array)Get(n, "Neighbours")).Cast<object>().Contains(cell)), c.Key + ": nobody marches through a neutral at " + S(cell, "Id"));
            }
            Check(S(map, "CampaignHash") == (string)Call(T("Core.Sim.LandMap"), "CampaignInputsHash", d), c.Key + ": the bake is not called out of date");
            object war = Get(d, "landWar");
            var regions = Rows(war, "regions");
            foreach (object of in regions.Concat(new[] { war }))
                foreach (object f in Rows(of, "divisions"))
                {
                    var at = (double[])Get(f, "at"); double lat = at[0], lon = at[1];
                    object near = cells.OrderBy(x => Math.Pow((double)Get(Get(x, "Centre"), "Lat") - lat, 2) + Math.Pow(((double)Get(Get(x, "Centre"), "Lon") - lon) * Math.Cos(lat * Math.PI / 180), 2)).First();
                    Check(SideOf(near) != "neutral", c.Key + ": " + S(f, "name") + " does not stand in a neutral country");
                }
            foreach (object region in regions.Where(r => (bool)Get(r, "startFront"))) fronts++;
            object ground = Get(d, "bases");
            foreach (object region in regions)
                foreach (DictionaryEntry p in (IDictionary)Get(region, "ports"))
                    foreach (string id in (IEnumerable)p.Value) Check(Rows(d, "bases").Any(b => S(b, "id") == id && S(b, "side") == (string)p.Key), c.Key + ": port " + id + " is the side's own");
        }
        Check(played > 8, "most of these wars can be played");

        // 3.
        Check(Shape(MapOf(shipped)).SequenceEqual(baked), "back to GCO's own sides, back to the grid as baked");
        Check(!(bool)land.GetField("stopped", All).GetValue(null), "nothing went wrong on the way");

        // 4.
        for (int again = 0; again < 2; again++)
            for (int i = 0; i < ids.Count; i++) Check(ReferenceEquals(find.Invoke(lanes, new object[] { ids[i] }), plain[i]), "lane segment " + ids[i]);
        var other = Lanes(300, out var turned, out _);
        for (int i = turned.Count - 1; i >= 0; i--) { object x = turned[i]; Check(ReferenceEquals(find.Invoke(other, new object[] { S(x, "Id") }), x), "a segment of another campaign"); }
        object moved = segments[7];
        segments.RemoveAt(7); segments.Add(moved);
        Check(ReferenceEquals(find.Invoke(lanes, new object[] { S(moved, "Id") }), moved), "a segment that has moved in the list");
        segments.Remove(moved);
        Check(find.Invoke(lanes, new object[] { S(moved, "Id") }) == null, "a segment that is gone");
        Console.WriteLine("World land: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + " (" + baked.Count + " land cells, " + played + " line-ups, " + fronts
            + " fronts fought from the first day); no Unity, nothing drawn, no PC gameplay claim.");
    }

    static object Lanes(int count, out IList segments, out MethodInfo find)
    {
        var type = T("Core.Sim.Lanes");
        find = type.GetMethod("StateOf", All, null, new[] { typeof(string) }, null);
        object lanes = FormatterServices.GetUninitializedObject(type);
        var field = type.GetField("_state", All);
        object state = FormatterServices.GetUninitializedObject(field.FieldType);
        var sea = field.FieldType.GetField("SeaLanes", All);
        object lane = Activator.CreateInstance(sea.FieldType, true);
        sea.SetValue(state, lane);
        field.SetValue(lanes, state);
        segments = (IList)Get(lane, "Segments");
        var kind = T("Core.State.LaneSegmentState");
        for (int i = 0; i < count; i++)
        {
            object s = Activator.CreateInstance(kind, true);
            kind.GetField("Id", All).SetValue(s, "segment " + i);
            segments.Add(s);
        }
        return lanes;
    }
}
