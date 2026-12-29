using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using AnchorChain;
using UnityEngine;

namespace Sest.RuntimeFixes;

// MNO's world weather picture on Dynamic Campaign Mod's campaign map
// (WorldWeatherMap=1 in [Runtime], default on). Owner, 27 Dec 2026, with a
// satellite and rain map as the example.
//
// DCM has a weather panel of its own (wind, sea state, rain, clouds, fog,
// storm tracks, a 72-hour timeline), so this is no second panel: it adds one
// more picture to it, "Satellite", beside DCM's six. Cloud, rain by its rate,
// snow and night in one image, painted by WeatherPictureRules.cs from the same
// hour of DCM's weather its other pictures show (WorldWeatherSource.cs).
// DCM's timeline, storm cards, isobars and wind streaks work with it as with
// the others.
//
// How it hangs together, all bound by name and checked before anything is
// patched; a mismatch or a later fault logs one line and leaves DCM's own six
// pictures:
// - WeatherViewModel's constructor: one more tile. Its layer has a number of
//   its own (Picture, 71) that DCM's enum does not name; DCM keeps the chosen
//   layer as text, reads "71" back, and without MNO shows its storm picture
//   for it. The first time a player opens a campaign with this version the
//   Satellite picture is the chosen one; after that their own choice counts.
// - RefreshScale: the colour bar under the picture, in mm an hour.
// - WeatherFrame.Image: paints this picture instead of DCM's, on the worker
//   thread DCM builds its frames on, at DCM's own quarter of a degree. Sea ice
//   (CampaignIce.cs) goes under the cloud here, not over it.
// - WeatherMapLayer.Frame: while the hour stands still, a picture twice as
//   fine is painted off the main thread and handed to the graphics card in
//   strips, one a map frame, then takes the place of the quarter-degree one.
// - WeatherMapLayer.ShowHover: the readout says it in words with the rate,
//   "Sunshine and showers · 0.4 mm/h". Whether it rains is DCM's answer for
//   that place, never the picture's.
internal static class WorldWeatherMap
{
    private const string HarmonyId = "io.github.sest-hobby.world-weather-map";
    internal const string Feature = "world weather map";
    private const string Unchanged = "Dynamic Campaign Mod's own weather pictures are unaffected";
    internal const int Picture = 71;
    private const string Introduced = "SEST.WorldWeatherMap.Introduced";
    internal const double FineDeg = 0.125, SettleSeconds = 2.0, HoldSeconds = 1.5;
    internal const int Strips = 8;

    // The switch: also whether the mission editor's globe shows the picture (EditorSatellite.cs).
    internal static bool Wanted;
    internal static bool Diagnostics;
    private static bool installed, stopped;

    private static MethodInfo image, layerFrame, layerDetach, showHover, refreshScale, command, modelAt, drapeWeather, wake, tileSelected, setLocation, location, toView;
    private static ConstructorInfo vmCtor, tileCtor, placedCtor, pointCtor;
    private static FieldInfo qModel, qArea, qCell, qWidth, qHeight, qWater, qPixels, qLayer, fGrid, fLayer, fSouth, fWest, fCell, fWidth, fHeight;
    private static FieldInfo lFrame, lVm, lMarks, lDraped, lTexture, lHover, lHoverBody, lHoverAt, lBounds, tileLayer, drapeTexture, optDayNight;
    private static PropertyInfo vmLayer, vmTiles, vmScaleName, vmScaleBrush, vmScaleTicks, vmModel, vmShownUtc, optCurrent, layerMap;
    private static PropertyInfo tileName, tileTip, tilePreview, tileCommand, placedText, placedMargin, placedAlignment, placedWidth;
    private static MethodInfo tryToGeo, continuous;
    private static FieldInfo posLat, posLon, boxSouth, boxWest;
    private static Type layerEnum, geoPositionType;

    // The hour each of DCM's weather grids was made ready for painting: what
    // the finer picture and the readout read. DCM keeps an hour's grid and
    // uses it again for its other pictures, so a frame is ours by its layer.
    private static readonly ConditionalWeakTable<object, WeatherPictureRules.Prepared> painted = new ConditionalWeakTable<object, WeatherPictureRules.Prepared>();

    internal static void Start(Assembly native, string[] lines)
    {
        try
        {
            Wanted = Policy.TextOption(lines, "WorldWeatherMap", "1") == "1";
            if (!Wanted) return;
            Diagnostics = Policy.TextOption(lines, "WorldWeatherMapDiagnostics", "0") == "1";
            DcmAttach.When(native, Feature, a => { Bind(a, native); Install(); },
                ex => { stopped = true; Api.LogFailure(Feature + " unavailable; " + Unchanged, ex); });
        }
        catch (Exception ex) { stopped = true; Api.LogFailure(Feature + " unavailable; " + Unchanged, ex); }
    }

