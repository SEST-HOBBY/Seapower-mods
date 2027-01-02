using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Time compression in a heavy battle (owner, 2 Jan 2027: "Smooth the gameplay
// through high time warp").
//
// Up to 10x the game makes ten (at 5x five) steps of a thirtieth of a second in
// a slow frame, however slow it is: in the battle of 30 December 2026 4 to 6
// frames a second at 10x. Above 10x it still makes ten, but each one is longer:
// at 20x a fifteenth of a second, and at 20x it still lets weapons be fired and
// fly. MNO uses that longer step from 4x to 10x when the frames are slow: half
// the steps for the same time. Nothing ever gets a longer step than the game
// itself gives it at 20x, and at 20x and more nothing changes.
//
// The lever is the game's own: GameTime._physicsTimeScaleCap, the compression
// from which steps get longer. It goes down when a second's frames average
// under 30 a second and back up when there is room for more steps, one at a
// time. Outside 4x to 10x it is what the game set.
internal static class WarpSteps
{
	internal const string HarmonyId = "io.github.sest-hobby.warp-steps";

	// The game's step under 30 frames a second, and its step at 20x.
	private const float Step = 1f / 30f, Longest = 1f / 15f;

	internal const float Slow = 30f, Fast = 45f;

	private static int original;

	private static bool failed, told;

	private static readonly Pace pace = new Pace();

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("steps under time compression: as the game has them (WarpSteps=0)");
			return;
		}
		try
		{
			original = Cap();
			Api.Postfix(Api.Method(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WarpSteps), nameof(AfterFrame), HarmonyId);
			Api.Hooks(Api.Method(typeof(GameTime), "OnStart", typeof(void), typeof(bool)), typeof(WarpSteps), nameof(Again), null, HarmonyId);
			Api.Log("steps under time compression: fewer and longer ones from 4x to 10x when frames are slow, none longer than at 20x (WarpSteps=1)");
		}
		catch (Exception error) { failed = true; Api.LogFailure("steps under time compression left as the game has them", error); }
	}

	// On its own, so that nothing of GameTime is touched with WarpSteps=0.
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static int Cap() => GameTime._physicsTimeScaleCap;

	// The fewest steps a frame at this compression.
	internal static int Fewest(float compression, int original)
	{
		if (compression < 4f || compression > original) return original;
		return Math.Min(original, (int)Math.Ceiling(compression * Step / Longest - 0.001f));
	}

	// Decides once a second from that second's frames.
	internal sealed class Pace
	{
		private float time, compression;

		private int frames, calm;

		internal int Cap { get; private set; }

		internal int Next(float frame, float speed, int original)
		{
			int fewest = Fewest(speed, original);
			if (speed != compression || fewest == original)
			{
				compression = speed;
				Cap = original;
				time = 0f;
				frames = calm = 0;
				return Cap;
			}
			time += frame;
			frames++;
			if (time < 1f) return Cap;
			float rate = frames / time;
			time = 0f;
			frames = 0;
			if (rate < Slow) { Cap = fewest; calm = 0; }
			else if (rate <= Fast || Cap == original) calm = 0;
			else if (++calm == 3)
			{
				// Up to the compression a step more a frame; from there on the
				// game's own steps.
				Cap = Cap + 1 < speed ? Cap + 1 : original;
				calm = 0;
			}
			return Cap;
		}
	}

	// A battle or the campaign map starts: as the game has it.
	public static void Again()
	{
		if (original > 0) GameTime._physicsTimeScaleCap = original;
	}

	public static void AfterFrame()
	{
		if (failed) return;
		try
		{
			float speed = GameTime.TimeCompression;
			// Paused: nothing to measure, and the game sets its scale again after.
			if (GameTime.IsPaused()) return;
			int cap = pace.Next(Time.unscaledDeltaTime, speed, original);
			if (cap == GameTime._physicsTimeScaleCap) return;
			GameTime._physicsTimeScaleCap = cap;
			// From the next frame on, as when the game's own setter changes it.
			Time.timeScale = Math.Min(speed, cap);
			if (!told && cap < original)
			{
				told = true;
				Api.Log("steps under time compression: slow frames at " + speed + "x, " + cap + " steps a frame now");
			}
		}
		catch (Exception error)
		{
			failed = true;
			GameTime._physicsTimeScaleCap = original;
			Api.LogFailure("steps under time compression left as the game has them", error);
		}
	}
}
