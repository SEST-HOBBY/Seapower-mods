using System;
using System.Collections.Generic;
using Noesis;

namespace Sest.UiFixes
{
    // Makes the backgrounds inside one window see-through and puts them back.
    // It needs Noesis only, so it is run outside the game as well.
    //
    // Everything is set as a "current value": the styles, triggers and bindings
    // of the window stay in force, and the next pass finds what they changed.
    // What was there before is kept in the brush itself (Made), not in a list
    // of controls, because lists make and drop their rows all the time.
    internal sealed class WindowFadePainter
    {
        sealed class Made { internal Color Was; internal bool Local; }
        struct Step { internal DependencyObject At; internal int Depth; }

        static readonly Dictionary<Brush, Made> made = new Dictionary<Brush, Made>();
        static readonly Dictionary<KeyValuePair<long, bool>, Brush> shared = new Dictionary<KeyValuePair<long, bool>, Brush>();
        static readonly Dictionary<Color, Brush> solid = new Dictionary<Color, Brush>();

        readonly Control window;
        readonly Func<DependencyObject, bool> apart;
        readonly Stack<Step> todo = new Stack<Step>();
        Color grey, bright;
        bool ownWords;
        int percent = 100;

        internal bool Used { get; private set; } // Something may still have a brush of ours.
        internal bool Resting { get { return todo.Count == 0; } }

        // apart: contents that are a window of their own.
        internal WindowFadePainter(Control window, Func<DependencyObject, bool> apart)
        {
            this.window = window; this.apart = apart;
            grey = Theme("Brush.Foreground.Normal", Color.FromRgb(0x94, 0x9a, 0xa1));
            bright = Theme("Brush.Foreground.Highlight", Color.FromRgb(0xd7, 0xd7, 0xd7));
        }

        Color Theme(string key, Color otherwise) { return window.TryFindResource(key) is SolidColorBrush b ? b.Color : otherwise; }

        // The whole window at once.
        internal void Set(int percent)
        {
            this.percent = percent;
            if (percent == 100 && !Used) return;
            Used = true;
            Words();
            Begin();
            Go(int.MaxValue);
        }

        internal void Begin() { todo.Clear(); todo.Push(new Step { At = window }); }

        // Looks at no more than so many controls; what is left waits.
        internal int Go(int most)
        {
            int seen = 0;
            while (todo.Count > 0 && seen < most)
            {
                var step = todo.Pop(); seen++;
                if (step.At is UIElement hidden && percent < 100 && hidden.Visibility == Visibility.Collapsed) continue;
                int depth = step.Depth;
                if (step.At is Border border) { if (Back(border, Border.BackgroundProperty, border.Background, depth)) depth++; }
                else if (step.At is Panel panel) { if (Back(panel, Panel.BackgroundProperty, panel.Background, depth)) depth++; }
                else if (step.At is TextBlock text) { Word(text, TextBlock.ForegroundProperty, text.Foreground); continue; }
                else if (step.At is Control control)
                {
                    // Controls to press or write in stay as they are. The words
                    // beside a tick box have nothing but the window behind them.
                    if (control is CheckBox || control is RadioButton) { Word(control, Control.ForegroundProperty, control.Foreground); continue; }
                    if (control is ButtonBase || control is TextBoxBase || control is ComboBox || control is MenuItem || control is RangeBase) continue;
                    if (step.At != window)
                    {
                        if (apart(control)) continue;
                        Word(control, Control.ForegroundProperty, control.Foreground);
                    }
                }
                for (int i = VisualTreeHelper.GetChildrenCount(step.At) - 1; i >= 0; i--)
                    if (VisualTreeHelper.GetChild(step.At, i) is DependencyObject child) todo.Push(new Step { At = child, Depth = depth });
            }
            return seen;
        }

        // True where this is one of the backgrounds that lie behind the text.
        bool Back(FrameworkElement at, DependencyProperty property, Brush now, int depth)
        {
            if (now == null) return false;
            Color was; bool local;
            bool small = at.ActualHeight > 0 && at.ActualHeight < 10; // A bar or a line, not a background.
            if (made.TryGetValue(now, out var before)) { was = before.Was; local = before.Local; }
            else
            {
                if (small || percent == 100 || !(now is SolidColorBrush plain)) return false;
                was = plain.Color; was.A = (byte)(was.A * plain.Opacity);
                if (!WindowFadeRules.IsChrome(was.A, was.R, was.G, was.B)) return false;
                local = at.ReadLocalValue(property) is Brush;
            }
            if (percent == 100 || small) { Undo(at, property, was, local); return false; }
            Put(at, property, now, was, local, Color.FromArgb((byte)WindowFadeRules.Alpha(was.A, percent, depth), was.R, was.G, was.B));
            return true;
        }

        void Word(FrameworkElement at, DependencyProperty property, Brush now)
        {
            if (now == null) return;
            bool wanted = percent < 100 && WindowFadeRules.BrightText(percent);
            if (made.TryGetValue(now, out var before))
            {
                // A control that only inherits it has nothing of its own to undo.
                if (!wanted) Undo(at, property, before.Was, before.Local && at.ReadLocalValue(property) is Brush);
                return;
            }
            if (!wanted || !(now is SolidColorBrush plain) || plain.Color != grey) return;
            object set = at.ReadLocalValue(property);
            Put(at, property, now, grey, set is Brush, bright);
        }

        // Text without a colour of its own takes the window's.
        void Words()
        {
            bool wanted = percent < 100 && WindowFadeRules.BrightText(percent);
            if (wanted == ownWords) return;
            if (!wanted) { ownWords = false; window.ClearValue(Control.ForegroundProperty); }
            else if (!(window.ReadLocalValue(Control.ForegroundProperty) is Brush) && window.Foreground is SolidColorBrush now && now.Color == grey)
            { ownWords = true; window.Foreground = Solid(bright); }
        }

        static void Undo(DependencyObject at, DependencyProperty property, Color was, bool local)
        {
            if (local) at.SetValue(property, Solid(was)); else at.InvalidateProperty(property);
        }

        static void Put(DependencyObject at, DependencyProperty property, Brush now, Color was, bool local, Color wanted)
        {
            var key = new KeyValuePair<long, bool>((long)Number(was) << 32 | Number(wanted), local);
            if (!shared.TryGetValue(key, out var brush))
            {
                shared[key] = brush = new SolidColorBrush(wanted);
                made[brush] = new Made { Was = was, Local = local };
            }
            if (!brush.Equals(now)) at.SetCurrentValue(property, brush);
        }

        static uint Number(Color c) { return (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B); }
        static Brush Solid(Color colour)
        {
            if (!solid.TryGetValue(colour, out var brush)) solid[colour] = brush = new SolidColorBrush(colour);
            return brush;
        }
    }
}
