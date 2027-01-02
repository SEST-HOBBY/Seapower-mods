using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// The player's own aircraft loadouts in Dynamic Campaign Mod's hands (owner,
// 2 Jan 2027, on what the commanders do not use: "feature rich goal").
//
// DCM knows what a loadout is for by how its name begins: "AirToAir",
// "AntiShip", "Strike". One made here is called "My_..." (OwnAirLoadsRules.cs),
// so it was for nothing: no commander took it, and a flight with one did not
// count as fighters and could not be sent against a base. Now it is for what
// the loadout it was made from is for, as long as it has the weapons (DCM's
// own test, AirRoles.Armed).
//
// The commanders of the player's side take it before the author's, where the
// stores are there and it reaches. Among loadouts against ships DCM goes by
// reach, and that stays. The enemy never picks it, nor does anybody a deleted
// one, or one with a nuclear weapon. Nothing is saved: a campaign does the
// same with or without this from one hour to the next.
// OwnLoadoutsForCommanders=0 in sest_runtime.ini leaves it out. Fails closed.
internal static class OwnAirLoadsStaff
{
    private const string HarmonyId = "io.github.sest-hobby.own-air-loads.staff", Feature = "own aircraft loadouts for the commanders";
    private static bool on, stopped;
    private static FieldInfo name, weapons, commanderState, player, viewSide;
    private static Type listOf;
    private static MethodInfo pick;
    [ThreadStatic] private static int ours;     // inside the planning of the player's side
    [ThreadStatic] private static bool again;

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("the commanders leave your own aircraft loadouts alone", ex);
    }

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, Feature) is string refused) { Api.Log(Feature + " not installed: " + refused); return; }
        Type D(string n) => Api.Type(a, "DynamicCampaignMod.Core." + n);
        Type load = D("Data.LoadoutSpec"), roles = D("AI.AirRoles"), commander = D("AI.Commander"), view = D("Intel.SideView"), state = D("State.CampaignState"), text = typeof(string);
        name = WorldScore.F(load, "Name", text); weapons = WorldScore.F(load, "Weapons", typeof(Dictionary<string, int>));
        commanderState = WorldScore.F(commander, "_state", state); player = WorldScore.F(state, "PlayerSideId", text); viewSide = WorldScore.F(view, "SideId", text);
        listOf = typeof(List<>).MakeGenericType(load);
        pick = roles.GetMethods(Api.All).Single(m => m.Name == "Pick" && m.ReturnType == load && m.GetParameters().Length == 4);
        if (!pick.GetParameters()[0].ParameterType.IsAssignableFrom(listOf)) throw new MissingMethodException("DynamicCampaignMod AirRoles.Pick");
        // Launch: a base's aircraft; Fly: one field's or deck's; CommandReact: fighters against a raid.
        var planning = new[] { "Launch", "Fly", "CommandReact" }.Select(n => commander.GetMethods(Api.All).Single(m => m.Name == n && m.GetParameters().Length > 3 && m.GetParameters()[0].ParameterType == view)).ToList();
        var named = new[] { WorldScore.M(roles, "Of", D("AI.AirRole"), text), WorldScore.M(roles, "Intercept", typeof(bool), text), WorldScore.M(D("Sim.BaseStrikes"), "StrikeLoadout", typeof(bool), text) };
        foreach (var m in named) Api.Hooks(m, typeof(OwnAirLoadsStaff), nameof(BeforeName), null, HarmonyId);
        Api.Hooks(pick, typeof(OwnAirLoadsStaff), null, nameof(AfterPick), HarmonyId);
        foreach (var m in planning) Api.Hooks(m, typeof(OwnAirLoadsStaff), nameof(BeforePlan), null, HarmonyId, nameof(FinallyPlan));
        on = true;
        Api.Log("own aircraft loadouts: the commanders of your side use them in GCO");
    }

    // Asked for every loadout there is: out at the first test for nearly all.
    internal static void BeforeName(ref string __0)
    {
        if (on && !stopped && __0 != null && __0.StartsWith(OwnAirLoadsRules.KeyStart, StringComparison.Ordinal) && OwnAirLoads.Known(__0) is OwnAirLoadsRules.Load load) __0 = load.Base;
    }

    internal static void BeforePlan(object __instance, object __0, out bool __state)
    {
        __state = false;
        if (!on || stopped) return;
        try { if ((string)viewSide.GetValue(__0) == (string)player.GetValue(commanderState.GetValue(__instance))) { ours++; __state = true; } }
        catch (Exception ex) { Stop(ex); }
    }
    internal static void FinallyPlan(bool __state) { if (__state) ours--; }

    // DCM's own choice once more, from the list as it is for this side.
    internal static void AfterPick(object[] __args, ref object __result)
    {
        if (!on || stopped || again || !OwnAirLoads.Any || !(__args[0] is IEnumerable all)) return;
        try
        {
            var list = all.Cast<object>().ToList();
            OwnAirLoadsRules.Load Own(object l) => OwnAirLoads.Known(name.GetValue(l) as string);
            var own = list.Where(l => Own(l) != null).ToList();
            if (own.Count == 0) return;
            var picked = (IList)Activator.CreateInstance(listOf);
            if (ours > 0) foreach (object l in own.Where(l => !Own(l).Deleted && !((Dictionary<string, int>)weapons.GetValue(l)).Any(w => w.Value > 0 && WorldNuclear.IsNuclear(w.Key)))) picked.Add(l);
            foreach (object l in list) if (!own.Contains(l)) picked.Add(l);
            again = true;
            __result = pick.Invoke(null, new[] { picked, __args[1], __args[2], __args[3] });
        }
        catch (Exception ex) { Stop(ex); }
        finally { again = false; }
    }
}
