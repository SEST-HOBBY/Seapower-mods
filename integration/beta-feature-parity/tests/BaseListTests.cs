using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

// The BASES list (BaseList.cs, BaseListRules.cs) on the real
// DynamicCampaignMod.dll and the shipped GCO campaign: the hook is installed on
// DCM's own campaign screen, the list is gathered from a war of DCM's own
// classes for both sides, a career's command and a lesson's base, and searched.
// The rules are checked by themselves. The UI library is not here, so the
// button, the window and the clicks are only seen in the game.
// Usage: BaseListTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> <sest-tutorial.json>
static class BaseListTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static object Get(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType)
        {
            if (t.GetField(name, All) is FieldInfo f) return f.GetValue(value);
            if (t.GetProperty(name, All) is PropertyInfo p) return p.GetValue(value, null);
        }
        throw new MissingMemberException(value.GetType().FullName, name);
    }
    static void Set(object value, string name, object to)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType)
            if (t.GetField(name, All) is FieldInfo f) { f.SetValue(value, to); return; }
        throw new MissingMemberException(value.GetType().FullName, name);
    }
    static object New(string type) => Activator.CreateInstance(T(type), true);
    static object Call(Type type, string method, params object[] args)
    {
        try { return type.GetMethods(All).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static object Rule(string method, params object[] args) => Call(R("BaseListRules"), method, args);
    static List<object> Items(object list) => ((IEnumerable)list).Cast<object>().ToList();

    static object Entry(string name, string field = null, string nation = "US", string kind = "NavalBase", double lat = 0, double lon = 0, bool lesson = false, bool his = false, int ships = 0, int squadrons = 0)
    {
        object e = Activator.CreateInstance(R("BaseListRules").GetNestedType("Entry", All), true);
        foreach (var x in new Dictionary<string, object> { ["Name"] = name, ["Field"] = field, ["Nation"] = nation, ["Kind"] = kind, ["Lat"] = lat, ["Lon"] = lon, ["Lesson"] = lesson, ["His"] = his, ["Ships"] = ships, ["Squadrons"] = squadrons }) Set(e, x.Key, x.Value);
        return e;
    }
    static object ListOf(IEnumerable<object> entries)
    {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(R("BaseListRules").GetNestedType("Entry", All)));
        foreach (object e in entries) list.Add(e);
        return list;
    }
    static List<string> Names(object ordered) => Items(ordered).Select(e => (string)Get(e, "Name")).ToList();
    static List<string> Found(object all, string search, double lat = 0, double lon = 0) => Names(Rule("Order", all, search, lat, lon));

    static void Rules()
    {
        foreach (var x in new[] { ("Al-Khadim", "al khadim"), ("  RAF  Akrotiri (Cyprus) ", "raf akrotiri cyprus"), ("Łask", "lask"), ("Haakonsvern", "haakonsvern"), ("Réunion", "reunion"), ("Pearl Harbor–Hickam", "pearl harbor hickam"), ("Ma'aten", "maaten"), (null, "") })
            Check((string)Rule("Plain", x.Item1) == x.Item2, "plain words of " + x.Item1 + ": " + Rule("Plain", x.Item1));
        double miles = (double)Rule("MilesBetween", 35.5, 24.1, 36.6, -6.35), across = (double)Rule("MilesBetween", 0.0, 179.5, 0.0, -179.5);
        Check(miles > 1430 && miles < 1500, "Souda Bay to Rota: " + miles);
        Check(across > 59 && across < 61, "over the date line: " + across);

        object souda = Entry("Naval Support Activity Souda Bay", "Naval Support Activity Souda Bay airfield", lat: 35.5, lon: 24.1, ships: 6, squadrons: 1), lask = Entry("Lask Air Base", null, "Poland", "AirBase", 51.5, 19.2, squadrons: 2),
            rota = Entry("Naval Station Rota", null, "US", lat: 36.6, lon: -6.35, ships: 1), port = Entry("Port of Gdynia", null, "Poland", "Port", 54.5, 18.5), island = Entry("Alaska", null, "US", "AirBase", 60, -150);
        object all = ListOf(new[] { island, port, rota, lask, souda });
        Check(Found(all, "", 35, 24).SequenceEqual(new[] { "Naval Support Activity Souda Bay", "Lask Air Base", "Port of Gdynia", "Naval Station Rota", "Alaska" }), "nearest to the map's middle first");
        Set(lask, "His", true); Set(port, "Lesson", true);
        Check(Found(all, "", 35, 24).Take(3).SequenceEqual(new[] { "Port of Gdynia", "Lask Air Base", "Naval Support Activity Souda Bay" }), "the lesson's base, then the career's own command, then the nearest");
        Set(lask, "His", false); Set(port, "Lesson", false);
        Check(Found(all, "sou").SequenceEqual(new[] { "Naval Support Activity Souda Bay" }) && Found(all, "SOUDA bay").Count == 1 && Found(all, "bay souda").Count == 1, "a word inside a long name, any order");
        Check(Found(all, "las").SequenceEqual(new[] { "Lask Air Base", "Alaska" }), "a name that begins so stands before one that only holds it");
        Check(Found(all, "poland").Count == 2 && Found(all, "poland port").SequenceEqual(new[] { "Port of Gdynia" }) && Found(all, "airfield poland").SequenceEqual(new[] { "Lask Air Base" }), "nation and kind are found too");
        Check(Found(all, "xyz").Count == 0, "nothing");

        Check((string)Rule("Line", souda) == "US · naval base and airfield · 6 ships, 1 squadron" && (string)Rule("Line", rota) == "US · naval base · 1 ship" && (string)Rule("Line", lask) == "Poland · airfield · 2 squadrons" && (string)Rule("Line", port) == "Poland · port", "the line under the name");
        Check((string)Rule("Foot", 0, "xyz") == "No base of your side has this name." && (string)Rule("Foot", 0, " ") == "Your side holds no base." && (string)Rule("Foot", 200, "") == "" && (string)Rule("Foot", 220, "") == "20 more. Type a name to find them.", "the line under the list");
        Check((bool)Rule("TooFarOut", 3.0) && (bool)Rule("TooFarOut", 23.9) && !(bool)Rule("TooFarOut", 24.0) && !(bool)Rule("TooFarOut", 60.0) && !(bool)Rule("TooFarOut", 0.0), "the player's own zoom stays when the symbols can be read");

        // The window area of a 1920 x 1080 screen; the lesson card of DCM in its corner.
        var box = R("BaseListRules").GetNestedType("Box", All);
        Func<double, double, double, double, object> card = (x, y, w, h) => { object b = Activator.CreateInstance(box); Set(b, "X", x); Set(b, "Y", y); Set(b, "Width", w); Set(b, "Height", h); return b; };
        Func<double, double, object, (double, double)> stand = (button, width, at) =>
        {
            var a = new object[] { button, 400.0, 500.0, width, 1028.0, at, null, null };
            R("BaseListRules").GetMethod("Stand", All).Invoke(null, a);
            return ((double)a[6], (double)a[7]);
        };
        Check(stand(1700, 1920, null) == (1500, 528) && stand(1900, 1920, null) == (1512, 528) && stand(20, 1920, null) == (8, 528), "above its button, inside the window area");
        Check(stand(1700, 1920, card(1452, 600, 468, 428)) == (1044, 528), "left of the lesson card");
        Check(stand(1700, 1920, card(200, 100, 468, 428)) == (1500, 528), "a card that is elsewhere does not matter");
        Check(stand(500, 1920, card(300, 600, 468, 428)) == (776, 528), "right of a card at the left edge");
    }

    static object definition;

    static object War(string side)
    {
        object state = New("Core.State.CampaignState");
        Set(state, "Definition", definition); Set(state, "PlayerSideId", side);
        var owner = (IDictionary)Get(state, "BaseOwner");
        foreach (object b in Items(Get(definition, "bases"))) owner[(string)Get(b, "id")] = (string)Get(b, "side");
        return state;
    }
    static object Force(string side, string port, int ships)
    {
        object force = New("Core.State.TaskForce");
        Set(force, "SideId", side); Set(force, "PortId", port);
        for (int i = 0; i < ships; i++) ((IList)Get(force, "Ships")).Add(New("Core.State.Hull"));
        return force;
    }
    static object Squadron(string side, string home, int aircraft)
    {
        object squadron = New("Core.State.Squadron");
        Set(squadron, "SideId", side); Set(squadron, "BaseId", home);
        for (int i = 0; i < aircraft; i++) ((IList)Get(squadron, "Airframes")).Add(RuntimeHelpers.GetUninitializedObject(T("Core.State.Airframe")));
        return squadron;
    }
    static object Gather(object state, params string[] lesson) => Call(R("BaseList"), "Gather", state, lesson.Length == 0 ? null : new HashSet<string>(lesson));

    static void Lists(string tutorial)
    {
        const string souda = "med_souda_bay_nsa", beside = "med_souda_bay_nsa_air";
        var bases = Items(Get(definition, "bases"));
        Func<string, string> name = id => (string)Get(bases.Single(b => (string)Get(b, "id") == id), "name");
        foreach (string side in new[] { "blue", "red" })
        {
            object state = War(side), list = Gather(state);
            var places = Items(list).Select(e => (string)Get(Get(e, "Place"), "id")).ToList();
            // Every base of the side stands in the list once: by itself or as the airfield of its port.
            var fields = Items(list).Where(e => Get(e, "Field") != null).Select(e => (string)Get(e, "Field")).ToList();
            var ours = bases.Where(b => (string)Get(b, "side") == side).ToList();
            Check(places.Distinct().Count() == places.Count && places.All(id => ours.Any(b => (string)Get(b, "id") == id)), side + ": only this side's bases, each once");
            Check(ours.All(b => places.Contains((string)Get(b, "id")) || fields.Contains((string)Get(b, "name"))), side + ": and none is missing");
            Check(places.Count < ours.Count && places.Count <= 200, side + ": " + places.Count + " rows for " + ours.Count + " bases");
            // A search for any base's own name finds it first.
            foreach (object e in Items(list)) { var hits = Found(list, (string)Get(e, "Name")); Check(hits.First() == (string)Get(e, "Name"), side + ": \"" + Get(e, "Name") + "\" finds itself, not " + hits.First()); }
        }

        object war = War("blue");
        foreach (object f in new[] { Force("blue", souda, 2), Force("blue", souda, 3), Force("red", souda, 4), Force("blue", null, 5) }) ((IList)Get(war, "TaskForces")).Add(f);
        object convoy = Force("blue", souda, 9); Set(convoy, "Convoy", RuntimeHelpers.GetUninitializedObject(T("Core.State.Convoy"))); ((IList)Get(war, "TaskForces")).Add(convoy);
        foreach (object q in new[] { Squadron("blue", beside, 6), Squadron("blue", souda, 2), Squadron("blue", beside, 0) }) ((IList)Get(war, "Squadrons")).Add(q);
        object there = Items(Gather(war)).Single(e => (string)Get(Get(e, "Place"), "id") == souda);
        Check((int)Get(there, "Ships") == 5 && (int)Get(there, "Squadrons") == 2 && (string)Get(there, "Field") == name(beside), "Souda Bay with its airfield, its ships and squadrons: " + Rule("Line", there));

        // The port is lost, its airfield still holds: the airfield has the row.
        ((IDictionary)Get(war, "BaseOwner"))[souda] = "red";
        object held = Items(Gather(war)).Single(e => ((string)Get(Get(e, "Place"), "id")).StartsWith(souda));
        Check((string)Get(Get(held, "Place"), "id") == beside && Get(held, "Field") == null && (string)Get(held, "Kind") == "AirBase", "the airfield alone");
        ((IDictionary)Get(war, "BaseOwner"))[souda] = "blue";
        ((IDictionary)Get(war, "BaseOwner"))[beside] = "red";
        Check(Get(Items(Gather(war)).Single(e => (string)Get(Get(e, "Place"), "id") == souda), "Field") == null, "the port alone");
        ((IDictionary)Get(war, "BaseOwner"))[beside] = "blue";

        // Every base a lesson points at that is ours stands first in the list.
        string lessons = File.ReadAllText(tutorial);
        int pointed = 0;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(lessons, "\"bases\":\\s*\\[([^\\]]+)\\]"))
        {
            var ids = m.Groups[1].Value.Split(',').Select(x => x.Trim().Trim('"')).ToArray();
            object own = bases.FirstOrDefault(b => ids.Contains((string)Get(b, "id")) && (string)Get(b, "side") == "blue");
            if (own == null) continue;
            pointed++;
            var first = Items(Rule("Order", Gather(war, ids), "", 0.0, -150.0)).First();
            Check((bool)Get(first, "Lesson") && ((string)Get(first, "Name") == (string)Get(own, "name") || (string)Get(first, "Field") == (string)Get(own, "name")), "the lesson's base comes first: " + string.Join(", ", ids));
        }
        Check(pointed >= 5, "lessons with a base of ours: " + pointed);
        foreach (string word in new[] { "Souda", "Lask" }) Check(Found(Gather(war), word).First().Contains(word), "the lesson's word \"" + word + "\" finds it");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Rules();
        if (T("UI.CampaignUI").GetField("_bottomAlways", All) == null)
        {
            Console.WriteLine("Bases list: " + checks + " checks of the rules passed; this Dynamic Campaign Mod has no bottom bar for the button and the feature stands down.");
            return;
        }
        definition = Call(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
        var console = Console.Out;
        var log = new StringWriter();
        Console.SetOut(log);
        try { Call(R("BaseList"), "Install", dcm); }
        finally { Console.SetOut(console); }
        Check(log.ToString().Contains("installed on Dynamic Campaign Mod") && (bool)R("BaseList").GetField("on", All).GetValue(null), "installed: " + log);
        var hooks = HarmonyLib.Harmony.GetPatchInfo(T("UI.CampaignUI").GetMethod("Frame", All, null, Type.EmptyTypes, null));
        Check(hooks.Postfixes.Count(p => p.owner == "io.github.sest-hobby.base-list") == 1, "one hook on the campaign screen");
        Lists(Path.GetFullPath(args[4]));
        Console.WriteLine("Bases list: " + checks + " checks passed on Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + "'s own campaign classes; the button, the window and the clicks not run, no PC gameplay claim.");
    }
}
