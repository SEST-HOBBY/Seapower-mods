using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Stuttering with many units (owner, 26 Dec 2026). To learn how far a missile
// reaches a target the game flies it out in full (KinematicsCache.CalcMaxRange,
// MissileSimulator.NoEscapeRangeDirect), and launchers and units ask about each
// target and weapon over and over. In a Global Command Operations battle this
// took 14 of every 30 seconds. Most of it went on two S-400 missiles at about
// 30 ms an answer. Euromod's Expansion Pack gives those a motor stage, and its
// Multi-Stage Missiles then runs the game's search for the best climb outside
// the game's compiled code.
//
// RangeMemo=1 takes an answer the game has already worked out:
//  - for a shot as good as the same (same weapon, speeds within 10 to 20 knots,
//    heights within 220 ft, distance within 1.5 per cent), unless the answer
//    lies within 10 per cent of the target's distance;
//  - for the same launcher, weapon and target: for 0.25 s when the answer lies
//    within 3 per cent of the target's distance, 1.5 s within 10 per cent or
//    after a turn, 3 s beyond, and 6 s when it is half the distance off;
//  - once a frame has spent 12 ms on this, four times as long, at most 8 s, so
//    many answers due at once spread over the next frames.
// The first answer for a new target is worked out, unless a like shot has one
// (RangeMemoRules.cs).
//
// The time it takes goes into the log every 30 s, also with RangeMemo=0, so the
// two can be compared. Main thread only; the game's background range work is
// untouched.
internal static class RangeMemo
{
	internal const string HarmonyId = "io.github.sest-hobby.range-memo";

	private const double ReportSeconds = 30;

	private static readonly RangeAnswers ranges = new RangeAnswers(RangeMemoRules.RangeEdge);

	private static readonly RangeAnswers escapes = new RangeAnswers(RangeMemoRules.EscapeEdge);

	private static readonly RangeTracks tracks = new RangeTracks();

	private const double FrameMs = 12;

	// What the time of the worked-out ranges went on, for the log: by weapon,
	// and by who asked. The asker is read from the call stack, for the slow
	// ones only and at most this often in one report.
	private const int StacksAReport = 150;

	private const double SlowMs = 1;

	private sealed class Share
	{
		internal int Count;

		internal long Ticks;
	}

	private static readonly Dictionary<string, Share> byWeapon = new Dictionary<string, Share>(), byAsker = new Dictionary<string, Share>();

	private static int stacks;

	private static bool memo;

	private static int failed, mainThread, frame = -1;

	private static double lastGameTime;

	// Spent on range work in this frame.
	private static long frameTicks;

	// The report's window.
	private static long windowStart, rangeTicks, escapeTicks, worstFrameTicks;

	private static int rangeAsked, rangeReused, rangeTracked, rangeLate, escapeAsked, escapeReused;

	private static double windowGameStart;

	internal struct Call
	{
		internal long Started;

		internal bool Keep;

		internal RangeMemoRules.Shot Shot;

		internal float Distance;

		internal ObjectBase Launcher;

		internal bool Evasive;

		internal RangeTracks.Place Place;

		internal AmmunitionParameters Weapon;
	}

	internal static MethodInfo RangeTarget()
	{
		return Api.Method(typeof(KinematicsCache), "CalcMaxRange", typeof(float), typeof(ObjectBase), typeof(float), typeof(AmmunitionParameters), typeof(Vector3), typeof(Vector3), typeof(bool));
	}

	internal static MethodInfo EscapeTarget()
	{
		return Api.Method(typeof(MissileSimulator), "NoEscapeRangeDirect", typeof(float), typeof(AmmunitionParameters), typeof(Vector3), typeof(float), typeof(Vector3), typeof(Vector3),
			typeof(MissileSimulator.FleePerformance), typeof(float), typeof(bool), typeof(float), typeof(int), typeof(float));
	}

	internal static void Start(bool useMemo)
	{
		try
		{
			mainThread = Thread.CurrentThread.ManagedThreadId;
			memo = useMemo;
			Install();
			Api.Log("missile range work: answers " + (memo ? "reused for like shots and for the same target" : "always worked out (RangeMemo=0)"));
		}
		catch (Exception error)
		{
			failed = 1;
			Api.LogFailure("missile range work left as the game has it", error);
		}
	}

