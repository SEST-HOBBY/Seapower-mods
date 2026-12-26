using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using SeaPower;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// 1.19, default on (owner, 25 Dec 2026: "there will be airfields that do
// contain aircraft that don't show up in task force Planning menu ... you
// can't set their stores and ready them up"). AirfieldPreparation=0 in
// [Runtime] leaves the planning screen as the game makes it.
//
// The game's Prepare Airbase window lists the aircraft the player bought and
// gave to no ship, for one airfield of the mission; the aircraft a mission
// gives an airfield itself are never in it, though the player flies them once
// in the mission. The game does have a window for several airfields with
// aircraft of their own: Land-Based Air Operations, behind the Air Ops button
// of the mission card, for campaigns with an airbases file (none of MNO's).
// Here that window opens for every player airfield whose aircraft come from
// the mission: loadout, number and squadron per flight, readied on the ground.
// What the player sets goes where the game keeps such plans (the campaign
// state, one section per mission and airfield) and into the mission as
// FlightDeck_ReadyUpTask lines, which the game's mission loader reads for any
// flight deck. The mission's own preparation slots hold for each airfield
// (without any: 4 flights ready, 2 half way).
//
// Left as the game does it: when the player owns aircraft assigned to no ship,
// the game puts those on the mission's staging airfield in place of its own,
// and its own window prepares them; a campaign with an airbases file. With
// nothing set by the player the mission starts exactly as before.
//
// The rules are AirfieldPreparationRules.cs. Binding is checked first (Bind);
// on a mismatch nothing is patched, with one log line. A later fault turns the
// feature off for the session.
internal static class AirfieldPreparation
{
	private const string HarmonyId = "io.github.sest-hobby.airfield-preparation";

	private const string StoppedText = "airfield preparation stopped; the planning screen is the game's own from here";

	private static bool active;

	// The airfields of the mission selected on the campaign map that MNO's
	// window prepares, by their section in the mission.
	private static readonly List<LinearCampaignAirfieldAssessmentDefinition> shown = new List<LinearCampaignAirfieldAssessmentDefinition>();

	// While the game only asks whether there is anything to prepare, no copy
	// of the mission is made.
	private static bool asking;

	private static int launching;

	// The game's code this uses. Most of it is internal, so it is reached by name.
	private static Type mapType, windowType, storeType, rulesType;

	private static FieldInfo selectedMission, missionIndex, landAirbase, windowBase, windowRules, windowBudget, openPreviewCommand;

	private static PropertyInfo landSection, landSummary, isUnlocked, isComplete, isAttemptUsed, rulesAvailable, rulesReady, rulesTotal, unitIsAirbase, unitKey, windowLoadouts;

	private static ConstructorInfo newRules;

