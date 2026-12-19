using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Sest.RuntimeFixes;

// 1.11 (owner, 19 Dec 2026: "Fix it in MNO Runtime"): the game's ini writer
// garbles a key that contains the old value's text, which is how scenario
// high scores were lost (IniSaveRules.cs has the case). One call in
// SeaPower.IniHandler.saveFile(bool), String.Replace(string, string) on the
// whole line, becomes IniSaveRules.ReplaceValue, which replaces inside the
// value only. Nothing else in the writer changes. The call is found by what
// it is, the only String.Replace(string, string) in saveFile; a build where
// that is not exactly one call is left alone, with one log line.
//
// What a broken save already wrote stays: a mission whose key was garbled
// shows High Score 0 until it is finished again, and the garbled line is a
// key nothing reads.
internal static class IniSaveFix
{
	internal const string HarmonyId = "io.github.sest-hobby.ini-save-fix";

	private static readonly MethodInfo StringReplace = typeof(string).GetMethod("Replace", new Type[2]
	{
		typeof(string),
		typeof(string)
	});

	private static readonly MethodInfo Safe = typeof(IniSaveRules).GetMethod("ReplaceValue", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

	internal static MethodInfo Target(Assembly game)
	{
		Type type = Api.Type(game, "SeaPower.IniHandler");
		MethodInfo method = type?.GetMethod("saveFile", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(bool) }, null);
		if (method == null || method.ReturnType != typeof(void))
		{
			throw new MissingMethodException("SeaPower.IniHandler.saveFile(bool)");
		}
		return method;
	}

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("ini save fix off (IniSaveFix=0): the game's own ini writer is used");
			return;
		}
		try
		{
			Api.Hooks(Target(game), typeof(IniSaveFix), null, null, HarmonyId, null, "Transpile");
			Api.Log("ini save fix installed: a saved value no longer rewrites its key (scenario high scores)");
		}
		catch (Exception error)
		{
			Api.LogFailure("ini save fix not installed; the game's own ini writer is used", error);
		}
	}

	// Throws when the call is not there exactly once: Harmony then leaves the
	// method as it was and Start logs why.
	internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> input)
	{
		List<CodeInstruction> list = input.ToList();
		int[] calls = Enumerable.Range(0, list.Count).Where((int i) => (list[i].opcode == OpCodes.Callvirt || list[i].opcode == OpCodes.Call) && object.Equals(list[i].operand, StringReplace)).ToArray();
		if (calls.Length != 1)
		{
			throw new InvalidOperationException("saveFile has " + calls.Length + " String.Replace(string, string) calls, expected 1");
		}
		// String.Replace is an instance call on (line, old, new); the static
		// ReplaceValue(line, old, new) takes the same three values in the same
		// order, so only the call changes. Labels and blocks stay on it.
		CodeInstruction call = list[calls[0]];
		CodeInstruction replacement = new CodeInstruction(OpCodes.Call, Safe);
		replacement.labels.AddRange(call.labels);
		replacement.blocks.AddRange(call.blocks);
		list[calls[0]] = replacement;
		return list;
	}
}
