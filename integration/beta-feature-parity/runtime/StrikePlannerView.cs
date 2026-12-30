using System;
using System.Collections.Generic;
using System.Linq;
using Noesis;
using SeaPower;

namespace Sest.RuntimeFixes;

// The strike planner's window: which of the player's units it lists, what each
// can do against the chosen target, and the words and bars of the plan.
internal static partial class StrikePlanner
{
    private const double DrawEvery = 0.5;
    private const int MostRows = 150;

    // What was last found out about one unit.
    private sealed class Known
    {
        internal string Fit, Weapons;                       // null until looked at
        internal List<ReachRow> Rows;                       // against the chosen target
    }

    // One line of the unit list: a ship, or aircraft of one type with one fit.
    private sealed class UnitLine
    {
        internal string Key, Name, Detail;
        internal int Part;                                  // 0 ships and land, 1 submarines, 2 in the air, 3 not in the air yet, 4 aboard
        internal string Where = "";
        internal ObjectBase Base;
        internal readonly List<ObjectBase> Units = new List<ObjectBase>();
        internal List<string> Weapons = new List<string>();
        internal string AmmoId;
    }

    private static readonly MnoWindow window = new MnoWindow(new MnoStrikeViewModel(), "strike-planner-window.txt",
        () => new CostWindowState { X = 420, Y = 110, Width = 940, Height = 600, DefaultWidth = 940, DefaultHeight = 600, MinWidth = 720, MinHeight = 380 },
        () => { panel = new StrikePanel((verb, item) => asked += () => Asked(verb, item)); dirty = true; return panel.Root; },
        () => panel = null, () => open = false);

    private static StrikePanel panel;
    private static bool showShips = true, showSubs = true, showAir = true, showDeck = true, reachOnly;
    private static double nextDraw;
    private static readonly Dictionary<ObjectBase, Known> known = new Dictionary<ObjectBase, Known>();
    private static readonly Dictionary<string, string> chosenWeapon = new Dictionary<string, string>();
    private static Queue<ObjectBase> left;

    // Another target: what each unit could do has to be asked again.
    private static void Forget()
    {
        foreach (var k in known.Values) k.Rows = null;
        foreach (var gone in known.Keys.Where(u => !TacticalPicture.Alive(u)).ToList()) known.Remove(gone);
        chosenWeapon.Clear();
        left = null;
        nextOffer = 0;
    }

    private static void Asked(string verb, object item)
    {
        dirty = true;
        switch (verb)
        {
            case "target": Target(ContactsWindow.Chosen); break;
            case "choose": if (item is Aim a) { Choose(a); message = ""; } break;
            case "drop": if (item is Aim gone) Drop(gone); break;
            case "selected": var own = TacticalPicture.SelectedOwn(); Enlist(own == null ? new List<ObjectBase>() : new List<ObjectBase> { own }); break;
            case "ships": showShips = !showShips; break;
            case "subs": showSubs = !showSubs; break;
            case "air": showAir = !showAir; break;
            case "deck": showDeck = !showDeck; break;
            case "reach": reachOnly = !reachOnly; break;
            case "together": Mode(false); break;
            case "turn": Mode(true); break;
            case "once": if (!running) { atOnce = !atOnce; Schedule(Mission); } break;
            case "apart-": Time(ref spacing, -5, StrikeRules.MaxSpacing); break;
            case "apart+": Time(ref spacing, 5, StrikeRules.MaxSpacing); break;
            case "lead-": Time(ref lead, -5, StrikeRules.MaxLead); break;
            case "lead+": Time(ref lead, 5, StrikeRules.MaxLead); break;
            case "one": if (item is UnitLine one) { if (one.Base != null) GoTo(one.Base); else AddFrom(one, 1); } break;
            case "all": if (item is UnitLine all) AddFrom(all, int.MaxValue); break;
            case "swap": if (item is UnitLine swap) Swap(swap); break;
            case "round-": if (item is List<Leg> less) Shots(less, -1); break;
            case "round+": if (item is List<Leg> more) Shots(more, 1); break;
            case "fewer": if (item is List<Leg> some && some.Count > 0) Remove(new List<Leg> { some[some.Count - 1] }); break;
            case "out": if (item is List<Leg> line) Remove(line); break;
            case "clear": if (!running) { legs.Clear(); wanted.Clear(); message = ""; } break;
            case "go": if (running) Stop(); else Start(); break;
        }
    }

