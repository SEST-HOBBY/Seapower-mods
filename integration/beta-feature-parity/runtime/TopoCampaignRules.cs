using System;

namespace Sest.RuntimeFixes;

// The pure part of TopoCampaignMap.cs: which game maps are planning maps,
// when the mission editor's globe is one of them, when to start and end a
// planning session of R.A.T.S. Topographic Map, and
// where its colours go in the map camera's drawing order. No game, Unity or
// Rigging types, so the review tests run it without the game.
internal static class TopoCampaignRules
{
    // MapInstance names (MapInstance.Options.Name) of the maps where forces
    // are planned before a battle, as Sea Power 0.9.3-261216 and Dynamic
    // Campaign Mod 1.0.6 name them:
    //   LinearCampaign  the game's campaign screen with its Task Force mode
    //                   (SeapowerUI.ViewModels.LinearCampaignMap), MNO's campaigns
    //   DCM campaign    Dynamic Campaign Mod's campaign globe (GlobeMap.Make), GCO
    //   DynamicCampaign the game's own dynamic campaign map (CampaignMapViewModel)
    //   InstantAction   the game's Instant Action setup map (InstantActionMap)
    // Not the briefing panes (Briefing, EditorBriefing) or the battle's own
    // maps (Main, Display2: Topographic Map's own mission session).
    internal static readonly string[] PlanningMaps = { "LinearCampaign", "DCM campaign", "DynamicCampaign", "InstantAction" };

    // The mission editor's map since Sea Power 0.9.3-261216: a globe like the
    // others (MissionEditorMapViewModel.GenerateMap: OrthographicProjection,
    // MapInstance "Editor"). Topographic Map 1.8.1 has its own drawing for
    // the editor, made for the flat map the editor had before: one picture
    // laid over the rectangle between the view's top-left and bottom-right
    // corners (FlatMapRef: Map.ViewToGeoPosition of the two corners, then
    // MapPanel.SetBoundingBox). On a globe that rectangle is wrong as soon
    // as the view is wide: a corner off the globe has no position (the game
    // answers with the map's centre), and a flat picture cannot follow the
    // sphere, so the relief sits as a smeared block
    // away from the land it belongs to (owner, 23 Dec 2026: "It's glitchy
    // when zoomed out on the globe. In mission editor"). The editor's globe
    // is therefore a session map too, but only while Topographic Map's own
    // editor drawing is that flat kind (TakesEditor).
    internal const string EditorMap = "Editor";

    // Topographic Map's class for a flat editor map, by its simple name.
    internal const string FlatEditorTarget = "FlatMapRef";

    internal static bool IsPlanningMap(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        foreach (string known in PlanningMaps)
            if (string.Equals(known, name.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    internal static bool IsEditorMap(string name)
    {
        return name != null && string.Equals(EditorMap, name.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    // The maps a session is started for: the planning maps, and the editor's
    // globe when "editor" (Topographic Map draws the editor flat).
    internal static bool IsSessionMap(string name, bool editor)
    {
        return IsPlanningMap(name) || (editor && IsEditorMap(name));
    }

    // True when Topographic Map's host keeps a flat editor target: the simple
    // type names of its instance fields hold FlatMapRef. A later Topographic
    // Map that draws the editor's globe another way has no such field, and
    // the editor is then left to it.
    internal static bool TakesEditor(System.Collections.Generic.IEnumerable<string> hostFieldTypes)
    {
        if (hostFieldTypes == null) return false;
        foreach (string type in hostFieldTypes)
            if (string.Equals(type, FlatEditorTarget, StringComparison.Ordinal)) return true;
        return false;
    }

    internal enum Step { None, Start, End, Release }

    // ours:     a planning session this feature started is running
    // game:     Topographic Map has a session the game started (a battle;
    //           Rigging's MainGameViewModel.OnStart postfix) and not yet ended
    // planning: a planning map (or the editor's globe) is attached, built and drawing
    // battle:   the battle scene is loaded (the game's own test,
    //           LinearCampaignMap.CampaignViewActive: scene 2)
    // A battle always wins: its session is the game's and is never ended
    // here (Release only forgets ours, Topographic Map already moved on).
    internal static Step Next(bool ours, bool game, bool planning, bool battle)
    {
        if (game) return ours ? Step.Release : Step.None;
        if (ours) return (!planning || battle) ? Step.End : Step.None;
        return (planning && !battle) ? Step.Start : Step.None;
    }

    // Unity's last opaque queue (AlphaTest). Topographic Map draws its
    // colours with Sprites/Default in the transparent pass (queue 3000),
    // after everything the map camera draws in CameraEvent.AfterForwardOpaque.
    // On the game's maps nothing is there, so its colours lie on the terrain
    // and under the map's lines and symbols (a separate layer). Dynamic
    // Campaign Mod draws its campaign shading there (fog of war beyond the
    // theatre, side tint, weather, fleet areas, theatre frame; GlobeDrape,
    // "after its terrain"), which the colours would otherwise wash over. In
    // the opaque pass they still come after the terrain (the game's globe
    // command buffers are BeforeForwardOpaque) and before that shading.
    internal const int UnderOverlaysQueue = 2450;

    // The queue Topographic Map's material should have on a map: under the
    // map's own after-terrain drawing when it has some, else its own (-1,
    // the shader's queue, exactly as it draws in a battle).
    internal static int QueueFor(int afterTerrainBuffers) => afterTerrainBuffers > 0 ? UnderOverlaysQueue : -1;
}
