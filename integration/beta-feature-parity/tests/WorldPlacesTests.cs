using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// Canals, bases and places on the game's maps (WorldPlaces.cs): what each map
// gets, the places read from the lists the game and MNO ship, the zoom each is
// shown from, the marks (WorldPlacesRules.cs, compiled in). Then on the
// assemblies given: the game members bound by name, the map names the game
// gives its maps, and every member the drawing code calls. No Unity and no
// Noesis: how the maps look is the PC test's.
//   mono WorldPlacesTests.exe <flat references> <SEST.RuntimeFixes.dll> <the game's campaigns folder> <MNO's editor-places>
static class WorldPlacesTests
{
	const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
	const WorldShow Every = WorldShow.Canals | WorldShow.CanalNames | WorldShow.Seas | WorldShow.Places;
	static int checks;
	static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

	static void Maps()
	{
		Check(WorldPlacesRules.Read("1") == Every && WorldPlacesRules.Read(null) == Every && WorldPlacesRules.Read("") == Every, "1, or no setting: everything");
		Check(WorldPlacesRules.Read(" 0 ") == WorldShow.None && WorldPlacesRules.Read("Canals") == (WorldShow.Canals | WorldShow.CanalNames), "0 nothing, canals the canals");
		foreach (string map in new[] { "LinearCampaign", "InstantAction", "Briefing", "EditorBriefing" })
			Check(WorldPlacesRules.On(map, false) == (WorldShow.Canals | WorldShow.Seas | WorldShow.Places), map + ": all of it");
		foreach (string map in new[] { "Editor", "DynamicCampaign" })
			Check(WorldPlacesRules.On(map, true) == (WorldShow.Canals | WorldShow.Seas), map + ": no second set of places");
		Check(WorldPlacesRules.On("DCM campaign", true) == WorldShow.Canals, "GCO: its own bases and names stay alone");
		foreach (string map in new[] { "Main", "Display2" })
		{
			Check(WorldPlacesRules.Battle(map) && WorldPlacesRules.On(map, false) == (WorldShow.Canals | WorldShow.CanalNames), map + ": the canals by name");
			Check(WorldPlacesRules.On(map, true) == (WorldShow.Canals | WorldShow.Seas | WorldShow.Places), map + " with the Layers entry: the places (the canals are among them)");
		}
		Check(WorldPlacesRules.On("GlobeTest", true) == WorldShow.None && WorldPlacesRules.On(null, true) == WorldShow.None && !WorldPlacesRules.Battle("Editor"), "a map not known: left alone");
	}

