using System;
using System.Collections.Generic;
using System.Linq;
using Noesis;
using SeaPower;

namespace Sest.RuntimeFixes;

// MNO's strike planner: rounds from several of the player's units timed to
// arrive at one contact together, or one after another. The player picks the
// contact and the shooters; the planner works out each flight time, waits and
// then gives each unit the game's ordinary engage order, the same one the
// attack menu gives (ObjectBase.InsertEngageTask). Everything after that order
// is the game's. Times are the mission's (StrikeRules.cs), so a pause or a
// faster clock keeps the plan.
internal static class StrikePlanner
{
    private const double Every = 0.5, OfferPause = 5;

    private sealed class Leg
    {
        internal ObjectBase Shooter;
        internal string AmmoId, Weapon, Issue = "";
        internal int Shots = 1, Rounds, Before, Fired;
        internal double Flight = double.NaN, OrderAt = double.NaN, HeldSince = double.NaN, LateBy;
        internal EngageTask Task;
        internal StrikeState State;
        internal bool InRange;
    }

    private const string RootXaml = "<Grid" + ToolUi.Ns + "><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>" +
        "<Border Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='0,0,0,1' Padding='5,3'><StackPanel>" +
        "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions><TextBlock Name='Target' FontSize='13' TextTrimming='CharacterEllipsis' VerticalAlignment='Center' Foreground='{DynamicResource Brush.Foreground.Highlight}'/><StackPanel Name='Pick' Grid.Column='1' Orientation='Horizontal'/></Grid>" +
        "<WrapPanel Name='Timing' Margin='0,2,0,0'/></StackPanel></Border>" +
        "<ScrollViewer Name='PlanScroll' Grid.Row='1' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'><StackPanel Name='Plan' Margin='4,2,4,2'/></ScrollViewer>" +
        "<Border Grid.Row='2' Background='{DynamicResource Brush.Window.Header}' Padding='5,2'><TextBlock Name='OfferHead' FontSize='11' Foreground='{DynamicResource Brush.Foreground.Highlight}'/></Border>" +
        "<ScrollViewer Name='OfferScroll' Grid.Row='3' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'><StackPanel Name='Offers' Margin='4,2,4,2'/></ScrollViewer>" +
        "<Border Grid.Row='4' Background='{DynamicResource Brush.Window.BackgroundDark}' BorderBrush='{DynamicResource Brush.Border.Normal}' BorderThickness='0,1,0,0' Padding='5,3'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
        "<TextBlock Name='Status' FontSize='11' TextWrapping='Wrap' VerticalAlignment='Center' Foreground='{DynamicResource Brush.Foreground.Normal}'/><StackPanel Name='Go' Grid.Column='1' Orientation='Horizontal'/></Grid></Border></Grid>";
    private const string LineXaml = "<Grid" + ToolUi.Ns + " Height='22'><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
        "<TextBlock Name='Text' FontSize='11' VerticalAlignment='Center' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Brush.Foreground.Normal}'/><StackPanel Name='Keys' Grid.Column='1' Orientation='Horizontal'/></Grid>";
    private const string LabelXaml = "<TextBlock" + ToolUi.Ns + " FontSize='11' VerticalAlignment='Center' Margin='6,0,4,0' Foreground='{DynamicResource Brush.Foreground.Normal}'/>";

    private sealed class LineView
    {
        internal Grid Root;
        internal TextBlock Text;
        internal Button Less, More, Act;
        internal object Item;
    }

    private static readonly MnoWindow window = new MnoWindow(new MnoStrikeViewModel(), "strike-window.txt",
        () => new CostWindowState { X = 790, Y = 110, Width = 620, Height = 520, DefaultWidth = 620, DefaultHeight = 520, MinWidth = 460, MinHeight = 340 },
        Build, Dropped, () => open = false);

    private static bool open, running, inTurn, dirty;
    private static double lead = StrikeRules.DefaultLead, spacing = 10, arrival = double.NaN, nextDraw, nextOffer, nextCheck;
    private static ObjectBase target;
    private static string targetName = "";
    private static readonly List<Leg> legs = new List<Leg>();
    private static Queue<ObjectBase> offerLeft;
    private static readonly List<ReachRow> found = new List<ReachRow>();
    private static List<ReachRow> offers = new List<ReachRow>();
    private static string message = "";
    private static Action asked;

