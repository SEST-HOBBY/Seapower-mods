using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Sest.RuntimeFixes;

// The pure part of the mission editor's sea ice and weather
// (EditorWeatherMap.cs draws them; tests/EditorMapTests.cs runs all of this
// without the game): land for the ice (EditorLand), the ice of a date for a
// whole globe or a closer view (EditorIce), the world's weather at one hour
// (EditorWorldWeather), the mission's own weather as it would play
// (EditorPreview), and WX labels written back by the panel's buttons
// (EditorLabel).

// Land between 40 and 90 degrees, north and south, 0.25-degree cells.
internal static class EditorLand
{
    private static readonly Lazy<bool[]> north = new Lazy<bool[]>(() => Read(EditorLandMask.North)), south = new Lazy<bool[]>(() => Read(EditorLandMask.South));

    private static bool[] Read(string text)
    {
        var bytes = Convert.FromBase64String(text);
        var land = new bool[EditorLandMask.Rows * EditorLandMask.Cols];
        int at = 0, i = 0;
        for (int r = 0; r < EditorLandMask.Rows; r++)
        {
            bool on = false;
            int end = at + EditorLandMask.Cols;
            while (at < end)
            {
                int run = 0, shift = 0, b;
                do { b = bytes[i++]; run |= (b & 127) << shift; shift += 7; } while (b >= 128);
                if (on) for (int k = at; k < at + run; k++) land[k] = true;
                at += run;
                on = !on;
            }
        }
        return land;
    }

    internal static bool At(double lat, double lon)
    {
        if (!(Math.Abs(lat) >= 40)) return false;
        int r = (int)((lat > 0 ? lat - 40 : lat + 90) / EditorLandMask.Cell), c = (int)(SeaIceModel.PyMod(lon + 180, 360) / EditorLandMask.Cell);
        return (lat > 0 ? north : south).Value[Math.Min(EditorLandMask.Rows - 1, r) * EditorLandMask.Cols + Math.Min(EditorLandMask.Cols - 1, c)];
    }
}

// One patch of the ice fill: its outline (every side two cells share taken
// out, so the drawing has no seams), and the same cells one by one for a patch
// the globe's limb cuts, where only the cells in front of it are drawn.
internal sealed class EditorIceBlock
{
    internal List<List<double[]>> Outline;
    internal readonly List<List<double[]>> Cells = new List<List<double[]>>();
}

// The lines and fill of one or two ice grids, ready to project.
internal sealed class EditorIcePicture
{
    internal readonly List<List<double[]>> Edge = new List<List<double[]>>(), Heavy = new List<List<double[]>>();
    internal readonly List<EditorIceBlock>[] Bands = Enumerable.Range(0, IceMapStyle.BandFloors.Length).Select(_ => new List<EditorIceBlock>()).ToArray();
    internal int DateKey;
    internal IceMapGrid Grid;      // the view's grid; null: the whole world
    internal int Vertices => Edge.Concat(Heavy).Concat(Bands.SelectMany(b => b).SelectMany(b => b.Outline)).Sum(l => l.Count);
}

internal static class EditorIce
{
    // From this cell size up the view is wide enough for the whole world at once.
    internal const double WorldFrom = 1.0;
    internal const double WorldCellLat = 0.5, WorldCellLon = 1.0;
    private const int BlockRows = 20, BlockCols = 30, RunCells = 4;

    // Does the picture still serve this view on this date?
    internal static bool Serves(EditorIcePicture p, double s, double n, double w, double e, DateTime date)
    {
        if (p == null || p.DateKey != SeaIceTileCache.DateKeyOf(date)) return false;
        IceMapGrid.Plan(s, n, w, e, out _, out _, out double cell, out _, out int rows, out _);
        if (p.Grid == null) return rows <= 0 || cell >= WorldFrom;
        return rows > 0 && cell < WorldFrom && Math.Abs(p.Grid.CellLat - cell) < 1e-9 && p.Grid.Covers(s, n, w, e);
    }

