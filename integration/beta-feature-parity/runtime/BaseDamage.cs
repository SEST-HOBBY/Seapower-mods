using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Noesis;

namespace Sest.RuntimeFixes;

// What a battle did to an air base, where the player looks (owner, 27 Dec
// 2026, after destroying Oum El Bouaghi in a battle he played: "why did I not
// get something similar" to Knevichi's "RUNWAY OUT 12 H"; "I don't like not
// seeing it").
//
// Dynamic Campaign Mod's runway paper is only for a strike it settles itself.
// After a battle that was played the same damage is done to the campaign, but
// the report's front page says "VICTORY" and no more: the runway is one line
// under Details, and one message that opens nothing. The campaign map shows
// nothing for either kind.
//
// Here, for every Dynamic Campaign Mod campaign:
// 1. The report's front page: "RUNWAY OUT 48 H" under the outcome's stamp, and
//    under RESULT each runway with the time it is repaired, what else the base
//    lost (defences, aircraft on the ground), and other bases that lost some.
//    Made when the report opens, so reports already in a save have it too.
// 2. The message about the runway opens that battle's report, and the message
//    about a strike its strike's: DCM links neither. In a career that is also
//    the way to the report of a strike on another commander's base, which DCM
//    does not open by itself.
// 3. The map: a line under a struck base's name with the hours left, a yellow
//    cross at its marker, the times in its tooltip. Runways and depots, from
//    battles and strikes alike.
//
// The words are BaseDamageRules.cs. View only: nothing in the campaign, its
// save or DCM's files changes. Stock and depots are not hit in a played battle
// (DCM has no such damage there), so there is nothing more to show for them.
// The report and the map are checked and switched off apart from each other,
// each with one log line; what stays is DCM's own.
internal static class BaseDamage
{
    private const string HarmonyId = "io.github.sest-hobby.base-damage";
    private const string Feature = "base damage in reports and on the map";
    private const string Core = "DynamicCampaignMod.Core.", Ui = "DynamicCampaignMod.UI.";

    // One half of the feature: the report or the map.
    private sealed class Part
    {
        internal string Name, Retained;
        internal bool On;
        private bool told;
        internal void Stop(Exception ex)
        {
            On = false;
            if (!told) Api.LogFailure(Name + " unavailable; " + Retained, ex);
            told = true;
        }
    }

    private static readonly Part Report = new Part { Name = "base damage in battle reports", Retained = "Dynamic Campaign Mod's own report stays: the runway under Details" };
    private static readonly Part Map = new Part { Name = "base damage on the map", Retained = "Dynamic Campaign Mod's own base markers stay" };

    internal static void Start(Assembly native)
    {
        try { DcmAttach.When(native, Feature, Install, Refused); }
        catch (Exception ex) { Refused(ex); }
    }

