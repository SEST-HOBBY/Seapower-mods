using System;
using System.Reflection;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// Two things a battle for a place needs of Dynamic Campaign Mod (see WorldAttack.cs).
// 1. Room to stand at a place in the hills. DCM puts vehicles only on land below 250 metres, which is right for a beach; a
//    garrison at a higher airfield was left out whole, and its attackers took it without a fight.
// 2. A fast-forward that stops. A contact for a place is only raised when the player asked to lead it, on the page. DCM stops
//    for it only when its own "important battle" stop is ticked; else the battle went to the commander without a word.
internal static class WorldAttackGround
{
    private const string HarmonyId = "io.github.sest-hobby.ground-war.attack-ground";
    private static bool stopped;
    private static MethodInfo level, end, where;
    private static FieldInfo fastSim, simBattles, point;
    private static object important;

    internal static void Bind(Assembly a, out MethodInfo contact)
    {
        Type fast = Dcm.T(a, "Sim.FastForward"), engagement = Dcm.T(a, "State.Engagement"), battles = Dcm.T(a, "Sim.Battles");
        contact = Dcm.M(fast, "Contact", typeof(void), engagement);
        Type why = Array.Find(a.GetTypes(), t => t.IsEnum && t.Name == "FastForwardStop") ?? throw new MissingMemberException("FastForwardStop");
        important = Enum.Parse(why, "ImportantBattle");
        end = Dcm.M(fast, "End", typeof(void), why, typeof(string), Dcm.Maybe(Dcm.Point), typeof(int), typeof(string));
        where = Dcm.M(battles, "Where", typeof(string), Dcm.Point);
        fastSim = Dcm.F(fast, "_sim", Dcm.Sim); simBattles = Dcm.F(Dcm.Sim, "Battles", battles); point = Dcm.F(engagement, "Point", Dcm.Point);
        level = typeof(WorldAttackGround).GetMethod(nameof(Levelled), Api.All).MakeGenericMethod(Dcm.Point);
    }

    internal static void Install(Assembly a, MethodInfo place)
    {
        try
        {
            Bind(a, out var contact);
            Api.Hooks(place, typeof(WorldAttackGround), nameof(BeforePlace), null, HarmonyId);
            Api.Hooks(contact, typeof(WorldAttackGround), nameof(BeforeContact), null, HarmonyId);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("Battles for a place: room in the hills and the stop of a fast-forward are Dynamic Campaign Mod's own from now on", ex);
    }

    // Troops from the sea (__4) keep DCM's rule: they come over a beach.
    private static void BeforePlace(ref object __0, object __1, int __4)
    {
        if (stopped || __4 != 0 || __0 == null) return;
        try { __0 = level.Invoke(null, new[] { __0, __1 }); } catch (Exception ex) { Stop(ex); }
    }
    private static Func<T, double> Levelled<T>(Func<T, double> height, T place)
    {
        double at = height(place);
        return GroundAttack.Level(3, at) == 3 ? height : p => GroundAttack.Level(height(p), at);
    }

    private static bool BeforeContact(object __instance, object __0)
    {
        if (stopped || __0 == null) return true;
        try
        {
            object sim = fastSim.GetValue(__instance), at = point.GetValue(__0);
            if (!WorldAttack.IsOurs(Dcm.SimState.GetValue(sim), __0)) return true;
            end.Invoke(__instance, new[] { important, "Contact " + where.Invoke(simBattles.GetValue(sim), new[] { at }) + ": a battle for a place waits for you.", at, 0, null });
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }
}