    private static StackPanel plan, offerPanel;
    private static TextBlock targetText, offerHead, status, leadText, spacingText;
    private static Button go, clear;
    private static ToggleButton together, turn;
    private static readonly List<LineView> planPool = new List<LineView>(), offerPool = new List<LineView>();

    internal static bool IsOpen => open;
    internal static void Toggle() { open = !open; dirty = true; if (open && target == null) Aim(ContactsWindow.Chosen); }

    // From the contacts window's button.
    internal static void Plan(ObjectBase contact) { open = true; dirty = true; Aim(contact); }

    internal static void Reset()
    {
        open = running = false; target = null; targetName = ""; legs.Clear(); offers.Clear(); found.Clear(); offerLeft = null; asked = null; message = ""; arrival = double.NaN;
        window.Close();
    }

    private static double Mission => GameTime.missionElapsedTime;

    private static void Aim(ObjectBase contact)
    {
        if (running) { message = "Stop the running plan before choosing another contact."; dirty = true; return; }
        var v = TacticalPicture.Contact(contact);
        if (v == null) { if (target == null) message = "Select a contact on the map or in the contacts window first."; dirty = true; return; }
        if (!ReferenceEquals(target, contact)) { legs.Clear(); offers.Clear(); found.Clear(); offerLeft = null; nextOffer = 0; }
        target = contact;
        targetName = TacticalPicture.Label(v);
        message = "";
        dirty = true;
    }

    internal static void Tick(double now)
    {
        var ask = asked;
        asked = null;
        ask?.Invoke();
        // A running plan goes on with the window closed.
        if (target != null && (Mission >= nextCheck || Mission < nextCheck - 5))
        {
            nextCheck = Mission + (running ? 0.5 : 1);
            Check();
        }
        if (!window.Tick(open, now)) return;
        if (!running) StepOffers(now);
        if (!dirty && now < nextDraw) return;
        dirty = false;
        nextDraw = now + Every;
        Draw();
    }

    private static void Check()
    {
        var v = TacticalPicture.Contact(target);
        if (v == null)
        {
            if (target == null) return;
            foreach (var l in legs) Follow(l);
            message = "The contact is gone from the plot." + (legs.Any(l => l.State == StrikeState.Waiting) ? " The orders still to come were not given." : "");
            foreach (var l in legs) if (l.State == StrikeState.Waiting) l.State = StrikeState.NotFired;
            running = false; target = null; targetName = "";
            offers.Clear(); offerLeft = null;
            dirty = true;
            return;
        }
        targetName = TacticalPicture.Label(v);
        foreach (var l in legs)
        {
            Follow(l);
            if (l.State != StrikeState.Planned && l.State != StrikeState.Waiting) continue;
            var shot = TacticalPicture.Ours(l.Shooter) ? TacticalPicture.Shot(l.Shooter, v, l.AmmoId) : null;
            if (shot == null) { l.State = StrikeState.NotFired; l.Issue = "unit lost"; continue; }
            l.InRange = shot.InRange; l.Issue = shot.Issue; l.Rounds = shot.Rounds;
            if (!double.IsNaN(shot.Flight)) l.Flight = shot.Flight;
        }
        if (!running) { Schedule(Mission); return; }
        for (int i = 0; i < legs.Count; i++)
        {
            var l = legs[i];
            if (l.State != StrikeState.Waiting) continue;
            l.OrderAt = StrikeRules.OrderAt(arrival, StrikeRules.Offset(i, inTurn, spacing), l.Flight);
            if (Mission < l.OrderAt) continue;
            if (!l.InRange || l.Rounds <= 0)
            {
                if (double.IsNaN(l.HeldSince)) l.HeldSince = Mission;
                if (Mission - l.HeldSince > StrikeRules.RangeGrace) l.State = l.Rounds <= 0 ? StrikeState.NotFired : StrikeState.OutOfRange;
                continue;
            }
            Order(l);
        }
        if (legs.All(l => StrikeRules.Done(l.State)))
        {
            running = false;
            message = legs.All(l => l.State == StrikeState.Away) ? "All orders carried out." : "Finished; some orders were not carried out.";
            dirty = true;
        }
    }

