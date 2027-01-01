using System;
using System.Collections.Generic;
using Noesis;

namespace Sest.RuntimeFixes;

internal enum StrikeTone { Dim, Plain, Good, Warn, Bad }

// What the strike planner's window shows, without a game type in it: the window
// can be drawn outside the game to look at it.
internal sealed class StrikeCard
{
    internal string Title = "", Sub = "";
    internal bool On;
    internal object Item;
}

internal sealed class StrikeRow
{
    internal string Head;                       // a heading; nothing else is read then
    internal string Name = "", Detail = "", State = "", Tip;
    internal StrikeTone Tone;
    internal bool Faded;
    internal string One, All;                   // the unit list's buttons, null = none
    internal bool Swap;                         // another weapon suits too
    internal string Rounds;                     // the plan's rounds, null in the unit list
    internal bool Fewer, Edit, Out;             // the plan's buttons
    internal double[] Bar;
    internal object Item;
}

internal sealed class StrikeScreen
{
    internal readonly List<StrikeCard> Cards = new List<StrikeCard>();
    internal readonly List<StrikeRow> Units = new List<StrikeRow>(), Plan = new List<StrikeRow>();
    internal bool Ships = true, Subs = true, Air = true, Deck = true, ReachOnly, InTurn, AtOnce = true, Running, CanClear, Aimed, Added;
    internal StrikeStart Timing;
    internal string UnitsHint = "", PlanHint = "", Apart = "", When = "", Middle = "", End = "", Status = "", Note = "";
    internal StrikeTone NoteTone = StrikeTone.Dim;      // Warn or Bad when the note names a problem
}

