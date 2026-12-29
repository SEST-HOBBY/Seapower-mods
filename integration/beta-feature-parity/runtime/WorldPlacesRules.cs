using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Sest.RuntimeFixes;

// The pure part of WorldPlaces.cs: what each of the game's maps gets, the places
// read from the lists, the zoom each is shown from, and the shapes of their marks.
// No game, Unity or Noesis types, so the review tests run it without the game.
internal enum PlaceMark { City, Port, Naval, Air, Point, Sea }

internal sealed class WorldPlace
{
	internal string Name;
	internal double Lat, Lon;
	internal PlaceMark Mark;
	internal int Rank;
	internal float From, Until = 99;
}

[Flags]
internal enum WorldShow { None = 0, Canals = 1, CanalNames = 2, Seas = 4, Places = 8 }

internal static class WorldPlacesRules
{
	// By the names the game and Dynamic Campaign Mod give their maps (MapInstance.Options.Name).
	// GCO's own map has its bases and names; the mission editor draws the lists of places itself
	// (EditorDefaults.cs). In a battle the places come with a Layers entry.
	internal static WorldShow On(string map, bool battlePlaces)
	{
		switch ((map ?? "").Trim())
		{
			case "LinearCampaign":
			case "InstantAction":
			case "Briefing":
			case "EditorBriefing":
				return WorldShow.Canals | WorldShow.Seas | WorldShow.Places;
			case "Editor":
			case "DynamicCampaign":
				return WorldShow.Canals | WorldShow.Seas;
			case "DCM campaign":
				return WorldShow.Canals;
			case "Main":
			case "Display2":
				return WorldShow.Canals | (battlePlaces ? WorldShow.Seas | WorldShow.Places : WorldShow.CanalNames);
			default:
				return WorldShow.None;
		}
	}

	internal static bool Battle(string map) => map == "Main" || map == "Display2";

	// WorldPlaces: 1 (or nothing) = everything, "canals" = the canals only, 0 = nothing.
	internal static WorldShow Read(string option)
	{
		string text = (option ?? "").Trim();
		return text == "0" ? WorldShow.None : text.Equals("canals", StringComparison.OrdinalIgnoreCase) ? WorldShow.Canals | WorldShow.CanalNames
			: WorldShow.Canals | WorldShow.CanalNames | WorldShow.Seas | WorldShow.Places;
	}

	// A list's places, as the game's ini reader has them.
	internal static List<WorldPlace> List(IEnumerable<string> lines, string reference)
	{
		int rank = 2 * EditorPlaceZoomRules.ListRank(reference, false);
		string list = EditorDefaultsRules.Key(reference);
		list = list.Substring(list.LastIndexOf('/') + 1);
		var made = new List<WorldPlace>();
		WorldPlace at = null;
		foreach (string raw in lines)
		{
			string line = EditorDefaultsRules.Content(raw);
			if (line.Length > 2 && line[0] == '[' && line[line.Length - 1] == ']')
			{
				at = new WorldPlace { Name = line.Substring(1, line.Length - 2).Trim(), Lat = double.NaN, Rank = rank, Mark = list == "points.ini" ? PlaceMark.Point : PlaceMark.City };
				made.Add(at);
				continue;
			}
			int equals = line.IndexOf('=');
			if (at == null || equals <= 0) continue;
			string key = line.Substring(0, equals).Trim().ToLowerInvariant(), value = line.Substring(equals + 1).Trim();
			if (key == "location")
			{
				string[] parts = value.Split(',');
				if (parts.Length >= 2 && Number(parts[0], out double lat) && Number(parts[1], out double lon) && Math.Abs(lat) <= 90)
				{
					at.Lat = lat;
					at.Lon = StormMapGeometry.NormalLon(lon);
				}
			}
			else if (key == "showas")
			{
				string[] marks = value.Split(',').Select(m => m.Trim().ToLowerInvariant()).ToArray();
				if (marks.Contains("port")) at.Mark = list == "naval-bases.ini" ? PlaceMark.Naval : PlaceMark.Port;
				else if (marks.Contains("airport")) at.Mark = PlaceMark.Air;
			}
		}
		made.RemoveAll(p => double.IsNaN(p.Lat));
		return made;
	}

	private static bool Number(string text, out double value) => double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

	// A canal's name at the middle of its way, for a battle's map.
	internal static List<WorldPlace> Canals(IEnumerable<PilotWay> ways) => ways.Select(w => new WorldPlace
		{ Name = w.Name, Lat = w.Lat[w.Lat.Length / 2], Lon = w.Lon[w.Lon.Length / 2], Mark = PlaceMark.Point, From = 5 }).ToList();

