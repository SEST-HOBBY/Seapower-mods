using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using SeaPower;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// The mission editor's hangar lists (EditorHangarList in [Runtime], default
// on). A unit file can say HideIn=MissionEditor, and the game then leaves the
// unit out of the editor's unit lists. One list never asked: the aircraft that
// can be added to the hangar of an air base or a carrier. The game fills it
// with every aircraft the base can take (FlightDeck.GetSupportedAircraftTypes),
// so the F-47A Talon and the F/A-38A Specter, which MNO hides (owner, 27 Dec
// 2026: "the last trace of the other F-47, which still shows in the editor's
// air base hangar list"), and the aircraft other authors hide were still there.
// The beta's new aircraft picker asks (FlightDeckEditorViewModel.AircraftBrowser);
// the default version has the old menu only, and the beta still fills it.
//
// What this does: once the game has made a hangar's editor, the menu entries
// of hidden aircraft are taken out. The aircraft themselves stay in
// VehiclesOnBoard, which loads and saves a mission's air group, so a mission
// that has one aboard opens, shows it and keeps it, and its entry stays too.
// Battles and campaigns use another list and are not touched.
internal static class EditorHangarList
{
	private const string HarmonyId = "io.github.sest-hobby.editor-hangar-list";

	private const string Retained = "the mission editor's hangar lists show every aircraft, as the game makes them";

	private static int failed, told;

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("mission editor hangar lists off (EditorHangarList=0): aircraft hidden from the editor can be added to a hangar");
			return;
		}
		try
		{
			Api.Postfix(Target(game), typeof(EditorHangarList), nameof(Made), HarmonyId);
			Api.Log("mission editor hangar lists installed: aircraft hidden from the editor are not offered for a hangar");
		}
		catch (Exception error) { Fail(error); }
	}

	// The one constructor of a hangar's editor; it fills AddableVehicles.
	internal static ConstructorInfo Target(Assembly game)
	{
		Type editor = Api.Type(game, "SeapowerUI.ViewModels.FlightDeckEditorViewModel");
		ConstructorInfo[] made = editor.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (made.Length != 1) throw new MissingMethodException(editor.FullName, ".ctor (" + made.Length + " found)");
		return made[0];
	}

	// Postfix on the constructor.
	private static void Made(FlightDeckEditorViewModel __instance)
	{
		if (failed != 0) return;
		try
		{
			List<string> gone = LeaveOut(__instance.AddableVehicles, __instance.VehiclesOnBoard, __instance.CustomVehiclesOnBoard, Hidden);
			if (gone.Count > 0 && Interlocked.Exchange(ref told, 1) == 0)
				Api.Log("mission editor hangar list: not offered, hidden from the editor: " + string.Join(", ", gone));
		}
		catch (Exception error) { Fail(error); }
	}

	// The game adds one entry for each supported aircraft, in their order. An
	// entry goes when its aircraft is hidden and not aboard. Lists that do not
	// match entry for entry (another mod changed one) are left alone.
	internal static List<string> LeaveOut(IList<ContextMenuItem> entries, IList<VehicleTypeOnBoard> aircraft, ICollection<VehicleTypeOnBoard> aboard, Func<string, bool> hidden)
	{
		var gone = new List<string>();
		if (entries == null || aircraft == null || entries.Count != aircraft.Count) return gone;
		for (int i = 0; i < entries.Count; i++)
			if (!Equals(entries[i]?.Label, aircraft[i]?.DisplayName)) return gone;
		for (int i = entries.Count - 1; i >= 0; i--)
		{
			VehicleTypeOnBoard type = aircraft[i];
			if (type == null || type.Numbers > 0 || (aboard != null && aboard.Contains(type)) || !hidden(type._fileName)) continue;
			entries.RemoveAt(i);
			gone.Insert(0, type.DisplayName);
		}
		return gone;
	}

	// As the editor's own unit lists ask it (MissionEditorViewModel).
	private static bool Hidden(string aircraft)
	{
		HashSet<ObjectBase.HiddenIn> hidden = aircraft == null ? null : Unit(aircraft)?._hiddenIn;
		return hidden != null && hidden.Contains(ObjectBase.HiddenIn.MissionEditor);
	}

	// An aircraft in the game's unit library. The tests, with no game running,
	// put their own here.
	internal static Func<string, SimpleObjectParameters> Unit = aircraft =>
	{
		var units = Singleton<UnitMetadataProvider>.Instance?.UnitData;
		return units != null && units.TryGetValue(("aircraft", aircraft), out var unit) ? unit.Item2 : null;
	};

	private static void Fail(Exception error)
	{
		if (Interlocked.Exchange(ref failed, 1) == 0) Api.LogFailure("mission editor hangar lists not filtered; " + Retained, error);
	}
}
