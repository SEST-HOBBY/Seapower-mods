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

// Answers near the edge of the range. Each stands for one launcher only, for as
// long as the game's own note of a unit's range does (ObjectBase, 0.25 s), and
// while the target is within 0.3 per cent of the same distance. A launcher that
// waits for its target to come into range asks on every frame.
internal sealed class RecentAnswers
{
	internal const double Seconds = 0.25;

	private const int Limit = 4000;

	private struct Key : IEquatable<Key>
	{
		internal object Launcher;

		internal RangeMemoRules.Shot Shot;

		public bool Equals(Key o)
		{
			return ReferenceEquals(Launcher, o.Launcher) && Shot.Equals(o.Shot);
		}

		public override bool Equals(object o)
		{
			return o is Key key && Equals(key);
		}

		public override int GetHashCode()
		{
			return unchecked(RuntimeHelpers.GetHashCode(Launcher) * 31 + Shot.GetHashCode());
		}
	}

	private struct Answer
	{
		internal double At;

		internal float Distance, Range;
	}

	private readonly Dictionary<Key, Answer> answers = new Dictionary<Key, Answer>();

	internal int Count => answers.Count;

	internal bool TryGet(object launcher, in RangeMemoRules.Shot shot, float distance, double now, out float range)
	{
		range = 0f;
		if (!answers.TryGetValue(new Key { Launcher = launcher, Shot = shot }, out Answer known)
			|| !(now >= known.At && now - known.At < Seconds) || !(Math.Abs(known.Distance - distance) <= 0.003f * distance))
		{
			return false;
		}
		range = known.Range;
		return true;
	}

	internal void Put(object launcher, in RangeMemoRules.Shot shot, float distance, double now, float range)
	{
		if (float.IsNaN(range) || float.IsInfinity(range))
		{
			return;
		}
		if (answers.Count >= Limit)
		{
			answers.Clear();
		}
		answers[new Key { Launcher = launcher, Shot = shot }] = new Answer { At = now, Distance = distance, Range = range };
	}

	internal void Clear()
	{
		answers.Clear();
	}
}

// Who asked, from a stack trace as Mono writes it. Pure text.
internal static class RangeAskers
{
	private static readonly string[] between = { "RangeMemo.", "KinematicsCache.", "AmmunitionParameters.MaxRange", "RangeCorrection.LaunchRange",
		"ObjectBase.GetKinematicRange", "ObjectBase.GetMaxEngagementRanges", "ObjectBase.GetMaxRangeForAmmo", "MissileSimulator.", "System.", "UnityEngine." };

	// The first two methods above the range methods, as "asker < its caller".
	internal static string Name(string trace)
	{
		string found = null;
		foreach (string line in trace.Split('\n'))
		{
			string method = Method(line);
			if (method == null || found == null && Array.Exists(between, b => method.StartsWith(b, StringComparison.Ordinal)))
			{
				continue;
			}
			if (found != null)
			{
				return found + " < " + method;
			}
			found = method;
		}
		return found ?? "unknown";
	}

	// "Type.Method" of one line. A patched method reads
	// "(wrapper dynamic-method) Name.Space.Type.DMD<Name.Space.Type::Method>(...)"
	// or "...Name.Space.Type.Name.Space.Type.Method_Patch1(...)".
	internal static string Method(string line)
	{
		string text = line.Trim();
		if (text.StartsWith("at ", StringComparison.Ordinal))
		{
			text = text.Substring(3);
		}
		if (text.StartsWith("(wrapper", StringComparison.Ordinal))
		{
			int close = text.IndexOf(')');
			text = close < 0 ? "" : text.Substring(close + 1).Trim();
		}
		int inner = text.IndexOf("DMD<", StringComparison.Ordinal);
		if (inner >= 0)
		{
			int end = text.IndexOf('>', inner);
			text = end < 0 ? "" : text.Substring(inner + 4, end - inner - 4).Replace("::", ".");
		}
		int open = text.IndexOf('(');
		if (open >= 0)
		{
			text = text.Substring(0, open);
		}
		text = text.Trim().Replace(':', '.');
		int patched = text.IndexOf("_Patch", StringComparison.Ordinal);
		if (patched > 0)
		{
			text = text.Substring(0, patched);
		}
		string[] parts = text.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length < 2)
		{
			return null;
		}
		// A class inside another reads Outer+Inner.
		string type = parts[parts.Length - 2];
		return type.Substring(type.LastIndexOf('+') + 1) + "." + parts[parts.Length - 1];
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
