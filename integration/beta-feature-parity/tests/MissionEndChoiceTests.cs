using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// Runtime 1.10 MissionEndChoice: the owner's rules (MissionEndRules, every
// case), the game's mission-end path it relies on (Cecil, on the game
// assembly given), the binding (Bind on that assembly), and its six Harmony
// patches, each injected parameter matched against the game's own method by
// Harmony's rules. Args: flat references, candidate SEST.RuntimeFixes.dll.
// No Unity: what the player sees in a mission is the PC test's.
static class MissionEndChoiceTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        Words();
        Contracts(refs);
        Binding(rt, game);
        Patches(rt, game);
        Console.WriteLine("Mission end choice: " + checks + " checks passed (owner's rules, words, the game's end path on Seapower-Scripts " + Sha(game.Location).Substring(0, 8)
            + ", binding, seven Harmony patches matched to the game's methods); no Unity, no PC gameplay claim.");
    }

    static string Sha(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    // Decide(endMission, setsVictory, enablesEnd, hasMessage, endReached, timeBound)
    static void Rules()
    {
        // MNO's shared exit: the outcome trigger sets the verdict, shows the
        // message and enables the exit; it is the end point and its message
        // closes the mission. The exit (no message, enabled by it) is held.
        var outcome = MissionEndRules.Decide(false, true, true, true, false, false);
        Check(outcome.ReachesEnd && outcome.ConvertMessage && outcome.Watch && !outcome.HoldEnd && !outcome.KeepResult, "outcome trigger: end point, closing message, watched");
        var exit = MissionEndRules.Decide(true, false, false, false, true, false);
        Check(exit.HoldEnd && !exit.ConvertMessage && !exit.Watch && !exit.KeepResult, "shared exit after the outcome: end held, nothing else");
        Check(!MissionEndRules.ShowOwnMessage(exit.HoldEnd, closingShown: true), "shared exit after a closing message: no second message");
        Check(MissionEndRules.ShowOwnMessage(exit.HoldEnd, closingShown: false), "shared exit after an outcome without a message: MNO's own message");

        // One trigger that sets the verdict and ends (DCM's SEAL way out).
        var single = MissionEndRules.Decide(true, true, false, false, false, false);
        Check(single.HoldEnd && single.ReachesEnd && single.Watch && !single.ConvertMessage && !single.KeepResult, "single ending trigger without a message: held, MNO's message");
        var singleMsg = MissionEndRules.Decide(true, true, false, true, false, false);
        Check(singleMsg.HoldEnd && singleMsg.ConvertMessage, "single ending trigger with a message: held, its message closes");

        // "If time bound that's the end."
        var timeLimit = MissionEndRules.Decide(true, true, false, true, false, true);
        Check(!timeLimit.HoldEnd && !timeLimit.ConvertMessage && !timeLimit.Watch && timeLimit.ReachesEnd, "time limit: the game ends the mission, message as written");
        var timeOutcome = MissionEndRules.Decide(false, true, true, true, false, true);
        Check(!timeOutcome.ConvertMessage && !timeOutcome.Watch && timeOutcome.ReachesEnd, "time-limit outcome trigger: no Outro, not watched, result fixed");
        var timeExit = MissionEndRules.Decide(true, false, false, false, true, true);
        Check(!timeExit.HoldEnd, "exit enabled by a time-limit outcome: ends");
        var laterTimeLimit = MissionEndRules.Decide(true, true, false, true, true, true);
        Check(!laterTimeLimit.HoldEnd && laterTimeLimit.KeepResult && !laterTimeLimit.ConvertMessage, "time limit after an objective end: ends, result kept");

        // "No change to win or lose."
        var lateVerdict = MissionEndRules.Decide(false, true, false, true, true, false);
        Check(lateVerdict.KeepResult && !lateVerdict.ConvertMessage && !lateVerdict.ReachesEnd, "verdict after the end point: kept out, message ordinary");
        var lateEnd = MissionEndRules.Decide(true, true, false, true, true, false);
        Check(lateEnd.HoldEnd && lateEnd.KeepResult && !lateEnd.ConvertMessage && !lateEnd.Watch, "second objective end: held, result kept, message ordinary");
        var milestone = MissionEndRules.Decide(false, true, false, true, false, false);
        Check(!milestone.ReachesEnd && !milestone.ConvertMessage && !milestone.KeepResult && !milestone.HoldEnd, "verdict without an end (milestone): native");
        var phase = MissionEndRules.Decide(false, false, true, true, false, false);
        Check(!phase.ReachesEnd && !phase.ConvertMessage, "a phase trigger that only enables a later end: native");
        var plain = MissionEndRules.Decide(false, false, false, true, false, false);
        Check(!plain.ReachesEnd && !plain.HoldEnd && !plain.KeepResult && !plain.ConvertMessage && !plain.Watch, "ordinary trigger: untouched");

        // "If objective bound, then you could lose if destroying friendly or civilian."
        Check(MissionEndRules.LosesMission(true, false, true, true), "friendly or civilian unit killed by the player past an objective end: defeat");
        Check(!MissionEndRules.LosesMission(false, false, true, true), "not watched (time limit or before the end point): no change");
        Check(!MissionEndRules.LosesMission(true, true, true, true), "already a defeat: stays");
        Check(!MissionEndRules.LosesMission(true, false, false, true), "hostile unit: score only");
        Check(!MissionEndRules.LosesMission(true, false, true, false), "friendly unit lost to the enemy or an accident: score only");
        Check(MissionEndRules.FreezesObjective(true, true, false, false) && MissionEndRules.FreezesObjective(true, false, true, false) && MissionEndRules.FreezesObjective(true, false, false, true),
            "past the end point a completed, failed or cancelled objective stays as it is");
        Check(!MissionEndRules.FreezesObjective(true, false, false, false), "an objective still open can be decided past the end point");
        Check(!MissionEndRules.FreezesObjective(false, true, false, false), "before the end point objectives change as the mission says");
        Check(MissionEndRules.RearmsExit(true, true), "a held shared exit waits again for the next trigger that enables it (a time limit then ends the mission)");
        Check(!MissionEndRules.RearmsExit(true, false), "a held trigger nobody enabled stays spent (its own condition would fire it again)");
        Check(!MissionEndRules.RearmsExit(false, true), "an exit that ended the mission is left alone");
        Check(MissionEndRules.SavedPastEnd(true, false, true, true) && MissionEndRules.SavedPastEnd(true, true, false, false), "a save past the end point: a completed outcome or ending trigger");
        Check(!MissionEndRules.SavedPastEnd(false, true, true, true) && !MissionEndRules.SavedPastEnd(true, false, true, false), "not past the end point: nothing completed that ends it, or a milestone verdict");
        // The report: "Lose none of the three ships" was listed as In Progress on a win (NW03, 27 Dec 2026).
        Check(MissionEndRules.ReportStatus(0, false, true) == 1, "still open, completes at the end of the mission: listed as completed");
        Check(MissionEndRules.ReportStatus(0, true, false) == -1 && MissionEndRules.ReportStatus(0, true, true) == -1, "still open, fails at the end of the mission: listed as failed (the game tests failing first)");
        Check(MissionEndRules.ReportStatus(0, false, false) == 0, "still open, nothing decided by the end: left as the game lists it");
        Check(new[] { 1, -1, 2 }.All(status => MissionEndRules.ReportStatus(status, true, true) == 0), "completed, failed or cancelled: left alone");
        Check(MissionEndRules.CivilianTallyRose(2f, 2.5f) && !MissionEndRules.CivilianTallyRose(2f, 2f) && !MissionEndRules.CivilianTallyRose(2f, 2.0005f), "civilian tally rise");
    }

    static void Words()
    {
        Check(MissionEndRules.PauseLabel("Exit") == "End Mission" && MissionEndRules.PauseLabel(" exit ") == "End Mission", "English Exit reads End Mission");
        Check(MissionEndRules.PauseLabel("Beenden") == null && MissionEndRules.PauseLabel(null) == null, "other languages keep the game's word");
        string note = MissionEndRules.Note();
        Check(note.Contains("Continue playing") && note.Contains("Exit mission") && note.Contains("End Mission") && note.Contains("time limit")
              && note.Contains("friendly, neutral or civilian") && note.Contains("the result and the objectives already decided stay"), "the note says how to go on, how to end, and the rules");
        string once = MissionEndRules.AppendNote("All enemy ships sunk. Well done.");
        Check(once.StartsWith("All enemy ships sunk. Well done.\n\n") && once.EndsWith(note), "the mission's words first, the note after a blank line");
        Check(MissionEndRules.AppendNote(once) == once, "the note is added once");
        Check(MissionEndRules.AppendNote("  ") == note, "an empty message gets the note");
        Check(MissionEndRules.Header(MissionEndRules.Outcome.Victory) == "Mission accomplished" && MissionEndRules.Header(MissionEndRules.Outcome.Defeat) == "Mission failed"
              && MissionEndRules.Header(MissionEndRules.Outcome.Open) == "Mission end reached", "headers");
        Check(MissionEndRules.OwnBody(MissionEndRules.Outcome.Victory).StartsWith("Your objectives are met") && MissionEndRules.OwnBody(MissionEndRules.Outcome.Victory).EndsWith(note), "own body");
        string loss = MissionEndRules.LossBody(true, " FFG Anzac ");
        Check(loss.Contains("a friendly unit (FFG Anzac)") && loss.Contains("defeat") && loss.Contains("Exit mission"), "loss message names the unit");
        Check(MissionEndRules.LossBody(false, null).Contains("a civilian or neutral unit.") , "civilian loss message");
        foreach (string text in new[] { note, loss, MissionEndRules.OwnBody(MissionEndRules.Outcome.Open) })
            Check(!text.Contains("[") && !text.Contains("|") && !text.Contains(";"), "plain text for the game's rich-text popup (no tags, field separators or comment marks)");
    }

    static bool Calls(MethodDefinition m, string type, string name) =>
        m.HasBody && m.Body.Instructions.Any(i => (i.OpCode.Code == Code.Call || i.OpCode.Code == Code.Callvirt || i.OpCode.Code == Code.Newobj) && i.Operand is MethodReference r && r.DeclaringType.Name == type && r.Name == name);
    static bool Loads(MethodDefinition m, string type, string field) =>
        m.HasBody && m.Body.Instructions.Any(i => (i.OpCode.Code == Code.Ldfld || i.OpCode.Code == Code.Ldflda) && i.Operand is FieldReference f && f.DeclaringType.Name == type && f.Name == field);
    static bool Stores(MethodDefinition m, string type, string field) =>
        m.HasBody && m.Body.Instructions.Any(i => i.OpCode.Code == Code.Stfld && i.Operand is FieldReference f && f.DeclaringType.Name == type && f.Name == field);
    static IEnumerable<MethodDefinition> WithLambdas(TypeDefinition t) => t.Methods.Concat(t.NestedTypes.SelectMany(n => n.Methods));

    // The native path the feature holds open. A game build that changes it
    // fails here before any PC test.
    static void Contracts(string refs)
    {
        var module = ModuleDefinition.ReadModule(Path.Combine(refs, "Seapower-Scripts.dll"));
        var trigger = module.GetType("SeaPower.Trigger");
        var manager = module.GetType("SeaPower.MissionManager");
        var act = trigger.Methods.Single(m => m.Name == "TryActionTrigger" && m.Parameters.Count == 0);
        Check(Loads(act, "Trigger", "_endMission") && Stores(act, "MissionManager", "_endMissionTime"), "TryActionTrigger: _endMission sets MissionManager._endMissionTime (the only end request)");
        Check(Loads(act, "Trigger", "_victory") && Stores(act, "MissionManager", "_missionStatus"), "TryActionTrigger: _victory sets the verdict");
        Check(Calls(act, "Trigger", "get_BlueSideMessageText") && Calls(act, "RichMissionMessages", "CreateMissionPopupModal") && Calls(act, "Alert", ".ctor"),
              "TryActionTrigger shows the player message through CreateMissionPopupModal and keeps it as an alert");
        Check(act.Body.Instructions.Count(i => i.Operand is MethodReference r && r.Name == "CreateMissionPopupModal") == 1, "one popup per trigger run (the one MNO may turn into the Outro)");
        Check(Loads(act, "Trigger", "_actionEnableTriggers") && Calls(act, "Trigger", "set_Disabled"), "TryActionTrigger enables triggers from _actionEnableTriggers (Disabled = false)");
        var check = trigger.Methods.Single(m => m.Name == "CheckTrigger" && m.Parameters.Count == 0);
        Check(Loads(check, "Trigger", "_disabled") && Loads(check, "Trigger", "_completed") && Calls(check, "Trigger", "TryActionTrigger"),
            "CheckTrigger skips a disabled or completed trigger (so a held exit must be re-armed to end the mission later)");
        Check(trigger.Properties.Single(p => p.Name == "Disabled").SetMethod.Body.Instructions.Any(i => i.OpCode.Code == Code.Stfld && i.Operand is FieldReference f && f.Name == "_disabled"),
            "Trigger.Disabled sets _disabled");
        int apply = act.Body.Instructions.ToList().FindIndex(i => i.Operand is MethodReference r && r.Name == "ApplyObjectiveActions");
        int shown = act.Body.Instructions.ToList().FindIndex(i => i.Operand is MethodReference r && r.Name == "CreateMissionPopupModal");
        Check(apply >= 0 && apply < shown, "TryActionTrigger applies the objective lists before the message (same run MNO filters)");
        MethodDefinition objectives = trigger.Methods.Single(m => m.Name == "ApplyObjectiveActions");
        Check(Loads(objectives, "Trigger", "_objectivesToComplete") && Loads(objectives, "Trigger", "_objectivesToFail") && Loads(objectives, "Trigger", "_objectivesToCancel")
            && Stores(objectives, "MissionObjective", "_isCompleted") && Stores(objectives, "MissionObjective", "_isFailed") && Stores(objectives, "MissionObjective", "_isCanceled"),
            "ApplyObjectiveActions reads the three objective lists and sets the objective flags");
        var writers = module.Types.SelectMany(t => WithLambdas(t)).Where(m => Stores(m, "MissionManager", "_endMissionTime")).Select(m => m.DeclaringType.FullName + "::" + m.Name).Distinct().ToList();
        Check(writers.OrderBy(x => x).SequenceEqual(new[] { "SeaPower.MissionManager::.ctor", "SeaPower.MissionManager::BeginAcceptedExit", "SeaPower.MissionManager::OnUpdate", "SeaPower.MissionManager::ResetData", "SeaPower.Trigger::TryActionTrigger" }),
              "only TryActionTrigger asks for an end (the others set -1, none): " + string.Join(", ", writers));
        var update = manager.Methods.Single(m => m.Name == "OnUpdate" && m.Parameters.Count == 0);
        Check(Loads(update, "MissionManager", "_endMissionTime") && Calls(update, "MissionManager", "ExitToMainMenu"), "OnUpdate ends the mission when _endMissionTime passes");
        var exit = manager.Methods.Single(m => m.Name == "ExitToMainMenu");
        Check(Calls(exit, "MissionDebriefViewModel", "set_BackEnabled"), "the automatic end opens the report with Back disabled");
        var reset = manager.Methods.Single(m => m.Name == "ResetData" && m.Parameters.Count == 0);
        var scene = module.GetType("SeaPower.SceneCreator");
        Check(Stores(reset, "MissionManager", "_missionStatus") && WithLambdas(scene).Any(m => Calls(m, "MissionManager", "ResetData")), "ResetData runs at each mission load (MNO's per-mission reset)");

        var pause = module.GetType("SeapowerUI.ViewModels.PauseMenuViewModel");
        var init = pause.Methods.Single(m => m.Name == "InitialiseMissionPause");
        Check(init.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "Exit") && WithLambdas(pause).Any(m => Calls(m, "PauseMenuViewModel", "OpenMissionExitFlow")),
              "the pause menu's Exit button opens the mission exit flow");
        var flow = pause.Methods.Single(m => m.Name == "OpenMissionExitFlow");
        Check(Calls(flow, "MissionDebriefView", ".ctor") && !Calls(flow, "MissionDebriefViewModel", "set_BackEnabled"), "the exit flow opens the report with Back (return to the mission)");
        var button = module.GetType("SeapowerUI.ViewModels.PauseMenuButton");
        Check(button.Methods.Single(m => m.Name == ".ctor").Body.Instructions.Any(i => i.Operand is FieldReference f && f.Name == "contentKey"), "PauseMenuButton keeps its language key in contentKey");

        var messages = module.GetType("SeaPower.RichMissionMessages");
        var popup = messages.Methods.Single(m => m.Name == "CreateMissionPopupModal");
        Check(string.Join(",", popup.Parameters.Select(p => p.Name)) == "messageData,context,pauseOnLoad,stopTimeOnClose,navalMessageDateTime,previewObjectives", "popup parameters by name (Harmony injects them)");
        Check(WithLambdas(messages).Any(m => Calls(m, "PauseMenuViewModel", "OpenMissionExitFlow")) && Calls(popup, "RichMissionMessageModal", "set_HasSecondaryAction"),
              "the Outro message's Exit mission button opens the same exit flow");
        Check(messages.Methods.Any(m => m.Name == "GetDefaultButtonText" && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "Continue playing")), "Outro default button: Continue playing");

        var report = module.GetType("SeapowerUI.ViewModels.MissionDebriefViewModel");
        var made = report.Methods.Single(m => m.Name == ".ctor" && m.Parameters.Count == 0);
        var score = report.Methods.Single(m => m.Name == "CalculateEndMissionData");
        Check(Calls(made, "MissionDebriefViewModel", "CalculateEndMissionData") && Calls(made, "MissionDebriefViewModel", "get_MissionObjectives"), "the report's constructor scores the mission and lists its objectives");
        var reads = score.Body.Instructions.Where(i => i.OpCode.Code == Code.Ldfld && i.Operand is FieldReference f && f.DeclaringType.Name == "MissionObjective").Select(i => ((FieldReference)i.Operand).Name).ToList();
        Check(reads.IndexOf("_failOnMissionEnd") >= 0 && reads.IndexOf("_failOnMissionEnd") < reads.IndexOf("_completeOnMissionEnd"),
              "the score decides an open objective by _failOnMissionEnd, then _completeOnMissionEnd");

        var unit = module.GetType("SeaPower.ObjectBase");
        var destroyed = unit.Methods.Single(m => m.Name == "setDestroyedFlag");
        Check(string.Join(",", destroyed.Parameters.Select(p => p.Name)) == "score,eventType", "setDestroyedFlag parameters by name");
        Check(Loads(destroyed, "ObjectBaseInfo", "_damageByTaskforce") && Stores(destroyed, "Taskforce", "_civKillScore") && Stores(destroyed, "Taskforce", "_killScore"),
              "a unit's kill goes to the task force that did the most damage; civilian kills to its civilian tally");
        foreach (string site in new[] { "SeaPower.Projectile", "SeaPower.Blastzone", "SeaPower.WeaponSystemCIWS" })
            Check(WithLambdas(module.GetType(site)).Any(m => Stores(m, "Taskforce", "_civKillScore")), site + " adds to the shooter's civilian tally (MNO watches the tally)");
        var condition = module.GetType("SeaPower.Condition");
        Check(condition.Methods.Any(m => m.Name == "CheckCondition" && Loads(m, "Condition", "_conditionTime")), "a Time condition compares mission time with _conditionTime");
    }

    static void Binding(Assembly rt, Assembly game)
    {
        var choice = rt.GetType("Sest.RuntimeFixes.MissionEndChoice", true);
        string missing = (string)choice.GetMethod("Bind", All).Invoke(null, new object[] { game });
        Check(missing == null, "Bind on this game: " + missing);
        var mod = rt.GetType("Sest.RuntimeFixes.RuntimeFixesMod", true);
        Check((string)mod.GetField("Version", All).GetValue(null) == "1.28.3", "Runtime version 1.28.2");
    }

    // The seven patches, matched the way Harmony matches them: every injected
    // parameter (__instance, __state, __result, messageData, context,
    // pauseOnLoad, score, eventType) against the game's own method. Mono
    // cannot compile these game methods outside Unity (a dummy prefix fails
    // the same way), so the rule is checked by reflection; the PC test runs
    // the real patches.
    static void Patches(Assembly rt, Assembly game)
    {
        var choice = rt.GetType("Sest.RuntimeFixes.MissionEndChoice", true);
        var held = rt.GetType("Sest.RuntimeFixes.MissionEndChoice+Held", true);
        var targets = new (string type, string method, string[] patches)[]
        {
            ("SeaPower.Trigger", "TryActionTrigger", new[] { "BeforeTrigger", "AfterTrigger", "FinishTrigger" }),
            ("SeaPower.RichMissionMessages", "CreateMissionPopupModal", new[] { "BeforePopup" }),
            ("SeaPower.MissionManager", "ResetData", new[] { "AfterReset" }),
            ("SeaPower.MissionManager", "OnUpdate", new[] { "AfterUpdate" }),
            ("SeaPower.ObjectBase", "setDestroyedFlag", new[] { "AfterDestroyed" }),
            ("SeapowerUI.ViewModels.PauseMenuViewModel", "InitialiseMissionPause", new[] { "AfterPauseMenu" }),
            ("SeapowerUI.ViewModels.MissionDebriefViewModel", ".ctor", new[] { "AfterReport" })
        };
        foreach (var (type, method, patches) in targets)
        {
            var found = method == ".ctor" ? game.GetType(type, true).GetConstructors(All).Where(c => !c.IsStatic).Cast<MethodBase>().ToList() : game.GetType(type, true).GetMethods(All).Where(m => m.Name == method && (method != "ResetData" && method != "OnUpdate" || m.GetParameters().Length == 0)).Cast<MethodBase>().ToList();
            Check(found.Count == 1, type + "." + method + " is one method");
            var target = found[0];
            foreach (string name in patches)
            {
                var patch = choice.GetMethod(name, All);
                Check(patch != null && patch.IsStatic, "MissionEndChoice." + name);
                if (name.StartsWith("Before")) Check(patch.ReturnType == typeof(void), name + " never skips the game's method");
                foreach (var p in patch.GetParameters())
                {
                    Type pt = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
                    string where = name + "(" + p.Name + ") on " + type + "." + method;
                    if (p.Name == "__instance") Check(!target.IsStatic && pt.IsAssignableFrom(target.DeclaringType), where);
                    else if (p.Name == "__state") Check(pt == held && (name != "BeforeTrigger" || p.IsOut), where);
                    else if (p.Name == "__result") Check(target is MethodInfo made && pt == made.ReturnType, where);
                    else
                    {
                        var tp = target.GetParameters().SingleOrDefault(x => x.Name == p.Name);
                        Check(tp != null && !p.ParameterType.IsByRef && pt.IsAssignableFrom(tp.ParameterType), where + " matches the game's parameter");
                    }
                }
            }
        }
        // Off: nothing patched, one log line.
        var log = new StringWriter();
        var console = Console.Out;
        Console.SetOut(log);
        try { choice.GetMethod("Start", All).Invoke(null, new object[] { game, false }); }
        finally { Console.SetOut(console); }
        Check(log.ToString().Contains("MissionEndChoice=0") && !(bool)choice.GetField("active", All).GetValue(null), "off says so and patches nothing");
    }
}
