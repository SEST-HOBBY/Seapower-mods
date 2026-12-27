using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Sest.RuntimeFixes;

// GCO's canals, and bases, places and the names of the seas, on the game's other maps
// (WorldPlaces in [Runtime]; owner, 27 Dec 2026: "canal and upgraded world map for
// everything like the bases in mission editor etc.").
//
// Only the mission editor and GCO's own map showed bases, and no map showed a canal from
// far out: the game draws a wide view from heights three miles apart, which close every
// canal (Straits.cs opens them in the finer ones). What each map gets is in
// WorldPlacesRules.On: the planning maps (Task Force, Instant Action, briefings) all of it;
// the mission editor the canals and the seas beside the places it draws itself; GCO the
// canals; a battle the canals with their names, and the rest with the Layers entry
// "Bases and places", which stays as the player leaves it.
//
// The places are the lists the mission editor shows (EditorDefaults.cs: the game's and
// MNO's in plugins/editor-places), each from the zoom at which its name has room
// (EditorPlaceZoomRules). They are names on a map: nothing can be clicked, and no side,
// mission or save knows of them.
//
// Nothing of the game is patched: a driver looks through the maps that are open
// (MapControl.MapStep) and lays a canvas over the globe of each, over MNO's weather and
// under everything the map itself shows. Any failure takes the canvas away again.
public sealed class WorldPlacesDriver : MonoBehaviour
{
	private void Update() { WorldPlaces.Tick(); }
}

internal static class WorldPlaces
{
	internal const string CanvasName = "SestWorldPlaces", LayerName = "SEST_WORLD_PLACES";
	private const string PrefBattle = "SEST.WorldPlaces.Battle";
	private const int LayerNumber = 640;
	private const double CheckEvery = 0.25;

	private static FieldInfo instances, editorView;
	private static PropertyInfo mapName, mapView;
	private static WorldShow wanted;
	private static PilotWay[] ways;
	private static string placesFolder;
	private static bool installed, layersBound, layerFailed;
	private static double nextCheck;
	private static object layer;
	private static List<WorldPlace> world;
	private static readonly List<Overlay> overlays = new List<Overlay>();
	private static readonly HashSet<string> logged = new HashSet<string>();

	private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

	internal static void Start(Assembly game, string option, string packFolder, bool straitsOpen, bool canalsOpen)
	{
		wanted = WorldPlacesRules.Read(option);
		ways = CanalPilot.Ways(straitsOpen, canalsOpen);     // only the ones ships can pass
		if (wanted == WorldShow.None)
		{
			Api.Log("canals, bases and places on the maps off (WorldPlaces=0)");
			return;
		}
		try
		{
			Bind(game);
			placesFolder = Path.Combine(packFolder, "plugins", EditorDefaults.PlacesFolder);
			try
			{
				TacticalMapHost.Bind(game);
				layersBound = true;
			}
			catch (Exception error)
			{
				Api.LogFailure("bases and places in battles left out (no Layers entry)", error);
			}
			var host = new GameObject("SEST WorldPlaces");
			UnityEngine.Object.DontDestroyOnLoad(host);
			host.hideFlags = HideFlags.HideAndDontSave;
			host.AddComponent<WorldPlacesDriver>();
			installed = true;
			Api.Log("canals, bases and places installed: on the Task Force, Instant Action and briefing maps, the mission editor's, GCO's and the battle's");
		}
		catch (Exception error)
		{
			Api.LogFailure("canals, bases and places on the maps not installed", error);
		}
	}

	internal static void Bind(Assembly game)
	{
		Type instance = Api.Type(game, "MapControl.MapInstance"), view = Api.Type(game, "SeapowerUI.MissionEditorMapView");
		instances = Api.Type(game, "MapControl.MapStep").GetField("_instances", Api.All);
		if (instances == null || !instances.IsStatic || !typeof(IList).IsAssignableFrom(instances.FieldType)) throw new MissingFieldException("MapStep._instances");
		mapName = instance.GetProperty("Name", Api.All);
		if (mapName == null || mapName.PropertyType != typeof(string)) throw new MissingMemberException("MapInstance.Name");
		mapView = instance.GetProperty("View", Api.All);
		if (mapView == null || mapView.PropertyType != typeof(MapControl.MapBase)) throw new MissingMemberException("MapInstance.View");
		// The default branch's editor has a flat map of its own, which is none of these.
		editorView = view.GetField("Instance", Api.All);
		if (editorView == null || !editorView.IsStatic) throw new MissingFieldException("MissionEditorMapView.Instance");
	}