	// Its own method: a game version without one of these types fails here,
	// inside Start's catch.
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Install()
	{
		// Both are looked up before the first is hooked.
		MethodInfo range = RangeTarget(), escape = EscapeTarget();
		Api.Hooks(range, typeof(RangeMemo), nameof(BeforeRange), nameof(AfterRange), HarmonyId);
		Api.Hooks(escape, typeof(RangeMemo), nameof(BeforeEscape), nameof(AfterEscape), HarmonyId);
	}

	private static bool Live => failed == 0 && Thread.CurrentThread.ManagedThreadId == mainThread;

	public static bool BeforeRange(ObjectBase launcher, float launchVelocity, AmmunitionParameters ap, Vector3 targetVelocity, Vector3 targetPos, bool targetEvasiveManuver,
		ref float __result, out Call __state)
	{
		__state = default(Call);
		if (!Live)
		{
			return true;
		}
		try
		{
			double now = Tick();
			rangeAsked++;
			if (memo)
			{
				Vector3 from = launcher.transform.position;
				float x = targetPos.x - from.x, z = targetPos.z - from.z;
				__state.Keep = RangeMemoRules.TryShot(ap, launcher.IsAirUnit, targetEvasiveManuver, launchVelocity, from.y, targetPos.y, x, z,
					targetVelocity.x, targetVelocity.y, targetVelocity.z, (float)Math.Sqrt(x * x + z * z), out __state.Shot, out __state.Distance);
				if (__state.Keep && ranges.TryGet(in __state.Shot, __state.Distance, out float known))
				{
					rangeReused++;
					__result = known;
					return false;
				}
				if (__state.Keep)
				{
					__state.Place = new RangeTracks.Place { X = x, Y = targetPos.y - from.y, Z = z, VX = targetVelocity.x, VY = targetVelocity.y, VZ = targetVelocity.z,
						LaunchSpeed = launchVelocity * RangeMemoRules.KnotsInUnity };
					__state.Evasive = targetEvasiveManuver;
					if (tracks.TryGet(launcher, ap, targetEvasiveManuver, in __state.Place, now, false, out known))
					{
						rangeTracked++;
						__result = known;
						return false;
					}
					if (Milliseconds(frameTicks) >= FrameMs && tracks.TryGet(launcher, ap, targetEvasiveManuver, in __state.Place, now, true, out known))
					{
						rangeLate++;
						__result = known;
						return false;
					}
				}
			}
			__state.Launcher = launcher;
			__state.Weapon = ap;
			__state.Started = Stopwatch.GetTimestamp();
		}
		catch (Exception error)
		{
			__state = default(Call);
			Stop(error);
		}
		return true;
	}

