using System;
using System.Reflection;
using Noesis;

namespace Sest.RuntimeFixes;

// While a line is typed into on the campaign map its letters are not the map's
// keys: Dynamic Campaign Mod has a switch for that, which its own text boxes use.
internal static class PageTyping
{
    private static MethodInfo typing;
    private static bool looked, typed;

    internal static void Watch(TextBox box)
    {
        box.GotKeyboardFocus += (s, e) => Tell(box);
        box.LostKeyboardFocus += (s, e) => End();
        box.Unloaded += (s, e) => End();
    }

    internal static void End() { if (typed) Tell(null); }

    private static void Tell(UIElement box)
    {
        try
        {
            if (!looked)
            {
                looked = true;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                    if (a.GetName().Name == "DynamicCampaignMod") typing = a.GetType("DynamicCampaignMod.UI.CampaignUI", false)?.GetMethod("Typing", Api.All, null, new[] { typeof(UIElement) }, null);
            }
            typed = box != null;
            typing?.Invoke(null, new object[] { box });
        }
        catch (Exception ex) { typing = null; Api.LogFailure("the letters typed in the F11 window may also work the map", ex); }
    }
}