    private static void Mode(bool one) { if (!running) { inTurn = one; Schedule(Mission); } }
    private static void Time(ref double value, double by, double max) { if (!running) { value = StrikeRules.Step(value, by, max); Schedule(Mission); } }

    // Launching is the player's: the ship is selected and shown.
    private static void GoTo(ObjectBase ship)
    {
        if (!TacticalPicture.Alive(ship) || Globals._mainGameViewModel.Map?.SelectedObject == null) return;
        Globals._mainGameViewModel.Map.SelectedObject.Value = ship;
        Say(NameOf(ship) + " is selected. Launch the aircraft from its flight deck; they appear here once in the air.");
    }

    // ---- What each unit can do, one unit a tick.

    private static void StepUnits(double now)
    {
        if (left == null)
        {
            if (now < nextOffer) return;
            left = new Queue<ObjectBase>(TacticalPicture.Shooters());
        }
        var v = aim == null ? null : TacticalPicture.Contact(aim.Object);
        if (left.Count > 0)
        {
            var u = left.Dequeue();
            if (TacticalPicture.Ours(u) && TacticalPicture.Placed(u))
            {
                var k = Fit(u, true);
                if (v != null && !running) k.Rows = TacticalPicture.Reach(u, v);
            }
        }
        if (left.Count > 0) return;
        left = null;
        nextOffer = now + OfferPause;
        dirty = true;
    }

    private static Known Fit(ObjectBase u, bool again)
    {
        if (!known.TryGetValue(u, out var k)) known[u] = k = new Known();
        if (k.Fit != null && !again) return k;
        var ids = new List<string>();
        var names = new List<string>();
        foreach (var pair in u.GetAllAvailableAmmoSorted())
        {
            if (pair.Value <= 0 || string.IsNullOrEmpty(pair.Key)) continue;
            var ap = u.getAmmunitionByName(pair.Key)?._ap;
            if (ap == null || !TacticalPicture.Weapon(ap)) continue;
            ids.Add(pair.Key);
            if (!string.IsNullOrWhiteSpace(ap._displayedName) && !names.Contains(ap._displayedName)) names.Add(ap._displayedName);
        }
        ids.Sort(StringComparer.Ordinal);
        k.Fit = string.Join("|", ids);
        k.Weapons = names.Count == 0 ? "no weapons left" : string.Join(", ", names.Take(4)) + (names.Count > 4 ? " and " + (names.Count - 4) + " more" : "");
        return k;
    }

    private static List<UnitLine> Lines()
    {
        var o = new List<UnitLine>();
        var by = new Dictionary<string, UnitLine>();
        UnitLine Line(string key, int part, string name, string where, ObjectBase u)
        {
            if (by.TryGetValue(key, out var l)) return l;
            l = by[key] = new UnitLine { Key = key, Part = part, Name = name, Where = where };
            o.Add(l);
            return l;
        }
        foreach (var u in TacticalPicture.Side._taskforceUnits)
        {
            if (!TacticalPicture.Ours(u) || !u.isUnit() || u._obp == null) continue;
            if (TacticalPicture.Armed(u))
            {
                bool placed = TacticalPicture.Placed(u);
                var k = Fit(u, false);
                string type = string.IsNullOrWhiteSpace(u.ClassNameShort) ? NameOf(u) : u.ClassNameShort.Replace('\n', ' ');
                if (u.IsAirUnit) Line((placed ? "air|" : "deck|") + u._obp._objectIniName + "|" + k.Fit, placed ? 2 : 3, type, "", u).Units.Add(u);
                else
                {
                    string name = NameOf(u);
                    Line("unit|" + u.GetInstanceID(), u is Submarine ? 1 : 0, name == type ? name : name + " (" + type + ")", "", u).Units.Add(u);
                }
            }
            var aboard = u._obp._flightDeck?._vehiclesOnBoard;
            if (aboard == null || !u.AcceptsOrdersFromPlayer) continue;
            foreach (var type in aboard)
            {
                if (type == null || type.Numbers <= 0) continue;
                var l = Line("aboard|" + u.GetInstanceID() + "|" + type._fileName, 4, type.Numbers + " x " + (type.DisplayName ?? type._fileName), NameOf(u), u);
                l.Base = u;
            }
        }
        return o.OrderBy(l => l.Part).ThenBy(l => l.Where, StringComparer.Ordinal).ThenBy(l => l.Name, StringComparer.Ordinal).ToList();
    }

