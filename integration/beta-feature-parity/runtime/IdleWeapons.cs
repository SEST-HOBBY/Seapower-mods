using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SeaPower;

namespace Sest.RuntimeFixes;

// Weapons still on their rails and racks (owner, 30 Dec 2026: "Review large
// scale combat efficiencies ... each second is about 2 real seconds").
//
// The game goes through every object in a battle on each fixed step and each
// frame. In the owner's battle that was about 2,700 objects, and about 2,400
// of them were missiles, bombs and torpedoes that nobody had fired yet. The
// game's own OnFixedUpdate and OnUpdateEveryFrame of those return at once, but
// some twenty mods hook these methods, and all their hooks ran for each unfired
// weapon: about 10 ms a step in the profile of that battle (with the profiler's
// own time in it), ten steps a frame at 10x.
//
// MNO calls the two methods of an unfired weapon only once in 32 times, a
// different 32nd part each time, so that a mod which gets its weapon ready
// there still does so within about a second. A weapon that is launched, dropped
// from its launcher or a submunition is called every time, from the step in
// which that changes. Everything that is not exactly a Missile, a Bomb or a
// Torpedo (units, decoys, mines, a mod's own class) is called as before.
//
// Only the calls in the two loops of GameMain change. If the game's loops do
// not look as expected, they are left alone and one line says so.
internal static class IdleWeapons
{
	internal const string HarmonyId = "io.github.sest-hobby.idle-weapons";

	private static AccessTools.FieldRef<WeaponBase, bool> launched, dropped;

	private static uint step, frame;

	private static int left;

	private static bool told;

	internal static void Start(bool enabled)
	{
		if (!enabled)
		{
			Api.Log("unfired weapons: each called on every step, as the game does (IdleWeapons=0)");
			return;
		}
		try
		{
			launched = AccessTools.FieldRefAccess<WeaponBase, bool>("_isLaunched");
			dropped = AccessTools.FieldRefAccess<WeaponBase, bool>("_discardedFromLauncher");
			Hook("PerformFixedUpdate", nameof(FixedLoop));
			Hook("Update", nameof(FrameLoop));
			Api.Log("unfired weapons: called once in 32 steps while they are on their launchers (IdleWeapons=1)");
		}
		catch (Exception error) { Api.LogFailure("unfired weapons: not every loop could be changed; the rest is as the game has it", error); }
	}

	private static void Hook(string method, string transpiler)
	{
		MethodInfo target = typeof(GameMain).GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)
			?? throw new MissingMethodException("GameMain", method);
		Api.Hooks(target, typeof(IdleWeapons), null, null, HarmonyId, null, transpiler);
	}

	internal static IEnumerable<CodeInstruction> FixedLoop(IEnumerable<CodeInstruction> input) =>
		Swap(input, nameof(NextStep), ("OnFixedUpdate", nameof(Fixed)));

	internal static IEnumerable<CodeInstruction> FrameLoop(IEnumerable<CodeInstruction> input) =>
		Swap(input, nameof(NextFrame), ("OnUpdateEveryFrame", nameof(EveryFrame)));

	private static List<CodeInstruction> Swap(IEnumerable<CodeInstruction> input, string start, (string name, string with) swap)
	{
		List<CodeInstruction> list = input.ToList();
		MethodInfo from = AccessTools.Method(typeof(ObjectBase), swap.name, Type.EmptyTypes);
		List<CodeInstruction> calls = list.Where(i => i.opcode == OpCodes.Callvirt && Equals(i.operand, from)).ToList();
		if (from == null || calls.Count != 1) throw new InvalidOperationException("GameMain calls ObjectBase." + swap.name + " " + calls.Count + " times, not once");
		// The object is on the stack in both cases; labels stay on the instruction.
		calls[0].opcode = OpCodes.Call;
		calls[0].operand = AccessTools.Method(typeof(IdleWeapons), swap.with);
		var first = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(IdleWeapons), start));
		first.labels.AddRange(list[0].labels);
		list[0].labels.Clear();
		list.Insert(0, first);
		return list;
	}

	internal static void NextStep()
	{
		step++;
		if (told || step % 64 != 0) return;
		if (left > 64 * 100)
		{
			told = true;
			Api.Log("unfired weapons: about " + left / 64 + " left alone in each step of this battle");
		}
		left = 0;
	}

	internal static void NextFrame() => frame++;

	internal static void Fixed(ObjectBase item)
	{
		if (Skip(item, step)) left++;
		else item.OnFixedUpdate();
	}

	internal static void EveryFrame(ObjectBase item)
	{
		if (!Skip(item, frame)) item.OnUpdateEveryFrame();
	}

	private static bool Skip(ObjectBase item, uint turn)
	{
		Type type = item.GetType();
		if (type != typeof(Missile) && type != typeof(Bomb) && type != typeof(Torpedo)) return false;
		var weapon = (WeaponBase)item;
		if (launched(weapon) || dropped(weapon) || weapon._isSubmunition) return false;
		// The object's own turn, spread evenly over the 32.
		return ((((uint)RuntimeHelpers.GetHashCode(item) * 2654435769u) >> 27) - turn & 31) != 0;
	}
}