    private static void Refused(Exception ex)
    {
        Report.On = Map.On = false;
        Api.LogFailure(Feature + " unavailable; Dynamic Campaign Mod's own report and map stay", ex);
    }

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "base damage in reports and on the map") is string refused) throw new InvalidOperationException(refused);
        BindTimes(a);
        try
        {
            BindReport(a);
            Report.On = true;
            Api.Postfix(buildPaper, typeof(BaseDamage), nameof(AfterBuildPaper), HarmonyId);
            Api.Hooks(ofHisCommand, typeof(BaseDamage), nameof(BeforeOfHisCommand), nameof(AfterOfHisCommand), HarmonyId);
            Api.Postfix(reportOf, typeof(BaseDamage), nameof(AfterReportOf), HarmonyId);
        }
        catch (Exception ex) { Report.Stop(ex); }
        try
        {
            BindMap(a);
            Map.On = true;
            Api.Postfix(tick, typeof(BaseDamage), nameof(AfterTick), HarmonyId);
        }
        catch (Exception ex) { Map.Stop(ex); }
        if (Report.On || Map.On)
            Api.Log(Feature + " installed on Dynamic Campaign Mod " + DcmAttach.Version(a) + ": " + (Report.On ? "runways put out in a battle on the report's front page" : "reports as they were")
                + "; " + (Map.On ? "struck bases marked on the campaign map" : "map as it was"));
    }

    // ------------------------------------------------ what both parts read

    private static MethodInfo at, atToday;
    private static FieldInfo now, runways, definition;

    private static void BindTimes(Assembly a)
    {
        var state = Api.Type(a, Core + "State.CampaignState");
        var times = Api.Type(a, Core + "Sim.TimeText");
        at = M(times, "At", true, typeof(string), typeof(DateTime));
        atToday = M(times, "At", true, typeof(string), typeof(DateTime), typeof(DateTime));
        now = F(state, "Now", typeof(DateTime));
        runways = F(state, "RunwayDamagedUntil", typeof(Dictionary<string, DateTime>));
        definition = F(state, "Definition", Api.Type(a, Core + "Data.CampaignDefinition"));
    }

    // "3 Oct 03:48Z"; with today given, without the date when it is the same.
    private static string At(DateTime when) => (string)at.Invoke(null, new object[] { when });
    private static string At(DateTime when, DateTime today) => (string)atToday.Invoke(null, new object[] { when, today });

    private static FieldInfo F(Type t, string name, Type expected = null)
    {
        var f = t.GetField(name, Api.All);
        if (f == null || f.IsStatic || (expected != null && f.FieldType != expected)) throw new MissingMemberException("captured " + t.Name + "." + name);
        return f;
    }

    private static PropertyInfo P(Type t, string name, Type expected)
    {
        var p = t.GetProperty(name, Api.All);
        if (p == null || p.PropertyType != expected || !p.CanWrite) throw new MissingMemberException("captured " + t.Name + "." + name);
        return p;
    }

    private static MethodInfo M(Type t, string name, bool isStatic, Type returns, params Type[] args)
    {
        var m = args == null ? t.GetMethods(Api.All).SingleOrDefault(x => x.Name == name) : t.GetMethod(name, Api.All, null, args, null);
        if (m == null || m.IsStatic != isStatic || m.ReturnType != returns) throw new MissingMemberException("captured " + t.Name + "." + name);
        return m;
    }

    // ------------------------------------------------ the report

    private static MethodInfo buildPaper, reportOf, ofHisCommand, paragraph;
    private static PropertyInfo modelReport, stamp, resultLines, resultTitle, resultText, effectTitle, playerSide, enemySide;
    private static FieldInfo modelState, afterBattle, reportAt, reports, strike, strikeOn, siteStrike, strikeFacts, strikeFlight, lost, lostKinds, lostGroups, messageText, messageAt, messageEngagement, bases, baseId, baseName;

    private static void BindReport(Assembly a)
    {
        var state = Api.Type(a, Core + "State.CampaignState");
        var report = Api.Type(a, Core + "State.BattleReport");
        var side = Api.Type(a, Core + "State.SideResult");
        var message = Api.Type(a, Core + "State.SideMessage");
        var place = Api.Type(a, Core + "Data.BaseDefinition");
        var model = Api.Type(a, Ui + "Report.BattleReportViewModel");

        buildPaper = M(model, "BuildPaper", false, typeof(void), null);
        reportOf = M(Api.Type(a, Core + "Sim.MessageLog"), "ReportOf", true, report, state, message);
        ofHisCommand = M(Api.Type(a, Core + "Sim.MessageLog"), "OfHisCommand", true, typeof(bool), state, message);
        paragraph = M(Api.Type(a, Core + "Sim.NavalMessage"), "Paragraph", true, typeof(string), typeof(int), typeof(string), typeof(string));
        modelState = F(model, "_state", state);
        modelReport = model.GetProperty("Report", Api.All);
        if (modelReport?.PropertyType != report) throw new MissingMemberException("captured BattleReportViewModel.Report");
        stamp = P(model, "Stamp", typeof(string));
        resultLines = P(model, "ResultLines", typeof(List<string>));
        resultTitle = P(model, "ResultTitle", typeof(string));
        resultText = P(model, "ResultText", typeof(string));
        effectTitle = P(model, "EffectTitle", typeof(string));
        afterBattle = F(report, "AfterBattle", typeof(List<string>));
        reportAt = F(report, "At", typeof(DateTime));
        strike = F(report, "Strike", typeof(string));
        strikeOn = F(report, "StrikeOn", typeof(string));
        siteStrike = F(report, "SiteStrike", typeof(bool));
        strikeFacts = F(report, "StrikeFacts", Api.Type(a, Core + "State.StrikeFacts"));
        strikeFlight = F(strikeFacts.FieldType, "Flight", typeof(string));
        playerSide = report.GetProperty("Player", Api.All);
        enemySide = report.GetProperty("Enemy", Api.All);
        if (playerSide?.PropertyType != side || enemySide?.PropertyType != side) throw new MissingMemberException("captured BattleReport.Player and Enemy");
        lost = F(side, "Lost", typeof(List<string>));
        lostKinds = F(side, "LostKinds", typeof(string));
        lostGroups = F(side, "LostGroups", typeof(List<string>));
        reports = F(state, "Reports", typeof(List<>).MakeGenericType(report));
        messageText = F(message, "Text", typeof(string));
        messageAt = F(message, "At", typeof(DateTime));
        messageEngagement = F(message, "Engagement", typeof(int));
        bases = F(definition.FieldType, "bases", typeof(List<>).MakeGenericType(place));
        baseId = F(place, "id", typeof(string));
        baseName = F(place, "name", typeof(string));
    }

    // Postfix on BattleReportViewModel.BuildPaper, the last step before the
    // Details sheets: the window is not up yet, so its texts can still be set.
    internal static void AfterBuildPaper(object __instance)
    {
        if (!Report.On) return;
        try
        {
            object report = modelReport.GetValue(__instance, null);
            // A strike Dynamic Campaign Mod settled has its own runway paper.
            if (report == null || strike.GetValue(report) != null || playerSide.GetValue(report, null) == null || enemySide.GetValue(report, null) == null) return;
            var hits = Hits(report);
            var lines = BaseDamageRules.Results(hits, Losses(report), hit => Until(modelState.GetValue(__instance), report, hit));
            if (lines.Count == 0) return;

            // DCM's own lines are "1.1 text", ... in the order of its paper.
            // Anything else is a newer page than this was written for, and one
            // that speaks of the runway needs no help: both stay as they are.
            var own = (List<string>)resultLines.GetValue(__instance, null);
            string title = Title(1, "RESULT:");
            string text = own.Count == 0 ? "" : string.Join("\n", new[] { title }.Concat(own));
            if ((string)resultTitle.GetValue(__instance, null) != (own.Count == 0 ? "" : title) || (string)resultText.GetValue(__instance, null) != text
                || (string)effectTitle.GetValue(__instance, null) != Title(own.Count == 0 ? 1 : 2, "EFFECT:")
                || own.Where((l, i) => !l.StartsWith("1." + (i + 1) + " ", StringComparison.Ordinal) || l.IndexOf("runway", StringComparison.OrdinalIgnoreCase) >= 0).Any()) return;
            var all = lines.Concat(own.Select((l, i) => l.Substring(("1." + (i + 1) + " ").Length))).Select((l, i) => "1." + (i + 1) + " " + l).ToList();
            resultLines.SetValue(__instance, all, null);
            resultTitle.SetValue(__instance, title, null);
            resultText.SetValue(__instance, string.Join("\n", new[] { title }.Concat(all)), null);
            effectTitle.SetValue(__instance, Title(2, "EFFECT:"), null);
            if (BaseDamageRules.Stamp(hits) is string second) stamp.SetValue(__instance, (string)stamp.GetValue(__instance, null) + "\n" + second, null);
        }
        catch (Exception ex) { Report.Stop(ex); }
    }

    private static string Title(int number, string words) => (string)paragraph.Invoke(null, new object[] { number, "SECRET", words });

    private static List<BaseDamageRules.Hit> Hits(object report) =>
        ((List<string>)afterBattle.GetValue(report)).Select(BaseDamageRules.Read).Where(h => h != null).ToList();

    private static List<BaseDamageRules.Loss> Losses(object report)
    {
        var found = new List<BaseDamageRules.Loss>();
        foreach (bool ours in new[] { false, true })
        {
            object side = (ours ? playerSide : enemySide).GetValue(report, null);
            var names = (List<string>)lost.GetValue(side);
            string kinds = (string)lostKinds.GetValue(side) ?? "";
            var groups = (List<string>)lostGroups.GetValue(side);
            // Reports from before DCM kept the groups say nothing of a base.
            if (groups == null) continue;
            for (int i = 0; i < names.Count && i < kinds.Length && i < groups.Count; i++)
                found.Add(new BaseDamageRules.Loss { Name = names[i], Kind = kinds[i], Group = groups[i], Ours = ours });
        }
        return found;
    }

    // When the runway is repaired. The campaign's own time where it still
    // stands for this battle (DCM rounds the report's hours); else the hours
    // from the report.
    private static string Until(object state, object report, BaseDamageRules.Hit hit)
    {
        var then = (DateTime)reportAt.GetValue(report);
        var until = then.AddHours(hit.Hours);
        if (hit.Hours < 1) return null;
        object field = ((IEnumerable)bases.GetValue(definition.GetValue(state))).Cast<object>().FirstOrDefault(b => (string)baseName.GetValue(b) == hit.Field);
        if (field != null && ((Dictionary<string, DateTime>)runways.GetValue(state)).TryGetValue((string)baseId.GetValue(field), out DateTime kept) && Math.Abs((kept - until).TotalHours) <= 0.51) until = kept;
        return At(until);
    }

    // Around MessageLog.OfHisCommand(state, message), DCM's "my command" filter
    // of the messages. It takes a message with a report for the player's own, so
    // it must not learn of the strikes' reports: other commanders strike too.
    private static bool filtering;
    internal static void BeforeOfHisCommand() => filtering = true;
    internal static void AfterOfHisCommand() => filtering = false;

    // Postfix on MessageLog.ReportOf(state, message): DCM marks the battle's
    // own message with the battle, but not the one about the runway, sent at
    // the same moment, nor any message about a strike.
    internal static void AfterReportOf(object __0, object __1, ref object __result)
    {
        if (!Report.On || __result != null || __0 == null || __1 == null) return;
        try
        {
            string text = (string)messageText.GetValue(__1);
            if (text == null || (int)messageEngagement.GetValue(__1) != 0) return;
            var when = (DateTime)messageAt.GetValue(__1);
            var list = (IList)reports.GetValue(__0);
            if (text.IndexOf(BaseDamageRules.StrikeMark, StringComparison.Ordinal) >= 0)
            {
                if (!filtering) __result = StrikeReport(list, text, when);
                return;
            }
            var hit = BaseDamageRules.Read(text);
            if (hit == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
                if (Math.Abs(((DateTime)reportAt.GetValue(list[i]) - when).TotalMinutes) < 1 && playerSide.GetValue(list[i], null) != null && Hits(list[i]).Any(h => BaseDamageRules.Same(h, hit)))
                {
                    __result = list[i];
                    return;
                }
        }
        catch (Exception ex) { Report.Stop(ex); }
    }

    // The report of the strike a message tells of. Two flights can strike one
    // base in the same minute with the same result, so the flight's name decides.
    private static object StrikeReport(IList list, string text, DateTime when)
    {
        object found = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            object report = list[i];
            if (!(strike.GetValue(report) is string told) || Math.Abs(((DateTime)reportAt.GetValue(report) - when).TotalMinutes) >= 1 || playerSide.GetValue(report, null) == null
                || !BaseDamageRules.TellsOf(text, told, (string)strikeOn.GetValue(report), (bool)siteStrike.GetValue(report))) continue;
            object facts = strikeFacts.GetValue(report);
            if (facts != null && strikeFlight.GetValue(facts) is string flight && text.StartsWith(flight + ": ", StringComparison.Ordinal)) return report;
            found = found ?? report;
        }
        return found;
    }

    // ------------------------------------------------ the map

    private static MethodInfo tick, describe, labelLine, badgeOf, cutOf, repairedAt;
    private static PropertyInfo inBattle;
    private static FieldInfo uiLayer, layerPanel, layerSim, layerMarkers, simState, mBase, mAirfield, mRoot, mLabel, mName, mHolders, placeId, seaLanes, depotDamage;

    // Everything drawn for one base marker of DCM's.
    private sealed class Drawn
    {
        internal string Base, Airfield, Line, Tip, Holders;
        internal TextBlock Text;
        internal FrameworkElement Cross;
    }

    private static readonly ConditionalWeakTable<object, Drawn> drawn = new ConditionalWeakTable<object, Drawn>();
    private static double nextLook;
    private static double Clock => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    private static void BindMap(Assembly a)
    {
        var state = Api.Type(a, Core + "State.CampaignState");
        var sim = Api.Type(a, Core + "Sim.CampaignSim");
        var place = Api.Type(a, Core + "Data.BaseDefinition");
        var layer = Api.Type(a, Ui + "Map.BaseLayer");
        var marker = layer.GetNestedType("Marker", Api.All) ?? throw new MissingMemberException("captured BaseLayer.Marker");
        var depots = Api.Type(a, Core + "Sim.DepotStrikes");

        var ui = Api.Type(a, Ui + "CampaignUI");
        tick = M(ui, "Tick", false, typeof(void), Type.EmptyTypes);
        uiLayer = F(ui, "_baseLayer", layer);
        inBattle = Api.Type(a, "DynamicCampaignMod.Game.Battle.BattleSession").GetProperty("Active", Api.All);
        if (inBattle?.PropertyType != typeof(bool) || !inBattle.GetGetMethod(true).IsStatic) throw new MissingMemberException("captured BattleSession.Active");
        describe = M(layer, "Describe", false, typeof(string), marker);
        labelLine = M(layer, "LabelLine", true, typeof(TextBlock), typeof(string), typeof(float), typeof(int), typeof(bool));
        badgeOf = M(layer, "BadgeOf", true, typeof(FrameworkElement), typeof(string), typeof(HorizontalAlignment), typeof(VerticalAlignment), typeof(string));
        cutOf = M(depots, "CutOf", true, typeof(double), state, typeof(string));
        repairedAt = M(depots, "RepairedAt", true, typeof(DateTime?), state, typeof(string));
        layerPanel = F(layer, "_layer");
        layerSim = F(layer, "_sim", sim);
        layerMarkers = F(layer, "_markers", typeof(List<>).MakeGenericType(marker));
        simState = F(sim, "State", state);
        mBase = F(marker, "Base", place);
        mAirfield = F(marker, "Airfield", place);
        mRoot = F(marker, "Root", typeof(FrameworkElement));
        mLabel = F(marker, "Label", typeof(FrameworkElement));
        mName = F(marker, "Name", typeof(TextBlock));
        mHolders = F(marker, "Holders", typeof(string));
        placeId = F(place, "id", typeof(string));
        seaLanes = F(state, "SeaLanes");
        depotDamage = F(seaLanes.FieldType, "DepotDamage");
        if (!typeof(IDictionary).IsAssignableFrom(depotDamage.FieldType)) throw new MissingMemberException("captured " + seaLanes.FieldType.Name + ".DepotDamage");
    }

    // What is broken at one marker's place: the base and the airfield beside it.
    internal struct Damage
    {
        internal double RunwayHours, Cut;
        internal string RunwayUntil, DepotUntil;
        internal string Line => BaseDamageRules.MapLine(RunwayHours, Cut);
        internal string Tip => BaseDamageRules.Tip(RunwayUntil, Cut, DepotUntil);
    }

    internal static Damage DamageAt(object state, string place, string airfield)
    {
        var found = new Damage();
        var today = (DateTime)now.GetValue(state);
        var broken = (Dictionary<string, DateTime>)runways.GetValue(state);
        var depots = (IDictionary)depotDamage.GetValue(seaLanes.GetValue(state));
        if (broken.Count == 0 && depots.Count == 0) return found;
        foreach (string id in new[] { place, airfield })
        {
            if (id == null) continue;
            if (broken.TryGetValue(id, out DateTime until) && (until - today).TotalHours > found.RunwayHours)
            {
                found.RunwayHours = (until - today).TotalHours;
                found.RunwayUntil = At(until, today);
            }
            if (found.Cut > 0 || !depots.Contains(id)) continue;
            if (repairedAt.Invoke(null, new[] { state, id }) is DateTime mended)
            {
                found.Cut = (double)cutOf.Invoke(null, new[] { state, id });
                found.DepotUntil = At(mended, today);
            }
        }
        return found;
    }

    private static string Id(object place) => place == null ? null : (string)placeId.GetValue(place);

    // Postfix on CampaignUI.Tick(), which refreshes DCM's base markers, but not
    // during a battle; twice a second is enough here. No hook on BaseLayer itself: compiling one runs
    // its static constructor, which makes brushes, long before the game's UI
    // library is up.
    internal static void AfterTick(object __instance)
    {
        if (!Map.On || Clock < nextLook) return;
        nextLook = Clock + 0.5;
        try
        {
            if ((bool)inBattle.GetValue(null, null)) return;
            object layer = uiLayer.GetValue(__instance);
            if (layer == null || layerPanel.GetValue(layer) == null) return;
            object state = simState.GetValue(layerSim.GetValue(layer));
            foreach (object marker in (IEnumerable)layerMarkers.GetValue(layer))
            {
                if (!drawn.TryGetValue(marker, out Drawn have))
                    drawn.Add(marker, have = new Drawn { Base = Id(mBase.GetValue(marker)), Airfield = Id(mAirfield.GetValue(marker)) });
                var damage = DamageAt(state, have.Base, have.Airfield);
                string line = damage.Line, tip = damage.Tip, holders = (string)mHolders.GetValue(marker);
                if (line != have.Line) Draw(marker, have, line);
                // DCM writes the tooltip anew when the base changes hands or its
                // defences change, each time with a new string in Holders (its
                // text can be the same as before).
                if (tip == have.Tip && (tip == null || ReferenceEquals(holders, have.Holders))) continue;
                have.Tip = tip;
                have.Holders = holders;
                string own = (string)describe.Invoke(layer, new[] { marker });
                ((FrameworkElement)mRoot.GetValue(marker)).ToolTip = tip == null ? own : own + "\n" + tip;
            }
        }
        catch (Exception ex) { Map.Stop(ex); }
    }

    // A closed runway is marked with a yellow cross; the line has its colour.
    private const string Cross = "M 1.5 1.5 L 8.5 8.5 M 8.5 1.5 L 1.5 8.5";
    private static SolidColorBrush yellow;

    private static void Draw(object marker, Drawn have, string line)
    {
        have.Line = line;
        if (have.Text == null)
        {
            if (line == null) return;
            if (yellow == null) yellow = new SolidColorBrush(Color.FromArgb(255, 255, 208, 64));
            // Both as DCM makes its own: a second line under a base's name,
            // a badge in a corner of its symbol (the bottom left one is free).
            bool right = ((TextBlock)mName.GetValue(marker)).HorizontalAlignment == HorizontalAlignment.Right;
            have.Text = (TextBlock)labelLine.Invoke(null, new object[] { line, 10f, 40, right });
            have.Text.Foreground = yellow;
            ((Panel)mLabel.GetValue(marker)).Children.Add(have.Text);
            have.Cross = (FrameworkElement)badgeOf.Invoke(null, new object[] { Cross, HorizontalAlignment.Left, VerticalAlignment.Bottom, "Struck" });
            if (have.Cross is Border border && border.Child is Path path) { path.Stroke = yellow; path.StrokeThickness = 2f; }
            var symbol = ((Panel)mRoot.GetValue(marker)).Children.OfType<Grid>().First();
            symbol.Children.Add(have.Cross);
        }
        if (line != null) have.Text.Text = line;
        have.Text.Visibility = have.Cross.Visibility = line == null ? Visibility.Collapsed : Visibility.Visible;
    }
}