    private static void Stop(string what, Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure(Feature + ": " + what + "; the picture is no longer refined or read out in words. " + Unchanged, ex);
    }

    // ---- binding ---------------------------------------------------------------------

    private static FieldInfo F(Type t, string name, Type shape, bool isStatic = false)
    {
        var f = t.GetField(name, Api.All);
        if (f == null || f.IsStatic != isStatic || shape != null && f.FieldType != shape) throw new MissingFieldException(t.FullName, name);
        return f;
    }
    private static PropertyInfo P(Type t, string name, Type shape, bool written = false)
    {
        var p = t.GetProperty(name, Api.All);
        if (p == null || shape != null && p.PropertyType != shape || p.GetGetMethod(true) == null || written && p.GetSetMethod(true) == null) throw new MissingMemberException(t.FullName, name);
        return p;
    }
    private static MethodInfo M(Type t, string name, Type returns, bool isStatic, params Type[] args)
    {
        var m = t.GetMethod(name, Api.All, null, args, null);
        if (m == null || m.ReturnType != returns || m.IsStatic != isStatic) throw new MissingMethodException(t.FullName, name);
        return m;
    }
    private static ConstructorInfo C(Type t, params Type[] args) =>
        t.GetConstructor(Api.All, null, args, null) ?? throw new MissingMethodException(t.FullName, ".ctor");

