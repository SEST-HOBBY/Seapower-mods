using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using UnityEngine;

namespace Sest.RuntimeFixes;

// Work that some Chinese naval aviation mods repeat for nothing (owner, 30 Dec
// 2026: a battle with over a hundred units ran at half speed). In the owner's
// log of that session, about 13 lines a second came from the first two:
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
//  - The Z-20's rotor add-on (3774572038) goes through every part of every model
//    in the whole scene once a second, to find Z-20s that it has not fitted yet:
//    a pause of 46 to 184 ms each time in that battle, with or without a Z-20.
//    In a battle MNO lets it look when a helicopter with a Z-20's rotor parts
//    has joined, and otherwise once in five minutes. Elsewhere (Encyclopedia,
//    menus) it looks each second as before.
//  - The AC-130's gun plugin (3559495372, HelicopterDoorGunner) asks Harmony for two types of another
//    mod, Realistic Combat, the first time the player gives any aircraft an
//    altitude. Without that mod Harmony goes through every type of every plugin
//    twice: the game stood still for 3.7 seconds (owner, 1 Jan 2027: "When
//    selecting your altitude, the game freezes"). MNO asks each plugin for the
//    two names, which takes no time, and when none has them it marks the search
//    as made. With Realistic Combat there the plugin looks for itself.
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
		waiting.UnionWith(new[] { "J15Systems", "J16Systems", "CV16", "CV17", "Z20RotorVisualSync", "HelicopterDoorGunner" });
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
					: IsPartner(target) ? "its search for Realistic Combat is left out when that mod is not there"
					: IsScan(target) ? "its search of the whole scene is made in a battle only when a Z-20 joins"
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

	private static bool IsScan(MethodInfo target) => target.Name == "Update";

	private static bool IsPartner(MethodInfo target) => target.Name == "Lookup";

	private static void Hook(MethodInfo target)
	{
		if (IsPartner(target)) Api.Hooks(target, typeof(ModRepeats), nameof(BeforePartner), null, HarmonyId);
		else if (IsScan(target)) Api.Hooks(target, typeof(ModRepeats), nameof(BeforeScan), null, HarmonyId);
		else if (IsSearch(target)) Api.Hooks(target, typeof(ModRepeats), nameof(BeforeSearch), nameof(AfterSearch), HarmonyId);
		else Api.Hooks(target, typeof(ModRepeats), nameof(BeforeLine), null, HarmonyId);
	}

	// Transform[] FindPetals(object), void DamageProbe.Emit(string, unit, string),
	// void Z20RotorVisualDiscovery.Update() with its float _nextScan, or static
	// void GunshipHost.Lookup() with its static bool _looked.
	internal static MethodInfo Target(Assembly plugin)
	{
		Type[] types;
		try { types = plugin.GetTypes(); }
		catch (ReflectionTypeLoadException error) { types = error.Types; }
		return types.Where(t => t != null && !t.ContainsGenericParameters)
			.SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
			.FirstOrDefault(m => m.IsStatic ? IsPetals(m) || IsProbe(m) || IsLookup(m) : IsRotors(m));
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

	private static readonly string[] partner = { "RealisticCombat.AircraftModuleDamage", "RealisticCombat.RealisticCombatMod" };

	// Only while it looks for these two types and no others: a version that also
	// looks for something else is left alone.
	private static bool IsLookup(MethodInfo method)
	{
		return method.DeclaringType.Name == "GunshipHost" && method.Name == "Lookup" && method.ReturnType == typeof(void) && Takes(method)
			&& method.DeclaringType.GetField("_looked", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.FieldType == typeof(bool)
			&& HarmonyLib.PatchProcessor.ReadMethodBody(method).Select(i => i.Value as string).Where(s => s != null && s.Contains("."))
				.Distinct().OrderBy(s => s, StringComparer.Ordinal).SequenceEqual(partner);
	}

	private static bool IsRotors(MethodInfo method)
	{
		return method.DeclaringType.Name == "Z20RotorVisualDiscovery" && method.Name == "Update" && method.ReturnType == typeof(void) && Takes(method)
			&& method.DeclaringType.GetField("_nextScan", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.FieldType == typeof(float);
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

	// Prefix on GunshipHost.Lookup, which looks once, while _looked is false. Asked
	// at that moment, not at the start, so the order of the plugins is no matter.
	public static bool BeforePartner(ref bool ____looked)
	{
		if (failed != 0 || ____looked) return true;
		try
		{
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
				if (!assembly.IsDynamic && partner.Any(name => assembly.GetType(name, false) != null)) return true;
			____looked = true;
			return false;
		}
		catch (Exception error)
		{
			Fail(error);
			return true;
		}
	}

	// Aircraft of the battle that is on, null outside one. The tests set their own.
	internal static Func<List<SeaPower.ObjectBase>> Battle = () =>
	{
		if (!SeaPower.Singleton<SeaPower.ObjectsManager>.InstanceExists()) return null;
		SeaPower.ObjectsManager all = SeaPower.Singleton<SeaPower.ObjectsManager>.Instance;
		return all._listOfAllUnits.Count == 0 ? null : all._listOfAllAircraftObjects;
	};

	internal static Func<float> Frame = () => Time.unscaledTime;

	// The parts by which the add-on itself knows a Z-20.
	internal static Func<SeaPower.ObjectBase, bool> HasRotors = unit =>
	{
		if (unit == null) return false;
		int parts = 0;
		foreach (Transform part in unit.GetComponentsInChildren<Transform>(true))
			switch (part.name)
			{
				case "Rotor_Disc": parts |= 1; break;
				case "Rotor_Hub_Visual": parts |= 2; break;
				case "Tail_Rotor_Disc": parts |= 4; break;
				case "Blade_5": parts |= 8; break;
			}
		return parts == 15;
	};

	private sealed class Seen
	{
		internal int Looks;
		internal float Next;
	}

	private static readonly ConditionalWeakTable<object, Seen> helicopters = new ConditionalWeakTable<object, Seen>();

	private static float lastScan = float.MinValue;

	// Prefix on Z20RotorVisualDiscovery.Update, which looks when _nextScan is past.
	public static bool BeforeScan(ref float ____nextScan)
	{
		if (failed != 0) return true;
		try
		{
			float now = Frame();
			if (now < ____nextScan) return false;
			List<SeaPower.ObjectBase> units = Battle();
			if (units == null || now - lastScan >= 300 || Joined(units, now))
			{
				lastScan = now;
				return true;
			}
			____nextScan = now + 1;
			return false;
		}
		catch (Exception error)
		{
			Fail(error);
			return true;
		}
	}

	// A model can be put together after its unit joins: each helicopter is
	// looked at when it is new, and again after 5 and 30 seconds more.
	private static bool Joined(List<SeaPower.ObjectBase> units, float now)
	{
		bool found = false;
		for (int i = 0; i < units.Count; i++)
		{
			if (!(units[i] is SeaPower.Helicopter unit)) continue;
			Seen seen = helicopters.GetOrCreateValue(unit);
			if (seen.Looks > 2 || now < seen.Next) continue;
			seen.Next = now + (seen.Looks++ == 0 ? 5 : 30);
			if (!HasRotors(unit)) continue;
			seen.Looks = 3;
			found = true;
		}
		return found;
	}
}
