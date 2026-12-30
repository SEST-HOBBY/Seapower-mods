using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Noesis;
using UnityEngine;
using GameWindow = SeapowerUI.Window;
using Environment = System.Environment;

namespace Sest.UiFixes
{
    // The see-through setting of MNO's Formation Manager for every other window:
    // a small button in the title bar takes the background from solid to 75, 50
    // and 25 % and round again (right click: back). Text, symbols, pictures and
    // buttons stay solid. Each kind of window remembers its own step.
    //
    // A window moved out with R.A.T.S. Pop-Out Windows is see-through as well:
    // Pop-Out shows its picture with the alpha of every pixel, so the desktop,
    // the game or a map in a window of its own shows through the same way.
    //
    // The game, Dynamic Campaign Mod and MNO make all their windows from one
    // class, SeapowerUI.Window, which says when it is loaded and unloaded: that
    // is where a window comes in here, whoever opened it. Windows drawn another
    // way (Unity's own GUI) are not reached.
    internal static class WindowFade
    {
        const BindingFlags All = ContactsFix.All;
        const string ButtonName = "SestSeeThrough";
        internal const int ButtonWidth = 38;
        const string ButtonXaml = "<Button xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Name='" + ButtonName + "' Width='38' Height='20' Padding='0' Margin='0' FontSize='10' VerticalAlignment='Center' Focusable='False' ToolTip='How much shows through this window. Click: more, right click: less'/>";
        const float LookEvery = 0.25f, Rest = 0.2f;
        const int MostAFrame = 200; // controls looked at in one frame, all windows together

        sealed class Entry
        {
            internal GameWindow Window;
            internal WindowFadePainter Painter;
            internal Button Button;
            internal object Template;
            internal int Tries, Shown = 100, Asked; // Asked: 1 more, -1 back; clicks only note it
            internal float NextPass;
            internal bool Formation;
        }

        static readonly List<Entry> open = new List<Entry>();
        static readonly WindowFadeLevels levels = new WindowFadeLevels();
        static bool loaded, stopped;
        static int frame = -1;
        static float nextLook;

        static string Folder
        {
            get
            {
                return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST");
            }
        }
        static string SettingsPath { get { return System.IO.Path.Combine(Folder, "window-see-through-v1.txt"); } }

        internal static void Install()
        {
            var harmony = new Harmony("io.github.sest-hobby.window-see-through");
            try
            {
                // The switch is with the Runtime's, in the file beside this plugin.
                string switches = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(WindowFade).Assembly.Location), "sest_runtime.ini");
                if (File.Exists(switches) && !WindowFadeRules.SwitchedOn(File.ReadAllLines(switches)))
                { ContactsFix.Log("see-through setting switched off (WindowSeeThrough=0): no button, every window solid."); return; }
                var arrives = typeof(GameWindow).GetMethod("OnInitialized", All, null, Type.EmptyTypes, null);
                var leaves = typeof(GameWindow).GetMethod("OnUnload", All, null, Type.EmptyTypes, null);
                var draw = typeof(NoesisView).GetMethod("LateUpdate", All, null, Type.EmptyTypes, null);
                if (arrives == null || leaves == null || draw == null)
                    throw new MissingMemberException("the game's window class");
                harmony.Patch(arrives, postfix: new HarmonyMethod(typeof(WindowFade), nameof(Arrived)));
                harmony.Patch(leaves, postfix: new HarmonyMethod(typeof(WindowFade), nameof(Left)));
                harmony.Patch(draw, prefix: new HarmonyMethod(typeof(WindowFade), nameof(BeforeDraw)));
                ContactsFix.Log("see-through setting installed for every window: the button in its title bar.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                ContactsFix.Log("see-through setting inactive; windows stay solid: " + error.Message);
            }
        }

        public static void Arrived(GameWindow __instance)
        {
            if (stopped || NoesisTeardown.InProgress || __instance == null || open.Any(e => ReferenceEquals(e.Window, __instance))) return;
            open.Add(new Entry { Window = __instance });
            nextLook = 0;
        }

        public static void Left(GameWindow __instance) { open.RemoveAll(e => ReferenceEquals(e.Window, __instance)); }

        // Whether this title bar has the button, for the width of the others in it.
        internal static bool InBar(Panel bar) { return open.Any(e => e.Button != null && ReferenceEquals(VisualTreeHelper.GetParent(e.Button), bar)); }

        // Once a frame, before the first view is drawn: a window that opens is
        // never seen solid first.
        public static void BeforeDraw()
        {
            if (stopped || open.Count == 0 || Time.frameCount == frame) return;
            frame = Time.frameCount;
            if (NoesisTeardown.InProgress) { open.Clear(); return; }
            try
            {
                float now = Time.unscaledTime;
                bool look = now >= nextLook;
                if (look) nextLook = now + LookEvery;
                int left = MostAFrame;
                for (int i = 0; i < open.Count; i++)
                {
                    var entry = open[i];
                    if (entry.Asked != 0) Turn(entry);
                    if (look && entry.Window.IsVisible) Look(entry);
                    left = Repaint(entry, now, left);
                }
            }
            catch (Exception error) { Stop(error); }
        }

        static void Turn(Entry entry)
        {
            bool back = entry.Asked < 0; entry.Asked = 0;
            if (IsFormation(entry.Window)) { FormationBoard.Fade(back); }
            else
            {
                Load();
                string key = Key(entry.Window);
                levels.Set(key, WindowFadeRules.Next(levels.Of(key), back));
                Save();
            }
            nextLook = 0;
            Look(entry);
        }

