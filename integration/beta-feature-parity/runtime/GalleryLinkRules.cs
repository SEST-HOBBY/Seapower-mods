using System;
using System.IO;

namespace Sest.RuntimeFixes;

// The gallery link's texts, address and window sums (no game types).
internal static class GalleryLinkRules
{
    // The start of the page's own title, which a browser shows in its window's title.
    internal const string PageTitle = "MNO Gallery & Technical Encyclopedia";

    // Dynamic Campaign Mod's left bar, its Encyclopedia entry and the style of
    // the line under the entry's name in the tooltip.
    internal const string Bar = "StrategyBar.xaml";
    private const string Entry = "{Binding EncyclopediaOpen,", TipEnd = "</ToggleButton.ToolTip>", Line = "Style=\"{StaticResource TipLine}\"";

    internal static string Page(string pack) => Path.Combine(pack, "Gallery", "gallery.html");

    // Spaces, brackets and letters outside English in the folder's name are escaped.
    internal static string Address(string page) => new Uri(page).AbsoluteUri;

    internal static bool IsPage(string windowTitle) => windowTitle != null && windowTitle.IndexOf(PageTitle, StringComparison.Ordinal) >= 0;

    // A key that types nothing: with Ctrl or Alt, or F1 to F15. The menus have
    // name and search fields the game does not report as being typed in.
    internal static bool Usable(MnoToolsRules.Chord c) =>
        c.Ctrl || c.Alt || c.Key.Length > 1 && (c.Key[0] == 'F' || c.Key[0] == 'f') && int.TryParse(c.Key.Substring(1), out _);

    internal static string Tip(string key) => "Opens the MNO Gallery in your browser" + (key == null ? "" : " (" + key + ")");

    // The bar's text with our line under the entry's name, whatever the line
    // said, or null when the entry is not built that way.
    internal static string BarText(string xaml, string key)
    {
        int entry = xaml == null ? -1 : xaml.IndexOf(Entry, StringComparison.Ordinal);
        int end = entry < 0 ? -1 : xaml.IndexOf(TipEnd, entry, StringComparison.Ordinal);
        int style = end < 0 ? -1 : xaml.IndexOf(Line, entry, end - entry, StringComparison.Ordinal);
        int element = style < 0 ? -1 : xaml.LastIndexOf("<TextBlock ", style, style - entry, StringComparison.Ordinal);
        int from = element < 0 ? -1 : xaml.IndexOf("Text=\"", element, style - element, StringComparison.Ordinal);
        if (from < 0) return null;
        from += "Text=\"".Length;
        int to = xaml.IndexOf('"', from);
        return xaml.Substring(0, from) + Tip(key) + ". Shift+click: the game's own encyclopedia." + xaml.Substring(to);
    }

    internal struct Box
    {
        internal int Left, Top, Right, Bottom;
        internal int Width => Right - Left;
        internal int Height => Bottom - Top;
        internal Box(int left, int top, int right, int bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }
    }

    // A window's place on another screen: the same size and the same distance
    // from the corner, made smaller and pushed in where it would not fit.
    internal static Box Moved(Box window, Box from, Box to)
    {
        int width = Math.Min(window.Width, to.Width), height = Math.Min(window.Height, to.Height);
        int left = Math.Max(to.Left, Math.Min(to.Right - width, to.Left + window.Left - from.Left));
        int top = Math.Max(to.Top, Math.Min(to.Bottom - height, to.Top + window.Top - from.Top));
        return new Box(left, top, left + width, top + height);
    }
}
