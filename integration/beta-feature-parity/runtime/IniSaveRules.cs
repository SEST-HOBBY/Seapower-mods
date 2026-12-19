using System;

namespace Sest.RuntimeFixes;

// The pure half of IniSaveFix (no game types, so the review tests run every
// case without Unity). See IniSaveFix.cs for what the player gets.
internal static class IniSaveRules
{
	// The game's IniHandler.saveFile rewrites a changed value with
	//     line.Replace(oldValue, newValue)
	// on the whole line, key included. A key that contains the old value's
	// text is rewritten with it: mission_status keeps one [MissionScore] key per
	// mission, so finishing "Southern Watch 05 - Weapons Free" with 605 after a
	// stored 0 writes
	//     Southern Watch 6055 - Weapons Free=605
	// and the Scenarios list then finds no score for the mission (High Score 0)
	// and never will, because the next save looks the real key up again and
	// misses it. Every key with a digit in it can be hit.
	//
	// This replaces only inside the value: the text after the line's first '='
	// (the game splits a line on '=' the same way, so key and value are what
	// the game read), first occurrence only, so a trailing comment that happens
	// to repeat the old value keeps it. Anything the game would not have
	// rewritten (no '=', an old value the value part does not contain) is
	// returned exactly as the game's own call would return it.
	internal static string ReplaceValue(string line, string oldValue, string newValue)
	{
		if (line == null || string.IsNullOrEmpty(oldValue))
		{
			// The game writes such a line unchanged before it reaches the call.
			return line;
		}
		newValue ??= string.Empty;
		int equals = line.IndexOf('=');
		if (equals < 0)
		{
			return line.Replace(oldValue, newValue);
		}
		int at = line.IndexOf(oldValue, equals + 1, StringComparison.Ordinal);
		if (at < 0)
		{
			// The game read the value from this line, so this does not happen
			// for a well-formed line; keep the game's own result if it does.
			return line.Replace(oldValue, newValue);
		}
		return line.Substring(0, at) + newValue + line.Substring(at + oldValue.Length);
	}

	// True when a line was rewritten the way the game's bug rewrites it: the key
	// changed. Used by the tests and the one log line per save that the fix
	// prevented.
	internal static bool KeyWouldChange(string line, string oldValue, string newValue)
	{
		if (line == null || string.IsNullOrEmpty(oldValue))
		{
			return false;
		}
		int equals = line.IndexOf('=');
		if (equals < 0)
		{
			return false;
		}
		string key = line.Substring(0, equals);
		return key.Replace(oldValue, newValue ?? string.Empty) != key;
	}
}