    internal static void Bind(Assembly a, Assembly game)
    {
        if (DcmAttach.Refusal(a, "world weather map") is string refused) throw new InvalidOperationException(refused);
        WorldWeatherSource.Bind(a);
        Type T(string n) => a.GetType("DynamicCampaignMod." + n, true);
        Type vm = T("UI.WeatherPanel.WeatherViewModel"), tile = T("UI.WeatherPanel.LayerTile"), placed = T("UI.WeatherPanel.PlacedLabel"), layer = T("UI.Map.WeatherMapLayer");
        Type frame = T("Core.Sim.WeatherFrame"), request = T("Core.Sim.WeatherFrame+Request"), grid = T("Core.Sim.WeatherGrid"), model = T("Core.Sim.WeatherModel");
        Type point = T("Core.Geo.GeoPoint"), bounds = T("Core.Data.GeoBounds"), drape = T("UI.Map.GlobeDrape"), options = T("Game.Session.ModOptions");
        Type mapBase = game.GetType("MapControl.MapBase", true), mapPanel = game.GetType("MapControl.MapPanel", true), place = game.GetType("MapControl.Location", true);
        layerEnum = T("Core.Sim.WeatherLayer");
        geoPositionType = game.GetType("SeaPower.GeoPosition", true);
        if (!layerEnum.IsEnum || Enum.IsDefined(layerEnum, Picture)) throw new MissingMemberException(layerEnum.FullName, "a free number");

        vmCtor = C(vm, T("Core.Sim.CampaignSim"));
        vmLayer = P(vm, "Layer", layerEnum, true); vmModel = P(vm, "Model", model); vmShownUtc = P(vm, "ShownUtc", typeof(DateTime));
        vmTiles = P(vm, "Tiles", null); vmScaleTicks = P(vm, "ScaleTicks", null);
        if (!typeof(IList).IsAssignableFrom(vmTiles.PropertyType) || !typeof(IList).IsAssignableFrom(vmScaleTicks.PropertyType)) throw new MissingMemberException(vm.FullName, "Tiles, ScaleTicks : lists");
        vmScaleName = P(vm, "ScaleName", typeof(string), true); vmScaleBrush = P(vm, "ScaleBrush", typeof(Noesis.Brush), true);
        refreshScale = M(vm, "RefreshScale", typeof(void), false);
        command = M(T("UI.Kit.ViewModel"), "Command", typeof(ICommand), true, typeof(string), typeof(Action));
        tileCtor = C(tile); tileLayer = F(tile, "Layer", layerEnum); tileName = P(tile, "Name", typeof(string), true); tileTip = P(tile, "Tip", typeof(string), true);
        tilePreview = P(tile, "Preview", typeof(Noesis.Brush), true); tileCommand = P(tile, "Command", typeof(ICommand), true);
        tileSelected = P(tile, "Selected", typeof(bool), true).GetSetMethod(true);
        placedCtor = C(placed); placedText = P(placed, "Text", typeof(string), true); placedMargin = P(placed, "Margin", typeof(Noesis.Thickness), true);
        placedAlignment = P(placed, "Alignment", typeof(Noesis.TextAlignment), true); placedWidth = P(placed, "Width", typeof(float), true);

        image = M(frame, "Image", typeof(byte[]), true, request, grid, typeof(float[]), typeof(double[]), typeof(double[]), typeof(double[]));
        qModel = F(request, "Model", model); qArea = F(request, "Area", bounds); qCell = F(request, "CellDeg", typeof(double)); qLayer = F(request, "Layer", layerEnum);
        qWidth = F(request, "Width", typeof(int)); qHeight = F(request, "Height", typeof(int)); qWater = F(request, "Water", typeof(bool[])); qPixels = F(request, "Pixels", typeof(byte[]));
        boxSouth = F(bounds, "latMin", typeof(double)); boxWest = F(bounds, "lonMin", typeof(double));
        fGrid = F(frame, "Grid", grid); fLayer = F(frame, "Layer", layerEnum); fSouth = F(frame, "South", typeof(double)); fWest = F(frame, "West", typeof(double));
        fCell = F(frame, "CellDeg", typeof(double)); fWidth = F(frame, "Width", typeof(int)); fHeight = F(frame, "Height", typeof(int));

        layerFrame = M(layer, "Frame", typeof(void), false); layerDetach = M(layer, "Detach", typeof(void), false); showHover = M(layer, "ShowHover", typeof(void), false, mapBase);
        lFrame = F(layer, "_frame", frame); lVm = F(layer, "_vm", vm); lDraped = F(layer, "_draped", typeof(bool)); lTexture = F(layer, "_texture", typeof(Texture2D));
        lMarks = F(layer, "_marks", mapPanel); lBounds = F(layer, "_bounds", bounds); layerMap = P(layer, "Map", mapBase);
        lHover = F(layer, "_hover", typeof(Noesis.Border)); lHoverBody = F(layer, "_hoverBody", typeof(Noesis.TextBlock)); lHoverAt = F(layer, "_hoverAt", typeof(Noesis.Point?));
        drapeWeather = M(drape, "Weather", typeof(void), true, typeof(Texture2D), typeof(bool), typeof(double), typeof(double), typeof(double), typeof(double));
        drapeTexture = F(drape, "_weatherTexture", typeof(Texture2D), true);
        wake = M(T("UI.Map.GlobeIdle"), "Wake", typeof(void), true, typeof(int), typeof(int));
        optCurrent = P(options, "Current", options); optDayNight = F(options, "ShowDayNight", typeof(bool));
        modelAt = M(model, "At", T("Core.Sim.WeatherSample"), false, point, typeof(DateTime));
        pointCtor = C(point, typeof(double), typeof(double));
        continuous = M(bounds, "Continuous", typeof(double), false, typeof(double));
        tryToGeo = M(mapBase, "TryViewToGeoPosition", typeof(bool), false, typeof(Noesis.Point), geoPositionType.MakeByRefType());
        toView = M(mapBase, "TryLocationToView", typeof(bool), false, geoPositionType, typeof(Noesis.Point).MakeByRefType());
        posLat = F(geoPositionType, "_latitude", typeof(double)); posLon = F(geoPositionType, "_longitude", typeof(double));
        setLocation = M(mapPanel, "SetLocation", typeof(void), true, typeof(Noesis.FrameworkElement), place);
        location = M(T("Game.Mirror.GameGeo"), "Location", place, true, point);
    }

    internal static void Install()
    {
        if (installed || stopped) return;
        // The painter first: a tile without it would show DCM's storms.
        Api.Hooks(image, typeof(WorldWeatherMap), nameof(BeforeImage), null, HarmonyId);
        Api.Postfix(refreshScale, typeof(WorldWeatherMap), nameof(AfterRefreshScale), HarmonyId);
        Api.Postfix(layerFrame, typeof(WorldWeatherMap), nameof(AfterLayerFrame), HarmonyId);
        Api.Postfix(layerDetach, typeof(WorldWeatherMap), nameof(AfterLayerDetach), HarmonyId);
        Api.Postfix(showHover, typeof(WorldWeatherMap), nameof(AfterShowHover), HarmonyId);
        Api.Postfix(vmCtor, typeof(WorldWeatherMap), nameof(AfterViewModel), HarmonyId);
        installed = true;
        Api.Log(Feature + " installed: a Satellite picture (cloud, rain by its rate, snow, night) beside the six of Dynamic Campaign Mod's weather panel");
    }