    internal static EditorIcePicture Picture(double s, double n, double w, double e, DateTime date, double edge, double heavy)
    {
        var p = new EditorIcePicture { DateKey = SeaIceTileCache.DateKeyOf(date) };
        IceMapGrid.Plan(s, n, w, e, out double south, out double west, out double cellLat, out double cellLon, out int rows, out int cols);
        if (rows > 0 && cellLat < WorldFrom)
        {
            p.Grid = new IceMapGrid(south, west, cellLat, cellLon, rows, cols, date);
            Add(p, p.Grid, edge, heavy);
        }
        else
            foreach (double from in new[] { 40.0, -80.0 })
                Add(p, new IceMapGrid(from, -180, WorldCellLat, WorldCellLon, from > 0 ? 100 : 80, 360, date), edge, heavy);
        return p;
    }

    private static void Add(EditorIcePicture p, IceMapGrid g, double edge, double heavy)
    {
        if (g.MaxPercent < edge) return;
        g.Land = new bool[g.Rows * g.Cols];
        for (int r = 0; r < g.Rows; r++)
            for (int c = 0; c < g.Cols; c++) g.Land[r * g.Cols + c] = EditorLand.At(g.LatOf(r) + g.CellLat / 2, g.LonOf(c) + g.CellLon / 2);
        p.Edge.AddRange(IceMapGeometry.Contour(g, edge));
        if (heavy > edge) p.Heavy.AddRange(IceMapGeometry.Contour(g, heavy));
        Fill(p.Bands, g, edge);
    }

    // The whole fill of a grid by band, in patches; also what the battle's
    // tactical map draws (SeaIceMap). Counts the grid's ice cells.
    internal static List<EditorIceBlock>[] Fill(IceMapGrid g, double edge)
    {
        var bands = Enumerable.Range(0, IceMapStyle.BandFloors.Length).Select(_ => new List<EditorIceBlock>()).ToArray();
        g.IceCells = Fill(bands, g, edge);
        return bands;
    }

    private static int Fill(List<EditorIceBlock>[] bands, IceMapGrid g, double edge)
    {
        int ice = 0;
        for (int r = 0; r < g.Rows; r += BlockRows)
            for (int c = 0; c < g.Cols; c += BlockCols) ice += Fill(bands, g, edge, r, Math.Min(g.Rows, r + BlockRows), c, Math.Min(g.Cols, c + BlockCols));
        return ice;
    }

    // One patch as path text: its outline, or cell by cell where some of it is
    // not on the map (the globe's limb). True when anything was written.
    internal static bool Append(StringBuilder data, EditorIceBlock block, StormMapGeometry.Project project, double jump)
    {
        int before = data.Length;
        if (block.Outline.All(ring => IceMapGeometry.AppendRing(data, ring, project, jump))) return data.Length > before;
        data.Length = before;
        foreach (var ring in block.Cells) IceMapGeometry.AppendRing(data, ring, project, jump);
        return data.Length > before;
    }

    // Path text of at most about this many characters: a longer band goes on in another path.
    internal const int PathChars = 24000;
    internal static List<string> Paths(List<EditorIceBlock> blocks, StormMapGeometry.Project project, double jump, out int drawn)
    {
        var paths = new List<string>();
        var data = new StringBuilder();
        drawn = 0;
        foreach (var block in blocks)
        {
            int before = data.Length;
            if (!Append(data, block, project, jump)) continue;
            drawn++;
            if (before == 0 || data.Length <= PathChars) continue;
            string next = data.ToString(before, data.Length - before).TrimStart();
            paths.Add(data.ToString(0, before));
            data.Clear().Append(next);
        }
        if (data.Length > 0) paths.Add(data.ToString());
        return paths;
    }

