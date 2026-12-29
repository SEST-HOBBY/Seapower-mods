using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Sest.RuntimeFixes;

// R.A.T.S. Topographic Map on the planning maps (TopoCampaignMap=1 in
// [Runtime], default on; owner, 19 Dec 2026: "have the topo map overlay stay
// consistent within the campaign's task force planner and gameplay modes").
//
// Why it differed: Topographic Map (Workshop 3826122523, 1.8.1) draws only
// while R.A.T.S. Rigging's mission session runs (Rigging's postfix on
// SeapowerUI.ViewModels.MainGameViewModel.OnStart starts it, its postfix on
// SeaPower.GameMain.OnDestroy ends it; TopoHost.MapRendered returns at once
// outside it) and in the mission editor. The maps where forces are planned
// are other map instances outside any battle: the game's campaign screen
// with its Task Force mode (MNO's campaigns), Dynamic Campaign Mod's campaign
// globe (GCO), the game's dynamic campaign map and the Instant Action setup
// (TopoCampaignRules.PlanningMaps). There the map showed the plain terrain,
// then the battle map the topographic colours, look, legend and readout.
//
// What this does: while one of those maps is up (attached, its world built,
// its map camera drawing; MapControl.MapStep.AttachedInstances) and no battle
// is loaded, it starts Topographic Map's own mission session for it through
// Rigging (RigMission.RaiseStarted on the RigMod whose RigInfo.Guid is
// dev.sewerlabs.seapowertopo; no other R.A.T.S. mod is told), and ends it
// (RaiseEnded) when the map goes, 1.5 s after it stops drawing, or before a
// battle starts (prefix on MainGameViewModel.OnStart, so the battle's own
// session starts clean). Topographic Map then runs exactly its battle code
// on that map: the same Layers-menu layer and on/off (its "Visible" setting,
// toggle key), the same look for the map's day or night theme (look key and
// menu), its menu button (top left where the map has no title bar), legend
// and cursor height. Pre-drawing needs the battle's task forces, so planning
// maps draw the view only, as a battle does before its pre-draw is ready.
// A session the game started (a battle) is never ended here: Topographic
// Map's own Started/Ended events, which this subscribes to, tell which
// session is whose (TopoCampaignRules.Next).
//
// Drawing order: Topographic Map draws its colours in the transparent pass,
// over anything the map camera draws after its terrain. Dynamic Campaign Mod
// shades its campaign globe there (fog of war beyond the theatre, side tint,
// weather, fleet areas, theatre frame), so on a map whose camera has
// command buffers at CameraEvent.AfterForwardOpaque, Topographic Map's own
// objects under the map ("SeaPowerTopo <name>", layer 19) get the last
// opaque queue (TopoCampaignRules.UnderOverlaysQueue): after the terrain,
// under that shading. Their materials get their own queue back when the
// session ends, so battles draw exactly as Topographic Map ships.
//
// The mission editor (owner, 23 Dec 2026: "It's glitchy when zoomed out on
// the globe. In mission editor"). Since 0.9.3-261216 the editor's map is a
// globe too (MapInstance "Editor"), and Topographic Map 1.8.1 still draws
// the editor with its code for a flat map: one picture over the rectangle
// between two corners of the view, which a wide view of a globe does not
// have (TopoCampaignRules.EditorMap). So the editor's globe is treated like
// a planning map: the session starts on it, Topographic Map's own start of a
// session takes its flat picture away (TopoHost.OnMissionReady, as it does
// when a test mission starts from the editor), and its battle code draws the
// globe as everywhere else. Only while Topographic Map's host keeps a flat
// editor target (an instance field of its type FlatMapRef); a later version
// that draws the editor's globe another way is left to do so, with one line
// in the log. A test mission started from the editor is a battle like any
// other; back in the editor the session starts again.
//
// Nothing of Topographic Map, Rigging or Dynamic Campaign Mod is replaced or
// patched; their files stay as they ship. Every game, Rigging and Topographic
// Map member is found by name and shape; anything missing leaves this off
// with one log line, and Topographic Map keeps drawing in battles.
public sealed class TopoCampaignMapDriver : MonoBehaviour
{
    private void Update() { TopoCampaignMap.Tick(); }
}

