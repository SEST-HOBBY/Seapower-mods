using System;
using System.Reflection;
using SeaPower;

namespace Sest.RuntimeFixes;

// A ship puts its rudder amidships when it has dodged another ship or a torpedo.
//
// The game steers a ship from its waypoint or course only. One without either
// (a ship that simply sails on, or has reached its last waypoint) keeps the
// rudder it dodged with, and from then on sails in circles. Seen in the game on
// 30 Dec 2026: a supply ship turned with 43 degrees of rudder for 20 minutes,
// so the destroyer it was to resupply never got alongside.
//
// Default.onEnter, ships and submarines: the state a ship goes back to when it
// has finished anything else. A ship with a course or a waypoint takes its own
// rudder in the same step, as before. The rudder the player set by hand (direct
// control) stays.
internal static class SteadyHelm
{
    private const string HarmonyId = "io.github.sest-hobby.steady-helm";
    private static bool stopped;

    internal static HookPlan[] Plan(Assembly game) => new[]
    {
        new HookPlan(Api.Method(Api.Type(game, "VesselStates.Default"), "onEnter", typeof(void)), typeof(SteadyHelm), null, nameof(AfterVessel), null, null),
        new HookPlan(Api.Method(Api.Type(game, "SubmarineStates.Default"), "onEnter", typeof(void)), typeof(SteadyHelm), null, nameof(AfterSubmarine), null, null)
    };

    internal static void Start(Assembly game)
    {
        try
        {
            foreach (var h in Plan(game)) h.Apply(HarmonyId);
            Api.Log("steady helm installed: a ship without a waypoint sails straight on after it dodged another ship or a torpedo");
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterVessel(Vessel ____vessel) => Amidships(____vessel);
    internal static void AfterSubmarine(Submarine ____submarine) => Amidships(____submarine);

    private static void Amidships(ObjectBase ship)
    {
        if (stopped || ship == null) return;
        try
        {
            object before = ship.StateMachine?.PreviousState;
            if (before == null || before is VesselStates.PlayerOverride || before is SubmarineStates.PlayerOverride || !ship.HasControl) return;
            ship.setRudderAngle(0f);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        stopped = true;
        Api.LogFailure("steady helm off; ships steer as in the game", ex);
    }
}
