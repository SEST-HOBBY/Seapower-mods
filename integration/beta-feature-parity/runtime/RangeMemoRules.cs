using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// The rules of RangeMemo.cs, without the game: when two missile shots are
// alike enough to share an answer, when an answer may not be reused, and how
// units' checks are spread over their interval.
internal static class RangeMemoRules
{
	// The game's units: one is about 220 ft, and this many make a knot.
	internal const float KnotsInUnity = 0.0076554087f;

	// An answer this near to the target's own distance decides whether the
	// shot is in range, so it is always worked out for that very shot.
	internal const float RangeEdge = 0.1f;

	internal const float EscapeEdge = 0.06f;

	internal struct Shot : IEquatable<Shot>
	{
		internal object Weapon;

		internal int Flags, LaunchSpeed, LaunchAlt, TargetAlt, Closing, Crossing, Climbing, Reach;

		// Only for a target that turns and runs.
		internal int FleeSpeed, FleeTurn, FleeGain, FleeAlt, FleeDive;

		public bool Equals(Shot o)
		{
			return ReferenceEquals(Weapon, o.Weapon) && Flags == o.Flags && LaunchSpeed == o.LaunchSpeed && LaunchAlt == o.LaunchAlt
				&& TargetAlt == o.TargetAlt && Closing == o.Closing && Crossing == o.Crossing && Climbing == o.Climbing && Reach == o.Reach
				&& FleeSpeed == o.FleeSpeed && FleeTurn == o.FleeTurn && FleeGain == o.FleeGain && FleeAlt == o.FleeAlt && FleeDive == o.FleeDive;
		}

		public override bool Equals(object o)
		{
			return o is Shot shot && Equals(shot);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int h = RuntimeHelpers.GetHashCode(Weapon);
				h = h * 31 + Flags;
				h = h * 31 + LaunchSpeed;
				h = h * 31 + LaunchAlt;
				h = h * 31 + TargetAlt;
				h = h * 31 + Closing;
				h = h * 31 + Crossing;
				h = h * 31 + Climbing;
				h = h * 31 + Reach;
				h = h * 31 + FleeSpeed;
				h = h * 31 + FleeTurn;
				return h * 31 + FleeAlt;
			}
		}
	}

	// (toX, toZ) is the target's place seen from the launcher, (vx, vy, vz) its
	// velocity, all in the game's units. False: too close or not a number, so
	// the game works it out.
	internal static bool TryShot(object weapon, bool airLaunched, bool evasive, float launchKnots, float launchAlt, float targetAlt,
		float toX, float toZ, float vx, float vy, float vz, float reach, out Shot shot, out float distance)
	{
		shot = default(Shot);
		distance = (float)Math.Sqrt(toX * toX + toZ * toZ);
		if (weapon == null || !(distance > 1f) || !(reach > 1f) || float.IsInfinity(distance) || float.IsInfinity(reach)
			|| !Finite(launchKnots) || !Finite(launchAlt) || !Finite(targetAlt) || !Finite(vx) || !Finite(vy) || !Finite(vz))
		{
			return false;
		}
		float ux = toX / distance, uz = toZ / distance;
		shot.Weapon = weapon;
		shot.Flags = (airLaunched ? 1 : 0) | (evasive ? 2 : 0);
		shot.LaunchSpeed = Step(launchKnots, 10f);
		shot.LaunchAlt = Height(launchAlt);
		shot.TargetAlt = Height(targetAlt);
		shot.Closing = Step((vx * ux + vz * uz) / KnotsInUnity, 10f);
		// Left or right makes no difference to the range.
		shot.Crossing = Step(Math.Abs(vx * uz - vz * ux) / KnotsInUnity, 20f);
		shot.Climbing = Step(vy / KnotsInUnity, 20f);
		// Steps of 1.5 per cent.
		shot.Reach = (int)Math.Floor(Math.Log(reach) / 0.015);
		return true;
	}

	internal static void Flee(ref Shot shot, float speedKnots, float gs, float gain, float escapeAlt, float dive)
	{
		shot.Flags |= 4;
		shot.FleeSpeed = Step(speedKnots, 10f);
		shot.FleeTurn = Step(gs, 0.2f);
		shot.FleeGain = Step(gain, 0.002f);
		shot.FleeAlt = Step(escapeAlt, 0.05f);
		shot.FleeDive = Step(dive, 1f);
	}

	internal static bool AtEdge(float range, float distance, float edge)
	{
		return !(Math.Abs(range - distance) > edge * distance);
	}

	// Seconds to bring a unit's next check forward, once, so that units that
	// started together do not all check in the same step: the golden ratio
	// puts each new one into the widest gap left by those before it. At most
	// 0.9 of the interval, so the next check is never at once.
	internal static double Forward(int unit, double interval)
	{
		if (!(interval > 0) || interval > 60)
		{
			return 0;
		}
		double part = unit * 0.6180339887498949;
		return (part - Math.Floor(part)) * 0.9 * interval;
	}

	private static bool Finite(float value)
	{
		return !float.IsNaN(value) && !float.IsInfinity(value);
	}

	private static int Step(float value, float size)
	{
		return (int)Math.Floor(value / size + 0.5f);
	}

	// 220 ft steps, 55 ft below 2,200 ft where the air and the horizon count more.
	private static int Height(float alt)
	{
		return alt < 10f ? Step(Math.Max(alt, -10f), 0.25f) : 1000 + Step(alt, 1f);
	}
}

internal sealed class RangeAnswers
{
	// About one battle minute of many units; then it starts afresh.
	internal const int Limit = 20000;

	private readonly Dictionary<RangeMemoRules.Shot, float> answers = new Dictionary<RangeMemoRules.Shot, float>();

	private readonly float edge;

	internal RangeAnswers(float edge)
	{
		this.edge = edge;
	}

	internal int Count => answers.Count;

	internal bool TryGet(in RangeMemoRules.Shot shot, float distance, out float range)
	{
		return answers.TryGetValue(shot, out range) && !RangeMemoRules.AtEdge(range, distance, edge);
	}

	internal void Put(in RangeMemoRules.Shot shot, float distance, float range)
	{
		if (float.IsNaN(range) || float.IsInfinity(range) || RangeMemoRules.AtEdge(range, distance, edge))
		{
			return;
		}
		if (answers.Count >= Limit)
		{
			answers.Clear();
		}
		answers[shot] = range;
	}

	internal void Clear()
	{
		answers.Clear();
	}
}
