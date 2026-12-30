using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;

// The battle profile's own rules: what its file may ask for, whose time a call
// is, and how much memory a holder leads to.
static class BattleProfileTests
{
    class Node { public Node Next; public byte[] Data; public string Text; public Pair[] Pairs; }
    struct Pair { public int Number; public Node Held; }
    static int failures;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what); if (!ok) failures++; }
    static void Outer() { Thread.Sleep(20); Inner(); }
    static void Inner() { Thread.Sleep(40); }

    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string path = Path.Combine(args[0], new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        return Run(Assembly.LoadFrom(args[1]));
    }
    static int Run(Assembly plugin)
    {
        const BindingFlags all = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var profile = plugin.GetType("Sest.UiFixes.BattleProfile", true);
        var read = profile.GetMethod("Read", all);
        var names = new List<string>();
        var call = new object[] { new[] { "1", "heap", "# note", " SeaPower.AI.OnFixedUpdate " }, names, false };
        Check((bool)read.Invoke(null, call) && (bool)call[2] && names.Count == 1 && names[0] == "SeaPower.AI.OnFixedUpdate", "a file that asks: heap count and one more method");
        Check(!(bool)read.Invoke(null, new object[] { new[] { "0" }, names, false }) && !(bool)read.Invoke(null, new object[] { new string[0], names, false }), "a file with 0 or nothing leaves it off");

        // Time: the inner call's time is the inner call's own.
        var sampleType = profile.GetNestedType("Sample", all);
        var methods = (System.Collections.IDictionary)profile.GetField("methods", all).GetValue(null);
        MethodInfo outer = typeof(BattleProfileTests).GetMethod("Outer", all), inner = typeof(BattleProfileTests).GetMethod("Inner", all);
        object a = Activator.CreateInstance(sampleType, true), b = Activator.CreateInstance(sampleType, true);
        methods.Add(outer, a); methods.Add(inner, b);
        profile.GetField("mainThread", all).SetValue(null, Thread.CurrentThread.ManagedThreadId);
        profile.GetField("active", all).SetValue(null, true);
        var begin = profile.GetMethod("Begin", all); var finish = profile.GetMethod("Finish", all);
        var first = new object[] { outer, 0 }; begin.Invoke(null, first); Thread.Sleep(20);
        var second = new object[] { inner, 0 }; begin.Invoke(null, second); Thread.Sleep(60); finish.Invoke(null, new[] { second[1] });
        finish.Invoke(null, new[] { first[1] });
        Func<object, string, long> get = (o, f) => (long)sampleType.GetField(f, all).GetValue(o);
        Check(get(a, "Total") >= get(b, "Total") && get(a, "Self") < get(b, "Self") && get(a, "Self") + get(b, "Self") == get(a, "Total"), "a method's own time leaves out what it calls");
        var stray = new object[] { typeof(object).GetMethod("ToString"), 0 }; begin.Invoke(null, stray);
        Check((int)stray[1] == -1, "a method that is not timed leaves no mark");

        // Memory.
        var heap = plugin.GetType("Sest.UiFixes.HeapCount", true);
        Func<int, int, object> make = (perRoot, total) => Activator.CreateInstance(heap, all, null, new object[] { perRoot, total, 60.0 }, null);
        var walk = heap.GetMethod("Walk", all);
        Func<object, string, object> tally = (count, root) => ((System.Collections.IDictionary)heap.GetField("ByRoot", all).GetValue(count))[root];
        Func<object, string, object> of = (t, f) => t.GetType().GetField(f, all).GetValue(t);
        var ring = new Node { Data = new byte[1000000], Text = "abc" }; ring.Next = new Node { Next = ring };
        ring.Pairs = new[] { new Pair { Held = new Node { Data = new byte[500000] } } };
        var counted = make(1000, 100000);
        walk.Invoke(counted, new object[] { "ring", ring });
        long bytes = (long)of(tally(counted, "ring"), "Bytes");
        Check(bytes > 1500000 && bytes < 1501000 && (long)of(tally(counted, "ring"), "Count") == 7, "a ring is counted once, with what an array of structs holds (" + bytes + ")");
        walk.Invoke(counted, new object[] { "again", ring });
        Check((long)of(tally(counted, "again"), "Count") == 0, "what one holder leads to is not counted for the next");
        Node chain = null; for (int i = 0; i < 5000; i++) chain = new Node { Next = chain };
        walk.Invoke(counted, new object[] { "chain", chain });
        Check((bool)of(tally(counted, "chain"), "Cut") && (long)of(tally(counted, "chain"), "Count") == 1000, "a long chain stops at the limit and says so");
        Console.WriteLine(failures == 0 ? "BattleProfileTests passed" : failures + " failed");
        return failures == 0 ? 0 : 1;
    }
}