	internal static void Tick()
	{
		if (!installed || NoesisTeardown.InProgress) return;
		try
		{
			double now = Now;
			if (now >= nextCheck)
			{
				nextCheck = now + CheckEvery;
				Check();
			}
			foreach (Overlay overlay in overlays) overlay.Draw(now);
		}
		catch (Exception error)
		{
			installed = false;
			foreach (Overlay overlay in overlays) overlay.Detach();
			overlays.Clear();
			Api.LogFailure("canals, bases and places on the maps stopped", error);
		}
	}

	private static void Check()
	{
		var open = new Dictionary<object, string>();
		foreach (object instance in (IList)instances.GetValue(null))
			if (mapView.GetValue(instance, null) is MapControl.MapBase map && map.IsLoaded) open[map] = (string)mapName.GetValue(instance, null);
		if (editorView.GetValue(null) is Noesis.FrameworkElement editor && editor.IsLoaded && !open.ContainsValue("Editor") && Find(editor) is MapControl.MapBase flat && !open.ContainsKey(flat))
			open[flat] = "Editor";
		for (int i = overlays.Count - 1; i >= 0; i--)
			if (!open.ContainsKey(overlays[i].Map))
			{
				overlays[i].Detach();
				overlays.RemoveAt(i);
			}
		foreach (KeyValuePair<object, string> map in open)
		{
			WorldShow show = wanted & WorldPlacesRules.On(map.Value, WorldPlacesRules.Battle(map.Value) && Places());
			if (show == WorldShow.None) continue;
			Overlay overlay = overlays.FirstOrDefault(o => ReferenceEquals(o.Map, map.Key));
			if (overlay == null)
			{
				overlay = Overlay.Attach((MapControl.MapBase)map.Key);
				if (overlay == null) continue;                  // its parts are not there yet
				overlays.Add(overlay);
				if (logged.Add(map.Value ?? "")) Api.Log("canals, bases and places: drawing on the map " + map.Value + " (" + show + ")");
			}
			overlay.Shown(show);
		}
	}

	private static MapControl.MapBase Find(Noesis.DependencyObject from)
	{
		if (from is MapControl.MapBase map) return map;
		int count = Noesis.VisualTreeHelper.GetChildrenCount(from);
		for (int i = 0; i < count; i++)
		{
			MapControl.MapBase found = Find(Noesis.VisualTreeHelper.GetChild(from, i));
			if (found != null) return found;
		}
		return null;
	}

	// The battle map's Layers entry: made at the first battle, and kept as the player leaves it.
	private static bool Places()
	{
		if (!layersBound || layerFailed || (wanted & WorldShow.Places) == 0) return false;
		try
		{
			bool on = PlayerPrefs.GetInt(PrefBattle, 0) == 1;
			if (layer == null) layer = TacticalMapHost.EnsureLayer(LayerName, "Bases and places", LayerNumber, out _, on);
			bool now = TacticalMapHost.Visible(layer);
			if (now != on)
			{
				PlayerPrefs.SetInt(PrefBattle, now ? 1 : 0);
				PlayerPrefs.Save();
			}
			return now;
		}
		catch (Exception error)
		{
			layerFailed = true;
			Api.LogFailure("bases and places in battles left out (no Layers entry)", error);
			return false;
		}
	}

	private static List<WorldPlace> World
	{
		get
		{
			if (world != null) return world;
			var clock = Stopwatch.StartNew();
			var listed = new List<WorldPlace>();
			string original = Path.Combine(Application.streamingAssetsPath, "original");
			foreach (string reference in EditorDefaults.Find(original, placesFolder, EditorDefaultsRules.Wanted("1", out _), _ => { }))
			{
				string file = Path.GetFullPath(Path.Combine(original, reference.Replace('\\', '/').TrimStart('/')));
				listed.AddRange(WorldPlacesRules.List(File.ReadAllLines(file), reference));
			}
			world = WorldPlacesRules.World(listed);
			Api.Log("canals, bases and places: " + world.Count + " names for the maps, read in " + clock.ElapsedMilliseconds + " ms");
			return world;
		}
	}

