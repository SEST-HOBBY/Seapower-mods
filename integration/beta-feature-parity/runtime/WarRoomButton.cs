using System;
using Noesis;

namespace Sest.RuntimeFixes;

// The War Room in the left bar of the campaign map: F11's window, by mouse.
// It was "Combat Costs" while that window was about costs (owner, 2 January
// 2027: "maybe rename combat costs"). It stands over Victory, at the head of
// the rows about the whole war, and is lit while the window is open.
internal static class WarRoomButton
{
    // A planning table with a flag on it.
    private const string Icon = "M 5,11 L 19,11 L 22,17 L 2,17 Z M 4,17 L 4,22 M 20,17 L 20,22 M 12,14 L 12,2 L 18,4.5 L 12,7";
    private static CampaignBarRow row;
    private static double nextProbe;
    private static bool failed;

    internal static void Ensure(FrameworkElement current, double now)
    {
        if (NoesisTeardown.InProgress || failed) return;
        try
        {
            if (row != null && row.In(current)) { row.Lit(WorldOperations.OpenTab >= 0); return; }
            if (now < nextProbe) return;
            nextProbe = now + 1;
            Remove();
            row = CampaignBarRow.Add(current, "SestWarRoom", "War Room", "The war at a glance: situation, forces, orders and costs (F11).",
                Icon, null, "VictoryOpen", r => { WorldOperations.ToggleMapReport(); r.Lit(WorldOperations.OpenTab >= 0); });
            if (row != null) Api.Log("War Room attached to the campaign map's left bar" + (row.IsRow ? "" : " as a box under Economy") + "; F11 opens the same window");
        }
        catch (Exception ex)
        {
            failed = true; row = null;
            Api.LogFailure("War Room button unavailable; F11 retained", ex);
        }
    }

    internal static void Remove()
    {
        row?.Remove();
        row = null;
    }
}