// The window's content: targets along the top, the player's units on the left,
// the plan with its time bars on the right, the status and Start below. A
// click only passes on what was asked; the planner acts on it in its Tick.
internal sealed class StrikePanel
{
    private const string TextBrush = " Foreground='{DynamicResource Brush.Foreground.Normal}'", HighBrush = " Foreground='{DynamicResource Brush.Foreground.Highlight}'";
    private const string Edge = " BorderBrush='{DynamicResource Brush.Border.Normal}'";
    internal const string RootXaml = "<Grid" + ToolUi.Ns + "><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>" +
        "<Border Background='{DynamicResource Brush.Window.BackgroundDark}'" + Edge + " BorderThickness='0,0,0,1' Padding='5,3'><WrapPanel Name='Targets'/></Border>" +
        "<Grid Grid.Row='1'><Grid.ColumnDefinitions><ColumnDefinition Width='10*'/><ColumnDefinition Width='11*'/></Grid.ColumnDefinitions>" +
        "<Border" + Edge + " BorderThickness='0,0,1,0'><Grid><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='*'/></Grid.RowDefinitions>" +
        "<StackPanel Margin='5,3,5,2'><TextBlock Text='Your units' FontSize='13'" + HighBrush + "/><WrapPanel Name='Filters' Margin='0,2,0,0'/></StackPanel>" +
        "<ScrollViewer Name='UnitScroll' Grid.Row='1' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'><StackPanel Margin='4,0,4,4'><StackPanel Name='Units'/><TextBlock Name='UnitsHint' FontSize='11' TextWrapping='Wrap' Margin='3,6'" + TextBrush + "/></StackPanel></ScrollViewer></Grid></Border>" +
        "<Grid Grid.Column='1'><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>" +
        "<StackPanel Margin='5,3,5,2'><TextBlock Text='The plan' FontSize='13'" + HighBrush + "/><WrapPanel Name='Timing' Margin='0,2,0,0'/><WrapPanel Name='When' Margin='0,2,0,0'/></StackPanel>" +
        "<ScrollViewer Name='PlanScroll' Grid.Row='1' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'><StackPanel Margin='4,0,4,4'>" +
        "<StackPanel Name='Plan'/><TextBlock Name='PlanHint' FontSize='11' TextWrapping='Wrap' Margin='3,6'" + TextBrush + "/></StackPanel></ScrollViewer>" +
        "<StackPanel Name='Legend' Grid.Row='2' Margin='7,2,7,4'><Grid><TextBlock Text='now' FontSize='10' HorizontalAlignment='Left'" + TextBrush + "/><TextBlock Name='Middle' FontSize='10' HorizontalAlignment='Center'" + TextBrush + "/><TextBlock Name='End' FontSize='10' HorizontalAlignment='Right'" + TextBrush + "/></Grid><WrapPanel Name='Key'/></StackPanel></Grid></Grid>" +
        "<Border Grid.Row='2' Background='{DynamicResource Brush.Window.BackgroundDark}'" + Edge + " BorderThickness='0,1,0,0' Padding='6,4'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
        "<StackPanel VerticalAlignment='Center'><TextBlock Name='Status' FontSize='12' TextWrapping='Wrap'" + HighBrush + "/><TextBlock Name='Note' FontSize='11' TextWrapping='Wrap'" + TextBrush + "/></StackPanel>" +
        "<StackPanel Name='Go' Grid.Column='1' Orientation='Horizontal' Margin='8,0,0,0' VerticalAlignment='Center'/></Grid></Border></Grid>";
    internal const string CardXaml = "<Border" + ToolUi.Ns + Edge + " BorderThickness='1' Margin='1' Width='205' Background='{DynamicResource Brush.Window.Background}'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
        "<StackPanel Margin='6,2'><TextBlock Name='Title' FontSize='12' TextTrimming='CharacterEllipsis'/><TextBlock Name='Sub' FontSize='10' TextTrimming='CharacterEllipsis'" + TextBrush + "/></StackPanel><StackPanel Name='Off' Grid.Column='1' VerticalAlignment='Top'/></Grid></Border>";
    internal const string HeadXaml = "<Border" + ToolUi.Ns + " Background='{DynamicResource Brush.Window.Header}' Padding='5,2' Margin='0,3,0,1'><TextBlock Name='Text' FontSize='11' TextTrimming='CharacterEllipsis'" + HighBrush + "/></Border>";
    internal const string UnitXaml = "<Grid" + ToolUi.Ns + " MinHeight='30' Margin='3,0,0,0'><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
        "<StackPanel VerticalAlignment='Center'><TextBlock Name='Name' FontSize='12' TextTrimming='CharacterEllipsis'" + HighBrush + "/><TextBlock Name='Detail' FontSize='10' TextTrimming='CharacterEllipsis'" + TextBrush + "/></StackPanel>" +
        "<TextBlock Name='State' Grid.Column='1' FontSize='11' Margin='6,0,4,0' VerticalAlignment='Center'" + TextBrush + "/><StackPanel Name='Keys' Grid.Column='2' Orientation='Horizontal' VerticalAlignment='Center'/></Grid>";
    internal const string PlanXaml = "<Grid" + ToolUi.Ns + " MinHeight='40' Margin='3,0,0,1'><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/></Grid.RowDefinitions><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
        "<StackPanel VerticalAlignment='Center'><TextBlock Name='Name' FontSize='12' TextTrimming='CharacterEllipsis'" + HighBrush + "/><TextBlock Name='Detail' FontSize='10' TextWrapping='Wrap'" + TextBrush + "/></StackPanel>" +
        "<StackPanel Name='Keys' Grid.Column='1' Orientation='Horizontal' VerticalAlignment='Center'/>" +
        "<Border Name='Track' Grid.Row='1' Grid.ColumnSpan='2' Height='7' Margin='0,1,1,3' Background='{DynamicResource Brush.Window.BackgroundDark}'><Grid Name='Bar'><Grid.ColumnDefinitions><ColumnDefinition Width='0*'/><ColumnDefinition Width='0*'/><ColumnDefinition Width='0*'/><ColumnDefinition Width='1*'/></Grid.ColumnDefinitions></Grid></Border></Grid>";
    internal const string KeyXaml = "<StackPanel" + ToolUi.Ns + " Orientation='Horizontal' Margin='0,2,12,0'><Rectangle Name='Box' Width='8' Height='8' Margin='0,0,4,0' VerticalAlignment='Center'/><TextBlock Name='Text' FontSize='10'" + TextBrush + "/></StackPanel>";
    internal const string LabelXaml = "<TextBlock" + ToolUi.Ns + " FontSize='11' VerticalAlignment='Center' Margin='6,0,3,0'" + TextBrush + "/>";

