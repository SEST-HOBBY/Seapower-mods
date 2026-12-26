using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Sest.RuntimeFixes;

// Missile range answers shared by like shots, and units' checks spread over
// their interval (RangeMemo.cs, RangeMemoRules.cs): which shots share, that an
// answer near the target's distance is never reused, how the checks spread,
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
        Shots(); Edges(); Recent(); Askers(refs); Spread(); Limit();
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

    static void Recent()
    {
        float d, got; var shot = Make(sam, 4000, 1, -450, 100, 150, out d); object a = new object(), b = new object();
        var recent = new RecentAnswers();
        recent.Put(a, shot, 4000, 100, 4050);
        Check(recent.TryGet(a, shot, 4000, 100, out got) && got == 4050, "the same moment, also while paused");
        Check(recent.TryGet(a, shot, 3995, 100.2, out got) && got == 4050, "the same launcher a moment later");
        Check(!recent.TryGet(b, shot, 4000, 100, out got), "another launcher asks for itself");
        Check(!recent.TryGet(a, shot, 4000, 100.25, out got), "over after a quarter of a second");
        Check(!recent.TryGet(a, shot, 4000, 99.9, out got), "not before it was worked out (a save loaded)");
        Check(!recent.TryGet(a, shot, 3980, 100.1, out got) && !recent.TryGet(a, shot, 4020, 100.1, out got), "not for a target half a per cent nearer or farther");
        recent.Put(b, shot, 4000, 100, float.NaN); Check(recent.Count == 1, "no bad number kept");
        for (int i = 0; i < 9000; i++) recent.Put(new object(), shot, 4000, 100, 1);
        Check(recent.Count <= 4000, "bounded"); recent.Clear(); Check(recent.Count == 0, "cleared");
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

    static void Spread()
    {
        foreach (int units in new[] { 10, 50, 130, 400 })
        {
            // 30 steps a second, the game's own at 30 frames.
            var steps = new int[30];
            for (int i = 1; i <= units; i++)
            {
                double f = RangeMemoRules.Forward(i, 1);
                Check(f >= 0 && f <= 0.9, "forward by at most 0.9 s");
                steps[(int)(f * 30)]++;
            }
            Check(steps.Max() <= units / 27.0 + 2, units + " units: at most " + steps.Max() + " in one step");
        }
        Check(RangeMemoRules.Forward(7, 0) == 0 && RangeMemoRules.Forward(7, -1) == 0 && RangeMemoRules.Forward(7, double.NaN) == 0 && RangeMemoRules.Forward(7, 1e9) == 0, "odd intervals are left alone");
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
        foreach (var set in new[] { new[] { "RangeTarget", "BeforeRange", "AfterRange" }, new[] { "EscapeTarget", "BeforeEscape", "AfterEscape" }, new[] { "CheckTarget", "BeforeCheck", "AfterCheck" } })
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
        var ai = ((MethodInfo)type.GetMethod("CheckTarget", All).Invoke(null, null)).DeclaringType;
        Check(ai.GetField("_autoEngageCheckTime", All).FieldType == typeof(double) && ai.GetField("_autoEngageCheckDelay", All).FieldType == typeof(float), "the times of a unit's checks");
    }
}