	private static MethodInfo openCampaignIni, openAuthored, existingState, taskForceSnapshot, deploymentSnapshot, reservations, generationType, configuredAirbase, stagingAirbase, airbaseName,
		spawnFails, readRules, openWindow, refreshStatuses, notifySlots, text, notifyMap, readPlan, clampPlan, clampCargo, transportCapacity, loadoutAvailable, clearTasks, writeTask, halfWay, addCost, notifyWindow;

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("airfield preparation off (AirfieldPreparation=0): an airfield's own aircraft are not in the planning screen");
			return;
		}
		try
		{
			Bind(game);
			Type owner = typeof(AirfieldPreparation);
			foreach (var hook in Targets(game)) Api.Hooks(hook.target, owner, hook.before, hook.after, HarmonyId, hook.last);
			active = true;
			Api.Log("airfield preparation on: Air Ops on a campaign mission's card prepares the aircraft of the player's airfields");
		}
		catch (Exception error)
		{
			active = false;
			Api.LogFailure("airfield preparation not installed; the planning screen is the game's own", error);
		}
	}

	internal static (MethodInfo target, string before, string after, string last)[] Targets(Assembly game)
	{
		Type generator = Api.Type(game, "SeapowerUI.ViewModels.LinearCampaignTaskForceMissionGenerator");
		Type mission = Api.Type(game, "SeaPower.LinearCampaignMission");
		Type text = typeof(string), texts = text.MakeByRefType(), ini = typeof(IniHandler);
		return new (MethodInfo, string, string, string)[]
		{
			(Api.Method(mapType, "RefreshAirfieldAssessments", typeof(void)), "BeforeAsking", "AfterAsking", "EndAsking"),
			(Api.Method(mapType, "TryResolveCampaignAirbasePrep", typeof(bool), ini.MakeByRefType(), typeof(List<KeyValuePair<LinearCampaignAirfieldAssessmentDefinition, string>>).MakeByRefType()), null, "AfterResolve", null),
			(Api.Method(mapType, "OpenSelectedMissionAirbasePrep", typeof(void), text, text), "BeforeOpen", null, null),
			(Api.Method(mapType, "CanOpenPreviewAirbasePrep", typeof(bool), typeof(object)), null, "AfterCanOpen", null),
			(Api.Method(windowType, "LoadCampaignAirbase", typeof(void), mission, ini, text, typeof(LinearCampaignAirfieldAssessmentDefinition)), null, "AfterLoad", null),
			(Api.Method(windowType, "RefreshCampaignAirbaseAmmunition", typeof(void)), null, "AfterAmmunition", null),
			(Api.Method(windowType, "RefreshLoadouts", typeof(void)), null, "AfterLoadouts", null),
			(Api.Method(windowType, "Save", typeof(void)), null, "AfterSave", null),
			(Api.Method(typeof(LinearCampaignAirbaseRuntime), "Prepare", typeof(bool), ini, ini, ini, texts, texts, typeof(int), typeof(bool), typeof(bool)), null, "AfterPrepare", null),
			(Api.Method(generator, "TryPrepareAuthoredMissionLaunchCopy", typeof(bool), text, mission, ini, texts, texts, texts), "BeforeAuthoredLaunch", null, "EndAuthoredLaunch"),
			(Api.Method(generator, "RequiresJoinTaskForceLaunchCopy", typeof(bool), ini), null, "AfterNeedsCopy", null)
		};
	}

	internal static void Bind(Assembly game)
	{
		const string Models = "SeapowerUI.ViewModels.";
		mapType = typeof(LinearCampaignMapViewModel);
		windowType = typeof(LinearCampaignTaskForceAirbasePrepViewModel);
		storeType = Api.Type(game, Models + "LinearCampaignTaskForceAirbasePrepStore");
		rulesType = Api.Type(game, Models + "LinearCampaignTaskForceAirbasePrepRules");
		Type generator = Api.Type(game, Models + "LinearCampaignTaskForceMissionGenerator");
		Type mission = Api.Type(game, "SeaPower.LinearCampaignMission");
		Type staging = Api.Type(game, Models + "LinearCampaignTaskForceAirbaseStagingInfo");
		Type snapshot = typeof(LinearCampaignTaskForceSnapshot), ini = typeof(IniHandler), record = typeof(LinearCampaignTaskForceAirbasePrepRecord), s = typeof(string), i = typeof(int);
		Type records = typeof(IReadOnlyList<LinearCampaignTaskForceAirbasePrepRecord>), anyRecords = typeof(IEnumerable<LinearCampaignTaskForceAirbasePrepRecord>);
		Type map = typeof(LinearCampaignMapTaskForceUnit);

		selectedMission = Field(mapType, "_selectedMission", null);
		landAirbase = Field(mapType, "_landAirbase", staging);
		openPreviewCommand = Field(mapType, "_openPreviewAirbasePrepCommand", null);
		missionIndex = Field(mission, "_index", i);
		windowBase = Field(windowType, "_campaignPreparationBase", typeof(CampaignAirbaseDefinition));
		windowRules = Field(windowType, "_prepRules", rulesType);
		windowBudget = Field(windowType, "_preparationAmmoBudget", typeof(Dictionary<string, double>));
		windowLoadouts = Property(windowType, "DisplayedLoadouts", typeof(ObservableCollection<LinearCampaignTaskForceAirbasePrepLoadout>));
		if (windowLoadouts.GetSetMethod(true) == null) throw new MissingMethodException(windowType.FullName, "set_DisplayedLoadouts");
		notifyWindow = Api.Method(windowType, "NotifyPropertyChanged", typeof(void), s);
		addCost = Api.Method(Api.Type(game, Models + "CampaignAirbaseAmmunitionPreview"), "Add", typeof(void), typeof(Dictionary<string, double>), s, s, i);
		Api.Method(typeof(FlightDeck), "LoadFlightDeckMagazine", typeof(void), ini, s);
		landSection = Property(staging, "SectionName", s);
		landSummary = Property(mapType, "LandPreparationSummary", s);
		if (landSummary.GetSetMethod(true) == null) throw new MissingMethodException(mapType.FullName, "set_LandPreparationSummary");
		isUnlocked = Property(mission, "IsUnlocked", typeof(bool));
		isComplete = Property(mission, "IsComplete", typeof(bool));
		isAttemptUsed = Property(mission, "IsAttemptUsed", typeof(bool));
		rulesAvailable = Property(rulesType, "Available", typeof(bool));
		rulesReady = Property(rulesType, "ReadySlots", i);
		rulesTotal = Property(rulesType, "TotalSlots", i);
		unitIsAirbase = Property(map, "IsAirbase", typeof(bool));
		unitKey = Property(map, "DeploymentKey", s);
		newRules = rulesType.GetConstructor(Api.All, null, new[] { typeof(bool), i, i }, null) ?? throw new MissingMethodException(rulesType.FullName, ".ctor");

		openCampaignIni = Api.Method(Api.Type(game, Models + "LinearCampaignTaskForceModeRules"), "OpenCampaignIni", ini);
		openAuthored = Api.Method(generator, "OpenAuthoredMission", ini, mission);
		existingState = Api.Method(typeof(LinearCampaignAirfieldAssessmentDefinition), "ExistingState", ini);
		taskForceSnapshot = Api.Method(mapType, "GetSelectedMissionTaskForceSnapshot", snapshot);
		deploymentSnapshot = Api.Method(mapType, "GetSelectedMissionDeploymentSnapshot", snapshot, snapshot);
		reservations = Api.Method(generator, "GetAirTaskingReservations", typeof(IReadOnlyDictionary<string, int>), mission, snapshot);
		generationType = Api.Method(generator, "ReadMissionGenerationType", Api.Type(game, Models + "TaskForceMissionGenerationType"), ini, mission);
		configuredAirbase = Api.Method(generator, "ReadMissionAirbaseSection", s, ini, i);
		stagingAirbase = Api.Method(generator, "FindPlayerAirbaseOrAirfieldSection", s, ini, s, s);
		airbaseName = Api.Method(generator, "ResolveAirbaseDisplayName", s, ini, s);
		spawnFails = Api.Method(Api.Type(game, Models + "CampaignAirGroupPersistence"), "SpawnVariablesFail", typeof(bool), ini, ini, s);
		readRules = Api.Method(rulesType, "Read", rulesType, ini, i);
		openWindow = Api.Method(mapType, "OpenCampaignAirbasePrep", typeof(void), typeof(LinearCampaignAirfieldAssessmentDefinition));
		refreshStatuses = Api.Method(windowType, "RefreshReadyGroupPrepStatuses", typeof(void));
		notifySlots = Api.Method(windowType, "NotifyPrepSlotProperties", typeof(void));
		text = Api.Method(windowType, "L", s, s, s);
		notifyMap = Api.Method(mapType, "NotifyPropertyChanged", typeof(void), s);
		readPlan = Api.Method(storeType, "ReadCampaignAirbase", records, ini, i, s, ini, s);
		clampPlan = Api.Method(storeType, "ClampCampaignAirbase", records, anyRecords, typeof(IReadOnlyDictionary<string, int>));
		clampCargo = Api.Method(storeType, "ClampGroundCargo", records, anyRecords, s, typeof(Func<string, int>));
		transportCapacity = Api.Method(storeType, "TransportCapacity", i, s);
		loadoutAvailable = Api.Method(storeType, "IsReadyUpLoadoutAvailable", typeof(bool), s, s);
		clearTasks = Api.Method(storeType, "ClearMissionReadyUpTasks", typeof(void), ini, s);
		writeTask = Api.Method(storeType, "WriteRecord", typeof(void), ini, s, s, record);
		halfWay = Api.Method(storeType, "CalculateInProgressReadyUpSeconds", i, record);
		string section = (string)Api.Method(storeType, "CampaignAirbaseSection", s, i, s).Invoke(null, new object[] { 7, "x" });
		if (section != AirfieldPreparationRules.PlanPrefix(7) + "x") throw new MissingMemberException("CampaignAirbaseSection writes " + section);
	}

	private static FieldInfo Field(Type type, string name, Type of)
	{
		FieldInfo field = type.GetField(name, Api.All);
		if (field == null || (of != null && field.FieldType != of)) throw new MissingFieldException(type.FullName, name);
		return field;
	}

	private static PropertyInfo Property(Type type, string name, Type of)
	{
		PropertyInfo property = type.GetProperty(name, Api.All);
		if (property == null || property.PropertyType != of) throw new MissingMemberException(type.FullName, name);
		return property;
	}

	private static void Stop(Exception error)
	{
		active = false;
		asking = false;
		shown.Clear();
		Api.LogFailure(StoppedText, error);
	}

	// ----- which airfields -----

	private sealed class Host
	{
		internal string Section;
		internal List<KeyValuePair<string, int>> Aircraft;
	}

	private static List<Host> Hosts(IniHandler mission, IniHandler state)
	{
		var hosts = new List<Host>();
		var data = mission?.Data;
		if (data == null) return hosts;
		foreach (string section in AirfieldPreparationRules.PlayerLandUnits(data))
		{
			var unit = data[section];
			var aircraft = AirfieldPreparationRules.Aircraft(unit, AirfieldPreparationRules.HasOwnGroup(unit) ? null : UnitFileGroup(unit), IsAircraft);
			if (aircraft.Count > 0 && !(bool)spawnFails.Invoke(null, new object[] { mission, state, section })) hosts.Add(new Host { Section = section, Aircraft = aircraft });
		}
		return hosts;
	}

	private static SimpleObjectParameters Unit(string folder, string type)
	{
		var units = Singleton<UnitMetadataProvider>.Instance;
		units.Start();
		return units.UnitData != null && units.UnitData.TryGetValue((folder, type), out var found) ? found.Item2 : null;
	}

	private static bool IsAircraft(string type) => Unit("aircraft", type) != null;

	private static IEnumerable<KeyValuePair<string, int>> UnitFileGroup(Dictionary<string, string> unit)
	{
		unit.TryGetValue("VariantReference", out string variant);
		var variants = Unit("land_units", unit["Type"].Trim())?._variants;
		if (variants == null || !(variants.TryGetValue(string.IsNullOrWhiteSpace(variant) ? "Default" : variant.Trim(), out var info) || variants.TryGetValue("Default", out info)) || info.OnboardAircraftInfos == null)
			return Enumerable.Empty<KeyValuePair<string, int>>();
		// The same lines as in a mission: the aircraft's file, its squadron, the number.
		return info.OnboardAircraftInfos.Where(a => IsAircraft(a.AircraftIniName))
			.SelectMany(a => (AirfieldPreparationRules.Rows(a.AircraftSquadron + "," + a.Numbers.ToString(CultureInfo.InvariantCulture)) ?? new List<KeyValuePair<string, int>>())
				.Select(r => new KeyValuePair<string, int>(a.AircraftIniName + "|" + r.Key, r.Value)));
	}

	// The airfield the game fills with the player's own aircraft at launch, or
	// null when that does not happen in this mission.
	private static string FilledByGame(LinearCampaignMapViewModel map, object mission, IniHandler authored, IniHandler campaign, int index)
	{
		if (generationType.Invoke(null, new[] { campaign, mission }).ToString() == "Authored") return null;
		var force = (LinearCampaignTaskForceSnapshot)deploymentSnapshot.Invoke(map, new[] { taskForceSnapshot.Invoke(map, null) });
		int unassigned = force?.Items.Where(item => item != null && item.IsAirUnit).Sum(item => Math.Max(0, item.QuantityPurchased - (item.AircraftAssignments?.Values.Sum() ?? 0))) ?? 0;
		if (unassigned <= 0 || !AirfieldPreparationRules.GameFillsStagingAirfield(unassigned, (IReadOnlyDictionary<string, int>)reservations.Invoke(null, new[] { mission, force }))) return null;
		string player = authored.readValue("Mission", "PlayerTaskforce", "Taskforce1", performLogging: false).Trim();
		return (string)stagingAirbase.Invoke(null, new object[] { authored, player, configuredAirbase.Invoke(null, new object[] { campaign, index }) });
	}

	// ----- the planning screen -----

	private static void BeforeAsking() => asking = active;

	private static void EndAsking() => asking = false;

	private static void AfterAsking(LinearCampaignMapViewModel __instance)
	{
		asking = false;
		if (!active) return;
		try { RefreshCard(__instance); }
		catch (Exception error) { Stop(error); }
	}

	private static void AfterResolve(LinearCampaignMapViewModel __instance, ref IniHandler preview, ref List<KeyValuePair<LinearCampaignAirfieldAssessmentDefinition, string>> hosts, ref bool __result)
	{
		if (!active) return;
		IniHandler copy = null;
		try
		{
			shown.Clear();
			object mission = selectedMission.GetValue(__instance);
			if (__result || mission == null || !missionIndex.DeclaringType.IsInstanceOfType(mission) || !(bool)isUnlocked.GetValue(mission) || (bool)isComplete.GetValue(mission) || (bool)isAttemptUsed.GetValue(mission)
				|| !__instance.IsTaskForceModeCampaign) return;
			int index = (int)missionIndex.GetValue(mission);
			var state = (IniHandler)existingState.Invoke(null, null);
			var campaign = (IniHandler)openCampaignIni.Invoke(null, null);
			var authored = (IniHandler)openAuthored.Invoke(null, new[] { mission });
			if (index < 1 || state == null || campaign == null || authored == null) return;
			var found = Hosts(authored, state);
			if (found.Count > 0)
			{
				string filled = FilledByGame(__instance, mission, authored, campaign, index);
				if (!string.IsNullOrEmpty(filled)) found.RemoveAll(h => h.Section.Equals(filled, StringComparison.OrdinalIgnoreCase));
			}
			if (found.Count == 0) return;
			// The name the game releases such copies by when the window closes.
			if (!asking) copy = Copy(authored, found, "campaign-airbase-prep-preview-" + Guid.NewGuid().ToString("N") + ".ini");
			var list = new List<KeyValuePair<LinearCampaignAirfieldAssessmentDefinition, string>>();
			foreach (Host host in found)
			{
				var definition = new LinearCampaignAirfieldAssessmentDefinition
				{
					Id = AirfieldPreparationRules.BaseId(host.Section),
					Name = (string)airbaseName.Invoke(null, new object[] { authored, host.Section }),
					CampaignBase = new CampaignAirbaseDefinition { Id = AirfieldPreparationRules.BaseId(host.Section) }
				};
				if (copy != null) AddStock(copy, authored, host.Section, definition.CampaignBase);
				shown.Add(definition);
				list.Add(new KeyValuePair<LinearCampaignAirfieldAssessmentDefinition, string>(definition, host.Section));
			}
			preview = copy;
			hosts = list;
			__result = true;
		}
		catch (Exception error) { Stop(error); }
	}

	// The mission in memory with a CampaignUnit line per aircraft, which is
	// where the game's window counts an airfield's aircraft.
	private static IniHandler Copy(IniHandler authored, List<Host> hosts, string name)
	{
		var copy = new IniHandler(name);
		var into = copy.Data;
		foreach (var section in authored.Data) into[section.Key] = new Dictionary<string, string>(section.Value, StringComparer.OrdinalIgnoreCase);
		foreach (Host host in hosts)
		{
			int n = 0;
			foreach (var row in host.Aircraft)
				for (int i = 0; i < row.Value; i++) copy.writeValue(host.Section, "CampaignUnit_" + (++n).ToString(CultureInfo.InvariantCulture), row.Key.Replace('|', ','));
			copy.writeValue(host.Section, "NumberOfCampaignUnits", n);
		}
		return copy;
	}

	private static LinearCampaignAirfieldAssessmentDefinition Shown(string section)
		=> string.IsNullOrEmpty(section) ? null : shown.FirstOrDefault(d => d.Id.Equals(AirfieldPreparationRules.BaseId(section), StringComparison.OrdinalIgnoreCase));

	private static string LandSection(LinearCampaignMapViewModel map) => landAirbase.GetValue(map) is object info ? (string)landSection.GetValue(info) : null;

	// The card's Prepare Airbase and an airfield clicked on the map open the
	// window with the airfield's aircraft, not the empty one.
	private static bool BeforeOpen(LinearCampaignMapViewModel __instance, string selectedAirbaseSection)
	{
		if (!active) return true;
		try
		{
			var definition = Shown(string.IsNullOrWhiteSpace(selectedAirbaseSection) ? LandSection(__instance) : selectedAirbaseSection);
			if (definition == null) return true;
			openWindow.Invoke(__instance, new object[] { definition });
			return false;
		}
		catch (Exception error)
		{
			Stop(error);
			return true;
		}
	}

	private static void AfterCanOpen(object parameter, ref bool __result)
	{
		if (!active || __result || !(parameter is LinearCampaignMapTaskForceUnit unit)) return;
		try { __result = (bool)unitIsAirbase.GetValue(unit) && Shown((string)unitKey.GetValue(unit)) != null; }
		catch (Exception error) { Stop(error); }
	}

	// The mission's slots, or MNO's usual ones; the game's window would let
	// every aircraft of the airfield start ready.
	private static object Slots(IniHandler campaign, int index)
	{
		object rules = readRules.Invoke(null, new object[] { campaign, index });
		return (bool)rulesAvailable.GetValue(rules) && (int)rulesTotal.GetValue(rules) > 0 ? rules
			: newRules.Invoke(new object[] { true, AirfieldPreparationRules.ReadySlots, AirfieldPreparationRules.HalfReadySlots });
	}

	private static void AfterLoad(LinearCampaignTaskForceAirbasePrepViewModel __instance, object mission, LinearCampaignAirfieldAssessmentDefinition definition)
	{
		if (!active || !AirfieldPreparationRules.IsOurs(definition?.Id)) return;
		try
		{
			windowRules.SetValue(__instance, Slots((IniHandler)openCampaignIni.Invoke(null, null), (int)missionIndex.GetValue(mission)));
			refreshStatuses.Invoke(__instance, null);
			notifySlots.Invoke(__instance, null);
		}
		catch (Exception error) { Stop(error); }
	}

	private static bool IsOurs(LinearCampaignTaskForceAirbasePrepViewModel window) => AirfieldPreparationRules.IsOurs((windowBase.GetValue(window) as CampaignAirbaseDefinition)?.Id);

	// The window refuses what the airfield's stock can't arm by itself; it is
	// given the stock the airfield will have in the mission. The loadouts it
	// can't arm once more are not offered either, as they show (0) in the
	// mission's Flight Deck window and the game drops such a flight.
	private static void AfterAmmunition(LinearCampaignTaskForceAirbasePrepViewModel __instance) => Offer(__instance, false);

	private static void AfterLoadouts(LinearCampaignTaskForceAirbasePrepViewModel __instance) => Offer(__instance, true);

	private static void Offer(LinearCampaignTaskForceAirbasePrepViewModel window, bool newAircraft)
	{
		if (!active) return;
		try
		{
			var type = window.SelectedAircraftType;
			if (type == null || type.Loadouts.Count == 0 || !IsOurs(window)) return;
			var budget = (Dictionary<string, double>)windowBudget.GetValue(window);
			var costs = new Dictionary<string, Dictionary<string, double>>();
			foreach (var loadout in type.Loadouts)
			{
				var cost = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
				addCost.Invoke(null, new object[] { cost, type.UnitType, loadout.Name, 1 });
				costs[loadout.Name] = cost;
			}
			var offered = type.Loadouts.Where(l => budget == null || AirfieldPreparationRules.CanArm(costs[l.Name], budget)).ToList();
			// With nothing left at all the list stays, and the window says why Ready is off.
			if (offered.Count == 0) offered = type.Loadouts.ToList();
			var selected = window.SelectedLoadout;
			bool changed = !offered.SequenceEqual(window.DisplayedLoadouts);
			if (newAircraft || !offered.Contains(selected))
			{
				Func<LinearCampaignTaskForceAirbasePrepLoadout, bool> armed = l => l != null && AirfieldPreparationRules.IsArmed(l.Name, costs[l.Name]);
				if (!offered.Contains(selected) || !armed(selected)) selected = offered.FirstOrDefault(armed) ?? (offered.Contains(selected) ? selected : offered[0]);
			}
			if (changed)
			{
				windowLoadouts.SetValue(window, new ObservableCollection<LinearCampaignTaskForceAirbasePrepLoadout>(offered));
				notifyWindow.Invoke(window, new object[] { "DisplayedLoadouts" });
			}
			window.SelectedLoadout = selected;
		}
		catch (Exception error) { Stop(error); }
	}

	// What the airfield has in store when the mission starts, found where the
	// game looks for it: the mission, the airfield's variant, its unit file, and
	// with none of them a stock made from its aircraft.
	private static void AddStock(IniHandler copy, IniHandler mission, string section, CampaignAirbaseDefinition definition)
	{
		var unit = mission.Data[section];
		var deck = (FlightDeck)FormatterServices.GetUninitializedObject(typeof(FlightDeck));
		deck._accountableAmmunition = new Dictionary<string, int>();
		deck._accountableAmmunitionCapacity = new Dictionary<string, int>();
		if (!mission.readValue(section, "FlightDeck_AutocalculateAmmo", defaultValue: false))
		{
			const string Capacity = "FlightDeck_AmmoCapacity";
			string type = unit["Type"].Trim();
			unit.TryGetValue("VariantReference", out string variant);
			variant = string.IsNullOrWhiteSpace(variant) ? "Default" : variant.Trim();
			if (unit.ContainsKey(Capacity)) deck.LoadFlightDeckMagazine(mission, section);
			else if (Utils.openIniFile("/land_units", "/" + type + "_variants.ini", logErrors: false) is IniHandler variants && variants.doesKeyExist(variant, Capacity)) deck.LoadFlightDeckMagazine(variants, variant);
			else if (Utils.openIniFile("/land_units", "/" + type + ".ini", logErrors: false) is IniHandler own) deck.LoadFlightDeckMagazine(own, "FlightDeck");
		}
		if (deck._ammoCapacity == 0f && deck._accountableAmmunitionCapacity.Count == 0)
		{
			// Aircraft the mission adds to the group come after the count.
			var group = unit.Where(line => !line.Key.Equals("AddAircraft", StringComparison.OrdinalIgnoreCase)).ToDictionary(line => line.Key, line => line.Value, StringComparer.OrdinalIgnoreCase);
			var made = AirfieldPreparationRules.StockFor(AirfieldPreparationRules.Aircraft(group, AirfieldPreparationRules.HasOwnGroup(group) ? null : UnitFileGroup(group), IsAircraft)
				.GroupBy(a => a.Key.Split('|')[0], StringComparer.OrdinalIgnoreCase)
				.Select(a => (a.Sum(x => x.Value), Utils.GetLoadouts(Utils.openIniFile("/aircraft", "/" + a.Key + ".ini", logErrors: false)).Values.Select(l => (l.Name, l._ammoPoints, (IDictionary<string, int>)l._accountableAmmunition)))));
			deck._currentAmmo = deck._ammoCapacity = made.points;
			deck._accountableAmmunition = deck._accountableAmmunitionCapacity = made.counted;
		}
		Action<string, double, double> add = (id, now, full) =>
		{
			definition.Ammo.Add(new CampaignAirbaseResource { Id = id, Initial = now, Capacity = full });
			copy.writeValue("CampaignAirbaseLaunch_" + definition.Id, "LaunchAmmo:" + id, now.ToString("R", CultureInfo.InvariantCulture));
		};
		add("AmmoPoints", deck._currentAmmo, deck._ammoCapacity);
		foreach (var row in deck._accountableAmmunition) add(row.Key, row.Value, deck._accountableAmmunitionCapacity[row.Key]);
	}

	private static void AfterSave(LinearCampaignTaskForceAirbasePrepViewModel __instance)
	{
		if (!active) return;
		try
		{
			var map = LinearCampaignMapViewModel.Instance;
			if (map != null && IsOurs(__instance)) RefreshCard(map);
		}
		catch (Exception error) { Stop(error); }
	}

	// "Ready flights: 2/4 · 50% prepared: 0/2" on the mission card, for the
	// airfield it names, and the airfields that can be clicked on the map.
	private static void RefreshCard(LinearCampaignMapViewModel map)
	{
		string section = LandSection(map);
		object mission = selectedMission.GetValue(map);
		if (Shown(section) is var definition && definition != null && mission != null && missionIndex.DeclaringType.IsInstanceOfType(mission))
		{
			int index = (int)missionIndex.GetValue(mission);
			object rules = Slots((IniHandler)openCampaignIni.Invoke(null, null), index);
			int flights = ((ICollection)readPlan.Invoke(null, new[] { existingState.Invoke(null, null), index, definition.Id, openAuthored.Invoke(null, new[] { mission }), section })).Count;
			int ready = (int)rulesReady.GetValue(rules), half = (int)rulesTotal.GetValue(rules) - ready;
			string format = (string)text.Invoke(null, new object[] { "LandPreparationSummary", "Ready flights: {0}/{1} · 50% prepared: {2}/{3}" });
			landSummary.SetValue(map, string.Format(CultureInfo.InvariantCulture, format, Math.Min(flights, ready), ready, Math.Min(Math.Max(0, flights - ready), half), half));
			notifyMap.Invoke(map, new object[] { "LandPreparationSummary" });
		}
		(openPreviewCommand.GetValue(map) as DelegateCommand)?.RaiseCanExecuteChanged();
	}

	// ----- the mission that starts -----

	// A mission the game starts from its own file has no copy to write the
	// flights into: with something set, it gets one, as a mission with units
	// that join the task force does.
	private static void BeforeAuthoredLaunch(object mission)
	{
		launching = 0;
		if (!active || mission == null) return;
		try { launching = (int)missionIndex.GetValue(mission); }
		catch (Exception error) { Stop(error); }
	}

	private static void EndAuthoredLaunch() => launching = 0;

	private static void AfterNeedsCopy(IniHandler missionIni, ref bool __result)
	{
		if (!active || __result || launching < 1) return;
		try
		{
			var state = (IniHandler)existingState.Invoke(null, null);
			if (state?.Data == null || missionIni?.Data == null) return;
			var planned = AirfieldPreparationRules.PlannedHosts(state.Data.Keys.ToList(), launching);
			__result = planned.Count > 0 && Hosts(missionIni, state).Any(h => planned.Contains(h.Section, StringComparer.OrdinalIgnoreCase));
		}
		catch (Exception error) { Stop(error); }
	}

	private static void AfterPrepare(IniHandler mission, IniHandler campaign, IniHandler state, int missionIndex, bool applyPreparation, bool preparationPreview, bool __result)
	{
		if (!active || !__result || !applyPreparation || preparationPreview || missionIndex < 1 || mission?.Data == null || state?.Data == null) return;
		try
		{
			var planned = AirfieldPreparationRules.PlannedHosts(state.Data.Keys.ToList(), missionIndex);
			if (planned.Count == 0) return;
			int ready = (int)rulesReady.GetValue(Slots(campaign, missionIndex));
			foreach (Host host in Hosts(mission, state))
			{
				// CampaignResetAirGroup: the player's own aircraft took this airfield over.
				if (!planned.Contains(host.Section, StringComparer.OrdinalIgnoreCase) || mission.readValue(host.Section, "CampaignResetAirGroup", defaultValue: false)) continue;
				WritePlan(mission, state, missionIndex, host, ready);
			}
		}
		catch (Exception error) { Stop(error); }
	}

	private static void WritePlan(IniHandler mission, IniHandler state, int index, Host host, int ready)
	{
		var plan = ((IEnumerable<LinearCampaignTaskForceAirbasePrepRecord>)readPlan.Invoke(null, new object[] { state, index, AirfieldPreparationRules.BaseId(host.Section), mission, host.Section }))
			.Where(r => (bool)loadoutAvailable.Invoke(null, new object[] { r.UnitType, r.LoadoutReference })).ToList();
		object there = clampPlan.Invoke(null, new object[] { plan, host.Aircraft.ToDictionary(a => a.Key, a => a.Value, StringComparer.OrdinalIgnoreCase) });
		Func<string, int> capacity = type => (int)transportCapacity.Invoke(null, new object[] { type });
		var flights = ((IEnumerable<LinearCampaignTaskForceAirbasePrepRecord>)clampCargo.Invoke(null, new[] { there, mission.readValue("GroundForces", host.Section, "", performLogging: false), capacity }))
			.Select((r, i) => r.WithCountAndDelay(r.Count, AirfieldPreparationRules.Delay(i, ready, r.MissionDefined, r.DelaySeconds, () => (int)halfWay.Invoke(null, new object[] { r })))).ToList();
		clearTasks.Invoke(null, new object[] { mission, host.Section });
		mission.writeValue(host.Section, "FlightDeck_SuppressDefaultASWPreparation", value: true);
		mission.writeValue(host.Section, "FlightDeck_ReadyUpTasks", flights.Count);
		for (int i = 0; i < flights.Count; i++) writeTask.Invoke(null, new object[] { mission, host.Section, "FlightDeck_ReadyUpTask" + (i + 1).ToString(CultureInfo.InvariantCulture), flights[i] });
		Api.Log("airfield preparation: " + flights.Count + " flight(s) readied at " + host.Section);
	}
}
