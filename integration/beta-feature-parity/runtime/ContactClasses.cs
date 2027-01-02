using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using SeaPower;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Sest.RuntimeFixes;

// Which unit classes a contact can be (owner, 2 Jan 2027: "Smooth the gameplay
// through high time warp").
//
// Once in each second of the battle (so several times a real second under time
// compression) the game compares what every new detection has shown, its
// signature, with the signature of every unit class it knows. Each comparison
// copies both bit lists of 512 bytes several times, and with the whole
// collection on there are about 4,000 classes: in the profile of the battle of
// 30 December 2026 this one step (StateClassificationUpdate) held the game for
// about 100 ms each time, 24 ms a frame at 10x.
//
// MNO gives the same answer with the few words of the signature that are not
// empty, and keeps the answer for the next detection that shows the same. The
// rule is the game's: a class fits when it has every bit of the detection; the
// result has one bit a class. When the game's class list is built again, what
// was kept is forgotten. On any error the game does this step itself again.
internal static class ContactClasses
{
	internal const string HarmonyId = "io.github.sest-hobby.contact-classes";

	// Different signatures kept; a big battle shows a few hundred.
	private const int Most = 2048;

	private static AccessTools.FieldRef<StateClassificationUpdate, NativeArray<(int originalId, DetectedSignature sig)>> signatures;

	private static AccessTools.FieldRef<StateClassificationUpdate, NativeArray<int2>> offsets;

	private static FieldInfo query;

	private static Table table;

	private static bool failed;

	private static int rounds, asked;