	static List<WorldPlace> Listed(string campaigns, string own)
	{
		var listed = new List<WorldPlace>();
		foreach (string file in Directory.GetFiles(campaigns, "*.ini").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
		{
			string[] lines = File.ReadAllLines(file);
			if (EditorDefaultsRules.IsPlaceList(lines)) listed.AddRange(WorldPlacesRules.List(lines, "\\campaigns\\" + Path.GetFileName(file)));
		}
		foreach (string file in Directory.GetFiles(own, "*.ini")) listed.AddRange(WorldPlacesRules.List(File.ReadAllLines(file), "../../x/plugins/editor-places/" + Path.GetFileName(file)));
		return listed;
	}

	static string summary;

	static void Places(string campaigns, string own)
	{
		var read = WorldPlacesRules.List(new[] { "; note", "[Kiel] // naval", "Location=54.3, 10.1", "Nation=Germany", "ShowAs=Port", "[Nowhere]", "Nation=X", "[East]", "location = -17.5, 190", "ShowAs = Port,Airport", "[Field]", "Location=1,2", "showas=airport" },
			"../x/plugins/editor-places/naval-bases.ini");
		Check(read.Select(p => p.Name).SequenceEqual(new[] { "Kiel", "East", "Field" }), "places with a position");
		Check(read[0].Lat == 54.3 && read[0].Lon == 10.1 && read[0].Mark == PlaceMark.Naval && Math.Abs(read[1].Lon + 170) < 1e-9 && read[1].Mark == PlaceMark.Naval && read[2].Mark == PlaceMark.Air, "position, wrapped at the date line, and mark");
		string[] port = { "[A]", "Location=1,2", "ShowAs=Port", "[B]", "Location=1,3" };
		Check(WorldPlacesRules.List(port, "\\campaigns\\asia_ports.ini").Select(p => p.Mark).SequenceEqual(new[] { PlaceMark.Port, PlaceMark.City }), "a harbour that is no naval base");
		Check(WorldPlacesRules.List(port, "x/points.ini").Last().Mark == PlaceMark.Point, "a strategic point");
		Check(WorldPlacesRules.Label("Puget Sound Naval Shipyard (Naval Base Kitsap - Bremerton)") == "Puget Sound Naval Shipyard" && WorldPlacesRules.Label("Kiel") == "Kiel", "short names on the map");

		var listed = Listed(campaigns, own);
		var clock = Stopwatch.StartNew();
		var world = WorldPlacesRules.World(listed);
		clock.Stop();
		Check(clock.ElapsedMilliseconds < 3000, "worked out in " + clock.ElapsedMilliseconds + " ms");
		int Count(PlaceMark mark) => world.Count(p => p.Mark == mark);
		Check(Count(PlaceMark.Naval) > 100 && Count(PlaceMark.Air) > 300 && Count(PlaceMark.City) > 500 && Count(PlaceMark.Point) > 90 && Count(PlaceMark.Sea) > 80, "every kind of place is there");
		Check(world.Where(p => p.Mark != PlaceMark.Sea).Select(p => p.Name.ToLowerInvariant()).Distinct().Count() == world.Count(p => p.Mark != PlaceMark.Sea), "no name twice");
		foreach (string canal in new[] { "Suez Canal", "Panama Canal", "Kiel Canal", "Corinth Canal", "Kanmon Strait", "Bosporus" }) Check(world.Any(p => p.Name == canal && p.Mark == PlaceMark.Point), canal + " is a place of its own");
		foreach (string sea in new[] { "North Atlantic", "Mediterranean Sea", "South China Sea", "Baltic Sea" }) Check(world.Any(p => p.Name == sea && p.Mark == PlaceMark.Sea), sea + " has its name");
		Check(world.All(p => p.From < p.Until && Math.Abs(p.Lat) <= 90 && Math.Abs(p.Lon) <= 180), "each has its zoom and place");
		// At no zoom does a name lie on another's mark or name.
		var counts = new List<string>();
		for (int bucket = EditorPlaceZoomRules.FirstBucket; bucket < EditorPlaceZoomRules.EveryBucket; bucket += 4)
		{
			float zoom = EditorPlaceZoomRules.ZoomOf(bucket);
			var shown = world.Where(p => zoom >= p.From && zoom < p.Until).Select(p => new EditorPlaceZoomRules.Place { Name = WorldPlacesRules.Label(p.Name), Latitude = p.Lat, Longitude = p.Lon }).ToArray();
			for (int i = 0; i < shown.Length; i++)
				for (int j = i + 1; j < shown.Length; j++)
					if (EditorPlaceZoomRules.Touch(shown[i], shown[j], EditorPlaceZoomRules.UnitsPerDegree(zoom))) Check(false, "at zoom " + zoom + " " + shown[i].Name + " and " + shown[j].Name + " lie over each other");
			checks++;
			counts.Add(zoom + ": " + shown.Length);
		}
		summary = world.Count + " names; shown by zoom " + string.Join(", ", counts);

		var kiel = new WorldPlace { Lat = 54, Lon = 10 };
		Check(!WorldPlacesRules.Rim(54, 10, kiel) && !WorldPlacesRules.Rim(0, 10, kiel) && WorldPlacesRules.Rim(-30, 10, kiel) && WorldPlacesRules.Rim(0, -170, kiel), "names at the rim of the globe and behind it are left out");
	}

	static void Marks()
	{
		foreach (PlaceMark mark in new[] { PlaceMark.City, PlaceMark.Port, PlaceMark.Naval, PlaceMark.Air, PlaceMark.Point })
		{
			var data = new StringBuilder();
			WorldPlacesRules.Append(data, mark, 100.25, -50);
			WorldPlacesRules.Append(data, mark, 0, 0);
			string[] parts = data.ToString().Split(' ');
			Check(parts[0] == "M" && parts.Where((_, i) => i % 2 == 0).All(p => p == "M" || p == "L"), mark + ": path data of moves and lines");
			foreach (string pair in parts.Where((_, i) => i % 2 == 1))
			{
				double[] at = pair.Split(',').Select(n => double.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
				Check(at.Length == 2 && (Math.Abs(at[0]) <= 8 && Math.Abs(at[1]) <= 8 || Math.Abs(at[0] - 100.25) <= 8 && Math.Abs(at[1] + 50) <= 8), mark + ": within 8 units of its place");
			}
		}
		Check(WorldPlacesRules.Filled(PlaceMark.Air) && !WorldPlacesRules.Filled(PlaceMark.Naval), "aircraft are solid, anchors are lines");
	}

	static void Canals()
	{
		var names = WorldPlacesRules.Canals(CanalPilot.Ways(true, true));
		Check(names.Count == 12 && names.Select(n => n.Name).Distinct().Count() == 12 && names.All(n => n.Name.Length > 4 && n.Until > 20), "twelve passages with their names");
		var suez = names.Single(n => n.Name.Contains("Suez"));
		Check(Math.Abs(suez.Lat - 30.5) < 0.6 && Math.Abs(suez.Lon - 32.4) < 0.3, "Suez's name lies on the canal");
		Check(WorldPlacesRules.Canals(CanalPilot.Ways(false, false)).Count == 0 && WorldPlacesRules.Canals(CanalPilot.Ways(true, false)).Count < 4, "a canal that is not open is not drawn");
	}

	static IEnumerable<TypeDefinition> Nested(TypeDefinition type) => new[] { type }.Concat(type.NestedTypes.SelectMany(Nested));

	static void Game(string refs, string runtime, Assembly rt, Assembly game)
	{
		rt.GetType("Sest.RuntimeFixes.WorldPlaces", true).GetMethod("Bind", All).Invoke(null, new object[] { game });
		checks++;

		var resolver = new DefaultAssemblyResolver();
		resolver.AddSearchDirectory(refs);
		var reading = new ReaderParameters { AssemblyResolver = resolver };
		using (var mine = AssemblyDefinition.ReadAssembly(runtime, reading))
		{
			int members = 0;
			foreach (var type in mine.MainModule.Types.Where(t => t.Name.StartsWith("WorldPlaces")).SelectMany(Nested))
				foreach (var instruction in type.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions))
				{
					if (!(instruction.Operand is MemberReference member) || member is TypeReference) continue;
					string from = member.DeclaringType.GetElementType().Scope.Name;
					if (!from.StartsWith("Seapower-Scripts") && !from.StartsWith("Noesis")) continue;
					object found = member is MethodReference method ? method.Resolve() : (object)((FieldReference)member).Resolve();
					if (found == null) Check(false, "not in this version of the game: " + member.FullName);
					members++;
				}
			Check(members > 60, "the drawing code's " + members + " uses of the game's maps and interface resolve");
		}
		using (var scripts = AssemblyDefinition.ReadAssembly(Path.Combine(refs, "Seapower-Scripts.dll"), reading))
		{
			var words = new HashSet<string>(scripts.MainModule.Types.SelectMany(Nested).SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand));
			foreach (string map in new[] { "LinearCampaign", "InstantAction", "Briefing", "Main" }) Check(words.Contains(map), "the game names a map " + map);
		}
	}

	static void Main(string[] args)
	{
		string refs = Path.GetFullPath(args[0]), runtime = Path.GetFullPath(args[1]);
		AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
		Maps();
		Places(Path.GetFullPath(args[2]), Path.GetFullPath(args[3]));
		Marks();
		Canals();
		Game(refs, runtime, Assembly.LoadFrom(runtime), Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll")));
		Console.WriteLine("Canals, bases and places on the maps: " + checks + " checks passed (" + summary + "); no Unity, no PC gameplay claim.");
	}
}