internal static class TopoCampaignMap
{
    internal const string HarmonyId = "io.github.sest-hobby.topo-campaign-map";
    internal const string TopoGuid = "dev.sewerlabs.seapowertopo";
    internal const string QuadPrefix = "SeaPowerTopo ";
    // Topographic Map looks for the editor's map once a second; checking more
    // often than that keeps its flat picture from showing first.
    private const float CheckEvery = 0.25f, BindEvery = 5f, GoneAfter = 1.5f;
    private const int LoggedSessions = 12;

    // The game.
    private static PropertyInfo attached, instanceName, hasWorld, backgroundCamera, renderCamera, cameraRendering;
    private static MethodInfo findBackground;
    internal static MethodInfo BattleStart;

    // Rigging, for Topographic Map's RigMod.
    private static object topoMission, topoMod;
    private static MethodInfo raiseStarted, raiseEnded;
    private static PropertyInfo modHost, modQuitting;
    private static bool topoAbsent;

    private static bool installed, stopped, ours, game, raising, waitLogged;
    // Topographic Map's own editor drawing: not looked at yet, flat (the
    // editor's globe is ours to start a session on) or something else.
    private static bool editorKnown, editorFlat;
    private static string plannerName;
    private static float nextCheck, nextBind, lastSeen;
    private static int sessionsLogged;
    private static readonly List<Material> lowered = new List<Material>();

    internal static bool Ours => ours;
    internal static bool GameSession => game;

    internal static void Start(Assembly gameAssembly, bool enabled)
    {
        if (!enabled)
        {
            Api.Log("topo on planning maps off (TopoCampaignMap=0): R.A.T.S. Topographic Map draws in battles only");
            return;
        }
        try
        {
            BindGame(gameAssembly);
            Api.Hooks(BattleStart, typeof(TopoCampaignMap), "BattleStarting", null, HarmonyId);
            var host = new GameObject("SEST TopoCampaignMap");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<TopoCampaignMapDriver>();
            installed = true;
            Api.Log("topo on planning maps installed: R.A.T.S. Topographic Map also on the campaign Task Force map, "
                + "Dynamic Campaign Mod's campaign map, the Instant Action setup and the mission editor's globe, as in battle");
        }
        catch (Exception error)
        {
            Api.LogFailure("topo on planning maps not installed; R.A.T.S. Topographic Map draws in battles only", error);
        }
    }

    // Every game member, by name and shape; throws on the first one missing.
    internal static void BindGame(Assembly gameAssembly)
    {
        Type step = Api.Type(gameAssembly, "MapControl.MapStep");
        Type instance = Api.Type(gameAssembly, "MapControl.MapInstance");
        Type background = Api.Type(gameAssembly, "MapControl.MapTerrainBackground");
        Type camera = Api.Type(gameAssembly, "SeaPower.LiveMap.MapCamera");
        Type main = Api.Type(gameAssembly, "SeapowerUI.ViewModels.MainGameViewModel");
        attached = Property(step, "AttachedInstances", typeof(IEnumerable), true);
        instanceName = Property(instance, "Name", typeof(string), false);
        hasWorld = Property(instance, "HasWorld", typeof(bool), false);
        MethodInfo find = instance.GetMethod("Find", Api.All, null, Type.EmptyTypes, null);
        if (find == null || !find.IsGenericMethodDefinition || find.GetGenericArguments().Length != 1)
            throw new MissingMethodException(instance.FullName, "Find<T>()");
        findBackground = find.MakeGenericMethod(background);
        backgroundCamera = Property(background, "Camera", camera, false);
        if (!typeof(MonoBehaviour).IsAssignableFrom(camera)) throw new MissingMemberException(camera.FullName + " is no MonoBehaviour");
        renderCamera = Property(camera, "RenderCamera", typeof(Camera), false);
        cameraRendering = Property(camera, "Rendering", typeof(bool), false);
        BattleStart = Api.Method(main, "OnStart", typeof(void));
        if (BattleStart.IsStatic) throw new MissingMethodException(main.FullName, "OnStart (instance)");
    }

    private static PropertyInfo Property(Type type, string name, Type shape, bool isStatic)
    {
        PropertyInfo property = type.GetProperty(name, Api.All);
        MethodInfo getter = property?.GetGetMethod(true);
        if (getter == null || getter.IsStatic != isStatic || !shape.IsAssignableFrom(property.PropertyType))
            throw new MissingMemberException(type.FullName, name);
        return property;
    }