    // ---- the panel -------------------------------------------------------------------

    // Postfix on WeatherViewModel(CampaignSim).
    internal static void AfterViewModel(object __instance)
    {
        if (stopped) return;
        try
        {
            var tiles = (IList)vmTiles.GetValue(__instance);
            object vm = __instance, mine = Enum.ToObject(layerEnum, Picture);
            object tile = tileCtor.Invoke(null);
            tileLayer.SetValue(tile, mine);
            tileName.SetValue(tile, "Satellite");
            tileTip.SetValue(tile, "Cloud, rain by its rate, snow and night in one picture, as a weather satellite and a rain radar would show them (MNO)");
            tilePreview.SetValue(tile, Gradient(WeatherPictureRules.PreviewStops()));
            tileCommand.SetValue(tile, command.Invoke(null, new object[] { "Weather layer", (Action)(() => vmLayer.SetValue(vm, mine)) }));
            tileSelected.Invoke(tile, new object[] { Convert.ToInt32(vmLayer.GetValue(vm), CultureInfo.InvariantCulture) == Picture });
            tiles.Insert(0, tile);
            if (PlayerPrefs.GetInt(Introduced, 0) == 0)
            {
                PlayerPrefs.SetInt(Introduced, 1); PlayerPrefs.Save();
                vmLayer.SetValue(vm, mine);
                Api.Log(Feature + ": the Satellite picture is chosen for the first time; another choice in the weather panel is kept from now on");
            }
        }
        catch (Exception ex) { Stop("the weather panel's tile was not added", ex); }
    }

    // Postfix on WeatherViewModel.RefreshScale().
    internal static void AfterRefreshScale(object __instance)
    {
        if (stopped) return;
        try
        {
            if (Convert.ToInt32(vmLayer.GetValue(__instance), CultureInfo.InvariantCulture) != Picture) return;
            vmScaleName.SetValue(__instance, "RAIN AND SNOW (mm/h)");
            vmScaleBrush.SetValue(__instance, Gradient(WeatherPictureRules.LegendStops()));
            var ticks = (IList)vmScaleTicks.GetValue(__instance);
            ticks.Clear();
            foreach (var (offset, text) in WeatherPictureRules.LegendTicks())
            {
                // DCM's own bar: 300 wide, each label 60, held inside it.
                float left = (float)(offset * 300) - 30;
                object label = placedCtor.Invoke(null);
                placedText.SetValue(label, text);
                placedWidth.SetValue(label, 60f);
                placedAlignment.SetValue(label, left < 0 ? Noesis.TextAlignment.Left : left > 240 ? Noesis.TextAlignment.Right : Noesis.TextAlignment.Center);
                placedMargin.SetValue(label, new Noesis.Thickness(Math.Max(0, Math.Min(240, left)), 0, 0, 0));
                ticks.Add(label);
            }
        }
        catch (Exception ex) { Stop("the weather panel's colour bar was not changed", ex); }
    }

    private static Noesis.Brush Gradient(double[][] stops)
    {
        var brush = new Noesis.LinearGradientBrush { StartPoint = new Noesis.Point(0, 0.5f), EndPoint = new Noesis.Point(1, 0.5f) };
        foreach (var s in stops)
            brush.GradientStops.Add(new Noesis.GradientStop { Offset = (float)s[0], Color = Noesis.Color.FromArgb(255, (byte)s[1], (byte)s[2], (byte)s[3]) });
        return brush;
    }

    // ---- the picture (DCM's worker thread) -----------------------------------------------

    private static int paintedCount;

    // Whether a WeatherFrame is this picture: CampaignIce leaves it alone.
    internal static bool Painted(object frame) => Of(frame) != null;

    private static WeatherPictureRules.Prepared Of(object frame) =>
        fLayer != null && frame != null && Convert.ToInt32(fLayer.GetValue(frame), CultureInfo.InvariantCulture) == Picture
        && fGrid.GetValue(frame) is object grid && painted.TryGetValue(grid, out var p) ? p : null;