    // The game's own engage order, as its attack menu gives it.
    private static void Order(Leg l)
    {
        l.LateBy = Mission - l.OrderAt;
        l.Shots = Math.Min(l.Shots, l.Rounds);
        l.Before = l.Shooter.getAmmunitionAmountByName(l.AmmoId);
        l.Task = l.Shooter.InsertEngageTask(l.AmmoId, target, UnityEngine.Vector3.zero, l.Shots, l.Shooter.GetEngagePriority(target), false, false, false);
        l.State = StrikeState.Ordered;
        dirty = true;
    }

    private static void Follow(Leg l)
    {
        if (l.State != StrikeState.Ordered && l.State != StrikeState.Firing) return;
        if (!TacticalPicture.Alive(l.Shooter)) { l.State = l.Fired > 0 ? StrikeState.Away : StrikeState.NotFired; return; }
        l.Fired = Math.Max(l.Fired, l.Before - l.Shooter.getAmmunitionAmountByName(l.AmmoId));
        l.State = StrikeRules.After(l.Shooter._currentEngageTasks.Contains(l.Task), l.Fired, l.Shots);
    }

    private static void Schedule(double t)
    {
        arrival = StrikeRules.Arrival(t, legs.Select(l => l.Flight).ToList(), legs.Select((l, i) => StrikeRules.Offset(i, inTurn, spacing)).ToList(), lead);
    }

    private static void Start()
    {
        if (running || target == null) return;
        foreach (var l in legs) { l.State = StrikeState.Planned; l.Fired = 0; l.Task = null; l.HeldSince = double.NaN; l.LateBy = 0; }
        Check();
        if (target == null || legs.Count == 0) { if (legs.Count == 0) message = "Add at least one weapon below."; return; }
        var bad = legs.FirstOrDefault(l => l.State == StrikeState.NotFired || !l.InRange || l.Rounds <= 0 || double.IsNaN(l.Flight));
        if (bad != null) { message = (bad.Shooter != null ? bad.Shooter.DisplayNameShort : "One unit") + " cannot take part now (" + (bad.Issue.Length > 0 ? bad.Issue : bad.Rounds <= 0 ? "no rounds" : "flight time not known") + "). Remove it or wait."; dirty = true; return; }
        Schedule(Mission);
        foreach (var l in legs) l.State = StrikeState.Waiting;
        running = true;
        message = "";
        dirty = true;
    }

    // Stop gives no more orders and takes back those of which nothing has fired.
    private static void Stop()
    {
        if (!running) return;
        foreach (var l in legs)
        {
            Follow(l);
            if (l.State == StrikeState.Ordered && l.Task != null && TacticalPicture.Alive(l.Shooter)) l.Shooter.RemoveEngageTask(l.Task);
            if (l.State == StrikeState.Waiting || l.State == StrikeState.Ordered) l.State = StrikeState.NotFired;
        }
        running = false;
        message = "Stopped.";
        dirty = true;
    }

    // One unit a tick; the list below changes once a round is complete.
    private static void StepOffers(double now)
    {
        var v = TacticalPicture.Contact(target);
        if (v == null) return;
        if (offerLeft == null)
        {
            if (now < nextOffer) return;
            offerLeft = new Queue<ObjectBase>(TacticalPicture.Shooters());
            found.Clear();
        }
        if (offerLeft.Count > 0)
        {
            var u = offerLeft.Dequeue();
            if (TacticalPicture.Ours(u)) found.AddRange(TacticalPicture.Reach(u, v));
        }
        if (offerLeft.Count > 0) return;
        offers = found.OrderByDescending(r => r.InRange).ThenBy(r => r.InRange ? 0 : r.RangeNm - r.MaxNm).ThenBy(r => r.Weapon).Take(60).ToList();
        offerLeft = null;
        nextOffer = now + OfferPause;
        dirty = true;
    }

