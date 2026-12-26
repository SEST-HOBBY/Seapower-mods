using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// An option, off unless the player turns it on: the B-21 Raider flies with its
// position lights and beacons dark (owner, 25 Dec 2026).
//
// The B-21 Raider mod (AlpineStatic, Workshop 3821992229) builds the lights as
// seven parts of the aircraft, and its lights add-on blinks them and draws a
// glow at each. IsVisible=False in a unit file is not enough, because the
// add-on turns the parts' renderers on again. With this option MNO switches
// the seven parts themselves off as the game finishes a B-21's model, and
// lists them where the game keeps parts a unit does not show, so its own
// damage display does not bring them back. The add-on draws no glow at a part
// that is switched off. It keeps running, and the landing lamps, the crew, the
// ejection and the formation spacing stay as they are.
//
// None of the author's files or code is changed, copied or held back. An
// aircraft without these parts is left alone. On a fault the lights are as the
// author made them, with one log line.
internal static class RaiderLights
{
	internal const string HarmonyId = "io.github.sest-hobby.raider-lights";

	private const string Retained = "the B-21 keeps the lights its author gave it";

	internal static readonly string[] Parts =
	{
		"B21_Port_position_light_upper", "B21_Port_position_light_lower",
		"B21_Starboard_position_light_upper", "B21_Starboard_position_light_lower",
		"B21_Tail_position_light", "B21_Dorsal_beacon", "B21_Ventral_beacon"
	};

	private static int failed, told;

	// Switches a part off. The tests, with no game running, put their own here.
	internal static Action<GameObject> SwitchOff = part => { if (part != null) part.SetActive(false); };

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled) return;
		try
		{
			MethodInfo load = Api.Method(Api.Type(game, "SeaPower.ObjectBaseLoader"), "AcquireModelHierarchy", typeof(bool),
				typeof(ObjectBaseParameters), typeof(IniHandler), typeof(string), typeof(string));
			Api.Postfix(load, typeof(RaiderLights), nameof(Loaded), HarmonyId);
			Api.Log("B-21 lights: position lights and beacons stay dark (B21LightsOff=1)");
		}
		catch (Exception error) { Fail(error); }
	}

	// After the game has built any unit's model, or copied it from its template.
	private static void Loaded(ObjectBaseParameters obp)
	{
		if (failed != 0) return;
		try
		{
			int dark = Darken(obp?._objectsDictionary, obp?._subModelsToHide);
			if (dark > 0 && Interlocked.Exchange(ref told, 1) == 0) Api.Log("B-21 lights: " + dark + " parts dark on the first B-21");
		}
		catch (Exception error) { Fail(error); }
	}

	internal static int Darken(Dictionary<string, GameObject> parts, ICollection<GameObject> hidden)
	{
		if (parts == null || hidden == null) return 0;
		int dark = 0;
		foreach (string name in Parts)
		{
			if (!parts.TryGetValue(name, out GameObject part) || ReferenceEquals(part, null)) continue;
			SwitchOff(part);
			if (!hidden.Any(known => ReferenceEquals(known, part))) hidden.Add(part);
			dark++;
		}
		return dark;
	}

	private static void Fail(Exception error)
	{
		if (Interlocked.Exchange(ref failed, 1) == 0) Api.LogFailure("B-21 lights option unavailable; " + Retained, error);
	}
}