    // Prefix on static WeatherFrame.Image(Request q, WeatherGrid grid, ...).
    internal static bool BeforeImage(object __0, object __1, ref byte[] __result)
    {
        if (image == null || Convert.ToInt32(qLayer.GetValue(__0), CultureInfo.InvariantCulture) != Picture) return true;
        try
        {
            var clock = Stopwatch.StartNew();
            bool known = painted.TryGetValue(__1, out var p);
            if (!known) p = new WeatherPictureRules.Prepared(WorldWeatherSource.Read(__1, qModel.GetValue(__0)));
            object area = qArea.GetValue(__0);
            var frame = new PictureFrame
            {
                South = (double)boxSouth.GetValue(area), West = (double)boxWest.GetValue(area), Cell = (double)qCell.GetValue(__0),
                Width = (int)qWidth.GetValue(__0), Height = (int)qHeight.GetValue(__0), Night = Night(),
            };
            if (!known) p.Ground = Ice(frame, p.Lattice.Utc, (bool[])qWater.GetValue(__0));
            __result = WeatherPictureRules.Paint(p, frame, (byte[])qPixels.GetValue(__0));
            if (!known) painted.Add(__1, p);
            int n = System.Threading.Interlocked.Increment(ref paintedCount);
            if (n <= 3 || Diagnostics)
                Api.Log(Feature + ": " + p.Lattice.Utc.ToString("yyyy-MM-dd HH'Z'", CultureInfo.InvariantCulture) + " painted, " + frame.Width + " x " + frame.Height + " in " + Ms(clock) + " ms off the main thread");
            return false;
        }
        catch (Exception ex)
        {
            if (!stopped) Api.LogFailure(Feature + ": an hour was not painted; Dynamic Campaign Mod's own picture is shown for it", ex);
            stopped = true;
            return true;
        }
    }

    // The map shades the night itself while DCM's "Day and night" is on.
    private static bool Night()
    {
        try { return optCurrent.GetValue(null) is object o && !(bool)optDayNight.GetValue(o); }
        catch { return true; }
    }

    // The sea ice of the day, for under the cloud; null without any.
    private static PictureGround Ice(PictureFrame f, DateTime utc, bool[] water)
    {
        byte[] ice = CampaignIce.Under(f.South, f.West, f.Cell, f.Width, f.Height, utc, water);
        return ice == null ? null : new PictureGround(ice, f);
    }

