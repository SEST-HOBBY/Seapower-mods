using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Sest.RuntimeFixes;

// A mod's patch that was built for another game version (30 Dec 2026, found in
// the play test of 1.2.19). Steam had that day delivered a new PLA & PLAN &
// PLAAF AEP (Workshop 3789188689) with a plugin "Mod Bomb Physics" made for
// the default game version 261116. Its prefix on the range check of an
// aircraft's weapon station calls ObjectBase.GetMaxEngagementRanges with six
// arguments; the public beta 261216b has seven. The game's Mono compiles a
// method whole, so every call of that prefix threw MissingMethodException,
// out through GameMain.Update: 4,446 errors in under three minutes of a small
// mission, and whatever the game does later in that update did not happen.
//
// MNO now looks at every prefix, postfix and finalizer of the other mods, as
// Harmony lists them: a patch whose own code names a method, field or type
// that this game does not have (BrokenPatchRules.cs) is taken off the game's
// method again, and one log line names it. Such a patch could do nothing but
// throw, so nothing that worked is lost; the mod's other patches stay, and on
// the game version it was made for nothing is found and nothing changes.
// What a patch calls in its own plugin is not followed: that code throws only
// if it is reached.
//
// It looks when a scene has loaded and, in the menus, every five seconds for
// the first three minutes and once a minute after that; a patch is read once.
// [Runtime] BrokenPatches=0 leaves every patch in. Never throws.
internal static class BrokenPatches
{
	internal const string HarmonyId = "io.github.sest-hobby.broken-patches";

	private static readonly HashSet<MethodBase> seen = new HashSet<MethodBase>();

	private static Harmony harmony;

	private static double next, eager;

	private static int failed, taken;

	private static double Clock => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("patches of other mods made for another game version: left in (BrokenPatches=0)");
			return;
		}
		try
		{
			harmony = new Harmony(HarmonyId);
			eager = Clock + 180;
			UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => Look();
			Api.Postfix(Api.Method(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void)), typeof(BrokenPatches), nameof(Poll), HarmonyId + ".bootstrap");
			Api.Log("patches of other mods made for another game version are taken out when found: a patch that names something this game does not have can only throw (BrokenPatches=0 leaves them in)");
		}
		catch (Exception error) { Api.LogFailure("patches of other mods made for another game version: not looked for", error); }
	}

	internal static void Poll()
	{
		double now = Clock;
		if (now < next) return;
		next = now + (now < eager ? 5 : 60);
		Look();
	}

	private static void Look()
	{
		if (harmony == null || failed >= 3) return;
		try
		{
			Assembly own = typeof(BrokenPatches).Assembly;
			foreach (MethodBase original in Harmony.GetAllPatchedMethods().ToList())
			{
				Patches patches = Harmony.GetPatchInfo(original);
				if (patches == null) continue;
				foreach (Patch patch in patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Finalizers).ToList())
				{
					MethodInfo method = patch.PatchMethod;
					if (method == null || !seen.Add(method) || method.Module.Assembly == own) continue;
					string missing = BrokenPatchRules.Missing(method);
					if (missing == null) continue;
					harmony.Unpatch(original, method);
					taken++;
					Api.Log("patch taken out, made for another game version: " + method.Module.Assembly.GetName().Name + " " + method.DeclaringType?.Name + "." + method.Name
						+ " on " + original.DeclaringType?.Name + "." + original.Name + " (" + patch.owner + "). " + missing + ". The game's own " + original.Name + " runs; " + taken + " taken out so far");
				}
			}
		}
		catch (Exception error)
		{
			failed++;
			Api.LogFailure("patches of other mods made for another game version: a look failed" + (failed >= 3 ? "; no more looks" : ""), error);
		}
	}
}