	private sealed class Overlay
	{
		internal MapControl.MapBase Map;
		private Noesis.Panel host;
		private readonly Noesis.Canvas canvas = new Noesis.Canvas { IsHitTestVisible = false, Name = CanvasName };
		private Noesis.Path canalEdge, canal, markEdge, marks, filledEdge, filled;
		private readonly Dictionary<WorldPlace, Noesis.TextBlock> names = new Dictionary<WorldPlace, Noesis.TextBlock>();
		private HashSet<WorldPlace> drawn = new HashSet<WorldPlace>();
		private readonly List<WorldPlace> canalNames = WorldPlacesRules.Canals(ways);
		private WorldShow show;
		private bool dirty = true;
		private double x1, y1, x2, y2, width, height, next;

		private static readonly Noesis.Brush Ink = Brush(232, 236, 240, 0.95), Sea = Brush(150, 192, 226, 0.9), Water = Brush(120, 205, 255, 1), Halo = Brush(8, 14, 22, 0.8);

		private static Noesis.SolidColorBrush Brush(int r, int g, int b, double a)
		{
			var brush = new Noesis.SolidColorBrush(Noesis.Color.FromArgb((byte)Math.Round(a * 255), (byte)r, (byte)g, (byte)b));
			brush.Freeze();
			return brush;
		}

		private Noesis.Path Line(Noesis.Brush stroke, float thickness, Noesis.Brush fill = null)
		{
			var path = new Noesis.Path { IsHitTestVisible = false, Stroke = stroke, StrokeThickness = thickness, Fill = fill, StrokeLineJoin = Noesis.PenLineJoin.Round };
			canvas.Children.Add(path);
			return path;
		}

		internal static Overlay Attach(MapControl.MapBase map)
		{
			// Over the globe and MNO's weather and ice, under all the map's own symbols.
			int at = -1;
			for (int i = 0; i < map.Children.Count; i++)
			{
				Noesis.UIElement child = map.Children[i];
				if (at < 0 ? child is MapControl.RenderedLayer || i == 0 && child is Noesis.ItemsControl
					: at == i && ((child as Noesis.FrameworkElement)?.Name ?? "").StartsWith("Sest", StringComparison.Ordinal)) at = i + 1;
			}
			var overlay = new Overlay { Map = map };
			if (at >= 0) overlay.host = map;
			else
			{
				overlay.host = Noesis.VisualTreeHelper.GetParent(map) as Noesis.Panel;
				if (overlay.host == null) return null;
				at = overlay.host.Children.IndexOf(map) + 1;
			}
			overlay.canalEdge = overlay.Line(Halo, 4f);
			overlay.canal = overlay.Line(Water, 1.8f);
			overlay.markEdge = overlay.Line(Halo, 3.4f);
			overlay.filledEdge = overlay.Line(Halo, 2.4f);
			overlay.marks = overlay.Line(Ink, 1.3f);
			overlay.filled = overlay.Line(null, 0f, Ink);
			overlay.host.Children.Insert(at, overlay.canvas);
			return overlay;
		}

		// The map may be gone already, and the canvas with it.
		internal void Detach()
		{
			try { host.Children.Remove(canvas); }
			catch (Exception error)
			{
				if (logged.Add("detach")) Api.LogFailure("canals, bases and places: a map was closed before its layer was taken off", error);
			}
		}

		internal void Shown(WorldShow what)
		{
			if (what == show) return;
			show = what;
			dirty = true;
		}

