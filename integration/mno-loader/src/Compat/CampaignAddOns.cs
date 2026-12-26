// MNO Compat: what an adapted Dynamic Campaign Mod add-on needs to work with
// the windows of Dynamic Campaign Mod 1.0.7. The rewrites that call these are
// in src/Preparer/KeelReview.Construction.cs. Everything of the campaign mod
// is reached by reflection, so MNO Compat needs no reference to it.
//
// Dynamic Campaign Mod 1.0.7 (24 Dec 2026) replaced two things add-ons for
// 1.0.6 build on:
//  - the options window's tabs: OptionsViewModel.Tabs (a list of OptionTab),
//    _tab and Select(int) are gone; the window now has a PanelHeader whose
//    TabStrip holds PanelTabs, chooses one and then calls its Chosen action;
//  - the left bar's row style: StrategyButton is now BarRow, which shows the
//    row's Tag as its name while the bar is open.
using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;

namespace MNO.Compat;

public static class CampaignAddOns
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // Adds a tab to the options window and answers its number, or -1 without
    // a tab strip. chosen is the add-on's own (options, tab number) method; it
    // runs each time the window has changed its page. command is the add-on's
    // ICommand class with one Action in its constructor.
    public static int AddOptionsTab(object options, string name, Delegate chosen, Type command)
    {
        object strip = Strip(options);
        if (strip == null || Get(strip, "Items") is not IList items || items.Count == 0) return -1;
        object tab = Activator.CreateInstance(items[0].GetType(), true);
        Property(tab, "Name").SetValue(tab, name);
        MethodInfo choose = strip.GetType().GetMethod("Choose", Any) ?? throw new MissingMethodException("TabStrip.Choose");
        Action press = () => choose.Invoke(strip, new[] { tab });
        Property(tab, "Command").SetValue(tab, Activator.CreateInstance(command, Any, null, new object[] { press }, null));
        FieldInfo changed = strip.GetType().GetField("Chosen", Any) ?? throw new MissingFieldException("TabStrip.Chosen");
        var pages = (Action)changed.GetValue(strip);
        Action after = () => {
            pages?.Invoke();
            chosen.DynamicInvoke(options, OptionsTab(options));
        };
        items.Add(tab);
        changed.SetValue(strip, after);
        return items.Count - 1;
    }

    // The number of the options window's open tab, or -1.
    public static int OptionsTab(object options)
    {
        if (Get(Strip(options), "Items") is not IList items) return -1;
        for (int i = 0; i < items.Count; i++) if (Get(items[i], "Chosen") is true) return i;
        return -1;
    }

    // Rows made for the left bar of 1.0.6: the new row style, with the name
    // from the row's own tooltip as the Tag it shows.
    public static string StripRows(string xaml)
    {
        if (xaml == null) return null;
        const string old = "Style=\"{StaticResource StrategyButton}\"";
        return Regex.Replace(xaml, "<ToggleButton\\b[^>]*?" + Regex.Escape(old) + "[^>]*>.*?</ToggleButton>", row => {
            var name = Regex.Match(row.Value, "<TextBlock Text=\"([^\"]*)\"");
            return row.Value.Replace(old, "Style=\"{StaticResource BarRow}\" Tag=\"" + (name.Success ? name.Groups[1].Value : "") + "\"");
        }, RegexOptions.Singleline);
    }

    // A page made for the options window of 1.0.6, which put every page in one
    // scroll: in 1.0.7 each page brings its own. The named panel becomes that
    // scroll, so the add-on still finds it and hides it by its name.
    public static string OptionsPage(string xaml)
    {
        if (xaml == null) return null;
        var head = Regex.Match(xaml, "<StackPanel (x:Name=\"[^\"]*\" Visibility=\"[^\"]*\")>");
        int end = xaml.LastIndexOf("</StackPanel>", StringComparison.Ordinal);
        if (!head.Success || end < head.Index) return xaml;
        end += "</StackPanel>".Length;
        xaml = xaml.Substring(0, end) + "</ScrollViewer>" + xaml.Substring(end);
        xaml = xaml.Substring(0, head.Index) + "<ScrollViewer " + head.Groups[1].Value + " Style=\"{StaticResource PageScroll}\"><StackPanel>"
            + xaml.Substring(head.Index + head.Length);
        return xaml.Replace("<Border Style=\"{StaticResource SectionRule}\"/>",
            "<Border Height=\"1\" Background=\"{StaticResource Brush.RowRule}\" Margin=\"0,0,0,8\"/>");
    }

    private static object Strip(object options) => Get(Get(options, "Header"), "Tabs");

    private static PropertyInfo Property(object of, string name) =>
        of.GetType().GetProperty(name, Any) ?? throw new MissingMemberException(of.GetType().FullName, name);

    private static object Get(object of, string name) => of?.GetType().GetProperty(name, Any)?.GetValue(of);
}