	private static long ticks;

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("contact classes: worked out as the game does (ContactClasses=0)");
			return;
		}
		try
		{
			signatures = AccessTools.FieldRefAccess<StateClassificationUpdate, NativeArray<(int originalId, DetectedSignature sig)>>("bucketedSignatures");
			offsets = AccessTools.FieldRefAccess<StateClassificationUpdate, NativeArray<int2>>("kindOffsets");
			// Its name holds a number that differs between game versions.
			query = typeof(StateClassificationUpdate).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single(f => f.FieldType == typeof(EntityQuery));
			Api.Hooks(Method("OnStartRunning"), typeof(ContactClasses), null, nameof(NewList), HarmonyId);
			Api.Hooks(Method("OnUpdate"), typeof(ContactClasses), nameof(Update), null, HarmonyId);
			Api.Log("contact classes: each signature compared with the unit classes once (ContactClasses=1)");
		}
		catch (Exception error) { failed = true; Api.LogFailure("contact classes: left as the game works them out", error); }
	}

	private static MethodInfo Method(string name) => Api.Method(typeof(StateClassificationUpdate), name, typeof(void));

	public static void NewList() => table = null;

	// True = the game's own method runs.
	public static bool Update(StateClassificationUpdate __instance)
	{
		if (failed || !DM.EnableSignatures) return true;
		try
		{
			long from = Stopwatch.GetTimestamp();
			var waiting = (EntityQuery)query.GetValue(__instance);
			if (waiting.IsEmptyIgnoreFilter) return false;
			table ??= Read(signatures(__instance), offsets(__instance));
			EntityManager manager = __instance.EntityManager;
			// Jobs that still write these detections finish first. The game waits
			// for the same ones here, and for all when it writes the answers.
			manager.CompleteAllTrackedJobs();
			NativeArray<Entity> detections = waiting.ToEntityArray(Allocator.TempJob);
			NativeArray<StateComponent> states = default;
			NativeArray<DetectedSignature> shown = default;
			var answers = new EntityCommandBuffer(Allocator.TempJob);
			try
			{
				states = waiting.ToComponentDataArray<StateComponent>(Allocator.TempJob);
				shown = waiting.ToComponentDataArray<DetectedSignature>(Allocator.TempJob);
				for (int i = 0; i < detections.Length; i++)
				{
					answers.AddComponent(detections[i], table.Classes((int)states[i].Kind, shown[i]));
				}
				asked += detections.Length;
				answers.Playback(manager);
			}
			finally
			{
				answers.Dispose();
				if (shown.IsCreated) shown.Dispose();
				if (states.IsCreated) states.Dispose();
				detections.Dispose();
			}
			ticks += Stopwatch.GetTimestamp() - from;
			if (++rounds == 120)
			{
				Api.Log("contact classes: " + asked + " detections in " + rounds + " rounds, " + table.WorkedOut + " worked out, " + (ticks * 1000.0 / Stopwatch.Frequency / rounds).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " ms a round");
			}
			return false;
		}
		catch (Exception error)
		{
			failed = true;
			table = null;
			Api.LogFailure("contact classes: left as the game works them out", error);
			return true;
		}
	}

	private static Table Read(NativeArray<(int originalId, DetectedSignature sig)> list, NativeArray<int2> kinds)
	{
		var classes = new (int, DetectedSignature)[list.Length];
		for (int i = 0; i < classes.Length; i++) classes[i] = list[i];
		var ranges = new (int, int)[kinds.Length];
		for (int i = 0; i < ranges.Length; i++) ranges[i] = (kinds[i].x, kinds[i].y);
		return new Table(classes, ranges);
	}

	// The comparison itself, without the engine, for the tests too.
	internal sealed class Table
	{
		private readonly int[] ids;

		// words[w][i] = word w of class i; null when no class has a bit there.
		private readonly ulong[][] words;

		private readonly (int first, int count)[] kinds;

		private readonly Dictionary<Key, ClassInformation> known = new Dictionary<Key, ClassInformation>();

		private readonly Key probe;

		private readonly ulong[] found;

		internal int WorkedOut { get; private set; }

		internal Table((int id, DetectedSignature sig)[] classes, (int, int)[] kinds)
		{
			this.kinds = kinds;
			int capacity = default(FixedList512Bytes<ulong>).Capacity;
			ids = new int[classes.Length];
			words = new ulong[capacity][];
			found = new ulong[capacity];
			probe = new Key { Words = new ulong[capacity] };
			for (int i = 0; i < classes.Length; i++)
			{
				ids[i] = classes[i].id;
				FixedList512Bytes<ulong> bits = classes[i].sig.Bits;
				for (int w = 0; w < bits.Length; w++)
				{
					ulong word = bits[w];
					if (word != 0) (words[w] ??= new ulong[classes.Length])[i] = word;
				}
			}
		}

		internal ClassInformation Classes(int kind, DetectedSignature shown)
		{
			FixedList512Bytes<ulong> bits = shown.Bits;
			int length = bits.Length, hash = kind;
			while (length > 0 && bits[length - 1] == 0) length--;
			for (int w = 0; w < length; w++)
			{
				ulong word = bits[w];
				probe.Words[w] = word;
				hash = unchecked(hash * 486187739 + word.GetHashCode());
			}
			probe.Kind = kind;
			probe.Length = length;
			probe.Hash = hash;
			if (known.TryGetValue(probe, out ClassInformation answer)) return answer;
			answer = WorkOut(kind, length);
			WorkedOut++;
			if (known.Count >= Most) known.Clear();
			known[probe.Copy()] = answer;
			return answer;
		}

		private ClassInformation WorkOut(int kind, int length)
		{
			var answer = default(ClassInformation);
			(int first, int count) = kinds[kind];
			var need = new List<(ulong bits, ulong[] of)>();
			for (int w = 0; w < length; w++)
			{
				if (probe.Words[w] == 0) continue;
				// A bit that no class has: nothing fits.
				if (words[w] == null) return answer;
				need.Add((probe.Words[w], words[w]));
			}
			Array.Clear(found, 0, found.Length);
			int top = -1;
			for (int i = first; i < first + count; i++)
			{
				bool fits = true;
				for (int n = 0; n < need.Count; n++)
				{
					if ((~need[n].of[i] & need[n].bits) != 0) { fits = false; break; }
				}
				if (!fits) continue;
				int id = ids[i];
				if (id < 0 || id >= found.Length * 64)
				{
					// The game stops here with an empty answer that says so.
					return new ClassInformation { _preventTaskforceAnalysis = true };
				}
				found[id / 64] |= 1UL << (id % 64);
				if (id / 64 > top) top = id / 64;
			}
			var list = default(FixedList512Bytes<ulong>);
			for (int w = 0; w <= top; w++) list.Add(found[w]);
			answer.Bits = list;
			return answer;
		}

		private sealed class Key : IEquatable<Key>
		{
			internal int Kind, Length, Hash;

			internal ulong[] Words;

			internal Key Copy() => new Key { Kind = Kind, Length = Length, Hash = Hash, Words = Words.Take(Length).ToArray() };

			public override int GetHashCode() => Hash;

			public override bool Equals(object other) => other is Key key && Equals(key);

			public bool Equals(Key other)
			{
				if (other == null || Hash != other.Hash || Kind != other.Kind || Length != other.Length) return false;
				for (int w = 0; w < Length; w++) if (Words[w] != other.Words[w]) return false;
				return true;
			}
		}
	}
}
