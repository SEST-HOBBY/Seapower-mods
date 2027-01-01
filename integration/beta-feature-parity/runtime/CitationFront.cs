using System;
using System.Collections.Generic;
using System.Reflection;
using Noesis;
using GameWindow = SeapowerUI.Window;

namespace Sest.RuntimeFixes;

// A citation opened from Dynamic Campaign Mod's Service Record comes up in
// front of it (CitationInFront=1 in [Runtime], default on; owner, 1 Jan 2027:
// "open The citation button doesn't appear to work").
//
// The button worked: the citation opened behind the Service Record, which
// covers the same middle of the screen. The game draws its windows in the
// order they opened, so a new one is on top; R.A.T.S. Pop-Out Windows brings
// the window that is clicked to the front by giving it a higher ZIndex
// (SmartWindows.ZOrder.Raise, on the press of the mouse button). The press on
// "Open the citation" so raises the Service Record, and the citation, a new
// window at ZIndex 0, opens below it. A citation already open stays below
// too: Dynamic Campaign Mod only changes what it shows.
//
// After CampaignUI.OpenCareerCitation (the button, a ribbon and a line of the
// service log all come here) the citation's window gets a ZIndex above the
// other windows', as Pop-Out does for a click: at once when it is on screen,
// else when it has loaded. A click on another window raises that one as
// before. Windows marked Transient (menus) keep their place. Nothing of
// either mod is replaced.
internal static class CitationFront
{
    internal const string HarmonyId = "io.github.sest-hobby.citation-front";
    // The window the Service Record opens, and the one an award opens by
    // itself: with that one still open, its award is not opened a second time.
    internal const string FromRecord = "careerCitation", FromAward = "citation";

    private static FieldInfo awardShown;
    private static MethodInfo windowOf;
    private static bool off, told;

    internal static void Start(Assembly native, bool enabled)
    {
        if (!enabled) { Api.Log("citations in front are off (CitationInFront=0)"); return; }
        const string left = "citations open where Dynamic Campaign Mod and Pop-Out Windows put them";
        try { DcmAttach.When(native, "citations in front", Bind, error => Api.LogFailure(left, error)); }
        catch (Exception error) { Api.LogFailure(left, error); }
    }

    internal static MethodInfo Find(Assembly dcm, out FieldInfo shown, out MethodInfo window)
    {
        Type ui = Api.Type(dcm, "DynamicCampaignMod.UI.CampaignUI"), award = Api.Type(dcm, "DynamicCampaignMod.Core.State.Award");
        shown = ui.GetField("_awardShown", Api.All);
        if (shown == null || shown.IsStatic || shown.FieldType != award) throw new MissingFieldException(ui.FullName, "_awardShown");
        window = Api.Method(Api.Type(dcm, "DynamicCampaignMod.UI.Kit.WindowService"), "WindowOf", typeof(GameWindow), typeof(string));
        if (!window.IsStatic) throw new MissingMethodException("WindowService", "WindowOf (static)");
        return Api.Method(ui, "OpenCareerCitation", typeof(void), award);
    }

    private static void Bind(Assembly dcm)
    {
        MethodInfo open = Find(dcm, out awardShown, out windowOf);
        Api.Postfix(open, typeof(CitationFront), nameof(Opened), HarmonyId);
        Api.Log("citations in front installed: one opened from the Service Record comes up over it");
    }

    internal static void Opened(object __instance, object __0)
    {
        if (off || __instance == null || __0 == null) return;
        try
        {
            string key = ReferenceEquals(awardShown.GetValue(__instance), __0) ? FromAward : FromRecord;
            var window = windowOf.Invoke(null, new object[] { key }) as GameWindow;
            if (window == null || Raise(window)) return;
            // New: it has its place among the others once it has loaded.
            RoutedEventHandler loaded = null;
            loaded = (sender, e) =>
            {
                try { window.Loaded -= loaded; Raise(window); }
                catch (Exception error) { Stop(error); }
            };
            window.Loaded += loaded;
        }
        catch (Exception error) { Stop(error); }
    }

    private static void Stop(Exception error)
    {
        off = true;
        Api.LogFailure("citations in front stopped; they open where Dynamic Campaign Mod and Pop-Out Windows put them", error);
    }

    // False while the window is not among the others yet.
    private static bool Raise(GameWindow window)
    {
        if (!(VisualTreeHelper.GetParent(window) is Panel panel)) return false;
        var others = new List<int>();
        for (int i = 0; i < panel.Children.Count; i++)
            if (panel.Children[i] is GameWindow other && !ReferenceEquals(other, window) && !other.Transient) others.Add(Panel.GetZIndex(other));
        int now = Panel.GetZIndex(window), front = Front(now, others);
        if (front != now) Panel.SetZIndex(window, front);
        if (!told)
        {
            told = true;
            Api.Log("citations in front: the citation is drawn over " + others.Count + " other windows (ZIndex " + now + " -> " + front + ")");
        }
        return true;
    }

    // Above every other window; where it is when it already is.
    internal static int Front(int now, IEnumerable<int> others)
    {
        int front = now;
        foreach (int other in others) if (other >= front) front = other + 1;
        return front;
    }
}
