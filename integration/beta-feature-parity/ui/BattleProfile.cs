using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using UnityEngine;
using UnityEngine.LowLevel;

namespace Sest.UiFixes
{
    // Says where a battle's frame time goes: Unity's own phases, each camera,
    // the game's update methods and every mod's hooks on them, each without the
    // time of what it calls. Off unless the player asks for it with a file,
    // because timing thousands of calls costs time itself:
    //   AppData\LocalLow\Triassic Games\Sea Power\SEST\battle-profile-v1.txt
    // Its first line is 1. "heap" on a line of its own also counts what the
    // managed memory holds, once, which stops the game for a minute or two.
    // Any other line names one more method to time: SeaPower.AI.ProcessContacts
    internal static class BattleProfile
    {
        sealed class Sample
        {
            internal string Name, Owner;
            internal long Count, Total, Self, Maximum;
            internal void Clear() { Count = Total = Self = Maximum = 0; }
        }
        struct Call { internal Sample Sample; internal long Start, Children; }

        static readonly Dictionary<MethodBase, Sample> methods = new Dictionary<MethodBase, Sample>();
        static readonly Call[] stack = new Call[512];
        static int depth, mainThread, frames, waited;
        static readonly List<string> extra = new List<string>();
        static bool requested, heapRequested, active, installed, heapDone;
        static string[] phaseNames;
        static long[] phaseTicks, phaseMaximum, phaseFrame;
        static int phase = -1;
        static long phaseStart;
        static readonly Dictionary<Camera, Sample> cameras = new Dictionary<Camera, Sample>();
        static readonly Dictionary<Camera, long> cameraStart = new Dictionary<Camera, long>();
        static readonly HashSet<string> updateNames = new HashSet<string> {
            "Update", "LateUpdate", "FixedUpdate", "OnGUI", "OnUpdate", "OnLateUpdate", "OnFixedUpdate", "OnUpdateEveryFrame",
            "OnLazyUpdate", "OnFixedStep", "update", "lazyUpdate", "lateUpdate", "fixedUpdate", "AIDetection", "ProcessContacts" };