    private static readonly string[] BarNames = { "waits", "flies to its launch point", "weapons in flight", "hit" };

    private sealed class CardView { internal Border Root; internal TextBlock Title, Sub; internal object Item; internal bool? On; }
    private sealed class RowView
    {
        internal StackPanel Root;
        internal Border Head, Track;
        internal Grid Line;
        internal TextBlock HeadText, Name, Detail, State, Rounds;
        internal Button One, All, Swap, Less, More, Fewer, Off;
        internal ColumnDefinition[] Bar;
        internal double[] Drawn;
        internal StrikeTone Tone = (StrikeTone)(-1);
        internal string Tip;
        internal object Item;
    }

    internal readonly Grid Root;
    private readonly Action<string, object> ask;
    private readonly WrapPanel targets;
    private readonly StackPanel unitPanel, planPanel, legend, apartKeys, whenKeys;
    private readonly TextBlock unitsHint, planHint, middle, end, status, note, apart, when;
    private StrikeTone noteTone = StrikeTone.Dim;
    private readonly ToggleButton ships, subs, air, deck, reachOnly, added, together, turn, atOnce, now, begin, hit;
    private readonly Button addTarget, clear, go;
    private readonly List<CardView> cards = new List<CardView>();
    private readonly List<RowView> units = new List<RowView>(), plan = new List<RowView>();
    private static SolidColorBrush[] bars;

    private static Brush Paint(int i)
    {
        if (bars == null) bars = new[] { Solid(0x5C, 0x62, 0x6B), Solid(0x6B, 0x86, 0xD6), Solid(0xD9, 0x9A, 0x36), Solid(0xFF, 0x7B, 0x6E) };
        return bars[i];
    }
    private static SolidColorBrush Solid(byte r, byte g, byte b) => new SolidColorBrush(Color.FromArgb(255, r, g, b));

