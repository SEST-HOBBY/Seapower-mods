using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// The ships that carry Global Command Operations' divisions.
//
// Dynamic Campaign Mod sails a division in four merchants of its nation's supply
// convoys: bulk carriers, container ships and tankers. An armoured division goes
// by roll-on ship: the US Navy's fast sealift ships and chartered vehicle
// carriers, China's civil ferries and car carriers built to carry the army's
// vehicles, Russia's small ro-ros. Supply convoys keep their own ships.
//
// integration/world-sandbox/landings_airlift.py has the same lists with the
// reasons; tools/tests/test_landings_airlift.py compares the two. Only in GCO;
// any fault, or WorldTransports=0, leaves DCM's choice.
internal static class WorldSealift
{
    private const string HarmonyId = "io.github.sest-hobby.world-sealift";

    private static readonly string[] Others = { "civ_ms_roro_a", "civ_ms_car_carrier_a", "civ_ms_roro_ferry" };
    private static readonly Dictionary<string, string[]> Ships = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["US"] = new[] { "usn_takr_algol", "civ_ms_roro_c", "civ_ms_roro_a" },
        ["Australia"] = new[] { "ran_ms_roro_a" },
        ["Japan"] = new[] { "civ_ms_car_carrier_a", "civ_ms_roro_ferry" },
        ["Norway"] = new[] { "civ_ms_car_carrier_a", "civ_ms_roro_a" },
        ["Sweden"] = new[] { "civ_ms_roro_ferry", "civ_ms_car_carrier_a" },
        ["UK"] = new[] { "civ_ms_roro_a", "civ_ms_roro_ferry" },
        ["China"] = new[] { "civ_xinghai_ferry_179_red", "civ_aster_vehicle_220_red" },
        ["Russia"] = new[] { "civ_ms_roro_a", "civ_ms_roro_b" },
    };

    private static bool stopped, sailing;
    private static int aboard;
    private static FieldInfo state, definition, definitionId, nation;

    internal static void Start(Assembly native) => DcmAttach.When(native, "the GCO divisions' ships", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO's divisions sail in Dynamic Campaign Mod's own choice of merchants", ex);
    }

    internal static void Install(Assembly a)
    {
        FieldInfo F(Type t, string name) => t.GetField(name, Api.All) ?? throw new MissingFieldException(t.FullName, name);
        Type supply = a.GetType("DynamicCampaignMod.Core.Sim.Supply", true), campaign = a.GetType("DynamicCampaignMod.Core.State.CampaignState", true);
        Type group = a.GetType("DynamicCampaignMod.Core.State.TaskForce", true), place = a.GetType("DynamicCampaignMod.Core.Data.BaseDefinition", true);
        state = F(supply, "_state"); definition = F(campaign, "Definition"); definitionId = F(definition.FieldType, "id"); nation = F(group, "Nation");
        var sail = Api.Method(supply, "SailTroops", group, typeof(string), place, place, typeof(string));
        var add = Api.Method(supply, "AddMerchant", typeof(void), group, typeof(string));
        Api.Hooks(add, typeof(WorldSealift), nameof(BeforeAddMerchant), null, HarmonyId);
        Api.Hooks(sail, typeof(WorldSealift), nameof(BeforeSailTroops), null, HarmonyId, nameof(AfterSailTroops));
        Api.Log("GCO divisions' ships installed: roll-on ships, vehicle carriers and ferries carry the divisions");
    }

    internal static void BeforeSailTroops(object __instance)
    {
        aboard = 0;
        try { sailing = !stopped && GcoCampaigns.Is(definitionId.GetValue(definition.GetValue(state.GetValue(__instance))) as string); }
        catch (Exception ex) { sailing = false; Stop(ex); }
    }

    // A finalizer, so that no other convoy gets these ships if DCM's method fails.
    internal static void AfterSailTroops() => sailing = false;

    internal static void BeforeAddMerchant(object __0, ref string __1)
    {
        if (!sailing || __1 != null || __0 == null) return;
        try { __1 = Ship(nation.GetValue(__0) as string, aboard++); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static string Ship(string of, int number)
    {
        var list = of != null && Ships.TryGetValue(of, out var own) ? own : Others;
        return list[number % list.Length];
    }

    internal static IReadOnlyDictionary<string, string[]> All => new Dictionary<string, string[]>(Ships) { [""] = Others };
}
