using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AnchorChain;

namespace Sest.RuntimeFixes;

// Missiles on their way across the campaign map fly on by the time a battle
// took (owner, 27 Dec 2026: "seeing them before my battle, playing out my
// battle ..., then seeing those missiles still in the same place").
//
// Dynamic Campaign Mod's clock stands still during a battle the player fights:
// afterwards the forces that fought are where they ended it, and everything
// else is where it was. When DCM brings the result in (Battles.Apply, with the
// hours fought), each salvo, of either side, moves on along its route by those
// hours, with DCM's own Movement.Advance. It stops a mile short at most, so a
// strike due in the meantime lands in DCM's own next step, in its own way, and
// not in the middle of the battle's result. Battles settled without the player
// stay as DCM has them. With WorldMovesOn.cs the clock itself runs on and takes
// the missiles along; only what it leaves of the battle's time is flown here.
//
// For every DCM campaign; every member is checked first; on a fault the
// missiles wait, as in DCM alone, with one log line.
internal static class SalvosFlyOn
{
    private const string HarmonyId = "io.github.sest-hobby.salvos-fly-on";
    private const string Feature = "missiles in flight after a battle";
    private const string Retained = "missiles on the campaign map wait while a battle is fought, as Dynamic Campaign Mod has it";
    private const double ShortNm = 1;

    private static MethodInfo apply, advance, distance;
    private static FieldInfo state, salvos, position, route, point, name;
    private static MethodInfo speed;
    private static bool bound, installed, stopped;

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, a => { if (Bind(a)) Install(); }, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("missiles in flight unavailable; " + Retained, ex);
    }

    private static FieldInfo F(Type t, string field, Type expected)
    {
        var f = t.GetField(field, Api.All);
        if (f == null || f.IsStatic || f.FieldType != expected) throw new MissingMemberException("captured " + t.Name + "." + field + " : " + expected.Name);
        return f;
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "missiles in flight after a battle") is string refused)
        {
            Api.Log("missiles in flight not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string n) => Api.Type(a, "DynamicCampaignMod." + n);
        Type battles = D("Core.Sim.Battles"), war = D("Core.State.CampaignState"), mover = D("Core.State.Mover"), leg = D("Core.State.RoutePoint"), at = D("Core.Geo.GeoPoint"), movement = D("Core.Sim.Movement");
        apply = battles.GetMethods(Api.All).SingleOrDefault(m => m.Name == "Apply");
        var asked = apply?.GetParameters();
        if (asked == null || asked.Length < 5 || asked[2].Name != "hours" || asked[2].ParameterType != typeof(double) || asked[4].Name != "autoResolved" || asked[4].ParameterType != typeof(bool))
            throw new MissingMethodException("Battles.Apply(plan, destroyed, double hours, fired, bool autoResolved, ...)");
        state = F(battles, "_state", war);
        salvos = F(war, "Salvos", typeof(List<>).MakeGenericType(D("Core.State.Salvo")));
        position = F(mover, "Position", at); route = F(mover, "Route", typeof(List<>).MakeGenericType(leg)); name = F(mover, "Name", typeof(string));
        point = F(leg, "Point", at);
        advance = Api.Method(movement, "Advance", typeof(double), mover, typeof(double));
        speed = Api.Method(movement, "MapKnots", typeof(double), mover);
        distance = Api.Method(at, "DistanceNm", typeof(double), at, at);
        return bound = true;
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        Api.Postfix(apply, typeof(SalvosFlyOn), nameof(AfterBattle), HarmonyId);
        installed = true;
        Api.Log("missiles in flight installed: missiles on the campaign map fly on by the time a battle you fight takes");
    }

    // Postfix on Battles.Apply: __2 the hours fought, __4 settled without the player.
    internal static void AfterBattle(object __instance, double __2, bool __4)
    {
        if (stopped || __4 || !(__2 > 0) || __2 > 24) return;
        try
        {
            object war = state.GetValue(__instance);
            if (!WorldMovesOn.Takes(war)) Move(war, __2);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Move(object war, double hours)
    {
        if (!installed || stopped || !(hours > 0)) return;
        try
        {
            foreach (object salvo in (IEnumerable)salvos.GetValue(war))
            {
                object from = position.GetValue(salvo);
                double left = 0, knots = (double)speed.Invoke(null, new[] { salvo });
                foreach (object leg in (IEnumerable)route.GetValue(salvo))
                {
                    object to = point.GetValue(leg);
                    left += (double)distance.Invoke(null, new[] { from, to });
                    from = to;
                }
                if (knots <= 0 || left <= ShortNm) continue;
                double flown = (double)advance.Invoke(null, new[] { salvo, Math.Min(hours, (left - ShortNm) / knots) });
                Api.Log("missiles in flight: " + name.GetValue(salvo) + "'s flew " + flown.ToString("0") + " nm on during the battle (" + (hours * 60).ToString("0") + " min), " + (left - flown).ToString("0") + " nm to go");
            }
        }
        catch (Exception ex) { Stop(ex); }
    }
}