		// Everything again when the globe moved or something was switched.
		internal void Draw(double now)
		{
			if (now < next || !Map.IsVisible) return;
			double w = Map.ActualWidth, h = Map.ActualHeight;
			if (!(w > 0) || !(h > 0)) return;
			bool centred = TacticalMapHost.ToGeo(Map, w / 2, h / 2, out double a1, out double b1);
			TacticalMapHost.ToGeo(Map, w / 2 + 60, h / 2, out double a2, out double b2);
			const double Same = 1e-7;
			if (!dirty && Math.Abs(a1 - x1) < Same && Math.Abs(b1 - y1) < Same && Math.Abs(a2 - x2) < Same && Math.Abs(b2 - y2) < Same && Math.Abs(w - width) < 0.5 && Math.Abs(h - height) < 0.5) return;
			dirty = false; x1 = a1; y1 = b1; x2 = a2; y2 = b2; width = w; height = h;
			var cost = Stopwatch.StartNew();
			Noesis.Point origin = Map.TranslatePoint(new Noesis.Point(0, 0), canvas);
			bool View(double lat, double lon, out double x, out double y)
			{
				bool seen = TacticalMapHost.ToView(Map, lat, lon, out x, out y);
				x += origin.X;
				y += origin.Y;
				return seen;
			}
			bool Near(double x, double y, double room) => x > origin.X - room && x < origin.X + w + room && y > origin.Y - room && y < origin.Y + h + room;

			var data = new StringBuilder();
			if ((show & WorldShow.Canals) != 0)
				foreach (PilotWay way in ways)
				{
					List<double[]> points = way.Lat.Select((lat, i) => new[] { lat, way.Lon[i] }).ToList();
					if (points.Any(p => View(p[0], p[1], out double x, out double y) && Near(x, y, w))) StormMapGeometry.AppendPolyline(data, points, View, 4 * w);
				}
			canalEdge.Data = canal.Data = Geometry(data);

			var lines = new StringBuilder();
			var solid = new StringBuilder();
			var shown = new HashSet<WorldPlace>();
			float zoom = Map.ZoomLevel;
			IEnumerable<WorldPlace> all = (show & (WorldShow.Places | WorldShow.Seas)) != 0 ? World : Enumerable.Empty<WorldPlace>();
			if ((show & WorldShow.CanalNames) != 0) all = all.Concat(canalNames);
			foreach (WorldPlace place in all)
			{
				if (zoom < place.From || zoom >= place.Until) continue;
				if ((show & (place.Mark == PlaceMark.Sea ? WorldShow.Seas : WorldShow.Places | WorldShow.CanalNames)) == 0) continue;
				// Names at the rim of the globe lie over each other.
				if (centred && WorldPlacesRules.Rim(a1, b1, place)) continue;
				if (!View(place.Lat, place.Lon, out double x, out double y) || !Near(x, y, 150)) continue;
				if (place.Mark != PlaceMark.Sea) WorldPlacesRules.Append(WorldPlacesRules.Filled(place.Mark) ? solid : lines, place.Mark, x, y);
				shown.Add(place);
				Noesis.TextBlock text = Named(place);
				var at = (Noesis.TranslateTransform)text.RenderTransform;
				at.X = (float)(place.Mark == PlaceMark.Sea ? x - text.Width / 2 : x + 11);
				at.Y = (float)(y - text.FontSize * 0.68);
				if (!drawn.Contains(place)) text.Visibility = Noesis.Visibility.Visible;
			}
			markEdge.Data = marks.Data = Geometry(lines);
			filledEdge.Data = filled.Data = Geometry(solid);
			foreach (WorldPlace gone in drawn)
				if (!shown.Contains(gone)) names[gone].Visibility = Noesis.Visibility.Collapsed;
			drawn = shown;
			// As often as the map moves while that is cheap; never more than a third of the time.
			next = now + Math.Min(0.25, 2 * cost.Elapsed.TotalSeconds);
		}

		private static Noesis.Geometry Geometry(StringBuilder data) => data.Length == 0 ? null : new Noesis.StreamGeometry(data.ToString());

		private Noesis.TextBlock Named(WorldPlace place)
		{
			if (names.TryGetValue(place, out Noesis.TextBlock text)) return text;
			bool sea = place.Mark == PlaceMark.Sea;
			bool minor = place.Mark == PlaceMark.City || place.Mark == PlaceMark.Port;
			text = new Noesis.TextBlock
			{
				Text = WorldPlacesRules.Label(place.Name), IsHitTestVisible = false, FontSize = sea ? 14f : minor ? 11f : 12f, Foreground = sea ? Sea : Ink, Stroke = Halo, StrokeThickness = 3f,
				RenderTransform = new Noesis.TranslateTransform(),
			};
			if (sea || place.Mark == PlaceMark.Point) text.FontStyle = Noesis.FontStyle.Italic;
			if (sea)
			{
				text.CharacterSpacing = 120;
				text.Width = 260;
				text.TextAlignment = Noesis.TextAlignment.Center;
			}
			names[place] = text;
			canvas.Children.Add(text);
			return text;
		}
	}
}
