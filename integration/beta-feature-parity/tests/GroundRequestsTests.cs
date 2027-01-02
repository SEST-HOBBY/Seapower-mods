using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// A division asked for in a Career (GroundRequests), on the real
// DynamicCampaignMod.dll with the shipped GCO campaign, no Unity. Expanded
// Ground Forces is not here: a request has the name that add-on gives it, and a
// stand-in writes what it writes beside DCM's card.
// Usage: GroundRequestsTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class GroundRequestsTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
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
        if (value.GetType().GetField(name, All) is FieldInfo f) f.SetValue(value, to);
        else value.GetType().GetProperty(name, All).SetValue(value, to, null);
    }
    static object New(string type) => Activator.CreateInstance(T(type), true);
    static object Call(object on, string method, params object[] args)
    {
        var m = on.GetType().GetMethods(All).First(x => x.Name == method && x.GetParameters().Length == args.Length);
        try { return m.Invoke(on, args); } catch (TargetInvocationException ex) { throw new Exception(method + ": " + ex.InnerException, ex.InnerException); }
    }
    static IEnumerable<object> Each(object on, string name) => ((IEnumerable)Get(on, name)).Cast<object>();
    static string Id(object of) => (string)Get(of, "id");

    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal Units(string type) : base(T(type)) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "", key = method.Name + "|" + unit;
            if (method.Name == "Flag") flags.Add(unit);
            if (!made.TryGetValue(key, out object value))
            {
                switch (method.Name)
                {
                    case "Ship":
                        value = New("Core.Data.ShipSpec");
                        Set(value, "IniName", unit); Set(value, "TypeAbbr", "DDG"); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true);
                        ((Dictionary<string, int>)Get(value, "Ammo"))["gun"] = 100;
                        break;
                    case "Aircraft":
                        value = New("Core.Data.AircraftSpec");
                        Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0);
                        object fit = New("Core.Data.LoadoutSpec"); Set(fit, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(fit);
                        break;
                    case "Weapon": value = New("Core.Data.WeaponSpec"); Set(value, "Key", unit); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "TypeOf": value = ("DDG", "", unit); break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": value = new[] { "_ssn", "_ssk", "_ss_", "ssb", "ssg" }.Any(unit.Contains); break;
                    case "Equals": value = false; break;
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    static object nav, units;
    static readonly List<string> flags = new List<string>();

    // The Career of the player whose Shipyard showed all this on 2 January 2027.
    static object Captain(object definition, string id, out object sim)
    {
        object start = Each(Get(definition, "careerStarts"), "starts").Single(s => Id(s) == id), options = New("Core.State.StartOptions");
        string nation = ((List<string>)Get(start, "nations"))[0];
        Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career")); Set(options, "CareerStartId", id); Set(options, "CareerNation", nation);
        Set(options, "CareerPick", T("Core.Sim.CareerStarts").GetMethod("DefaultPick", All).Invoke(null, new[] { definition, units, start, nation, null }));
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        sim = Open(state);
        string why = (string)T("Core.Sim.GameStart").GetMethods(All).Single(m => m.Name == "Apply" && m.GetParameters().Length == 2).Invoke(null, new[] { sim, options });
        Check(why == null, id + " begins: " + why);
        Call(sim, "Open");
        return state;
    }
    static object Open(object state) => T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });

    const string Finns = "Finnish armored division \u2192 Baltic (Vilnius 2)", Germans = "German marine division \u2192 Baltic (Vilnius 2)", Marines = "US infantry division \u2192 Baltic (Vilnius 2)";
    static object Wanted(object like, string name, string nation, int cost)
    {
        object c = New("Core.Sim.RequestClass");
        foreach (string f in new[] { "Unit", "Role", "Entry" }) Set(c, f, Get(like, f));
        Set(c, "Name", name); Set(c, "Nation", nation); Set(c, "Cost", cost); Set(c, "Open", true);
        return c;
    }

    static bool Yes(ref bool __result) { __result = true; return false; }
    static bool No(ref bool __result) { __result = false; return false; }
    static bool Nothing() => false;
    static bool Folder(ref string __result) { __result = Path.GetTempPath(); return false; }

    // What Expanded Ground Forces adds to the card, as the player's picture has it.
    static void AddOn(object __instance)
    {
        if (!added) return;
        void Line(string list, string label, string value) { object l = New("UI.Strategy.DetailLine"); Set(l, "Label", label); Set(l, "Value", value); ((IList)Get(__instance, list)).Add(l); }
        Line("TopLines", "Nationality", ""); Line("DetailLines", "Attack", "15"); Line("DetailLines", "Vs north koreans", "attacks 1.67x");
        Set(__instance, "DetailType", "Finnish armour division \u00b7 musters at Helsinki \u00b7 pick the nation below");
    }
    static bool added;

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var runtime = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Run(runtime, Path.GetFullPath(args[3]));
    }

    static void Run(Assembly runtime, string file)
    {
        // The words alone.
        Type rules = runtime.GetType("Sest.RuntimeFixes.GroundRequestRules", true);
        string Say(string method, params object[] with) => (string)rules.GetMethod(method, All).Invoke(null, with);
        bool Is(string name) => (bool)rules.GetMethod("Division", All).Invoke(null, new object[] { name });
        Check(Is(Finns) && Is(Germans) && !Is("DDG-51 Arleigh Burke") && !Is(null) && !Is("A \u2192 division"), "only a division's name has an arrow and a front");
        Check(Say("Granted", Finns) == "Approved: a Finnish armored division for the Baltic front (Vilnius 2). It leaves as soon as it has mustered.", Say("Granted", Finns));
        const string Airborne = "US airborne division"; // as Expanded Ground Forces names one for "where most needed"
        Check(Is(Airborne) && !Is("Newport-class") && !Is("Division-class") && Say("Plain", Airborne) == Airborne && Say("Front", Airborne) == null, "a division without a front is one too");
        Check(Say("Granted", Airborne) == "Approved: a US airborne division, to go where we are needed most. It leaves as soon as it has mustered." && Say("Subject", Airborne) == "YOUR REQUEST FOR A US AIRBORNE DIVISION", Say("Granted", Airborne));
        Check(Say("A", "Italian x") == "an Italian x" && Say("A", "US x") == "a US x" && Say("A", "Ukrainian x") == "a Ukrainian x", "articles");
        Check(Say("Taken", Marines, Germans) == Marines + ", in place of the German marine division", Say("Taken", Marines, Germans));
        Check(Say("Label", "Vs north koreans") == "Against them" && Say("Label", "Attack") == "Attack", "labels");
        Check(Say("Kind", "Finnish armour division \u00b7 musters at Helsinki \u00b7 pick the nation below", Finns) == "Finnish armored division \u00b7 musters at Helsinki", "the card's second line");

        object definition = T("Core.Data.CampaignDefinition").GetMethods(All).Single(m => m.Name == "Load" && m.GetParameters().Length == 1).Invoke(null, new object[] { file }), bounds = Get(definition, "bounds");
        object map = T("Core.Geo.Heightmap").GetMethod("Made", All).Invoke(null, new object[] { bounds, (Func<double, double, short>)((la, lo) => -2000) });
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
        units = new Units("Core.Data.IUnitCatalog").GetTransparentProxy();
        var stand = new HarmonyLib.Harmony("test.stand-ins");
        void Stub(MethodBase m, string with) => stand.Patch(m, new HarmonyLib.HarmonyMethod(typeof(GroundRequestsTests).GetMethod(with, All)));
        Stub(typeof(Noesis.SolidColorBrush).GetConstructor(new[] { typeof(Noesis.Color) }), "Nothing");
        foreach (string folder in new[] { "streamingAssetsPath", "persistentDataPath" }) Stub(typeof(UnityEngine.Application).GetProperty(folder).GetGetMethod(), "Folder");

        object state = Captain(definition, "gco_us_navbase_souda", out object sim), admiralty = Get(sim, "Admiralty");
        ((IDictionary)Get(state, "Points"))["blue"] = 50000;
        var offered = ((IEnumerable)Call(admiralty, "RequestList", false, false)).Cast<object>().Where(c => (bool)Get(c, "Open") && Get(c, "Entry") != null && (int)Get(c, "Cost") > 0).ToList();
        // Every ship costs the same here; this one is made dearer than the rest of its role.
        object dear = offered.GroupBy(c => Get(c, "Role")).First(g => g.Count() > 1).First();
        int cost = (int)Get(dear, "Cost") + 100;
        dear = Wanted(dear, (string)Get(dear, "Name"), (string)Get(dear, "Nation"), cost);
        var orders = (IList)Get(state, "BuildOrders");
        var requests = (IList)Get(Get(state, "CareerProgress"), "Requests");
        object Ask(object c) => T("Core.Sim.Admiralty").GetMethod("Ask", All).Invoke(admiralty, new[] { c, false });
        string Answer(object result) => Get(result, "Answer").ToString();
        void Clear() { orders.Clear(); requests.Clear(); }

        // DCM alone.
        var rolls = T("Core.Sim.Admiralty").GetMethod("RollsCounter", All);
        Stub(rolls, "Yes");
        object old = Ask(Wanted(dear, Germans, "Germany", cost));
        Check(Answer(old) == "CounterOffer", "DCM alone offers something else for a division: " + Get(old, "Reply"));
        object offer = Get(old, "Offer"); Set(offer, "Name", Marines); Set(offer, "Nation", "US");
        Clear(); stand.Unpatch(rolls, HarmonyLib.HarmonyPatchType.All); Stub(rolls, "No");
        string was = (string)Get(Ask(Wanted(dear, Finns, "Finland", cost)), "Reply");
        Check(was.Contains("\u2192") && was.Contains("hours"), "and promises a division at a port: " + was);
        object saved = requests[0];
        string refused = (string)Call(admiralty, "RequestRefused");
        Check(refused.StartsWith("One request at a time"), "no ship can be asked for meanwhile: " + refused);
        Clear();

        // The add-on's lines go on the card before ours are checked.
        var model = T("UI.Strategy.ProcurementViewModel");
        stand.Patch(model.GetMethod("BuildAskDetail", All), null, new HarmonyLib.HarmonyMethod(typeof(GroundRequestsTests).GetMethod("AddOn", All)));
        Type ours = runtime.GetType("Sest.RuntimeFixes.GroundRequests", true);
        ours.GetMethod("Install", All).Invoke(null, new object[] { dcm });
        void Runs(string when) => Check(!(bool)ours.GetField("stopped", All).GetValue(null), "it keeps running: " + when);

        stand.Unpatch(rolls, HarmonyLib.HarmonyPatchType.All); Stub(rolls, "Yes");
        object given = Ask(Wanted(dear, Germans, "Germany", cost));
        Check(Answer(given) is "Approved" or "Delayed", "a division is given as asked: " + Answer(given));
        Check((string)Get(given, "Reply") == "Approved: a German marine division for the Baltic front (Vilnius 2). It leaves as soon as it has mustered.", (string)Get(given, "Reply"));
        Runs("an answer");
        Check(Call(admiralty, "RequestRefused") == null, "a ship can be asked for while a division musters");
        object ship = Ask(dear);
        Check(Answer(ship) == "CounterOffer" && !((string)Get(ship, "Reply")).Contains("division"), "a ship is still bargained over: " + Get(ship, "Reply"));
        stand.Unpatch(rolls, HarmonyLib.HarmonyPatchType.All); Stub(rolls, "No");
        ship = Ask(dear);
        Check(Get(ship, "Order") != null && orders.Count == 2, "and comes: " + Get(ship, "Reply"));
        refused = (string)Call(admiralty, "RequestRefused");
        Check(refused == "One request at a time: " + Get(dear, "Unit") + " is on its way.", "then the ship bars the next: " + refused);
        Set(state, "Now", ((DateTime)Get(state, "Now")).AddMinutes(1));
        ((IDictionary)Get(state, "Points"))["blue"] = 0;
        orders.RemoveAt(1);
        object poor = Ask(Wanted(dear, Finns, "Finland", cost));
        Check(Answer(poor) == "Refused" && !((string)Get(poor, "Reply")).Contains("\u2192"), "without points: " + Get(poor, "Reply"));
        ((IDictionary)Get(state, "Points"))["blue"] = 50000;
        Runs("asking");

        // The Requests tab, with an answer a save has from before and an offer taken.
        Clear(); Ask(Wanted(dear, Finns, "Finland", cost)); object first = requests[0];
        Set(first, "Reply", was); Set(first, "Nation", "Finland");
        Ask(Wanted(dear, Germans, "Germany", cost)); Check(requests.Count == 2, "a second division in the same hour");
        object second = requests[1]; Set(second, "Answer", Enum.Parse(T("Core.Sim.RequestAnswer"), "CounterOffer")); Set(second, "Accepted", true); Set(second, "OfferUnit", Get(second, "Unit")); Set(second, "OfferName", Marines); Set(second, "OfferNation", "US"); Set(second, "OfferCount", 1);
        object view = model.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { sim, new Units("UI.Strategy.IFleetPictures").GetTransparentProxy(), null });
        Stub(model.GetMethod("Refresh", All, null, Type.EmptyTypes, null), "Nothing");
        foreach (var show in T("UI.Strategy.CommanderPicture").GetMethods(All).Where(m => m.Name == "Show")) Stub(show, "Nothing");
        Set(view, "_asks", true); Set(view, "_onOrders", true); Set(view, "_sideId", "blue");
        flags.Clear();
        Call(view, "BuildAskRequests", state); Runs("the list");
        var rows = ((IEnumerable)Get(view, "RequestGroups")).Cast<object>().SelectMany(g => Each(g, "Rows")).ToList();
        Check(rows.Count == 2 && (string)Get(rows[0], "Name") == Finns && (string)Get(rows[1], "Name") == Marines + ", in place of the German marine division", string.Join(" | ", rows.Select(r => Get(r, "Name"))));
        Check(flags.Last() == "US", "the flag of the division that comes: " + string.Join(" ", flags));
        Check((string)Get(view, "OrdersNote") == "You can have one request for a ship or aircraft under way. Divisions are counted apart.", (string)Get(view, "OrdersNote"));
        Call(view, "ReadRecord", state); Check(Get(view, "_request") == null, "the Shipyard's button waits for no division"); Runs("the record");

        added = true;
        Call(view, "BuildAskDetail", state); Runs("the card");
        Check(flags.Last() == "Finland", "the division's own flag: " + flags.Last());
        Check((string)Get(view, "DetailName") == Finns && (string)Get(view, "DetailType") == "Finnish armored division \u00b7 musters at Helsinki", (string)Get(view, "DetailType"));
        Check((string)Get(view, "JoinText") == "the Baltic front (Vilnius 2)", "joins: " + Get(view, "JoinText"));
        var lines = Each(view, "TopLines").Concat(Each(view, "DetailLines")).ToDictionary(l => (string)Get(l, "Label"), l => (string)Get(l, "Value"));
        Check(lines["Nationality"] == "Finland" && lines["Attack"] == "15" && lines.ContainsKey("Against them") && !lines.Keys.Any(k => k.Contains("korean")), string.Join(", ", lines));
        object paper = Get(view, "RequestPaper");
        Check((string)Get(paper, "Subject") == "YOUR REQUEST FOR A FINNISH ARMORED DIVISION FOR THE BALTIC FRONT (VILNIUS 2)", (string)Get(paper, "Subject"));
        Check(string.Join(" ", ((IEnumerable)Get(paper, "Lines")).Cast<string>()) == "1. APPROVED: A FINNISH ARMORED DIVISION FOR THE BALTIC FRONT (VILNIUS 2). 2. IT LEAVES AS SOON AS IT HAS MUSTERED.", string.Join(" ", ((IEnumerable)Get(paper, "Lines")).Cast<string>()));
        Check((string)Get(saved, "Reply") == was, "a saved answer stays as it was");

        // A ship's request is DCM's own.
        added = false; Clear(); Ask(dear); Set(view, "_pickedRequest", null);
        Call(view, "BuildAskRequests", state); Call(view, "BuildAskDetail", state); Runs("a ship");
        Check((string)Get(view, "OrdersNote") == "You can have one request under way." && !((string)Get(view, "JoinText")).Contains("front"), Get(view, "OrdersNote") + " / " + Get(view, "JoinText"));
        Call(view, "ReadRecord", state); Check(Get(view, "_request") == orders[0], "and bars the next one");
        Console.WriteLine("GroundRequestsTests: " + checks + " checks passed");
    }
}
