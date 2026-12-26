using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Stuttering with many units (owner, 26 Dec 2026). Every unit goes through its
// targets once per game second (AI.ProcessContacts), and for each target and
// weapon the game flies the missile out in full to learn how far it reaches
// (KinematicsCache.CalcMaxRange, MissileSimulator.NoEscapeRangeDirect). In a
// Global Command Operations battle with 40 to 130 contacts the simulation step
// stood still for 1.5 to 2.8 s about once per game second.
//
// Two changes, each with its own switch:
//  - RangeMemo: a shot as good as the same as one already worked out (same
//    weapon, speeds within 10 to 20 knots, heights within 220 ft, distance
//    within 1.5 per cent) takes that answer. Whenever the answer lies near the
//    target's distance, where it decides whether the target is in range, the
//    game works it out as before (RangeMemoRules.cs).
//  - SpreadUnitChecks: a unit's second check comes up to a second early, once,
//    so that units that started together no longer all check in one step.
//
// The time of the checks and of the range work goes into the log every 30 s
// while there is a battle, also with both switches off, so the two can be
// compared. Main thread only; the game's background range work is untouched.
internal static class RangeMemo
{
	internal const string HarmonyId = "io.github.sest-hobby.range-memo";

	private const double ReportSeconds = 30;

	private static readonly RangeAnswers ranges = new RangeAnswers(RangeMemoRules.RangeEdge);

	private static readonly RangeAnswers escapes = new RangeAnswers(RangeMemoRules.EscapeEdge);

	private static ConditionalWeakTable<AI, object> spreadUnits = new ConditionalWeakTable<AI, object>();

	private static readonly object seen = new object();

	private static FieldInfo checkTime, checkDelay;

	private static bool memo, spread;

	private static int failed, mainThread, units;

	private static double lastGameTime;

	// The report's window.
	private static long windowStart, checkTicks, rangeTicks, escapeTicks, stepTicks, worstStepTicks;

	private static int checks, rangeAsked, rangeReused, escapeAsked, escapeReused, stepChecks, worstStepChecks, longSteps;

	private static double windowGameStart, stepAt;

	internal struct Call
	{
		internal long Started;

		internal bool Keep;

		internal RangeMemoRules.Shot Shot;

		internal float Distance;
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

	internal static MethodInfo CheckTarget()
	{
		return Api.Method(typeof(AI), "ProcessContacts", typeof(void));
	}

	internal static void Start(bool useMemo, bool useSpread)
	{
		try
		{
			mainThread = Thread.CurrentThread.ManagedThreadId;
			memo = useMemo;
			Install(useSpread);
			Api.Log("unit target checks: missile range answers " + (memo ? "reused for like shots" : "always worked out (RangeMemo=0)")
				+ ", checks " + (spread ? "spread over the second" : "as the game times them (SpreadUnitChecks=0)"));
		}
		catch (Exception error)
		{
			failed = 1;
			Api.LogFailure("unit target checks left as the game has them", error);
		}
	}

