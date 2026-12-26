using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Sest.RuntimeFixes;

// Missile range answers used again (RangeMemo.cs, RangeMemoRules.cs): which
// shots share, that an answer near the target's distance is not shared, how
// long one holds for the same target, that a new target always gets its own,
// and that the hooks fit the game's methods. The game's own missile code is
// not run here: what it saves is read from the log in a battle.
// RangeMemoTests.exe <flat references> <SEST.RuntimeFixes.dll>
static class RangeMemoTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new Exception("FAILED: " + what); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Shots(); Edges(); Tracks(); Askers(refs); Limit();
        Hooks(Assembly.LoadFrom(Path.GetFullPath(args[1])));
        Console.WriteLine("RangeMemo: " + checks + " checks passed");
    }

    static readonly object sam = new object(), other = new object();
    const float K = RangeMemoRules.KnotsInUnity;

    // A shot at a target `distance` away on `bearing`, flying `closing` knots
    // away from the launcher and `crossing` knots to its right.
    static RangeMemoRules.Shot Make(object weapon, float distance, double bearing, float closing, float crossing, float alt, out float seen, float launchKnots = 0, bool air = false, bool evasive = true, float launchAlt = 0)
    {
        float ux = (float)Math.Sin(bearing), uz = (float)Math.Cos(bearing);
        RangeMemoRules.Shot shot;
        Check(RangeMemoRules.TryShot(weapon, air, evasive, launchKnots, launchAlt, alt, ux * distance, uz * distance,
            (ux * closing + uz * crossing) * K, 0, (uz * closing - ux * crossing) * K, distance, out shot, out seen), "a plain shot is accepted");
        return shot;
    }

    static void Shots()
    {
        float d;
        // 4,000 units is about 145 nm. Values lie in the middle of their steps.
        var a = Make(sam, 4000, 0.3, -450, 100, 150, out d);
        Check(Math.Abs(d - 4000) < 0.5f, "distance");
        for (double b = 0; b < 6.28; b += 0.1)
            Check(a.Equals(Make(sam, 4000, b, -450, 100, 150, out d)) && a.GetHashCode() == Make(sam, 4000, b, -450, 100, 150, out d).GetHashCode(), "the same shot on another bearing shares");
        Check(a.Equals(Make(sam, 4000, 0.3, -450, -100, 150, out d)), "crossing left or right shares");
        Check(a.Equals(Make(sam, 4000, 0.3, -453, 105, 150.3f, out d)), "a small difference shares");
        Check(!a.Equals(Make(other, 4000, 0.3, -450, 100, 150, out d)), "another weapon does not");
        Check(!a.Equals(Make(sam, 4000, 0.3, 450, 100, 150, out d)), "a target going away does not");
        Check(!a.Equals(Make(sam, 4000, 0.3, -470, 100, 150, out d)), "20 knots faster does not");
        Check(!a.Equals(Make(sam, 4000, 0.3, -450, 140, 150, out d)), "40 knots more across does not");
        Check(!a.Equals(Make(sam, 4000, 0.3, -450, 100, 152, out d)), "440 ft higher does not");
        Check(!a.Equals(Make(sam, 4130, 0.3, -450, 100, 150, out d)), "3 per cent farther does not");
        Check(!a.Equals(Make(sam, 4000, 0.3, -450, 100, 150, out d, evasive: false)), "a target that does not dodge does not");
        Check(!a.Equals(Make(sam, 4000, 0.3, -450, 100, 150, out d, air: true)), "a launch from the air does not");
        Check(!a.Equals(Make(sam, 4000, 0.3, -450, 100, 150, out d, launchKnots: 300)), "launch speed counts");
        Check(!a.Equals(Make(sam, 4000, 0.3, -450, 100, 150, out d, launchAlt: 100)), "launch height counts");
        Check(!Make(sam, 4000, 0.3, -450, 100, 9.9f, out d).Equals(Make(sam, 4000, 0.3, -450, 100, 10.1f, out d)), "low and high steps are apart");
        Check(!Make(sam, 4000, 0.3, -450, 100, 1f, out d).Equals(Make(sam, 4000, 0.3, -450, 100, 1.5f, out d)), "110 ft counts near the surface");
        var flee = a; RangeMemoRules.Flee(ref flee, 700, 5, 0.11f, 0.9f, 30);
        Check(!a.Equals(flee), "a target that runs is another question");
        foreach (var change in new Func<RangeMemoRules.Shot>[] {
            () => { var f = a; RangeMemoRules.Flee(ref f, 720, 5, 0.11f, 0.9f, 30); return f; }, () => { var f = a; RangeMemoRules.Flee(ref f, 700, 6, 0.11f, 0.9f, 30); return f; },
            () => { var f = a; RangeMemoRules.Flee(ref f, 700, 5, 0.12f, 0.9f, 30); return f; }, () => { var f = a; RangeMemoRules.Flee(ref f, 700, 5, 0.11f, 0.5f, 30); return f; },
            () => { var f = a; RangeMemoRules.Flee(ref f, 700, 5, 0.11f, 0.9f, 20); return f; } })
            Check(!flee.Equals(change()), "how the target runs counts");
        // Shots that share never differ by more than the steps say.
        var random = new Random(20261226);
        var first = new Dictionary<RangeMemoRules.Shot, float[]>();
        int shared = 0;
        for (int i = 0; i < 200000; i++)
        {
            var v = new[] { 1000 + (float)random.NextDouble() * 200, -500 + (float)random.NextDouble() * 40, (float)random.NextDouble() * 40, 100 + (float)random.NextDouble() * 5 };
            float ux = (float)Math.Sin(i), uz = (float)Math.Cos(i); RangeMemoRules.Shot s;
            RangeMemoRules.TryShot(sam, false, true, 0, 0, v[3], ux * v[0], uz * v[0], (ux * v[1] + uz * v[2]) * K, 0, (uz * v[1] - ux * v[2]) * K, v[0], out s, out d);
            float[] w;
            if (!first.TryGetValue(s, out w)) { first.Add(s, v); continue; }
            shared++;
            if (!(Math.Abs(v[0] / w[0] - 1) < 0.0156 && Math.Abs(v[1] - w[1]) < 10.1 && Math.Abs(v[2] - w[2]) < 20.1 && Math.Abs(v[3] - w[3]) < 1.01)) Check(false, "shots that share are alike");
        }
        Check(shared > 190000, "like shots share: " + shared);
        RangeMemoRules.Shot none;
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity })
        {
            Check(!RangeMemoRules.TryShot(sam, false, true, 0, 0, bad, 100, 100, 0, 0, 0, 100, out none, out d), "bad height left to the game");
            Check(!RangeMemoRules.TryShot(sam, false, true, 0, 0, 1, bad, 100, 0, 0, 0, 100, out none, out d), "bad place left to the game");
            Check(!RangeMemoRules.TryShot(sam, false, true, 0, 0, 1, 100, 100, bad, 0, 0, 100, out none, out d), "bad velocity left to the game");
            Check(!RangeMemoRules.TryShot(sam, false, true, bad, 0, 1, 100, 100, 0, 0, 0, 100, out none, out d), "bad launch speed left to the game");
            Check(!RangeMemoRules.TryShot(sam, false, true, 0, 0, 1, 100, 100, 0, 0, 0, bad, out none, out d), "bad reach left to the game");
        }
        Check(!RangeMemoRules.TryShot(sam, false, true, 0, 0, 1, 0.3f, 0.3f, 0, 0, 0, 1, out none, out d), "a target on top of the launcher left to the game");
        Check(!RangeMemoRules.TryShot(null, false, true, 0, 0, 1, 100, 100, 0, 0, 0, 100, out none, out d), "no weapon left to the game");
    }

    static void Edges()
    {
        foreach (float edge in new[] { RangeMemoRules.RangeEdge, RangeMemoRules.EscapeEdge })
        {
            float d, got; var shot = Make(sam, 4000, 1, -450, 100, 150, out d);
            for (float ratio = 0; ratio < 3; ratio += 0.01f)
            {
                var answers = new RangeAnswers(edge);
                answers.Put(shot, 4000, 4000 * ratio);
                bool near = Math.Abs(ratio - 1) < edge - 0.001f, clear = Math.Abs(ratio - 1) > edge + 0.001f;
                bool found = answers.TryGet(shot, 4000, out got);
                Check(!(near && found), "an answer that decides is not reused, ratio " + ratio);
                Check(!clear || found && got == 4000 * ratio, "a clear answer is reused as it was, ratio " + ratio);
                // Wherever in the step the next shot lies, in range stays in range.
                foreach (float next in new[] { 3940f, 4000f, 4060f })
                    if (answers.TryGet(shot, next, out got)) Check((got >= next) == (ratio >= 1), "in or out of range as before, ratio " + ratio);
            }
            var bad = new RangeAnswers(edge);
            bad.Put(shot, 4000, float.NaN); bad.Put(shot, 4000, float.PositiveInfinity);
            Check(bad.Count == 0, "no answer is kept from a bad number");
        }
    }

    // Straight flight unless told otherwise; 4.6 units a second is 600 knots.
    static RangeTracks.Place At(float x, float z, float vx, float vz, float y = 150, float launch = 0) { return new RangeTracks.Place { X = x, Y = y, Z = z, VX = vx, VZ = vz, LaunchSpeed = launch }; }

    static void Tracks()
    {
        object a = new object(), b = new object(); float got;
        // How long each kind of answer holds.
        foreach (var row in new[] { new[] { 1.0, 0.25, 1 }, new[] { 1.02, 0.25, 1 }, new[] { 0.98, 0.25, 1 }, new[] { 1.05, 1.5, 6 }, new[] { 0.92, 1.5, 6 }, new[] { 1.3, 3, 8 }, new[] { 0.7, 3, 8 }, new[] { 1.8, 6, 8 }, new[] { 0.3, 6, 8 } })
        {
            float r = (float)(1000 * row[0]);
            Check(RangeTracks.Holds(r, 1000, false, false) == row[1] && RangeTracks.Holds(r, 1000, false, true) == row[2], "holds, ratio " + row[0]);
            Check(RangeTracks.Holds(r, 1000, true, false) <= 1.5, "a turn: 1.5 s at most");
            var one = new RangeTracks(); one.Put(a, sam, true, At(1000, 0, 0, 0), 50, r);
            Check(one.TryGet(a, sam, true, At(1000, 0, 0, 0), 50 + row[1] - 0.01, false, out got) && got == r, "held, ratio " + row[0]);
            one = new RangeTracks(); one.Put(a, sam, true, At(1000, 0, 0, 0), 50, r);
            Check(!one.TryGet(a, sam, true, At(1000, 0, 0, 0), 50 + row[1] + 0.01, false, out got), "over, ratio " + row[0]);
            Check(one.TryGet(a, sam, true, At(1000, 0, 0, 0), 50 + row[2] - 0.01, true, out got), "a full frame waits longer, ratio " + row[0]);
            Check(!one.TryGet(a, sam, true, At(1000, 0, 0, 0), 50 + row[2] + 0.01, true, out got), "but not for ever, ratio " + row[0]);
        }
        var tracks = new RangeTracks(); tracks.Put(a, sam, true, At(4000, 0, -4.6f, 0), 100, 2800);
        Check(!tracks.TryGet(b, sam, true, At(4000, 0, -4.6f, 0), 100, true, out got), "another launcher asks for itself");
        Check(!tracks.TryGet(a, other, true, At(4000, 0, -4.6f, 0), 100, true, out got), "another weapon too");
        Check(!tracks.TryGet(a, sam, false, At(4000, 0, -4.6f, 0), 100, true, out got), "a target that does not dodge is another question");
        Check(!tracks.TryGet(a, sam, true, At(4000, 0, -4.6f, 0), 99, true, out got), "not before it was worked out");
        // A new target is always worked out, also in a full frame.
        Check(!tracks.TryGet(a, sam, true, At(4000, 30, -4.6f, 0), 101, true, out got), "a target 1 nm to the side is new");
        Check(!tracks.TryGet(a, sam, true, At(3995, 0, -15, 0), 101, true, out got), "one three times as fast is new");
        Check(!tracks.TryGet(a, sam, true, At(3995, 0, -4.6f, 0, 170), 101, true, out got), "one 4,400 ft higher is new");
        Check(tracks.TryGet(a, sam, true, At(3995.4f, 0, -4.6f, 0), 101, false, out got) && got == 2800, "the same target a second on");
        // Asked every second and flying on, it is worked out anew in time.
        tracks = new RangeTracks(); int worked = 0; double last = 0, longest = 0;
        for (int t = 0; t < 120; t++)
        {
            var place = At(4000 - 4.6f * t, 0, -4.6f, 0); float real = 2500;
            if (!tracks.TryGet(a, sam, true, place, t, false, out got)) { worked++; longest = Math.Max(longest, t - last); last = t; tracks.Put(a, sam, true, place, t, real); got = real; }
            Check(got == real, "the answer");
        }
        Check(worked == 40 && longest == 3, "every third answer worked out: " + worked + ", longest " + longest);
        // A fighter in a 5 g circle stays one target, asked each second.
        tracks = new RangeTracks(); worked = 0; double turn = 5 * 9.81 / 309; float px = 3000, pz = 0;
        for (int t = 0; t < 60; t++)
        {
            float vx = (float)(4.6 * Math.Sin(turn * t)), vz = (float)(4.6 * Math.Cos(turn * t));
            var place = At(px, pz, vx, vz);
            if (!tracks.TryGet(a, sam, true, place, t, false, out got)) { worked++; tracks.Put(a, sam, true, place, t, 2000); }
            px += vx; pz += vz;
        }
        Check(worked >= 25 && worked <= 31, "worked out every other second in a hard turn: " + worked);
        // A fast launcher: a parked target seems to move.
        tracks = new RangeTracks(); tracks.Put(a, sam, true, At(2000, 0, 0, 0, 0, 4.6f), 10, 1000);
        Check(tracks.TryGet(a, sam, true, At(1995.4f, 0, 0, 0, 0, 4.6f), 11, false, out got), "the launcher's own way is allowed for");
        // Two in close company: each question meets the nearer one.
        tracks = new RangeTracks(); tracks.Put(a, sam, true, At(4000, 0, -4.6f, 0), 0, 2000); tracks.Put(a, sam, true, At(4000, 3, -4.6f, 0), 0, 2010);
        Check(tracks.TryGet(a, sam, true, At(3995.4f, 3, -4.6f, 0), 1, false, out got) && got == 2010, "the nearer of two");
        Check(tracks.TryGet(a, sam, true, At(3995.4f, 0, -4.6f, 0), 1, false, out got) && got == 2000, "and the other");
        tracks = new RangeTracks(); tracks.Put(a, sam, true, At(4000, 0, 0, 0), 0, float.NaN); tracks.Put(a, sam, true, At(float.NaN, 0, 0, 0), 0, 1); Check(tracks.Count == 0, "no bad number kept");
        for (int i = 0; i < 5000; i++) tracks.Put(new object(), sam, true, At(4000, 0, 0, 0), 0, 1);
        for (int i = 0; i < 500; i++) tracks.Put(a, sam, true, At(4000, i * 10, 0, 0), 0, 1);
        Check(tracks.Count <= 2000 && !tracks.TryGet(a, sam, true, At(4000, 0, 0, 0), 0, false, out got) && tracks.TryGet(a, sam, true, At(4000, 4990, 0, 0), 0, false, out got), "bounded, newest kept");
        tracks.Clear(); Check(tracks.Count == 0, "cleared");
    }

    static class Asker
    {
        internal static string Seen;
        [MethodImpl(MethodImplOptions.NoInlining)] internal static int Asks(int x) { return Outer(x) + 1; }
        [MethodImpl(MethodImplOptions.NoInlining)] internal static int Outer(int x) { return x + 1; }
        public static void Before() { }
        public static void After() { Seen = new System.Diagnostics.StackTrace(1, false).ToString(); }
    }

    static void Askers(string refs)
    {
        Check(RangeAskers.Method("  at SeaPower.AI.OnFixedUpdate () [0x00012] in <abc>:0 ") == "AI.OnFixedUpdate", "a plain line");
        Check(RangeAskers.Method("  at (wrapper dynamic-method) SeaPower.AI.DMD<SeaPower.AI::OnFixedUpdate>(SeaPower.AI)") == "AI.OnFixedUpdate", "a patched method");
        Check(RangeAskers.Method("  at (wrapper dynamic-method) MonoMod.Utils.DynamicMethodDefinition.SeaPower.AI.OnFixedUpdate_Patch2(SeaPower.AI)") == "AI.OnFixedUpdate", "a patched method, other form");
        Check(RangeAskers.Method("") == null && RangeAskers.Method("(wrapper x") == null && RangeAskers.Method("at DMD<x") == null, "odd lines");
        string trace = "at Sest.RuntimeFixes.RangeMemo.AfterRange ()\n at (wrapper dynamic-method) SeaPower.KinematicsCache.DMD<SeaPower.KinematicsCache::CalcMaxRange>(x)\n at SeaPower.AmmunitionParameters.MaxRangeRough (a)\n at SeaPower.WeaponSystemLauncher.OnUpdate ()\n at SeaPower.ObjectBase.OnUpdate ()";
        Check(RangeAskers.Name(trace) == "WeaponSystemLauncher.OnUpdate < ObjectBase.OnUpdate", "the asker above the range methods");
        Check(RangeAskers.Name("") == "unknown", "no trace");
        // This runtime's own words for methods under Harmony.
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll")); Patched();
        Check(RangeAskers.Name(Asker.Seen) == "Asker.Outer < Asker.Asks", "read through real patches: " + RangeAskers.Name(Asker.Seen));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Patched()
    {
        // By reflection, as the plugin does: the test is not compiled against Harmony.
        var harmony = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "0Harmony");
        var type = harmony.GetType("HarmonyLib.Harmony", true); var method = harmony.GetType("HarmonyLib.HarmonyMethod", true);
        var patch = type.GetMethods().First(m => m.Name == "Patch" && !m.IsStatic);
        Func<string, object> hook = n => Activator.CreateInstance(method, typeof(Asker).GetMethod(n, All));
        foreach (var pair in new[] { new[] { "Outer", "After" }, new[] { "Asks", "Before" } })
        {
            var args = new object[patch.GetParameters().Length]; args[0] = typeof(Asker).GetMethod(pair[0], All);
            args[Array.FindIndex(patch.GetParameters(), p => p.Name == (pair[1] == "After" ? "postfix" : "prefix"))] = hook(pair[1]);
            patch.Invoke(Activator.CreateInstance(type, "test." + pair[0]), args);
        }
        Check(Asker.Asks(1) == 3, "the patched methods still answer");
    }

    static void Limit()
    {
        var answers = new RangeAnswers(0.1f); float d;
        for (int i = 0; i < RangeAnswers.Limit + 5; i++)
        {
            var shot = new RangeMemoRules.Shot { Weapon = sam, Reach = i };
            answers.Put(shot, 100, 200);
            if (answers.Count > RangeAnswers.Limit) Check(false, "bounded");
        }
        Check(answers.Count == 5, "starts afresh when full");
        Check(answers.TryGet(new RangeMemoRules.Shot { Weapon = sam, Reach = RangeAnswers.Limit + 1 }, 100, out d) && d == 200, "newest kept");
        answers.Clear(); Check(answers.Count == 0, "cleared");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Hooks(Assembly rt)
    {
        var type = rt.GetType("Sest.RuntimeFixes.RangeMemo", true);
        foreach (var set in new[] { new[] { "RangeTarget", "BeforeRange", "AfterRange" }, new[] { "EscapeTarget", "BeforeEscape", "AfterEscape" } })
        {
            var target = (MethodInfo)type.GetMethod(set[0], All).Invoke(null, null);
            Check(target != null, set[0]);
            var named = target.GetParameters().ToDictionary(p => p.Name, p => p.ParameterType);
            foreach (string hook in set.Skip(1))
                foreach (var p in type.GetMethod(hook, All).GetParameters())
                {
                    if (p.Name == "__state") continue;
                    var want = p.Name == "__instance" ? target.DeclaringType : p.Name == "__result" ? target.ReturnType : named.ContainsKey(p.Name) ? named[p.Name] : null;
                    Check(want != null && want == (p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType), hook + " takes " + p.Name + " as " + target.Name + " has it");
                }
        }
    }
}
