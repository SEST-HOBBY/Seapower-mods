using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UIElement = Noesis.UIElement;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace Sest.RuntimeFixes;

// 1.10, default on (owner, 18 Dec 2026: "the ability to end the mission when
// choosing to ... a pop-up saying complete ... the actual mission not
// finishing after that ... end mission through the menu"; then "no change to
// win or lose. If time bound that's the end. If objective bound, then you
// could lose if destroying friendly or civilian"). MissionEndChoice=0 in
// [Runtime] keeps the game's own ending. Every mission: MNO's, the game's and
// other authors', Dynamic Campaign Mod battles included. The rules are
// MissionEndRules.cs.
//
// When a trigger would end the mission because its objectives are decided,
// the mission stays open: the end request is held, and the closing message
// is the game's own Outro message (objectives with their status, "Continue
// playing", "Exit mission"). The trigger's own message becomes that message
// when it closes the mission (it ends it, or gives the verdict and enables
// the trigger that does); otherwise MNO shows one. The player ends the
// mission with Exit mission, with the message again from the event log, or
// with End Mission in the pause menu (the game's Exit, renamed when the game
// shows English): each opens the game's own after-action report, which
// scores the mission as it is then and from which Back returns to it. The
// verdict stays as it was at the end point (a later Action_Victory is left
// out, with that trigger's message, and objectives already completed, failed
// or cancelled stay so), except that a friendly, neutral or civilian unit destroyed by the
// player's forces after it makes the mission a defeat. An end that comes from
// a time limit closes the mission as the game does, before or after the end
// point.
//
// Native path (0.9.3-261216, adc9a567): Trigger.TryActionTrigger sets
// MissionManager._endMissionTime when _endMission is set, then applies
// _victory to _missionStatus; MissionManager.OnUpdate calls ExitToMainMenu
// once that time passes, which opens MissionDebriefView with Back disabled.
// A prefix on TryActionTrigger takes _endMission (and, past the end point,
// _victory with the player message, and decided objectives from the
// objective lists) out for that one run, and the postfix and finalizer put them
// back, so the mission file, saves and the editor see the trigger unchanged.
// A prefix on RichMissionMessages.CreateMissionPopupModal turns the one
// closing message into an Outro message while that trigger runs. Binding is
// checked by reflection first; on any mismatch nothing is patched and the
// game ends missions as before, with one log line. Any fault later turns the
// feature off for the session, with the trigger's fields restored.
internal static class MissionEndChoice
{
	private const string HarmonyId = "io.github.sest-hobby.mission-end-choice";

	internal sealed class Held
	{
		internal Trigger Trigger;

		internal bool EndMission;

		internal bool VictoryHeld;

		internal (bool enabled, Taskforce taskforce) Victory;

		// The player message held with a later verdict.
		internal bool MessageHeld;

		internal string Message;

		// The objective lists as the mission has them, while this run sees
		// them without the objectives already decided.
		internal bool ObjectivesHeld;

		internal List<MissionManager.MissionObjective> Complete, Fail, Cancel;

		internal MissionEndRules.Plan Plan;

		// End triggers this trigger enables, and whether it fires on a time limit.
		internal List<Trigger> EnablesEnd;

		internal bool OnTime;

		internal bool Restored = true;
	}

	private static bool active;

	// This mission: the end point was reached; a closing message was shown;
	// the mission is open past an objective end point (friendly and civilian
	// losses watched), with the player's civilian and neutral kill tally then.
	private static bool endReached;

	private static bool closingShown;

	private static bool watching;

	private static float civilianTally;

	// Whether this mission's triggers were read once for a save made past
	// the end point.
	private static bool savedStateRead;

	// End triggers enabled in this mission, with whether the trigger that
	// enabled them fired on a time limit.
	private static readonly Dictionary<Trigger, bool> enabledOnTime = new Dictionary<Trigger, bool>();

	// Set while the trigger whose own message closes the mission runs.
	[ThreadStatic]
	private static Trigger converting;

	private static FieldInfo buttonKey, buttonSection;

	private static MethodInfo buttonContentSetter;

