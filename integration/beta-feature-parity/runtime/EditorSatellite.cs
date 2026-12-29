using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sest.RuntimeFixes;

// MNO's world weather picture on the mission editor's globe, for a wide view
// (EditorWeatherMap.cs asks for it; the same painter as GCO's campaign map,
// WeatherPictureRules.cs). It replaces the plain blue, orange and grey areas
// the editor drew there since 1.2.12; those stay for a game or a map this
// cannot be drawn on, and for WorldWeatherMap=0.

// One hour of the example day, painted: made off the main thread.
internal sealed class EditorSatellite
{
    internal const double South = -85, North = 85, West = -180, East = 180, LatticeDeg = 0.5, FirstDeg = 0.25, FineDeg = 0.125, IceDeg = 0.25;
    internal WeatherLattice Lattice;
    internal PictureFrame Frame;
    internal byte[] Pixels;
    internal double Ms;
    private WeatherPictureRules.Prepared prepared;

    private static bool[] water;
    private static readonly object gate = new object();

    internal static EditorSatellite Make(WeatherLattice lattice, bool ice, double cell = FirstDeg)
    {
        var clock = Stopwatch.StartNew();
        var p = new WeatherPictureRules.Prepared(lattice);
        if (ice) p.Ground = Ice(lattice.Utc);
        return Paint(p, lattice, cell, clock);
    }

    // The same hour in finer detail, once the author has settled on it.
    internal bool Fine => Frame.Cell <= FineDeg;
    internal EditorSatellite Finer() => Paint(prepared, Lattice, FineDeg, Stopwatch.StartNew());

    private static EditorSatellite Paint(WeatherPictureRules.Prepared p, WeatherLattice lattice, double cell, Stopwatch clock)
    {
        var f = PictureFrame.Of(South, North, West, East, cell, true);
        return new EditorSatellite { Lattice = lattice, Frame = f, Pixels = WeatherPictureRules.Paint(p, f), Ms = clock.Elapsed.TotalMilliseconds, prepared = cell <= FineDeg ? null : p };
    }

    internal static PictureGround Ice(DateTime utc)
    {
        var f = PictureFrame.Of(South, North, West, East, IceDeg, false);
        lock (gate)
            if (water == null)
            {
                var sea = new bool[f.Width * f.Height];
                for (int y = 0; y < f.Height; y++) for (int x = 0; x < f.Width; x++) sea[y * f.Width + x] = !EditorLand.At(South + (y + 0.5) * IceDeg, West + (x + 0.5) * IceDeg);
                water = sea;
            }
        var raster = new IceRaster(South, West, IceDeg, f.Width, f.Height, utc);
        return raster.MaxPercent < CampaignIceStyle.EdgePercent ? null : new PictureGround(raster.Paint(water), f);
    }

    // The readout far out, as EditorWorldWeather.Words has it, with the rate.
    internal string Words(double lat, double lon)
    {
        var g = Lattice;
        if (!g.Cell(lat, lon, out int r, out int c, out double fy, out double fx)) return null;
        int i = (r + (fy >= 0.5 ? 1 : 0)) * g.Cols + c + (fx >= 0.5 ? 1 : 0);
        double kn = Math.Sqrt(g.U[i] * g.U[i] + g.V[i] * g.V[i]), from = SeaIceModel.PyMod(Math.Atan2(-g.U[i], -g.V[i]) * 180 / Math.PI, 360);
        int wet = (int)Math.Round(g.Wet[i]);
        WeatherPictureRules.SubSolar(g.Utc, out double sunLat, out double sunLon);
        double rate = wet == 0 ? 0 : wet == 1 ? 1 : wet == 2 ? 4 : 12;
        string sky = WeatherPictureRules.Words(Math.Min(8, (int)(g.Cloud[i] * 8)), wet, g.Snow[i] > 0.5, g.Fog[i] > 0.5, WeatherPictureRules.SunHeight(lat, lon, sunLat, sunLon) > -0.0145, rate);
        return sky + "\nwind " + MissionWeatherField.Compass(from) + " " + Math.Round(kn).ToString("0", CultureInfo.InvariantCulture) + " kn, sea state " + ((int)g.Sea[i]).ToString(CultureInfo.InvariantCulture) + (kn >= EditorWorldWeather.GaleKn ? " (gale)" : "") + "\nexample day for this date";
    }
}

// A picture laid on a map's globe: a patch of the sphere drawn by the map's own
// camera after its terrain, as Dynamic Campaign Mod lays its layers on the
// campaign globe. Everything the map draws in its window (places, units,
// symbols, names) stays above it.
internal sealed class GlobePicture : IDisposable
{
    private static PropertyInfo attached, instanceName, hasWorld, backgroundCamera, renderCamera;
    private static MethodInfo findBackground;

    private readonly Camera camera;
    private readonly Transform root;
    private readonly CommandBuffer buffer;
    private readonly Material picture, solid;
    private readonly Mesh whole;
    private Mesh patch;
    private PictureFrame box;
    private Texture2D texture;
    private bool shown;

