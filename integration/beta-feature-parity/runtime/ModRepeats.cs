using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Work that three Chinese naval aviation mods repeat for nothing (owner, 30 Dec
// 2026: a battle with over a hundred units ran at half speed). In the owner's
// log of that session, about 13 lines a second came from these two:
//
//  - J-15 Systems (Workshop 3774859959) moves the nozzle petals of a J-15 with
//    reheat. On a J-15 whose model has none it looks through every part of the
//    aircraft again at each animation step, and writes a warning each time:
//    30,817 times. J-16 Systems (3769142422) has the same search, without the
//    warning. MNO remembers that nothing was found: the next search waits one
//    second, then two, and so on up to a minute. Petals that are found are
//    kept by the mod itself, so an aircraft that has them is not affected.
//  - The carrier mods CV16 and CV17 (3774859959, 3840865933) write a line, with
//    the call stack read for it, each time a carrier out of sight is hidden,
//    which the game does every frame: 32,580 lines. The line is left out; the
//    mod's other notes on damage to its carrier stay.
//
// Nothing that a unit does changes. The plugins are found by assembly name in
// any version, their methods by name and shape; one that MNO does not know is
// left as it is. No file of the author's is changed.
internal static class ModRepeats
{
	internal const string HarmonyId = "io.github.sest-hobby.mod-repeats";

	private const string HiddenLine = "SetVisible(false)";

	private static readonly HashSet<string> waiting = new HashSet<string>();

	private static int failed;

	private static double nextBind;

	private static double Clock => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

	// The tests set their own time here.
	internal static Func<double> Now = () => Clock;

	internal sealed class Miss
	{
		internal double Next, Wait;

		// True while an earlier search that found nothing still counts.
		internal bool Holds(double now) => Wait > 0 && now < Next;

		internal void Again(double now)
		{
			Wait = Wait <= 0 ? 1 : Math.Min(60, Wait * 2);
			Next = now + Wait;
		}
	}

	private static readonly ConditionalWeakTable<object, Miss> misses = new ConditionalWeakTable<object, Miss>();

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("repeated work of the J-15, J-16 and carrier mods: left as it is (ModRepeats=0)");
			return;
		}
		waiting.UnionWith(new[] { "J15Systems", "J16Systems", "CV16", "CV17" });
		TryBind();
		if (waiting.Count == 0) return;
		AppDomain.CurrentDomain.AssemblyLoad += Loaded;
		// Only the fallback: without it the plugins are still met as they load.
		try
		{
			Api.Postfix(Api.Method(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void)), typeof(ModRepeats), nameof(Poll), HarmonyId + ".bootstrap");
		}
		catch (Exception error) { Api.LogFailure("repeated work of other mods: no second look for them in the menu", error); }
	}

	// Loading a plugin can load others from another thread; Bind takes turns.
	private static void Loaded(object sender, AssemblyLoadEventArgs args) => Try(args.LoadedAssembly, false);

	internal static void Poll()
	{
		if (nextBind < 0 || Clock < nextBind) return;
		nextBind = Clock + 5;
		TryBind();
		if (waiting.Count == 0) nextBind = -1;
	}

	private static void TryBind()
	{
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) Try(assembly, true);
	}

	// A fault as the plugin loads is not the last word: Poll tries once more.
	private static void Try(Assembly plugin, bool last)
	{
		string name = plugin.GetName().Name;
		lock (waiting)
		{
			if (!waiting.Contains(name)) return;
			try
			{
				MethodInfo target = Target(plugin);
				if (target != null) Hook(target);
				waiting.Remove(name);
				Api.Log("repeated work of " + name + ": " + (target == null ? "not in this version, or not known to MNO; left as it is"
					: IsSearch(target) ? "a search for nozzle petals that found none is not made again at once" : "its line for a hidden carrier is left out"));
			}
			catch (Exception error)
			{
				if (!last) return;
				waiting.Remove(name);
				Api.LogFailure("repeated work of " + name + " left as it is", error);
			}
		}
	}

	private static bool IsSearch(MethodInfo target) => target.Name == "FindPetals";

	private static void Hook(MethodInfo target)
	{
		if (IsSearch(target)) Api.Hooks(target, typeof(ModRepeats), nameof(BeforeSearch), nameof(AfterSearch), HarmonyId);
		else Api.Hooks(target, typeof(ModRepeats), nameof(BeforeLine), null, HarmonyId);
	}

	// Transform[] FindPetals(object) or void DamageProbe.Emit(string, unit, string).
	internal static MethodInfo Target(Assembly plugin)
	{
		Type[] types;
		try { types = plugin.GetTypes(); }
		catch (ReflectionTypeLoadException error) { types = error.Types; }
		return types.Where(t => t != null && !t.ContainsGenericParameters)
			.SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
			.FirstOrDefault(m => IsPetals(m) || IsProbe(m));
	}

	private static bool IsPetals(MethodInfo method)
	{
		return method.Name == "FindPetals" && method.ReturnType == typeof(Transform[]) && Takes(method, typeof(object));
	}

	private static bool IsProbe(MethodInfo method)
	{
		return method.DeclaringType.Name == "DamageProbe" && method.Name == "Emit" && method.ReturnType == typeof(void)
			&& Takes(method, typeof(string), typeof(SeaPower.ObjectBase), typeof(string));
	}

	private static bool Takes(MethodInfo method, params Type[] types) => method.GetParameters().Select(p => p.ParameterType).SequenceEqual(types);

	private static void Fail(Exception error)
	{
		if (Interlocked.Exchange(ref failed, 1) == 0) Api.LogFailure("repeated work of other mods left as it is", error);
	}

	// Prefix on FindPetals: false = still nothing, without a search.
	public static bool BeforeSearch(object __0, ref Transform[] __result)
	{
		if (failed != 0 || __0 == null) return true;
		try
		{
			if (!misses.TryGetValue(__0, out Miss miss) || !miss.Holds(Now())) return true;
			__result = null;
			return false;
		}
		catch (Exception error)
		{
			Fail(error);
			return true;
		}
	}

	public static void AfterSearch(object __0, Transform[] __result, bool __runOriginal)
	{
		if (failed != 0 || __0 == null || !__runOriginal) return;
		try
		{
			if (__result == null || __result.Length == 0) misses.GetOrCreateValue(__0).Again(Now());
			else misses.Remove(__0);
		}
		catch (Exception error) { Fail(error); }
	}

	// Prefix on the carriers' DamageProbe.Emit.
	public static bool BeforeLine(string __0) => __0 != HiddenLine;
}