    // The line's weapon for the target: the one the player went on to, else the
    // one most of its units can use now, then the one that carries farthest.
    private static List<ReachRow> Suit(UnitLine l)
    {
        var rows = l.Units.Where(u => known.TryGetValue(u, out var k) && k.Rows != null).SelectMany(u => known[u].Rows).Where(r => r.Shooter != null).ToList();
        var ranked = rows.GroupBy(r => r.AmmoId).OrderByDescending(g => g.Count(r => r.InRange)).ThenByDescending(g => g.Count(r => r.CanFly)).ThenByDescending(g => g.Max(r => r.MaxNm)).Select(g => g.Key).ToList();
        l.Weapons = ranked;
        l.AmmoId = chosenWeapon.TryGetValue(l.Key, out string id) && ranked.Contains(id) ? id : ranked.FirstOrDefault();
        return rows.Where(r => r.AmmoId == l.AmmoId).ToList();
    }

    private static void Swap(UnitLine l)
    {
        if (l.Weapons.Count < 2) return;
        chosenWeapon[l.Key] = l.Weapons[(l.Weapons.IndexOf(l.AmmoId) + 1) % l.Weapons.Count];
    }

    private static void AddFrom(UnitLine l, int count)
    {
        if (aim == null) { Enlist(count == 1 ? l.Units.Where(u => !wanted.Contains(u)).Take(1).ToList() : l.Units.ToList()); return; }
        if (running) { Say("Stop the running plan before adding units."); return; }
        var rows = l.Units.Where(u => known.TryGetValue(u, out var k) && k.Rows != null).SelectMany(u => known[u].Rows).Where(r => r.AmmoId == l.AmmoId)
            .OrderByDescending(r => r.InRange).ThenByDescending(r => r.CanFly).ThenBy(r => r.RangeNm).ToList();
        int added = 0;
        foreach (var r in rows)
        {
            if (added >= count) break;
            if (count > 1 && !r.InRange && !r.CanFly) continue;
            if (Add(r)) added++;
        }
        if (added == 0) Say(rows.Count == 0 ? "None of them has a weapon for this target." : rows.All(r => !r.InRange && !r.CanFly) ? "None of them can reach it: " + rows[0].Issue + "." : "They are in the plan already.");
    }

    // ---- The screen.

    private static void View(double now)
    {
        if (panel == null || !dirty && now < nextDraw) return;
        dirty = false;
        nextDraw = now + DrawEvery;
        var s = new StrikeScreen { Ships = showShips, Subs = showSubs, Air = showAir, Deck = showDeck, ReachOnly = reachOnly, InTurn = inTurn, AtOnce = atOnce, Running = running, CanClear = !running && legs.Count > 0, Aimed = aim != null };
        s.Apart = "Apart " + spacing.ToString("0") + " s";
        s.Lead = "First order in " + lead.ToString("0") + " s";
        for (int i = 0; i < aims.Count; i++)
        {
            int rounds = legs.Where(l => ReferenceEquals(l.Aim, aims[i])).Sum(l => l.Shots);
            s.Cards.Add(new StrikeCard { Item = aims[i], On = ReferenceEquals(aim, aims[i]), Title = (i + 1) + "  " + aims[i].Name, Sub = aims[i].Gone ? "gone from the plot" : (rounds == 0 ? "no rounds yet" : StrikeRules.Count(rounds, "round", "rounds")) + ", " + aims[i].Motion });
        }
        ShowUnits(s);
        ShowPlan(s);
        panel.Draw(s);
    }

    private static readonly string[] Parts = { "Ships and land units", "Submarines", "In the air", "On deck, being readied", "On deck" };

