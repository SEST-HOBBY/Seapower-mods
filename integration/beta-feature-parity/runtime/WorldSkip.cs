using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Noesis;

namespace Sest.RuntimeFixes;

// "Forward a day" in Global Command Operations (owner, 1 Jan 2027: "being able
// to skip set time sets forward ... I like the forward a day").
//
// Dynamic Campaign Mod has a fast-forward of its own: FAST-FORWARD at the top
// right runs the campaign on to a date, stops for what needs the player and
// shows "While you were away" at the end. Nothing here moves the clock. This
// puts two buttons at the head of that menu:
//   Forward a day   the same hour tomorrow, in one press. An autosave is made first.
//   Go on to ...    to the hour that was chosen, after something stopped the run on
//                   the way; gone once that hour has come.
// A run begun with them lets the two kinds of news that DCM always stops for,
// though they ask nothing, wait for its end: a decoration and a newspaper. So
// does an order or operation that HQ only offers: it would lapse after twelve
// hours, so it is kept open until twelve hours after the run. An offer that
// cannot wait (a base or a landing to meet, a rescue) stops it, and all else does as the player has it under Options, and the contacts that the
// calm pace (WorldCalm.cs) leaves to commanders are settled as with the clock running.
//
// For GCO only. On a fault DCM's menu is as it was, with one log line.
internal static class WorldSkip
{
    private const string HarmonyId = "io.github.sest-hobby.world-skip", Feature = "the GCO forward a day";
    internal const string Menu = "FastForwardMenu.xaml", DayName = "MnoForwardADay", OnName = "MnoGoOn";
    internal const int Hours = 24;
    internal const double OfferHours = 12; // how long DCM keeps an offer of HQ's open

    private static bool on, stopped;
    internal static bool Running => on && !stopped;

    private static FieldInfo menuStart, menuSim, simState, stateNow, stateOrders, stateOperations, statePlayer, runSim, runStops;
    private static Offers orders, operations;
    private static PropertyInfo refusal;
    private static MethodInfo load, stopsOf, stops, autosave, end;
    private static object date, offer;
    private static object[] waits;
    private static Type menuType;

    // DCM's fields of an order or of an operation, and the kind that cannot wait.
    private sealed class Offers
    {
        internal FieldInfo Side, Status, Made, Lapses, Kind;
        internal object Offered, Urgent;
        internal Offers(Type t, string kind, string urgent)
        {
            Side = WorldScore.F(t, "SideId", typeof(string)); Status = WorldScore.F(t, "Status"); Made = WorldScore.F(t, "Offered", typeof(DateTime)); Lapses = WorldScore.F(t, "OfferLapses", typeof(DateTime)); Kind = WorldScore.F(t, kind);
            Offered = Enum.Parse(Status.FieldType, "Offered"); Urgent = Enum.Parse(Kind.FieldType, urgent);
        }
        internal bool Open(object o, string side) => (string)Side.GetValue(o) == side && Status.GetValue(o).Equals(Offered);
        internal bool Waits(object o) => !Kind.GetValue(o).Equals(Urgent) && Math.Abs(((DateTime)Lapses.GetValue(o) - (DateTime)Made.GetValue(o)).TotalHours - OfferHours) < 0.02; // another span is a time limit of its own, as a rescue has
    }

