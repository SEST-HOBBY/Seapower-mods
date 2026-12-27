using System;

namespace Sest.RuntimeFixes;

// The decisions behind MissionEndChoice (MissionEndChoice.cs), kept free of
// game types so MissionEndChoiceTests can check every case without the game.
//
// Sea Power ends a mission from a trigger: Action_EndMission=True (with
// Action_EndMissionDelay, default 5 s) sets MissionManager._endMissionTime,
// and when that time passes MissionManager.OnUpdate calls ExitToMainMenu,
// which opens the after-action report with Back disabled. Nothing more can be
// done or scored. Action_Victory=<side> is the verdict
// (MissionManager._missionStatus), set by the same trigger or by an outcome
// trigger that then enables a shared exit trigger (the native pattern MNO's
// builder copies: one Disabled exit trigger owns Action_EndMission, each
// outcome trigger sets its verdict and enables it).
//
// The owner's rules (18 Dec 2026):
// - The win or loss does not change once the mission's end point is reached
//   (nor do the objectives already decided then).
// - An end that comes from a time limit is the end: the mission closes as the
//   game closes it.
// - An end that comes from the objectives keeps the mission open: the closing
//   message is the game's own Outro message ("Continue playing", "Exit
//   mission", the objectives with their status), and kills and losses keep
//   counting toward the score and grade the report computes when the player
//   leaves. Destroying a friendly, neutral or civilian unit after that point
//   loses the mission.
// - End Mission in the pause menu ends it at any time.
internal static class MissionEndRules
{
	internal enum Outcome
	{
		Open,
		Victory,
		Defeat
	}

	// What MissionEndChoice does with one trigger as it fires.
	internal struct Plan
	{
		// Leave Action_EndMission out of this run: the mission stays open.
		internal bool HoldEnd;

		// Leave Action_Victory out of this run, with the trigger's player
		// message (it announces that verdict): the result was fixed at the end
		// point.
		internal bool KeepResult;

		// The trigger's own player message is the closing message: show it as
		// the game's Outro message with MNO's note.
		internal bool ConvertMessage;

		// After this trigger the mission is at its end point: the result is
		// fixed from here on.
		internal bool ReachesEnd;

		// After this trigger the mission stays open past its end point: a
		// friendly, neutral or civilian unit destroyed by the player's forces
		// from now on loses it.
		internal bool Watch;
	}

	// endMission: the trigger has Action_EndMission. setsVictory: it has
	// Action_Victory. enablesEnd: it enables a trigger that has
	// Action_EndMission. hasMessage: it shows the player side a message.
	// endReached: the end point was reached earlier in this mission.
	// timeBound: what brings the end is a time limit: a Time condition of this
	// trigger is met, or was met in the trigger that enabled it (MNO's shared
	// exit waits on "Time 10 s"; the outcome trigger that enables it decides).
	internal static Plan Decide(bool endMission, bool setsVictory, bool enablesEnd, bool hasMessage, bool endReached, bool timeBound)
	{
		Plan plan = default(Plan);
		plan.ReachesEnd = endMission || (setsVictory && enablesEnd);
		plan.HoldEnd = endMission && !timeBound;
		plan.KeepResult = endReached && setsVictory;
		plan.ConvertMessage = hasMessage && !endReached && plan.ReachesEnd && !timeBound;
		plan.Watch = plan.ReachesEnd && !timeBound && !endReached;
		return plan;
	}

	// After the end point an objective already completed, failed or
	// cancelled stays as it is: a later trigger does not turn a completed
	// objective into a failed or cancelled one (the report scores a failed
	// objective over a completed one, and leaves a cancelled one out), so the
	// fixed result and its objectives agree. Objectives still open can be
	// decided as the mission goes on.
	internal static bool FreezesObjective(bool endReached, bool completed, bool failed, bool cancelled)
	{
		return endReached && (completed || failed || cancelled);
	}

	// A held end request from a trigger that another trigger enabled (MNO's
	// shared exit, which waits disabled until an outcome trigger enables it):
	// the trigger goes back to waiting (disabled, not completed), so the next
	// trigger that enables it, such as a time limit, can end the mission.
	// The game never runs a completed trigger again, so without this a time
	// limit after an objective end would only enable a spent exit.
	internal static bool RearmsExit(bool endHeld, bool enabledByAnother)
	{
		return endHeld && enabledByAnother;
	}

	// A save: was this mission past its end point? A completed trigger that
	// ended it, or gave the verdict and enabled the trigger that ends it.
	internal static bool SavedPastEnd(bool completed, bool endMission, bool setsVictory, bool enablesEnd)
	{
		return completed && (endMission || (setsVictory && enablesEnd));
	}

