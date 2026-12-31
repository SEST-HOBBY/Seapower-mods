using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// A fleet ledger: the ships a side went to war with, and nothing more.
//
// Navies fight a war of weeks or months with the hulls they have. A destroyer
// takes years to build, so a ship sunk is a ship gone, and what a side can put
// to sea is what it began with less what it has lost. The ledger keeps that
// count by class for each side and answers three questions:
//
//   May this be built during the war?       MayBuild  (aircraft, troops and
//                                           small craft yes, warships no)
//   How many of a class are left off the map, in port or on other stations?
//                                           Reserve = start - lost - afloat
//   A group is to be sent out: which of the ships asked for exist?
//                                           Draw (a like ship takes the place
//                                           of one that is not there)
//
// It holds counts, not the host's ships: who is afloat is told to it each time
// it is asked, so a ship that sails home and comes out again is the same ship,
// and a ship that joins a side later (a country entering the war) is taken in
// by Sight. Nothing here knows Sea Power, Unity or Dynamic Campaign Mod; the
// host's adapter is WorldFixedFleet.cs. The same ledger serves a campaign of
// missions, a strategic game on paper or a rule that keeps part of a navy in
// maintenance: Hold and Release move ships in and out of the reserve by name
// of class, and the saved form below is plain text with a version.
//
// Whole numbers only, ordinal order everywhere: the same calls give the same
// ledger and the same saved text on every machine.
internal sealed class FleetLedger
{
    internal const string Format = "mno-fleet-ledger/1";

    internal sealed class Side
    {
        // Ships of each class this side began with, or took in later.
        internal readonly SortedDictionary<string, int> Start = new SortedDictionary<string, int>(StringComparer.Ordinal);
        // Ships of each class lost for good.
        internal readonly SortedDictionary<string, int> Lost = new SortedDictionary<string, int>(StringComparer.Ordinal);
        // Ships of each class held back from the reserve (refit, maintenance): they exist, and cannot be drawn.
        internal readonly SortedDictionary<string, int> Held = new SortedDictionary<string, int>(StringComparer.Ordinal);
        // The host's own numbers of the ships counted as lost, so that one loss told twice counts once.
        internal readonly SortedSet<int> LostIds = new SortedSet<int>();

        internal int StartTotal => Start.Values.Sum();
        internal int LostTotal => Lost.Values.Sum();
    }

    internal readonly SortedDictionary<string, Side> Sides = new SortedDictionary<string, Side>(StringComparer.Ordinal);
    // The largest displacement, in tonnes, that can still be built during the war. Below it: boats and craft.
    internal int SmallCraftTonnes = DefaultSmallCraftTonnes;
    internal const int DefaultSmallCraftTonnes = 1000;

    internal Side Of(string side)
    {
        if (!Sides.TryGetValue(side ?? "", out var s)) Sides[side ?? ""] = s = new Side();
        return s;
    }

    private static int Get(IDictionary<string, int> table, string key) => key != null && table.TryGetValue(key, out int n) ? n : 0;
    private static void Add(IDictionary<string, int> table, string key, int by)
    {
        int n = Get(table, key) + by;
        if (n > 0) table[key] = n; else table.Remove(key);
    }

    // ---- What may be built ---------------------------------------------------

    internal enum Build { Aircraft, Troops, Ship }

    // Aircraft come off a running line and troops are raised in weeks; a ship is
    // built in the war only if she is a boat.
    internal bool MayBuild(Build kind, double tonnes) => kind != Build.Ship || tonnes < SmallCraftTonnes;

    // ---- Who is there ----------------------------------------------------------

    // The ships of a side that are afloat now, by class. A class with more
    // ships afloat and lost than the ledger knows has grown (the first look at
    // a new war, or a country that joined): the ledger takes them in.
    internal void Sight(string side, IDictionary<string, int> afloat)
    {
        var s = Of(side);
        foreach (var p in afloat)
        {
            int known = Get(s.Start, p.Key), needed = p.Value + Get(s.Lost, p.Key) + Get(s.Held, p.Key);
            if (needed > known) s.Start[p.Key] = needed;
        }
    }

    // A ship is lost for good. The host's number makes a second telling harmless; 0 = no number, always counted.
    internal bool Lose(string side, string unit, int id = 0)
    {
        if (string.IsNullOrEmpty(unit)) return false;
        var s = Of(side);
        if (id != 0 && !s.LostIds.Add(id)) return false;
        Add(s.Lost, unit, 1);
        // A ship never seen afloat by the ledger and now lost was there all the same.
        if (Get(s.Start, unit) < Get(s.Lost, unit) + Get(s.Held, unit)) s.Start[unit] = Get(s.Lost, unit) + Get(s.Held, unit);
        return true;
    }

    // Ships of a class off the map and free to be sent out.
    internal int Reserve(string side, string unit, IDictionary<string, int> afloat)
    {
        var s = Of(side);
        return Math.Max(0, Get(s.Start, unit) - Get(s.Lost, unit) - Get(s.Held, unit) - Get(afloat, unit));
    }