    // The fill of one patch of cells, by band: the cells IceMapGeometry.Fill
    // draws, with the same clipping at the ice edge.
    private static int Fill(List<EditorIceBlock>[] bands, IceMapGrid g, double edge, int r0, int r1, int c0, int c1)
    {
        int ice = 0;
        var blocks = new EditorIceBlock[bands.Length];
        var sides = new Dictionary<(long, long), List<double[][]>>[bands.Length];
        void Put(int band, List<double[]> ring)
        {
            if (sides[band] == null) { sides[band] = new Dictionary<(long, long), List<double[][]>>(); blocks[band] = new EditorIceBlock(); }
            for (int i = 0; i < ring.Count; i++) Side(sides[band], ring[i], ring[(i + 1) % ring.Count]);
        }
        for (int r = r0; r < r1; r++)
        {
            int runBand = -1, runStart = c0;
            for (int c = c0; c <= c1; c++)
            {
                int band = -1;
                if (c < c1 && !g.IsLand(r, c))
                {
                    int over = (g.At(r, c) >= edge ? 1 : 0) + (g.At(r, c + 1) >= edge ? 1 : 0) + (g.At(r + 1, c) >= edge ? 1 : 0) + (g.At(r + 1, c + 1) >= edge ? 1 : 0);
                    if (over == 4)
                    {
                        band = IceMapStyle.Band(g.CellMean(r, c), edge);
                        ice++;
                        Put(band, new List<double[]> { Corner(g, r, c), Corner(g, r, c + 1), Corner(g, r + 1, c + 1), Corner(g, r + 1, c) });
                    }
                    else if (over > 0)
                    {
                        var poly = IceMapGeometry.FillCell(g, r, c, edge);
                        if (poly.Count >= 3)
                        {
                            Put(0, poly[poly.Count - 1] == poly[0] ? poly.GetRange(0, poly.Count - 1) : poly);
                            blocks[0].Cells.Add(poly);
                            ice++;
                        }
                    }
                }
                if (band == runBand && (runBand < 0 || c - runStart < RunCells)) continue;
                if (runBand >= 0) blocks[runBand].Cells.Add(IceMapGeometry.Run(g, r, runStart, c, g.CellLon));
                runBand = band; runStart = c;
            }
        }
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] == null) continue;
            blocks[i].Outline = Rings(sides[i]);
            bands[i].Add(blocks[i]);
        }
        return ice;
    }

    private static double[] Corner(IceMapGrid g, int r, int c) => new[] { g.LatOf(r), g.LonOf(c) };
    private static long Key(double[] q) => (long)Math.Round((q[0] + 90) * 1e6) * 1000000000L + (long)Math.Round((q[1] + 360) * 1e6);

    // A side drawn once each way lies between two cells and goes.
    private static void Side(Dictionary<(long, long), List<double[][]>> sides, double[] a, double[] b)
    {
        long ka = Key(a), kb = Key(b);
        if (ka == kb) return;
        if (sides.TryGetValue((kb, ka), out var back))
        {
            back.RemoveAt(back.Count - 1);
            if (back.Count == 0) sides.Remove((kb, ka));
            return;
        }
        if (!sides.TryGetValue((ka, kb), out var there)) sides[(ka, kb)] = there = new List<double[][]>(1);
        there.Add(new[] { a, b });
    }

    // The sides left, end to end as closed rings. All cells turn the same way,
    // so a hole's ring turns the other way and stays empty.
    private static List<List<double[]>> Rings(Dictionary<(long, long), List<double[][]>> sides)
    {
        var from = new Dictionary<long, Stack<double[][]>>();
        foreach (var side in sides.Values.SelectMany(l => l))
        {
            if (!from.TryGetValue(Key(side[0]), out var at)) from[Key(side[0])] = at = new Stack<double[][]>(1);
            at.Push(side);
        }
        var rings = new List<List<double[]>>();
        foreach (long start in from.Keys.ToList())
            while (from[start].Count > 0)
            {
                var ring = new List<double[]> { from[start].Peek()[0] };
                long at = start;
                do
                {
                    if (!from.TryGetValue(at, out var next) || next.Count == 0) break;
                    var side = next.Pop();
                    ring.Add(side[1]);
                    at = Key(side[1]);
                } while (at != start);
                rings.Add(ring);
            }
        return rings;
    }
}

internal struct WorldPoint
{
    internal bool Rain, Snow, Thunder, Fog;
    internal double WindKn, WindFromDeg;
    internal int SeaState;
    internal bool Wet => Rain || Snow || Thunder;
}

