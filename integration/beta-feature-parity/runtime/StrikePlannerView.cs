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
    private static bool showShips = true, showSubs = true, showAir = true, showDeck = true, reachOnly, showAdded;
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
            case "added": showAdded = !showAdded; break;
            case "together": Mode(false); break;
            case "turn": Mode(true); break;
            case "once": if (!running) { atOnce = !atOnce; Schedule(Mission); } break;
            case "apart-": Time(ref spacing, -5, StrikeRules.MaxSpacing); break;
            case "apart+": Time(ref spacing, 5, StrikeRules.MaxSpacing); break;
            case "now": Timed(StrikeStart.Now, TimeOfDay); break;
            case "begin": Timed(StrikeStart.Begin, TimeOfDay); break;
            case "hit": Timed(StrikeStart.Hit, TimeOfDay); break;
            case "earlier": if (item is int e) Shift(-e, TimeOfDay); break;
            case "later": if (item is int f) Shift(f, TimeOfDay); break;
            case "one": if (item is UnitLine one) { if (one.Base != null) GoTo(one.Base); else AddFrom(one, 1); } break;
            case "all": if (item is UnitLine all) AddFrom(all, int.MaxValue); break;
            case "swap": if (item is UnitLine swap) Swap(swap); break;
            case "round-": if (item is List<Leg> less) Shots(less, -1); break;
            case "round+": if (item is List<Leg> more) Shots(more, 1); break;
            case "fewer": if (item is List<Leg> some && some.Count > 0) Remove(new List<Leg> { some[some.Count - 1] }); break;
            case "out": if (item is List<Leg> line) Remove(line); else if (item is List<ObjectBase> units) { wanted.RemoveAll(units.Contains); message = ""; } break;
            case "clear": if (!running) { legs.Clear(); wanted.Clear(); message = ""; } break;
            case "go": if (running || armed) Stop(); else Start(); break;
        }
    }

    // The clock the player sees, which he can switch between Zulu and local time.
    private static double TimeOfDay
    {
        get
        {
            var e = Singleton<SeaPower.Environment>.Instance;
            return (e.DisplayLocal ? e.TimeZoneAdjustedHour : e.Hour) * 3600.0 + e.Minutes * 60.0 + e.Seconds;
        }
    }
    private static string At(double mission) => StrikeRules.TimeOfDay(TimeOfDay, mission - Mission) + (Singleton<SeaPower.Environment>.Instance.DisplayLocal ? " local" : "Z");
    private static string In(double mission) => mission > Mission ? " (in " + TacticalRules.Clock(mission - Mission) + ")" : "";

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
        var ranked = rows.GroupBy(r => r.AmmoId).OrderByDescending(g => legs.Count == 0 || running || g.Any(r => Spare(r) > 0)).ThenByDescending(g => g.Count(r => r.InRange)).ThenByDescending(g => g.Count(r => r.CanFly)).ThenByDescending(g => g.Max(r => r.MaxNm)).Select(g => g.Key).ToList();
        l.Weapons = ranked;
        l.AmmoId = chosenWeapon.TryGetValue(l.Key, out string id) && ranked.Contains(id) ? id : ranked.FirstOrDefault();
        return rows.Where(r => r.AmmoId == l.AmmoId).ToList();
    }

    // The rounds of a row that the plan does not hold yet.
    private static int Spare(ReachRow r) => r.Rounds - Taken(r.Shooter, r.AmmoId);

    // The line without the units that are in the plan for this target already:
    // they show there, and the next one to add moves up under the mouse.
    private static bool Rest(UnitLine l)
    {
        if (!showAdded) l.Units.RemoveAll(Inside);
        return l.Units.Count > 0;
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
        var s = new StrikeScreen { Ships = showShips, Subs = showSubs, Air = showAir, Deck = showDeck, ReachOnly = reachOnly, InTurn = inTurn, AtOnce = atOnce, Added = showAdded, Timing = timing, Running = running || armed, CanClear = !running && !armed && legs.Count + wanted.Count > 0, Aimed = aim != null };
        s.Apart = "Apart " + spacing.ToString("0") + " s";
        if (timing != StrikeStart.Now) s.When = At(setAt) + (setAt > Mission ? ", in " + TacticalRules.Clock(setAt - Mission) : running ? "" : ", already past");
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
        int hidden = 0, inside = 0;
        string head = null;
        foreach (var l in Lines())
        {
            if (!(l.Part == 0 ? showShips : l.Part == 1 ? showSubs : l.Part == 2 ? showAir : showDeck)) continue;
            if (l.Part <= 2) { int all = l.Units.Count; bool any = Rest(l); inside += all - l.Units.Count; if (!any) continue; }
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
        s.UnitsHint = s.Units.Count == 0 ? hidden > 0 ? "None of your units can take part against this target." : inside > 0 ? "All of them are in the plan." : "None of your units shows with these switches."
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
        int least = rows.Min(Spare), most = rows.Max(Spare);
        row.Detail = rows[0].Weapon + ", " + (least == most ? least.ToString() : least + " to " + most) + (n > 1 ? " each" : " left");
        int inRange = rows.Count(r => r.InRange), canFly = rows.Count(r => r.CanFly), planned = l.Units.Count(u => Planned(u, l.AmmoId));
        var near = rows.OrderBy(r => r.RangeNm - r.MaxNm).First();
        row.State = StrikeRules.Reach(n, inRange, canFly, near.NoFuel ? "too little fuel to reach it" : near.Issue);
        row.Tone = inRange > 0 ? StrikeTone.Good : canFly > 0 ? StrikeTone.Warn : StrikeTone.Dim;
        // What is in the way and what would mend it: on the line's tooltip, and
        // a unit in range that may still not release says so.
        string advice = inRange + canFly == 0 ? StrikeRules.Advice(near.NoFuel ? StrikeRules.NoFuel : near.Issue, l.Part == 2) : "";
        var wary = rows.FirstOrDefault(r => r.InRange && r.Caution.Length > 0);
        if (wary != null) { row.State += ", check its height"; row.Tone = StrikeTone.Warn; advice = StrikeRules.Sentence(NameOf(wary.Shooter), wary.Weapon, wary.Caution, ""); }
        if (advice.Length > 0) row.Tip = advice + "\n" + row.Tip;
        row.Faded = inRange + canFly == 0;
        int other = l.Units.Count(u => legs.Any(x => ReferenceEquals(x.Shooter, u) && !ReferenceEquals(x.Aim, aim) && !StrikeRules.Done(x.State)));
        if (other > 0) row.Detail = (n == 1 ? "at another target too" : other + " at another target too") + "; " + row.Detail;
        if (planned > 0) row.Detail = (planned == n ? "in the plan" : planned + " in the plan") + "; " + row.Detail;
        row.Swap = edit && l.Weapons.Count > 1;
        if (!edit || planned >= n) return;
        bool fly = inRange == 0 && canFly > 0;
        if (row.Faded) return;
        if (most <= 0) { row.State = "all its rounds are in the plan"; row.Tone = StrikeTone.Dim; row.Faded = true; return; }
        row.One = fly ? n == 1 ? "Fly there" : "Fly 1" : n == 1 ? "Add" : "Add 1";
        row.All = n == 1 ? null : fly ? "Fly all" : "Add all";
    }

    private static void ShowPlan(StrikeScreen s)
    {
        double now = Mission, last = now;
        foreach (var l in legs) if (!double.IsNaN(l.Hit)) last = Math.Max(last, l.Hit);
        double shown = Math.Max(last, now + 1);
        if (wanted.Count > 0) s.Plan.Add(new StrikeRow { Head = "Waiting for a target" });
        foreach (var g in wanted.GroupBy(u => u.IsAirUnit && !string.IsNullOrWhiteSpace(u.ClassNameShort) ? u.ClassNameShort : "|" + u.GetInstanceID()))
        {
            var units = g.ToList();
            s.Plan.Add(new StrikeRow { Item = units, Name = units.Count > 1 ? units.Count + " x " + units[0].ClassNameShort : NameOf(units[0]), Tip = string.Join(", ", units.Take(12).Select(NameOf)), Detail = "gets its weapon once you choose a target", Out = true });
        }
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
                // The one with something wrong speaks for the line, else the one furthest from done.
                var amiss = g.Where(x => Wrong(x, out _, out _, out _)).ToList();
                var l = g.OrderBy(x => Wrong(x, out _, out _, out bool b) ? b ? 0 : 1 : 2).ThenBy(x => StrikeRules.Done(x.State) ? 1 : 0).ThenBy(x => x.Ready ? 1 : 0).First();
                bool wrong = Wrong(l, out string what, out string fix, out bool bad);
                bool can = !running || g.Any(x => x.Open);
                var row = new StrikeRow { Item = g, Rounds = g.Sum(x => x.Shots).ToString(), Edit = can, Out = can, Fewer = can && g.Count > 1 };
                row.Name = g.Count > 1 ? g.Count + " x " + l.Class : NameOf(l.Shooter);
                row.Tip = string.Join(", ", g.Take(12).Select(x => NameOf(x.Shooter)));
                int fired = g.Sum(x => x.Fired), shots = g.Sum(x => x.Shots);
                string state = l.State == StrikeState.Planned ? l.Ready ? armed ? (l.InRange ? "fires in " : "leaves for its launch point in ") + TacticalRules.Clock(Math.Max(0, Next(l) - now)) : l.InRange ? "flight " + TacticalRules.Clock(l.Flight) : "flies " + TacticalRules.Range(l.Way.Nm) + " nm nearer first" : l.Issue.Length > 0 ? l.Issue : "out of range"
                    : (l.State == StrikeState.NotFired || l.State == StrikeState.OutOfRange || l.State == StrikeState.LeftOut) && l.Issue.Length > 0 ? StrikeRules.Text(l.State, 0, fired, shots, 0) + ", " + l.Issue
                    : StrikeRules.Text(l.State, l.OrderAt - now, fired, shots, g.Max(x => x.LateBy));
                if (wrong) state = (g.Count > 1 ? amiss.Count + " of " + g.Count + ": " : "") + what + "." + (fix.Length > 0 ? " " + fix : "");
                int shared = PalletRelease.On && PalletRelease.Share && l.State == StrikeState.Planned && PalletRelease.Kind(l.AmmoId) != null ? aims.Count(x => !x.Gone) : 0;
                row.Detail = l.Weapon + (shared > 1 ? " shared over the " + shared + " targets" : "") + ", " + state;
                if (amiss.Count > 0) row.Tip = string.Join("\n", amiss.Take(6).Select(x => { Wrong(x, out string w, out string f, out _); return StrikeRules.Sentence(NameOf(x.Shooter), "", w, f); }));
                row.Tone = wrong ? bad ? StrikeTone.Bad : StrikeTone.Warn : l.State == StrikeState.Away ? StrikeTone.Good : StrikeRules.Done(l.State) ? StrikeTone.Bad : l.State == StrikeState.Planned && !l.Ready ? StrikeTone.Bad : l.InRange || l.State == StrikeState.Ordered || l.State == StrikeState.Firing ? StrikeTone.Dim : StrikeTone.Warn;
                if (!double.IsNaN(l.Hit)) row.Bar = StrikeRules.Bar(now, l.State == StrikeState.Flying ? now : l.DepartAt, l.State == StrikeState.Away || l.State == StrikeState.Firing ? now : l.OrderAt, l.Hit, shown);
                s.Plan.Add(row);
            }
        }
        s.PlanHint = legs.Count > 0 ? "" : aims.Count == 0 ? "1. Select a contact and press + Add selected contact.\n2. Add your units from the list on the left.\n3. Press Start. Each unit fires at the right moment.\nFor a strike later on, choose First order at or Hit at before you press Start. Every target you add gets its own units." : "Add your units from the list on the left. Right-click a unit on the map to add it from there.";
        if (last > now) { s.Middle = "+" + TacticalRules.Clock((last - now) / 2); s.End = "+" + TacticalRules.Clock(last - now); }

        int able = legs.Count(l => l.Ready), total = legs.Sum(l => l.Shots), flying = legs.Count(l => l.Ready && !l.InRange);
        // The first order still to come, and whether the set hit is too soon.
        double first = legs.Where(l => l.Ready && (l.State == StrikeState.Planned || l.Open)).Select(Next).DefaultIfEmpty(double.NaN).Min();
        double soonest = legs.Where(l => l.Ready && !running).Select(l => l.Aim.Arrival).DefaultIfEmpty(double.NaN).Max();
        bool early = timing == StrikeStart.Hit && soonest > setAt + 30, timed = timing != StrikeStart.Now && setAt > now;
        string told = message.Length > 0 ? message + " " : "";
        if (armed) s.Status = told + (double.IsNaN(first) ? "Set for " + At(setAt) + ", but none of these units can take part now." : "Set. First order at " + At(first) + In(first) + ", hit at " + At(soonest) + ".");
        else if (running) s.Status = told + "Running. " + (first > now ? "Next order in " + TacticalRules.Clock(first - now) + ". " : "") + (last > now ? "Last hit in " + TacticalRules.Clock(last - now) + "." : "");
        else if (message.Length > 0) s.Status = message;
        else if (legs.Count == 0) s.Status = aim == null ? "Choose a target." : "Choose who fires at " + aim.Name + ".";
        else s.Status = StrikeRules.Count(total, "round", "rounds") + " at " + StrikeRules.Count(legs.Select(l => l.Aim).Distinct().Count(), "target", "targets") + (!(last > now) ? "" : timed ? ", first order at " + At(first) + ", hit at " + At(soonest) : ", hit in " + TacticalRules.Clock(last - now) + " if started now") + ". Cost " + Cost() + ".";
        var problems = Problems(out bool grave);
        if (problems.Count > 0 && !early)
        {
            s.Note = problems[0] + (problems.Count > 1 ? "  And " + StrikeRules.Count(problems.Count - 1, "more line", "more lines") + " with a problem, marked above." : "");
            s.NoteTone = grave ? StrikeTone.Bad : StrikeTone.Warn;
        }
        else if (legs.Count > 0)
            s.Note = running ? "You can change or take out any line until its order is given."
                : early ? At(setAt) + " is too soon for a hit: the soonest is " + At(soonest) + "."
                : able < legs.Count && timed ? StrikeRules.Count(legs.Count - able, "unit", "units") + " cannot take part now, and will be left out if that is still so at the first order."
                : able < legs.Count ? StrikeRules.Count(legs.Count - able, "unit", "units") + " cannot take part now and would be left out."
                : flying > 0 ? StrikeRules.Count(flying, "aircraft flies", "aircraft fly") + " nearer first and back to the old route afterwards."
                : "Only the first rounds are timed; the rest follow as fast as the unit can fire.";
    }
}
