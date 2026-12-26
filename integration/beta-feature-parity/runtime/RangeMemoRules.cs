using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Sest.RuntimeFixes;

// The rules of RangeMemo.cs, without the game: when two missile shots are
// alike enough to share an answer, and when an answer may not be reused.
internal static class RangeMemoRules
{
	// The game's units: one is about 220 ft, and this many make a knot.
	internal const float KnotsInUnity = 0.0076554087f;

	// An answer this near to the target's own distance decides whether the
	// shot is in range, so another launcher's or target's is not taken.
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

// The last answer for one launcher and weapon against one moving target. The
// range of a missile changes slowly as a target flies on, so the answer holds
// for a time that depends on how clear it was. The game does the same for the
// reach of enemy aircraft (AirThreatEnvelope.KinematicReach: 2.5 s, 6 s when
// the target is half as far again as the range).
//
// The question names no target, only its place and velocity. It is the same
// target when it is where the last one would have flown to. A target without an
// answer of its own always gets one worked out.
internal sealed class RangeTracks
{
	// How long an answer holds when the frame has spent its time.
	private const double Late = 8;

	private const int TracksEach = 64, LaunchersAtMost = 2000;

	private struct Key : IEquatable<Key>
	{
		internal object Launcher, Weapon;

		internal bool Evasive;

		public bool Equals(Key o)
		{
			return ReferenceEquals(Launcher, o.Launcher) && ReferenceEquals(Weapon, o.Weapon) && Evasive == o.Evasive;
		}

		public override bool Equals(object o)
		{
			return o is Key key && Equals(key);
		}

		public override int GetHashCode()
		{
			return unchecked((RuntimeHelpers.GetHashCode(Launcher) * 31 + RuntimeHelpers.GetHashCode(Weapon)) * 2 + (Evasive ? 1 : 0));
		}
	}

	// The target seen from the launcher, in the game's units and units a second.
	internal struct Place
	{
		internal float X, Y, Z, VX, VY, VZ, LaunchSpeed;

		internal float Distance => (float)Math.Sqrt(X * X + Z * Z);

		internal float Speed => (float)Math.Sqrt(VX * VX + VY * VY + VZ * VZ);
	}

	private sealed class Track
	{
		internal Place Seen, Worked;

		internal double SeenAt, WorkedAt;

		internal float Range;
	}

	private readonly Dictionary<Key, List<Track>> tracks = new Dictionary<Key, List<Track>>();

	internal int Count => tracks.Count;

	// Seconds an answer holds. `turned` = the target's velocity is no longer
	// what the answer was worked out for.
	internal static double Holds(float range, float distance, bool turned, bool late)
	{
		float off = Math.Abs(range - distance) / distance;
		double holds = off < 0.03f ? 0.25 : off < 0.1f || turned ? 1.5 : off < 0.5f ? 3 : 6;
		return late ? Math.Min(holds * 4, Late) : holds;
	}

	internal bool TryGet(object launcher, object weapon, bool evasive, in Place place, double now, bool late, out float range)
	{
		range = 0f;
		Track track = Find(launcher, weapon, evasive, in place, now);
		if (track == null)
		{
			return false;
		}
		float distance = place.Distance;
		double age = now - track.WorkedAt;
		if (!(distance > 1f) || !(age >= 0) || !(age < Holds(track.Range, distance, Turned(in track.Worked, in place), late)))
		{
			return false;
		}
		// Seen here now: the next question is looked for from this place on.
		track.Seen = place;
		track.SeenAt = now;
		range = track.Range;
		return true;
	}

	internal void Put(object launcher, object weapon, bool evasive, in Place place, double now, float range)
	{
		if (float.IsNaN(range) || float.IsInfinity(range) || float.IsNaN(place.Distance + place.Speed + place.Y))
		{
			return;
		}
		Track track = Find(launcher, weapon, evasive, in place, now);
		if (track == null)
		{
			var key = new Key { Launcher = launcher, Weapon = weapon, Evasive = evasive };
			if (!tracks.TryGetValue(key, out List<Track> list))
			{
				if (tracks.Count >= LaunchersAtMost)
				{
					tracks.Clear();
				}
				tracks.Add(key, list = new List<Track>());
			}
			list.RemoveAll(t => !(now >= t.SeenAt && now - t.SeenAt <= Late));
			if (list.Count >= TracksEach)
			{
				list.RemoveAt(0);
			}
			list.Add(track = new Track());
		}
		track.Seen = track.Worked = place;
		track.SeenAt = track.WorkedAt = now;
		track.Range = range;
	}

	internal void Clear()
	{
		tracks.Clear();
	}

	private Track Find(object launcher, object weapon, bool evasive, in Place place, double now)
	{
		if (!tracks.TryGetValue(new Key { Launcher = launcher, Weapon = weapon, Evasive = evasive }, out List<Track> list))
		{
			return null;
		}
		Track best = null;
		double least = double.MaxValue;
		foreach (Track track in list)
		{
			double dt = now - track.SeenAt;
			if (!(dt >= 0 && dt <= Late))
			{
				continue;
			}
			double dx = place.X - track.Seen.X - track.Seen.VX * dt, dy = place.Y - track.Seen.Y - track.Seen.VY * dt, dz = place.Z - track.Seen.Z - track.Seen.VZ * dt;
			double miss = Math.Sqrt(dx * dx + dy * dy + dz * dz);
			// 220 ft, and what a turn or the launcher's own way can add.
			double room = 1 + dt * (0.6 * track.Seen.Speed + track.Seen.LaunchSpeed);
			if (miss <= room && miss < least && Math.Abs(place.Speed - track.Seen.Speed) <= 0.38 + 0.25 * track.Seen.Speed)
			{
				least = miss;
				best = track;
			}
		}
		return best;
	}

	// By more than 60 knots and a quarter of its speed, or the launcher by 60.
	private static bool Turned(in Place was, in Place now)
	{
		double x = now.VX - was.VX, y = now.VY - was.VY, z = now.VZ - was.VZ;
		return Math.Sqrt(x * x + y * y + z * z) > Math.Max(60 * RangeMemoRules.KnotsInUnity, 0.25 * was.Speed)
			|| Math.Abs(now.LaunchSpeed - was.LaunchSpeed) > 60 * RangeMemoRules.KnotsInUnity;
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