	internal static void Start(Assembly game, bool enabled)
	{
		if (!enabled)
		{
			Api.Log("mission end choice off (MissionEndChoice=0): missions end as the game ends them");
			return;
		}
		try
		{
			string missing = Bind(game);
			if (missing != null)
			{
				Api.Log("mission end choice not installed: " + missing + " not as reviewed; missions end as the game ends them");
				return;
			}
			Type trigger = Api.Type(game, "SeaPower.Trigger");
			Type manager = Api.Type(game, "SeaPower.MissionManager");
			Api.Hooks(Api.Method(trigger, "TryActionTrigger", typeof(bool)), typeof(MissionEndChoice), "BeforeTrigger", "AfterTrigger", HarmonyId, "FinishTrigger");
			Api.Hooks(PopupMethod(game), typeof(MissionEndChoice), "BeforePopup", null, HarmonyId);
			Api.Postfix(Api.Method(manager, "ResetData", typeof(void)), typeof(MissionEndChoice), "AfterReset", HarmonyId);
			Api.Postfix(Api.Method(manager, "OnUpdate", typeof(void)), typeof(MissionEndChoice), "AfterUpdate", HarmonyId);
			Api.Postfix(DestroyedMethod(game), typeof(MissionEndChoice), "AfterDestroyed", HarmonyId);
			Api.Postfix(Api.Method(Api.Type(game, "SeapowerUI.ViewModels.PauseMenuViewModel"), "InitialiseMissionPause", typeof(void)), typeof(MissionEndChoice), "AfterPauseMenu", HarmonyId);
			Type report = Api.Type(game, "SeapowerUI.ViewModels.MissionDebriefViewModel");
			Api.Hooks(report.GetConstructor(Type.EmptyTypes), typeof(MissionEndChoice), null, "AfterReport", HarmonyId);
			active = true;
			Api.Log("mission end choice on: an objective end keeps the mission open (Continue playing / Exit mission), the result stays, friendly or civilian kills after it lose the mission, a time limit still ends it; End Mission in the pause menu");
		}
		catch (Exception error)
		{
			active = false;
			Api.LogFailure("mission end choice not installed; missions end as the game ends them", error);
		}
	}

	private static MethodInfo PopupMethod(Assembly game)
	{
		Type messages = Api.Type(game, "SeaPower.RichMissionMessages");
		return Api.Method(messages, "CreateMissionPopupModal", Api.Type(game, "SeapowerUI.Modal"), Api.Type(game, "SeaPower.MissionPopupData"), Api.FindType("Noesis.UIElement"),
			typeof(bool), typeof(bool), typeof(DateTime?), typeof(IList<>).MakeGenericType(Api.Type(game, "SeapowerUI.RichMissionMessageObjectiveRow")));
	}

	private static MethodInfo DestroyedMethod(Assembly game)
	{
		return Api.Method(Api.Type(game, "SeaPower.ObjectBase"), "setDestroyedFlag", typeof(void), typeof(bool), Api.Type(game, "SeaPower.TacView+TCEvent"));
	}

