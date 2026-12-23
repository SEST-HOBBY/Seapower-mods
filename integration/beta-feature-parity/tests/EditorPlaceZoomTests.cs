using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// The mission editor's places by zoom (EditorPlaceZoom.cs): the rules
// (EditorPlaceZoomRules: the setting, a place's room on the map, list ranks,
// the zoom each place is shown from, the list kept in order; EditorPlaceSet:
// one load of places through zooms, a reload, the game emptying the list,
// another mod's changes), run on the places the editor really has: the game's
// lists as captured and MNO's own. Then the premises read from the game's
// code (the loader names a place by its section and adds it to
// MissionEditorModel.Cities, the map draws that list and nothing else reads
// it, the game empties it before a mission's lists are loaded afresh, the
// editor's map opens at zoom 4, the map's scale per zoom level) and the
// bindings on the assembly given. Args: flat references, candidate
// SEST.RuntimeFixes.dll, the game's campaigns folder as captured, MNO's
// editor-places folder. No Unity and no XAML: how the map looks is the PC
// test's.
static class EditorPlaceZoomTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static string summary = "";

    // The lists a new mission records (the game's config.ini, [MissionEditor]).
    static readonly string[] MissionLists = { "britishisles_cities", "cities" };
    static readonly string[] OtherGameLists = { "asia_ports", "middleeast_cities", "oceania_cities", "soviet_cities_west", "soviet_ports_east", "us_cities_atlantic", "us_cities_gulf", "us_cities_pacific" };

    static List<EditorPlaceZoomRules.Place> Read(string file, int rank)
    {
        var places = new List<EditorPlaceZoomRules.Place>();
        string name = null;
        foreach (string raw in File.ReadAllLines(file))
        {
            string line = EditorDefaultsRules.Content(raw);
            if (line.StartsWith("[") && line.EndsWith("]")) { name = line.Substring(1, line.Length - 2).Trim(); continue; }
            int equals = line.IndexOf('=');
            if (name == null || equals <= 0 || !line.Substring(0, equals).Trim().Equals("Location", StringComparison.OrdinalIgnoreCase)) continue;
            string[] parts = line.Substring(equals + 1).Split(',');
            places.Add(new EditorPlaceZoomRules.Place
            {
                Name = name, Rank = rank,
                Latitude = double.Parse(parts[0].Trim(), System.Globalization.CultureInfo.InvariantCulture),
                Longitude = double.Parse(parts[1].Trim(), System.Globalization.CultureInfo.InvariantCulture),
            });
        }
        return places;
    }

    // The editor's places as a new mission has them with EditorWorldPlaces on,
    // in the order the game loads them.
    static List<EditorPlaceZoomRules.Place> World(string campaigns, string own)
    {
        var places = new List<EditorPlaceZoomRules.Place>();
        foreach (string list in MissionLists) places.AddRange(Read(Path.Combine(campaigns, list + ".ini"), EditorPlaceZoomRules.ListRank("\\campaigns\\" + list + ".ini", true)));
        foreach (string list in OtherGameLists) places.AddRange(Read(Path.Combine(campaigns, list + ".ini"), EditorPlaceZoomRules.ListRank("\\campaigns\\" + list + ".ini", false)));
        foreach (string file in Directory.GetFiles(own, "*.ini").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            places.AddRange(Read(file, EditorPlaceZoomRules.ListRank("../../x/plugins/editor-places/" + Path.GetFileName(file), false)));
        return places;
    }

    static EditorPlaceZoomRules.Place P(string name, double latitude, double longitude, int rank = 0)
    {
        return new EditorPlaceZoomRules.Place { Name = name, Latitude = latitude, Longitude = longitude, Rank = rank };
    }

    static void Rules(string campaigns, string own)
    {
        string note;
        Check(EditorPlaceZoomRules.Read("1", out note) == EditorPlaceZoomRules.Mode.All && note == null, "1: every place by zoom");
        Check(EditorPlaceZoomRules.Read("", out note) == EditorPlaceZoomRules.Mode.All && EditorPlaceZoomRules.Read(null, out note) == EditorPlaceZoomRules.Mode.All && note == null, "no value: on");
        Check(EditorPlaceZoomRules.Read(" 0 ", out note) == EditorPlaceZoomRules.Mode.Off && note == null, "0: off");
        Check(EditorPlaceZoomRules.Read("added", out note) == EditorPlaceZoomRules.Mode.Added && EditorPlaceZoomRules.Read(" Added ", out note) == EditorPlaceZoomRules.Mode.Added && note == null, "added: only MNO's places give way");
        Check(EditorPlaceZoomRules.Read("2", out note) == EditorPlaceZoomRules.Mode.All && note != null && note.Contains("2"), "not understood: on, with the reason");

        Check(Math.Abs(EditorPlaceZoomRules.UnitsPerDegree(4) - 256.0 * 16 / 360) < 1e-9 && Math.Abs(EditorPlaceZoomRules.UnitsPerDegree(5) / EditorPlaceZoomRules.UnitsPerDegree(4) - 2) < 1e-12,
            "a degree is 256 * 2^zoom / 360 units: 11.4 at zoom 4, twice that a level closer");
        Check(EditorPlaceZoomRules.Bucket(4f) == 16 && EditorPlaceZoomRules.Bucket(3.99f) == 15 && EditorPlaceZoomRules.Bucket(4.24f) == 16 && EditorPlaceZoomRules.Bucket(4.25f) == 17, "zoom in quarter levels");
        Check(EditorPlaceZoomRules.Bucket(20f) == EditorPlaceZoomRules.EveryBucket && EditorPlaceZoomRules.Bucket(9f) == EditorPlaceZoomRules.EveryBucket && EditorPlaceZoomRules.Bucket(-3f) == 0
            && EditorPlaceZoomRules.Bucket(float.NaN) == EditorPlaceZoomRules.EveryBucket, "past either end, and a zoom that is no number shows everything");
        Check(EditorPlaceZoomRules.ZoomOf(16) == 4f && EditorPlaceZoomRules.ZoomOf(EditorPlaceZoomRules.EveryBucket) == EditorPlaceZoomRules.EveryZoom && EditorPlaceZoomRules.ZoomOf(EditorPlaceZoomRules.FirstBucket) == EditorPlaceZoomRules.FirstZoom, "and back");

        // A place's room: marker 11.25 either side, name from 15 on, 7.5 a letter, rows 22.5 high.
        double z4 = EditorPlaceZoomRules.UnitsPerDegree(4);
        var a = P("Ten letter", 0, 0);
        Check(EditorPlaceZoomRules.Touch(a, P("Same", 0, 0), z4) && EditorPlaceZoomRules.Touch(a, a, EditorPlaceZoomRules.UnitsPerDegree(18)), "two places at one spot touch at any zoom");
        double reach = (15 + 75 + 6 + 11.25) / z4;
        Check(EditorPlaceZoomRules.Touch(a, P("East", 0, reach - 0.01), z4) && !EditorPlaceZoomRules.Touch(a, P("East", 0, reach + 0.01), z4), "a place to the east touches while its marker is on the name (" + reach.ToString("0.00") + " degrees at zoom 4)");
        double back = (11.25 + 6 + 15 + 4 * 7.5) / z4;
        Check(EditorPlaceZoomRules.Touch(a, P("West", 0, -back + 0.01), z4) && !EditorPlaceZoomRules.Touch(a, P("West", 0, -back - 0.01), z4), "a place to the west touches while its own name reaches the marker");
        Check(EditorPlaceZoomRules.Touch(a, P("A longer name to the west", 0, -back - 0.01), z4), "a longer name reaches further");
        double rows = 24.5 / z4;
        Check(EditorPlaceZoomRules.Touch(a, P("North", rows - 0.01, 0), z4) && !EditorPlaceZoomRules.Touch(a, P("North", rows + 0.01, 0), z4) && !EditorPlaceZoomRules.Touch(a, P("South", -rows - 0.01, 0), z4),
            "rows 22.5 high with 2 between: " + rows.ToString("0.00") + " degrees of latitude at zoom 4");
        Check(!EditorPlaceZoomRules.Touch(a, P("East", 0, reach - 0.01), EditorPlaceZoomRules.UnitsPerDegree(4.25)), "zoomed in a quarter level, they are apart");
        Check(EditorPlaceZoomRules.Touch(P("Ten letter", 60, 0), P("East", 60, 2 * reach - 0.05), z4) && !EditorPlaceZoomRules.Touch(P("Ten letter", 60, 0), P("East", 60, 2 * reach + 0.05), z4),
            "at 60 north a degree of longitude is half as long");
        Check(EditorPlaceZoomRules.Touch(P("Fiji", -18, 179.5), P("Tonga", -18, -179.5), z4) && EditorPlaceZoomRules.Touch(P("Tonga", -18, -179.5), P("Fiji", -18, 179.5), z4), "across the date line");
        Check(EditorPlaceZoomRules.Touch(P(null, 0, 0), P(null, 0, 1), z4), "a place with no name still has its marker");

        Check(EditorPlaceZoomRules.ListRank("\\campaigns\\cities.ini", true) == 0 && EditorPlaceZoomRules.ListRank("../../x/editor-places/world-airports.ini", true) == 0, "a list the mission records: first");
        Check(EditorPlaceZoomRules.ListRank("\\campaigns\\asia_ports.ini", false) == EditorPlaceZoomRules.GameRank && EditorPlaceZoomRules.ListRank("/campaigns/Cities.ini", false) == EditorPlaceZoomRules.GameRank, "the game's other lists");
        string folder = "../../../../../workshop/content/1286220/3849057685/plugins/editor-places/";
        int[] ranks = new[] { "my-places", "naval-bases", "air-bases", "points", "\\campaigns\\x", "cities", "world-ports", "world-cities", "world-airports" }
            .Select(n => n.StartsWith("\\") ? EditorPlaceZoomRules.ListRank(n + ".ini", false) : EditorPlaceZoomRules.ListRank(folder + n + ".ini", false)).ToArray();
        Check(ranks.SequenceEqual(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }), "then the player's own list, naval bases, air bases, points, the game's other lists, key cities, ports, cities, airports: " + string.Join(",", ranks));
        Check(EditorPlaceZoomRules.ListRank(folder + "Naval-Bases.INI", false) == 2, "whatever the case of the name");
        foreach (string file in Directory.GetFiles(own, "*.ini"))
            Check(EditorPlaceZoomRules.ListRank(folder + Path.GetFileName(file), false) > EditorPlaceZoomRules.PlayerRank, "every list MNO ships has its rank: " + Path.GetFileName(file));
        Check(EditorPlaceZoomRules.Sections(new[] { "; note", "[London]", "Location=51.5, 0.1", " [ Port Said ] // Egypt", "#[Hidden]", "[]", "[Open", "x=[y]" }).SequenceEqual(new[] { "London", "Port Said" }), "section names as the game's reader has them");

        // The places the editor really has.
        var world = World(campaigns, own);
        int mission = world.Count(p => p.Rank == 0);
        Check(mission > 150 && world.Count > 1100, "the game's two lists and the rest of the world: " + mission + " + " + (world.Count - mission));
        var clock = Stopwatch.StartNew();
        int[] from = EditorPlaceZoomRules.ShownFrom(world, false);
        clock.Stop();
        Check(clock.ElapsedMilliseconds < 3000, "worked out in " + clock.ElapsedMilliseconds + " ms");
        Check(from.Length == world.Count && from.All(b => b >= EditorPlaceZoomRules.FirstBucket && b <= EditorPlaceZoomRules.EveryBucket), "every place has its zoom, from " + EditorPlaceZoomRules.FirstZoom + " to " + EditorPlaceZoomRules.EveryZoom);
        Check(from[0] == EditorPlaceZoomRules.FirstBucket, "the mission's first place is there from the start: " + world[0].Name);
        Check(from.SequenceEqual(EditorPlaceZoomRules.ShownFrom(world, false)), "the same every time");
        var counts = new List<string>();
        for (int bucket = EditorPlaceZoomRules.FirstBucket; bucket < EditorPlaceZoomRules.EveryBucket; bucket++)
        {
            double units = EditorPlaceZoomRules.UnitsPerDegree(EditorPlaceZoomRules.ZoomOf(bucket));
            var shown = Enumerable.Range(0, world.Count).Where(i => from[i] <= bucket).ToList();
            for (int x = 0; x < shown.Count; x++)
                for (int y = x + 1; y < shown.Count; y++)
                    if (EditorPlaceZoomRules.Touch(world[shown[x]], world[shown[y]], units))
                        Check(false, "at zoom " + EditorPlaceZoomRules.ZoomOf(bucket) + " " + world[shown[x]].Name + " and " + world[shown[y]].Name + " lie over each other");
            foreach (int i in Enumerable.Range(0, world.Count).Where(i => from[i] > bucket))
                if (!shown.Any(s => EditorPlaceZoomRules.Touch(world[s], world[i], units) || EditorPlaceZoomRules.Touch(world[i], world[s], units)))
                    Check(false, "at zoom " + EditorPlaceZoomRules.ZoomOf(bucket) + " " + world[i].Name + " is held back with nothing in its way");
            checks += 2;
            if (bucket % 4 == 0 && bucket >= 12) counts.Add(EditorPlaceZoomRules.ZoomOf(bucket) + ": " + shown.Count);
        }
        int openBucket = EditorPlaceZoomRules.Bucket(4f);
        int opening = from.Count(b => b <= openBucket);
        Check(opening > 150 && opening < 400, "on the editor's opening view (zoom 4) " + opening + " of " + world.Count + " places, none over another");
        Check(from.Count(b => b <= EditorPlaceZoomRules.EveryBucket) == world.Count, "every place from zoom " + EditorPlaceZoomRules.EveryZoom);
        // Who comes first: at the widest zoom the pick is made in the order
        // of rank, then of the list, so a place held back there has one
        // before it in that order in its way. (Closer in, a place already
        // shown stays, whatever its rank: that is what keeps zooming steady.)
        double widest = EditorPlaceZoomRules.UnitsPerDegree(EditorPlaceZoomRules.FirstZoom);
        bool Before(int x, int y) => world[x].Rank < world[y].Rank || (world[x].Rank == world[y].Rank && x < y);
        var first = Enumerable.Range(0, world.Count).Where(i => from[i] == EditorPlaceZoomRules.FirstBucket).ToList();
        foreach (int k in Enumerable.Range(0, world.Count).Where(i => from[i] > EditorPlaceZoomRules.FirstBucket))
            if (!first.Any(s => Before(s, k) && (EditorPlaceZoomRules.Touch(world[s], world[k], widest) || EditorPlaceZoomRules.Touch(world[k], world[s], widest))))
                Check(false, world[k].Name + " is held back at the widest zoom with nothing that comes before it in its way");
        checks++;
        // Zooming in only adds: a place shown at one level is shown at every closer one.
        for (int bucket = EditorPlaceZoomRules.FirstBucket; bucket < EditorPlaceZoomRules.EveryBucket; bucket++)
            Check(from.Count(b => b <= bucket) <= from.Count(b => b <= bucket + 1), "more places, never fewer, a quarter level closer than " + EditorPlaceZoomRules.ZoomOf(bucket));
        summary = world.Count + " real places (" + mission + " the game's own), shown by zoom " + string.Join(", ", counts) + ", all from " + EditorPlaceZoomRules.EveryZoom + "; " + clock.ElapsedMilliseconds + " ms";

        // "added": the mission's own places whole at every zoom, the others around them.
        int[] added = EditorPlaceZoomRules.ShownFrom(world, true);
        Check(Enumerable.Range(0, world.Count).All(i => (world[i].Rank == 0) == (added[i] == 0)), "added: the mission's own places are shown from the start, and only they");
        foreach (int bucket in new[] { 14, 16, 20, 24, 28, 32 })
        {
            double units = EditorPlaceZoomRules.UnitsPerDegree(EditorPlaceZoomRules.ZoomOf(bucket));
            var shown = Enumerable.Range(0, world.Count).Where(i => added[i] <= bucket).ToList();
            foreach (int x in shown.Where(i => world[i].Rank != 0))
                foreach (int y in shown.Where(i => i != x))
                    if (EditorPlaceZoomRules.Touch(world[x], world[y], units) || EditorPlaceZoomRules.Touch(world[y], world[x], units))
                        Check(false, "added, zoom " + EditorPlaceZoomRules.ZoomOf(bucket) + ": " + world[x].Name + " lies over " + world[y].Name);
            checks++;
        }
        Check(added.Count(b => b <= openBucket) >= mission, "added: at least the mission's " + mission + " on the opening view (" + added.Count(b => b <= openBucket) + ")");
        Check(EditorPlaceZoomRules.ShownFrom(new List<EditorPlaceZoomRules.Place>(), false).Length == 0, "no places");
        // Rank before order: a base listed last still comes before a city listed first.
        var pair = new List<EditorPlaceZoomRules.Place> { P("Big city", 10, 10, 8), P("Naval base", 10, 10.1, 2) };
        int[] two = EditorPlaceZoomRules.ShownFrom(pair, false);
        Check(two[1] == EditorPlaceZoomRules.FirstBucket && two[0] > two[1], "the base shows first, the city beside it joins at zoom " + EditorPlaceZoomRules.ZoomOf(two[0]));
    }

    sealed class City { internal readonly string Name; internal City(string name) { Name = name; } public override string ToString() { return Name; } }

    static void ListKeptInOrder()
    {
        var all = Enumerable.Range(0, 10).Select(i => (object)new City("a" + i)).ToArray();
        var list = new ObservableCollection<object>(all);
        var foreign = new City("another mod's");
        list.Insert(3, foreign);
        int events = 0, resets = 0;
        list.CollectionChanged += (s, e) => { events++; if (e.Action == NotifyCollectionChangedAction.Reset) resets++; };
        string Names() => string.Join(" ", list.Select(x => x.ToString() == "another mod's" ? "F" : x.ToString()));
        bool[] even = all.Select((x, i) => i % 2 == 0).ToArray();
        int changes = EditorPlaceZoomRules.Sync(list, all, even);
        Check(changes == 5 && events == 5 && Names() == "a0 a2 F a4 a6 a8", "the unwanted taken out one by one, another mod's place untouched: " + Names());
        Check(EditorPlaceZoomRules.Sync(list, all, even) == 0 && events == 5, "nothing to do: nothing touched");
        changes = EditorPlaceZoomRules.Sync(list, all, all.Select(x => true).ToArray());
        var ours = list.Where(x => !ReferenceEquals(x, foreign)).ToArray();
        Check(changes == 5 && events == 10 && resets == 0 && ours.SequenceEqual(all) && list.Count(x => ReferenceEquals(x, foreign)) == 1,
            "put back each in its place among the others, the list never emptied: " + Names());
        bool[] few = all.Select((x, i) => i == 7 || i == 9).ToArray();
        EditorPlaceZoomRules.Sync(list, all, few);
        Check(Names() == "F a7 a9" || Names() == "a7 F a9" || Names() == "a7 a9 F", "down to two: " + Names());
        EditorPlaceZoomRules.Sync(list, all, all.Select((x, i) => i >= 6).ToArray());
        Check(list.Where(x => !ReferenceEquals(x, foreign)).SequenceEqual(all.Skip(6)), "and up again in order: " + Names());

        // One load through zooms.
        var places = Enumerable.Range(0, 8).Select(i => (object)new City("p" + i)).ToArray();
        int[] from = { 4, 16, 17, 20, 36, 4, 18, 16 };
        var cities = new ObservableCollection<object>(places);
        var set = new EditorPlaceSet(cities);
        Check(set.Count == 0 && !set.Zoomed(4f), "before a load there is nothing to do");
        int outside = 0;
        cities.CollectionChanged += (s, e) => { if (!set.Changing) outside++; };
        set.Loaded(places, from, 4f);
        string Now() => string.Join(" ", cities.Select(x => x.ToString()));
        Check(Now() == "p0 p1 p5 p7" && set.Shown == 4 && set.Count == 8 && outside == 0, "at zoom 4: " + Now());
        Check(!set.Zoomed(4.1f) && !set.Zoomed(4.24f) && Now() == "p0 p1 p5 p7", "within the quarter level nothing changes");
        Check(set.Zoomed(4.25f) && Now() == "p0 p1 p2 p5 p7", "a quarter level in, one more, in its place: " + Now());
        Check(set.Zoomed(5f) && Now() == "p0 p1 p2 p3 p5 p6 p7", "zoom 5: " + Now());
        Check(!set.Zoomed(8.9f) && Now() == "p0 p1 p2 p3 p5 p6 p7", "nothing between 5 and 9 here");
        Check(set.Zoomed(9f) && Now() == "p0 p1 p2 p3 p4 p5 p6 p7" && cities.SequenceEqual(places), "zoom 9: every place, in the game's order");
        Check(!set.Zoomed(14f), "and beyond");
        Check(set.Zoomed(4f) && Now() == "p0 p1 p5 p7", "zoomed out again: as before");
        Check(set.Zoomed(2f) && Now() == "p0 p5", "further out: " + Now());
        // Another mod adds a place and takes one of ours out.
        var theirs = new City("theirs");
        cities.Add(theirs);
        cities.Remove(places[5]);
        set.Removed(places[5]);
        Check(outside == 2, "changes by someone else are seen as such");
        set.Zoomed(9f);
        Check(Now() == "p0 p1 p2 p3 p4 p6 p7 theirs", "their place stays, the one they took out is not put back: " + Now());
        set.Zoomed(2f);
        Check(Now() == "p0 theirs", "and theirs is never taken out: " + Now());
        // The game loads again without emptying the list (the editor's constructor): all back first.
        set.RestoreAll();
        Check(Now() == "p0 p1 p2 p3 p4 p6 p7 theirs", "before the game loads, its list is whole again: " + Now());
        var second = Enumerable.Range(0, 3).Select(i => (object)new City("q" + i)).ToArray();
        foreach (object q in second) cities.Add(q);
        var whole = cities.ToArray();
        set.Loaded(whole, whole.Select((x, i) => i % 2 == 0 ? 4 : 30).ToArray(), 4f);
        Check(set.Count == 11 && cities.Count == 6 && cities.SequenceEqual(whole.Where((x, i) => i % 2 == 0)), "the new load is the whole set: " + Now());
        // The game empties the list (a mission's lists loaded afresh): what was held back is let go.
        cities.Clear();
        set.Cleared();
        set.RestoreAll();
        Check(cities.Count == 0 && set.Count == 0 && !set.Zoomed(9f) && cities.Count == 0, "after the game emptied its list nothing of the old load comes back");
        foreach (object q in second) cities.Add(q);
        set.Loaded(second, new[] { 4, 20, 4 }, 4f);
        Check(Now() == "q0 q2" && set.Zoomed(5f) && Now() == "q0 q1 q2", "and the next load works as the first");
    }

    static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> types)
    {
        foreach (var t in types) { yield return t; foreach (var n in Types(t.NestedTypes)) yield return n; }
    }

    static bool Calls(MethodDefinition m, string declaring, string name)
    {
        return m.Body.Instructions.Any(i => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Newobj) && i.Operand is MethodReference r && r.Name == name && r.DeclaringType.Name == declaring);
    }

    static void GamePremises(string path)
    {
        using var module = ModuleDefinition.ReadModule(path);
        var types = Types(module.Types).ToList();
        var editor = types.Single(t => t.FullName == "SeapowerUI.ViewModels.MissionEditorViewModel");
        var map = types.Single(t => t.FullName == "SeapowerUI.ViewModels.MissionEditorMapViewModel");
        var model = types.Single(t => t.FullName == "SeaPower.MissionEditorModel");
        var cities = model.Fields.Single(f => f.Name == "Cities");
        Check(cities.IsStatic && cities.FieldType.FullName == "System.Collections.ObjectModel.ObservableCollection`1<SeaPower.CampaignCity>", "MissionEditorModel.Cities: one list of places for the editor, which tells of its changes");
        bool ReadsCities(MethodDefinition m) => m.HasBody && m.Body.Instructions.Any(i => (i.OpCode == OpCodes.Ldsfld || i.OpCode == OpCodes.Ldsflda) && i.Operand is FieldReference f && f.Name == "Cities" && f.DeclaringType.FullName == model.FullName);
        var readers = types.SelectMany(t => t.Methods).Where(ReadsCities).Select(m => m.DeclaringType.Name + "." + m.Name).OrderBy(n => n).ToList();
        Check(readers.SequenceEqual(new[] { "MissionEditorMapViewModel.get_MapCities", "MissionEditorViewModel.get_Cities" }), "read only through the editor's Cities and the map's MapCities: " + string.Join(", ", readers));
        bool Gets(MethodDefinition m, string type, string getter) => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == getter && r.DeclaringType.Name == type);
        var users = types.SelectMany(t => t.Methods).Where(m => Gets(m, "MissionEditorViewModel", "get_Cities") || Gets(m, "MissionEditorMapViewModel", "get_MapCities"))
            .Select(m => m.DeclaringType.Name + "." + m.Name).OrderBy(n => n).ToList();
        Check(users.SequenceEqual(new[] { "MissionEditorViewModel.BackgroundCityItems_CollectionChanged", "MissionEditorViewModel.LoadCityData" }),
            "and in code only the loader and the reload use them (the map's template binds MapCities): " + string.Join(", ", users));
        var load = editor.Methods.Single(m => m.Name == "LoadCityData");
        Check(load.Parameters.Count == 1 && load.Parameters[0].ParameterType.FullName == "System.String[]" && !load.IsStatic, "LoadCityData(string[] lists)");
        Check(Calls(load, "IniHandler", "getNamesOfAllSections") && Calls(load, "CampaignCity", ".ctor") && load.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "Add" && r.DeclaringType.FullName.Contains("CampaignCity")),
            "it adds a CampaignCity to the list for every section of every list");
        Check(load.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "original") && Calls(load, "Path", "Join"), "read from StreamingAssets/original joined with the list's name");
        var city = types.Single(t => t.FullName == "SeaPower.CampaignCity");
        var ctor = city.Methods.Single(m => m.IsConstructor && !m.IsStatic);
        Check(ctor.Parameters.Count >= 2 && ctor.Parameters[1].Name == "cityRef" && ctor.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "set_Name"), "a place is named by its section (CampaignCity.Name = cityRef)");
        var reload = editor.Methods.Single(m => m.Name == "BackgroundCityItems_CollectionChanged");
        var steps = reload.Body.Instructions.Where(i => i.Operand is MethodReference).Select(i => ((MethodReference)i.Operand).Name).ToList();
        Check(steps.IndexOf("Clear") >= 0 && steps.IndexOf("Clear") < steps.IndexOf("LoadCityData"), "when a mission's lists change, the game empties the list and loads them afresh");
        var generate = map.Methods.Single(m => m.Name == "GenerateMap");
        var setZoom = generate.Body.Instructions.Single(i => i.Operand is MethodReference r && r.Name == "set_Zoom");
        Check(setZoom.Previous.OpCode == OpCodes.Ldc_R4 && (float)setZoom.Previous.Operand == 4f, "the editor's map opens at zoom 4");
        var transform = types.Single(t => t.FullName == "MapControl.ViewTransform");
        var scale = transform.Methods.Single(m => m.Name == "ZoomLevelToScale");
        var numbers = scale.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldc_R8).Select(i => (double)i.Operand).ToList();
        Check(numbers.Contains(256.0) && numbers.Contains(2.0) && numbers.Any(n => Math.Abs(n - Math.PI * 12756274.0) < 1.0) && Calls(scale, "Math", "Pow"),
            "the map's scale: 256 * 2^zoom units for the equator's length (" + string.Join(", ", numbers) + ")");
        // The equator's 40,075 km are 360 degrees: UnitsPerDegree is that scale by the degree.
        Check(Math.Abs(256.0 * Math.Pow(2, 6) / (Math.PI * 12756274.0) * (Math.PI * 12756274.0 / 360.0) - EditorPlaceZoomRules.UnitsPerDegree(6)) < 1e-9, "which is UnitsPerDegree");
        var mapBase = types.Single(t => t.FullName == "MapControl.MapBase");
        Check(mapBase.Properties.Any(p => p.Name == "ZoomLevel" && p.PropertyType.FullName == "System.Single"), "MapBase.ZoomLevel, which the map's template binds to MapViewModel.Zoom");
    }

    static void Binding(Assembly rt, Assembly game, string campaigns, string own)
    {
        var feature = rt.GetType("Sest.RuntimeFixes.EditorPlaceZoom", true);
        feature.GetMethod("Bind", All).Invoke(null, new object[] { game });
        var load = (MethodInfo)feature.GetField("LoadCityData", All).GetValue(null);
        Check(load.DeclaringType.FullName == "SeapowerUI.ViewModels.MissionEditorViewModel" && load.GetParameters().Single().ParameterType == typeof(string[]), "hooks go on MissionEditorViewModel.LoadCityData(string[])");
        foreach (string f in new[] { "cities", "editorInstance", "editorMap", "mapModel", "mapZoom", "placeName", "placeLatitude", "placeLongitude" })
            Check(feature.GetField(f, All).GetValue(null) != null, "bound: " + f);
        var citiesField = (FieldInfo)feature.GetField("cities", All).GetValue(null);
        Check(typeof(IList).IsAssignableFrom(citiesField.FieldType) && typeof(INotifyCollectionChanged).IsAssignableFrom(citiesField.FieldType), "the list can be changed in place and watched");
        var before = feature.GetMethod("PlacesLoading", All);
        var after = feature.GetMethod("PlacesLoaded", All);
        Check(before.IsStatic && before.ReturnType == typeof(void) && before.GetParameters().Length == 0, "the prefix takes nothing and never skips the game's loader");
        Check(after.IsStatic && after.ReturnType == typeof(void) && after.GetParameters().Single().Name == "__0" && after.GetParameters().Single().ParameterType == typeof(string[]), "the postfix reads the lists the loader was given");
        Check(typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(rt.GetType("Sest.RuntimeFixes.EditorPlaceZoomDriver", true)), "the zoom is watched from a MonoBehaviour");
        Check((float)feature.GetField("OpeningZoom", All).GetValue(null) == 4f, "until the map can be asked, the game's opening zoom");

        // Ranks from the lists as they lie on disk, named as the loader names them.
        string root = Path.Combine(Path.GetTempPath(), "sest-editor-place-zoom-" + Guid.NewGuid().ToString("N"));
        try
        {
            string original = Path.Combine(root, "game", "StreamingAssets", "original");
            string plugin = Path.Combine(root, "workshop", "plugins", "editor-places");
            Directory.CreateDirectory(Path.Combine(original, "campaigns"));
            Directory.CreateDirectory(plugin);
            foreach (string list in MissionLists.Concat(OtherGameLists)) File.Copy(Path.Combine(campaigns, list + ".ini"), Path.Combine(original, "campaigns", list + ".ini"));
            foreach (string file in Directory.GetFiles(own, "*.ini")) File.Copy(file, Path.Combine(plugin, Path.GetFileName(file)));
            File.WriteAllLines(Path.Combine(plugin, "my-places.ini"), new[] { "[My anchorage]", "Location=1, 2", "Nation=US", "[London]", "Location=51.5, 0.1", "Nation=UK" });
            var lists = new List<string>();
            foreach (string list in MissionLists) lists.Add("\\campaigns\\" + list + ".ini");
            var missionKeys = new HashSet<string>(lists.Select(EditorDefaultsRules.Key), StringComparer.Ordinal);
            foreach (string list in OtherGameLists) lists.Add("\\campaigns\\" + list + ".ini");
            foreach (string file in Directory.GetFiles(plugin, "*.ini").OrderBy(f => f, StringComparer.OrdinalIgnoreCase)) lists.Add(EditorDefaultsRules.Relative(original, file));
            lists.Add("\\campaigns\\not-there.ini");
            var ranksOf = feature.GetMethod("Ranks", All);
            var ranks = (Dictionary<string, int>)ranksOf.Invoke(null, new object[] { lists.ToArray(), missionKeys, original });
            var world = World(campaigns, own);
            Check(world.All(p => ranks.ContainsKey(p.Name)), "every place of every list is found by its name");
            Check(ranks["London"] == 0 && ranks["Hamburg"] == 0, "the mission's own places, also where another list names one too (London)");
            Check(ranks["Singapore"] == EditorPlaceZoomRules.GameRank && ranks["Sydney"] == EditorPlaceZoomRules.GameRank, "the game's other lists");
            Check(ranks["My anchorage"] == EditorPlaceZoomRules.PlayerRank, "the player's own list");
            string naval = EditorPlaceZoomRules.Sections(File.ReadAllLines(Path.Combine(own, "naval-bases.ini"))).First(n => world.Count(p => p.Name == n) == 1);
            string airport = EditorPlaceZoomRules.Sections(File.ReadAllLines(Path.Combine(own, "world-airports.ini"))).First(n => world.Count(p => p.Name == n) == 1);
            Check(ranks[naval] == 2 && ranks[airport] == 9, "MNO's lists by their names: " + naval + " 2, " + airport + " 9");
            int same = world.Count(p => ranks[p.Name] == p.Rank);
            Check(same >= world.Count - 12, "as the lists' own ranks, but for a name two lists share (" + (world.Count - same) + ")");
            var everyOwn = (Dictionary<string, int>)ranksOf.Invoke(null, new object[] { lists.ToArray(), null, original });
            Check(everyOwn.Values.All(r => r == 0), "with nothing added to the mission's lists, every list is the mission's");
            Check(((Dictionary<string, int>)ranksOf.Invoke(null, new object[] { null, null, original })).Count == 0, "no lists");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }

        // Off: nothing bound or hooked.
        feature.GetMethod("Start", All).Invoke(null, new object[] { game, "0" });
        Check(!(bool)feature.GetField("installed", All).GetValue(null), "EditorPlacesByZoom=0 installs nothing");
        // The world-places prefix notes the mission's own lists for this feature.
        var defaults = rt.GetType("Sest.RuntimeFixes.EditorDefaults", true);
        Check(defaults.GetField("MissionLists", All).FieldType == typeof(HashSet<string>) && defaults.GetField("MissionLists", All).GetValue(null) == null, "EditorDefaults.MissionLists: nothing before the first load");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        string campaigns = Path.GetFullPath(args[2]), own = Path.GetFullPath(args[3]);
        Rules(campaigns, own);
        ListKeptInOrder();
        GamePremises(Path.Combine(refs, "Seapower-Scripts.dll"));
        Binding(rt, game, campaigns, own);
        string sha;
        using (var h = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(game.Location))).Replace("-", "").ToLowerInvariant();
        Console.WriteLine("Mission editor places by zoom: " + checks + " checks passed (" + summary + "; the list kept in order through zooms, reloads and other mods' changes; "
            + "the loader, the list and the map's scale on Seapower-Scripts " + sha.Substring(0, 8) + "); no Unity, no PC gameplay claim.");
    }
}
