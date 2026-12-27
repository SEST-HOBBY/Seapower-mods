using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// What a battle did to an air base (BaseDamage.cs, BaseDamageRules.cs), with
// the hooks installed on the real DynamicCampaignMod.dll and the shipped GCO
// campaign: DCM's own report window is made for reports built here, first as
// DCM ships it and then with the hook, DCM's own message log is asked for the
// report behind a message, and its own strike code breaks the runways and the
// depot the map part reads. The brushes and paths of the game's UI library and
// the unit pictures are stand-ins, so what the map draws is only seen in the
// game.
// Usage: BaseDamageTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> [a save]
// With a save, every report in it is opened both ways and those that change are printed.
static class BaseDamageTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static StringWriter log;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static object Get(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType)
        {
            if (t.GetField(name, All) is FieldInfo f) return f.GetValue(value);
            if (t.GetProperty(name, All) is PropertyInfo p) return p.GetValue(value, null);
        }
        throw new MissingMemberException(value.GetType().FullName, name);
    }
    static void Set(object value, string name, object to)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType)
        {
            if (t.GetField(name, All) is FieldInfo f) { f.SetValue(value, to); return; }
            if (t.GetProperty(name, All) is PropertyInfo p) { p.GetSetMethod(true).Invoke(value, new[] { to }); return; }
        }
        throw new MissingMemberException(value.GetType().FullName, name);
    }
    static object New(string type) => Activator.CreateInstance(T(type), true);
    static object Named(string type, string name) => Enum.Parse(T(type), name);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Where(x => x.Name == method && x.GetParameters().Length >= args.Length && x.GetParameters().Skip(args.Length).All(p => p.IsOptional) &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType : p.ParameterType.IsInstanceOfType(a)).All(ok => ok)).OrderBy(x => x.GetParameters().Length).First();
        try { return m.Invoke(on is Type ? null : on, args.Concat(m.GetParameters().Skip(args.Length).Select(p => p.DefaultValue)).ToArray()); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static List<object> Items(object list) => ((IEnumerable)list).Cast<object>().ToList();

    // Answers every question with nothing, or with a plain unit.
    sealed class Blank : RealProxy
    {
        internal Blank(string type) : base(T(type)) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var returns = ((MethodInfo)call.MethodBase).ReturnType;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "";
            object value = call.MethodBase.Name == "Ship" ? New("Core.Data.ShipSpec") : call.MethodBase.Name == "Aircraft" ? New("Core.Data.AircraftSpec")
                : call.MethodBase.Name == "Weapon" ? New("Core.Data.WeaponSpec") : returns == typeof(string) ? unit
                : returns.IsValueType && returns != typeof(void) ? Activator.CreateInstance(returns) : null;
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }
    static object BlankOf(string type) => new Blank(type).GetTransparentProxy();
    static bool Nothing() => false;

    static object definition, state, sim;
    static readonly DateTime Noon = new DateTime(2028, 10, 1, 12, 0, 0, DateTimeKind.Utc);
    const string Blue = "med_sigonella_nas_sigonella", Red = "afr_dza_oum_el_bouaghi";

    static object BaseOf(string id) => Items(Get(definition, "bases")).Single(b => (string)Get(b, "id") == id);
    static string NameOf(string id) => (string)Get(BaseOf(id), "name");

    static object Simulation(object of)
    {
        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        return T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { of, nav, BlankOf("Core.Data.IUnitCatalog") });
    }

    static void War()
    {
        state = New("Core.State.CampaignState");
        Set(state, "Definition", definition); Set(state, "PlayerSideId", "blue"); Set(state, "Now", Noon);
        var owner = (IDictionary)Get(state, "BaseOwner");
        foreach (object b in Items(Get(definition, "bases"))) owner[(string)Get(b, "id")] = (string)Get(b, "side");
        sim = Simulation(state);
    }

    // ---- The report ------------------------------------------------------

    static string RunwayText(string field, string whose, bool destroyed, double hours, int aboard) =>
        (string)Call(T("Core.Sim.BattleFields"), "RunwayText", field, whose, destroyed, hours, aboard);

    static int engagement = 100;
    // A played battle won by the player; the losses as "name|kind|group", the player's with a "+" in front.
    static object Battle(IEnumerable<string> after, params string[] losses)
    {
        object report = New("Core.State.BattleReport");
        Set(report, "EngagementId", ++engagement); Set(report, "Where", "20 nm from " + NameOf(Red)); Set(report, "At", Noon); Set(report, "PlayerSideId", "blue"); Set(report, "Hours", 0.4);
        foreach (string side in new[] { "blue", "red" })
        {
            object result = New("Core.State.SideResult");
            Set(result, "SideId", side); Set(result, "Victory", side == "blue"); Set(result, "LostKinds", "");
            foreach (string list in new[] { "LostUnits", "LostNations", "LostValues", "LostNames", "LostGroups", "PresentUnits" }) Set(result, list, Activator.CreateInstance(result.GetType().GetField(list, All).FieldType));
            foreach (var loss in losses.Where(l => l.StartsWith("+") == (side == "blue")).Select(l => l.TrimStart('+').Split('|')))
            {
                ((IList)Get(result, "Lost")).Add(loss[0]);
                Set(result, "LostKinds", (string)Get(result, "LostKinds") + loss[1]);
                ((IList)Get(result, "LostGroups")).Add(loss[2].Length == 0 ? null : loss[2]);
                foreach (string list in new[] { "LostUnits", "LostNations", "LostValues", "LostNames" }) ((IList)Get(result, list)).Add(null);
            }
            ((IDictionary)Get(report, "Sides"))[side] = result;
        }
        foreach (string line in after) ((IList)Get(report, "AfterBattle")).Add(line);
        ((IList)Get(state, "Reports")).Add(report);
        return report;
    }

    // DCM's own window on a report.
    static object Window(object world, object report)
    {
        var make = T("UI.Report.BattleReportViewModel").GetConstructors(All).Single(c => !c.IsStatic);
        var args = make.GetParameters().Select(p => p.Name == "sim" ? world : p.Name == "report" ? report : p.Name == "pictures" ? BlankOf("UI.Strategy.IFleetPictures") : null).ToArray();
        try { return make.Invoke(args); }
        catch (TargetInvocationException ex) { throw new Exception("DCM's report window: " + ex.InnerException, ex.InnerException); }
    }
    static string Page(object window) => Get(window, "Stamp") + "\n" + Get(window, "ResultText") + "\n" + Get(window, "EffectTitle");
    static void Armed(bool on) { foreach (string part in new[] { "Report", "Map" }) Set(R("BaseDamage").GetField(part, All).GetValue(null), "On", on); }
    static void Running(string when)
    {
        foreach (string part in new[] { "Report", "Map" })
            Check((bool)Get(R("BaseDamage").GetField(part, All).GetValue(null), "On"), when + ": the " + part + " part keeps running:\n" + log);
    }
    static void Shows(object report, string page, string why)
    {
        string now = Page(Window(sim, report));
        Check(now == page, why + ":\n" + now + "\n--- expected\n" + page);
        Running(why);
    }

    static void Reports()
    {
        string red = NameOf(Red), blue = NameOf(Blue);
        object bouaghi = Battle(new[] { "Lancer 9 landed at " + blue + " in the battle: based there now.", RunwayText(red, "the enemy's", true, 48, 0) },
            "Su-30SM (Flight 129)|A|Flight 129", "2S3M Akatsiya|L|" + red + " defences", "SA-20B Gargoyle Site|L|" + red + " defences", "SA-20B Gargoyle Site|L|" + red + " defences", "Unidentified vehicle|L|");
        Armed(false);
        Check(Page(Window(sim, bouaghi)) == "VICTORY\n\n1. (S) EFFECT:", "DCM's front page says nothing of the runway: " + Page(Window(sim, bouaghi)));
        Armed(true);
        Shows(bouaghi, "VICTORY\nRUNWAY OUT 48 H\n1. (S) RESULT:\n1.1 " + red + " was destroyed: runway out for 48 h, until 3 Oct 12:00Z.\n1.2 Lost there: 2S3M Akatsiya, 2 × SA-20B Gargoyle Site.\n2. (S) EFFECT:", "a base destroyed");
        Check(((string)Get(Window(sim, bouaghi), "ResultVisibility").ToString()) == "Visible", "the paragraph shows");

        // DCM rounds the hours in its line; the campaign has the time itself.
        object light = Battle(new[] { RunwayText(blue, "ours", false, 20.4, 0) }, "+F-35A (parked at " + blue + ")|A|" + blue, "+F-35A (parked at " + blue + ")|A|" + blue, "+F-35A (Jester 5)|A|Jester 5");
        Set(light, "Landing", "The landing went in.");
        Call(T("Core.Sim.BaseStrikes"), "RunwayOutFor", state, BaseOf(Blue), 20.4);
        Shows(light, "VICTORY\nOUR RUNWAY OUT 20 H\n1. (S) RESULT:\n1.1 Our " + blue + " was hit: runway out for 20 h, until 2 Oct 08:24Z.\n1.2 Lost there: 2 aircraft on the ground.\n1.3 The landing went in.\n2. (S) EFFECT:", "our own base hit, beside DCM's own line");
        Shows(Battle(new[] { RunwayText(blue, "ours", true, 48, 5) }, "+F-35A (parked at " + blue + ")|A|" + blue), "VICTORY\nOUR RUNWAY OUT 48 H\n1. (S) RESULT:\n1.1 Our " + blue + " was destroyed: runway out for 48 h, until 3 Oct 12:00Z.\n1.2 Lost there: 5 aircraft on the ground.\n2. (S) EFFECT:", "DCM's count of the aircraft lost with a field");
        Shows(Battle(new[] { RunwayText("Meknes Air Base (Bassatine)", "the enemy's", false, 0.3, 0), RunwayText(red, "the enemy's", false, 6, 0) }), "VICTORY\n2 RUNWAYS OUT\n1. (S) RESULT:\n1.1 Meknes Air Base (Bassatine) was hit: runway out for under an hour.\n1.2 " + red + " was hit: runway out for 6 h, until 1 Oct 18:00Z.\n2. (S) EFFECT:", "two bases, one with brackets in its name");
        Check(Page(Window(sim, Battle(new[] { RunwayText(blue, "ours", false, 6, 0), RunwayText(red, "the enemy's", false, 6, 0) }))).StartsWith("VICTORY\nRUNWAYS OUT ON BOTH SIDES\n"), "both sides");
        Shows(Battle(new string[0], "S-400|L|" + red + " defences", "+SAMP-T SAM Site|L|" + blue + " defences"), "VICTORY\n1. (S) RESULT:\n1.1 Destroyed at " + red + ": S-400.\n1.2 We lost at " + blue + ": SAMP-T SAM Site.\n2. (S) EFFECT:", "defences lost, no runway: no word on the stamp");

        // What must stay as DCM has it.
        foreach (var quiet in new Dictionary<string, object> {
            ["a battle at sea"] = Battle(new[] { "The enemy lost 2 aircraft to fuel after the battle." }, "Kashtan (12), Krivak-class|S|Red SAG"),
            ["a report from before DCM kept the groups"] = Old(Battle(new string[0], "S-400|L|" + red + " defences")),
            ["a strike DCM settled"] = Strike(Battle(new[] { RunwayText(red, "the enemy's", true, 48, 0) })) })
        {
            Armed(false); string before = Page(Window(sim, quiet.Value));
            Armed(true); Shows(quiet.Value, before, quiet.Key + " stays");
        }
        // A later DCM that says it itself.
        object later = Battle(new[] { RunwayText(red, "the enemy's", true, 48, 0) });
        Set(later, "Landing", "Its runway is out for two days.");
        Shows(later, "VICTORY\n1. (S) RESULT:\n1.1 Its runway is out for two days.\n2. (S) EFFECT:", "a page that already speaks of the runway stays");
    }
    static object Old(object report) { foreach (object side in ((IDictionary)Get(report, "Sides")).Values) Set(side, "LostGroups", null); return report; }
    static object Strike(object report)
    {
        Set(report, "Strike", "Air strike on " + NameOf(Red)); Set(report, "StrikeOn", NameOf(Red)); Set(report, "Striker", "blue");
        object facts = New("Core.State.StrikeFacts");
        Set(facts, "Done", "its runway out"); Set(facts, "RunwayHours", 48.0); ((IList)Get(facts, "RunwayFields")).Add(NameOf(Red));
        Set(report, "StrikeFacts", facts);
        return report;
    }

    // ---- The message -----------------------------------------------------

    static void Messages()
    {
        var find = T("Core.Sim.MessageLog").GetMethod("ReportOf", All);
        string red = NameOf(Red);
        Func<string, DateTime, int, object> message = (text, at, battle) => { object m = New("Core.State.SideMessage"); Set(m, "Text", text); Set(m, "At", at); Set(m, "SideId", "blue"); Set(m, "Engagement", battle); return m; };
        ((IList)Get(state, "Reports")).Clear();
        object report = Battle(new[] { RunwayText(red, "the enemy's", true, 48, 2) }), other = Battle(new[] { RunwayText(red, "the enemy's", false, 12, 0) });
        object told = message(RunwayText(red, null, true, 48, 2), Noon, 0);
        Armed(false); Check(find.Invoke(null, new[] { state, told }) == null, "DCM's message about the runway opens nothing");
        Armed(true);
        Check(find.Invoke(null, new[] { state, told }) == report, "it opens the battle's report");
        Check(find.Invoke(null, new[] { state, message(RunwayText(red, null, false, 12, 0), Noon, 0) }) == other, "each its own");
        Check(find.Invoke(null, new[] { state, message(RunwayText(red, null, true, 48, 2), Noon.AddHours(3), 0) }) == null, "not one of another time");
        Check(find.Invoke(null, new[] { state, message("Flight 3: airborne.", Noon, 0) }) == null, "other messages open nothing");
        Check(find.Invoke(null, new[] { state, message("Victory: +18 points.", Noon, (int)Get(other, "EngagementId")) }) == other, "DCM's own link stays");
        Check(find.Invoke(null, new object[] { state, null }) == null, "no message, no report");
        Running("messages");
    }

    // ---- The map ---------------------------------------------------------

    static object MapDamage(string place, string airfield) => Call(R("BaseDamage"), "DamageAt", state, place, airfield);
    static void Marks(string place, string airfield, string line, string tip, string why)
    {
        object damage = MapDamage(place, airfield);
        Check((string)Get(damage, "Line") == line && (string)Get(damage, "Tip") == tip, why + ": " + (Get(damage, "Line") ?? "nothing") + " / " + (Get(damage, "Tip") ?? "nothing"));
    }

    static void MapMarks()
    {
        War();
        Armed(true);
        // A naval base with its airfield, a depot, and an airfield by itself.
        object port = Items(Get(definition, "bases")).First(b => (bool)Get(b, "depot") && Call(definition, "ColocatedAirfield", b) != null && Call(state, "IsDepot", b) is true);
        string harbour = (string)Get(port, "id"), beside = (string)Get(Call(definition, "ColocatedAirfield", port), "id");
        Marks(Red, null, null, null, "a whole base has no mark");
        Call(T("Core.Sim.BaseStrikes"), "RunwayOutFor", state, BaseOf(Red), 48.0);
        Marks(Red, null, "RUNWAY OUT 48 H", "Runway out until 3 Oct 12:00Z: no aircraft take off there.", "a runway");
        Marks(harbour, beside, null, null, "only that one");
        Call(T("Core.Sim.BaseStrikes"), "RunwayOutFor", state, BaseOf(beside), 6.0);
        Marks(harbour, beside, "RUNWAY OUT 6 H", "Runway out until 18:00Z: no aircraft take off there.", "the airfield beside a port");
        Call(T("Core.Sim.DepotStrikes"), "Hit", state, port, 48.0); Call(T("Core.Sim.DepotStrikes"), "Hit", state, port, 48.0);
        Marks(harbour, beside, "RUNWAY OUT 6 H · DEPOT −50 %", "Runway out until 18:00Z: no aircraft take off there.\nDepot output −50 % until 3 Oct 12:00Z.", "with its depot");

        Set(state, "Now", Noon.AddHours(47.8));
        Marks(Red, null, "RUNWAY OUT <1 H", "Runway out until 12:00Z: no aircraft take off there.", "nearly mended");
        Set(state, "Now", Noon.AddHours(48));
        Marks(Red, null, null, null, "mended"); Marks(harbour, beside, null, null, "all of it");
        Running("the map");
    }

    // ---- A save ----------------------------------------------------------

    static string Saved(string file)
    {
        string json = File.ReadAllText(file);
        // A war with the player's own Red and Blue has an id of its own.
        Set(definition, "id", System.Text.RegularExpressions.Regex.Match(json, "\"CampaignId\":\"([^\"]+)\"").Groups[1].Value);
        var a = new object[] { json, definition, null, null };
        object saved = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, a);
        Check(saved != null, "DCM reads the save: " + a[3]);
        object world = Simulation(saved);
        int changed = 0;
        string shown = "";
        foreach (object report in Items(Get(saved, "Reports")))
        {
            Armed(false); string before = Page(Window(world, report));
            Armed(true); string after = Page(Window(world, report));
            Running("report " + Get(report, "EngagementId"));
            if (before == after) continue;
            changed++;
            shown += "\n  report " + Get(report, "EngagementId") + " (" + Get(report, "Where") + ")\n    was: " + before.Replace("\n", "\n         ") + "\n    now: " + after.Replace("\n", "\n         ");
        }
        var find = T("Core.Sim.MessageLog").GetMethod("ReportOf", All);
        foreach (object message in Items(Get(saved, "Feed")).Where(m => ((string)Get(m, "Text") ?? "").Contains(" in the battle: its runway out")))
            shown += "\n  message \"" + Get(message, "Text") + "\" opens " + (find.Invoke(null, new[] { saved, message }) is object r ? "report " + Get(r, "EngagementId") : "nothing");
        state = saved;
        foreach (object b in Items(Get(definition, "bases")))
        {
            object beside = Call(definition, "ColocatedAirfield", b), damage = MapDamage((string)Get(b, "id"), beside == null ? null : (string)Get(beside, "id"));
            if (Get(damage, "Line") != null) shown += "\n  map: " + Get(b, "name") + ": " + Get(damage, "Line") + " / " + Get(damage, "Tip");
        }
        return "\n  " + changed + " of " + Items(Get(saved, "Reports")).Count + " reports in the save change:" + shown;
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        if (T("UI.Report.BattleReportViewModel").GetMethod("BuildPaper", All) == null)
        {
            Console.WriteLine("Base damage: this Dynamic Campaign Mod has no report paper and the feature stands down. 0 checks passed here.");
            return;
        }
        var console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string saved = "";
        try { saved = Run(args); }
        finally { Console.SetOut(console); }
        Console.WriteLine("Base damage: " + checks + " checks passed on Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + "'s own report window, message log and strike code; stand-in brushes and units, the map's drawing not run, no PC gameplay claim." + saved);
    }

    static string Run(string[] args)
    {
        var stand = new HarmonyLib.Harmony("test.stand-ins");
        void Stub(MethodBase m) => stand.Patch(m, new HarmonyLib.HarmonyMethod(typeof(BaseDamageTests).GetMethod("Nothing", All)));
        Stub(T("UI.Report.ReportPaper").GetMethod("Ink", All));
        Stub(typeof(Noesis.Geometry).GetMethod("Parse", new[] { typeof(string) }));
        definition = Call(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
        Call(R("BaseDamage"), "Install", dcm);
        Running("installed");
        War(); Reports(); Messages(); MapMarks();
        return args.Length > 4 ? Saved(Path.GetFullPath(args[4])) : "";
    }
}
