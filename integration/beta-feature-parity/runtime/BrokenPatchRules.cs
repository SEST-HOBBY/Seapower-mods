using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace Sest.RuntimeFixes;

// Reads a method's own code and asks the runtime for every method, field and
// type it names, as the compiler of the game's Mono does before the method
// first runs. Mono compiles a method whole: one name it cannot find, and every
// call of the method throws. No game types here; the tests run it on real
// plugins outside the game.
internal static class BrokenPatchRules
{
	private static readonly OpCode[] one = new OpCode[256], two = new OpCode[256];

	static BrokenPatchRules()
	{
		foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
		{
			if (!(field.GetValue(null) is OpCode code)) continue;
			ushort value = (ushort)code.Value;
			if (value < 0x100) one[value] = code;
			else if ((value & 0xff00) == 0xfe00) two[value & 0xff] = code;
		}
	}

	// The first name that is not there, as text for the log; null when all are
	// found or the code cannot be read.
	internal static string Missing(MethodBase method)
	{
		byte[] il;
		Module module;
		Type[] typeArguments = null, methodArguments = null;
		try
		{
			il = method?.GetMethodBody()?.GetILAsByteArray();
			if (il == null) return null;
			module = method.Module;
			if (method.DeclaringType != null && method.DeclaringType.IsGenericType) typeArguments = method.DeclaringType.GetGenericArguments();
			if (method.IsGenericMethod) methodArguments = method.GetGenericArguments();
		}
		catch { return null; }
		for (int at = 0; at < il.Length;)
		{
			OpCode code = il[at] == 0xfe && at + 1 < il.Length ? two[il[++at]] : one[il[at]];
			at++;
			int size = Size(code.OperandType);
			if (code.OperandType == OperandType.InlineSwitch)
			{
				if (at + 4 > il.Length) return null;
				size = 4 + 4 * BitConverter.ToInt32(il, at);
			}
			if (size < 0 || at + size > il.Length) return null;
			if (code.OperandType == OperandType.InlineMethod || code.OperandType == OperandType.InlineField || code.OperandType == OperandType.InlineType || code.OperandType == OperandType.InlineTok)
			{
				int token = BitConverter.ToInt32(il, at);
				try
				{
					switch (code.OperandType)
					{
						case OperandType.InlineMethod: module.ResolveMethod(token, typeArguments, methodArguments); break;
						case OperandType.InlineField: module.ResolveField(token, typeArguments, methodArguments); break;
						case OperandType.InlineType: module.ResolveType(token, typeArguments, methodArguments); break;
						default: module.ResolveMember(token, typeArguments, methodArguments); break;
					}
				}
				catch (Exception error)
				{
					string name = Name(error);
					if (name != null) return name;
				}
			}
			at += size;
		}
		return null;
	}

	// Only the three answers that mean "not in this game": anything else (a
	// token this reader mistook, a generic it could not close) is no finding.
	private static string Name(Exception error)
	{
		for (Exception e = error; e != null; e = e.InnerException)
			if (e is MissingMemberException || e is TypeLoadException) return e.Message;
		return null;
	}

	private static int Size(OperandType type)
	{
		switch (type)
		{
			case OperandType.InlineNone: return 0;
			case OperandType.ShortInlineBrTarget:
			case OperandType.ShortInlineI:
			case OperandType.ShortInlineVar: return 1;
			case OperandType.InlineVar: return 2;
			case OperandType.InlineI8:
			case OperandType.InlineR: return 8;
			case OperandType.InlineSwitch: return 4;
			default: return 4;
		}
	}
}