    internal StrikePanel(Action<string, object> ask)
    {
        this.ask = ask;
        Root = ToolUi.Parse<Grid>(RootXaml);
        targets = ToolUi.Find<WrapPanel>(Root, "Targets");
        unitPanel = ToolUi.Find<StackPanel>(Root, "Units"); planPanel = ToolUi.Find<StackPanel>(Root, "Plan"); legend = ToolUi.Find<StackPanel>(Root, "Legend");
        unitsHint = ToolUi.Find<TextBlock>(Root, "UnitsHint"); planHint = ToolUi.Find<TextBlock>(Root, "PlanHint");
        middle = ToolUi.Find<TextBlock>(Root, "Middle"); end = ToolUi.Find<TextBlock>(Root, "End");
        status = ToolUi.Find<TextBlock>(Root, "Status"); note = ToolUi.Find<TextBlock>(Root, "Note");
        var unitScroll = ToolUi.Find<ScrollViewer>(Root, "UnitScroll"); var planScroll = ToolUi.Find<ScrollViewer>(Root, "PlanScroll");
        unitScroll.PreviewMouseWheel += (s, e) => ToolUi.Wheel(unitScroll, e);
        planScroll.PreviewMouseWheel += (s, e) => ToolUi.Wheel(planScroll, e);

        addTarget = Key("+ Add selected contact", "The contact selected on the map or in the contacts window becomes a target", "target");
        addTarget.Height = 34;
        targets.Children.Add(addTarget);

        var filters = ToolUi.Find<WrapPanel>(Root, "Filters");
        filters.Children.Add(ships = Switch("Ships", "Ships and units on land", "ships"));
        filters.Children.Add(subs = Switch("Submarines", "Your submarines", "subs"));
        filters.Children.Add(air = Switch("Aircraft", "Aircraft and helicopters in the air", "air"));
        filters.Children.Add(deck = Switch("On deck", "What waits on your carriers, ships and airfields", "deck"));
        filters.Children.Add(reachOnly = Switch("Can take part", "Leave out units that cannot reach the target or have no weapon for it", "reach"));
        filters.Children.Add(added = Switch("Already added", "Also list units that are in the plan for this target, to give them a second weapon", "added"));
        filters.Children.Add(Key("+ Selected unit", "Add your own unit that is selected on the map", "selected"));

        var timing = ToolUi.Find<WrapPanel>(Root, "Timing");
        timing.Children.Add(together = Switch("Arrive together", "The first rounds of all units arrive at one time", "together"));
        timing.Children.Add(turn = Switch("In turn", "At each target they arrive one after another, in the order of the list", "turn"));
        timing.Children.Add(atOnce = Switch("All targets at once", "On: every target is hit at the same time. Off: each as soon as it can be", "once"));
        apartKeys = new StackPanel { Orientation = Orientation.Horizontal };
        apartKeys.Children.Add(apart = ToolUi.Parse<TextBlock>(LabelXaml));
        apartKeys.Children.Add(Key("-", "5 seconds less between arrivals", "apart-"));
        apartKeys.Children.Add(Key("+", "5 seconds more between arrivals", "apart+"));
        timing.Children.Add(apartKeys);
        var start = ToolUi.Find<WrapPanel>(Root, "When");
        start.Children.Add(now = Switch("Start now", "The first order goes out when you press Start", "now"));
        start.Children.Add(begin = Switch("First order at", "Press Start and the plan waits: its first order goes out at the time you set", "begin"));
        start.Children.Add(hit = Switch("Hit at", "Press Start and the plan waits: the weapons arrive at the time you set", "hit"));
        whenKeys = new StackPanel { Orientation = Orientation.Horizontal };
        whenKeys.Children.Add(when = ToolUi.Parse<TextBlock>(LabelXaml));
        foreach (int m in new[] { 60, 10, 1 }) whenKeys.Children.Add(Step("-", m, "earlier"));
        foreach (int m in new[] { 1, 10, 60 }) whenKeys.Children.Add(Step("+", m, "later"));
        start.Children.Add(whenKeys);

        var key = ToolUi.Find<WrapPanel>(Root, "Key");
        for (int i = 0; i < BarNames.Length; i++)
        {
            var k = ToolUi.Parse<StackPanel>(KeyXaml);
            ToolUi.Find<Rectangle>(k, "Box").Fill = Paint(i);
            ToolUi.Find<TextBlock>(k, "Text").Text = BarNames[i];
            key.Children.Add(k);
        }

        var last = ToolUi.Find<StackPanel>(Root, "Go");
        last.Children.Add(clear = Key("Clear", "Empty the plan", "clear"));
        last.Children.Add(go = Key("Start", "Give each unit its order at the right moment", "go"));
        go.Height = 26; go.Padding = new Thickness(18, 0, 18, 0); go.FontSize = 13;
    }

    private Button Key(string text, string tip, string verb) => ToolUi.Button(text, tip, () => ask(verb, null));
    private Button Step(string sign, int minutes, string way) => ToolUi.Button(sign + (minutes == 60 ? "1 h" : minutes.ToString()), (minutes == 60 ? "One hour " : minutes == 1 ? "One minute " : minutes + " minutes ") + way, () => ask(way, minutes));
    private ToggleButton Switch(string text, string tip, string verb) => ToolUi.Toggle(text, tip, false, on => ask(verb, null));
    private static void Check(ToggleButton b, bool on) { if (b.IsChecked != on) b.IsChecked = on; }

