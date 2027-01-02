using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// The press, the staff's memos and the medals' paperwork of Global Command
// Operations in 2028. Dynamic Campaign Mod (DCM) has newspapers for its own four
// sides only, so neither side of GCO ever had one; its memo "Who gets the credit"
// came five times in five days; two memos are about a Soviet chess champion; and
// its medals are signed for the Queen, the Supreme Soviet and the Defense Agency.
//
// When DCM has read one of MNO's campaigns, the campaign gets its own copy of the
// book of events and of the medals, with MNO's newspapers (PressText.cs) and these
// words in it. DCM's own books, its other campaigns and every save stay as they are.
internal static class WorldPress
{
    private const string HarmonyId = "io.github.sest-hobby.world-press";
    private const string Feature = "GCO newspapers and memos";
    private const string Retained = "GCO has no newspaper and keeps Dynamic Campaign Mod's own memos";
    internal const int CreditPerWar = 2;
    internal const double CreditGapDays = 14;
    private static MethodInfo fromText, adjective, country, nationName, clone;
    private static FieldInfo id, sides, sideId, newspaper, eventBook, awardBook, events, eventId, maxPerWar, gapDays, navies;
    private static FieldInfo[] press, navyTexts;
    private static Type bookType;
    private static MethodInfo validate;
    private static object made, madeFrom, medals, medalsFrom;
    private static bool installed, stopped;

