using System;
using System.Reflection;
using UnityEngine;

namespace Sest.RuntimeFixes;

// The clock of a heavy battle at normal speed (owner, 30 Dec 2026: "each second
// is about 2 real seconds").
//
// The game makes at most one step of a thirtieth of a second in a frame at 1x,
// because Unity's longest frame (Time.maximumDeltaTime) is set to that. Below
// 30 frames a second its clock therefore runs slow, at 15 frames half as fast as
// the real one. With ClockCatchUp=2 a slow frame may make two steps. A step
// stays as long as it is, so ships and missiles move exactly as before; the
// frame takes longer by the time of one step.
//
// Only at 1x and slower. Under time compression the game makes up to ten steps a
// frame already, and more would leave too few frames.
internal static class ClockCatchUp
{
	internal const string HarmonyId = "io.github.sest-hobby.clock-catch-up";

	private const float Step = 1f / 30f;

	private static int steps;

	private static float original = -1f;

	private static bool failed;

	internal static void Start(Assembly game, string value)
	{
		steps = Steps(value);
		if (steps < 2)
		{
			Api.Log("clock of slow battles: as the game has it (ClockCatchUp=0)");
			return;
		}
		try
		{
			Api.Postfix(Api.Method(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void)), typeof(ClockCatchUp), nameof(AfterClock), HarmonyId);
			Api.Log("clock of slow battles: up to " + steps + " steps a frame at normal speed (ClockCatchUp=" + steps + ")");
		}
		catch (Exception error) { Api.LogFailure("clock of slow battles left as the game has it", error); }
	}

	// 0 or anything unknown = off, 2 to 4 steps.
	internal static int Steps(string value) => int.TryParse(value, out int n) && n >= 2 && n <= 4 ? n : 0;

	internal static float Longest(float game, float compression, int steps)
	{
		return compression > 0f && compression <= 1f ? Math.Max(game, steps * Step) : game;
	}

	public static void AfterClock()
	{
		if (failed) return;
		try
		{
			if (original < 0f) original = Time.maximumDeltaTime;
			float wanted = Longest(original, SeaPower.GameTime.TimeCompression, steps);
			if (Time.maximumDeltaTime != wanted) Time.maximumDeltaTime = wanted;
		}
		catch (Exception error)
		{
			failed = true;
			Api.LogFailure("clock of slow battles left as the game has it", error);
		}
	}
}