    internal void Draw(StrikeScreen s)
    {
        Check(ships, s.Ships); Check(subs, s.Subs); Check(air, s.Air); Check(deck, s.Deck); Check(reachOnly, s.ReachOnly); Check(added, s.Added);
        Check(together, !s.InTurn); Check(turn, s.InTurn); Check(atOnce, s.AtOnce);
        Check(now, s.Timing == StrikeStart.Now); Check(begin, s.Timing == StrikeStart.Begin); Check(hit, s.Timing == StrikeStart.Hit);
        ToolUi.Show(atOnce, s.Cards.Count > 1);
        ToolUi.Show(apartKeys, s.InTurn);
        ToolUi.Set(apart, s.Apart); ToolUi.Set(when, s.When); ToolUi.Show(whenKeys, s.When.Length > 0);

        while (cards.Count < s.Cards.Count) { var c = NewCard(); targets.Children.Insert(cards.Count, c.Root); cards.Add(c); }
        for (int i = 0; i < cards.Count; i++)
        {
            var v = cards[i];
            ToolUi.Show(v.Root, i < s.Cards.Count);
            if (i >= s.Cards.Count) { v.Item = null; continue; }
            var c = s.Cards[i];
            v.Item = c.Item;
            ToolUi.Set(v.Title, c.Title); ToolUi.Set(v.Sub, c.Sub);
            if (v.On == c.On) continue;
            v.On = c.On;
            v.Title.Foreground = ToolUi.Side(ContactSide.Hostile);
            if (c.On) v.Root.BorderBrush = Paint(3); else v.Root.SetResourceReference(Border.BorderBrushProperty, "Brush.Border.Normal");
        }

        Rows(units, unitPanel, s.Units, false);
        Rows(plan, planPanel, s.Plan, true);
        ToolUi.Set(unitsHint, s.UnitsHint); ToolUi.Show(unitsHint, s.UnitsHint.Length > 0);
        ToolUi.Set(planHint, s.PlanHint); ToolUi.Show(planHint, s.PlanHint.Length > 0);
        ToolUi.Show(legend, s.End.Length > 0);
        ToolUi.Set(middle, s.Middle); ToolUi.Set(end, s.End);
        ToolUi.Set(status, s.Status);
        ToolUi.Set(note, s.Note); ToolUi.Show(note, s.Note.Length > 0);
        if (noteTone != s.NoteTone)
        {
            noteTone = s.NoteTone;
            if (noteTone == StrikeTone.Warn || noteTone == StrikeTone.Bad) note.Foreground = ToolUi.Side(noteTone == StrikeTone.Warn ? ContactSide.Unknown : ContactSide.Hostile);
            else note.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Foreground.Normal");
        }
        ToolUi.Set(go, s.Running ? "Stop" : "Start");
        ToolUi.Show(clear, s.CanClear);
    }

    private CardView NewCard()
    {
        var v = new CardView { Root = ToolUi.Parse<Border>(CardXaml) };
        v.Title = ToolUi.Find<TextBlock>(v.Root, "Title"); v.Sub = ToolUi.Find<TextBlock>(v.Root, "Sub");
        ToolUi.Find<StackPanel>(v.Root, "Off").Children.Add(ToolUi.Button("x", "Take this target out of the plan", () => ask("drop", v.Item)));
        v.Root.ToolTip = "Click it to choose units for it";
        v.Root.MouseLeftButtonDown += (s, e) => { ask("choose", v.Item); e.Handled = true; };
        return v;
    }

    private void Rows(List<RowView> pool, StackPanel into, List<StrikeRow> rows, bool planned)
    {
        while (pool.Count < rows.Count) { var n = new RowView { Root = new StackPanel() }; pool.Add(n); into.Children.Add(n.Root); }
        for (int i = 0; i < pool.Count; i++)
        {
            var v = pool[i];
            ToolUi.Show(v.Root, i < rows.Count);
            if (i >= rows.Count) { v.Item = null; continue; }
            var r = rows[i];
            v.Item = r.Item;
            if (r.Head != null && v.Head == null)
            {
                v.Head = ToolUi.Parse<Border>(HeadXaml);
                v.HeadText = ToolUi.Find<TextBlock>(v.Head, "Text");
                v.Root.Children.Add(v.Head);
            }
            if (r.Head == null && v.Line == null) { if (planned) PlanLine(v); else UnitLine(v); v.Root.Children.Add(v.Line); }
            if (v.Head != null) ToolUi.Show(v.Head, r.Head != null);
            if (v.Line != null) ToolUi.Show(v.Line, r.Head == null);
            if (r.Head != null) { ToolUi.Set(v.HeadText, r.Head); continue; }
            ToolUi.Set(v.Name, r.Name); ToolUi.Set(v.Detail, r.Detail);
            float shown = r.Faded ? 0.6f : 1f;
            if (v.Line.Opacity != shown) v.Line.Opacity = shown;
            if (v.Tip != r.Tip) { v.Tip = r.Tip; v.Name.ToolTip = v.Detail.ToolTip = r.Tip; }
            if (planned)
            {
                ToolUi.Set(v.Rounds, r.Rounds);
                ToolUi.Show(v.Less, r.Edit); ToolUi.Show(v.More, r.Edit); ToolUi.Show(v.Fewer, r.Fewer); ToolUi.Show(v.Off, r.Out);
                Tone(v, v.Detail, r.Tone);
                ToolUi.Show(v.Track, r.Bar != null);
                if (r.Bar != null) Fill(v, r.Bar);
                continue;
            }
            ToolUi.Set(v.State, r.State);
            Tone(v, v.State, r.Tone);
            ToolUi.Show(v.Swap, r.Swap); ToolUi.Show(v.One, r.One != null); ToolUi.Show(v.All, r.All != null);
            if (r.One != null) ToolUi.Set(v.One, r.One);
            if (r.All != null) ToolUi.Set(v.All, r.All);
        }
    }