// The world's weather at one hour: a lattice of points, and areas of rain (or
// snow), thunderstorms, fog and gales around the points that have them.
internal sealed class EditorWorldWeather
{
    internal const double South = -78, West = -180, CellLat = 3, CellLon = 3, GaleKn = 34;
    internal const int Rows = 52, Cols = 120, SeamCells = 6;
    internal readonly WorldPoint[] Points = new WorldPoint[(Rows + 1) * (Cols + 1)];
    internal readonly List<List<double[]>> Rain, Thunder, Fog, Gale;

    internal EditorWorldWeather(Func<double, double, WorldPoint> at)
    {
        for (int r = 0; r <= Rows; r++)
            for (int c = 0; c <= Cols; c++)
                Points[r * (Cols + 1) + c] = c == Cols ? Points[r * (Cols + 1)] : at(South + r * CellLat, West + c * CellLon);
        // The model's map ends at the date line, and its lows end with it: the wind of both sides is led
        // to their mean there over SeamCells points, so no gale area has a straight side along 180.
        for (int r = 0; r <= Rows; r++)
        {
            int first = r * (Cols + 1);
            double west = Points[first].WindKn, east = at(South + r * CellLat, 179.999).WindKn, mean = (west + east) / 2;
            for (int i = 0; i < SeamCells; i++)
            {
                double share = 1 - i / (double)SeamCells;
                Points[first + i].WindKn = Math.Max(0, Points[first + i].WindKn + (mean - west) * share);
                Points[first + Cols - i].WindKn = i == 0 ? Points[first].WindKn : Math.Max(0, Points[first + Cols - i].WindKn + (mean - east) * share);
            }
        }
        Rain = Area(p => p.Wet); Thunder = Area(p => p.Thunder); Fog = Area(p => p.Fog);
        var g = Grid(p => p.WindKn);
        Gale = g.MaxPercent < GaleKn ? new List<List<double[]>>() : IceMapGeometry.Contour(g, GaleKn);
    }

    private IceMapGrid Grid(Func<WorldPoint, double> value) =>
        new IceMapGrid(South, West, CellLat, CellLon, Rows, Cols, (r, c) => value(Points[r * (Cols + 1) + c]));

    // Closed rings: halfway to the next point that does not have it.
    private List<List<double[]>> Area(Func<WorldPoint, bool> has) =>
        IceMapGeometry.Fill(Grid(p => has(p) ? 100 : 0), 50, 12, 3).SelectMany(b => b).ToList();

    internal WorldPoint Nearest(double lat, double lon)
    {
        int r = (int)Math.Round((lat - South) / CellLat), c = (int)Math.Round(SeaIceModel.PyMod(lon - West, 360) / CellLon);
        return Points[Math.Max(0, Math.Min(Rows, r)) * (Cols + 1) + Math.Min(Cols, c)];
    }

    internal static string Words(WorldPoint p)
    {
        string sky = p.Thunder ? "Thunderstorms" : p.Snow ? "Snow" : p.Rain ? "Rain" : p.Fog ? "Fog" : "Dry";
        return sky + "\nwind " + MissionWeatherField.Compass(p.WindFromDeg) + " " + Math.Round(p.WindKn).ToString("0", CultureInfo.InvariantCulture) + " kn, sea state " +
               p.SeaState.ToString(CultureInfo.InvariantCulture) + (p.WindKn >= GaleKn ? " (gale)" : "") + "\nexample day for this date";
    }
}

// The mission's own weather as a play would start it: the author's WX zones
// where they are at an hour of the mission, and an example of the day's cells.
internal sealed class EditorPreview
{
    internal const double HalfNm = 2000;
    internal double Lat, Lon;
    internal PlacedWeatherPlan Plan;
    internal MissionWeatherField Field;      // null: "WX single", one weather over the whole map
    private double cos;

    internal double[] ToField(double lat, double lon) => new[] { SeaIceModel.PyMod(lon - Lon + 180, 360) * 60 * cos - 180 * 60 * cos, (lat - Lat) * 60 };
    internal double[] ToGeo(double eastNm, double northNm)
    {
        double lat = Lat + northNm / 60;
        return new[] { Math.Abs(lat) > 90 ? double.NaN : lat, StormMapGeometry.NormalLon(Lon + eastNm / (60 * cos)) };
    }