    // Finds Topographic Map's RigMod in every loaded Rigging copy and binds
    // its mission session. False when Topographic Map is not loaded or not
    // running (unticked in the Mod Manager, disabled in its config).
    internal static bool BindTopo(out string why)
    {
        why = null;
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type rigMod;
            try { rigMod = assembly.GetType("Rats.Rigging.RigMod", false); }
            catch { continue; }
            if (rigMod == null) continue;
            IEnumerable mods = rigMod.GetProperty("Mods", Api.All)?.GetValue(null) as IEnumerable
                ?? rigMod.GetField("All", Api.All)?.GetValue(null) as IEnumerable;
            PropertyInfo info = rigMod.GetProperty("Info", Api.All);
            PropertyInfo mission = rigMod.GetProperty("Mission", Api.All);
            PropertyInfo host = rigMod.GetProperty("Host", Api.All);
            PropertyInfo quitting = rigMod.GetProperty("Quitting", Api.All);
            if (mods == null || info == null || mission == null || host == null || quitting == null || quitting.PropertyType != typeof(bool))
            {
                why = "R.A.T.S. Rigging " + assembly.GetName().Version + " has no RigMod.Mods/Info/Mission/Host/Quitting";
                continue;
            }
            foreach (object mod in mods)
            {
                object modInfo = mod == null ? null : info.GetValue(mod);
                string guid = modInfo?.GetType().GetProperty("Guid", Api.All)?.GetValue(modInfo) as string;
                if (guid != TopoGuid) continue;
                object session = mission.GetValue(mod);
                Type sessionType = session?.GetType();
                MethodInfo started = sessionType?.GetMethod("RaiseStarted", Api.All, null, Type.EmptyTypes, null);
                MethodInfo ended = sessionType?.GetMethod("RaiseEnded", Api.All, null, Type.EmptyTypes, null);
                EventInfo onStarted = sessionType?.GetEvent("Started", Api.All);
                EventInfo onEnded = sessionType?.GetEvent("Ended", Api.All);
                if (started == null || ended == null || started.IsStatic || ended.IsStatic
                    || onStarted?.EventHandlerType != typeof(Action) || onEnded?.EventHandlerType != typeof(Action))
                {
                    why = "R.A.T.S. Rigging's mission session changed (RigMission.RaiseStarted/RaiseEnded, Started/Ended)";
                    return false;
                }
                onStarted.GetAddMethod(true).Invoke(session, new object[] { (Action)TopoStarted });
                onEnded.GetAddMethod(true).Invoke(session, new object[] { (Action)TopoEnded });
                topoMod = mod; topoMission = session; raiseStarted = started; raiseEnded = ended; modHost = host; modQuitting = quitting;
                return true;
            }
        }
        why = why ?? "R.A.T.S. Topographic Map is not loaded";
        return false;
    }

    internal static void Tick()
    {
        if (!installed || stopped) return;
        float now = Time.unscaledTime;
        if (now < nextCheck) return;
        nextCheck = now + CheckEvery;
        try
        {
            object planner = FindPlanner(out string name, out Camera camera, out Transform root);
            if (topoMod == null)
            {
                if (planner == null || topoAbsent || now < nextBind) return;
                nextBind = now + BindEvery;
                if (!BindTopo(out string why))
                {
                    topoAbsent = why != null && why.StartsWith("R.A.T.S. Rigging's");
                    if (!waitLogged) Api.Log("topo on planning maps " + (topoAbsent ? "off: " : "waiting: ") + why);
                    waitLogged = true;
                    return;
                }
                Api.Log("topo on planning maps bound to R.A.T.S. Topographic Map's mission session");
            }
            if ((bool)modQuitting.GetValue(topoMod)) return;
            object host = modHost.GetValue(topoMod);
            if (host == null)
            {
                if (ours) { ours = false; Restore(); }
                return;
            }
            if (!editorKnown)
            {
                editorKnown = true;
                editorFlat = DrawsEditorFlat(host.GetType());
                if (!editorFlat)
                    Api.Log("topo on planning maps: this R.A.T.S. Topographic Map has no flat drawing for the mission editor ("
                        + TopoCampaignRules.FlatEditorTarget + "), so the editor's map is left to it");
            }
            if (planner != null && !editorFlat && TopoCampaignRules.IsEditorMap(name)) planner = null;
            if (planner != null) lastSeen = now;
            bool planning = planner != null || (ours && now - lastSeen < GoneAfter);
            bool battle = BattleLoaded();
            switch (TopoCampaignRules.Next(ours, game, planning, battle))
            {
                case TopoCampaignRules.Step.Start:
                    StartSession(name);
                    break;
                case TopoCampaignRules.Step.End:
                    EndSession(battle ? "a battle is loading" : "the map closed");
                    break;
                case TopoCampaignRules.Step.Release:
                    ours = false;
                    Restore();
                    break;
            }
            if (ours && planner != null) Order(camera, root);
        }
        catch (Exception error)
        {
            stopped = true;
            Api.LogFailure("topo on planning maps stopped; R.A.T.S. Topographic Map draws in battles only", error);
            try { if (ours) EndSession("stopped"); } catch { }
        }
    }

    private static object FindPlanner(out string name, out Camera camera, out Transform root)
    {
        name = null; camera = null; root = null;
        if (!(attached.GetValue(null) is IEnumerable list)) return null;
        foreach (object instance in list)
        {
            if (instance == null) continue;
            string n = instanceName.GetValue(instance) as string;
            if (!TopoCampaignRules.IsSessionMap(n, !editorKnown || editorFlat) || !(bool)hasWorld.GetValue(instance)) continue;
            object background = findBackground.Invoke(instance, null);
            MonoBehaviour mapCamera = background == null ? null : backgroundCamera.GetValue(background) as MonoBehaviour;
            if (mapCamera == null || !(bool)cameraRendering.GetValue(mapCamera)) continue;
            name = n;
            camera = renderCamera.GetValue(mapCamera) as Camera;
            root = mapCamera.transform.parent;
            return instance;
        }
        return null;
    }

    // What Topographic Map's host (TopoHost) keeps for the editor, read from
    // the types of its instance fields (TopoCampaignRules.TakesEditor).
    internal static bool DrawsEditorFlat(Type hostType)
    {
        var names = new List<string>();
        for (Type type = hostType; type != null && type != typeof(object); type = type.BaseType)
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                names.Add(field.FieldType.Name);
        return TopoCampaignRules.TakesEditor(names);
    }

    // The game's own test for a battle (LinearCampaignMap.CampaignViewActive).
    private static bool BattleLoaded()
    {
        try { return SceneManager.GetSceneByBuildIndex(2).isLoaded; }
        catch { return false; }
    }

    // Topographic Map's own objects under this map: after the terrain, under
    // what the map camera draws after it (Dynamic Campaign Mod's shading).
    private static void Order(Camera camera, Transform root)
    {
        if (camera == null || root == null) return;
        int queue = TopoCampaignRules.QueueFor(camera.GetCommandBuffers(CameraEvent.AfterForwardOpaque).Length);
        if (queue < 0) { Restore(); return; }
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (!child.name.StartsWith(QuadPrefix, StringComparison.Ordinal)) continue;
            MeshRenderer renderer = child.GetComponent<MeshRenderer>();
            Material material = renderer == null ? null : renderer.sharedMaterial;
            if (material == null || material.renderQueue == queue) continue;
            material.renderQueue = queue;
            if (!lowered.Contains(material)) lowered.Add(material);
        }
    }

    // Topographic Map reuses its materials in the next battle: give them
    // their shader's queue back.
    private static void Restore()
    {
        foreach (Material material in lowered)
            if (material != null) material.renderQueue = -1;
        lowered.Clear();
    }

    internal static void StartSession(string name)
    {
        Raise(raiseStarted);
        ours = true;
        game = false;
        plannerName = name;
        if (sessionsLogged++ < LoggedSessions)
            Api.Log("R.A.T.S. Topographic Map on the " + name + " map: its layer, look, menu, legend and cursor height as in battle");
    }

    internal static void EndSession(string why)
    {
        Restore();
        Raise(raiseEnded);
        ours = false;
        if (sessionsLogged++ < LoggedSessions)
            Api.Log("R.A.T.S. Topographic Map off the " + plannerName + " map (" + why + ")");
    }

    private static void Raise(MethodInfo which)
    {
        raising = true;
        try { which.Invoke(topoMission, null); }
        finally { raising = false; }
    }

    // A session the game raised (a battle) or ended; ours are ignored here.
    private static void TopoStarted()
    {
        if (raising) return;
        game = true;
    }

    private static void TopoEnded()
    {
        if (raising) return;
        game = false;
        if (ours) { ours = false; Restore(); }
    }

    // Prefix on MainGameViewModel.OnStart, before Rigging's postfix starts
    // the battle's session: ours ends first.
    private static void BattleStarting()
    {
        try
        {
            if (ours && topoMission != null) EndSession("a battle is starting");
        }
        catch (Exception error)
        {
            Api.LogFailure("topo on planning maps: ending the planning session failed", error);
        }
    }
}