    private static void ShowUnits(StrikeScreen s)
    {
        int hidden = 0;
        string head = null;
        foreach (var l in Lines())
        {
            if (!(l.Part == 0 ? showShips : l.Part == 1 ? showSubs : l.Part == 2 ? showAir : showDeck)) continue;
            var row = new StrikeRow { Item = l };
            if (l.Part <= 2) ShowUnit(l, row);
            else if (l.Part == 3) { row.Name = (l.Units.Count > 1 ? l.Units.Count + " x " : "") + l.Name; row.Detail = Fit(l.Units[0], false).Weapons; row.State = "not in the air yet"; row.Faded = true; }
            else { row.Name = l.Name; row.Detail = "launch it first, then it can join"; row.One = "Go to " + (l.Base is LandUnit ? "base" : "ship"); }
            if (reachOnly && aim != null && row.Faded) { hidden++; continue; }
            string title = Parts[l.Part] + (l.Where.Length > 0 ? ": " + l.Where : "");
            if (s.Units.Count >= MostRows) { hidden++; continue; }
            if (title != head) s.Units.Add(new StrikeRow { Head = head = title });
            s.Units.Add(row);
        }
        s.UnitsHint = s.Units.Count == 0 ? hidden > 0 ? "None of your units can take part against this target." : "None of your units shows with these switches."
            : hidden > 0 ? hidden + " more not shown." : "";
    }

    private static void ShowUnit(UnitLine l, StrikeRow row)
    {
        int n = l.Units.Count;
        row.Name = (l.Part == 2 && n > 1 ? n + " x " : "") + l.Name;
        row.Tip = string.Join(", ", l.Units.Take(12).Select(NameOf)) + (n > 12 ? " and " + (n - 12) + " more" : "");
        bool edit = !running;
        if (aim == null)
        {
            row.Detail = Fit(l.Units[0], false).Weapons;
            int waiting = l.Units.Count(u => wanted.Contains(u));
            if (waiting > 0) { row.State = waiting == n ? "chosen" : waiting + " chosen"; row.Tone = StrikeTone.Good; }
            if (waiting < n) { row.One = n == 1 ? "Add" : "Add 1"; row.All = n == 1 ? null : "Add all"; }
            return;
        }
        var rows = Suit(l);
        bool asking = l.Units.Any(u => !known.TryGetValue(u, out var k) || k.Rows == null);
        if (rows.Count == 0)
        {
            row.Detail = Fit(l.Units[0], false).Weapons;
            row.State = asking ? running ? "" : "checking..." : "no weapon for this target";
            row.Faded = !asking;
            return;
        }
        int least = rows.Min(r => r.Rounds), most = rows.Max(r => r.Rounds);
        row.Detail = rows[0].Weapon + ", " + (least == most ? least.ToString() : least + " to " + most) + (n > 1 ? " each" : " left");
        int inRange = rows.Count(r => r.InRange), canFly = rows.Count(r => r.CanFly), planned = l.Units.Count(u => Planned(u, l.AmmoId));
        var near = rows.OrderBy(r => r.RangeNm - r.MaxNm).First();
        row.State = StrikeRules.Reach(n, inRange, canFly, near.NoFuel ? "too little fuel to reach it" : near.Issue);
        row.Tone = inRange > 0 ? StrikeTone.Good : canFly > 0 ? StrikeTone.Warn : StrikeTone.Dim;
        row.Faded = inRange + canFly == 0;
        if (planned > 0) row.Detail = (planned == n ? "in the plan" : planned + " in the plan") + "; " + row.Detail;
        row.Swap = edit && l.Weapons.Count > 1;
        if (!edit || planned >= n) return;
        bool fly = inRange == 0 && canFly > 0;
        if (row.Faded) return;
        row.One = fly ? n == 1 ? "Fly there" : "Fly 1" : n == 1 ? "Add" : "Add 1";
        row.All = n == 1 ? null : fly ? "Fly all" : "Add all";
    }