    internal int ReserveTotal(string side, IDictionary<string, int> afloat) => Of(side).Start.Keys.Sum(u => Reserve(side, u, afloat));

    // Ships kept back from the reserve, and given back to it. Returns how many moved.
    internal int Hold(string side, string unit, int ships, IDictionary<string, int> afloat)
    {
        int moved = Math.Max(0, Math.Min(ships, Reserve(side, unit, afloat)));
        if (moved > 0) Add(Of(side).Held, unit, moved);
        return moved;
    }

    internal int Release(string side, string unit, int ships)
    {
        var s = Of(side);
        int moved = Math.Max(0, Math.Min(ships, Get(s.Held, unit)));
        if (moved > 0) Add(s.Held, unit, -moved);
        return moved;
    }

    // ---- Sending a group out ---------------------------------------------------

    // The ships a group is to have, one answer for each asked: the class
    // itself while one is in reserve, else the ship in reserve of the same kind
    // (kind: "submarine", "carrier", ... as the host names them) nearest to her
    // in strength, else null: there is no such ship left. Ships already given
    // to this group are counted, and ships asked for by name are given before any
    // stand-in. Ties go to the class first in ordinal order.
    internal List<string> Draw(string side, IList<string> asked, IDictionary<string, int> afloat, Func<string, string> kind, Func<string, double> strength)
    {
        var taken = new Dictionary<string, int>(StringComparer.Ordinal);
        int Left(string unit) => Reserve(side, unit, afloat) - Get(taken, unit);
        var given = new List<string>(asked.Count);
        var s = Of(side);
        // First every ship that is there herself, then the stand-ins: a ship is never taken from the one who asked for her by name.
        foreach (string unit in asked)
        {
            string ship = !string.IsNullOrEmpty(unit) && Left(unit) > 0 ? unit : null;
            if (ship != null) Add(taken, ship, 1);
            given.Add(ship);
        }
        for (int i = 0; i < asked.Count; i++)
        {
            string unit = asked[i];
            if (given[i] != null || string.IsNullOrEmpty(unit)) continue;
            string wanted = kind?.Invoke(unit) ?? "", ship = null;
            double was = strength?.Invoke(unit) ?? 0, best = double.MaxValue;
            foreach (string other in s.Start.Keys)
            {
                if (Left(other) <= 0 || (kind?.Invoke(other) ?? "") != wanted) continue;
                double off = Math.Abs((strength?.Invoke(other) ?? 0) - was);
                if (off < best) { best = off; ship = other; }
            }
            if (ship != null) Add(taken, ship, 1);
            given[i] = ship;
        }
        return given;
    }

    // ---- Saved form ------------------------------------------------------------

    // { "format": "mno-fleet-ledger/1", "smallCraftTonnes": 1000,
    // Numbers are written as the host's JSON writes them (doubles holding whole numbers).
    //   "sides": { "red": { "start": { "unit": 3 }, "lost": { ... }, "held": { ... }, "lostIds": [ 12, 40 ] } } }
    internal Dictionary<string, object> Save()
    {
        Dictionary<string, object> Table(IDictionary<string, int> t) => t.ToDictionary(p => p.Key, p => (object)(double)p.Value);
        var sides = new Dictionary<string, object>();
        foreach (var p in Sides)
            sides[p.Key] = new Dictionary<string, object> {
                ["start"] = Table(p.Value.Start), ["lost"] = Table(p.Value.Lost), ["held"] = Table(p.Value.Held),
                ["lostIds"] = p.Value.LostIds.Select(i => (object)(double)i).ToList() };
        return new Dictionary<string, object> { ["format"] = Format, ["smallCraftTonnes"] = (double)SmallCraftTonnes, ["sides"] = sides };
    }

    // Reads Save's form. A later format is refused, not guessed at.
    internal static FleetLedger Load(IDictionary<string, object> saved)
    {
        if (saved == null || !(saved.TryGetValue("format", out object f) && f as string == Format))
            throw new FormatException("not a fleet ledger of format " + Format);
        int Whole(object value) => Convert.ToInt32(value, CultureInfo.InvariantCulture);
        var ledger = new FleetLedger();
        if (saved.TryGetValue("smallCraftTonnes", out object tonnes)) ledger.SmallCraftTonnes = Whole(tonnes);
        if (saved.TryGetValue("sides", out object sides) && sides is IDictionary<string, object> all)
            foreach (var p in all)
            {
                if (!(p.Value is IDictionary<string, object> one)) continue;
                var s = ledger.Of(p.Key);
                void Read(string name, IDictionary<string, int> into)
                {
                    if (one.TryGetValue(name, out object t) && t is IDictionary<string, object> table)
                        foreach (var q in table) { int n = Whole(q.Value); if (n > 0) into[q.Key] = n; }
                }
                Read("start", s.Start); Read("lost", s.Lost); Read("held", s.Held);
                if (one.TryGetValue("lostIds", out object ids) && ids is System.Collections.IEnumerable list && !(ids is string))
                    foreach (object id in list) s.LostIds.Add(Whole(id));
            }
        return ledger;
    }
}
