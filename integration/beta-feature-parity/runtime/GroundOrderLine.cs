using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Noesis;

namespace Sest.RuntimeFixes;

// Expanded Ground Forces (Workshop 3847479552, DCMGroundForces.dll) on Dynamic
// Campaign Mod 1.0.7: the Shipyard's Request button, the note under the add-on's
// "NATO icons" option and its "Your divisions" button (GroundOrderLineRules.cs
// has the causes). Optional like the add-on: a window that is in order, or an
// add-on that has been updated, is left alone, and any failure leaves the
// window as the add-on made it.
internal static class GroundOrderLine
{
    private const string HarmonyId = "io.github.sest-hobby.ground-order-line";
    private static bool stopped, looked;
    private static MethodInfo toggle;
    private static FieldInfo addOnButton;
    private static object ours;
    private static Assembly campaign;

    internal static void Start(Assembly native) => DcmAttach.When(native, "ground order line", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("Expanded Ground Forces' windows left as the add-on makes them", ex);
    }

    private static void Install(Assembly dcm)
    {
        campaign = dcm;
        var loader = Api.Type(dcm, "DynamicCampaignMod.UI.Kit.XamlLoader");
        var one = new[] { typeof(string) };
        var read = loader.GetMethod("Read", Api.All, null, one, null);
        var load = loader.GetMethod("Load", Api.All, null, one, null);
        if (read?.ReturnType != typeof(string) || load?.ReturnType != typeof(FrameworkElement)) throw new MissingMethodException("captured XamlLoader.Read and Load");
        Api.Postfix(read, typeof(GroundOrderLine), nameof(AfterRead), HarmonyId);
        Api.Postfix(load, typeof(GroundOrderLine), nameof(AfterLoad), HarmonyId);
    }

    // The add-on is looked for once, at the first window: every mod has loaded.
    private static bool AddOn()
    {
        if (looked) return toggle != null;
        looked = true;
        var a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == "DCMGroundForces");
        if (a == null) return false;
        var tab = a.GetType("DCMGroundForces.DivisionsTab", true);
        addOnButton = tab.GetField("_button", Api.All);
        var open = tab.GetMethod("Toggle", Api.All, null, new[] { typeof(bool) }, null);
        if (addOnButton == null || !addOnButton.IsStatic || addOnButton.FieldType != typeof(ToggleButton) || open == null || !open.IsStatic)
            throw new MissingMemberException("captured DivisionsTab.Toggle and _button");
        toggle = open;
        GroundCard.Attach(a, campaign);
        return true;
    }

    // After the add-on's own changes to the same text.
    [HarmonyPriority(Priority.Last)]
    internal static void AfterRead(string __0, ref string __result)
    {
        if (stopped || !GroundOrderLineRules.Knows(__0)) return;
        try
        {
            if (__0 == GroundOrderLineRules.Bar && !AddOn()) return;
            string mended = GroundOrderLineRules.Repair(__0, __result);
            if (mended == null) return;
            __result = mended;
            Api.Log("Expanded Ground Forces: " + __0 + " put in order for this Dynamic Campaign Mod");
        }
        catch (Exception ex) { Stop(ex); }
    }

    [HarmonyPriority(Priority.Last)]
    internal static void AfterLoad(string __0, FrameworkElement __result)
    {
        if (__0 != GroundOrderLineRules.Bar || __result == null) return;
        try
        {
            if (!(__result.FindName(GroundOrderLineRules.DivisionsButton) is ToggleButton row)) return;
            object placed = toggle == null ? null : addOnButton.GetValue(null);
            // An add-on that placed its own button in this bar needs no second one.
            if (stopped || toggle == null || (placed != null && !ReferenceEquals(placed, ours)))
            {
                row.Visibility = Visibility.Collapsed;
                return;
            }
            row.Click += (sender, args) => Clicked(row.IsChecked == true);
            // The add-on keeps this button pressed while its window is open.
            addOnButton.SetValue(null, row);
            ours = row;
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Clicked(bool open)
    {
        try { toggle.Invoke(null, new object[] { open }); }
        catch (Exception ex) { Stop(ex); }
    }
}
