using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

internal enum MapToolStyle { Air, Surface, Subsurface, Radar, Known, Track, Pass, Sonar }

// What MNO's tactical map layers draw, worked out without game types: points
// are bearing and range (nm) from the unit a shape belongs to.
internal static class MapToolsRules
{
    internal const double ShipHeightM = 15, HighAircraftM = 10000;

    // One weapon as a ring: its range and the arcs its mounts can fire in,
    // from the bow (centre, width).
    internal sealed class Weapon
    {
        internal string Name;
        internal int Target;                       // 0 air, 1 surface and land, 2 submarines; 3 a radar, 4 a sonar
        internal double Nm;
        internal List<double[]> Arcs = new List<double[]>();
    }
    internal sealed class Ring
    {
        internal MapToolStyle Style;
        internal string Label;
        internal double Nm, LabelBearing;
        internal readonly List<List<double[]>> Parts = new List<List<double[]>>();
    }

    // For each kind of target the weapon that reaches farthest; one ring each,
    // cut to its arcs turned to the unit's heading.
    internal static List<Ring> Rings(IEnumerable<Weapon> weapons, double heading, bool known)
    {
        var best = new Weapon[3];
        foreach (var w in weapons)
            if (w.Target >= 0 && w.Target < 3 && w.Nm > 0 && !double.IsInfinity(w.Nm) && (best[w.Target] == null || w.Nm > best[w.Target].Nm)) best[w.Target] = w;
        var o = new List<Ring>();
        for (int i = 0; i < 3; i++)
        {
            var w = best[i];
            if (w == null) continue;
            var ring = One(w, heading, known, 20 * i);
            o.Add(ring);
        }
        return o;
    }

    internal static Ring One(Weapon w, double heading, bool known, double labelBearing)
    {
        var ring = new Ring { Style = w.Target == 3 ? MapToolStyle.Radar : w.Target == 4 ? MapToolStyle.Sonar : known ? MapToolStyle.Known : (MapToolStyle)w.Target, Nm = w.Nm, Label = Text(w), LabelBearing = labelBearing };
        var arcs = w.Arcs.Count == 0 ? new List<double[]> { new double[] { 0, 360 } } : TacticalRules.Union(w.Arcs);
        bool whole = arcs.Count == 1 && arcs[0][1] - arcs[0][0] >= 359.5;
        foreach (var a in arcs) ring.Parts.Add(TacticalRules.Sector(whole ? 0 : a[0] + heading, whole ? 360 : a[1] + heading, w.Nm));
        if (!whole && arcs.Count > 0) ring.LabelBearing = TacticalRules.Norm(heading + (arcs[0][0] + arcs[0][1]) / 2);
        return ring;
    }

    // Farther than this, or over a pole, a ring is drawn on the globe: the
    // game's flat grid folds back at the pole.
    internal const double FlatNm = 1500;
    internal static bool OnGlobe(double latitude, double nm) => nm > FlatNm || Math.Abs(latitude) + nm / 60 > 88;

    internal static string Text(Weapon w) => w.Name + " " + TacticalRules.Range(w.Nm) + " nm";

    // What the right-click menu lists: each name once, the farthest first. The
    // mounts of one name share an entry, with all their arcs.
    internal static List<Weapon> Entries(IEnumerable<Weapon> all)
    {
        var o = new List<Weapon>();
        foreach (var w in all)
        {
            if (string.IsNullOrWhiteSpace(w.Name) || !(w.Nm > 0) || double.IsInfinity(w.Nm)) continue;
            var had = o.Find(x => x.Name == w.Name);
            if (had == null) { o.Add(new Weapon { Name = w.Name, Target = w.Target, Nm = w.Nm, Arcs = new List<double[]>(w.Arcs) }); continue; }
            if (w.Nm > had.Nm) { had.Nm = w.Nm; had.Target = w.Target; }
            // No arcs means all round.
            if (w.Arcs.Count == 0 || had.Arcs.Count == 0) had.Arcs.Clear(); else had.Arcs.AddRange(w.Arcs);
        }
        o.Sort((a, b) => a.Nm != b.Nm ? b.Nm.CompareTo(a.Nm) : string.CompareOrdinal(a.Name, b.Name));
        return o;
    }

    // A sensor's view, from one side to the other in degrees to starboard of
    // its mount, as an arc (centre, width) from north; null when it is all round.
    internal static double[] View(double from, double to, double mountBearing)
    {
        double width = to - from;
        if (width <= 0) width += 360;
        return width >= 359.5 ? null : new[] { TacticalRules.Norm(mountBearing + from + width / 2), width };
    }

    // The farthest a radar sees something at one height: its own range, or the horizon.
    internal static Ring Radar(string what, double maxNm, double horizonNm, double labelBearing)
    {
        double nm = Math.Min(maxNm, horizonNm);
        if (!(nm > 0)) return null;
        var r = new Ring { Style = MapToolStyle.Radar, Nm = nm, Label = what + " " + TacticalRules.Range(nm) + " nm", LabelBearing = labelBearing };
        r.Parts.Add(TacticalRules.Sector(0, 360, nm));
        return r;
    }

    // Which layers are on, kept between missions: "1|weapons|radar|contacts".
    internal static string Encode(bool[] on) => "1|" + (on[0] ? 1 : 0) + "|" + (on[1] ? 1 : 0) + "|" + (on[2] ? 1 : 0);
    internal static bool[] Parse(string text)
    {
        var o = new bool[3];
        var p = (text ?? "").Trim().Split('|');
        if (p.Length == 4 && p[0] == "1") for (int i = 0; i < 3; i++) o[i] = p[i + 1] == "1";
        return o;
    }
}
