using System;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// The anti-satellite sites a side builds with the Construction Extension for
// Dynamic Campaign Mod (Workshop 3849094699, DCMBuildings.dll), in Global
// Command Operations. On its own such a site fires at every satellite that comes
// near, from the first hour. Here it waits until both sides' weapons against
// satellites are released (WorldSpace.cs), and then does as its author made it.
//
// The add-on is optional and may change: without it, or when it no longer has
// this part, nothing is patched.
internal static class BuiltSpace
{
    private const string HarmonyId = "io.github.sest-hobby.built-space";
    private static bool tried, on;

    internal static void Attach(Assembly dcm)
    {
        if (tried) return;
        tried = true;
        var addOn = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "DCMBuildings");
        if (addOn == null) return;
        try
        {
            Type state = Api.Type(dcm, "DynamicCampaignMod.Core.State.CampaignState");
            MethodInfo shoot = WorldScore.M(addOn.GetType("DCMBuildings.Space", true), "Shoot", typeof(void), state, addOn.GetType("DCMBuildings.ModState", true), typeof(DateTime));
            Api.Hooks(shoot, typeof(BuiltSpace), nameof(BeforeShoot), null, HarmonyId);
            on = true;
            Api.Log("GCO satellites: the Construction Extension's anti-satellite sites wait until both sides' are released");
        }
        catch (Exception ex) { Api.LogFailure("Construction Extension's anti-satellite sites not under GCO's rules; its own apply", ex); }
    }

    internal static bool BeforeShoot(object __0) =>
        !(WorldSpace.War(__0) is SpaceWar w) || w.Open(CampaignScore.Blue) && w.Open(CampaignScore.Red);
}