    internal static EditorPreview Make(List<PlacedSymbol> symbols, double lat, double lon, ViewWeather baseline, MissionWeatherRegime regime, int seed, GridBackdrop data)
    {
        var p = new EditorPreview { Lat = lat, Lon = lon, cos = Math.Max(0.05, Math.Cos(lat * Math.PI / 180)) };
        p.Plan = PlacedWeatherReader.Plan(symbols, p.ToField);
        if (p.Plan.Mode == PlacedMode.Single) return p;
        var spec = new MissionWeatherSpec { CentreLat = lat, CentreLon = lon, Baseline = baseline, Seed = seed, Regime = regime, Backdrop = data };
        if (p.Plan.Any) p.Plan.ApplyTo(spec);
        p.Field = new MissionWeatherField(spec);
        return p;
    }

    internal MissionWeatherPicture Picture(double t)
    {
        if (Field == null) return new MissionWeatherPicture();
        Field.Prepare(t + 3600);
        double half = Field.Spec.Backdrop == null ? HalfNm : 240;
        return MissionWeatherMapRules.Picture(Field, t, -half, -half, half, half);
    }

    internal string Hover(double t, double lat, double lon)
    {
        if (Field == null) return null;
        var f = ToField(lat, lon);
        return Math.Abs(f[0]) > HalfNm || Math.Abs(f[1]) > HalfNm ? null : MissionWeatherMapRules.Hover(Field, t, f[0], f[1], Field.Spec.Baseline);
    }
}

// WX labels as the panel writes them: every word PlacedWeatherText reads, so
// changing one thing keeps the rest of what the author wrote.
internal static class EditorLabel
{
    internal static readonly PlacedKind[] Kinds =
        { PlacedKind.Rain, PlacedKind.Thunderstorm, PlacedKind.Showers, PlacedKind.Thunderstorms, PlacedKind.Mixed, PlacedKind.Fog, PlacedKind.FogPatches, PlacedKind.Snow, PlacedKind.Cyclone, PlacedKind.DeepLow };
    internal const double SpeedStep = 5, CourseStep = 45;

    internal static string Word(PlacedKind kind)
    {
        switch (kind)
        {
            case PlacedKind.Thunderstorm: return "thunderstorm";
            case PlacedKind.Showers: return "showers";
            case PlacedKind.Thunderstorms: return "thunderstorms";
            case PlacedKind.Mixed: return "showers and thunderstorms";
            case PlacedKind.FogPatches: return "fog patches";
            case PlacedKind.Cyclone: return "cyclone";
            case PlacedKind.DeepLow: return "deep low";
            case PlacedKind.None: return "";
            default: return kind.ToString().ToLowerInvariant();
        }
    }

    internal static string Mode(PlacedMode mode) => mode == PlacedMode.None ? null : "WX " + mode.ToString().ToLowerInvariant();

    private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Clock(double s) => ((int)Math.Round(s / 60) / 60).ToString(CultureInfo.InvariantCulture) + ":" + ((int)Math.Round(s / 60) % 60).ToString("00", CultureInfo.InvariantCulture);

    internal static string Write(PlacedSettings s)
    {
        var parts = new List<string>();
        string density = !s.DensityWritten || s.Kind < PlacedKind.Showers ? "" : s.Density <= 0.5 ? "isolated " : s.Density >= 0.95 ? "numerous " : "scattered ";
        bool storm = s.Kind == PlacedKind.Cyclone || s.Kind == PlacedKind.DeepLow;
        string kind = storm ? Storm(s) : (s.Intensity > 0 ? "heavy " : s.Intensity < 0 ? "light " : "") + density + Word(s.Kind);
        if (kind.Trim().Length > 0) parts.Add(kind.Trim());
        if (storm && !double.IsNaN(s.WindKn)) parts.Add("winds " + N(s.WindKn) + " kn");
        if (!double.IsNaN(s.RainMmH)) parts.Add(N(s.RainMmH) + " mm");
        if (s.SeaState.HasValue) parts.Add("sea " + s.SeaState.Value.ToString(CultureInfo.InvariantCulture));
        if (s.Wind != null) parts.Add("wind " + s.Wind);
        if (!double.IsNaN(s.WidthNm)) parts.Add(N(s.WidthNm) + " nm wide");
        if (!double.IsNaN(s.RadiusNm)) parts.Add("radius " + N(s.RadiusNm) + " nm");
        if (s.Stays) parts.Add("stays");
        else if (!double.IsNaN(s.TowardDeg)) parts.Add("moving " + Math.Round(s.TowardDeg).ToString("000", CultureInfo.InvariantCulture) + (double.IsNaN(s.SpeedKn) ? "" : " at " + N(s.SpeedKn) + " kn"));
        else if (!double.IsNaN(s.SpeedKn)) parts.Add("at " + N(s.SpeedKn) + " kn");
        if (s.FromSeconds > 0) parts.Add("from " + Clock(s.FromSeconds));
        if (!double.IsInfinity(s.ToSeconds)) parts.Add("until " + Clock(s.ToSeconds));
        return "WX " + string.Join(", ", parts);
    }