        internal static string FlagFile
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST", "battle-profile-v1.txt");
            }
        }
        // The first line must be 1; the rest are "heap" or method names.
        internal static bool Read(string[] lines, List<string> names, out bool heap)
        {
            heap = false; names.Clear();
            if (lines == null || lines.Length == 0 || lines[0].Trim() != "1") return false;
            foreach (var line in lines.Skip(1).Select(l => l.Trim()).Where(l => l.Length != 0 && l[0] != '#').Take(200))
                if (line == "heap") heap = true; else names.Add(line);
            return true;
        }
        internal static void Install()
        {
            try
            {
                if (!File.Exists(FlagFile) || new FileInfo(FlagFile).Length > 16384) return;
                requested = Read(File.ReadAllLines(FlagFile), extra, out heapRequested);
                if (requested) ContactsFix.Log("Battle profile asked for: it starts a few seconds into the next battle and slows the game while it runs. Delete " + FlagFile + " and restart the game to stop it.");
            }
            catch (Exception e) { ContactsFix.Log("Battle profile not read: " + e.Message); }
        }
        internal static void Tick()
        {
            if (!requested) return;
            if (!installed)
            {
                if (++waited < 150) return;
                installed = true;
                Hook();
                return;
            }
            if (active) frames++;
        }
        static void Hook()
        {
            mainThread = Thread.CurrentThread.ManagedThreadId;
            var hooks = new Harmony("io.github.sest-hobby.battle-profile");
            var watch = Stopwatch.StartNew();
            int failed = 0;
            foreach (var pair in Wanted())
            {
                if (methods.ContainsKey(pair.Key)) continue;
                methods.Add(pair.Key, new Sample { Name = pair.Key.DeclaringType.FullName + "." + pair.Key.Name, Owner = pair.Value });
                try
                {
                    hooks.Patch(pair.Key, prefix: new HarmonyMethod(typeof(BattleProfile), nameof(Begin)) { priority = Priority.First },
                        finalizer: new HarmonyMethod(typeof(BattleProfile), nameof(Finish)) { priority = Priority.Last });
                }
                catch { methods.Remove(pair.Key); failed++; }
            }
            Phases();
            Camera.onPreCull += CameraBegin; Camera.onPostRender += CameraEnd;
            active = true;
            ContactsFix.Log("Battle profile started: " + methods.Count + " methods timed, " + failed + " could not be, " + (phaseNames == null ? 0 : phaseNames.Length) +
                " phases of Unity's frame; set up in " + watch.ElapsedMilliseconds + " ms.");
        }
        static Dictionary<MethodBase, string> Wanted()
        {
            var wanted = new Dictionary<MethodBase, string>();
            var game = typeof(SeaPower.GameMain).Assembly;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (assembly.IsDynamic || Library(name)) continue;
                foreach (var type in Types(assembly))
                {
                    if (type == null || type.ContainsGenericParameters || type.IsInterface || type == typeof(BattleProfile)) continue;
                    bool own = assembly == game;
                    if (own ? type.Namespace == null || !type.Namespace.StartsWith("SeaPower", StringComparison.Ordinal) : !typeof(MonoBehaviour).IsAssignableFrom(type)) continue;
                    foreach (var method in type.GetMethods(ContactsFix.All | BindingFlags.DeclaredOnly))
                        if (updateNames.Contains(method.Name) && Timeable(method, 12)) wanted[method] = own ? "Sea Power" : name;
                }
            }
            foreach (var original in Harmony.GetAllPatchedMethods().ToArray())
            {
                if (original.DeclaringType == null) continue;
                string space = original.DeclaringType.Namespace ?? "";
                if (!space.StartsWith("SeaPower", StringComparison.Ordinal) && !space.StartsWith("UnityEngine", StringComparison.Ordinal)) continue;
                var info = Harmony.GetPatchInfo(original);
                if (info == null) continue;
                foreach (var patch in info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers))
                {
                    var method = patch.PatchMethod;
                    if (method == null || method.DeclaringType == null || method.DeclaringType == typeof(StutterDiagnostics) || !Timeable(method, 2)) continue;
                    wanted[method] = method.DeclaringType.Assembly.GetName().Name;
                }
            }
            foreach (var line in extra)
            {
                int split = line.LastIndexOf('.');
                var type = split < 1 ? null : AccessTools.TypeByName(line.Substring(0, split));
                var found = type == null ? new MethodInfo[0] : type.GetMethods(ContactsFix.All | BindingFlags.DeclaredOnly).Where(m => m.Name == line.Substring(split + 1) && Timeable(m, 0)).ToArray();
                if (found.Length == 0) ContactsFix.Log("Battle profile: no method " + line);
                foreach (var method in found) wanted[method] = type.Assembly == game ? "Sea Power" : type.Assembly.GetName().Name;
            }
            return wanted;
        }
        static bool Library(string name)
        {
            return name.StartsWith("Unity", StringComparison.Ordinal) || name.StartsWith("System", StringComparison.Ordinal) || name.StartsWith("Mono", StringComparison.Ordinal) ||
                name.StartsWith("Noesis", StringComparison.Ordinal) || name.StartsWith("BepInEx", StringComparison.Ordinal) || name == "mscorlib" || name == "netstandard" || name == "0Harmony";
        }
        static Type[] Types(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types; }
            catch { return new Type[0]; }
        }
        static bool Timeable(MethodInfo method, int smallest)
        {
            try
            {
                if (method.IsAbstract || method.ContainsGenericParameters || method.DeclaringType.ContainsGenericParameters) return false;
                var body = method.GetMethodBody();
                return body != null && body.GetILAsByteArray().Length >= smallest;
            }
            catch { return false; }
        }
        public static void Begin(MethodBase __originalMethod, out int __state)
        {
            __state = -1;
            if (!active || depth >= stack.Length || Thread.CurrentThread.ManagedThreadId != mainThread) return;
            if (!methods.TryGetValue(__originalMethod, out var sample)) return;
            __state = depth;
            stack[depth].Sample = sample; stack[depth].Children = 0;
            depth++;
            stack[__state].Start = Stopwatch.GetTimestamp();
        }
        public static void Finish(int __state)
        {
            if (__state < 0) return;
            long now = Stopwatch.GetTimestamp();
            if (__state >= depth) return;
            depth = __state;
            long elapsed = now - stack[__state].Start;
            var sample = stack[__state].Sample;
            sample.Count++; sample.Total += elapsed; sample.Self += elapsed - stack[__state].Children;
            if (elapsed > sample.Maximum) sample.Maximum = elapsed;
            if (__state > 0) stack[__state - 1].Children += elapsed;
        }
        // A mark before each of Unity's systems: the time from one mark to the
        // next is that system's. A fixed step that runs ten times counts ten times.
        static void Phases()
        {
            try
            {
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                if (loop.subSystemList == null) return;
                var names = new List<string>();
                for (int i = 0; i < loop.subSystemList.Length; i++)
                {
                    var group = loop.subSystemList[i];
                    if (group.subSystemList == null) continue;
                    var marked = new List<PlayerLoopSystem>();
                    foreach (var system in group.subSystemList)
                    {
                        int index = names.Count;
                        names.Add((group.type == null ? "?" : group.type.Name) + "." + (system.type == null ? "?" : system.type.Name));
                        marked.Add(new PlayerLoopSystem { type = typeof(BattleProfile), updateDelegate = () => Mark(index) });
                        marked.Add(system);
                    }
                    group.subSystemList = marked.ToArray();
                    loop.subSystemList[i] = group;
                }
                phaseNames = names.ToArray();
                phaseTicks = new long[names.Count]; phaseMaximum = new long[names.Count]; phaseFrame = new long[names.Count];
                PlayerLoop.SetPlayerLoop(loop);
            }
            catch (Exception e) { phaseNames = null; ContactsFix.Log("Battle profile: Unity's phases are not timed: " + e.Message); }
        }
        static void Mark(int index)
        {
            long now = Stopwatch.GetTimestamp();
            if (phase >= 0) { phaseTicks[phase] += now - phaseStart; phaseFrame[phase] += now - phaseStart; }
            if (index == 0)
            {
                for (int i = 0; i < phaseFrame.Length; i++) { if (phaseFrame[i] > phaseMaximum[i]) phaseMaximum[i] = phaseFrame[i]; phaseFrame[i] = 0; }
                // An exception that left a call open must not shift every later one.
                depth = 0;
            }
            phase = index; phaseStart = now;
        }
        static void CameraBegin(Camera camera) { if (active) cameraStart[camera] = Stopwatch.GetTimestamp(); }
        static void CameraEnd(Camera camera)
        {
            if (!active || !cameraStart.TryGetValue(camera, out long start)) return;
            if (!cameras.TryGetValue(camera, out var sample)) cameras.Add(camera, sample = new Sample { Name = camera.name });
            long elapsed = Stopwatch.GetTimestamp() - start;
            sample.Count++; sample.Total += elapsed; if (elapsed > sample.Maximum) sample.Maximum = elapsed;
        }
        static string Ms(double ticks) { return (ticks * 1000.0 / Stopwatch.Frequency).ToString("F2", CultureInfo.InvariantCulture); }
        internal static void Report()
        {
            if (!active || frames == 0) return;
            try
            {
                double n = frames;
                if (phaseNames != null)
                    ContactsFix.Log("Battle profile, Unity's frame, ms a frame (longest frame): " + string.Join(" | ", Enumerable.Range(0, phaseNames.Length).OrderByDescending(i => phaseTicks[i]).Take(24)
                        .Select(i => phaseNames[i] + " " + Ms(phaseTicks[i] / n) + " (" + Ms(phaseMaximum[i]) + ")")) + " | all " + Ms(phaseTicks.Sum() / n));
                ContactsFix.Log("Battle profile, cameras, main thread ms a frame: " + string.Join(" | ", cameras.Values.OrderByDescending(s => s.Total).Take(10).Select(s => s.Name + " " + Ms(s.Total / n) + " in " + (s.Count / n).ToString("F2", CultureInfo.InvariantCulture))));
                var used = methods.Values.Where(s => s.Count != 0).ToArray();
                ContactsFix.Log("Battle profile, by mod, own ms a frame: " + string.Join(" | ", used.GroupBy(s => s.Owner).Select(g => new { g.Key, Self = g.Sum(s => s.Self), Calls = g.Sum(s => s.Count) })
                    .OrderByDescending(g => g.Self).Take(30).Select(g => g.Key + " " + Ms(g.Self / n) + " in " + (g.Calls / n).ToString("F0") + " calls")));
                foreach (var part in used.OrderByDescending(s => s.Self).Take(60).Select((s, i) => new { s, i }).GroupBy(p => p.i / 20))
                    ContactsFix.Log("Battle profile, methods " + (part.Key * 20 + 1) + "+, own ms a frame (with what they call; calls a frame; longest): " + string.Join(" | ", part.Select(p =>
                        p.s.Name + (p.s.Owner == "Sea Power" ? "" : " [" + p.s.Owner + "]") + " " + Ms(p.s.Self / n) + " (" + Ms(p.s.Total / n) + "; " + (p.s.Count / n).ToString("F1", CultureInfo.InvariantCulture) + "; " + Ms(p.s.Maximum) + ")")));
                foreach (var sample in methods.Values) sample.Clear();
                foreach (var sample in cameras.Values) sample.Clear();
                if (phaseNames != null) { Array.Clear(phaseTicks, 0, phaseTicks.Length); Array.Clear(phaseMaximum, 0, phaseMaximum.Length); }
                frames = 0;
                if (heapRequested && !heapDone) { heapDone = true; HeapCount.Run(); }
            }
            catch (Exception e) { active = false; ContactsFix.Log("Battle profile stopped: " + e); }
        }
        internal static void End() { depth = 0; frames = 0; cameras.Clear(); cameraStart.Clear(); foreach (var sample in methods.Values) sample.Clear(); }
    }

    // What the managed memory holds, by the static field or live component that
    // leads to it and by type. Walks breadth first, so large arrays and wide
    // tables are met early; it stops at its limits and says so.
    internal sealed class HeapCount
    {
        internal sealed class Identity : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) { return ReferenceEquals(a, b); }
            int IEqualityComparer<object>.GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
        }
        internal sealed class Tally { internal long Bytes, Count; internal bool Cut; }
        internal sealed class Shape { internal long Bytes; internal FieldInfo[] References; }

        internal readonly Dictionary<Type, Tally> ByType = new Dictionary<Type, Tally>();
        internal readonly Dictionary<string, Tally> ByRoot = new Dictionary<string, Tally>();
        readonly HashSet<object> seen = new HashSet<object>(new Identity());
        readonly Dictionary<Type, Shape> shapes = new Dictionary<Type, Shape>();
        readonly int perRoot, all;
        readonly double seconds;
        readonly Stopwatch watch = Stopwatch.StartNew();
        internal HeapCount(int perRoot, int all, double seconds) { this.perRoot = perRoot; this.all = all; this.seconds = seconds; }
        internal int Seen { get { return seen.Count; } }
        internal bool Full { get { return seen.Count >= all || watch.Elapsed.TotalSeconds > seconds; } }

        internal static void Run()
        {
            long used = GC.GetTotalMemory(false);
            var count = new HeapCount(600000, 14000000, 150);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (assembly.IsDynamic || name.StartsWith("Unity", StringComparison.Ordinal) || name.StartsWith("Mono", StringComparison.Ordinal) || name.StartsWith("System", StringComparison.Ordinal) || name == "mscorlib" || name == "netstandard") continue;
                Type[] types;
                try { types = assembly.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types; } catch { continue; }
                foreach (var type in types)
                {
                    if (type == null || type.ContainsGenericParameters || type.IsEnum) continue;
                    foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (field.IsLiteral || field.FieldType.IsPrimitive || field.FieldType == typeof(string) || field.FieldType.IsPointer || field.IsDefined(typeof(ThreadStaticAttribute), false)) continue;
                        try { count.Walk(name + ": " + type.FullName + "." + field.Name, field.GetValue(null)); } catch { }
                    }
                }
            }
            foreach (var component in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                if (component is object) try { count.Walk("components " + component.GetType().FullName, component); } catch { }
            ContactsFix.Log("Memory count: " + count.Seen + " objects, " + Mb(count.ByType.Values.Sum(t => t.Bytes)) + " MB met of " + Mb(used) + " MB in use, in " + (int)count.watch.Elapsed.TotalSeconds + " s" + (count.Full ? "; stopped at its limit, so what it met last is too small here." : "."));
            foreach (var part in Top(count.ByRoot.Select(p => new KeyValuePair<string, Tally>(p.Key, p.Value)), 60)) ContactsFix.Log("Memory count by holder: " + part);
            foreach (var part in Top(count.ByType.Select(p => new KeyValuePair<string, Tally>(p.Key.FullName ?? p.Key.Name, p.Value)), 40)) ContactsFix.Log("Memory count by type: " + part);
        }
        static string Mb(long bytes) { return (bytes / 1048576.0).ToString("F1", CultureInfo.InvariantCulture); }
        static IEnumerable<string> Top(IEnumerable<KeyValuePair<string, Tally>> rows, int take)
        {
            return rows.OrderByDescending(p => p.Value.Bytes).Take(take).Select((p, i) => new { p, i }).GroupBy(x => x.i / 20).Select(g => string.Join(" | ", g.Select(x =>
                (x.p.Key.Length > 150 ? x.p.Key.Substring(0, 150) : x.p.Key) + " " + Mb(x.p.Value.Bytes) + " MB in " + x.p.Value.Count + (x.p.Value.Cut ? " (cut short)" : "")))).ToArray();
        }
        internal void Walk(string root, object start)
        {
            if (start == null || Full) return;
            if (!ByRoot.TryGetValue(root, out var tally)) ByRoot.Add(root, tally = new Tally());
            if (tally.Cut) return;
            var queue = new Queue<object>();
            Meet(start, queue);
            while (queue.Count != 0)
            {
                if (tally.Count >= perRoot || Full) { tally.Cut = true; return; }
                object item = queue.Dequeue();
                var type = item.GetType();
                long bytes = Size(item, type, queue);
                tally.Bytes += bytes; tally.Count++;
                if (!ByType.TryGetValue(type, out var kind)) ByType.Add(type, kind = new Tally());
                kind.Bytes += bytes; kind.Count++;
            }
        }
        void Meet(object item, Queue<object> queue)
        {
            if (item == null || item is Type || item is MemberInfo || item is Assembly || item is Module || item is Thread || item is Pointer) return;
            if (seen.Add(item)) queue.Enqueue(item);
        }
        long Size(object item, Type type, Queue<object> queue)
        {
            var text = item as string;
            if (text != null) return 22 + 2L * text.Length;
            var array = item as Array;
            if (array != null)
            {
                var element = type.GetElementType();
                if (!element.IsValueType)
                {
                    foreach (var value in array) Meet(value, queue);
                    return 32 + 8L * array.LongLength;
                }
                var inner = ShapeOf(element);
                if (inner.References.Length != 0)
                    foreach (var value in array) Fields(value, inner, queue);
                return 32 + inner.Bytes * array.LongLength;
            }
            var shape = ShapeOf(type);
            Fields(item, shape, queue);
            return 16 + shape.Bytes;
        }
        void Fields(object item, Shape shape, Queue<object> queue)
        {
            foreach (var field in shape.References)
            {
                object value = field.GetValue(item);
                if (value == null) continue;
                if (field.FieldType.IsValueType) Fields(value, ShapeOf(field.FieldType), queue);
                else Meet(value, queue);
            }
        }
        internal Shape ShapeOf(Type type)
        {
            if (shapes.TryGetValue(type, out var shape)) return shape;
            shapes.Add(type, shape = new Shape { References = new FieldInfo[0] });
            if (type.IsPrimitive || type.IsEnum || type.IsPointer)
            {
                var basic = type.IsEnum ? Enum.GetUnderlyingType(type) : type;
                shape.Bytes = basic == typeof(byte) || basic == typeof(sbyte) || basic == typeof(bool) ? 1 : basic == typeof(short) || basic == typeof(ushort) || basic == typeof(char) ? 2 :
                    basic == typeof(int) || basic == typeof(uint) || basic == typeof(float) ? 4 : 8;
                return shape;
            }
            var references = new List<FieldInfo>();
            for (var at = type; at != null && at != typeof(object) && at != typeof(ValueType); at = at.BaseType)
                foreach (var field in at.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.FieldType.IsPointer) { shape.Bytes += 8; continue; }
                    if (!field.FieldType.IsValueType) { shape.Bytes += 8; references.Add(field); continue; }
                    var inner = ShapeOf(field.FieldType);
                    shape.Bytes += inner.Bytes;
                    if (inner.References.Length != 0) references.Add(field);
                }
            shape.References = references.ToArray();
            return shape;
        }
    }
}