	// Null when every member the feature uses is there with the expected
	// type; otherwise the first one that is not. Reflection only, so an older
	// or newer game never reaches the typed code below.
	internal static string Bind(Assembly game)
	{
		try
		{
			string[] names =
			{
				"SeaPower.Trigger", "SeaPower.Trigger+TriggerType", "SeaPower.Condition", "SeaPower.Taskforce", "SeaPower.MissionManager",
				"SeaPower.MissionManager+MissionStatus", "SeaPower.MissionPopupData", "SeaPower.MissionMessageRole", "SeaPower.MissionPopupStyle",
				"SeapowerUI.ViewModels.PauseMenuViewModel", "SeapowerUI.ViewModels.PauseMenuButton", "SeaPower.RichMissionMessages",
				"SeapowerUI.ViewModels.Alert", "SeapowerUI.Modal", "SeaPower.ObjectBase", "SeaPower.ObjectBaseInfo", "SeaPower.TacView+TCEvent",
				"SeaPower.RelationsState", "SeaPower.Globals", "SeaPower.MissionManager+MissionObjective",
				"SeapowerUI.ViewModels.MissionDebriefViewModel"
			};
			Dictionary<string, Type> types = new Dictionary<string, Type>();
			foreach (string name in names)
			{
				Type type = game.GetType(name, false);
				if (type == null)
				{
					return name;
				}
				types[name] = type;
			}
			Type trigger = types["SeaPower.Trigger"], condition = types["SeaPower.Condition"], taskforce = types["SeaPower.Taskforce"];
			Type manager = types["SeaPower.MissionManager"], status = types["SeaPower.MissionManager+MissionStatus"];
			Type data = types["SeaPower.MissionPopupData"], role = types["SeaPower.MissionMessageRole"], style = types["SeaPower.MissionPopupStyle"];
			Type pause = types["SeapowerUI.ViewModels.PauseMenuViewModel"], button = types["SeapowerUI.ViewModels.PauseMenuButton"];
			Type unit = types["SeaPower.ObjectBase"], info = types["SeaPower.ObjectBaseInfo"];
			Type conditions = typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(condition);
			Type objective = types["SeaPower.MissionManager+MissionObjective"];
			Type objectives = typeof(List<>).MakeGenericType(objective);
			string f = Field(trigger, "_endMission", typeof(bool)) ?? Field(trigger, "_completed", typeof(bool))
				?? Field(trigger, "_victory", typeof(ValueTuple<, >).MakeGenericType(typeof(bool), taskforce))
				?? Field(trigger, "_actionEnableTriggers", typeof(List<>).MakeGenericType(trigger))
				?? Field(condition, "_type", types["SeaPower.Trigger+TriggerType"]) ?? Field(condition, "_isNOTCondition", typeof(bool))
				?? Field(condition, "_conditionTime", typeof(double))
				?? Field(manager, "_missionStatus", status) ?? Field(manager, "_triggers", typeof(List<>).MakeGenericType(trigger))
				?? Field(taskforce, "_civKillScore", typeof(float)) ?? Field(taskforce, "_neutralMilitaryKillScore", typeof(float))
				?? Field(info, "_damageByTaskforce", typeof(Dictionary<, >).MakeGenericType(taskforce, typeof(float)))
				?? Field(button, "contentKey", typeof(string)) ?? Field(button, "contentSection", typeof(string))
				?? Field(trigger, "_objectivesToComplete", objectives) ?? Field(trigger, "_objectivesToFail", objectives) ?? Field(trigger, "_objectivesToCancel", objectives)
				?? Field(objective, "_isCompleted", typeof(bool)) ?? Field(objective, "_isFailed", typeof(bool)) ?? Field(objective, "_isCanceled", typeof(bool))
				?? Field(objective, "_completeOnMissionEnd", typeof(bool)) ?? Field(objective, "_failOnMissionEnd", typeof(bool))
				?? Field(objective, "_id", typeof(string)) ?? Field(objective, "_isMain", typeof(bool))
				?? Field(objective, "_completedScore", typeof(float)) ?? Field(objective, "_failedScore", typeof(float));
			if (f != null)
			{
				return f;
			}
			Type report = types["SeapowerUI.ViewModels.MissionDebriefViewModel"];
			if (report.GetConstructor(Type.EmptyTypes) == null || report.GetProperty("MissionObjectives", Api.All)?.PropertyType != objectives
				|| objective.GetProperty("Status", Api.All)?.PropertyType != typeof(int) || objective.GetProperty("Text", Api.All)?.PropertyType != typeof(string)
				|| objective.GetProperty("IsHidden", Api.All)?.PropertyType != typeof(bool) || objective.GetConstructor(Type.EmptyTypes) == null)
			{
				return "MissionDebriefViewModel.MissionObjectives / MissionObjective";
			}
			if (trigger.GetProperty("Conditions", Api.All)?.PropertyType != conditions || condition.GetProperty("Conditions", Api.All)?.PropertyType != conditions)
			{
				return "Trigger.Conditions / Condition.Conditions";
			}
			PropertyInfo disabled = trigger.GetProperty("Disabled", Api.All);
			if (disabled?.PropertyType != typeof(bool) || disabled.GetSetMethod(true) == null)
			{
				return "Trigger.Disabled";
			}
			PropertyInfo message = trigger.GetProperty("BlueSideMessageText", Api.All);
			if (message?.PropertyType != typeof(string) || message.GetSetMethod(true) == null)
			{
				return "Trigger.BlueSideMessageText";
			}
			if (trigger.GetMethod("TryActionTrigger", Api.All, null, Type.EmptyTypes, null)?.ReturnType != typeof(bool))
			{
				return "Trigger.TryActionTrigger()";
			}
			if (manager.GetMethod("ResetData", Api.All, null, Type.EmptyTypes, null) == null || manager.GetMethod("OnUpdate", Api.All, null, Type.EmptyTypes, null) == null)
			{
				return "MissionManager.ResetData() / OnUpdate()";
			}
			if (unit.GetProperty("Info", Api.All)?.PropertyType != info || unit.GetProperty("_taskforce", Api.All)?.PropertyType != taskforce
				|| unit.GetMethod("isUnit", Api.All, null, Type.EmptyTypes, null)?.ReturnType != typeof(bool))
			{
				return "ObjectBase.Info / _taskforce / isUnit()";
			}
			if (taskforce.GetMethod("RelationshipTo", Api.All, null, new[] { taskforce }, null)?.ReturnType != types["SeaPower.RelationsState"]
				|| taskforce.GetProperty("IsCivilian", Api.All)?.PropertyType != typeof(bool))
			{
				return "Taskforce.RelationshipTo / IsCivilian";
			}
			if (types["SeaPower.Globals"].GetField("_playerTaskforce", Api.All)?.FieldType != taskforce)
			{
				return "Globals._playerTaskforce";
			}
			if (pause.GetMethod("InitialiseMissionPause", Api.All, null, Type.EmptyTypes, null) == null || pause.GetProperty("PauseMenuButtons", Api.All)?.PropertyType != typeof(List<>).MakeGenericType(button))
			{
				return "PauseMenuViewModel.InitialiseMissionPause / PauseMenuButtons";
			}
			PropertyInfo content = button.GetProperty("ButtonContent", Api.All);
			if (content?.PropertyType != typeof(string) || content.GetSetMethod(true) == null)
			{
				return "PauseMenuButton.ButtonContent";
			}
			foreach (string p in new[] { "Header", "Body", "ButtonText" })
			{
				if (data.GetProperty(p, Api.All)?.PropertyType != typeof(string) || data.GetProperty(p, Api.All).GetSetMethod(true) == null)
				{
					return "MissionPopupData." + p;
				}
			}
			if (data.GetProperty("MessageRole", Api.All)?.PropertyType != role || data.GetProperty("PopupStyle", Api.All)?.PropertyType != style)
			{
				return "MissionPopupData.MessageRole / PopupStyle";
			}
			if (!Enum.IsDefined(role, "Outro") || !Enum.IsDefined(style, "Outro") || !Enum.IsDefined(style, "NavalMessage")
				|| !Enum.IsDefined(status, "Victory") || !Enum.IsDefined(status, "Defeat") || !Enum.IsDefined(status, "InProgress")
				|| !Enum.IsDefined(types["SeaPower.Trigger+TriggerType"], "Time") || !Enum.IsDefined(types["SeaPower.Trigger+TriggerType"], "JoinedCondition")
				|| !Enum.IsDefined(types["SeaPower.TacView+TCEvent"], "Destroyed") || !Enum.IsDefined(types["SeaPower.RelationsState"], "Friendly"))
			{
				return "the Outro message role, mission status, condition or relation values";
			}
			Type messages = types["SeaPower.RichMissionMessages"];
			if (messages.GetMethod("GetDefaultButtonText", Api.All, null, new[] { role }, null)?.ReturnType != typeof(string)
				|| messages.GetMethod("GetRuntimeMissionDateTime", Api.All, null, Type.EmptyTypes, null)?.ReturnType != typeof(DateTime))
			{
				return "RichMissionMessages.GetDefaultButtonText / GetRuntimeMissionDateTime";
			}
			if (types["SeapowerUI.ViewModels.Alert"].GetConstructor(new[] { types["SeapowerUI.Modal"], typeof(int) }) == null)
			{
				return "Alert(Modal, int)";
			}
			PopupMethod(game);
			DestroyedMethod(game);
			buttonKey = button.GetField("contentKey", Api.All);
			buttonSection = button.GetField("contentSection", Api.All);
			buttonContentSetter = content.GetSetMethod(true);
			return null;
		}
		catch (Exception error)
		{
			while (error is TargetInvocationException && error.InnerException != null)
			{
				error = error.InnerException;
			}
			return error.GetType().Name + ": " + error.Message;
		}
	}

