using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.UiFixes
{
    // The rules of the see-through setting every window has (WindowFade.cs),
    // kept free of the game and of Noesis so that they are tested on their own.
    public static class WindowFadeRules
    {
        // Percent. The same steps as MNO's Formation Manager.
        static readonly int[] steps = { 100, 75, 50, 25 };
        public static bool IsStep(int percent) { return Array.IndexOf(steps, percent) >= 0; }
        public static int Next(int percent, bool back)
        {
            int at = Math.Max(0, Array.IndexOf(steps, percent));
            return steps[(at + (back ? steps.Length - 1 : 1)) % steps.Length];
        }
        public static string Label(int percent) { return percent == 100 ? "Solid" : percent.ToString(CultureInfo.InvariantCulture) + " %"; }

        // A background of a window's own: dark, nearly grey and nearly solid. The
        // game's four, Dynamic Campaign Mod's and the F11 window's are; the grey
        // of buttons and of the row under the mouse (#393D40), frames and rules
        // (#3F4147), selection colours, paper, pictures and the pure black
        // behind a picture are not.
        public static bool IsChrome(int a, int r, int g, int b)
        {
            int most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b));
            return a >= 0x80 && most > 0 && most <= 0x36 && most - least <= 0x14;
        }

        // Two backgrounds lie behind any text, the window's own and one more:
        // further ones would make it solid again.
        public static int Alpha(int own, int percent, int depth) { return depth > 1 && percent < 100 ? 0 : own * percent / 100; }

        // Grey text is lost over land when the map shows through.
        public static bool BrightText(int percent) { return percent <= 50; }

        // Questions and notices are answered and gone: they stay as they are.
        static readonly string[] left = { "MessageBoxViewModel", "PrivacyMessageViewModel", "ProgressBoxViewModel", "InputBoxViewModel",
            "LogToSentryInputBoxViewModel", "FilePickerViewModel" };
        public static bool Takes(string model, string name) { return Array.IndexOf(left, model) < 0 && name != "PopupRebindWindow"; }

        // WindowSeeThrough=0 under [Runtime] in sest_runtime.ini: no button at all.
        public static bool SwitchedOn(IEnumerable<string> lines)
        {
            string section = "";
            foreach (string raw in lines ?? new string[0])
            {
                string line = raw.Trim();
                if (line.StartsWith("[")) { section = line; continue; }
                int at = line.IndexOf('=');
                if (at > 0 && string.Equals(section, "[Runtime]", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(line.Substring(0, at).Trim(), "WindowSeeThrough", StringComparison.OrdinalIgnoreCase))
                    return line.Substring(at + 1).Trim() != "0";
            }
            return true;
        }

        // What a window is remembered by.
        public static string Key(string model, string name)
        {
            string key = string.IsNullOrEmpty(name) ? model ?? "" : (model ?? "") + "#" + name;
            return key.Replace("=", "").Replace("\r", "").Replace("\n", "");
        }
    }

    // The windows the player made see-through, one "window=percent" a line.
    public sealed class WindowFadeLevels
    {
        readonly SortedDictionary<string, int> levels = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public int Of(string key) { return levels.TryGetValue(key, out int percent) ? percent : 100; }
        public void Set(string key, int percent)
        {
            if (key.Length == 0 || percent == 100 || !WindowFadeRules.IsStep(percent)) levels.Remove(key); else levels[key] = percent;
        }
        public string Encode() { return string.Join("\n", levels.Select(l => l.Key + "=" + l.Value.ToString(CultureInfo.InvariantCulture))); }
        public void Restore(string text)
        {
            levels.Clear();
            foreach (string line in (text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int at = line.IndexOf('=');
                if (at > 0 && int.TryParse(line.Substring(at + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int percent)) Set(line.Substring(0, at).Trim(), percent);
            }
        }
    }
}