	// After a trigger has run: does MNO show its own closing message? When
	// it held an end request and no closing message has been shown in this
	// mission yet (by this trigger or by an outcome trigger before it, which
	// set the verdict and opened the exit). Once is enough: a second end
	// request later in the mission is held quietly.
	internal static bool ShowOwnMessage(bool endHeld, bool closingShown)
	{
		return endHeld && !closingShown;
	}

	// A unit destroyed while the mission is open past its end point: does it
	// lose the mission? Only units of the player's side or a friendly side,
	// and civilian or neutral ones, and only when the player's own forces did
	// the most damage to it (the game's own kill attribution). A mission
	// already lost stays lost; one loss is enough.
	internal static bool LosesMission(bool watching, bool alreadyDefeat, bool friendlyOrCivilian, bool killedByPlayer)
	{
		return watching && !alreadyDefeat && friendlyOrCivilian && killedByPlayer;
	}

	// The player's own civilian and neutral kill tally (the game keeps it on
	// the player's task force for every weapon path) rose past the end point.
	internal static bool CivilianTallyRose(float atEndPoint, float now)
	{
		return now > atEndPoint + 0.001f;
	}

	// How the after-action report lists an objective that is still open when
	// the report opens. "Lose none of the three ships" is decided by the end
	// of the mission: the game scores it then (fails it with
	// _failOnMissionEnd, else completes it with _completeOnMissionEnd) but
	// lists it as "In Progress" beside the points it has just given for it.
	// 1 completed, -1 failed, 0 left as it is.
	internal static int ReportStatus(int status, bool failOnMissionEnd, bool completeOnMissionEnd)
	{
		if (status != 0)
		{
			return 0;
		}
		return failOnMissionEnd ? -1 : completeOnMissionEnd ? 1 : 0;
	}

	internal static string Header(Outcome outcome)
	{
		switch (outcome)
		{
		case Outcome.Victory:
			return "Mission accomplished";
		case Outcome.Defeat:
			return "Mission failed";
		default:
			return "Mission end reached";
		}
	}

	internal static string Verdict(Outcome outcome)
	{
		switch (outcome)
		{
		case Outcome.Victory:
			return "Your objectives are met: the mission is recorded as a victory.";
		case Outcome.Defeat:
			return "The mission is lost: it is recorded as a defeat.";
		default:
			return "The mission has reached its end point.";
		}
	}

	// The note on every closing message, MNO's own or the mission's.
	internal static string Note()
	{
		return "The mission stays open. Choose Continue playing to carry on: what you sink, shoot down, rescue or lose from now on still counts toward your score and grade, "
			+ "but the result and the objectives already decided stay as they are, unless your forces destroy a friendly, neutral or civilian unit, which loses the mission. "
			+ "A time limit still ends the mission. Choose Exit mission when you are ready, or end it at any time with End Mission in the pause menu (Esc).";
	}

	internal static string OwnBody(Outcome outcome)
	{
		return Verdict(outcome) + "\n\n" + Note();
	}

	// The mission's own text keeps its words; the note follows a blank line.
	internal static string AppendNote(string body)
	{
		string note = Note();
		if (string.IsNullOrWhiteSpace(body))
		{
			return note;
		}
		if (body.IndexOf(note, StringComparison.Ordinal) >= 0)
		{
			return body;
		}
		return body.TrimEnd() + "\n\n" + note;
	}

	// friendly: a unit of the player's or a friendly side; otherwise a
	// civilian or neutral one. name: the unit's name, when the game gives one.
	internal static string LossBody(bool friendly, string name)
	{
		string what = friendly ? "a friendly unit" : "a civilian or neutral unit";
		if (!string.IsNullOrWhiteSpace(name))
		{
			what += " (" + name.Trim() + ")";
		}
		return "After the mission's end point your forces destroyed " + what + ". The mission is now recorded as a defeat.\n\n"
			+ "It stays open: choose Continue playing to carry on, or Exit mission, or End Mission in the pause menu (Esc), for the debrief.";
	}

	// The pause menu's Exit opens the after-action report, from which the
	// player ends the mission or goes back. MNO calls it End Mission when the
	// game shows the English label; other languages keep the game's word.
	internal static string PauseLabel(string current)
	{
		if (string.Equals((current ?? string.Empty).Trim(), "Exit", StringComparison.OrdinalIgnoreCase))
		{
			return "End Mission";
		}
		return null;
	}
}