    private static bool starting;
    private static object ours;                 // the stops of the run begun here
    private static WeakReference campaign;      // and the campaign and hour it was for
    private static DateTime goal;

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, Feature, Install, Stop, onMainThread: true); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true; ours = null;
        Api.LogFailure("GCO forward a day stopped; Dynamic Campaign Mod's fast-forward menu is not changed", ex);
    }

    internal static void Bind(Assembly a)
    {
        const string Root = "DynamicCampaignMod.";
        Type D(string n) => Api.Type(a, Root + n);
        Type sim = D("Core.Sim.CampaignSim"), target = D("Core.Sim.FastForwardTarget"), stop = D("Core.State.FastForwardStop"), choice = D("Core.Sim.FastForwardStops"), run = D("Core.Sim.FastForward"), point = typeof(Nullable<>).MakeGenericType(D("Core.Geo.GeoPoint")), state = D("Core.State.CampaignState");
        menuType = D("UI.TopBar.FastForwardMenuViewModel");
        menuStart = WorldScore.F(menuType, "_start", typeof(Func<,,,>).MakeGenericType(target, typeof(DateTime?), typeof(int), typeof(string)));
        menuSim = WorldScore.F(menuType, "_sim", sim);
        refusal = menuType.GetProperty("Refusal", Api.All);
        if (refusal?.PropertyType != typeof(string) || refusal.GetSetMethod(true) == null) throw new MissingMemberException(menuType.FullName, "Refusal");
        simState = WorldScore.F(sim, "State", state); stateNow = WorldScore.F(state, "Now", typeof(DateTime));
        stopsOf = WorldScore.M(D("Game.Session.ModOptions"), "FastForwardStops", choice);
        stops = WorldScore.M(choice, "Stops", typeof(bool), stop);
        autosave = WorldScore.M(D("Game.Session.Saves"), "Autosave", typeof(void), typeof(string), typeof(bool), typeof(bool), typeof(bool));
        load = WorldScore.M(D("UI.Kit.XamlLoader"), "Load", typeof(FrameworkElement), typeof(string));
        if (!autosave.IsStatic || !load.IsStatic) throw new MissingMemberException("captured Saves.Autosave and XamlLoader.Load");
        runSim = WorldScore.F(run, "_sim", sim); runStops = WorldScore.F(run, "_stops", choice); end = WorldScore.M(run, "End", typeof(void), stop, typeof(string), point, typeof(int), typeof(string));
        stateOrders = WorldScore.F(state, "AdmiraltyOrders"); stateOperations = WorldScore.F(state, "Operations"); statePlayer = WorldScore.F(state, "PlayerSideId", typeof(string));
        orders = new Offers(D("Core.State.AdmiraltyOrder"), "Kind", "DefendBase"); operations = new Offers(D("Core.State.AdmiraltyOperation"), "Template", "CounterLanding");
        date = Enum.Parse(target, "Date"); offer = Enum.Parse(stop, "AdmiraltyOffer");
        waits = new[] { "Award", "News" }.Select(n => Enum.Parse(stop, n)).ToArray();
    }

    private static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO forward a day") is string refused)
        {
            Api.Log("GCO forward a day not installed: " + refused);
            return;
        }
        Bind(a);
        WorldNuclear.Ready(a);
        Api.Postfix(stopsOf, typeof(WorldSkip), nameof(AfterStopsOf), HarmonyId);
        Api.Postfix(stops, typeof(WorldSkip), nameof(AfterStops), HarmonyId);
        Api.Hooks(end, typeof(WorldSkip), nameof(BeforeEnd), null, HarmonyId);
        Api.Postfix(load, typeof(WorldSkip), nameof(AfterLoad), HarmonyId);
        on = true;
        Api.Log("GCO forward a day installed: FAST-FORWARD, at the top right");
    }

    // ---- The run ------------------------------------------------------------------

    private static object StateOf(object menu) => simState.GetValue(menuSim.GetValue(menu));

    // The hour a run that was stopped on the way was meant to reach; null = none, or it has come.
    internal static DateTime? Unfinished(object state) => campaign != null && ReferenceEquals(campaign.Target, state) && goal > (DateTime)stateNow.GetValue(state) ? goal : (DateTime?)null;

    // As one press of DCM's own "Go": its refusals are shown where it shows them.
    internal static void Run(object menu, bool goOn)
    {
        object state = StateOf(menu);
        DateTime now = (DateTime)stateNow.GetValue(state), until = goOn && Unfinished(state) is DateTime left ? left : now.AddHours(Hours);
        string why;
        starting = true; ours = null;
        try { why = (string)((Delegate)menuStart.GetValue(menu)).DynamicInvoke(date, (DateTime?)until, 0); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
        finally { starting = false; }
        refusal.SetValue(menu, why, null);
        if (why != null) return;
        campaign = new WeakReference(state); goal = until;
        // The run takes its first step on the next frame, so this is the campaign as it was.
        if (!goOn)
            try { autosave.Invoke(null, new object[] { "Autosave before going forward a day, " + now.ToString("d MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) + "Z", false, false, false }); }
            catch (TargetInvocationException ex) { Api.LogFailure("GCO forward a day: no autosave was made before it", ex.InnerException); }
        KeepOpen(Open(state), until);
    }

    internal static void AfterStopsOf(object __result) { if (starting && Running) ours = __result; }

    internal static void AfterStops(object __instance, object __0, ref bool __result)
    {
        if (__result && ours != null && Running && ReferenceEquals(__instance, ours) && waits.Contains(__0)) __result = false;
    }

    private static List<(Offers Of, object Offer)> Open(object state)
    {
        string side = (string)statePlayer.GetValue(state);
        return new[] { (Of: orders, All: stateOrders), (Of: operations, All: stateOperations) }.SelectMany(x => ((IEnumerable)x.All.GetValue(state)).Cast<object>().Where(o => x.Of.Open(o, side)).Select(o => (x.Of, o))).ToList();
    }

    private static void KeepOpen(List<(Offers Of, object Offer)> open, DateTime until)
    {
        DateTime keep = until.AddHours(OfferHours);
        foreach (var x in open.Where(x => x.Of.Waits(x.Offer) && (DateTime)x.Of.Lapses.GetValue(x.Offer) < keep)) x.Of.Lapses.SetValue(x.Offer, keep);
    }

    // Prefix on FastForward.End(why, ...): false = the run goes on.
    internal static bool BeforeEnd(object __instance, object __0)
    {
        if (ours == null || !Running || !offer.Equals(__0)) return true;
        try
        {
            if (!ReferenceEquals(runStops.GetValue(__instance), ours)) return true;
            object state = simState.GetValue(runSim.GetValue(__instance));
            var open = Open(state);
            DateTime now = (DateTime)stateNow.GetValue(state);
            // What was offered in this very minute is the reason for the stop.
            if (open.Any(x => (now - (DateTime)x.Of.Made.GetValue(x.Offer)).TotalMinutes <= 1.01 && !x.Of.Waits(x.Offer))) return true;
            KeepOpen(open, goal);
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }

    // ---- The menu -----------------------------------------------------------------

    internal static void AfterLoad(string __0, FrameworkElement __result)
    {
        if (!Running || __0 != Menu) return;
        try
        {
            if (!(__result is StackPanel panel)) throw new MissingMemberException("captured " + Menu + ": a StackPanel");
            var like = panel.Children.OfType<Button>().FirstOrDefault() ?? throw new MissingMemberException("captured " + Menu + ": its first button");
            Button Made(string name, string says, string tip, bool goOn)
            {
                var b = new Button { Name = name, Content = says, ToolTip = tip, Focusable = false, Height = like.Height, FontSize = like.FontSize, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
                b.SetResourceReference(Control.ForegroundProperty, "Brush.Foreground.Emphasis"); // as DCM's own buttons in this menu
                b.Click += (s, e) =>
                {
                    if (!Running || !menuType.IsInstanceOfType(panel.DataContext)) return;
                    try { Run(panel.DataContext, goOn); }
                    catch (Exception ex) { Stop(ex); }
                };
                return b;
            }
            var day = Made(DayName, "Forward a day", "Runs to the same hour tomorrow, unless something needs you first. An autosave is made before it.", false);
            var rest = Made(OnName, "Go on", "Something stopped you on the way: this goes on to the hour you had chosen", true);
            int at = panel.Children.IndexOf(like);
            panel.Children.Insert(at, day); panel.Children.Insert(at, rest);
            void Show()
            {
                try
                {
                    object state = Running && menuType.IsInstanceOfType(panel.DataContext) ? StateOf(panel.DataContext) : null;
                    bool here = state != null && WorldNuclear.InWorld(state) && !WorldNuclear.InTutorial(state);
                    day.Visibility = here ? Visibility.Visible : Visibility.Collapsed;
                    DateTime? left = here ? Unfinished(state) : null;
                    rest.Visibility = left != null ? Visibility.Visible : Visibility.Collapsed;
                    if (left != null) rest.Content = "Go on to " + MissileSite.At(left.Value);
                }
                catch (Exception ex) { Stop(ex); }
            }
            panel.DataContextChanged += (s, e) => Show();
            Show();
        }
        catch (Exception ex) { Stop(ex); }
    }
}