    internal static readonly string[][] Words =
    {
        new[] { "Her Majesty the Queen", "His Majesty the King" },
        new[] { "Japan Defense Agency", "Ministry of Defense of Japan" }, new[] { "Director General of the Defense Agency", "Minister of Defense" },
        new[] { "Union of Soviet Socialist Republics", "Russian Federation" }, new[] { "By decree of the Presidium of the Supreme Soviet of the USSR", "By decree of the President of the Russian Federation" },
        new[] { "Secretary of the Presidium of the Supreme Soviet", "Minister of Defence" },
        new[] { "Council of State of the Polish People's Republic", "President of the Republic of Poland" }, new[] { "Polish People's Republic", "Republic of Poland" },
        new[] { "People's Republic of Bulgaria", "Republic of Bulgaria" }, new[] { "By decree of the Presidium of the National Assembly", "By decree of the President of the Republic" },
        new[] { "Socialist Republic of Romania", "Romania" }, new[] { "By decree of the Council of State", "By decree of the President of Romania" },
    };

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, a => { if (Bind(a)) Install(); }, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO newspapers unavailable; " + Retained, ex);
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, Feature) is string refused)
        {
            Api.Log("GCO newspapers not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string name) => Api.Type(a, "DynamicCampaignMod.Core." + name);
        FieldInfo F(Type t, string name, Type type = null) => WorldScore.F(t, name, type);
        Type text = typeof(string), plan = D("Data.CampaignDefinition"), side = D("Data.SideDefinition"), one = D("Data.EventDefinition"), awards = D("Data.AwardBook");
        bookType = D("Data.EventBook");
        fromText = plan.GetMethods(Api.All).Single(m => m.Name == "FromText" && m.IsStatic && m.ReturnType == plan);
        id = F(plan, "id", text); sides = F(plan, "sides"); eventBook = F(plan, "eventBook", bookType); awardBook = F(plan, "awards", awards);
        sideId = F(side, "id", text); newspaper = F(side, "newspaper", text);
        events = F(bookType, "events"); eventId = F(one, "id", text); maxPerWar = F(one, "maxPerWar", typeof(int)); gapDays = F(one, "gapDays", typeof(double));
        press = new[] { "newsPacing", "papers", "stories", "navies" }.Select(n => F(bookType, n)).ToArray();
        validate = Api.Method(bookType, "Validate", typeof(void), text);
        navies = F(awards, "navies"); Type navy = D("Data.NavyAwards");
        navyTexts = new[] { "issuer", "issuance", "signatory" }.Select(n => F(navy, n, text)).ToArray();
        adjective = Api.Method(D("Sim.Story"), "Adjective", text, text);
        country = Api.Method(D("Sim.Events.EventTriggers"), "Country", text, text);
        nationName = Api.Method(D("Sim.CareerRecord"), "NationName", text, text);
        clone = typeof(object).GetMethod("MemberwiseClone", Api.All);
        foreach (var list in new[] { sides, events, press[1], press[2], navies })
            if (!typeof(IList).IsAssignableFrom(list.FieldType)) throw new MissingMemberException("captured list " + list.Name);
        if (!typeof(IDictionary).IsAssignableFrom(press[3].FieldType)) throw new MissingMemberException("captured EventBook.navies");
        return true;
    }

    internal static void Install()
    {
        if (fromText == null || installed || stopped) return;
        Api.Postfix(fromText, typeof(WorldPress), nameof(AfterRead), HarmonyId);
        foreach (var m in new[] { adjective, country, nationName }) Api.Postfix(m, typeof(WorldPress), nameof(AfterName), HarmonyId);
        installed = true;
        Api.Log("GCO newspapers installed: \"" + PressText.BluePaper + "\" and \"" + PressText.RedPaper + "\"");
    }

    // Postfix on CampaignDefinition.FromText.
    internal static void AfterRead(object __result)
    {
        if (stopped || __result == null) return;
        try
        {
            if (!GcoCampaigns.Is(id.GetValue(__result) as string)) return;
            object book = eventBook.GetValue(__result);
            if (book != null && ((IList)events.GetValue(book)).Count > 0)
            {
                if (made == null || madeFrom != book) { made = Ours(book); madeFrom = book; }
                eventBook.SetValue(__result, made);
                foreach (object s in (IList)sides.GetValue(__result))
                    if (string.IsNullOrEmpty(newspaper.GetValue(s) as string)) newspaper.SetValue(s, (string)sideId.GetValue(s) == "red" ? PressText.RedPaper : PressText.BluePaper);
            }
            object paperwork = awardBook.GetValue(__result);
            if (paperwork != null)
            {
                if (medals == null || medalsFrom != paperwork) { medals = Today(paperwork); medalsFrom = paperwork; }
                awardBook.SetValue(__result, medals);
            }
        }
        catch (Exception ex) { Stop(ex is TargetInvocationException t ? t.InnerException : ex); }
    }

    private static object Ours(object book)
    {
        object copy = clone.Invoke(book, null);
        Type convert = Type.GetType("Newtonsoft.Json.JsonConvert, Newtonsoft.Json", true);
        object ours = Api.Method(convert, "DeserializeObject", typeof(object), typeof(string), typeof(Type)).Invoke(null, new object[] { PressText.Json, bookType });
        foreach (var field in press) field.SetValue(copy, field.GetValue(ours));
        var list = (IList)Activator.CreateInstance(events.FieldType);
        foreach (object e in (IList)events.GetValue(book))
        {
            string name = (string)eventId.GetValue(e);
            if (name.StartsWith("the_chess_match_in_reykjavik", StringComparison.Ordinal)) continue;
            object mine = e;
            if (name == "who_gets_the_credit")
            {
                mine = clone.Invoke(e, null);
                int most = (int)maxPerWar.GetValue(e);
                maxPerWar.SetValue(mine, most > 0 ? Math.Min(most, CreditPerWar) : CreditPerWar);
                gapDays.SetValue(mine, Math.Max(CreditGapDays, (double)gapDays.GetValue(e)));
            }
            list.Add(mine);
        }
        events.SetValue(copy, list);
        validate.Invoke(copy, new object[] { "MNO's newspapers" });
        return copy;
    }

    private static object Today(object book)
    {
        object copy = clone.Invoke(book, null);
        var list = (IList)Activator.CreateInstance(navies.FieldType);
        foreach (object n in (IList)navies.GetValue(book))
        {
            object mine = clone.Invoke(n, null);
            foreach (var field in navyTexts)
                if (field.GetValue(n) is string said) field.SetValue(mine, Words.Aggregate(said, (s, w) => s.Replace(w[0], w[1])));
            list.Add(mine);
        }
        navies.SetValue(copy, list);
        return copy;
    }

    // Postfix on DCM's words for a nation: one Germany, in GCO.
    internal static void AfterName(ref string __result)
    {
        if (GroundNames.Today && __result != null && __result.StartsWith("West German", StringComparison.Ordinal)) __result = __result.Substring(5);
    }
}