	public static void AfterRange(float __result, Call __state)
	{
		if (__state.Started == 0)
		{
			return;
		}
		long took = Stopwatch.GetTimestamp() - __state.Started;
		rangeTicks += took;
		frameTicks += took;
		try
		{
			if (__state.Keep)
			{
				ranges.Put(in __state.Shot, __state.Distance, __result);
				tracks.Put(__state.Launcher, __state.Weapon, __state.Evasive, in __state.Place, GameTime.missionElapsedTime, __result);
			}
			Add(byWeapon, __state.Weapon?._ammunitionFileName ?? "unknown", took);
			if (Milliseconds(took) >= SlowMs && stacks < StacksAReport)
			{
				stacks++;
				Add(byAsker, RangeAskers.Name(new StackTrace(1, false).ToString()), took);
			}
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	public static bool BeforeEscape(AmmunitionParameters ap, Vector3 launchPosition, float startVelocityKnots, Vector3 targetPosition, Vector3 targetVelocityVector,
		MissileSimulator.FleePerformance fleePerf, float maxSearchRange, bool isAirUnit, int maxIterations, float tolerance, ref float __result, out Call __state)
	{
		__state = default(Call);
		if (!Live)
		{
			return true;
		}
		try
		{
			Tick();
			escapeAsked++;
			// The fire control page asks for a finer answer; that one stays its own.
			if (memo && maxIterations == 4 && tolerance >= 0.02f)
			{
				__state.Keep = RangeMemoRules.TryShot(ap, isAirUnit, false, startVelocityKnots, launchPosition.y, targetPosition.y,
					targetPosition.x - launchPosition.x, targetPosition.z - launchPosition.z, targetVelocityVector.x, targetVelocityVector.y, targetVelocityVector.z,
					maxSearchRange, out __state.Shot, out __state.Distance);
				if (__state.Keep)
				{
					RangeMemoRules.Flee(ref __state.Shot, fleePerf.MaxSpeedKnots, fleePerf.MaxGs, fleePerf.VelocityGain, fleePerf.EscapeAltUnity, fleePerf.DiveAngleDeg);
					if (escapes.TryGet(in __state.Shot, __state.Distance, out float known))
					{
						escapeReused++;
						// Never beyond the range asked for, as the game has it.
						__result = Math.Min(known, maxSearchRange);
						return false;
					}
				}
			}
			__state.Started = Stopwatch.GetTimestamp();
		}
		catch (Exception error)
		{
			__state = default(Call);
			Stop(error);
		}
		return true;
	}

	public static void AfterEscape(float __result, Call __state)
	{
		if (__state.Started == 0)
		{
			return;
		}
		long took = Stopwatch.GetTimestamp() - __state.Started;
		escapeTicks += took;
		frameTicks += took;
		if (__state.Keep)
		{
			escapes.Put(in __state.Shot, __state.Distance, __result);
		}
	}

	// Before each question: a new frame, a new battle, a report due.
	private static double Tick()
	{
		double now = GameTime.missionElapsedTime;
		if (now < lastGameTime)
		{
			NewBattle();
		}
		lastGameTime = now;
		int current = Time.frameCount;
		if (current != frame)
		{
			frame = current;
			worstFrameTicks = Math.Max(worstFrameTicks, frameTicks);
			frameTicks = 0;
			Report(now);
		}
		return now;
	}

	private static void Add(Dictionary<string, Share> shares, string name, long ticks)
	{
		if (!shares.TryGetValue(name, out Share share))
		{
			shares.Add(name, share = new Share());
		}
		share.Count++;
		share.Ticks += ticks;
	}

	private static string Top(Dictionary<string, Share> shares)
	{
		return string.Join(", ", shares.OrderByDescending(s => s.Value.Ticks).Take(6).Select(s =>
			string.Format(CultureInfo.InvariantCulture, "{0} {1} in {2:0} ms", s.Key, s.Value.Count, Milliseconds(s.Value.Ticks))));
	}

	// A new battle, or a save loaded: the weapons are read anew.
	private static void NewBattle()
	{
		ranges.Clear();
		escapes.Clear();
		tracks.Clear();
		windowStart = 0;
	}

	private static void Report(double now)
	{
		long at = Stopwatch.GetTimestamp();
		double seconds = (at - windowStart) / (double)Stopwatch.Frequency;
		if (windowStart != 0 && seconds < ReportSeconds)
		{
			return;
		}
		if (windowStart != 0 && rangeAsked + escapeAsked > 0)
		{
			Api.Log(string.Format(CultureInfo.InvariantCulture,
				"missile range work: {0:0} s ({1:0.0} game s); asked {2}, reused {3} for like shots, {4} for the same target and {5} more in full frames, worked out in {6:0} ms; no-escape range asked {7}, reused {8}, worked out in {9:0} ms; worst frame {10:0} ms",
				seconds, now - windowGameStart, rangeAsked, rangeReused, rangeTracked, rangeLate, Milliseconds(rangeTicks), escapeAsked, escapeReused, Milliseconds(escapeTicks), Milliseconds(worstFrameTicks)));
			if (rangeTicks > 0)
			{
				Api.Log("missile range work by weapon: " + Top(byWeapon) + (byAsker.Count == 0 ? "" : "; " + stacks + " slow ones by who asked: " + Top(byAsker)));
			}
		}
		windowStart = at;
		windowGameStart = now;
		rangeTicks = escapeTicks = worstFrameTicks = 0;
		rangeAsked = rangeReused = rangeTracked = rangeLate = escapeAsked = escapeReused = stacks = 0;
		byWeapon.Clear();
		byAsker.Clear();
	}

	private static double Milliseconds(long ticks)
	{
		return ticks * 1000.0 / Stopwatch.Frequency;
	}

	private static void Stop(Exception error)
	{
		if (Interlocked.Exchange(ref failed, 1) == 0)
		{
			Api.LogFailure("missile range work: stopped, the game's own way from here", error);
		}
	}
}