    private static void Tone(RowView v, TextBlock t, StrikeTone tone)
    {
        if (v.Tone == tone) return;
        v.Tone = tone;
        if (tone == StrikeTone.Dim || tone == StrikeTone.Plain) t.SetResourceReference(TextBlock.ForegroundProperty, tone == StrikeTone.Dim ? "Brush.Foreground.Normal" : "Brush.Foreground.Highlight");
        else t.Foreground = ToolUi.Side(tone == StrikeTone.Good ? ContactSide.Neutral : tone == StrikeTone.Warn ? ContactSide.Unknown : ContactSide.Hostile);
    }

    private static void Fill(RowView v, double[] bar)
    {
        bool same = v.Drawn != null;
        for (int i = 0; same && i < 4; i++) same = Math.Abs(v.Drawn[i] - bar[i]) < 0.004;
        if (same) return;
        v.Drawn = bar;
        for (int i = 0; i < 4; i++) v.Bar[i].Width = new GridLength((float)bar[i], GridUnitType.Star);
    }

    private void UnitLine(RowView v)
    {
        v.Line = ToolUi.Parse<Grid>(UnitXaml);
        v.Name = ToolUi.Find<TextBlock>(v.Line, "Name"); v.Detail = ToolUi.Find<TextBlock>(v.Line, "Detail"); v.State = ToolUi.Find<TextBlock>(v.Line, "State");
        var keys = ToolUi.Find<StackPanel>(v.Line, "Keys");
        keys.Children.Add(v.Swap = ToolUi.Button("Weapon", "Another of its weapons suits this target too: show the next", () => ask("swap", v.Item)));
        keys.Children.Add(v.One = ToolUi.Button("Add", "Add one of them to the plan. An aircraft that is too far away flies nearer first", () => ask("one", v.Item)));
        keys.Children.Add(v.All = ToolUi.Button("Add all", "Add all of them that can take part", () => ask("all", v.Item)));
    }

    private void PlanLine(RowView v)
    {
        v.Line = ToolUi.Parse<Grid>(PlanXaml);
        v.Name = ToolUi.Find<TextBlock>(v.Line, "Name"); v.Detail = ToolUi.Find<TextBlock>(v.Line, "Detail"); v.Track = ToolUi.Find<Border>(v.Line, "Track");
        var keys = ToolUi.Find<StackPanel>(v.Line, "Keys");
        keys.Children.Add(v.Less = ToolUi.Button("-", "One round fewer from each", () => ask("round-", v.Item)));
        keys.Children.Add(v.Rounds = ToolUi.Parse<TextBlock>(LabelXaml));
        keys.Children.Add(v.More = ToolUi.Button("+", "One round more from each", () => ask("round+", v.Item)));
        keys.Children.Add(v.Fewer = ToolUi.Button("1 fewer", "Take one of these aircraft out", () => ask("fewer", v.Item)));
        keys.Children.Add(v.Off = ToolUi.Button("x", "Take this line out of the plan", () => ask("out", v.Item)));
        var bar = ToolUi.Find<Grid>(v.Line, "Bar");
        v.Bar = new[] { bar.ColumnDefinitions[0], bar.ColumnDefinitions[1], bar.ColumnDefinitions[2], bar.ColumnDefinitions[3] };
        for (int i = 0; i < 3; i++)
        {
            var b = new Border { Background = Paint(i) };
            if (i == 2) { b.BorderBrush = Paint(3); b.BorderThickness = new Thickness(0, 0, 2, 0); }
            Grid.SetColumn(b, i);
            bar.Children.Add(b);
        }
    }
}
