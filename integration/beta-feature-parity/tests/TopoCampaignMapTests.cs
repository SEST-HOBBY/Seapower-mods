using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;
using UnityEngine.Rendering;

// Topographic Map on the planning maps (TopoCampaignMap.cs): the rules
// (TopoCampaignRules), then the premises and bindings on the real images:
// the game (the planning maps' MapInstance names, MapStep.AttachedInstances,
// MapInstance.Name/HasWorld/Find<T>, MapTerrainBackground.Camera,
// MapCamera.RenderCamera/Rendering, MainGameViewModel.OnStart, the globe's
// terrain at BeforeForwardOpaque), R.A.T.S. Topographic Map 1.8.1 (its guid,
// its battle-only gate, its "SeaPowerTopo " objects on layer 19 with
// Sprites/Default), Dynamic Campaign Mod (its "DCM campaign" globe and its
// shading at AfterForwardOpaque), and R.A.T.S. Rigging 1.0.1 (a RigMod with
// Topographic Map's guid made through Rigging's public RigMod.Create, bound by
// BindTopo; planning sessions started and ended through Rigging's own
// RaiseStarted/RaiseEnded, a battle's session told apart and never ended).
// Args: flat references, candidate SEST.RuntimeFixes.dll, Topographic Map's
// Workshop folder (SeaPowerTopo.dll + SeaPowerRigging.dll), DynamicCampaignMod.dll.
// No Unity: what the planning maps look like is the PC test's.
static class TopoCampaignMapTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        string topoFolder = Path.GetFullPath(args[2]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string name = new AssemblyName(e.Name).Name + ".dll";
            foreach (string dir in new[] { refs, topoFolder })
            {
                string p = Path.Combine(dir, name);
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        GamePremises(Path.Combine(refs, "Seapower-Scripts.dll"));
        GameBinding(rt, game);
        TopoPremises(Path.Combine(topoFolder, "SeaPowerTopo.dll"));
        DcmPremises(Path.GetFullPath(args[3]));
        Sessions(rt, Path.Combine(topoFolder, "SeaPowerRigging.dll"));
        Console.WriteLine("Topo on planning maps: " + checks + " checks passed (rules; game " + Sha(game.Location).Substring(0, 8)
            + " map names, members and draw order; Topographic Map " + Sha(Path.Combine(topoFolder, "SeaPowerTopo.dll")).Substring(0, 8)
            + "; DCM " + Sha(args[3]).Substring(0, 8) + "; Rigging " + Sha(Path.Combine(topoFolder, "SeaPowerRigging.dll")).Substring(0, 8)
            + " sessions); no Unity, no PC gameplay claim.");
    }

    static string Sha(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static void Rules()
    {
        foreach (string n in new[] { "LinearCampaign", "DCM campaign", "DynamicCampaign", "InstantAction", "dcm campaign", " LinearCampaign " })
            Check(TopoCampaignRules.IsPlanningMap(n), "planning map: " + n);
        foreach (string n in new[] { "Main", "Display2", "Briefing", "EditorBriefing", "Editor", "GlobeTest", "", null })
            Check(!TopoCampaignRules.IsPlanningMap(n), "not a planning map: " + (n ?? "null"));
        var S = TopoCampaignRules.Step.Start; var E = TopoCampaignRules.Step.End; var R = TopoCampaignRules.Step.Release; var N = TopoCampaignRules.Step.None;
        // (ours, game, planning, battle) -> step, every combination.
        var table = new (bool, bool, bool, bool, TopoCampaignRules.Step, string)[]
        {
            (false, false, false, false, N, "nothing up"),
            (false, false, true, false, S, "a planning map up, no battle: start"),
            (false, false, true, true, N, "planning map still built while a battle loads: wait"),
            (false, false, false, true, N, "a battle loading, no planning map"),
            (true, false, true, false, N, "ours running on its map"),
            (true, false, false, false, E, "our map closed: end"),
            (true, false, true, true, E, "a battle loads under our session: end"),
            (true, false, false, true, E, "map gone and battle loading: end"),
            (false, true, false, false, N, "the game's battle session"),
            (false, true, true, false, N, "planning map built during a battle: the battle's session stays"),
            (false, true, true, true, N, "battle with a planning map still built"),
            (false, true, false, true, N, "battle"),
            (true, true, true, false, R, "the game took over: forget ours, never end the game's"),
            (true, true, false, false, R, "the game took over, map gone"),
            (true, true, true, true, R, "the game took over in a battle"),
            (true, true, false, true, R, "the game took over, battle, map gone"),
        };
        foreach (var (ours, gameSession, planning, battle, want, why) in table)
            Check(TopoCampaignRules.Next(ours, gameSession, planning, battle) == want, why);
        Check(TopoCampaignRules.QueueFor(0) == -1, "no drawing after the terrain: Topographic Map's own queue");
        Check(TopoCampaignRules.QueueFor(3) == TopoCampaignRules.UnderOverlaysQueue, "drawing after the terrain: under it");
        Check(TopoCampaignRules.UnderOverlaysQueue <= 2500 && TopoCampaignRules.UnderOverlaysQueue > 2000, "an opaque-pass queue (Unity draws 2001..2500 in the forward opaque pass, after BeforeForwardOpaque)");
    }

    static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> types)
    {
        foreach (var t in types) { yield return t; foreach (var n in Types(t.NestedTypes)) yield return n; }
    }

    static bool Loads(MethodDefinition m, string text) => m.HasBody && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == text);

    static int? IntBefore(Instruction call)
    {
        for (var i = call.Previous; i != null; i = i.Previous)
        {
            if (i.OpCode == OpCodes.Ldc_I4_S || i.OpCode == OpCodes.Ldc_I4) return Convert.ToInt32(i.Operand);
            string op = i.OpCode.Name;
            if (op.StartsWith("ldc.i4.") && op.Length == 8 && char.IsDigit(op[7])) return op[7] - '0';
            if (i.OpCode.FlowControl == FlowControl.Call) return null;
        }
        return null;
    }

    static void GamePremises(string path)
    {
        using var module = ModuleDefinition.ReadModule(path);
        var types = Types(module.Types).ToList();
        // Each planning map's instance name, where the game builds that map.
        foreach (var (type, name) in new[] { ("SeapowerUI.ViewModels.LinearCampaignMap", "LinearCampaign"), ("SeapowerUI.ViewModels.CampaignMapViewModel", "DynamicCampaign"),
            ("SeapowerUI.ViewModels.InstantActionMap", "InstantAction") })
        {
            var t = types.Single(x => x.FullName == type);
            Check(t.Methods.Where(m => m.IsConstructor && !m.IsStatic).Any(m => Loads(m, name)), type + " names its MapInstance " + name);
            Check(TopoCampaignRules.IsPlanningMap(name), name + " is in PlanningMaps");
        }
        // The battle's maps are not planning maps.
        var main = types.Single(x => x.FullName == "SeapowerUI.ViewModels.MainGameViewModel");
        foreach (string battleMap in new[] { "Main", "Display2" })
        {
            Check(main.Methods.Any(m => Loads(m, battleMap)), "the battle builds a SceneMapViewModel named " + battleMap);
            Check(!TopoCampaignRules.IsPlanningMap(battleMap), battleMap + " is Topographic Map's own battle session, not a planning map");
        }
        // The globe's terrain is drawn BeforeForwardOpaque, so a queue in the
        // opaque pass still lies over it.
        var mapCamera = types.Single(x => x.FullName == "SeaPower.LiveMap.MapCamera");
        var adds = mapCamera.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
            .Where(i => i.OpCode.FlowControl == FlowControl.Call && i.Operand is MethodReference r && r.Name == "AddCommandBuffer").ToList();
        Check(adds.Count >= 1 && adds.All(i => IntBefore(i) == (int)CameraEvent.BeforeForwardOpaque),
            "MapCamera adds its globe and background buffers at BeforeForwardOpaque (" + string.Join(",", adds.Select(i => IntBefore(i)?.ToString() ?? "?")) + ")");
        // The game's test for a battle, which BattleLoaded uses.
        var linear = types.Single(x => x.FullName == "SeapowerUI.ViewModels.LinearCampaignMap");
        Check(linear.Methods.Concat(linear.NestedTypes.SelectMany(n => n.Methods)).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
            .Any(i => i.OpCode.FlowControl == FlowControl.Call && i.Operand is MethodReference r && r.Name == "GetSceneByBuildIndex" && IntBefore(i) == 2),
            "the game hides its campaign map while scene 2 (the battle) is loaded");
    }

    static void GameBinding(Assembly rt, Assembly game)
    {
        var feature = rt.GetType("Sest.RuntimeFixes.TopoCampaignMap", true);
        feature.GetMethod("BindGame", All).Invoke(null, new object[] { game });
        var battleStart = (MethodInfo)feature.GetField("BattleStart", All).GetValue(null);
        Check(battleStart.DeclaringType.FullName == "SeapowerUI.ViewModels.MainGameViewModel" && battleStart.Name == "OnStart" && battleStart.GetParameters().Length == 0,
            "the prefix goes on MainGameViewModel.OnStart(), the method Rigging starts the battle's session after");
        foreach (string f in new[] { "attached", "instanceName", "hasWorld", "backgroundCamera", "renderCamera", "cameraRendering" })
            Check(feature.GetField(f, All).GetValue(null) != null, "bound: " + f);
        var find = (MethodInfo)feature.GetField("findBackground", All).GetValue(null);
        Check(find.IsGenericMethod && find.GetGenericArguments()[0].FullName == "MapControl.MapTerrainBackground", "Find<MapTerrainBackground>()");
        var prefix = feature.GetMethod("BattleStarting", All);
        Check(prefix != null && prefix.IsStatic && prefix.GetParameters().Length == 0 && prefix.ReturnType == typeof(void), "the prefix takes nothing and never skips the game's method");
        // Off: nothing bound or hooked, one line.
        var start = feature.GetMethod("Start", All);
        start.Invoke(null, new object[] { game, false });
        Check(!(bool)feature.GetField("installed", All).GetValue(null), "TopoCampaignMap=0 installs nothing");
    }

    static void TopoPremises(string path)
    {
        using var module = ModuleDefinition.ReadModule(path);
        var types = Types(module.Types).ToList();
        var plugin = types.Single(t => t.FullName == "SeaPowerTopo.Plugin");
        Check((string)plugin.Fields.Single(f => f.Name == "Guid").Constant == "dev.sewerlabs.seapowertopo", "Topographic Map's guid is the one BindTopo looks for");
        var host = types.Single(t => t.FullName == "SeaPowerTopo.TopoHost");
        Check(host.BaseType.FullName == "Rats.Rigging.RigHost", "Topographic Map's host is a Rigging host (mission session through RigMission)");
        var gate = host.Fields.Single(f => f.Name == "missionActive");
        var rendered = host.Methods.Single(m => m.Name == "MapRendered");
        Check(rendered.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldfld && ((FieldReference)i.Operand).Name == gate.Name),
            "the gap: Topographic Map draws on a rendered map only while its mission session runs");
        var ready = host.Methods.Single(m => m.Name == "OnMissionReady");
        Check(ready.Body.Instructions.Any(i => i.OpCode == OpCodes.Stfld && ((FieldReference)i.Operand).Name == gate.Name), "its session start opens that gate");
        var renderer = types.Single(t => t.FullName == "SeaPowerTopo.Render.OverlayRenderer");
        var quad = renderer.Methods.Single(m => m.Name == "EnsureQuad");
        Check(Loads(quad, "SeaPowerTopo "), "its map objects are named \"SeaPowerTopo <name>\" (TopoCampaignMap.QuadPrefix)");
        Check(Loads(quad, "Sprites/Default"), "drawn with Sprites/Default (transparent queue 3000 unless lowered)");
        Check(quad.Body.Instructions.Any(i => i.OpCode.FlowControl == FlowControl.Call && i.Operand is MethodReference r && r.Name == "set_layer" && IntBefore(i) == 19),
            "on the map layer 19, under the map's MapScene");
        Check(quad.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "get_Scene" && r.DeclaringType.Name == "MapSceneRef"),
            "parented to the map's MapScene, which sits on the map root beside the map camera");
        Check(!renderer.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Any(i => i.Operand is MethodReference r && r.Name == "set_renderQueue"),
            "Topographic Map never sets a queue itself, so -1 restores exactly its own");
    }

    static void DcmPremises(string path)
    {
        using var module = ModuleDefinition.ReadModule(path);
        var types = Types(module.Types).ToList();
        var globe = types.Single(t => t.FullName == "DynamicCampaignMod.UI.Map.GlobeMap");
        Check(globe.Methods.Any(m => Loads(m, "DCM campaign")), "DCM names its campaign globe \"DCM campaign\"");
        var drape = types.Single(t => t.FullName == "DynamicCampaignMod.UI.Map.GlobeDrape");
        var evt = drape.Methods.Single(m => m.Name == "get_Event");
        Check(evt.Body.Instructions.Any(i => (i.OpCode == OpCodes.Ldc_I4_S || i.OpCode == OpCodes.Ldc_I4) && Convert.ToInt32(i.Operand) == (int)CameraEvent.AfterForwardOpaque),
            "DCM shades its globe at CameraEvent.AfterForwardOpaque (" + (int)CameraEvent.AfterForwardOpaque + ")");
        Check(drape.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Any(i => i.Operand is MethodReference r && r.Name == "AddCommandBuffer"),
            "as a command buffer on the map camera (counted by GetCommandBuffers)");
    }

    static void Sessions(Assembly rt, string riggingPath)
    {
        var rigging = Assembly.LoadFrom(riggingPath);
        var feature = rt.GetType("Sest.RuntimeFixes.TopoCampaignMap", true);
        object[] outArgs = { null };
        var bind = feature.GetMethod("BindTopo", All);
        Check(!(bool)bind.Invoke(null, outArgs) && ((string)outArgs[0]).Contains("not loaded"), "no RigMod with Topographic Map's guid: not bound (" + outArgs[0] + ")");
        var rigModType = rigging.GetType("Rats.Rigging.RigMod", true);
        var infoType = rigging.GetType("Rats.Rigging.RigInfo", true);
        var info = Activator.CreateInstance(infoType, "dev.sewerlabs.seapowertopo", "R.A.T.S. Topographic Map", "1.8.1", "SeaPowerTopoTest", typeof(TopoCampaignMapTests).Assembly);
        var other = Activator.CreateInstance(infoType, "dev.sewerlabs.seapowerpopout", "R.A.T.S. Pop-Out Windows", "2.0.1", "PopOutTest", typeof(TopoCampaignMapTests).Assembly);
        var otherMod = rigModType.GetMethod("Create").Invoke(null, new[] { other });
        var mod = rigModType.GetMethod("Create").Invoke(null, new[] { info });
        Check((bool)bind.Invoke(null, outArgs), "bound to Topographic Map's RigMod through Rigging's mod list: " + outArgs[0]);
        Check(feature.GetField("topoMod", All).GetValue(null) == mod, "the RigMod with Topographic Map's guid, not another R.A.T.S. mod's");
        var mission = rigModType.GetProperty("Mission").GetValue(mod);
        int started = 0, ended = 0, otherStarted = 0;
        mission.GetType().GetEvent("Started").AddEventHandler(mission, (Action)(() => started++));
        mission.GetType().GetEvent("Ended").AddEventHandler(mission, (Action)(() => ended++));
        var otherMission = rigModType.GetProperty("Mission").GetValue(otherMod);
        otherMission.GetType().GetEvent("Started").AddEventHandler(otherMission, (Action)(() => otherStarted++));
        bool Ours() => (bool)feature.GetProperty("Ours", All).GetValue(null);
        bool Game() => (bool)feature.GetProperty("GameSession", All).GetValue(null);
        void Call(string name, params object[] a) => feature.GetMethod(name, All).Invoke(null, a);
        var raiseStarted = mission.GetType().GetMethod("RaiseStarted", All);
        var raiseEnded = mission.GetType().GetMethod("RaiseEnded", All);

        // Campaign map opens: Topographic Map's host gets its session start.
        Call("StartSession", "LinearCampaign");
        Check(started == 1 && Ours() && !Game() && otherStarted == 0, "planning session started for Topographic Map only (" + started + "/" + otherStarted + ")");
        // Battle starts: the prefix ends ours first, then Rigging starts the battle's.
        Call("BattleStarting");
        Check(ended == 1 && !Ours(), "the battle's OnStart prefix ends the planning session first");
        raiseStarted.Invoke(mission, null);
        Check(started == 2 && Game() && !Ours(), "the battle's own session is seen as the game's");
        Check(TopoCampaignRules.Next(Ours(), Game(), true, true) == TopoCampaignRules.Step.None, "during the battle nothing is started or ended");
        Call("BattleStarting");
        Check(ended == 1, "the prefix never ends a session it did not start");
        // Battle ends (GameMain.OnDestroy): back on the campaign map, ours again.
        raiseEnded.Invoke(mission, null);
        Check(ended == 2 && !Game() && !Ours(), "the battle's session end is seen");
        Check(TopoCampaignRules.Next(Ours(), Game(), true, false) == TopoCampaignRules.Step.Start, "the campaign map back: start");
        Call("StartSession", "DCM campaign");
        Check(started == 3 && Ours(), "planning session on DCM's campaign map");
        // A battle whose start the prefix missed: the game takes over, ours is released, never ended.
        raiseStarted.Invoke(mission, null);
        Check(started == 4 && Game(), "game's session seen");
        Check(TopoCampaignRules.Next(Ours(), Game(), false, true) == TopoCampaignRules.Step.Release, "release, not end");
        raiseEnded.Invoke(mission, null);
        Check(!Ours() && !Game() && ended == 3, "the game's end also ends what was ours");
        // Map closes: ours ends through Rigging.
        Call("StartSession", "InstantAction");
        Call("EndSession", "the map closed");
        Check(started == 5 && ended == 4 && !Ours() && !Game(), "planning session ended when the map closed");
    }
}