	// The first place of a name counts: a mission's list and MNO's may both have it.
	internal static List<WorldPlace> World(IEnumerable<WorldPlace> listed)
	{
		var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<WorldPlace> places = listed.OrderBy(p => p.Rank).Where(p => names.Add(p.Name)).ToList();
		// After the bases and the strategic points, before the towns.
		places.AddRange(WorldSeas.All.Select(s => new WorldPlace { Name = s.Name, Lat = s.Lat, Lon = s.Lon, Mark = PlaceMark.Sea, Rank = 9, From = 1 + s.Rank, Until = 5.5f + s.Rank }));
		int[] from = EditorPlaceZoomRules.ShownFrom(places.Select(p => new EditorPlaceZoomRules.Place { Name = Room(p), Latitude = p.Lat, Longitude = p.Lon, Rank = p.Rank }).ToList(), false);
		for (int i = 0; i < places.Count; i++) places[i].From = Math.Max(places[i].From, EditorPlaceZoomRules.ZoomOf(from[i]));
		// A sea whose name never finds room before it is out of its zoom is left out.
		places.RemoveAll(p => p.From >= p.Until);
		return places;
	}

	// More than 72 degrees from the middle of the globe, where everything is foreshortened.
	internal static bool Rim(double lat, double lon, WorldPlace place)
	{
		const double Rad = Math.PI / 180;
		return Math.Sin(lat * Rad) * Math.Sin(place.Lat * Rad) + Math.Cos(lat * Rad) * Math.Cos(place.Lat * Rad) * Math.Cos((place.Lon - lon) * Rad) < 0.31;
	}

	// A sea's name is wider, and lies to both sides of its place.
	private static string Room(WorldPlace place) => place.Mark == PlaceMark.Sea ? place.Name + new string(' ', place.Name.Length / 2) : Label(place.Name);

	// "Puget Sound Naval Shipyard (Naval Base Kitsap - Bremerton)" is one name too many for a map.
	internal static string Label(string name)
	{
		int open = name.IndexOf(" (", StringComparison.Ordinal);
		return open >= 4 && name.EndsWith(")", StringComparison.Ordinal) ? name.Substring(0, open) : name;
	}

	// The marks, in the map's units round the place.
	private static readonly double[][] Anchor =
	{
		new[] { 0.0, -3.4, 0, 5.6 }, new[] { -2.8, -1.6, 2.8, -1.6 }, new[] { -5.0, 1.4, -3.9, 3.9, 0, 5.8, 3.9, 3.9, 5.0, 1.4 },
		new[] { 0.0, -6.8, 1.7, -5.1, 0, -3.4, -1.7, -5.1, 0, -6.8 },
	};
	private static readonly double[][] Harbour = { new[] { -3.0, -3, 3, -3, 3, 3, -3, 3, -3, -3 } };
	private static readonly double[][] Diamond = { new[] { 0.0, -3.6, 3.6, 0, 0, 3.6, -3.6, 0, 0, -3.6 } };
	private static readonly double[][] Aircraft =
	{
		new[] { 0.0, -7, 1, -4.6, 1, -1.8, 7, 2.2, 7, 3.8, 1, 1.9, 0.8, 5, 2.8, 6.6, 2.8, 7.6, 0, 6.8, -2.8, 7.6, -2.8, 6.6, -0.8, 5, -1, 1.9, -7, 3.8, -7, 2.2, -1, -1.8, -1, -4.6, 0, -7 },
	};
	private static readonly double[][] Dot = { new[] { -1.8, -1.8, 1.8, -1.8, 1.8, 1.8, -1.8, 1.8, -1.8, -1.8 } };

	internal static bool Filled(PlaceMark mark) => mark == PlaceMark.Air || mark == PlaceMark.City;

	internal static void Append(StringBuilder data, PlaceMark mark, double x, double y)
	{
		double[][] lines = mark == PlaceMark.Naval ? Anchor : mark == PlaceMark.Port ? Harbour : mark == PlaceMark.Air ? Aircraft : mark == PlaceMark.Point ? Diamond : Dot;
		foreach (double[] line in lines)
			for (int i = 0; i < line.Length; i += 2)
				data.Append(i > 0 ? " L " : data.Length > 0 ? " M " : "M ")
					.Append((x + line[i]).ToString("0.#", CultureInfo.InvariantCulture)).Append(',').Append((y + line[i + 1]).ToString("0.#", CultureInfo.InvariantCulture));
	}
}
