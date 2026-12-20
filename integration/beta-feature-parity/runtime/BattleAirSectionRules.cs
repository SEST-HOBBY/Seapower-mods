using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Sest.RuntimeFixes;

// A3 (compatibility review, 20 Dec 2026), the rules only; BattleAirSections.cs
// reads the game. Dynamic Campaign Mod 1.0.6 has no helicopter battle-unit
// kind: an Air force is written into [Taskforce<N>Aircraft<M>] sections, and
// the game spawns those through SceneCreator.initAircraft and
// Aircraft.setTelegraph, where a helicopter definition may fail
// in SpeedState.UpdateMachLimit. These rules find,
// in a written battle file, each unit whose definition's UnitType does not
// match its section: a Helicopter in an Aircraft section, or the reverse.
// They read text only and never change it.
internal static class BattleAirSectionRules
{
	private static readonly Regex Section = new Regex("^\\[(Taskforce\\d+|Neutral)(Aircraft|Helicopter)(\\d+)\\]", RegexOptions.CultureInvariant);

	private static readonly Regex AnySection = new Regex("^\\[", RegexOptions.CultureInvariant);

	internal sealed class Entry
	{
		internal string Section, Unit, Placed, Defined;

		internal int Line;

		public override string ToString()
		{
			return "[" + Section + "] Type=" + Unit + " (line " + Line + ") is UnitType=" + Defined + " in " + (Placed == "Aircraft" ? "an Aircraft" : "a Helicopter") + " section";
		}
	}

	// Each unit of an Aircraft or Helicopter section with its Type= (the first
	// one in the section, as the game reads keys), in file order.
	internal static List<Entry> Units(IEnumerable<string> lines)
	{
		var found = new List<Entry>();
		Entry current = null;
		int number = 0;
		foreach (string raw in lines ?? Array.Empty<string>())
		{
			number++;
			string line = (raw ?? string.Empty).Trim();
			if (AnySection.IsMatch(line))
			{
				Match m = Section.Match(line);
				current = m.Success ? new Entry { Section = line.Substring(1, line.IndexOf(']') - 1), Placed = m.Groups[2].Value, Line = number } : null;
				continue;
			}
			if (current == null || current.Unit != null)
			{
				continue;
			}
			int eq = line.IndexOf('=');
			if (eq > 0 && string.Equals(line.Substring(0, eq).Trim(), "Type", StringComparison.OrdinalIgnoreCase))
			{
				current.Unit = StripComment(line.Substring(eq + 1));
				current.Line = number;
				if (current.Unit.Length > 0)
				{
					found.Add(current);
				}
			}
		}
		return found;
	}

	// The placed units whose definition says the other kind. unitType gives
	// the definition's UnitType for a unit id, or null when it cannot tell;
	// those are counted in unresolved and never reported as a mismatch.
	internal static List<Entry> Mismatches(IEnumerable<string> lines, Func<string, string> unitType, out int checkedUnits, out int unresolved)
	{
		var bad = new List<Entry>();
		checkedUnits = 0;
		unresolved = 0;
		foreach (Entry e in Units(lines))
		{
			string defined = null;
			try
			{
				defined = unitType?.Invoke(e.Unit);
			}
			catch (Exception)
			{
				defined = null;
			}
			if (string.IsNullOrWhiteSpace(defined))
			{
				unresolved++;
				continue;
			}
			checkedUnits++;
			e.Defined = defined.Trim();
			bool helicopter = string.Equals(e.Defined, "Helicopter", StringComparison.OrdinalIgnoreCase);
			if (e.Placed == "Aircraft" ? helicopter : !helicopter)
			{
				bad.Add(e);
			}
		}
		return bad;
	}

	// The game cuts a value at "//" or "#" (IniHandler).
	internal static string StripComment(string value)
	{
		string text = value ?? string.Empty;
		int cut = text.Length;
		int slash = text.IndexOf("//", StringComparison.Ordinal);
		if (slash >= 0)
		{
			cut = slash;
		}
		int hash = text.IndexOf('#');
		if (hash >= 0 && hash < cut)
		{
			cut = hash;
		}
		return text.Substring(0, cut).Trim();
	}
}
