using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Medals that have to be earned (owner, 2 Jan 2027). Dynamic Campaign Mod gives a
// Navy Cross for one capital ship sunk or for any win at two to one, also for
// battles the campaign settles by itself, and the same medal again at the next
// battle. Here MedalRules.cs decides which medal the deed is worth and how long
// until the same one may come again. What DCM would have given in points for
// promotion still reaches the service record, as a line of its own, so a career
// moves on at DCM's pace. DCM knows a merchant ship by civ_ms_ and civ_fv_ only, so
// a tanker counts as a capital ship; while a battle is judged every civ_ ship is one.
// MNO's own campaigns only. A fault leaves DCM's awards, with one log line.
internal static class Medals
{
    private const string HarmonyId = "io.github.sest-hobby.medals";
    private const string Feature = "medals in the GCO career";
    private const string Retained = "Dynamic Campaign Mod gives its medals as it does on its own";
    internal const string EventKind = "mno_medal", SeaEvent = "mno_sea";
    private static Type eventType, awardType;
    private static MethodInfo afterBattle, judge, judgeStrike, give, book, bookAward, capitalsFor, unitAwardFor, merchant;
    private static FieldInfo deedId, deedWhat, definition, definitionId, service, now, reports, reportId, reportSettled, engagement, engagementId, awards, events,
        shipIni, awardId, awardAt, awardPoints, awardNavy, eventAt, eventKind, eventText, eventPoints, definitionPoints,
        won, capitals, warships, enemyLost, ours, theirs;
    private static object battleOf; // the campaign whose battle is being judged
    private static bool settled, installed, stopped;

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, a => { if (Bind(a)) Install(); }, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("medals unavailable; " + Retained, ex);
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, Feature) is string refused)
        {
            Api.Log("medals not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string name) => Api.Type(a, "DynamicCampaignMod.Core." + name);
        FieldInfo F(Type t, string name, Type type = null) => WorldScore.F(t, name, type);
        Type text = typeof(string), whole = typeof(int), date = typeof(DateTime), yes = typeof(bool), real = typeof(double);
        Type all = D("Sim.Awards"), state = D("State.CampaignState"), record = D("State.ServiceRecord"), plan = D("Data.CampaignDefinition"),
            report = D("State.BattleReport"), battle = D("State.BattlePlan"), awardBook = D("Data.AwardBook"), award = D("Data.AwardDefinition");
        awardType = D("State.Award"); eventType = D("State.ServiceEvent");
        Type Nested(string name) => all.GetNestedType(name, Api.All) ?? throw new MissingMemberException("captured Awards." + name);
        Type deed = Nested("Deed"), facts = Nested("Facts");
        MethodInfo One(string name, int count, Type back)
        {
            var found = all.GetMethods(Api.All).Where(m => m.Name == name && m.IsStatic && m.GetParameters().Length == count && (back == null || m.ReturnType == back)).ToArray();
            return found.Length == 1 ? found[0] : throw new MissingMethodException("captured Awards." + name);
        }
        void Takes(MethodInfo m, params Type[] types)
        {
            var p = m.GetParameters();
            for (int i = 0; i < types.Length; i++)
                if (types[i] != null && p[i].ParameterType != types[i]) throw new MissingMethodException("captured Awards." + m.Name + " parameter " + i);
        }
        afterBattle = One("AfterBattle", 5, null); Takes(afterBattle, state, null, battle);
        judge = One("Judge", 2, deed); Takes(judge, facts, whole);
        judgeStrike = One("JudgeStrike", 2, deed); Takes(judgeStrike, facts, whole);
        give = One("Give", 8, awardType); Takes(give, state, text, text, text, whole, null, text, text);
        book = One("Book", 1, awardBook); Takes(book, state);
        capitalsFor = One("CapitalsFor", 1, whole); Takes(capitalsFor, whole);
        unitAwardFor = One("UnitAwardFor", 1, text); Takes(unitAwardFor, text);
        bookAward = Api.Method(awardBook, "Award", award, text);
        Type ship = D("Data.ShipSpec");
        merchant = ship.GetProperty("Merchant", Api.All)?.GetGetMethod(true) ?? throw new MissingMethodException("captured ShipSpec.Merchant");
        if (merchant.ReturnType != yes) throw new MissingMethodException("captured ShipSpec.Merchant's answer");
        shipIni = F(ship, "IniName", text);
        deedId = F(deed, "AwardId", text); deedWhat = F(deed, "What", text);
        won = F(facts, "Won", yes); capitals = F(facts, "CapitalsSunk", whole); warships = F(facts, "WarshipsSunk", whole); enemyLost = F(facts, "EnemyLost", whole);
        ours = F(facts, "OurStrength", real); theirs = F(facts, "TheirStrength", real);
        definition = F(state, "Definition", plan); definitionId = F(plan, "id", text); service = F(state, "Service", record); now = F(state, "Now", date); reports = F(state, "Reports");
        reportId = F(report, "EngagementId", whole); reportSettled = F(report, "AutoResolved", yes);
        engagement = F(battle, "Engagement"); engagementId = F(engagement.FieldType, "Id", whole);
        awards = F(record, "Awards"); events = F(record, "Events");
        awardId = F(awardType, "AwardId", text); awardAt = F(awardType, "At", date); awardPoints = F(awardType, "Points", whole); awardNavy = F(awardType, "NavyId", text);
        eventAt = F(eventType, "At", date); eventKind = F(eventType, "Kind", text); eventText = F(eventType, "Text", text); eventPoints = F(eventType, "Points", whole);
        definitionPoints = F(award, "points", whole);
        if (!typeof(IList).IsAssignableFrom(reports.FieldType) || !typeof(IList).IsAssignableFrom(awards.FieldType) || !typeof(IList).IsAssignableFrom(events.FieldType))
            throw new MissingMemberException("captured lists of the service record");
        return true;
    }

    internal static void Install()
    {
        if (afterBattle == null || installed || stopped) return;
        Api.Hooks(afterBattle, typeof(Medals), nameof(BeforeBattle), null, HarmonyId, nameof(BattleDone));
        Api.Postfix(merchant, typeof(Medals), nameof(AfterMerchant), HarmonyId);
        Api.Postfix(judge, typeof(Medals), nameof(AfterJudge), HarmonyId);
        Api.Postfix(judgeStrike, typeof(Medals), nameof(AfterJudgeStrike), HarmonyId);
        Api.Hooks(give, typeof(Medals), nameof(BeforeGive), null, HarmonyId);
        installed = true;
        Api.Log("medals installed: a battle has to be fought and won against the odds for the high ones, and the same medal does not come twice in a row");
    }

    private static bool Ours(object state) => !stopped && state != null && GcoCampaigns.Is(definitionId.GetValue(definition.GetValue(state)) as string);

    private static int Points(object state, string id) => id != null && bookAward.Invoke(book.Invoke(null, new[] { state }), new object[] { id }) is object award ? (int)definitionPoints.GetValue(award) : 0;

    private static void Note(object state, string kind, string what, int points)
    {
        object line = Activator.CreateInstance(eventType, true);
        eventAt.SetValue(line, now.GetValue(state)); eventKind.SetValue(line, kind); eventText.SetValue(line, what); eventPoints.SetValue(line, points);
        ((IList)events.GetValue(service.GetValue(state))).Add(line);
    }

    internal static void BeforeBattle(object __0, object __2)
    {
        battleOf = null;
        if (stopped) return;
        try
        {
            if (__2 == null || !Ours(__0)) return;
            settled = false;
            if (engagement.GetValue(__2) is object fought)
            {
                int id = (int)engagementId.GetValue(fought);
                foreach (object report in (IList)reports.GetValue(__0))
                    if ((int)reportId.GetValue(report) == id) settled = (bool)reportSettled.GetValue(report);
            }
            battleOf = __0;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // A finalizer: it also runs when DCM's own code throws.
    internal static void BattleDone() => battleOf = null;

    internal static void AfterMerchant(object __instance, ref bool __result)
    {
        if (!__result && battleOf != null && !stopped) __result = shipIni.GetValue(__instance) is string ini && ini.StartsWith("civ_", StringComparison.Ordinal);
    }

    internal static void AfterJudge(object __0, int __1, object __result) => Weigh(__0, __1, __result, false);
    internal static void AfterJudgeStrike(object __0, int __1, object __result) => Weigh(__0, __1, __result, true);

    private static void Weigh(object facts, int scale, object deed, bool strike)
    {
        if (battleOf == null || deed == null || stopped) return;
        try
        {
            string was = (string)deedId.GetValue(deed);
            string id = strike ? MedalRules.ForStrike(was, scale, (int)warships.GetValue(facts)) : MedalRules.ForBattle(was, new MedalRules.Battle
            {
                Won = (bool)won.GetValue(facts), Settled = settled, Scale = scale, CapitalsNeeded = (int)capitalsFor.Invoke(null, new object[] { scale }),
                Capitals = (int)capitals.GetValue(facts), Warships = (int)warships.GetValue(facts), EnemyLost = (int)enemyLost.GetValue(facts),
                Ours = (double)ours.GetValue(facts), Theirs = (double)theirs.GetValue(facts),
            });
            if (id == was) return;
            int Worth(string personal) => Points(battleOf, personal) + (strike ? 0 : Points(battleOf, (string)unitAwardFor.Invoke(null, new object[] { personal })));
            int left = Worth(was) - Worth(id);
            if (left < 0) return;
            deedId.SetValue(deed, id);
            if (left > 0) Note(battleOf, EventKind, "Noted for promotion: " + deedWhat.GetValue(deed), left);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // False: no medal now, its points go into the record as a line.
    internal static bool BeforeGive(object __0, string __1, ref string __2, string __6, ref object __result)
    {
        if (stopped) return true;
        try
        {
            if (!Ours(__0) || service.GetValue(__0) == null) return true;
            var given = ((IList)awards.GetValue(service.GetValue(__0))).Cast<object>().Where(a => (string)awardId.GetValue(a) == __1).ToList();
            var today = (DateTime)now.GetValue(__0);
            string kind = EventKind, line = "Noted for promotion: " + __2;
            bool wait;
            if (__1 == MedalRules.Sea)
            {
                int noted = ((IList)events.GetValue(service.GetValue(__0))).Cast<object>().Count(e => (string)eventKind.GetValue(e) == SeaEvent);
                int weeks = given.Count + noted + 1;
                int gap = given.Count == 0 ? weeks : noted == 0 ? 1 : (int)Math.Round((today - given.Max(a => (DateTime)awardAt.GetValue(a))).TotalDays / 7);
                wait = gap < MedalRules.SeaWeeks;
                int cut = __2 == null ? -1 : __2.IndexOf(" days ", StringComparison.Ordinal);
                if (cut > 0) __2 = weeks * 7 + __2.Substring(cut);
                kind = SeaEvent;
                line = __2;
            }
            else
            {
                int days = MedalRules.DaysApart(__1);
                wait = days > 0 && given.Any(a => (__6 == null || (string)awardNavy.GetValue(a) == __6) && (DateTime)awardAt.GetValue(a) <= today && (today - (DateTime)awardAt.GetValue(a)).TotalDays < days);
            }
            if (!wait) return true;
            int points = Points(__0, __1);
            Note(__0, kind, line, points);
            __result = Activator.CreateInstance(awardType, true);
            awardId.SetValue(__result, __1); awardAt.SetValue(__result, today); awardPoints.SetValue(__result, points);
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }
}