    private static void Add(ReachRow r)
    {
        if (running || r?.Shooter == null) return;
        if (legs.Any(l => ReferenceEquals(l.Shooter, r.Shooter) && l.AmmoId == r.AmmoId)) return;
        legs.RemoveAll(l => StrikeRules.Done(l.State));      // an earlier plan's
        legs.Add(new Leg { Shooter = r.Shooter, AmmoId = r.AmmoId, Weapon = r.Weapon, Flight = r.Flight, InRange = r.InRange, Issue = r.Issue, Rounds = r.Rounds });
        message = "";
        Schedule(Mission);
        dirty = true;
    }

    private static void Shots(Leg l, int by)
    {
        if (running || l == null) return;
        l.Shots = Math.Max(1, Math.Min(Math.Max(1, l.Rounds), l.Shots + by));
        dirty = true;
    }

    private static FrameworkElement Build()
    {
        var root = ToolUi.Parse<Grid>(RootXaml);
        plan = ToolUi.Find<StackPanel>(root, "Plan"); offerPanel = ToolUi.Find<StackPanel>(root, "Offers");
        targetText = ToolUi.Find<TextBlock>(root, "Target"); offerHead = ToolUi.Find<TextBlock>(root, "OfferHead"); status = ToolUi.Find<TextBlock>(root, "Status");
        foreach (string n in new[] { "PlanScroll", "OfferScroll" })
        {
            var s = ToolUi.Find<ScrollViewer>(root, n);
            s.PreviewMouseWheel += (o, e) => ToolUi.Wheel(s, e);
        }
        ToolUi.Find<StackPanel>(root, "Pick").Children.Add(ToolUi.Button("Use selected contact", "The contact selected in the contacts window or on the map", () => asked += () => Aim(ContactsWindow.Chosen)));
        var timing = ToolUi.Find<WrapPanel>(root, "Timing");
        timing.Children.Add(together = ToolUi.Toggle("Arrive together", "All first rounds arrive at one time", !inTurn, on => asked += () => Mode(false)));
        timing.Children.Add(turn = ToolUi.Toggle("In turn", "They arrive one after another, in the order of the list", inTurn, on => asked += () => Mode(true)));
        timing.Children.Add(spacingText = ToolUi.Parse<TextBlock>(LabelXaml));
        timing.Children.Add(ToolUi.Button("-", "5 seconds less between arrivals", () => asked += () => Time(ref spacing, -5, StrikeRules.MaxSpacing)));
        timing.Children.Add(ToolUi.Button("+", "5 seconds more between arrivals", () => asked += () => Time(ref spacing, 5, StrikeRules.MaxSpacing)));
        timing.Children.Add(leadText = ToolUi.Parse<TextBlock>(LabelXaml));
        timing.Children.Add(ToolUi.Button("-", "Start 5 seconds sooner", () => asked += () => Time(ref lead, -5, StrikeRules.MaxLead)));
        timing.Children.Add(ToolUi.Button("+", "Start 5 seconds later", () => asked += () => Time(ref lead, 5, StrikeRules.MaxLead)));
        var end = ToolUi.Find<StackPanel>(root, "Go");
        end.Children.Add(clear = ToolUi.Button("Clear", "Empty the plan", () => asked += () => { if (!running) { legs.Clear(); message = ""; dirty = true; } }));
        end.Children.Add(go = ToolUi.Button("Start", "Give each unit its order at the right moment", () => asked += () => { if (running) Stop(); else Start(); }));
        dirty = true;
        return root;
    }

    private static void Mode(bool one) { if (!running) inTurn = one; if (!running) Schedule(Mission); dirty = true; }
    private static void Time(ref double value, double by, double max) { if (!running) value = StrikeRules.Step(value, by, max); dirty = true; }

    private static void Dropped()
    {
        plan = offerPanel = null; targetText = offerHead = status = leadText = spacingText = null; go = clear = null; together = turn = null;
        planPool.Clear();
        offerPool.Clear();
    }

