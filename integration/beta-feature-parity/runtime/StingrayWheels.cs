using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// The MQ-25 Stingray mod's moving parts stay on the Stingray (owner, 25 Dec
// 2026, on an F-15EX in flight: "f-15 wheels folded in seems bigged").
//
// MQ25StingrayPlugin 1.3.1 (Workshop 3851166726) adds a postfix to the game's
// ObjectBaseLoader.BuildModelHierarchy and, on every aircraft of every mod,
// looks for parts by name: Wheel_L*, Wheel_R* and Wheel_Nose* get its rolling
// script, Gear_Nose the script that hides a folded nose leg. The scripts are
// made for the Stingray's own model. The F-15EX's wheel_l and wheel_r turn
// about the top of the leg, not the axle, so the rolling script swung the
// whole wheel round the leg while the jet taxied, and it stopped wherever it
// was after take-off: the wheel then stood out of the folded gear bay. Seen on
// the owner's PC (25 Dec 2026).
//
// A prefix on the plugin's own postfix lets it act on the Stingray only and
// skips it on every other aircraft, which then keeps the gear its author made.
// The Stingray is known by what it is: MQ-25 in its unit id, or the refuelling
// pod parts only its model has (Buddy_Pod*, Buddy_RAT_Prop*), so a copy of the
// model under another id keeps its moving parts too. No file of the author's
// is changed.
//
// The plugin is found by its assembly's name, in any version, and its method
// by its shape (static, returns nothing, takes the game's
// ObjectBaseParameters). Without the plugin nothing happens; a version with no
// such method is left alone with one log line; on a fault the plugin acts as
// it does on its own.
internal static class StingrayWheels
{
	internal const string HarmonyId = "io.github.sest-hobby.stingray-wheels";

	internal const string PluginAssembly = "MQ25StingrayPlugin";

	private const string Retained = "the MQ-25 Stingray mod turns wheels on every aircraft, as it does on its own";

	private static readonly Regex Id = new Regex(@"(?<![A-Za-z])mq[-_ ]?25(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly string[] OwnParts = { "Buddy_Pod", "Buddy_RAT_Prop" };

	private static bool waiting;

	private static int failed, told;

	private static double nextBind;

	private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

	// The names of an aircraft's parts. The tests, with no game running, put
	// their own here.
	internal static Func<ObjectBaseParameters, IEnumerable<string>> PartNames = Parts;

	// Now if the plugin is loaded, else when its assembly loads (before its
	// own start), with GameMain.Update every 2 s as the fallback.
	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("Stingray wheels: switched off (StingrayWheelsOnly=0); " + Retained);
			return;
		}
		try
		{
			waiting = true;
			if (TryBind()) return;
			AppDomain.CurrentDomain.AssemblyLoad += Loaded;
		}
		catch (Exception error)
		{
			Fail(error);
			return;
		}
		// Only the fallback: without it the plugin is still met as it loads.
		try
		{
			Api.Postfix(Api.Method(Api.Type(game, "SeaPower.GameMain"), "Update", typeof(void)), typeof(StingrayWheels), nameof(Poll), HarmonyId + ".bootstrap");
		}
		catch (Exception error) { Api.LogFailure("Stingray wheels: no second look for the plugin in the menu", error); }
	}

	private static void Loaded(object sender, AssemblyLoadEventArgs args)
	{
		if (!waiting || args.LoadedAssembly.GetName().Name != PluginAssembly) return;
		// A fault here is not the last word: Poll tries again in the menu.
		try { Bind(args.LoadedAssembly); }
		catch (Exception) { nextBind = 0; }
	}

	internal static void Poll()
	{
		if (!waiting || Now < nextBind) return;
		nextBind = Now + 2;
		try { TryBind(); }
		catch (Exception error) { Fail(error); }
	}

	private static bool TryBind()
	{
		Assembly plugin = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == PluginAssembly);
		if (plugin == null) return false;
		Bind(plugin);
		return true;
	}

	internal static void Bind(Assembly plugin)
	{
		List<MethodInfo> targets = Targets(plugin);
		foreach (MethodInfo target in targets) Api.Hooks(target, typeof(StingrayWheels), nameof(Before), null, HarmonyId);
		waiting = false;
		AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
		Api.Log(targets.Count == 0
			? "Stingray wheels: this version of the MQ-25 Stingray mod has no step that MNO knows; it is left as it is"
			: "Stingray wheels installed: the MQ-25 Stingray mod's wheel, nose gear and pod scripts go on the Stingray only");
	}

	// The plugin's methods that work on a loaded aircraft.
	internal static List<MethodInfo> Targets(Assembly plugin)
	{
		Type[] types;
		try { types = plugin.GetTypes(); }
		catch (ReflectionTypeLoadException error) { types = error.Types; }
		return types.Where(t => t != null && !t.ContainsGenericParameters)
			.SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
			.Where(m => m.ReturnType == typeof(void) && !m.ContainsGenericParameters && m.GetParameters().Any(p => p.ParameterType == typeof(ObjectBaseParameters)))
			.ToList();
	}

	private static void Fail(Exception error)
	{
		waiting = false;
		if (Interlocked.Exchange(ref failed, 1) == 0) Api.LogFailure("Stingray wheels unavailable; " + Retained, error);
	}

	// Prefix on the plugin's method: true lets it run.
	private static bool Before(object[] __args)
	{
		if (failed != 0) return true;
		try
		{
			if (__args.OfType<string>().Any(IsStingrayId)) return true;
			ObjectBaseParameters unit = __args.OfType<ObjectBaseParameters>().FirstOrDefault();
			if (unit == null || PartNames(unit).Any(IsStingrayPart)) return true;
			if (Interlocked.Exchange(ref told, 1) == 0)
				Api.Log("Stingray wheels: other aircraft keep their own gear, first " + (__args.OfType<string>().LastOrDefault() ?? "one without a name"));
			return false;
		}
		catch (Exception error)
		{
			Fail(error);
			return true;
		}
	}

	internal static bool IsStingrayId(string id) => id != null && Id.IsMatch(id);

	internal static bool IsStingrayPart(string part) => part != null && OwnParts.Any(own => part.StartsWith(own, StringComparison.OrdinalIgnoreCase));

	private static IEnumerable<string> Parts(ObjectBaseParameters unit)
	{
		GameObject root = unit._rootGameObject;
		return root == null ? Enumerable.Empty<string>() : root.GetComponentsInChildren<Transform>(true).Select(part => part.name);
	}
}
