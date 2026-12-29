using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;
using UniRx;
using UnityEngine;

namespace Sest.RuntimeFixes;

// "Resupply at sea" in the right-click menu of a ship that needs fuel or
// ammunition (owner, 29 Dec 2026: the order should work like aircraft
// refuelling, from the unit that is empty). MNO only gives the order; the
// rendezvous, the station alongside and the transfer are [CT] UNREP's own
// (AGM-114, Workshop 3817593145 and 3864104394). Without it there is no entry.
//
// In [CT] UNREP the order starts at the supply ship: a switch on its Supplies
// tab that starts off, then a queue on another tab, and a supply ship that
// follows in a formation is refused. The entry does those steps: it switches
// UNREP on for the supply ship, takes it out of its formation, gets it under
// way if it is stopped, and queues the visit. When its last visit ends it goes
// back to its old station and speed, unless the player gave it other orders.
//
// [CT] UNREP offers other mods questions but no way to queue, so its internal
// members are looked up by name, all of them before the first entry shows
// (0.2.20 and 0.2.24, ResupplyMenuTests). If one is missing, or on any fault,
// the entry stays away and everything is as without it. A menu that already has an
// entry of this name is left alone, so an entry of [CT] UNREP's own wins.
internal static class ResupplyMenu
{
    private const string HarmonyId = "io.github.sest-hobby.resupply-menu";
    internal const string Title = "Resupply at sea";
    private const float Knots = 8;

    private static bool stopped, looked;
    private static Unrep unrep;
    private static double next;
    private static readonly List<Absence> away = new List<Absence>();
    private static readonly List<object> ordered = new List<object>();

    // A supply ship taken out of its formation, or started, for its visits.
    private sealed class Absence
    {
        internal Vessel Ship;
        internal UnitFormation Formation;
        internal Vector3 Station;
        internal bool Left, Started;
        internal SpeedRequest Before, Command;
    }

    internal static HookPlan[] Plan(Assembly game)
    {
        var menu = typeof(TrulyObservableCollection<ContextMenuItem>);
        return new[]
        {
            new HookPlan(Api.Method(Api.Type(game, "SeapowerUI.ViewModels.ObjectBaseViewModel"), "GetContextMenuItems", menu), typeof(ResupplyMenu), null, nameof(AfterOwnMenu), null, null),
            new HookPlan(Api.Method(Api.Type(game, "SeapowerUI.MapUnitViewModel"), "GetContextMenuItems", menu), typeof(ResupplyMenu), null, nameof(AfterMapMenu), null, null)
        };
    }

    internal static void Install(Assembly game)
    {
        foreach (var h in Plan(game)) h.Apply(HarmonyId);
    }

    private static void Stop(Exception ex)
    {
        stopped = true;
        away.Clear(); ordered.Clear();
        Api.LogFailure("right-click resupply stopped; [CT] UNREP's own tabs work as before", ex);
    }

    internal static void Reset() { away.Clear(); ordered.Clear(); next = 0; }

    internal static void AfterOwnMenu(ObjectBaseViewModel __instance, TrulyObservableCollection<ContextMenuItem> __result) => Add(__instance?._objectBase, __result);
    internal static void AfterMapMenu(MapUnitViewModel __instance, TrulyObservableCollection<ContextMenuItem> __result) => Add(__instance?.Unit?.BaseObject, __result);

