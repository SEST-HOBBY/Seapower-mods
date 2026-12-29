using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// GCO with the player's own Red and Blue (runtime/WorldSidesRules.cs, the
// nation list of WorldSideChoice.cs) on the shipped campaign.json, with
// Dynamic Campaign Mod's own reader and load checks:
// 1. The line-up code in the campaign id: every nation once, both ways, an
//    older and shorter code, text that is none.
// 2. GCO's own line-up opens GCO itself, under its own id. GCO's sides through
//    the rules and the JSON writer lose nothing but what is worked out anew.
// 3. Swapped, one nation out, one nation against the world, small wars and
//    random line-ups: each is loaded by CampaignDefinition.FromText, and the
//    result holds only what its line-up says (bases, forces, fleets over every
//    sea region, buy lists, yards, Career navies, both sides playable).
// 4. A line-up that cannot be played is refused in words.
// The panel (Noesis) is only drawn in the game.
static class WorldSidesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm;
    static Type rules;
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
        rules = rt.GetType("Sest.RuntimeFixes.WorldSidesRules", true);
        var choice = rt.GetType("Sest.RuntimeFixes.WorldSideChoice", true);
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            Console.WriteLine("World sides: this Dynamic Campaign Mod has the one-page start screen, where the nation list is not offered. 0 checks passed here.");
            return;
        }
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        Check(choice.GetField("fromText", All).GetValue(null) != null && choice.GetField("folderOf", All).GetValue(null) != null, "the nation list binds to this Dynamic Campaign Mod");

        object Parse() => Call(rt.GetType("Sest.RuntimeFixes.StormSidecar", true), "ParseJson", File.ReadAllText(file).TrimStart('\uFEFF'));
        object root = Parse();
        var own = (Dictionary<string, string>)Call(rules, "Own", root);
        var order = (string[])rules.GetField("Order", All).GetValue(null);
        var seas = (Dictionary<string, double[]>)rules.GetField("Seas", All).GetValue(null);
        Check(order.Distinct().Count() == order.Length && own.Keys.OrderBy(x => x).SequenceEqual(order.OrderBy(x => x)), "every GCO nation has its place in the code, once");
        string first = string.Join(" ", order.Take(43));
        Check(first == "US Australia Japan France Italy UK Norway Spain Germany Netherlands Greece Poland Turkey Sweden Belgium Denmark Canada South_Korea Philippines Thailand NewZealand RoC Israel UAE Qatar Kuwait Saudi Brazil India Egypt Chile Morocco Nigeria Kenya China Russia Iran North_Korea Vietnam Indonesia Pakistan Algeria South_Africa",
            "the order of the code is as first published: saves are found by it, so nations are only ever added at its end");

        // 1. The code.
        var dice = new Random(20261226);
        string[] three = { "blue", "red", "neutral" };
        Dictionary<string, string> Any(double neutral) => own.Keys.ToDictionary(n => n, n => dice.NextDouble() < neutral ? "neutral" : three[dice.Next(2)]);
        string Code(Dictionary<string, string> l) => (string)Call(rules, "Code", l);
        for (int i = 0; i < 500; i++)
        {
            var l = Any(dice.NextDouble());
            string code = Code(l);
            var back = (Dictionary<string, string>)Call(rules, "Decode", code, own);
            Check(code.Length == 15 && l.All(p => back[p.Key] == p.Value), "a line-up is read back from its code " + code);
        }
        var older = (Dictionary<string, string>)Call(rules, "Decode", Code(own.Keys.ToDictionary(n => n, n => "red")).Substring(0, 14), own);
        Check(older.Count == own.Count && older["Algeria"] == "red" && older["South_Africa"] == own["South_Africa"], "a nation the code does not know yet keeps GCO's own side");
        foreach (string no in new[] { "", null, "ABC", "a-b", new string('a', 16) })
            Check(rules.GetMethod("Decode", All).Invoke(null, new object[] { no, own }) == null, "no line-up in " + no);

        // 2. GCO's own.
        object shipped = Call(choice, "Make", file, new Dictionary<string, string>(own));
        Check(S(shipped, "id") == "sest.world_sandbox_2028.regional" && S(shipped, "FilePath") == file, "GCO's own line-up is GCO itself");
        foreach (var f in Rows(shipped, "forces")) Home[S(f, "name")] = S(f, "base");
        var plain = Counts(shipped);
        object again = Again(Parse(), own, file);
        var remade = Counts(again);
        Check(remade.SequenceEqual(plain), "GCO's own sides through the rules: " + string.Join(" ", remade) + " for " + string.Join(" ", plain));
        foreach (var f in Rows(shipped, "fleets"))
                Check(Rows(again, "fleets").Any(g => S(g, "id") == S(f, "id") && S(g, "base") == S(f, "base") && ((IEnumerable)Get(g, "regions")).Cast<string>().OrderBy(x => x).SequenceEqual(((IEnumerable)Get(f, "regions")).Cast<string>().OrderBy(x => x))),
                    "GCO's own fleets keep their seas: " + S(f, "id"));
        int NotesOf(object d) => Rows(d, "LoadNotes").Count;
        int notes = NotesOf(shipped);

        // 3. Line-ups.
        var cases = new List<KeyValuePair<string, Dictionary<string, string>>>();
        void Case(string name, Dictionary<string, string> l) => cases.Add(new KeyValuePair<string, Dictionary<string, string>>(name, l));
        Dictionary<string, string> Turned(params string[] turned) => own.ToDictionary(p => p.Key, p => turned.Contains(p.Key) ? (p.Value == "blue" ? "red" : "blue") : p.Value);
        Dictionary<string, string> War(string[] blue, string[] red) => own.Keys.ToDictionary(n => n, n => blue.Contains(n) ? "blue" : red.Contains(n) ? "red" : "neutral");
        Case("everyone turned", Turned(own.Keys.ToArray()));
        Case("India against its partners", Turned("India"));
        Case("Japan and South Korea turned", Turned("Japan", "South_Korea"));
        Case("China and the United States together", Turned("China"));
        Case("NATO split", Turned("Turkey", "Greece", "France"));
        Case("Australia alone against Indonesia and China", War(new[] { "Australia" }, new[] { "Indonesia", "China" }));
        Case("Japan against China", War(new[] { "Japan" }, new[] { "China" }));
        Case("India against Pakistan", War(new[] { "India" }, new[] { "Pakistan" }));
        Case("the United States against the world", own.Keys.ToDictionary(n => n, n => n == "US" ? "blue" : "red"));
        Case("Iran against the world", own.Keys.ToDictionary(n => n, n => n == "Iran" ? "red" : "blue"));
        Case("the Koreas alone", War(new[] { "North_Korea", "Japan" }, new[] { "South_Korea" }));
        int random = args.Length > 4 ? int.Parse(args[4]) : 40;
        for (int i = 0; i < random; i++) Case("random " + i, Any(new[] { 0, 0.3, 0.6, 0.85 }[i % 4]));
        foreach (string n in own.Keys.Where((n, i) => i % 4 == 0)) { var l = new Dictionary<string, string>(own); l[n] = "neutral"; Case(n + " neutral", l); }

        int played = 0, refused = 0, closed = 0, grown = 0;
        var tried = new HashSet<string>();
        foreach (var c in cases)
        {
            var l = c.Value;
            string why = (string)Call(rules, "Refusal", root, l);
            if (why != null) { refused++; Check(why.StartsWith("Blue ") || why.StartsWith("Red "), c.Key + ": refused in words: " + why); continue; }
            object d;
            try { d = Call(choice, "Make", file, new Dictionary<string, string>(l)); }
            catch (Exception ex) { throw new Exception(c.Key + " (" + Code(l) + "): Dynamic Campaign Mod refused it: " + ex.Message, ex); }
            played++;
            Holds(c.Key, d, l, own, seas, ref closed);
            Check(NotesOf(d) <= notes, c.Key + ": no new load note: " + string.Join(" | ", Rows(d, "LoadNotes").Take(3)));
            foreach (string side in new[] { "blue", "red" })
            {
                var n = (int[])Call(rules, "Strength", root, l, side);
                Check(n[0] == l.Values.Count(x => x == side) && n[1] >= 0 && n[2] >= 0, c.Key + ": strength of " + side);
            }
        }
        // 3b. Neutral countries that join a war under way: each of the played
        // line-ups, with up to three of its neutrals on either side.
        foreach (var c in cases.Where(c => c.Value.ContainsValue("neutral") && Call(rules, "Refusal", root, c.Value) == null))
        {
            var joined = new Dictionary<string, string>();
            var now = new Dictionary<string, string>(c.Value);
            foreach (string n in c.Value.Keys.Where(n => c.Value[n] == "neutral").OrderBy(n => tried.Contains(n) ? 1 : 0).ThenBy(n => dice.Next()).Take(3))
            {
                string side = three[dice.Next(2)];
                if (!(bool)Call(choice, "MayJoin", file, now, n, side)) side = side == "blue" ? "red" : "blue";
                if (!(bool)Call(choice, "MayJoin", file, now, n, side)) continue;
                joined[n] = now[n] = side; tried.Add(n);
            }
            if (joined.Count == 0) continue;
            string who = c.Key + " with " + string.Join(", ", joined.Select(p => p.Key + " " + p.Value));
            object before = Call(choice, "Make", file, new Dictionary<string, string>(c.Value)), after;
            try { after = Call(choice, "Make", file, new Dictionary<string, string>(c.Value), joined); }
            catch (Exception ex) { throw new Exception(who + ": Dynamic Campaign Mod refused it: " + ex.Message, ex); }
            grown++;
            Check(S(after, "id") == S(before, "id") && NotesOf(after) <= notes, who + ": the same campaign to its saves, no new load note: " + string.Join(" | ", Rows(after, "LoadNotes").Take(3)));
            string Row(object b) => S(b, "id") + S(b, "side") + S(b, "supplyFrom") + S(b, "port");
            Check(Rows(after, "bases").Take(Rows(before, "bases").Count).Select(Row).SequenceEqual(Rows(before, "bases").Select(Row)), who + ": the bases of the war stand as they were");
            Check(Rows(after, "bases").Skip(Rows(before, "bases").Count).All(b => joined.TryGetValue(S(b, "nation"), out var s) && s == S(b, "side")), who + ": the new ones are the joined countries'");
            string Fleet(object f) => S(f, "id") + S(f, "base") + string.Join(",", ((IEnumerable)Get(f, "regions")).Cast<string>());
            Check(Rows(after, "fleets").Select(Fleet).SequenceEqual(Rows(before, "fleets").Select(Fleet)), who + ": the fleets keep their seas");
            Check(Rows(after, "forces").Count > Rows(before, "forces").Count && !Rows(after, "labels").Any(x => joined.Keys.Any(n => S(x, "text") == (string)Call(rules, "Name", n) + " (neutral)")), who + ": they bring forces, and their label goes");
            var back = (Dictionary<string, string>)Call(rules, "Joined", (Dictionary<string, string>)Call(choice, "StartOf", file, S(after, "id")), Call(choice, "Lineup", after));
            Check(back.Count == joined.Count && joined.All(p => back[p.Key] == p.Value), who + ": the campaign itself says who joined");
        }
        Check(grown > 10 && tried.Count > 35, "many countries joined many wars: " + grown + ", " + tried.Count);
        var usa = War(new[] { "US" }, new[] { "China" });
        Check((bool)Call(choice, "MayJoin", file, usa, "Japan", "blue") && !(bool)Call(choice, "MayJoin", file, usa, "Japan", "red") && (bool)Call(choice, "MayJoin", file, usa, "Iran", "red") && !(bool)Call(choice, "MayJoin", file, usa, "China", "blue"),
            "a host of American bases joins only the American side");
        Check(!(bool)Call(choice, "MayJoin", file, War(new[] { "China" }, new[] { "Japan" }), "US", "blue") && (bool)Call(choice, "MayJoin", file, War(new[] { "China" }, new[] { "Japan" }), "US", "red"), "and America joins only its hosts' side");
        // The page's own checks never change GCO's file as read.
        Check(played > cases.Count / 2, "most line-ups can be played: " + played + " of " + cases.Count);

        // 4. Refusals.
        foreach (var l in new[] { own.Keys.ToDictionary(n => n, n => "blue"), own.Keys.ToDictionary(n => n, n => "neutral"), War(new[] { "US" }, new[] { "Kenya" }) })
            Check(Call(rules, "Refusal", root, l) != null, "refused");

        // The cables: only the enemy's.
        Func<Dictionary<string, string>, string, string> cable = (l, side) => (string)Call(rules, "CableSide", side, (Func<string, string>)(n => l.TryGetValue(n, out var s) && s != "neutral" ? s : null));
        Check(cable(own, "blue") == "blue" && cable(own, "red") == "red", "GCO's own cables");
        var turned = Turned(own.Keys.ToArray());
        Check(cable(turned, "blue") == "red" && cable(turned, "red") == "blue", "the cables follow the nations when the colours are turned");
        Check(cable(War(new[] { "India" }, new[] { "Pakistan" }), "blue") == null, "no cable of a neutral");
        Check((string)Call(choice, "Title", Turned("China")) == "China blue", "a line-up is named by what is moved");
        var few = Turned("China").Keys.ToDictionary(n => n, n => n == "US" || n == "China" ? "blue" : n == "India" || n == "Iran" ? "red" : "neutral");
        Check((string)Call(choice, "Title", few) == "China, United States against India, Iran", "with most nations neutral a line-up is named by its two sides");
        Console.WriteLine("World sides: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + " (" + played + " line-ups loaded by its own reader, " + refused
            + " refused in words, " + closed + " forces moved off closed bases, " + grown + " wars joined by neutrals); no Unity, nothing drawn, no PC gameplay claim.");
    }

    // GCO's sides through Apply, as if they were a line-up of the player's.
    static object Again(object root, Dictionary<string, string> own, string file)
    {
        Call(rules, "Apply", root, own, "sest.world_sandbox_2028.sides.test");
        string json = (string)Call(rules, "Json", root);
        var read = T("Core.Data.CampaignDefinition").GetMethod("FromText", All);
        var a = read.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
        a[0] = json; a[1] = file;
        try { return read.Invoke(null, a); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }

    static List<int> Counts(object d) => new[] { "sides", "bases", "forces", "patrols", "fleets", "catalogue", "yards", "aircraftYards", "enemyDistractions", "labels" }
        .Select(n => Rows(d, n).Count).Concat(new[] { Rows(Get(d, "careerStarts"), "starts").Count }).ToList();

    static void Holds(string name, object d, Dictionary<string, string> l, Dictionary<string, string> own, Dictionary<string, double[]> seas, ref int moved)
    {
        Check(S(d, "id").StartsWith("sest.world_sandbox_2028.sides.") && ((Dictionary<string, string>)Call(rules, "Decode", S(d, "id").Substring(30), own)).All(p => l[p.Key] == p.Value), name + ": the id carries the line-up");
        var sides = Rows(d, "sides");
        Check(sides.Count == 2 && sides.All(s => (bool)Get(s, "Playable")), name + ": both sides are playable");
        foreach (var s in sides)
            Check(((IEnumerable)Get(s, "nations")).Cast<string>().OrderBy(x => x).SequenceEqual(l.Where(p => p.Value == S(s, "id")).Select(p => p.Key).OrderBy(x => x)), name + ": the nations of " + S(s, "id"));
        var bases = Rows(d, "bases").ToDictionary(b => S(b, "id"));
        Check(bases.Values.All(b => l[S(b, "nation")] == S(b, "side")), name + ": every base is its nation's side's");
        foreach (var f in Rows(d, "forces")) Check(S(f, "side") == S(bases[S(f, "base")], "side"), name + ": a force and its base");
        foreach (var c in Rows(d, "catalogue")) Check(l[S(c, "nation")] == S(c, "side"), name + ": buy list, " + S(c, "unit"));
        var fleets = Rows(d, "fleets");
        foreach (var s in sides)
        {
            var seen = fleets.Where(f => S(f, "side") == S(s, "id")).SelectMany(f => ((IEnumerable)Get(f, "regions")).Cast<string>()).ToList();
            Check(seen.Count == seas.Count && seen.Distinct().Count() == seas.Count, name + ": the fleets of " + S(s, "id") + " share out every sea once");
            var navies = ((IEnumerable)Call(T("Core.Sim.CareerStarts"), "Nations", d)).Cast<string>().Where(n => l[n] == S(s, "id")).ToList();
            Check(navies.Count > 0, name + ": " + S(s, "id") + " has a Career navy");
        }
        foreach (var f in fleets) Check(S(bases[S(f, "base")], "side") == S(f, "side") && S(bases[S(f, "depot")], "side") == S(f, "side"), name + ": a fleet's port and depot are its side's");
        var starts = Rows(Get(d, "careerStarts"), "starts");
        foreach (var s in starts)
        {
            string side = l[((IEnumerable)Get(s, "nations")).Cast<string>().First()];
            if (S(s, "base") is string at) Check(S(bases[at], "side") == side, name + ": a Career start's base");
            if (Get(s, "firstOrder") is object o && S(o, "base") is string post) Check(S(bases[post], "side") == side, name + ": a first order's base");
        }
        // The land war: every land on the side of its nation (or of the one it follows), nothing left of a neutral.
        object war = Get(d, "landWar");
        string Army(string nation) => l.TryGetValue(nation, out var x) ? x : nation == "Finland" ? l["Norway"] : nation == "Belarus" ? l["Russia"] : l["Poland"];
        var countries = (IDictionary)Get(war, "countries");
        foreach (var p in (Dictionary<string, string>)Get(d, "landNations"))
            Check((p.Value != "neutral") == countries.Contains(p.Key) && (p.Value == "neutral" || Army(S(countries[p.Key], "nation") ?? p.Key.Replace(' ', '_')) == p.Value), name + ": the side of " + p.Key);
        foreach (var of in Rows(war, "regions").Concat(new[] { war }))
            foreach (var f in Rows(of, "divisions")) Check(S(f, "side") == Army(S(f, "nation")), name + ": " + S(f, "name") + " fights for its nation");
        moved += Rows(d, "forces").Count(f => Home.TryGetValue(S(f, "name"), out var at) && at != S(f, "base"));
    }
    static readonly Dictionary<string, string> Home = new Dictionary<string, string>();
}
