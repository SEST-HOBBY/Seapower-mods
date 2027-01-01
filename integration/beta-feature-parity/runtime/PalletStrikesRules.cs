using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// What a pallet box holds, read from its own ammunition file (no list of
// boxes, so another mod's boxes count too): a missile whose submunition
// launchers all release one and the same round, which flies much faster than
// the box sinks. A missile that sheds chaff on its way (the R-500 of Warsaw
// Pact, 550 kn) is not a box: what it releases has no speed of its own.
internal sealed class PalletBox
{
    internal string Round;
    internal int Count;
    // The box's own MaxVelocity: how it sinks under its parachute.
    internal double Knots;
    // Seconds from the drop until the last round has left the box and flies.
    internal double Release;
    // Each missile in the order it leaves, and how the box looks on its way down.
    internal List<Drop> Drops = new List<Drop>();
    internal List<Look> Looks = new List<Look>();

    // Seconds after the drop, seconds it then falls without its engine, and its
    // place in the hanging box (metres: right, up, ahead).
    internal struct Drop { internal double At, Fall; internal float X, Y, Z; }
    // From when the box shows which part of its model, turned by these degrees.
    internal struct Look { internal double From; internal string Mesh; internal float X, Y, Z; }

    // How many missiles have to be out this many seconds after the drop.
    internal int Due(double seconds) => Drops.Count(d => d.At <= seconds);

    // Which of these targets the next missile takes: the one with the fewest
    // missiles so far; among equals the first, which is the one aimed at.
    internal static int Next(IList<int> sent)
    {
        int best = -1;
        for (int i = 0; i < sent.Count; i++) if (best < 0 || sent[i] < sent[best]) best = i;
        return best;
    }

    // value(section, key): the file's text for a key, null or "" when absent.
    // Null when the file is not a box.
    internal static PalletBox Read(Func<string, string, string> value)
    {
        if (!Clean(value("General", "Type")).Equals("Missile", StringComparison.OrdinalIgnoreCase)) return null;
        int launchers = (int)Number(value("Models", "NumberOfSubmunitionLaunchers"));
        double knots = Number(value("Guidance", "MaxVelocity"));
        if (launchers < 1 || launchers > 100 || knots <= 0) return null;
        string round = null;
        int count = 0;
        double release = 0;
        var drops = new List<Drop>();
        for (int i = 1; i <= launchers; i++)
        {
            string ammo = Clean(value("Models", "Submunition" + i + "Ammunition"));
            int n = (int)Number(value("Models", "Submunition" + i + "Count"));
            if (ammo.Length == 0 || n < 1 || (round != null && round != ammo)) return null;
            round = ammo;
            count += n;
            double from = Number(value("Models", "Submunition" + i + "Time")), apart = Number(value("Models", "Submunition" + i + "Interval")), fall = Number(value("Models", "Submunition" + i + "InitialDrop"));
            release = Math.Max(release, from + (n - 1) * apart + fall);
            float[] place = Three(value("Models", "Submunition" + i + "Position")), step = Three(value("Models", "Submunition" + i + "Spacing"));
            for (int k = 0; k < n && k < 100; k++) drops.Add(new Drop { At = from + k * apart, Fall = fall, X = place[0] + k * step[0], Y = place[1] + k * step[1], Z = place[2] + k * step[2] });
        }
        return new PalletBox { Round = round, Count = count, Knots = knots, Release = release, Drops = drops.OrderBy(d => d.At).ToList(), Looks = Parts(value) };
    }

    // The stages that draw a part of the model of their own; those that only
    // move the packed box about are left out, and it stays as it was loaded.
    private static List<Look> Parts(Func<string, string, string> value)
    {
        var o = new List<Look>();
        string empty = Clean(value("Models", "ResourcesMesh"));
        int stages = (int)Number(value("Models", "NumberOfStages"));
        double from = 0;
        for (int i = 1; i <= stages && i <= 50; i++)
        {
            string mesh = Clean(value("Models", "Stage" + i + "Mesh"));
            if (mesh.Length > 0 && mesh != empty) { float[] turn = Three(value("Models", "Stage" + i + "MeshRotation")); o.Add(new Look { From = from, Mesh = mesh, X = turn[0], Y = turn[1], Z = turn[2] }); }
            from = Number(value("Models", "Stage" + i + "SeparationTime"));
        }
        return o;
    }

    private static float[] Three(string text)
    {
        var parts = Clean(text).Split(',');
        var o = new float[3];
        for (int i = 0; i < 3 && i < parts.Length; i++) o[i] = (float)Number(parts[i]);
        return o;
    }

    // The round's own speed in knots, from its file; 0 when not known.
    internal static double Speed(Func<string, string, string> round) => round == null ? 0 : Number(round("Guidance", "MaxVelocity"));

    // From the drop to the hit: the box sinks while its rounds leave it, then a
    // round flies the whole way at its own speed (the strike planner's timing).
    internal double Flight(double nm, double roundKnots) => Release + nm / roundKnots * 3600;

    // The round does the flying: at least twice the box's speed.
    internal bool Carries(double roundKnots) => roundKnots >= 2 * Knots;

    private static string Clean(string text) => (text ?? "").Split(new[] { "//" }, StringSplitOptions.None)[0].Trim();

    private static double Number(string text) =>
        double.TryParse(Clean(text), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : 0;
}