    private static string Ms(Stopwatch c) => c.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture);

    // ---- the finer picture (main thread but for the painting) --------------------------------

    private static class Fine
    {
        internal static WeakReference Layer;
        internal static object For;                 // DCM's frame it is for
        internal static double Since, LastLife;     // when that frame came; how long the one before stood
        internal static bool Done;
        internal static Task<Job> Building;
        internal static Job Uploading;
        internal static int Strip;
        internal static double UploadMs, WorstMs;
        internal static Texture2D Front, Back, Staging;   // shown, filled, one strip
        internal static double FrontUtc;            // hours, of the picture shown
        internal static byte[] Spare, StripBytes;
        internal static Labels Names;
        internal static int Logged;
    }

    private sealed class Job { internal object For; internal PictureFrame Frame; internal byte[] Pixels; internal double Ms, Hours; }

    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // Postfix on WeatherMapLayer.Frame(), once a map frame.
    internal static void AfterLayerFrame(object __instance)
    {
        if (!installed) return;
        try
        {
            if (stopped) { Release(); return; }
            if (Fine.Layer == null || !ReferenceEquals(Fine.Layer.Target, __instance)) { Release(); Fine.Layer = new WeakReference(__instance); }
            object frame = lFrame.GetValue(__instance);
            bool draped = frame != null && (bool)lDraped.GetValue(__instance);
            var p = draped ? Of(frame) : null;
            bool ours = p != null;
            Names(__instance, ours);
            bool shown = Fine.Front != null && ReferenceEquals(drapeTexture.GetValue(null), Fine.Front);
            if (!ours)
            {
                // Another picture of DCM's, or none: its own texture is the shown one.
                if (shown && draped) Drape(__instance, frame, (Texture2D)lTexture.GetValue(__instance));
                Fine.For = null;
                return;
            }
            double now = Now, hours = p.Lattice.Utc.Ticks / (double)TimeSpan.TicksPerHour;
            if (!ReferenceEquals(Fine.For, frame))
            {
                Fine.LastLife = Fine.For == null ? 0 : now - Fine.Since;
                Fine.For = frame; Fine.Since = now; Fine.Done = false;
                Fine.Uploading = null;
            }
            // A new hour: the fine picture of a neighbouring hour may stand a moment longer while the next is painted.
            if (shown && !Fine.Done && !(Fine.LastLife > SettleSeconds && Math.Abs(hours - Fine.FrontUtc) < 1.5 && now - Fine.Since < HoldSeconds))
            {
                Drape(__instance, frame, (Texture2D)lTexture.GetValue(__instance));
                shown = false;
            }
            Take(__instance, frame);
            if (Fine.Done) { if (!shown && Fine.Front != null && Fine.FrontUtc == hours) DrapeFine(); return; }
            if (Fine.Building == null && Fine.Uploading == null && now - Fine.Since > (Fine.LastLife > SettleSeconds ? 0.1 : SettleSeconds)) Begin(frame, p, hours);
        }
        catch (Exception ex) { Stop("the finer picture stopped", ex); try { Release(); } catch { } }
    }

    private static void Drape(object layer, object frame, Texture2D texture)
    {
        double s = (double)fSouth.GetValue(frame), w = (double)fWest.GetValue(frame), cell = (double)fCell.GetValue(frame);
        if (texture != null)
            drapeWeather.Invoke(null, new object[] { texture, true, s, s + (int)fHeight.GetValue(frame) * cell, w, w + (int)fWidth.GetValue(frame) * cell });
    }

    private static PictureFrame fineFrame;
    private static void DrapeFine()
    {
        var f = fineFrame;
        drapeWeather.Invoke(null, new object[] { Fine.Front, true, f.South, f.South + f.Height * f.Cell, f.West, f.West + f.Width * f.Cell });
        wake.Invoke(null, new object[] { 9, 3 });
    }

    private static void Begin(object frame, WeatherPictureRules.Prepared p, double hours)
    {
        double cell = (double)fCell.GetValue(frame);
        int times = Math.Max(1, (int)Math.Round(cell / FineDeg)), w = (int)fWidth.GetValue(frame) * times, h = (int)fHeight.GetValue(frame) * times;
        if (times < 2 || w > SystemInfo.maxTextureSize || h > SystemInfo.maxTextureSize) { Fine.Done = true; return; }
        var f = new PictureFrame { South = (double)fSouth.GetValue(frame), West = (double)fWest.GetValue(frame), Cell = cell / times, Width = w, Height = h, Night = Night() };
        byte[] spare = Fine.Spare;
        Fine.Spare = null;
        Fine.Building = Task.Run(() =>
        {
            var clock = Stopwatch.StartNew();
            return new Job { For = frame, Frame = f, Hours = hours, Pixels = WeatherPictureRules.Paint(p, f, spare), Ms = clock.Elapsed.TotalMilliseconds };
        });
    }

    // A painted picture goes to the graphics card a strip a map frame.
    private static void Take(object layer, object frame)
    {
        if (Fine.Building != null && Fine.Building.IsCompleted)
        {
            var task = Fine.Building;
            Fine.Building = null;
            if (task.IsFaulted || task.IsCanceled) throw (Exception)task.Exception?.GetBaseException() ?? new TaskCanceledException();
            Fine.Spare = task.Result.Pixels;
            if (!ReferenceEquals(task.Result.For, frame)) return;   // the hour moved on
            Fine.Uploading = task.Result; Fine.Strip = 0; Fine.UploadMs = Fine.WorstMs = 0;
            Textures(Fine.Uploading.Frame);
        }
        var job = Fine.Uploading;
        if (job == null) return;
        var clock = Stopwatch.StartNew();
        bool last;
        if (Fine.Staging == null)
        {
            Fine.Back.LoadRawTextureData(job.Pixels);
            Fine.Back.Apply(false);
            last = true;
        }
        else
        {
            int rows = Fine.Staging.height, y = Math.Min(Fine.Strip * rows, job.Frame.Height - rows), bytes = rows * job.Frame.Width * 4;
            Buffer.BlockCopy(job.Pixels, y * job.Frame.Width * 4, Fine.StripBytes, 0, bytes);
            Fine.Staging.LoadRawTextureData(Fine.StripBytes);
            Fine.Staging.Apply(false);
            Graphics.CopyTexture(Fine.Staging, 0, 0, 0, 0, job.Frame.Width, rows, Fine.Back, 0, 0, 0, y);
            last = (++Fine.Strip) * rows >= job.Frame.Height;
        }
        double ms = clock.Elapsed.TotalMilliseconds;
        Fine.UploadMs += ms; Fine.WorstMs = Math.Max(Fine.WorstMs, ms);
        if (!last) return;
        (Fine.Front, Fine.Back) = (Fine.Back, Fine.Front);
        fineFrame = job.Frame; Fine.FrontUtc = job.Hours; Fine.Uploading = null; Fine.Done = true;
        DrapeFine();
        if (Fine.Logged++ < 3 || Diagnostics)
            Api.Log(Feature + ": finer picture " + job.Frame.Width + " x " + job.Frame.Height + " painted in " + job.Ms.ToString("0", CultureInfo.InvariantCulture) + " ms off the main thread; on the main thread "
                + Fine.UploadMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms over " + (Fine.Staging == null ? 1 : Fine.Strip) + " map frames, " + Fine.WorstMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms at the most in one");
    }

    private static void Textures(PictureFrame f)
    {
        if (Fine.Back != null && (Fine.Back.width != f.Width || Fine.Back.height != f.Height)) { UnityEngine.Object.Destroy(Fine.Back); Fine.Back = null; }
        if (Fine.Back == null)
            Fine.Back = new Texture2D(f.Width, f.Height, TextureFormat.RGBA32, false) { name = "SEST world weather", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        if ((SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) == 0) return;
        int rows = (f.Height + Strips - 1) / Strips;
        if (Fine.Staging != null && (Fine.Staging.width != f.Width || Fine.Staging.height != rows)) { UnityEngine.Object.Destroy(Fine.Staging); Fine.Staging = null; }
        if (Fine.Staging == null)
        {
            Fine.Staging = new Texture2D(f.Width, rows, TextureFormat.RGBA32, false) { name = "SEST world weather strip" };
            Fine.StripBytes = new byte[f.Width * rows * 4];
        }
    }

    // Postfix on WeatherMapLayer.Detach(): DCM has let go of the weather slot.
    internal static void AfterLayerDetach(object __instance)
    {
        if (!installed) return;
        try { if (Fine.Layer != null && ReferenceEquals(Fine.Layer.Target, __instance)) Release(); }
        catch (Exception ex) { Stop("the finer picture was not released", ex); }
    }

    private static void Release()
    {
        if (Fine.Front != null && ReferenceEquals(drapeTexture.GetValue(null), Fine.Front))
        {
            object layer = Fine.Layer?.Target, frame = layer == null ? null : lFrame.GetValue(layer);
            if (frame != null && (bool)lDraped.GetValue(layer)) Drape(layer, frame, (Texture2D)lTexture.GetValue(layer));
            else drapeWeather.Invoke(null, new object[] { null, false, 0.0, 0.0, 0.0, 0.0 });
        }
        foreach (var t in new[] { Fine.Front, Fine.Back, Fine.Staging }) if (t != null) UnityEngine.Object.Destroy(t);
        Fine.Front = Fine.Back = Fine.Staging = null;
        Fine.For = null; Fine.Uploading = null; Fine.Done = false; Fine.Layer = null; Fine.Spare = Fine.StripBytes = null; Fine.LastLife = 0;
        Fine.Names?.Remove(); Fine.Names = null;
    }

    // ---- the names of continents and oceans ------------------------------------------------

    // Far out, with this picture on, the globe carries the names a world
    // weather map does; closer in they go, and DCM's own names have the map.
    private sealed class Labels
    {
        internal Noesis.Panel Panel;
        internal readonly System.Collections.Generic.List<Noesis.FrameworkElement> All = new System.Collections.Generic.List<Noesis.FrameworkElement>();
        internal bool On;
        internal double Next;
        internal void Remove() { if (Panel != null) foreach (var e in All) Panel.Children.Remove(e); All.Clear(); Panel = null; }
    }

    private static void Names(object layer, bool ours)
    {
        var n = Fine.Names;
        if (!ours && (n == null || !n.On)) return;
        double now = Now;
        if (ours && n != null && now < n.Next) return;
        bool on = ours && FarOut(layerMap.GetValue(layer));
        if (n == null)
        {
            if (!on) { Fine.Names = new Labels { Next = now + 0.25 }; return; }
            Fine.Names = n = new Labels();
        }
        n.Next = now + 0.25;
        if (on && n.All.Count == 0) Make(n, layer);
        if (on == n.On) return;
        n.On = on;
        foreach (var e in n.All) e.Visibility = on ? Noesis.Visibility.Visible : Noesis.Visibility.Collapsed;
        wake.Invoke(null, new object[] { 8, 3 });
    }

    // Ten degrees north at the middle of the view are drawn shorter than this many points.
    private const double FarPoints = 150;

    private static bool FarOut(object map)
    {
        if (map == null) return false;
        var size = ((Noesis.FrameworkElement)map).RenderSize;
        var at = new object[] { new Noesis.Point(size.Width / 2, size.Height / 2), Activator.CreateInstance(geoPositionType) };
        if (!(bool)tryToGeo.Invoke(map, at)) return true;           // the middle of the view is off the globe
        double lat = (double)posLat.GetValue(at[1]);
        object there = at[1];
        posLat.SetValue(there, lat > 0 ? lat - 10 : lat + 10);
        var view = new object[] { there, new Noesis.Point() };
        if (!(bool)toView.Invoke(map, view)) return true;
        var p = (Noesis.Point)view[1];
        double dx = p.X - size.Width / 2, dy = p.Y - size.Height / 2;
        return Math.Sqrt(dx * dx + dy * dy) < FarPoints;
    }

    private static void Make(Labels n, object layer)
    {
        n.Panel = (Noesis.Panel)lMarks.GetValue(layer);
        if (n.Panel == null) return;
        foreach (var name in WeatherPictureRules.Names)
        {
            var box = new Noesis.Grid { IsHitTestVisible = false, HorizontalAlignment = Noesis.HorizontalAlignment.Center, VerticalAlignment = Noesis.VerticalAlignment.Center, Visibility = Noesis.Visibility.Collapsed };
            box.Children.Add(Text(name, Noesis.Color.FromArgb(170, 14, 18, 26), 1));
            box.Children.Add(Text(name, name.Sea ? Noesis.Color.FromArgb(200, 196, 212, 232) : Noesis.Color.FromArgb(225, 244, 246, 248), 0));
            object at = location.Invoke(null, new[] { pointCtor.Invoke(new object[] { name.Lat, name.Lon }) });
            setLocation.Invoke(null, new[] { box, at });
            n.Panel.Children.Add(box);
            n.All.Add(box);
        }
    }

    private static Noesis.TextBlock Text(WeatherPictureRules.MapName name, Noesis.Color colour, float shift) => new Noesis.TextBlock
    {
        Text = name.Sea ? name.Text : name.Text.ToUpperInvariant(), FontSize = name.Sea ? 12 : 13,
        FontWeight = name.Sea ? Noesis.FontWeight.Normal : Noesis.FontWeight.DemiBold, FontStyle = name.Sea ? Noesis.FontStyle.Italic : Noesis.FontStyle.Normal,
        TextAlignment = Noesis.TextAlignment.Center, Foreground = new Noesis.SolidColorBrush(colour), Margin = new Noesis.Thickness(shift, shift, -shift, -shift), IsHitTestVisible = false,
    };

    // ---- the readout -----------------------------------------------------------------------

    // Postfix on WeatherMapLayer.ShowHover(MapBase map).
    internal static void AfterShowHover(object __instance, object __0)
    {
        if (stopped || !installed) return;
        try
        {
            object vm = lVm.GetValue(__instance);
            if (vm == null || Convert.ToInt32(vmLayer.GetValue(vm), CultureInfo.InvariantCulture) != Picture) return;
            var hover = (Noesis.Border)lHover.GetValue(__instance);
            var body = (Noesis.TextBlock)lHoverBody.GetValue(__instance);
            var at = (Noesis.Point?)lHoverAt.GetValue(__instance);
            if (hover == null || body == null || !at.HasValue || hover.Visibility != Noesis.Visibility.Visible) return;
            var args = new object[] { at.Value, Activator.CreateInstance(geoPositionType) };
            if (!(bool)tryToGeo.Invoke(__0, args)) return;
            double lat = (double)posLat.GetValue(args[1]), lon = (double)continuous.Invoke(lBounds.GetValue(__instance), new[] { posLon.GetValue(args[1]) });
            var utc = (DateTime)vmShownUtc.GetValue(vm);
            string sky = SkyLine(vmModel.GetValue(vm), lFrame.GetValue(__instance), lat, lon, utc);
            // DCM's first line under the position is the sky; the rest (wind, storm, effects, climate) stays.
            string text = body.Text ?? "";
            int end = text.IndexOf('\n');
            body.Text = end < 0 ? sky : sky + text.Substring(end);
        }
        catch (Exception ex) { Stop("the readout keeps Dynamic Campaign Mod's words", ex); }
    }

    internal static string SkyLine(object model, object frame, double lat, double lon, DateTime utc)
    {
        object sample = modelAt.Invoke(model, new[] { pointCtor.Invoke(new object[] { lat, lon }), (object)utc });
        WorldWeatherSource.SkyOf(sample, out int cloudIndex, out int wet, out bool snow, out bool fog);
        double rate = wet > 0 && Of(frame) is WeatherPictureRules.Prepared p ? p.At(lat, lon).Rate : 0;
        WeatherPictureRules.SubSolar(utc, out double sunLat, out double sunLon);
        bool day = WeatherPictureRules.SunHeight(lat, lon, sunLat, sunLon) > -0.0145;
        return WeatherPictureRules.Words(cloudIndex, wet, snow, fog, day, rate);
    }
}