    // The author's own words for a whole storm: "typhoon named mina"; the kind alone when it was changed since.
    private static string Storm(PlacedSettings s)
    {
        if (s.Title == null) return Word(s.Kind);
        string title = s.Title.ToLowerInvariant();
        int last = title.LastIndexOf(' ');
        foreach (string words in new[] { title, last > 0 ? title.Substring(0, last) + " named " + title.Substring(last + 1) : title })
            if (PlacedWeatherText.Parse("WX " + words) is PlacedSettings read && read.Kind == s.Kind && read.Title == s.Title) return words;
        return Word(s.Kind);
    }

    // What the panel writes for a zone it has just placed, and how wide it draws it (nm).
    internal static string Fresh(PlacedKind kind) =>
        "WX " + Word(kind) + (kind == PlacedKind.Fog ? ", stays" : kind == PlacedKind.Cyclone ? ", winds 90 kn, moving 315 at 15 kn" : kind == PlacedKind.DeepLow ? ", winds 50 kn, moving 045 at 25 kn" : "");
    internal static double FreshRadius(PlacedKind kind) => kind == PlacedKind.Thunderstorms ? 60 : kind == PlacedKind.Fog ? 25 : kind == PlacedKind.Cyclone ? 100 : kind == PlacedKind.DeepLow ? 130 : 40;

    internal static PlacedKind Next(PlacedKind kind) => Kinds[(Array.IndexOf(Kinds, kind) + 1) % Kinds.Length];

    // A press of a course or speed button; a zone that follows the mission's
    // wind takes the course and speed it has now first.
    internal static void Turn(PlacedSettings s, double by, double flowToward, double flowKn)
    {
        Own(s, flowToward, flowKn);
        s.TowardDeg = MissionWeatherField.Norm(Math.Round(s.TowardDeg / CourseStep) * CourseStep + by);
        if (s.Stays) { s.Stays = false; s.SpeedKn = SpeedStep; }
    }

    internal static void Faster(PlacedSettings s, double by, double flowToward, double flowKn)
    {
        Own(s, flowToward, flowKn);
        s.SpeedKn = Math.Max(0, Math.Min(PlacedWeatherText.MaxSpeedKn, Math.Round(s.SpeedKn / SpeedStep) * SpeedStep + by));
        s.Stays = s.SpeedKn == 0;
    }

    private static void Own(PlacedSettings s, double toward, double kn)
    {
        if (s.Stays) s.SpeedKn = 0;
        if (double.IsNaN(s.TowardDeg)) s.TowardDeg = Math.Round(toward / CourseStep) * CourseStep % 360;
        if (double.IsNaN(s.SpeedKn)) s.SpeedKn = Math.Round(kn);
    }

    // The next size up or down, about a quarter at a time in whole numbers.
    internal static double Resize(double nm, bool up)
    {
        if (!(nm > 0)) nm = PlacedWeatherReader.DefaultRadiusNm;
        return Math.Max(2, Math.Min(400, up ? Math.Max(nm + 1, Math.Round(nm * 1.25)) : Math.Min(nm - 1, Math.Round(nm / 1.25))));
    }
}
