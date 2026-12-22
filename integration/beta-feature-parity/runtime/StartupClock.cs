using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace Sest.RuntimeFixes;

// 1.13: one Player.log line with how long SEST Runtime Fixes took to start and
// where the time went, for load-time work on the PC without a profiler.
// Every feature already logs one line when it is in (or why not), so the
// clock notes the time each log line is written while the plugin starts and
// charges the gap before it to that line: "1.92 s before 'coordinated strike
// ...'" is the work that ended with that line. Nothing is added to any
// feature; off again once the start is done.
internal static class StartupClock
{
	private static readonly object Gate = new object();

	private static Stopwatch watch;

	private static long last;

	private static List<KeyValuePair<long, string>> steps;

	internal static void Begin()
	{
		lock (Gate)
		{
			watch = Stopwatch.StartNew();
			last = 0;
			steps = new List<KeyValuePair<long, string>>();
		}
	}

	internal static void Mark(string message)
	{
		lock (Gate)
		{
			if (watch == null)
			{
				return;
			}
			long now = watch.ElapsedMilliseconds;
			steps.Add(new KeyValuePair<long, string>(now - last, message));
			last = now;
		}
	}

	// 3.x (20 Dec 2026): a point inside a feature's start that logs nothing,
	// so the summary can charge a long start to the part that took it
	// ("2.11 s before 'Coordinated Strike refinements attached'" said only
	// which feature). Outside the start it does nothing. Labels avoid ':', ';'
	// and '(' early on, which the summary cuts at.
	internal static void Step(string label)
	{
		Mark(label);
	}

	// The summary line, or null when Begin was not called. Stops the clock.
	internal static string End()
	{
		List<KeyValuePair<long, string>> taken;
		long total;
		lock (Gate)
		{
			if (watch == null)
			{
				return null;
			}
			total = watch.ElapsedMilliseconds;
			taken = steps;
			taken.Add(new KeyValuePair<long, string>(total - last, "the end of the start"));
			watch = null;
			steps = null;
		}
		return Summary(total, taken, 6);
	}

	internal static string Summary(long totalMs, IEnumerable<KeyValuePair<long, string>> steps, int top)
	{
		var longest = steps.Where(s => s.Key >= 50).OrderByDescending(s => s.Key).Take(top)
			.Select(s => Seconds(s.Key) + " before '" + Label(s.Value) + "'").ToList();
		return "start took " + Seconds(totalMs) + (longest.Count > 0 ? ("; longest: " + string.Join(", ", longest)) : string.Empty);
	}

	private static string Seconds(long ms)
	{
		return (ms / 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " s";
	}

	private static string Label(string message)
	{
		string text = (message ?? string.Empty).Replace('\'', '"');
		int stop = text.IndexOfAny(new[] { ':', ';', '(' });
		if (stop > 12)
		{
			text = text.Substring(0, stop);
		}
		return text.Length > 60 ? (text.Substring(0, 57) + "...") : text.TrimEnd();
	}
}