    // Every game member by name and shape; throws where the map has no such globe
    // (the default version's editor has a flat map).
    internal static void Bind(Assembly game)
    {
        Type instance = Api.Type(game, "MapControl.MapInstance"), background = Api.Type(game, "MapControl.MapTerrainBackground"), map = Api.Type(game, "SeaPower.LiveMap.MapCamera");
        PropertyInfo P(Type t, string name, Type shape, bool isStatic = false)
        {
            var p = t.GetProperty(name, Api.All);
            if (p?.GetGetMethod(true) == null || p.GetGetMethod(true).IsStatic != isStatic || !shape.IsAssignableFrom(p.PropertyType)) throw new MissingMemberException(t.FullName, name);
            return p;
        }
        attached = P(Api.Type(game, "MapControl.MapStep"), "AttachedInstances", typeof(IEnumerable), true);
        instanceName = P(instance, "Name", typeof(string)); hasWorld = P(instance, "HasWorld", typeof(bool));
        var find = instance.GetMethod("Find", Api.All, null, Type.EmptyTypes, null);
        if (find == null || !find.IsGenericMethodDefinition || find.GetGenericArguments().Length != 1) throw new MissingMethodException(instance.FullName, "Find<T>()");
        findBackground = find.MakeGenericMethod(background);
        backgroundCamera = P(background, "Camera", map);
        renderCamera = P(map, "RenderCamera", typeof(Camera));
        if (!typeof(MonoBehaviour).IsAssignableFrom(map)) throw new MissingMemberException(map.FullName + " is no MonoBehaviour");
    }

    // The globe of the map of that name, or null while there is none.
    internal static GlobePicture On(string name)
    {
        if (attached == null) return null;
        foreach (object instance in (IEnumerable)attached.GetValue(null))
        {
            if (instance == null || !string.Equals(instanceName.GetValue(instance) as string, name, StringComparison.OrdinalIgnoreCase) || !(bool)hasWorld.GetValue(instance)) continue;
            object background = findBackground.Invoke(instance, null);
            var map = background == null ? null : backgroundCamera.GetValue(background) as MonoBehaviour;
            var camera = map == null ? null : renderCamera.GetValue(map) as Camera;
            if (camera != null && map.transform.parent != null) return new GlobePicture(camera, map.transform.parent);
        }
        return null;
    }

    private GlobePicture(Camera camera, Transform root)
    {
        this.camera = camera; this.root = root;
        Shader textured = Shader.Find("Unlit/Transparent"), coloured = Shader.Find("Hidden/Internal-Colored");
        if (textured == null || coloured == null) throw new InvalidOperationException("the game has no Unlit/Transparent or Hidden/Internal-Colored shader");
        picture = new Material(textured) { name = "SEST globe picture", hideFlags = HideFlags.HideAndDontSave };
        // Blending a see-through picture thins the map's own image where it lies; this makes it solid again.
        solid = new Material(coloured) { name = "SEST globe solid", hideFlags = HideFlags.HideAndDontSave };
        solid.SetInt("_SrcBlend", (int)BlendMode.One); solid.SetInt("_DstBlend", (int)BlendMode.One);
        solid.SetInt("_Cull", (int)CullMode.Back); solid.SetInt("_ZWrite", 0); solid.SetInt("_ZTest", (int)CompareFunction.Always);
        solid.SetColor("_Color", new Color(0, 0, 0, 1));
        whole = Make(-90, 90, -180, 180, 3);
        buffer = new CommandBuffer { name = "SEST globe picture" };
        camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque, buffer);
    }

    internal bool Alive => camera != null && root != null;

    private static Mesh Make(double south, double north, double west, double east, double step)
    {
        WeatherPictureRules.GlobePatch(south, north, west, east, step, out float[] xyz, out float[] uv, out int[] triangles);
        int n = xyz.Length / 3;
        var at = new Vector3[n]; var on = new Vector2[n]; var white = new Color32[n];
        for (int i = 0; i < n; i++) { at[i] = new Vector3(xyz[i * 3], xyz[i * 3 + 1], xyz[i * 3 + 2]); on[i] = new Vector2(uv[i * 2], uv[i * 2 + 1]); white[i] = new Color32(255, 255, 255, 255); }
        var mesh = new Mesh { name = "SEST globe patch", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
        mesh.vertices = at; mesh.uv = on; mesh.colors32 = white; mesh.triangles = triangles;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.2f);
        mesh.UploadMeshData(true);
        return mesh;
    }

    // Takes the pixels to the graphics card and shows them.
    internal double Put(PictureFrame f, byte[] pixels)
    {
        var clock = Stopwatch.StartNew();
        if (texture != null && (texture.width != f.Width || texture.height != f.Height)) { UnityEngine.Object.Destroy(texture); texture = null; }
        if (texture == null) texture = new Texture2D(f.Width, f.Height, TextureFormat.RGBA32, false) { name = "SEST world weather", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        texture.LoadRawTextureData(pixels);
        texture.Apply(false);
        if (patch == null || box.South != f.South || box.West != f.West || box.Cell != f.Cell || box.Width != f.Width || box.Height != f.Height)
        {
            if (patch != null) UnityEngine.Object.Destroy(patch);
            patch = Make(f.South, f.South + f.Height * f.Cell, f.West, f.West + f.Width * f.Cell, 2);
            box = f;
        }
        picture.mainTexture = texture;
        Record();
        return clock.Elapsed.TotalMilliseconds;
    }

    internal void Show(bool on) { if (on != shown) { shown = on; Record(); } }

    private void Record()
    {
        buffer.Clear();
        if (!shown || texture == null || patch == null) return;
        var where = root.localToWorldMatrix;
        buffer.ClearRenderTarget(true, false, Color.clear);     // depth only: the terrain has height, the patch has none
        buffer.DrawMesh(patch, where, picture, 0, 0);
        buffer.DrawMesh(whole, where, solid, 0, 0);
    }

    public void Dispose()
    {
        if (camera != null) camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque, buffer);
        buffer.Release();
        foreach (var o in new UnityEngine.Object[] { texture, patch, whole, picture, solid }) if (o != null) UnityEngine.Object.Destroy(o);
        texture = null; patch = null;
    }
}