	// Its own method: a game version without one of these types fails here,
	// inside Start's catch.
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Install(bool useSpread)
	{
		// All three are looked up before the first is hooked.
		MethodInfo range = RangeTarget(), escape = EscapeTarget(), check = CheckTarget();
		checkTime = typeof(AI).GetField("_autoEngageCheckTime", Api.All);
		checkDelay = typeof(AI).GetField("_autoEngageCheckDelay", Api.All);
		spread = useSpread && checkTime?.FieldType == typeof(double) && checkDelay?.FieldType == typeof(float);
		Api.Hooks(range, typeof(RangeMemo), nameof(BeforeRange), nameof(AfterRange), HarmonyId);
		Api.Hooks(escape, typeof(RangeMemo), nameof(BeforeEscape), nameof(AfterEscape), HarmonyId);
		Api.Hooks(check, typeof(RangeMemo), nameof(BeforeCheck), nameof(AfterCheck), HarmonyId);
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

	public static void AfterRange(float __result, Call __state)
	{
		if (__state.Started == 0)
		{
			return;
		}
		rangeTicks += Stopwatch.GetTimestamp() - __state.Started;
		if (__state.Keep)
		{
			ranges.Put(in __state.Shot, __state.Distance, __result);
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
		escapeTicks += Stopwatch.GetTimestamp() - __state.Started;
		if (__state.Keep)
		{
			escapes.Put(in __state.Shot, __state.Distance, __result);
		}
	}

	public static void BeforeCheck(AI __instance, out long __state)
	{
		__state = 0;
		if (!Live)
		{
			return;
		}
		try
		{
			double now = GameTime.missionElapsedTime;
			if (now < lastGameTime)
			{
				NewBattle();
			}
			lastGameTime = now;
			if (now != stepAt)
			{
				EndStep();
				stepAt = now;
				Report(now);
			}
			if (spread && !spreadUnits.TryGetValue(__instance, out _))
			{
				spreadUnits.Add(__instance, seen);
				// The game has just set the next check to now plus the delay.
				double next = (double)checkTime.GetValue(__instance);
				if (next > now)
				{
					checkTime.SetValue(__instance, next - RangeMemoRules.Forward(++units, (float)checkDelay.GetValue(__instance)));
				}
			}
			__state = Stopwatch.GetTimestamp();
		}
		catch (Exception error)
		{
			Stop(error);
		}
	}

	public static void AfterCheck(long __state)
	{
		if (__state == 0)
		{
			return;
		}
		long took = Stopwatch.GetTimestamp() - __state;
		checks++;
		checkTicks += took;
		stepChecks++;
		stepTicks += took;
	}

	// A new battle, or a save loaded: the weapons are read anew.
	private static void NewBattle()
	{
		ranges.Clear();
		escapes.Clear();
		spreadUnits = new ConditionalWeakTable<AI, object>();
		units = 0;
		windowStart = 0;
		stepTicks = 0;
		stepChecks = 0;
		stepAt = -1;
	}

	private static void EndStep()
	{
		if (stepTicks > worstStepTicks)
		{
			worstStepTicks = stepTicks;
			worstStepChecks = stepChecks;
		}
		if (Milliseconds(stepTicks) >= 100)
		{
			longSteps++;
		}
		stepTicks = 0;
		stepChecks = 0;
	}

	private static void Report(double now)
	{
		long at = Stopwatch.GetTimestamp();
		double seconds = (at - windowStart) / (double)Stopwatch.Frequency;
		if (windowStart != 0 && seconds < ReportSeconds)
		{
			return;
		}
		if (windowStart != 0 && checks > 0)
		{
			Api.Log(string.Format(CultureInfo.InvariantCulture,
				"unit target checks: {0:0} s ({1:0.0} game s), {2} checks took {3:0} ms; worst step {4:0} ms with {5} checks, {6} steps over 100 ms; missile range asked {7}, reused {8}, worked out in {9:0} ms; no-escape range asked {10}, reused {11}, worked out in {12:0} ms",
				seconds, now - windowGameStart, checks, Milliseconds(checkTicks), Milliseconds(worstStepTicks), worstStepChecks, longSteps,
				rangeAsked, rangeReused, Milliseconds(rangeTicks), escapeAsked, escapeReused, Milliseconds(escapeTicks)));
		}
		windowStart = at;
		windowGameStart = now;
		checkTicks = rangeTicks = escapeTicks = worstStepTicks = 0;
		checks = rangeAsked = rangeReused = escapeAsked = escapeReused = worstStepChecks = longSteps = 0;
	}

	private static double Milliseconds(long ticks)
	{
		return ticks * 1000.0 / Stopwatch.Frequency;
	}

	private static void Stop(Exception error)
	{
		if (Interlocked.Exchange(ref failed, 1) == 0)
		{
			Api.LogFailure("unit target checks: stopped, the game's own way from here", error);
		}
	}
}
