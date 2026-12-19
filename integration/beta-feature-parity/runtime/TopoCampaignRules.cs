using System;

namespace Sest.RuntimeFixes;

// The pure part of TopoCampaignMap.cs: which game maps are planning maps,
// when to start and end a planning session of R.A.T.S. Topographic Map, and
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
    // Not the briefing panes (Briefing, EditorBriefing), the mission editor
    // (Editor: Topographic Map handles it itself) or the battle's own maps
    // (Main, Display2: Topographic Map's own mission session).
    internal static readonly string[] PlanningMaps = { "LinearCampaign", "DCM campaign", "DynamicCampaign", "InstantAction" };

    internal static bool IsPlanningMap(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        foreach (string known in PlanningMaps)
            if (string.Equals(known, name.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    internal enum Step { None, Start, End, Release }

    // ours:     a planning session this feature started is running
    // game:     Topographic Map has a session the game started (a battle;
    //           Rigging's MainGameViewModel.OnStart postfix) and not yet ended
    // planning: a planning map is attached, built and drawing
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