        // Rows and pages that came since the last pass.
        static int Repaint(Entry entry, float now, int left)
        {
            var painter = entry.Painter;
            if (left <= 0 || painter == null || !painter.Used || now < entry.NextPass || !entry.Window.IsVisible) return left;
            if (painter.Resting) painter.Begin();
            left -= painter.Go(left);
            if (painter.Resting) entry.NextPass = now + (entry.Shown == 100 ? 1 : Rest);
            return left;
        }

        static void Look(Entry entry)
        {
            var window = entry.Window;
            string model = Model(window);
            if (model == null || !WindowFadeRules.Takes(model, window.Name)) return;
            // MNO's own Formation Manager layout has its button among its tools.
            bool board = IsFormation(window) && FormationBoard.Draws(window);
            if (!KeepButton(entry)) return;
            Load();
            int percent = IsFormation(window) ? FormationBoard.Background : levels.Of(Key(window));
            Show(entry.Button, !board);
            string label = WindowFadeRules.Label(percent);
            if (!Equals(entry.Button.Content, label)) entry.Button.Content = label;
            if (board) percent = 100;
            if (percent == entry.Shown) return;
            entry.Shown = percent;
            if (entry.Painter == null) entry.Painter = new WindowFadePainter(window, c => c is GameWindow);
            entry.Painter.Set(percent);
        }

        static void Show(UIElement button, bool on)
        {
            var wanted = on ? Visibility.Visible : Visibility.Collapsed;
            if (button.Visibility != wanted) button.Visibility = wanted;
        }

        // A window without a title bar has no place for the button and stays solid.
        static bool KeepButton(Entry entry)
        {
            var window = entry.Window;
            if (!ReferenceEquals(entry.Template, window.Template))
            {
                // Group Manager and the stock Formation Manager swap the whole frame.
                entry.Template = window.Template; entry.Button = null; entry.Tries = 0;
                if (entry.Shown != 100) entry.Shown = -1; // Paint the new frame too.
            }
            if (entry.Button != null && entry.Button.IsDescendantOf(window)) return true;
            entry.Button = null;
            if (entry.Tries >= 8) return false;
            entry.Tries++;
            var bar = Bar(window);
            if (bar == null) return false;
            var button = bar.Children.Cast<UIElement>().OfType<Button>().FirstOrDefault(b => b.Name == ButtonName);
            if (button != null) bar.Children.Remove(button); // Its clicks belong to an entry that is gone.
            button = (Button)Noesis.GUI.ParseXaml(ButtonXaml);
            button.Click += (s, e) => { entry.Asked = 1; e.Handled = true; };
            button.PreviewMouseRightButtonDown += (s, e) => { entry.Asked = -1; e.Handled = true; };
            if (bar is Grid) button.HorizontalAlignment = HorizontalAlignment.Right; // The title's own field.
            if (bar is Grid) bar.Children.Add(button); else bar.Children.Insert(0, button);
            entry.Button = button; entry.Tries = 0;
            return true;
        }

        // The row of the close button; Group Manager's row of tools; or, in a
        // window that cannot be closed, the right end of the title.
        static Panel Bar(GameWindow window)
        {
            var buttons = window.ButtonsTemplate;
            var queue = new Queue<DependencyObject>(); queue.Enqueue(window);
            for (int seen = 0; queue.Count > 0 && seen < 400; seen++)
            {
                var at = queue.Dequeue();
                if (at is StackPanel tools && tools.Name == "AirSquadTools") return tools;
                if (at is Button close && close.Name == "CloseButton" && VisualTreeHelper.GetParent(close) is StackPanel row) return row;
                if (at is ContentPresenter held && buttons != null && buttons.Equals(held.ContentTemplate) && VisualTreeHelper.GetChildrenCount(held) > 0 &&
                    VisualTreeHelper.GetChild(held, 0) is StackPanel own) return own;
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
                    if (VisualTreeHelper.GetChild(at, i) is DependencyObject child && !(child is GameWindow)) queue.Enqueue(child);
            }
            return window.HeaderThumb == null ? null : VisualTreeHelper.GetParent(window.HeaderThumb) as Grid;
        }

        static bool IsFormation(GameWindow window) { return window.DataContext is SeapowerUI.ViewModels.FormationManagerViewModel; }

        // Dynamic Campaign Mod's windows are their own data context; their
        // contents have the model that tells them apart.
        static string Model(GameWindow window)
        {
            object model = window.DataContext;
            if (ReferenceEquals(model, window)) model = (window.Content as FrameworkElement)?.DataContext;
            return model?.GetType().Name;
        }
        static string Key(GameWindow window) { return WindowFadeRules.Key(Model(window), window.Name); }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            try { if (File.Exists(SettingsPath)) levels.Restore(File.ReadAllText(SettingsPath)); }
            catch (Exception error) { ContactsFix.Log("see-through settings not read; windows start solid: " + error.Message); }
        }

        static void Save()
        {
            try { Directory.CreateDirectory(Folder); File.WriteAllText(SettingsPath, levels.Encode() + Environment.NewLine); }
            catch (Exception error) { ContactsFix.Log("see-through settings not saved: " + error.Message); }
        }

        // One fault ends it for this start: every window solid again.
        static void Stop(Exception error)
        {
            stopped = true;
            ContactsFix.Log("see-through setting stopped; windows are solid again: " + error.GetType().Name + ": " + error.Message);
            foreach (var entry in open)
            {
                try
                {
                    if (entry.Painter != null) entry.Painter.Set(100);
                    if (entry.Button != null) Show(entry.Button, false);
                }
                catch (Exception) { /* That window is going away. */ }
            }
            open.Clear();
        }
    }
}