	private static string Field(Type type, string name, Type expected)
	{
		FieldInfo field = type.GetField(name, Api.All);
		if (field == null || field.FieldType != expected || field.IsStatic)
		{
			return type.Name + "." + name;
		}
		return null;
	}

	private static void Fail(string where, Exception error)
	{
		active = false;
		converting = null;
		watching = false;
		Api.LogFailure("mission end choice turned off for this session (" + where + "); missions end as the game ends them", error);
	}

	// Not in the game's tool missions (test benches without a player mission).
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static bool Applies()
	{
		return active && !Globals._inToolMission;
	}

	// A trigger of this mission that reaches the end point has fired: in a
	// save made past the end point the mission is open past it. (A held
	// shared exit is re-armed, so the outcome trigger that enabled it is what
	// the save shows.)
	private static bool CompletedEndTrigger(Trigger current)
	{
		List<Trigger> triggers = Singleton<MissionManager>.Instance?._triggers;
		if (triggers != null)
		{
			foreach (Trigger t in triggers)
			{
				if (t != null && t != current && MissionEndRules.SavedPastEnd(t._completed, t._endMission, t._victory.enabled, EnablesEnd(t)))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static bool EnablesEnd(Trigger trigger)
	{
		if (trigger._actionEnableTriggers != null)
		{
			foreach (Trigger t in trigger._actionEnableTriggers)
			{
				if (t != null && t._endMission)
				{
					return true;
				}
			}
		}
		return false;
	}

	// Once per mission, a moment after it starts: a save made past the end
	// point opens past it again, its closing message already seen and
	// friendly and civilian losses watched.
	private static void ReadSavedState()
	{
		if (savedStateRead || GameTime.missionElapsedTime < 1.0)
		{
			return;
		}
		savedStateRead = true;
		if (!endReached && CompletedEndTrigger(null))
		{
			endReached = true;
			closingShown = true;
			watching = Singleton<MissionManager>.Instance._missionStatus != MissionManager.MissionStatus.Defeat;
			civilianTally = CivilianTally();
			Api.Log("mission end choice: this mission was saved past its end point (" + Status() + "); it stays open");
		}
	}

	// A Time condition of the trigger (or of a joined condition in it) is met
	// now: the trigger fires because a time limit has come.
	private static bool OnTime(IEnumerable<Condition> conditions, int depth = 0)
	{
		if (conditions == null || depth > 8)
		{
			return false;
		}
		foreach (Condition c in conditions)
		{
			if (c == null)
			{
				continue;
			}
			if (c._type == Trigger.TriggerType.Time && !c._isNOTCondition && GameTime.missionElapsedTime >= c._conditionTime)
			{
				return true;
			}
			if (c._type == Trigger.TriggerType.JoinedCondition && OnTime(c.Conditions, depth + 1))
			{
				return true;
			}
		}
		return false;
	}

	private static void BeforeTrigger(Trigger __instance, out Held __state)
	{
		__state = null;
		if (!active || __instance == null)
		{
			return;
		}
		try
		{
			if (Applies())
			{
				__state = PlanTrigger(__instance);
			}
		}
		catch (Exception error)
		{
			Fail("before a trigger", error);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static Held PlanTrigger(Trigger trigger)
	{
		bool onTime = OnTime(trigger.Conditions);
		List<Trigger> enablesEnd = null;
		if (trigger._actionEnableTriggers != null)
		{
			foreach (Trigger t in trigger._actionEnableTriggers)
			{
				if (t != null && t._endMission)
				{
					(enablesEnd ?? (enablesEnd = new List<Trigger>())).Add(t);
				}
			}
		}
		// An exit trigger follows the trigger that enabled it: MNO's shared
		// exit waits on "Time 10 s", which is no time limit.
		bool timeBound = trigger._endMission && enabledOnTime.TryGetValue(trigger, out bool enablerOnTime) ? enablerOnTime : onTime;
		MissionEndRules.Plan plan = MissionEndRules.Decide(trigger._endMission, trigger._victory.enabled, enablesEnd != null,
			!string.IsNullOrEmpty(trigger.BlueSideMessageText), endReached, timeBound);
		List<MissionManager.MissionObjective> complete = Undecided(trigger._objectivesToComplete), fail = Undecided(trigger._objectivesToFail),
			cancel = Undecided(trigger._objectivesToCancel);
		bool objectivesHeld = complete != trigger._objectivesToComplete || fail != trigger._objectivesToFail || cancel != trigger._objectivesToCancel;
		if (!plan.HoldEnd && !plan.KeepResult && !plan.ConvertMessage && !plan.ReachesEnd && enablesEnd == null && !objectivesHeld)
		{
			return null;
		}
		Held held = new Held { Trigger = trigger, Plan = plan, EndMission = trigger._endMission, Victory = trigger._victory, EnablesEnd = enablesEnd, OnTime = onTime, Restored = false };
		if (objectivesHeld)
		{
			held.ObjectivesHeld = true;
			held.Complete = trigger._objectivesToComplete;
			held.Fail = trigger._objectivesToFail;
			held.Cancel = trigger._objectivesToCancel;
			trigger._objectivesToComplete = complete;
			trigger._objectivesToFail = fail;
			trigger._objectivesToCancel = cancel;
		}
		if (plan.HoldEnd)
		{
			trigger._endMission = false;
		}
		if (plan.KeepResult)
		{
			held.VictoryHeld = true;
			trigger._victory = (false, trigger._victory.taskforce);
			held.MessageHeld = true;
			held.Message = trigger.BlueSideMessageText;
			trigger.BlueSideMessageText = null;
		}
		if (plan.ConvertMessage)
		{
			converting = trigger;
		}
		return held;
	}

	// The list itself past the end point when none of its objectives is
	// decided yet; otherwise a copy without the decided ones.
	private static List<MissionManager.MissionObjective> Undecided(List<MissionManager.MissionObjective> list)
	{
		if (!endReached || list == null || list.Count == 0)
		{
			return list;
		}
		List<MissionManager.MissionObjective> open = null;
		for (int i = 0; i < list.Count; i++)
		{
			MissionManager.MissionObjective o = list[i];
			bool frozen = o != null && MissionEndRules.FreezesObjective(endReached, o._isCompleted, o._isFailed, o._isCanceled);
			if (frozen && open == null)
			{
				open = new List<MissionManager.MissionObjective>(list.Count);
				for (int j = 0; j < i; j++)
				{
					open.Add(list[j]);
				}
			}
			else if (!frozen && open != null)
			{
				open.Add(o);
			}
		}
		return open ?? list;
	}

	private static void Restore(Held held)
	{
		if (held == null || held.Restored)
		{
			return;
		}
		held.Restored = true;
		held.Trigger._endMission = held.EndMission;
		if (held.VictoryHeld)
		{
			held.Trigger._victory = held.Victory;
		}
		if (held.MessageHeld)
		{
			held.Trigger.BlueSideMessageText = held.Message;
		}
		if (held.ObjectivesHeld)
		{
			held.Trigger._objectivesToComplete = held.Complete;
			held.Trigger._objectivesToFail = held.Fail;
			held.Trigger._objectivesToCancel = held.Cancel;
		}
		if (converting == held.Trigger)
		{
			converting = null;
		}
	}

	private static void AfterTrigger(Trigger __instance, bool __result, Held __state)
	{
		if (__state == null)
		{
			return;
		}
		try
		{
			Restore(__state);
			if (__result && active)
			{
				Fired(__instance, __state);
			}
		}
		catch (Exception error)
		{
			Fail("after a trigger", error);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Fired(Trigger trigger, Held held)
	{
		MissionEndRules.Plan plan = held.Plan;
		string name = trigger.Name ?? "?";
		if (held.EnablesEnd != null)
		{
			foreach (Trigger t in held.EnablesEnd)
			{
				enabledOnTime[t] = held.OnTime;
			}
		}
		if (plan.KeepResult)
		{
			Api.Log("mission end choice: trigger '" + name + "' would have set the result after the end point; kept " + Status() + ", its message left out");
		}
		if (held.ObjectivesHeld)
		{
			Api.Log("mission end choice: trigger '" + name + "' left the objectives already decided as they are");
		}
		if (plan.ReachesEnd && !endReached)
		{
			endReached = true;
			Api.Log("mission end choice: trigger '" + name + "' reached the mission's end point (" + Status() + ")"
				+ (plan.Watch ? "; the mission stays open" : "; on a time limit, the mission ends as the game ends it"));
		}
		else if (plan.HoldEnd)
		{
			Api.Log("mission end choice: trigger '" + name + "' asked again to end the mission; held");
		}
		if (MissionEndRules.RearmsExit(plan.HoldEnd, enabledOnTime.ContainsKey(trigger)))
		{
			trigger._completed = false;
			trigger.Disabled = true;
			Api.Log("mission end choice: trigger '" + name + "' waits again until a trigger enables it (a time limit then ends the mission)");
		}
		else if (held.EndMission)
		{
			Api.Log("mission end choice: trigger '" + name + "' ends the mission on a time limit (" + Status() + ")");
		}
		if (plan.Watch && !watching)
		{
			watching = true;
			civilianTally = CivilianTally();
		}
		if (MissionEndRules.ShowOwnMessage(plan.HoldEnd, closingShown))
		{
			ShowMessage(MissionEndRules.Header(CurrentOutcome()), MissionEndRules.OwnBody(CurrentOutcome()));
		}
	}

	// Finalizer: the trigger's fields are back even if the game threw.
	private static void FinishTrigger(Held __state)
	{
		try
		{
			Restore(__state);
		}
		catch (Exception error)
		{
			Fail("restoring a trigger", error);
		}
	}

	private static string Status()
	{
		MissionManager manager = Singleton<MissionManager>.Instance;
		return "result " + (manager == null ? "unknown" : manager._missionStatus.ToString());
	}

	private static MissionEndRules.Outcome CurrentOutcome()
	{
		MissionManager manager = Singleton<MissionManager>.Instance;
		if (manager == null)
		{
			return MissionEndRules.Outcome.Open;
		}
		switch (manager._missionStatus)
		{
		case MissionManager.MissionStatus.Victory:
			return MissionEndRules.Outcome.Victory;
		case MissionManager.MissionStatus.Defeat:
			return MissionEndRules.Outcome.Defeat;
		default:
			return MissionEndRules.Outcome.Open;
		}
	}

	// The game's tally of civilian and neutral units the player's own forces
	// destroyed, kept for every weapon path.
	private static float CivilianTally()
	{
		Taskforce player = Globals._playerTaskforce;
		return player == null ? 0f : player._civKillScore + player._neutralMilitaryKillScore;
	}

	private static void LoseMission(bool friendly, string name)
	{
		watching = false;
		MissionManager manager = Singleton<MissionManager>.Instance;
		if (manager == null)
		{
			return;
		}
		manager._missionStatus = MissionManager.MissionStatus.Defeat;
		Api.Log("mission end choice: " + (friendly ? "a friendly unit" : "a civilian or neutral unit") + (string.IsNullOrEmpty(name) ? "" : " (" + name + ")")
			+ " destroyed by the player's forces after the end point; the mission is now a defeat");
		ShowMessage(MissionEndRules.Header(MissionEndRules.Outcome.Defeat), MissionEndRules.LossBody(friendly, name));
	}

	private static void AfterUpdate()
	{
		if (!active)
		{
			return;
		}
		try
		{
			if (!savedStateRead)
			{
				ReadSavedState();
			}
			if (watching)
			{
				WatchCivilians();
			}
		}
		catch (Exception error)
		{
			Fail("watching civilian losses", error);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void WatchCivilians()
	{
		float now = CivilianTally();
		if (MissionEndRules.CivilianTallyRose(civilianTally, now))
		{
			civilianTally = now;
			MissionManager manager = Singleton<MissionManager>.Instance;
			if (MissionEndRules.LosesMission(watching, manager != null && manager._missionStatus == MissionManager.MissionStatus.Defeat, true, true))
			{
				LoseMission(friendly: false, null);
			}
		}
	}

	// A friendly unit (the player's side or a side friendly to it) destroyed
	// with the player's own forces doing the most damage to it, as the game
	// attributes damage (ObjectBaseInfo._damageByTaskforce).
	private static void AfterDestroyed(ObjectBase __instance, bool score, TacView.TCEvent eventType)
	{
		if (!watching || !active || !score || __instance == null)
		{
			return;
		}
		try
		{
			if (eventType == TacView.TCEvent.Destroyed)
			{
				Destroyed(__instance);
			}
		}
		catch (Exception error)
		{
			Fail("watching friendly losses", error);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Destroyed(ObjectBase unit)
	{
		Taskforce player = Globals._playerTaskforce;
		Taskforce own = unit._taskforce;
		if (player == null || own == null || own.IsCivilian || !unit.isUnit())
		{
			return;
		}
		bool friendly = own == player || player.RelationshipTo(own) == RelationsState.Friendly;
		Taskforce killer = null;
		float most = 0f;
		Dictionary<Taskforce, float> damage = unit.Info?._damageByTaskforce;
		if (damage != null)
		{
			foreach (KeyValuePair<Taskforce, float> d in damage)
			{
				if (d.Key != null && d.Value > most)
				{
					most = d.Value;
					killer = d.Key;
				}
			}
		}
		MissionManager manager = Singleton<MissionManager>.Instance;
		if (MissionEndRules.LosesMission(watching, manager != null && manager._missionStatus == MissionManager.MissionStatus.Defeat, friendly, killer == player))
		{
			string name = null;
			try
			{
				name = unit.DisplayNameFull;
			}
			catch
			{
			}
			LoseMission(friendly: true, name);
		}
	}

	// The mission's own closing message, as the game shows it from this
	// trigger: the game's Outro message (objectives with status, Continue
	// playing, Exit mission), in the Outro look unless it is a naval message,
	// with MNO's note after its own words.
	private static void BeforePopup(MissionPopupData messageData, UIElement context, bool pauseOnLoad)
	{
		Trigger trigger = converting;
		if (trigger == null || messageData == null || !active || !pauseOnLoad || context == null)
		{
			return;
		}
		try
		{
			Convert(trigger, messageData, context);
		}
		catch (Exception error)
		{
			Fail("closing message", error);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Convert(Trigger trigger, MissionPopupData messageData, UIElement context)
	{
		if ((object)context != (object)MainGameView.Instance)
		{
			return;
		}
		converting = null;
		closingShown = true;
		messageData.MessageRole = MissionMessageRole.Outro;
		if (messageData.PopupStyle != MissionPopupStyle.NavalMessage)
		{
			messageData.PopupStyle = MissionPopupStyle.Outro;
		}
		messageData.ButtonText = RichMissionMessages.GetDefaultButtonText(MissionMessageRole.Outro);
		messageData.Body = MissionEndRules.AppendNote(messageData.Body);
		Api.Log("mission end choice: trigger '" + (trigger.Name ?? "?") + "' closes the mission; its message shows Continue playing / Exit mission");
	}

	// MNO's own message in the game's Outro form, kept in the event log's
	// alerts as the game keeps a trigger's message.
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void ShowMessage(string header, string body)
	{
		closingShown = true;
		MainGameView view = MainGameView.Instance;
		MainGameViewModel model = Globals._mainGameViewModel;
		if (view == null || model == null)
		{
			Api.Log("mission end choice: no game view for the message; End Mission in the pause menu ends the mission");
			return;
		}
		MissionPopupData data = new MissionPopupData(header, body, RichMissionMessages.GetDefaultButtonText(MissionMessageRole.Outro), MissionPopupStyle.Outro,
			hasExplicitHeader: true, hasExplicitButton: true, messageRole: MissionMessageRole.Outro);
		Modal modal = RichMissionMessages.CreateMissionPopupModal(data, view, pauseOnLoad: true, stopTimeOnClose: true, RichMissionMessages.GetRuntimeMissionDateTime());
		WindowHostCommands.OpenWindowCommand.Execute(modal, view);
		model.EventLog?.Alerts.Insert(0, new Alert(modal));
		model.NotifyPropertyChanged("Alerts");
		Api.Log("mission end choice: message shown (" + header + ")");
	}

	private static void AfterReset()
	{
		endReached = false;
		closingShown = false;
		watching = false;
		civilianTally = 0f;
		savedStateRead = false;
		converting = null;
		enabledOnTime.Clear();
	}

	// The after-action report: an objective the end of the mission decides is
	// listed as decided. The report can be left again with Back, so the
	// mission's own objective stays open and the list gets a copy.
	private static void AfterReport(MissionDebriefViewModel __instance)
	{
		if (!active || __instance == null)
		{
			return;
		}
		try
		{
			SettleReport(__instance.MissionObjectives);
		}
		catch (Exception error)
		{
			Api.LogFailure("mission end choice: the report's objective list left as the game has it", error);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void SettleReport(List<MissionManager.MissionObjective> list)
	{
		for (int i = 0; list != null && i < list.Count; i++)
		{
			MissionManager.MissionObjective o = list[i];
			int decided = o == null ? 0 : MissionEndRules.ReportStatus(o.Status, o._failOnMissionEnd, o._completeOnMissionEnd);
			if (decided != 0)
			{
				list[i] = new MissionManager.MissionObjective
				{
					_id = o._id,
					Text = o.Text,
					_completedScore = o._completedScore,
					_failedScore = o._failedScore,
					_isMain = o._isMain,
					IsHidden = o.IsHidden,
					_completeOnMissionEnd = o._completeOnMissionEnd,
					_failOnMissionEnd = o._failOnMissionEnd,
					_isCompleted = decided > 0,
					_isFailed = decided < 0
				};
			}
		}
	}

	// The pause menu's Exit opens the after-action report; with the game in
	// English it reads End Mission. Not in the mission editor's test play,
	// where Exit returns to the editor.
	private static void AfterPauseMenu(PauseMenuViewModel __instance)
	{
		if (!active || __instance == null)
		{
			return;
		}
		try
		{
			if (Applies())
			{
				RenameExit(__instance);
			}
		}
		catch (Exception error)
		{
			Api.LogFailure("mission end choice: pause menu label left as the game has it", error);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void RenameExit(PauseMenuViewModel menu)
	{
		if (Singleton<Session>.Instance != null && Singleton<Session>.Instance.EditorMission)
		{
			return;
		}
		List<PauseMenuButton> buttons = menu.PauseMenuButtons;
		if (buttons == null)
		{
			return;
		}
		foreach (PauseMenuButton b in buttons)
		{
			if (b == null || (string)buttonKey.GetValue(b) != "Exit" || (string)buttonSection.GetValue(b) != "PauseMenu")
			{
				continue;
			}
			string label = MissionEndRules.PauseLabel(b.ButtonContent);
			if (label != null)
			{
				buttonContentSetter.Invoke(b, new object[] { label });
			}
		}
	}
}