    private static LineView Line(StackPanel into, bool planned)
    {
        var v = new LineView { Root = ToolUi.Parse<Grid>(LineXaml) };
        v.Text = ToolUi.Find<TextBlock>(v.Root, "Text");
        var keys = ToolUi.Find<StackPanel>(v.Root, "Keys");
        if (planned)
        {
            keys.Children.Add(v.Less = ToolUi.Button("-", "One round fewer", () => asked += () => Shots(v.Item as Leg, -1)));
            keys.Children.Add(v.More = ToolUi.Button("+", "One round more", () => asked += () => Shots(v.Item as Leg, 1)));
            keys.Children.Add(v.Act = ToolUi.Button("Remove", "Take it out of the plan", () => asked += () => { if (!running && v.Item is Leg l) { legs.Remove(l); dirty = true; } }));
        }
        else keys.Children.Add(v.Act = ToolUi.Button("Add", "Add it to the plan", () => asked += () => Add(v.Item as ReachRow)));
        into.Children.Add(v.Root);
        return v;
    }

    private static void Draw()
    {
        ToolUi.Set(targetText, target == null ? "No contact chosen" : "Target: " + targetName);
        if (together.IsChecked != !inTurn) together.IsChecked = !inTurn;
        if (turn.IsChecked != inTurn) turn.IsChecked = inTurn;
        ToolUi.Set(spacingText, "Apart " + spacing.ToString("0") + " s");
        ToolUi.Set(leadText, "First order in " + lead.ToString("0") + " s");
        while (planPool.Count < legs.Count) planPool.Add(Line(plan, true));
        for (int i = 0; i < planPool.Count; i++)
        {
            var v = planPool[i];
            ToolUi.Show(v.Root, i < legs.Count);
            if (i >= legs.Count) { v.Item = null; continue; }
            var l = legs[i];
            v.Item = l;
            string state = StrikeRules.Text(l.State, l.OrderAt - Mission, l.Fired, l.Shots, l.LateBy);
            if (l.State == StrikeState.Planned || l.State == StrikeState.Waiting && !l.InRange) state = l.InRange ? "flight " + TacticalRules.Clock(l.Flight) : l.Issue.Length > 0 ? l.Issue : "out of range";
            ToolUi.Set(v.Text, (i + 1) + ". " + (l.Shooter != null ? l.Shooter.DisplayNameShort : "lost unit") + ": " + l.Shots + " x " + l.Weapon + ", " + state);
            ToolUi.Show(v.Less, !running); ToolUi.Show(v.More, !running); ToolUi.Show(v.Act, !running);
        }
        ToolUi.Set(offerHead, running ? "The plan is running" : target == null ? "Weapons that can reach the contact" : offers.Count == 0 ? (offerLeft != null || nextOffer == 0 ? "Checking your units..." : "None of your units carries a weapon for it") : "Weapons that can reach the contact");
        int n = running ? 0 : offers.Count;
        while (offerPool.Count < n) offerPool.Add(Line(offerPanel, false));
        for (int i = 0; i < offerPool.Count; i++)
        {
            var v = offerPool[i];
            ToolUi.Show(v.Root, i < n);
            if (i >= n) { v.Item = null; continue; }
            var r = offers[i];
            v.Item = r;
            ToolUi.Set(v.Text, (r.Shooter != null ? r.Shooter.DisplayNameShort : "") + ": " + r.Weapon + " (" + r.Rounds + "), " + (r.InRange ? "flight " + TacticalRules.Clock(r.Flight) : r.Issue));
            float o = r.InRange ? 1f : 0.65f;
            if (v.Text.Opacity != o) v.Text.Opacity = o;
        }
        ToolUi.Set(go, running ? "Stop" : "Start");
        ToolUi.Show(clear, !running && legs.Count > 0);
        string line = message;
        if (line.Length == 0 && legs.Count > 0 && !double.IsNaN(arrival))
            line = running ? "First arrival in " + TacticalRules.Clock(Math.Max(0, arrival - Mission)) : "If started now, first arrival in " + TacticalRules.Clock(arrival - Mission) + ". Cost " + Cost();
        else if (line.Length == 0) line = target == null ? "Select a contact on the map or in the contacts window, then press Use selected contact." : "Add weapons from the list, then press Start.";
        ToolUi.Set(status, line);
    }

    private static CombatPrices prices;
    private static string Cost()
    {
        try
        {
            if (prices == null) prices = CampaignCosts.Catalogue();
            var sum = new CombatAmount();
            foreach (var l in legs) sum.Add(prices.Read("weapon", l.AmmoId, "ammunition"), l.Shots);
            return sum.Text;
        }
        catch (Exception) { return "not known"; }
    }
}