    private static void ShowPlan(StrikeScreen s)
    {
        double now = Mission, last = now;
        foreach (var l in legs) if (!double.IsNaN(l.Hit)) last = Math.Max(last, l.Hit);
        double shown = Math.Max(last, now + 1);
        foreach (var a in aims)
        {
            var of = legs.Where(l => ReferenceEquals(l.Aim, a)).ToList();
            if (of.Count == 0) continue;
            s.Plan.Add(new StrikeRow { Head = "Target " + (aims.IndexOf(a) + 1) + ": " + a.Name + (double.IsNaN(a.Arrival) ? "" : a.Arrival < now ? "" : ", hit in " + TacticalRules.Clock(a.Arrival - now)) });
            var groups = new List<List<Leg>>();
            foreach (var l in of)
            {
                var g = groups.FirstOrDefault(x => Alike(x[0], l));
                if (g == null) groups.Add(g = new List<Leg>());
                g.Add(l);
            }
            foreach (var g in groups)
            {
                // The one furthest from done speaks for the line.
                var l = g.OrderBy(x => StrikeRules.Done(x.State) ? 1 : 0).ThenBy(x => x.Ready ? 1 : 0).First();
                bool can = !running || g.Any(x => x.Open);
                var row = new StrikeRow { Item = g, Rounds = g.Sum(x => x.Shots).ToString(), Edit = can, Out = can, Fewer = can && g.Count > 1 };
                row.Name = g.Count > 1 ? g.Count + " x " + l.Class : NameOf(l.Shooter);
                row.Tip = string.Join(", ", g.Take(12).Select(x => NameOf(x.Shooter)));
                int fired = g.Sum(x => x.Fired), shots = g.Sum(x => x.Shots);
                string state = l.State == StrikeState.Planned ? l.Ready ? l.InRange ? "flight " + TacticalRules.Clock(l.Flight) : "flies " + TacticalRules.Range(l.Way.Nm) + " nm nearer first" : l.Issue.Length > 0 ? l.Issue : "out of range"
                    : (l.State == StrikeState.NotFired || l.State == StrikeState.OutOfRange || l.State == StrikeState.LeftOut) && l.Issue.Length > 0 ? StrikeRules.Text(l.State, 0, fired, shots, 0) + ", " + l.Issue
                    : StrikeRules.Text(l.State, l.OrderAt - now, fired, shots, g.Max(x => x.LateBy));
                if (trips.Any(t => t.Theirs && ReferenceEquals(t.Unit, l.Shooter)) && l.Open) state += ", on your own course";
                row.Detail = l.Weapon + ", " + state;
                row.Tone = l.State == StrikeState.Away ? StrikeTone.Good : StrikeRules.Done(l.State) ? StrikeTone.Bad : l.State == StrikeState.Planned && !l.Ready ? StrikeTone.Bad : l.InRange || l.State == StrikeState.Ordered || l.State == StrikeState.Firing ? StrikeTone.Dim : StrikeTone.Warn;
                if (!double.IsNaN(l.Hit)) row.Bar = StrikeRules.Bar(now, l.State == StrikeState.Flying ? now : l.DepartAt, l.State == StrikeState.Away || l.State == StrikeState.Firing ? now : l.OrderAt, l.Hit, shown);
                s.Plan.Add(row);
            }
        }
        s.PlanHint = legs.Count > 0 ? "" : aims.Count == 0 ? "1. Select a contact and press + Add selected contact.\n2. Add your units from the list on the left.\n3. Press Start. Each unit fires at the right moment." : "Add your units from the list on the left. Right-click a unit on the map to add it from there.";
        if (last > now) { s.Middle = "+" + TacticalRules.Clock((last - now) / 2); s.End = "+" + TacticalRules.Clock(last - now); }

        int able = legs.Count(l => l.Ready), total = legs.Sum(l => l.Shots), flying = legs.Count(l => l.Ready && !l.InRange);
        if (message.Length > 0) s.Status = message;
        else if (running) s.Status = "Running. " + (last > now ? "Last hit in " + TacticalRules.Clock(last - now) + "." : "");
        else if (legs.Count == 0) s.Status = aim == null ? "Choose a target." : "Choose who fires at " + aim.Name + ".";
        else s.Status = StrikeRules.Count(total, "round", "rounds") + " at " + StrikeRules.Count(legs.Select(l => l.Aim).Distinct().Count(), "target", "targets") + (last > now ? ", hit in " + TacticalRules.Clock(last - now) + " if started now" : "") + ". Cost " + Cost() + ".";
        if (legs.Count > 0)
            s.Note = running ? "You can change or take out any line until its order is given."
                : able < legs.Count ? StrikeRules.Count(legs.Count - able, "unit", "units") + " cannot take part now and would be left out."
                : flying > 0 ? StrikeRules.Count(flying, "aircraft flies", "aircraft fly") + " nearer first and back to the old route afterwards."
                : "Only the first rounds are timed; the rest follow as fast as the unit can fire.";
    }
}
