using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's land war (LandWarRules.cs, WorldLandWar.cs) with the hooks installed
// on the real DynamicCampaignMod.dll and on GCO's own baked land map, without
// Unity: the days named reinforcements arrive, the player's next free division
// and its price, the ports American divisions embark at, the Land war page of
// both sides, and the choice through a saved game. The sea is made up (all
// deep water) and the unit list a stand-in, so nothing here speaks of ships.
// Usage: LandWarTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> [side]
static class LandWarTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static object definition, nav, units, state, sim, fronts, battle;

    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static void Same(string got, string want) => Check(got == want, "\"" + got + "\", not \"" + want + "\"");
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
    static void Set(object value, string name, object to) => value.GetType().GetField(name, All).SetValue(value, to);
    static object New(Type t) => Activator.CreateInstance(t, true);
    static object On(Type t, object on, string method, params object[] args)
    {
        var m = t.GetMethods(All).First(x => x.Name == method && x.GetParameters().Length == args.Length && x.GetParameters().Zip(args, (p, a) => a == null || p.ParameterType.IsInstanceOfType(a)).All(x2 => x2));
        try { return m.Invoke(on, args); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static object Call(object on, string method, params object[] args) => On(on.GetType(), on, method, args);
    static object Rule(string method, params object[] args) => On(R("LandWarRules"), null, method, args);
    static IEnumerable<object> Each(object on, string name) => ((IEnumerable)Get(on, name)).Cast<object>();

    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal Units() : base(T("Core.Data.IUnitCatalog")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "", key = method.Name + "|" + unit;
            if (!made.TryGetValue(key, out object value))
            {
                switch (method.Name)
                {
                    case "Ship":
                        value = New(T("Core.Data.ShipSpec"));
                        Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true);
                        ((Dictionary<string, int>)Get(value, "Ammo"))["gun"] = 100;
                        break;
                    case "Aircraft":
                        value = New(T("Core.Data.AircraftSpec"));
                        Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0);
                        object fit = New(T("Core.Data.LoadoutSpec")); Set(fit, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(fit);
                        break;
                    case "Weapon": value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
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

    // ---- The campaign ----------------------------------------------------------

    static void Open(object of)
    {
        state = of;
        sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
    }
    static void Begin(string side, string how)
    {
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), how));
        Open(On(T("Core.Sim.StateFactory"), null, "Create", definition, units, options));
        Check(On(T("Core.Sim.GameStart"), null, "Apply", sim, options) == null, "the campaign starts");
        Ready();
    }
    static void Ready() { Call(sim, "Open"); fronts = Get(sim, "Fronts"); battle = Get(fronts, "Battle"); }
    static DateTime Now => (DateTime)Get(state, "Now");
    static object Record => Get(state, "Fronts");
    static void Advance(double hours)
    {
        for (var end = Now.AddHours(hours); Now < end;)
        {
            Call(sim, "Advance", Now.AddMinutes(30));
            foreach (string wait in new[] { "PendingEngagement", "PendingMerge" }) if (Get(state, wait) != null) Set(state, wait, null);
        }
    }
    static List<object> Divisions(string side) => Each(Record, "Divisions").Concat(Each(Record, "Voyages").Select(v => Get(v, "Division"))).Where(d => (string)Get(d, "SideId") == side && !(bool)Get(d, "Territorial")).ToList();
    static object Production(string side) => ((IDictionary)Get(Record, "Production"))[side];
    static object Theatre(string front) => Each(battle, "Theatres").First(t => (string)Get(Get(t, "Key"), "Id") == front);
    static object Wish => Get(On(R("WorldScore"), null, "ScoreOf", state), "Land");
    static void Want(string nation, string type, string front) { Set(Wish, "Nation", nation); Set(Wish, "Type", type); Set(Wish, "Front", front); Set(Wish, "Unsent", null); }

    // One free division, now: DCM's own hourly call with the pace one step short.
    static object Raised(string side)
    {
        var had = new HashSet<object>(Divisions(side));
        Set(Production(side), "Progress", 0.9999);
        On(battle.GetType(), battle, "ProduceFor", side, 1, 1);
        var fresh = Divisions(side).Where(d => !had.Contains(d)).ToList();
        Check(fresh.Count == 1, fresh.Count + " divisions raised, not 1");
        return fresh[0];
    }
    static string Port(object division) => (string)Get(Each(Record, "Voyages").Single(v => Get(v, "Division") == division), "FromBaseId");

    // ---- The page ----------------------------------------------------------------

    static readonly Dictionary<string, Action<int>> arrows = new Dictionary<string, Action<int>>();
    static List<string> Page()
    {
        var read = new object[] { sim, null };
        object picture = R("WorldLandWar").GetMethod("Read", All, null, new[] { typeof(object), typeof(string).MakeByRefType() }, null).Invoke(null, read);
        Check(picture != null, "the page is read: " + read[1]);
        var view = New(R("CampaignCosts").GetNestedType("CostView", All));
        arrows.Clear();
        var kind = R("CostLineKind");
        var line = typeof(Action<,>).MakeGenericType(kind, typeof(string));
        var change = typeof(LandWarTests).GetMethod(nameof(Change), All).MakeGenericMethod(R("LandWish"));
        R("LandWarRules").GetMethod("Page", All).Invoke(null, new object[] {
            picture, Delegate.CreateDelegate(line, view, view.GetType().GetMethod("AddSummary", All, null, new[] { kind, typeof(string) }, null)), Delegate.CreateDelegate(line, view, view.GetType().GetMethod("AddDetail", All)),
            (Action<string, string, Action<int>>)((label, value, step) => { arrows[label] = step; On(view.GetType(), view, "AddChoice", label, value, step); }),
            Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(typeof(Action<>).MakeGenericType(R("LandWish"))), change) });
        return ((IEnumerable<string>)Get(view, "Summary")).Concat((IEnumerable<string>)Get(view, "Details")).ToList();
    }
    static void Change<T>(Action<T> change) => change((T)Wish);
    static void Has(List<string> page, string part) => Check(page.Any(l => l.Contains(part)), "the page has no line with \"" + part + "\":\n" + string.Join("\n", page));

    // ---- The rules alone ------------------------------------------------------------

    static void Rules()
    {
        var open = new DateTime(2028, 3, 1);
        foreach (var (days, count) in new[] { (6.0, 1), (9.0, 3), (10.0, 4) })
        {
            var from = Rule("CountFrom", open, days, count);
            for (int n = 1; n <= count; n++)
                Check(Math.Abs(((DateTime)Rule("Arrives", from, days, count, n) - open).TotalDays - days * n / count) < 1e-6, n + " of " + count + " in " + days + " days");
        }
        foreach (var (lon, first) in new[] { (22.0, "usa_norfolk_naval_station_norfolk"), (127.0, "usp_kitsap_bremerton_psns"), (-170.0, "usp_kitsap_bremerton_psns"), (190.0, "usp_kitsap_bremerton_psns"), (50.0, "usa_norfolk_naval_station_norfolk") })
            Same(((string[])Rule("Embark", "US", lon))[0], first);
        Check(Rule("Embark", "UK", 22.0) == null, "only the US ships from a table");

        foreach (var (nation, front, may) in new[] { ("South_Korea", "baltic", false), ("South_Korea", "front01", true), ("Japan", "front01", false), ("Poland", "karelia", true), ("Poland", "taiwan", false), ("US", "baltic", true), ("Russia", "hokkaido", true), ("South_Korea", "some_new_front", true) })
            Check((bool)Rule("Serves", nation, front) == may, nation + " on " + front);

        object air = New(R("LandWarRules").GetNestedType("Front", All));
        Set(air, "AirOrder", true); Set(air, "Aircraft", 9); Set(air, "AirUntil", Rule("AirEnd", open, open.AddDays(3)));
        string Told() => ((IEnumerable<string>)Rule("Fleet", air)).Single(l => l.Contains("ir support"));
        Same(Told(), "Air support order until 4 Mar 00:00: 8 of 8 aircraft that count are on it.");
        Set(air, "AirCounts", 0); Set(air, "AirReach", true); Set(air, "AirUntil", Rule("AirEnd", open, open.AddDays(3650)));
        Same(Told(), "Standing air support: 9 of our aircraft are on it. More are in reach (AIR OPS).");

        object wish = New(R("LandWish"));
        var nations = new List<string> { "Japan", "US" };
        Func<string, IList<string>> kinds = n => n == "US" ? new[] { "infantry", "armour" } : new[] { "infantry", "marines" };
        Call(wish, "StepNation", nations, kinds, -1);
        Same(Get(wish, "Nation") + "/" + Get(wish, "Type"), "US/infantry");
        Call(wish, "StepType", kinds("US"), 1);
        Call(wish, "StepFront", new List<string> { "baltic" }, 1);
        Same(Get(wish, "Type") + "/" + Get(wish, "Front"), "armour/baltic");
        object again = On(R("LandWish"), null, "Load", Call(wish, "Save"));
        Same(Get(again, "Nation") + "/" + Get(again, "Type") + "/" + Get(again, "Front"), "US/armour/baltic");
        Call(wish, "StepNation", nations, kinds, -1);
        Same(Get(wish, "Nation") + "/" + Get(wish, "Type"), "Japan/infantry"); // no armour there
        Call(wish, "StepNation", nations, kinds, -1);
        Check(!(bool)Get(wish, "Set"), "one more step is DCM's own turn");
        again = On(R("LandWish"), null, "Load", new Dictionary<string, object>());
        Check(!(bool)Get(again, "Set") && Get(again, "Front") == null, "a record without a wish");
    }

    // As Expanded Ground Forces does it: an order for air support on every front, open for ten years.
    static void Standing(object __instance, string __0, string __1, ref object __result)
    {
        if (__result != null) return;
        __result = New(T("Core.State.AdmiraltyOrder"));
        Set(__result, "SideId", __0); Set(__result, "SiteFrontId", __1); Set(__result, "Deadline", Now.AddDays(3650));
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string side = args.Length > 4 ? args[4] : "blue", foe = side == "blue" ? "red" : "blue";
        Rules();

        definition = T("Core.Data.CampaignDefinition").GetMethods(All).Single(m => m.Name == "Load" && m.GetParameters().Length == 1).Invoke(null, new object[] { Path.GetFullPath(args[3]) });
        object bounds = Get(definition, "bounds");
        object map = On(T("Core.Geo.Heightmap"), null, "Made", bounds, (Func<double, double, short>)((la, lo) => -2000));
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
        units = new Units().GetTransparentProxy();
        On(R("WorldScore"), null, "Install", dcm);
        On(R("WorldLandWar"), null, "Install", dcm);

        Begin(side, "TheatreCommander");
        var groups = Each(definition, "Regions").SelectMany(r => Each(r, "reinforcements")).ToList();
        Check(groups.Count == 13, groups.Count + " named groups in GCO");
        var began = Now;
        Advance(2);
        var there = (IDictionary)Get(Record, "Reinforcements");
        foreach (object g in groups)
        {
            string name = (string)Get(g, "name");
            Check(there.Contains(name) && (int)Get(there[name], "Arrived") == 0, name + " is on its way, not there in the first hours");
            double due = ((DateTime)Get(there[name], "WaveFrom") - began).TotalDays, want = (double)Get(g, "days") / (int)Get(g, "count");
            Check(Math.Abs(due - want) < 0.1, name + " is due after " + due + " days, not " + want);
        }

        // Each group's hour, by DCM's own hourly call with the count moved up to it.
        object first = groups.First(g => (string)Get(g, "side") == side && (int)Get(g, "count") > 1);
        object region = Each(definition, "Regions").First(r => Each(r, "reinforcements").Contains(first)), mine = there[(string)Get(first, "name")];
        var kept = (DateTime)Get(mine, "WaveFrom"); var hour = (DateTime)Get(battle, "_hour");
        Set(mine, "WaveFrom", hour.AddMinutes(1)); Call(battle, "Wave", region, first);
        Check((int)Get(mine, "Arrived") == 0, "none before its hour");
        Set(mine, "WaveFrom", hour); Call(battle, "Wave", region, first);
        Check((int)Get(mine, "Arrived") == 1 && (DateTime)Get(mine, "WaveFrom") == hour, "the first in its hour, and the count is left alone");
        Set(mine, "WaveFrom", kept);

        // The page, and the choice made on it.
        var page = Page();
        foreach (string head in new[] { "divisions on land", "NEXT FREE DIVISION", "One free division every", "Nation: In turn", "REINFORCEMENTS UNDER ORDERS", "DIVISIONS AT SEA", "Baltic | " + (side == "red" ? "the attack is ours" : "the enemy has the attack"), "1 of " + Get(first, "count") + " there, next " }) Has(page, head);
        Check(!groups.Where(g => (string)Get(g, "side") == foe).Any(g => page.Any(l => l.Contains((string)Get(g, "name")))), "the enemy's calendar is not told");
        if (side == "blue") Has(page, "Gdynia Naval Base");
        Console.WriteLine(string.Join("\n", page));

        string nation = side == "blue" ? "US" : "Russia", front = "baltic";
        while ((string)Get(Wish, "Nation") != nation) arrows["Nation"](1);
        Page();
        while ((string)Get(Wish, "Type") != "armour") arrows["Kind"](1);
        while ((string)Get(Wish, "Front") != front) arrows["Front"](1);
        page = Page();
        Has(page, "Kind: armour (takes 1.5 times as long)"); Has(page, "Front: Baltic");

        int turn = (int)Get(Production(side), "Made");
        object d = Raised(side);
        Same((string)Get(d, "Nation") + "/" + Get(d, "Type"), nation + "/armour");
        Check((int)Get(Production(side), "Made") == turn, "DCM's own turn waits");
        Check(Math.Abs((double)Get(Production(side), "Progress") + 0.5) < 1e-6, "armour costs one and a half");
        if (side == "blue")
        {
            Same(Port(d), "usa_norfolk_naval_station_norfolk");
            Has(Page(), "Naval Station Norfolk to Gdynia Naval Base | loading");
            Want("US", "marines", "front01");
            Same(Port(Raised(side)), "usp_kitsap_bremerton_psns");
        }
        else Check((string)Get(d, "CellId") != null, "a Russian division starts at home");
        // An army with a front of its own is not shipped round the world (Jinhae to Gdynia, 2 Jan 2027).
        string local = side == "blue" ? "South_Korea" : "North_Korea";
        Want(local, "infantry", front);
        d = Raised(side);
        Check((string)Get(d, "Nation") != local || Port(d) == null, local + " does not sail to the Baltic");
        Check(Get(Wish, "Unsent") != null, "the page says why");

        // The enemy, a front without fighting, no wish and a Career: DCM's own turn.
        Want(nation, "armour", front);
        Set(Production(foe), "Progress", 0.0);
        turn = (int)Get(Production(foe), "Made");
        Raised(foe);
        Check((int)Get(Production(foe), "Made") > turn, "the enemy raises in turn");
        Want(nation, "infantry", "no such front");
        turn = (int)Get(Production(side), "Made");
        Raised(side);
        Check((int)Get(Production(side), "Made") > turn && Get(Wish, "Unsent") != null, "a wish that cannot be met leaves DCM's turn and says so");
        Has(Page(), "raised in turn");
        Want(null, null, null);
        turn = (int)Get(Production(side), "Made");
        Raised(side);
        Check((int)Get(Production(side), "Made") > turn, "no wish, DCM's turn");
        Want(nation, "armour", front);
        Set(state, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career"));
        turn = (int)Get(Production(side), "Made");
        Raised(side);
        Check((int)Get(Production(side), "Made") > turn, "in a Career the army decides");
        Has(Page(), "In a Career the army decides");
        Set(state, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));

        // Through a saved game: the choice, the price still to pay and the days.
        Set(Production(side), "Progress", -0.4);
        var save = T("Core.State.CampaignSave");
        object header = New(save.GetMethod("Write", All).GetParameters()[1].ParameterType);
        Set(header, "CampaignId", Get(definition, "id"));
        string text = (string)save.GetMethod("Write", All).Invoke(null, new[] { state, header });
        var read = new object[] { text, definition, null, null };
        object loaded = save.GetMethod("Read", All).Invoke(null, read);
        Check(loaded != null && read[3] == null, "the save opens: " + read[3]);
        Open(loaded); Ready();
        Same(Get(Wish, "Nation") + "/" + Get(Wish, "Type") + "/" + Get(Wish, "Front"), nation + "/armour/baltic");
        Check(Math.Abs((double)Get(Production(side), "Progress") + 0.4) < 1e-6, "the price is still to pay");
        Check((DateTime)Get(((IDictionary)Get(Record, "Reinforcements"))[(string)Get(first, "name")], "WaveFrom") == kept, "the days are kept");
        Advance(1);
        Check(!Page().Any(l => l.Contains("ir support order until") || l.Contains("Standing air support")), "no order for air support, none told");

        // Beside a mod that keeps air support standing on every front.
        var orderOn = T("Core.Sim.FrontSupports").GetMethods(All).Single(m => m.Name == "OrderOn");
        new HarmonyLib.Harmony("land-war-tests").Patch(orderOn, postfix: new HarmonyLib.HarmonyMethod(typeof(LandWarTests).GetMethod(nameof(Standing), All)));
        page = Page();
        Has(page, "Standing air support: 0 of our aircraft are on it");
        Check(!page.Any(l => l.Contains("order until") || l.Contains("aircraft that count")), "no end and no limit where another mod sets them");
        Check(!(bool)R("WorldLandWar").GetField("stopped", All).GetValue(null) && !(bool)R("WorldLandWar").GetField("pageTold", All).GetValue(null), "nothing failed on the way");
        Console.WriteLine("LandWarTests " + side + ": " + checks + " checks passed");
    }
}
