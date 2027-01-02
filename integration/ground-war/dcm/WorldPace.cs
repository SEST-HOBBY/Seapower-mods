using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// The pace of the land war (core/Pace.cs) on Dynamic Campaign Mod's own, in
// Global Command Operations only, for both sides alike. DCM goes on fighting it:
//
// * By sea: a division's ships wait in port while it loads (DCM's own SailAfter),
//   and it goes to the front only once it is unloaded and formed up.
// * The advance: a move into the enemy's ground takes at least as long as the
//   kilometres a day allow, and a dug-in place is worn down more slowly.
// * Supply: what DCM says reaches a division is multiplied by the army's stock.
//   An army that has used its stock up does not attack until it has one again.
internal static class WorldPace
{
    private const string HarmonyId = "io.github.sest-hobby.ground-war.pace", Feature = "the pace of the GCO land war";
    private static bool on, stopped;
    internal static bool Running => on && !stopped;

    private static FieldInfo battleState, battleFronts, battleHour, frontsState, frontsOf, divisions, voyages, keys, keyId, keyCells, keyName, keyOf, owner, startOwner, contact, sides, map, cells, cellId, cellIndex, cellCentre,
        dId, dSide, dCell, dMoving, dArrives, dAttacking, dExploit, dOrganisation, vDivision, vGroup, vFrom, vTo, vShare, vSailAfter, forceId, convoysState, openedAt, garrison;
    private static MethodInfo step, sailing, disembark, convoyArrived, moveHours, startMove, exploit, wear, setGarrison, fight, supplyAt, taken, cellBy, kmBetween, frontRecord;

