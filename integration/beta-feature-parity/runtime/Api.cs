using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace Sest.RuntimeFixes;

internal static class Api
{
	internal const BindingFlags All = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

	internal static Type FindType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			Type type = assembly.GetType(name, throwOnError: false);
			if (type != null)
			{
				return type;
			}
		}
		throw new MissingMemberException(name);
	}

	internal static Type Type(Assembly assembly, string name)
	{
		Type type = assembly.GetType(name, throwOnError: false);
		if (type == null)
		{
			throw new MissingMemberException(name);
		}
		return type;
	}

	internal static MethodInfo Method(Type type, string name, Type returns, params Type[] parameters)
	{
		MethodInfo method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static, null, parameters, null);
		if (method == null || method.ReturnType != returns)
		{
			throw new MissingMethodException(type.FullName, name);
		}
		return method;
	}

	// UnityEngine.Debug.Log, looked up once: every feature logs at start, and
	// looking it up searched every loaded assembly each time.
	private static MethodInfo debugLog;

	internal static void Log(string message)
	{
		StartupClock.Mark(message);
		message = "[SEST Runtime] " + message;
		try
		{
			MethodInfo log = debugLog;
			if (log == null)
			{
				log = Method(FindType("UnityEngine.Debug"), "Log", typeof(void), typeof(object));
				debugLog = log;
			}
			log.Invoke(null, new object[1] { message });
		}
		catch
		{
			Console.WriteLine(message);
		}
	}

	private sealed class HashedFile
	{
		internal long Length;
		internal long WriteTicks;
		internal byte[] Hash;
	}

	private static readonly Dictionary<string, HashedFile> fileHashes = new Dictionary<string, HashedFile>(StringComparer.OrdinalIgnoreCase);

	// SHA-256 of a file, read once per session. About fifteen features check
	// the same 12.5 MB Dynamic Campaign Mod DLL (and the game's own DLL) at
	// start; each used to read and hash it again. The cache is keyed on the
	// full path and re-reads the file when its size or write time changed, so
	// a file swapped while the game runs is hashed afresh. A missing file
	// throws like File.OpenRead did. Callers get their own copy of the bytes.
	internal static byte[] FileSha256(string path)
	{
		string full = Path.GetFullPath(path);
		FileInfo info = new FileInfo(full);
		if (!info.Exists)
		{
			throw new FileNotFoundException("Could not find file '" + full + "'", full);
		}
		long length = info.Length;
		long ticks = info.LastWriteTimeUtc.Ticks;
		lock (fileHashes)
		{
			if (fileHashes.TryGetValue(full, out HashedFile known) && known.Length == length && known.WriteTicks == ticks)
			{
				return (byte[])known.Hash.Clone();
			}
		}
		byte[] hash;
		using (SHA256 sha = SHA256.Create())
		using (FileStream stream = File.OpenRead(full))
		{
			hash = sha.ComputeHash(stream);
		}
		lock (fileHashes)
		{
			fileHashes[full] = new HashedFile { Length = length, WriteTicks = ticks, Hash = hash };
		}
		return (byte[])hash.Clone();
	}

	internal static string FileSha256Hex(string path)
	{
		return BitConverter.ToString(FileSha256(path)).Replace("-", "").ToLowerInvariant();
	}

	internal static void LogFailure(string label, Exception error)
	{
		while (error is TargetInvocationException && error.InnerException != null)
		{
			error = error.InnerException;
		}
		Log(label + ": " + error.GetType().Name + ": " + error.Message);
	}

	internal static void Postfix(MethodBase target, Type owner, string callback, string harmonyId)
	{
		Hooks(target, owner, null, callback, harmonyId);
	}

	// Harmony's Patch(..., postfix ...) and HarmonyMethod(MethodInfo), looked
	// up once (3.x, 20 Dec 2026): every hook used to search the loaded
	// assemblies twice and Harmony's methods once, about a hundred times at
	// start. The same first match is found; nothing else changes.
	private static Type harmonyType;

	private static MethodInfo harmonyPatch;

	private static ConstructorInfo harmonyMethodCtor;

	// MethodBase: a method or a constructor (WorldCableTap patches Admiralty's).
	internal static void Hooks(MethodBase target, Type owner, string before, string after, string harmonyId, string finalizer = null, string transpiler = null)
	{
		if (harmonyPatch == null || harmonyMethodCtor == null)
		{
			BindHarmony();
		}
		Type type = harmonyType;
		MethodInfo methodInfo = harmonyPatch;
		ConstructorInfo constructor = harmonyMethodCtor;
		object obj = ((before != null) ? constructor.Invoke(new object[1] { owner.GetMethod(before, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static) }) : null);
		object obj2 = ((after != null) ? constructor.Invoke(new object[1] { owner.GetMethod(after, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static) }) : null);
		object obj3 = ((finalizer != null) ? constructor.Invoke(new object[1] { owner.GetMethod(finalizer, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static) }) : null);
		object obj4 = ((transpiler != null) ? constructor.Invoke(new object[1] { owner.GetMethod(transpiler, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static) }) : null);
		ParameterInfo[] parameters2 = methodInfo.GetParameters();
		object[] array2 = new object[parameters2.Length];
		array2[0] = target;
		for (int k = 1; k < array2.Length; k++)
		{
			if (parameters2[k].Name == "postfix")
			{
				array2[k] = obj2;
			}
			if (parameters2[k].Name == "prefix")
			{
				array2[k] = obj;
			}
			if (parameters2[k].Name == "finalizer")
			{
				array2[k] = obj3;
			}
			if (parameters2[k].Name == "transpiler")
			{
				array2[k] = obj4;
			}
		}
		if (obj3 != null && !Array.Exists(parameters2, (ParameterInfo p) => p.Name == "finalizer"))
		{
			throw new MissingMethodException("Harmony.Patch(..., finalizer)");
		}
		if (obj4 != null && !Array.Exists(parameters2, (ParameterInfo p) => p.Name == "transpiler"))
		{
			throw new MissingMethodException("Harmony.Patch(..., transpiler)");
		}
		methodInfo.Invoke(Activator.CreateInstance(type, harmonyId), array2);
	}

	private static void BindHarmony()
	{
		Type type = FindType("HarmonyLib.Harmony");
		Type type2 = FindType("HarmonyLib.HarmonyMethod");
		MethodInfo methodInfo = null;
		MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public);
		foreach (MethodInfo methodInfo2 in methods)
		{
			if (methodInfo2.Name != "Patch")
			{
				continue;
			}
			ParameterInfo[] parameters = methodInfo2.GetParameters();
			if (parameters.Length < 2 || parameters[0].ParameterType != typeof(MethodBase))
			{
				continue;
			}
			ParameterInfo[] array = parameters;
			foreach (ParameterInfo parameterInfo in array)
			{
				if (parameterInfo.Name == "postfix" && parameterInfo.ParameterType == type2)
				{
					methodInfo = methodInfo2;
					break;
				}
			}
			if (methodInfo != null)
			{
				break;
			}
		}
		ConstructorInfo constructor = type2.GetConstructor(new Type[1] { typeof(MethodInfo) });
		if (methodInfo == null || constructor == null)
		{
			throw new MissingMethodException("Harmony.Patch(..., postfix)");
		}
		harmonyType = type;
		harmonyMethodCtor = constructor;
		harmonyPatch = methodInfo;
	}
}
