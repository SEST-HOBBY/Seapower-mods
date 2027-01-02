using System;

namespace Sest.RuntimeFixes;

// An order on the Orders page: one line in its list, and a page of its own
// once it is opened. Lock: whose it is, where it is not the player's.
internal sealed class PageOrder
{
    internal string Key, Title, Note, Lock, Verb = "Open";
    internal Action<CampaignCosts.CostView> Draw;
}

// Which order stands open, and what was answered to the last one. Both belong
// to one campaign; an answer is about the hour it was given in.
internal static class PageOrders
{
    internal static string Open { get; private set; }
    internal static string Said { get; private set; }
    private static object of;
    private static DateTime saidAt;

    internal static void Show(string key) { Open = key; Said = null; }
    internal static void Say(string words) { Said = words; saidAt = default; }
    // An order that was given closes its page: it stands under "Under way" then.
    internal static void Done(string words) { Open = null; Say(words); }

    internal static string Signature(object state, DateTime at)
    {
        if (!ReferenceEquals(of, state)) { of = state; Open = Said = null; }
        if (Said != null) { if (saidAt == default) saidAt = at; else if (Math.Abs((at - saidAt).TotalHours) >= 1) Said = null; }
        return Open + "|" + Said;
    }
}