    // Looked for at the first menu of a mission, when every mod has been loaded.
    private static bool Ready()
    {
        if (looked) return unrep != null;
        looked = true;
        var a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == "UNREP" && x.GetType("UNREP.SupplyTransfers", false) != null);
        if (a == null) return false;
        try { unrep = new Unrep(a); Api.Log("right-click resupply on, through [CT] UNREP " + a.GetName().Version); }
        catch (Exception ex) { Api.LogFailure("right-click resupply left out: this [CT] UNREP is not one MNO knows", ex); }
        return unrep != null;
    }

    private static void Add(ObjectBase unit, TrulyObservableCollection<ContextMenuItem> menu)
    {
        if (stopped || menu == null) return;
        try
        {
            if (!(unit is Vessel || unit is Submarine) || !TacticalPicture.Playing || !TacticalPicture.Ours(unit) || !unit.AcceptsOrdersFromPlayer || unit._obp == null || !Ready()) return;
            if (menu.Any(i => i?.Label is string label && label.IndexOf(Title, StringComparison.OrdinalIgnoreCase) >= 0)) return;
            var items = new TrulyObservableCollection<ContextMenuItem>();
            var running = unrep.Jobs().Where(j => !unrep.Finished(j)).ToList();
            foreach (var job in running)
            {
                ObjectBase source = unrep.Source(job), target = unrep.Target(job);
                bool gives = ReferenceEquals(source, unit);
                if (!gives && !ReferenceEquals(target, unit)) continue;
                items.Add(Text((gives ? "To " + target.getName() : "From " + source.getName()) + ": " + unrep.State(job)));
                var ending = job;
                items.Add(new ContextMenuItem(gives ? "Cancel the visit of " + target.getName() : "Cancel this resupply", null, Do(() => unrep.Cancel(ending))));
            }
            if (!running.Any(j => ReferenceEquals(unrep.Target(j), unit)) && (unit is Vessel || unrep.TakesSubmarines)) Suppliers(unit, running, items);
            if (items.Count > 0) menu.Add(new ContextMenuItem(Title, items));
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Suppliers(ObjectBase unit, List<object> running, TrulyObservableCollection<ContextMenuItem> items)
    {
        var ships = unit._taskforce._taskforceUnits.OfType<Vessel>()
            .Where(s => !ReferenceEquals(s, unit) && TacticalPicture.Alive(s) && s._obp != null && s.AcceptsOrdersFromPlayer && unrep.Supplies(s))
            .Select(s => new { Ship = s, Nm = Vector3.Distance(s.transform.position, unit.transform.position) * TacticalRules.NmPerUnit })
            .OrderBy(s => s.Nm).Take(8).ToList();
        foreach (var s in ships)
        {
            var source = s.Ship;
            string gives = ResupplyRules.Gives(unrep.Offers(unrep.Plan(source, unit)));
            string refused = gives.Length == 0 ? "nothing this ship needs"
                : running.Any(j => ReferenceEquals(unrep.Target(j), source) || ReferenceEquals(unrep.Source(j), unit)) ? "busy with another transfer"
                : !unrep.Surfaced(unit) ? "surface the submarine first" : null;
            string text = ResupplyRules.Entry(source.getName(), s.Nm, gives, refused, source.IsFormationWingman, Stopped(source));
            items.Add(refused != null ? Text(text) : new ContextMenuItem(text, null, Do(() => Order(source, unit))));
        }
    }

    // Ordered to stand still: also a ship that has just left its formation without a speed of its own.
    private static bool Stopped(Vessel s) => (s.SpeedCommand.Value?.GetDemandedSpeedInKnots(s) ?? 0) < ResupplyRules.UnderwayKnots;
    private static ContextMenuItem Text(string text) => new ContextMenuItem(text, null, null, new ReactiveProperty<bool>(false).ToReadOnlyReactiveProperty());
    private static DelegateCommand Do(Action act) => new DelegateCommand((Action<object>)(_ => { if (stopped) return; try { act(); } catch (Exception ex) { Stop(ex); } }));
    private static void Tell(ObjectBase unit, string text) => Globals._mainGameViewModel?.RaiseAlert(unit, BaseAlertRules.Plain(text));

    private static void Order(Vessel source, ObjectBase target)
    {
        if (!TacticalPicture.Playing || !TacticalPicture.Ours(source) || !TacticalPicture.Ours(target)) return;
        unrep.SwitchOn(source);
        object job = unrep.Plan(source, target);
        unrep.Tick(job);
        var gone = away.FirstOrDefault(a => ReferenceEquals(a.Ship, source));
        bool added = gone == null;
        if (added) gone = new Absence { Ship = source };
        if (source.IsFormationWingman)
        {
            gone.Formation = source.Formation;
            gone.Station = source.Formation.GetStationForUnit(source).StationPosition;
            gone.Left = true;
            source.Formation.DetachUnit(source);
        }
        string answer = unrep.Queue(job);
        if (unrep.Finished(job))
        {
            if (added) Return(gone);
            Tell(target, target.getName() + " cannot resupply from " + source.getName() + ": " + ResupplyRules.Say(answer) + ".");
            return;
        }
        if (Stopped(source) && !gone.Started)
        {
            gone.Before = source.Speed.Request;
            gone.Command = SpeedRequest.Knots(Knots);
            gone.Started = true;
            source.SetSpeedCommand(gone.Command);
        }
        if (added && (gone.Left || gone.Started)) away.Add(gone);
        if (!ordered.Contains(job)) ordered.Add(job);
        Tell(target, target.getName() + " goes alongside " + source.getName() + " to resupply.");
    }

    // Once a second while a mission runs.
    internal static void Tick(double now)
    {
        if (stopped || unrep == null || now < next || away.Count == 0 && ordered.Count == 0) return;
        next = now + 1;
        try
        {
            foreach (var job in ordered.Where(j => unrep.Finished(j)).ToList())
            {
                ordered.Remove(job);
                var target = unrep.Target(job);
                if (TacticalPicture.Alive(target)) Tell(target, target.getName() + ", resupply: " + unrep.State(job) + ".");
            }
            var busy = unrep.Jobs().Where(j => !unrep.Finished(j)).Select(unrep.Source).ToList();
            foreach (var a in away.Where(a => !busy.Any(b => ReferenceEquals(b, a.Ship))).ToList())
            {
                away.Remove(a);
                Return(a);
            }
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Return(Absence a)
    {
        bool alive = TacticalPicture.Alive(a.Ship);
        if (alive && a.Started && a.Ship.Speed.Request.Equals(a.Command)) a.Ship.SetSpeedCommand(a.Before);
        bool leader = a.Formation?.LeaderStation != null && TacticalPicture.Alive(a.Formation.LeaderStation.UnitObject);
        if (!ResupplyRules.Rejoin(a.Left, alive, alive && a.Ship.Formation != null, leader, alive && a.Ship.ExportWaypoints().Count > 0)) return;
        a.Formation.AddUnit(a.Ship);
        var station = a.Formation.GetStationForUnit(a.Ship);
        if (station == null) return;
        station.StationPosition = a.Station;
        a.Formation.ReturnToFormation(a.Ship);
    }

    // [CT] UNREP's members, by name. The constructor throws on the first one missing.
    internal sealed class Unrep
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly MethodInfo policyFor, enable, plan, queue, cancel, pools, quantity, surfaced;
        private readonly PropertyInfo on, source, target, supplies, finished, state, enabled, available, delivery, key, whole;
        private readonly FieldInfo jobs;
        private readonly bool startsTicked;
        internal bool TakesSubmarines { get; }

        internal Unrep(Assembly a)
        {
            Type T(string n) => a.GetType("UNREP." + n, true);
            Type policy = T("SupplyPolicy"), transfers = T("SupplyTransfers"), transfer = T("SupplyTransfer"), supply = T("UnrepSupply"), stock = T("SupplyStock");
            policyFor = M(policy, "For", policy, typeof(Vessel));
            enable = M(policy, "Enable", typeof(void), typeof(Vessel), typeof(bool), typeof(bool));
            on = P(policy, "Unrep", typeof(bool));
            // 0.2.24 takes submarines too, and starts with every supply ticked.
            TakesSubmarines = transfers.GetMethod("Plan", All, null, new[] { typeof(Vessel), typeof(ObjectBase) }, null) != null;
            startsTicked = TakesSubmarines;
            Type receiver = TakesSubmarines ? typeof(ObjectBase) : typeof(Vessel);
            plan = M(transfers, "Plan", transfer, typeof(Vessel), receiver);
            queue = M(transfers, "Queue", typeof(string), transfer, typeof(double?));
            surfaced = TakesSubmarines ? M(transfers, "Surfaced", typeof(bool), typeof(ObjectBase)) : null;
            jobs = transfers.GetField("Jobs", All) ?? throw new MissingFieldException(transfers.FullName, "Jobs");
            cancel = M(transfer, "Cancel", typeof(void));
            source = P(transfer, "Source", typeof(Vessel));
            target = P(transfer, "Target", receiver);
            supplies = P(transfer, "Supplies", null);
            finished = P(transfer, "Finished", typeof(bool));
            state = P(transfer, "State", typeof(string));
            enabled = P(supply, "Enabled", typeof(bool));
            available = P(supply, "Available", typeof(double));
            delivery = P(supply, "Delivery", stock);
            key = P(stock, "Key", typeof(string));
            whole = P(stock, "Whole", typeof(bool));
            pools = M(T("AmmunitionPools"), "For", null, typeof(Vessel));
            quantity = M(T("SupplyTuning"), "ShipQuantity", typeof(double?), TakesSubmarines ? typeof(ObjectBase) : typeof(Vessel), typeof(string));
        }

        private static MethodInfo M(Type t, string name, Type returns, params Type[] takes)
        {
            var m = t.GetMethod(name, All, null, takes, null);
            if (m == null || returns != null && m.ReturnType != returns) throw new MissingMethodException(t.FullName, name);
            return m;
        }

        private static PropertyInfo P(Type t, string name, Type type)
        {
            var p = t.GetProperty(name, All);
            if (p == null || type != null && p.PropertyType != type) throw new MissingMemberException(t.FullName, name);
            return p;
        }

        internal List<object> Jobs() => ((IEnumerable)jobs.GetValue(null)).Cast<object>().ToList();
        internal ObjectBase Source(object job) => (ObjectBase)source.GetValue(job, null);
        internal ObjectBase Target(object job) => (ObjectBase)target.GetValue(job, null);
        internal bool Finished(object job) => (bool)finished.GetValue(job, null);
        internal string State(object job) => (string)state.GetValue(job, null);
        internal void Cancel(object job) => cancel.Invoke(job, null);
        internal object Plan(Vessel from, ObjectBase to) => plan.Invoke(null, new object[] { from, to });
        internal string Queue(object job) => (string)queue.Invoke(null, new object[] { job, null });
        internal bool Surfaced(ObjectBase unit) => surfaced == null || (bool)surfaced.Invoke(null, new object[] { unit });
        internal bool Supplies(Vessel ship) => ship._obp._supplySystems.Count > 0 || ((ICollection)pools.Invoke(null, new object[] { ship })).Count > 0
            || ((double?)quantity.Invoke(null, new object[] { ship, "CargoFuelCapacityKg" }) ?? 0) > 0;

        internal void SwitchOn(Vessel ship)
        {
            object policy = policyFor.Invoke(null, new object[] { ship });
            if (!(bool)on.GetValue(policy, null)) enable.Invoke(policy, new object[] { ship, false, true });
        }

        internal IEnumerable<ResupplyRules.Offer> Offers(object job) => ((IEnumerable)supplies.GetValue(job, null)).Cast<object>().ToList().Select(s =>
        {
            object to = delivery.GetValue(s, null);
            return new ResupplyRules.Offer { Key = (string)key.GetValue(to, null), Whole = (bool)whole.GetValue(to, null), Amount = (double)available.GetValue(s, null) };
        });

        internal void Tick(object job)
        {
            var list = ((IEnumerable)supplies.GetValue(job, null)).Cast<object>().ToList();
            if (ResupplyRules.TickAll(startsTicked, list.Select(s => (bool)enabled.GetValue(s, null)))) foreach (object s in list) enabled.SetValue(s, true, null);
        }
    }
}