    private sealed class Here
    {
        internal object State, Fronts;
        internal GroundRecord Record;
        internal int[] KeyOf;
        internal List<object> Keys; internal List<string> Ids;
        internal List<int>[] Cells;
        internal string[] Sides;
        internal double[][] Factor;                    // by side and front
        internal DateTime[] Opened;
        internal double[] CellLat, CellLon; internal string[] CellIds;
        internal double[][] Haul; internal int HaulDay = -1;
        internal List<(double Lat, double Lon)>[][] Line; // where each army stands against the other, in three places or fewer
        internal DateTime Ticked;
        internal Pace Pace => Record.Pace;
    }
    private static readonly ConditionalWeakTable<object, Here> here = new ConditionalWeakTable<object, Here>();
    private static object lastFronts; private static Here last;
    private static bool raw, fighting;

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("The pace of the GCO land war stopped; Dynamic Campaign Mod's own applies", ex);
    }

    internal static void Bind(Assembly a)
    {
        Dcm.Bind(a);
        Type T(string n) => Dcm.T(a, n);
        FieldInfo F(Type t, string n, Type e = null) => Dcm.F(t, n, e);
        MethodInfo M(Type t, string n, Type r, params Type[] p) => Dcm.M(t, n, r, p);
        Type Nested(Type t, string n) => t.GetNestedType(n, Api.All) ?? throw new MissingMemberException(t.FullName, n);
        Type battle = T("Sim.LandBattle"), land = T("Sim.LandFronts"), cell = T("Sim.LandCell"), division = T("State.DivisionState"), voyage = T("State.DivisionVoyage"), record = T("State.FrontState"), force = T("State.TaskForce"), key = Nested(land, "FrontKey"),
            text = typeof(string), number = typeof(double), date = typeof(DateTime), whole = typeof(int), none = typeof(void), flag = typeof(bool);
        battleState = F(battle, "_state", Dcm.State); battleFronts = F(battle, "_f", land); battleHour = F(battle, "_hour", date); garrison = F(battle, "_garrison", typeof(double[]));
        frontsState = F(land, "_state", Dcm.State); keys = F(land, "Keys", Dcm.List(key)); keyOf = F(land, "KeyOf", typeof(int[])); owner = F(land, "Owner", typeof(byte[])); startOwner = F(land, "StartOwner", typeof(byte[])); contact = F(land, "Contact", typeof(bool[])); sides = F(land, "Sides", typeof(string[])); map = F(land, "Map");
        keyId = F(key, "Id", text); keyName = F(key, "Name", text); keyCells = F(key, "Cells", typeof(List<int>)); cells = F(map.FieldType, "Cells"); cellId = F(cell, "Id", text); cellIndex = F(cell, "Index", whole); cellCentre = F(cell, "Centre", Dcm.Point);
        frontsOf = F(Dcm.State, "Fronts", record); divisions = F(record, "Divisions", Dcm.List(division)); voyages = F(record, "Voyages", Dcm.List(voyage));
        dId = F(division, "Id", text); dSide = F(division, "SideId", text); dCell = F(division, "CellId", text); dMoving = F(division, "MovingTo", text); dArrives = F(division, "ArrivesAt", date); dAttacking = F(division, "Attacking", text); dExploit = F(division, "ExploitTo", text); dOrganisation = F(division, "Organisation", number);
        vDivision = F(voyage, "Division", division); vGroup = F(voyage, "GroupId", whole); vFrom = F(voyage, "FromBaseId", text); vTo = F(voyage, "ToBaseId", text); vShare = F(voyage, "Share", number); vSailAfter = F(voyage, "SailAfter", date);
        forceId = F(force, "Id", whole); openedAt = F(T("State.LandFrontState"), "OpenedAt", date);
        step = M(battle, "Step", none, date); sailing = M(T("AI.TroopConvoys"), "RunUnrun", none); convoysState = F(T("AI.TroopConvoys"), "_state", Dcm.State); disembark = M(battle, "Disembark", none); convoyArrived = M(land, "ConvoyArrived", none, force, number);
        moveHours = M(battle, "MoveHours", number, division, cell, number); startMove = M(battle, "StartMove", none, division, cell, number); exploit = M(battle, "Exploit", flag, division, cell, number);
        wear = M(battle, "Wear", none, division, number, number); setGarrison = M(battle, "SetGarrison", none, whole, number); fight = M(battle, "Fight", none); supplyAt = M(land, "SupplyAt", number, whole, whole); taken = M(land, "Taken", none, cell, text);
        cellBy = M(map.FieldType, "Cell", cell, text); kmBetween = M(battle, "KmBetween", number, cell, cell); frontRecord = M(record, "Front", openedAt.DeclaringType, text);
    }

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, Feature) is string refused) { Api.Log("GCO land war pace not installed: " + refused); return; }
        Bind(a);
        void Hook(MethodBase m, string before, string after, string last = null) => Api.Hooks(m, typeof(WorldPace), before, after, HarmonyId, last);
        Hook(step, null, nameof(AfterStep));
        Hook(sailing, nameof(BeforeSailing), null);
        Hook(disembark, nameof(BeforeDisembark), null, nameof(AfterDisembark));
        Hook(convoyArrived, nameof(BeforeArrived), nameof(AfterArrived));
        Hook(startMove, nameof(BeforeStartMove), null);
        Hook(moveHours, null, nameof(AfterMoveHours));
        Hook(exploit, null, nameof(AfterExploit));
        Hook(fight, nameof(BeforeFight), null, nameof(AfterFight));
        Hook(wear, nameof(BeforeWear), null);
        Hook(setGarrison, nameof(BeforeGarrison), null);
        Hook(supplyAt, null, nameof(AfterSupplyAt));
        Hook(taken, null, nameof(AfterTaken));
        on = true;
        Api.Log("GCO land war pace installed: crossings take time to load and unload, armies have a stock in days, dug-in ground holds longer");
    }

    // ---- This campaign ------------------------------------------------------------------

    private static Here Of(object fronts)
    {
        if (!Running || fronts == null) return null;
        if (ReferenceEquals(fronts, lastFronts)) return last;
        if (!here.TryGetValue(fronts, out var h)) here.Add(fronts, h = Make(fronts));
        lastFronts = fronts;
        return last = h.Record == null ? null : h;
    }

    private static Here Make(object fronts)
    {
        object state = frontsState.GetValue(fronts);
        var h = new Here { State = state, Fronts = fronts, Record = Dcm.Record(state) };
        if (h.Record == null) return h;
        h.Keys = Dcm.Each(keys.GetValue(fronts)).ToList(); h.Ids = h.Keys.Select(k => (string)keyId.GetValue(k)).ToList(); h.Cells = h.Keys.Select(k => (List<int>)keyCells.GetValue(k)).ToArray();
        h.Sides = (string[])sides.GetValue(fronts); h.KeyOf = (int[])keyOf.GetValue(fronts);
        var all = Dcm.Each(cells.GetValue(map.GetValue(fronts))).ToList();
        h.CellIds = all.Select(c => (string)cellId.GetValue(c)).ToArray();
        var at = all.Select(c => Dcm.At(cellCentre.GetValue(c))).ToList(); h.CellLat = at.Select(p => p.Lat).ToArray(); h.CellLon = at.Select(p => p.Lon).ToArray();
        h.Factor = h.Sides.Select(s => h.Ids.Select(id => h.Pace.Stocks.TryGetValue(id + "|" + s, out var stock) ? Pace.Factor(stock) : 1).ToArray()).ToArray();
        h.Haul = h.Sides.Select(s => new double[h.Ids.Count]).ToArray(); h.Line = h.Sides.Select(s => new List<(double Lat, double Lon)>[h.Ids.Count]).ToArray();
        h.Opened = new DateTime[h.Ids.Count];
        return h;
    }

    private static Here OfBattle(object battle) => Of(battleFronts.GetValue(battle));
    private static DateTime Hour(object battle) => (DateTime)battleHour.GetValue(battle);

    // ---- By sea ----------------------------------------------------------------------------

    // DCM looks every hour for divisions that wait for their ships. One that is new among them loads first.
    internal static Func<object, string, string, string, double> Round; // days the way is longer because a canal is the enemy's (WorldGates.cs)
    internal static void BeforeSailing(object __instance)
    {
        try
        {
            object state = convoysState.GetValue(__instance), records = state == null ? null : frontsOf.GetValue(state);
            if (!Running || records == null || Dcm.Record(state) == null) return;
            foreach (object v in Dcm.Each(voyages.GetValue(records)))
                if ((int)vGroup.GetValue(v) == 0 && (double)vShare.GetValue(v) < 0 && (DateTime)vSailAfter.GetValue(v) == default)
                {
                    string from = (string)vFrom.GetValue(v), to = (string)vTo.GetValue(v);
                    vSailAfter.SetValue(v, Dcm.Time(state).AddHours(Pace.LoadHours(Dcm.Nm(state, from, to)) + 24 * (Round?.Invoke(state, from, to, dSide.GetValue(vDivision.GetValue(v)) as string) ?? 0) / Pace.MapFactor));
                }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void BeforeArrived(object __instance, object __0, out List<object> __state)
    {
        __state = null;
        try
        {
            if (!(Of(__instance) is Here h) || __0 == null) return;
            int id = (int)forceId.GetValue(__0);
            __state = Dcm.Each(voyages.GetValue(frontsOf.GetValue(h.State))).Where(v => (int)vGroup.GetValue(v) == id && (double)vShare.GetValue(v) < 0).ToList();
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterArrived(object __instance, List<object> __state)
    {
        try
        {
            if (__state == null || __state.Count == 0 || !(Of(__instance) is Here h)) return;
            foreach (object v in __state.Where(v => (double)vShare.GetValue(v) >= 0))
                vSailAfter.SetValue(v, Dcm.Time(h.State).AddHours(Pace.UnloadHours(Dcm.Nm(h.State, (string)vFrom.GetValue(v), (string)vTo.GetValue(v)))));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Those still on the quay are out of DCM's sight while it sends the landed on their way.
    internal static void BeforeDisembark(object __instance, out List<object> __state)
    {
        __state = null;
        try
        {
            if (!(OfBattle(__instance) is Here h)) return;
            var list = (IList)voyages.GetValue(frontsOf.GetValue(h.State)); DateTime now = Hour(__instance);
            __state = list.Cast<object>().Where(v => (double)vShare.GetValue(v) >= 0 && (DateTime)vSailAfter.GetValue(v) > now).ToList();
            foreach (object v in __state) list.Remove(v);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterDisembark(object __instance, List<object> __state)
    {
        if (__state == null || __state.Count == 0) return;
        var list = (IList)voyages.GetValue(frontsOf.GetValue(battleState.GetValue(__instance)));
        foreach (object v in __state) list.Add(v);
    }

    // ---- The advance -------------------------------------------------------------------------

    internal static void BeforeStartMove(object __instance, object __0)
    {
        try { if (dExploit.GetValue(__0) != null && OfBattle(__instance) is Here h) h.Pace.BrokeThrough((string)dId.GetValue(__0), Hour(__instance)); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterMoveHours(object __instance, object __0, object __1, ref double __result)
    {
        try
        {
            if (!(OfBattle(__instance) is Here h)) return;
            int i = (int)cellIndex.GetValue(__1); string side = (string)dSide.GetValue(__0); DateTime now = Hour(__instance);
            byte holder = ((byte[])owner.GetValue(h.Fronts))[i]; bool theirs = holder >= h.Sides.Length || h.Sides[holder] != side;
            if (!theirs && !h.Pace.Fresh(h.CellIds[i], now)) return;
            object from = cellBy.Invoke(map.GetValue(h.Fronts), new[] { dCell.GetValue(__0) });
            double km = from == null || ReferenceEquals(from, __1) ? 25 : (double)kmBetween.Invoke(__instance, new[] { from, __1 });
            __result = Math.Max(__result, h.Pace.LeastHours((string)dId.GetValue(__0), km, theirs, now));
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterExploit(object __instance, object __0, object __1, double __2, bool __result)
    {
        try
        {
            if (!__result || !(OfBattle(__instance) is Here h)) return;
            h.Pace.BrokeThrough((string)dId.GetValue(__0), Hour(__instance));
            if (dMoving.GetValue(__0) != null) dArrives.SetValue(__0, Hour(__instance).AddHours((double)moveHours.Invoke(__instance, new[] { __0, __1, __2 })));
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterTaken(object __instance, object __0)
    {
        try { if (Of(__instance) is Here h) h.Pace.Taken[(string)cellId.GetValue(__0)] = Dcm.Time(h.State); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void BeforeFight(object __instance)
    {
        fighting = false;
        try
        {
            if (!(OfBattle(__instance) is Here h)) return;
            fighting = true;
            if (h.Pace.Stocks.Values.All(s => !s.Spent)) return;
            foreach (object d in Dcm.Each(divisions.GetValue(frontsOf.GetValue(h.State))))
                if (dAttacking.GetValue(d) != null && Front(h, (string)dCell.GetValue(d)) is int k && k >= 0 && h.Pace.Stocks.TryGetValue(h.Ids[k] + "|" + dSide.GetValue(d), out var stock) && stock.Spent) dAttacking.SetValue(d, null);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterFight() => fighting = false;

    internal static string FrontName(object fronts, int cell) => cell >= 0 && Of(fronts) is Here h && h.KeyOf[cell] is int k && k >= 0 ? (string)keyName.GetValue(h.Keys[k]) : null;
    private static int Front(Here h, string cell) => cellBy.Invoke(map.GetValue(h.Fronts), new object[] { cell }) is object c ? h.KeyOf[(int)cellIndex.GetValue(c)] : -1;

    private static double Slow(object battle, string cell)
    {
        if (!(OfBattle(battle) is Here h)) return 1;
        int k = Front(h, cell);
        return k < 0 ? 1 : h.Pace.FightFactor(cell, Hour(battle), h.Opened[k]);
    }

    // DCM wears an attacker's men 1.3 times as hard: that tells which of the two cells the fight is for.
    internal static void BeforeWear(object __instance, object __0, ref double __1, double __2)
    {
        if (!fighting) return;
        try { __1 *= Slow(__instance, __2 > 1.1 && dAttacking.GetValue(__0) is string target ? target : (string)dCell.GetValue(__0)); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void BeforeGarrison(object __instance, int __0, ref double __1)
    {
        if (!fighting) return;
        try
        {
            if (!(OfBattle(__instance) is Here h)) return;
            double was = ((double[])garrison.GetValue(__instance))[__0];
            if (__1 < was) __1 = was - (was - __1) * Slow(__instance, h.CellIds[__0]);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- Supply ---------------------------------------------------------------------------------

    internal static void AfterSupplyAt(object __instance, int __0, int __1, ref double __result)
    {
        if (raw || __result <= 0) return;
        Here h = ReferenceEquals(__instance, lastFronts) ? last : Of(__instance);
        if (h == null || stopped) return;
        int k = h.KeyOf[__0];
        if (k >= 0 && __1 < h.Factor.Length) __result *= h.Factor[__1][k];
    }

    // Once an hour of the land war: the armies' stocks, and what has changed hands long ago is forgotten.
    internal static void AfterStep(object __instance, DateTime __0)
    {
        try
        {
            if (!(OfBattle(__instance) is Here h)) return;
            double hours = h.Ticked == default ? 1 : Math.Max(0, Math.Min(24, (__0 - h.Ticked).TotalHours));
            h.Ticked = __0;
            var held = (byte[])owner.GetValue(h.Fronts); var touching = (bool[])contact.GetValue(h.Fronts);
            object records = frontsOf.GetValue(h.State);
            var fighters = new Dictionary<int, double[]>(); // front*2+side: divisions in touch, and those going forward
            foreach (object d in Dcm.Each(divisions.GetValue(records)))
            {
                object at = cellBy.Invoke(map.GetValue(h.Fronts), new[] { dCell.GetValue(d) }); if (at == null) continue;
                int i = (int)cellIndex.GetValue(at), k = h.KeyOf[i], s = Array.IndexOf(h.Sides, (string)dSide.GetValue(d)); if (k < 0 || s < 0) continue;
                bool forward = dAttacking.GetValue(d) != null;
                if (!forward && dMoving.GetValue(d) is string to && cellBy.Invoke(map.GetValue(h.Fronts), new object[] { to }) is object going) { int g = (int)cellIndex.GetValue(going); forward = held[g] != s || h.Pace.Fresh(h.CellIds[g], __0); }
                if (!forward && !touching[i]) continue;
                int slot = k * h.Sides.Length + s; if (!fighters.TryGetValue(slot, out var n)) fighters[slot] = n = new double[2];
                n[0]++; if (forward) n[1]++;
            }
            bool newDay = h.HaulDay != __0.DayOfYear; h.HaulDay = __0.DayOfYear;
            if (newDay) h.Pace.Forget(__0);
            raw = true;
            try
            {
                for (int k = 0; k < h.Ids.Count; k++)
                {
                    if (h.Opened[k] == default && frontRecord.Invoke(records, new object[] { h.Ids[k] }) is object front) h.Opened[k] = (DateTime)openedAt.GetValue(front);
                    List<int> line = null;
                    for (int s = 0; s < h.Sides.Length; s++)
                    {
                        string name = h.Ids[k] + "|" + h.Sides[s];
                        if (!fighters.TryGetValue(k * h.Sides.Length + s, out var n) && !h.Pace.Stocks.ContainsKey(name)) continue;
                        line ??= h.Cells[k].Where(i => touching[i]).ToList();
                        var mine = line.Where(i => held[i] == s).ToList();
                        if (mine.Count == 0) { if (h.Pace.Stocks.TryGetValue(name, out var idle)) { Pace.Step(idle, 1, 0, 0, 0, hours); h.Factor[s][k] = Pace.Factor(idle); } continue; }
                        if (newDay) { h.Haul[s][k] = Haul(h, k, s, mine); h.Line[s][k] = (mine.Count < 4 ? mine : new List<int> { mine[mine.Count / 6], mine[mine.Count / 2], mine[mine.Count * 5 / 6] }).Select(i => (h.CellLat[i], h.CellLon[i])).ToList(); }
                        double share = 0; int asked = 0;
                        for (int j = 0; j < mine.Count; j += Math.Max(1, mine.Count / 12)) { share += (double)supplyAt.Invoke(h.Fronts, new object[] { mine[j], s }); asked++; }
                        var stock = h.Pace.Of(h.Ids[k], h.Sides[s]);
                        bool spent = stock.Spent; // an army without supplies holds its ground: what still moves up is not an attack
                        Pace.Step(stock, share / asked, spent || n == null || n[0] == 0 ? 0 : n[1] / n[0], h.Haul[s][k], stock.Wait, hours);
                        h.Factor[s][k] = Pace.Factor(stock);
                        if (stock.Spent != spent && h.Sides[s] == (string)Dcm.Player.GetValue(h.State))
                            Dcm.Tell(h.State, h.Sides[s], keyName.GetValue(h.Keys[k]) + (stock.Spent ? ": our army has used up its supplies and stops attacking until they are made good." : ": our army has supplies for four days again and can attack."), "Supply");
                    }
                }
            }
            finally { raw = false; }
        }
        catch (Exception ex) { Stop(ex); }
    }

    // How far the line is, on average, from the ground that was this side's when the war began.
    private static double Haul(Here h, int k, int s, List<int> line)
    {
        var start = (byte[])startOwner.GetValue(h.Fronts); var home = h.Cells[k].Where(i => start[i] == s).ToList();
        if (home.Count == 0) return 0;
        double sum = 0; int n = 0;
        foreach (int i in line)
        {
            n++; if (start[i] == s) continue;
            double best = double.MaxValue, c = Math.Cos(h.CellLat[i] * Math.PI / 180);
            foreach (int j in home) { double y = h.CellLat[i] - h.CellLat[j], x = (h.CellLon[i] - h.CellLon[j]) * c, d = x * x + y * y; if (d < best) best = d; }
            sum += Math.Sqrt(best) * 111.2 * 1.25; // the road is longer than the line
        }
        return n == 0 ? 0 : sum / n;
    }

    // Every division that can still fight, with the ground it stands on.
    internal static IEnumerable<(string Side, object Cell)> Standing(object state, object landMap)
    {
        foreach (object d in Dcm.Each(divisions.GetValue(frontsOf.GetValue(state))))
            if (dCell.GetValue(d) is string at && (double)dOrganisation.GetValue(d) > 0 && cellBy.Invoke(landMap, new object[] { at }) is object cell) yield return ((string)dSide.GetValue(d), cell);
    }
    internal static string CellId(object cell) => (string)cellId.GetValue(cell);

    // ---- For the page -----------------------------------------------------------------------------

    internal static IEnumerable<(string Front, string Name, string Side, Pace.Stock Stock)> Armies(object fronts)
    {
        if (!(Of(fronts) is Here h)) yield break;
        for (int k = 0; k < h.Ids.Count; k++) foreach (string s in h.Sides) if (h.Pace.Stocks.TryGetValue(h.Ids[k] + "|" + s, out var stock)) yield return (h.Ids[k], (string)keyName.GetValue(h.Keys[k]), s, stock);
    }

    // The same armies with the places they stand at, for the roads behind them (GroundBridges.cs).
    internal static IEnumerable<(string Front, string Name, string Side, Pace.Stock Stock, List<(double Lat, double Lon)> Line)> Lines(object fronts)
    {
        if (!(Of(fronts) is Here h)) yield break;
        for (int k = 0; k < h.Ids.Count; k++) for (int s = 0; s < h.Sides.Length; s++)
            if (h.Line[s][k] != null && h.Pace.Stocks.TryGetValue(h.Ids[k] + "|" + h.Sides[s], out var stock)) yield return (h.Ids[k], (string)keyName.GetValue(h.Keys[k]), h.Sides[s], stock, h.Line[s][k]);
    }
}
