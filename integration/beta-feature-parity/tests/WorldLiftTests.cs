using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's landings and airlift on the real DynamicCampaignMod.dll, without Unity
// (an all-sea map and a stand-in unit list, so ranges and prices are not the
// game's). First without WorldLift, to show what a player reported on 27
// December 2026; then with it: a new campaign on each side, a campaign begun
// before the fix, a bought transport, an airlift ordered and flown off, and
// the ships of the computer's landings; then a captain who asks for a landing ship.
// Usage: WorldLiftTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldLiftTests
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
    static void Set(object value, string name, object to) => value.GetType().GetField(name, All).SetValue(value, to);
    static object New(string type) => Activator.CreateInstance(T(type), true);
    static object Call(object on, string method, params object[] args)
    {
        var m = on.GetType().GetMethods(All).First(x => x.Name == method && x.GetParameters().Length == args.Length);
        try { return m.Invoke(on, args); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static IEnumerable<object> Each(object on, string name) => ((IEnumerable)Get(on, name)).Cast<object>();
    static string Id(object of) => (string)Get(of, "id");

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
                        value = New("Core.Data.ShipSpec");
                        Set(value, "IniName", unit); Set(value, "TypeAbbr", landing.Contains(unit) ? "LSD" : "DDG"); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true);
                        ((Dictionary<string, int>)Get(value, "Ammo"))["gun"] = 100;
                        break;
                    case "Aircraft":
                        value = New("Core.Data.AircraftSpec");
                        Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0);
                        object fit = New("Core.Data.LoadoutSpec"); Set(fit, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(fit);
                        break;
                    case "Weapon": value = New("Core.Data.WeaponSpec"); Set(value, "Key", unit); break;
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

    static object nav, units;
    static readonly HashSet<string> landing = new HashSet<string>();

    // A Career begun at Souda Bay, the start of the player who wrote on 2 January 2027
    // that his shipyard had no landing ship and he wanted to cross to Libya.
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
    static List<object> Offered(object sim) => ((IEnumerable)Call(Get(sim, "Admiralty"), "RequestList", false, false)).Cast<object>().ToList();

    static object Create(object definition, string side)
    {
        object options = New("Core.State.StartOptions");
        Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        return T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
    }
    // As a new campaign and as a loaded one: DCM forms its fleets in here.
    static object Open(object state) => T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });

    static string Owner(object state, string at) => (string)Call(state, "OwnerOf", at);
    static List<object> Fleets(object state, string side) => Each(state, "Squadrons").Where(s => Get(s, "AirliftOf") != null && (string)Get(s, "SideId") == side).ToList();
    static int Planes(object squadron) => Each(squadron, "Airframes").Count();
    static List<object> Depots(object state, object definition, string side) => Each(definition, "bases").Where(b => (bool)Call(state, "IsDepot", b) && Owner(state, Id(b)) == side).ToList();
    static object Place(object definition, string id) => Each(definition, "bases").Single(b => Id(b) == id);
    static object Squadron(object state, string name, string side, string at, string type, int planes)
    {
        object s = New("Core.State.Squadron");
        Set(s, "Id", Call(state, "NextId")); Set(s, "Name", name); Set(s, "SideId", side); Set(s, "BaseId", at);
        for (int i = 0; i < planes; i++)
        {
            object a = New("Core.State.Airframe");
            Set(a, "Id", Call(state, "NextId")); Set(a, "UnitIni", type);
            ((IList)Get(s, "Airframes")).Add(a);
        }
        ((IList)Get(state, "Squadrons")).Add(s);
        return s;
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var fixes = Assembly.LoadFrom(Path.GetFullPath(args[1])).GetType("Sest.RuntimeFixes.WorldLift", true);
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        object Load() => T("Core.Data.CampaignDefinition").GetMethods(All).Single(m => m.Name == "Load" && m.GetParameters().Length == 1).Invoke(null, new object[] { Path.GetFullPath(args[3]) });
        object definition = Load(), bounds = Get(definition, "bounds");
        object map = T("Core.Geo.Heightmap").GetMethod("Made", All).Invoke(null, new object[] { bounds, (Func<double, double, short>)((la, lo) => -2000) });
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
        units = new Units().GetTransparentProxy();
        landing.UnionWith(((Dictionary<string, int>)Get(Get(definition, "ground"), "lift")).Keys);

        // DCM alone: two depots of 53 have an airfield.
        object old = Create(definition, "blue");
        Open(old);
        var before = Fleets(old, "blue").Select(f => (string)Get(f, "AirliftOf")).ToList();
        Check(before.Count <= 2, "without the fix hardly a depot has transports: " + string.Join(", ", before));
        object bought = Squadron(old, "Bought", "blue", "ops_ita_sigonella", "usmc_kc-130t", 4);
        Call(Get(Open(old), "Airlift"), "Update");
        Check(!Each(old, "Squadrons").Contains(bought), "without the fix DCM removes a transport squadron of the player's");
        Captain(definition, "gco_us_navbase_souda", out object alone);
        Check(Offered(alone).Count > 5 && !Offered(alone).Any(c => landing.Contains((string)Get(c, "Unit"))), "without the fix a captain is shown no landing ship");

        fixes.GetMethod("Install", All).Invoke(null, new object[] { dcm });
        bool Stopped() => (bool)fixes.GetField("stopped", All).GetValue(null);

        // A campaign begun before the fix: every depot once, and only once.
        object airlift = Get(Open(old), "Airlift");
        var own = Depots(old, definition, "blue");
        var after = Fleets(old, "blue");
        Check(after.Count > before.Count && before.All(b => after.Count(f => (string)Get(f, "AirliftOf") == b) == 1), "an old campaign gets its transports, and those it had stay one fleet each");
        object lost = after.First(f => !before.Contains((string)Get(f, "AirliftOf")));
        ((IList)Get(old, "Squadrons")).Remove(lost);
        var save = T("Core.State.CampaignSave");
        object header = Activator.CreateInstance(save.GetMethod("Write", All).GetParameters()[1].ParameterType, true);
        Set(header, "CampaignId", Id(definition));
        var read = new object[] { save.GetMethod("Write", All).Invoke(null, new[] { old, header }), definition, null, null };
        old = save.GetMethod("Read", All).Invoke(null, read);
        Check(old != null, "the campaign can be saved and read: " + read[3]);
        Open(old);
        Check(Fleets(old, "blue").Count == after.Count - 1, "transports lost since do not come back at the next load");

        foreach (string side in new[] { "blue", "red" })
        {
            object state = Create(definition, side), sim = Open(state);
            airlift = Get(sim, "Airlift");
            var depots = Depots(state, definition, side);
            var fleets = Fleets(state, side).ToDictionary(f => (string)Get(f, "AirliftOf"));
            var none = depots.Where(d => !fleets.ContainsKey(Id(d))).Select(Id).ToList();
            Console.WriteLine("  " + side + ": " + depots.Count + " depots, without transports: " + (none.Count == 0 ? "none" : string.Join(", ", none)));
            Check(none.Count == 0, side + "'s depots all keep transports");
            Check(depots.All(d => Planes(fleets[Id(d)]) == (int)Call(airlift, "Wanted", d) && Planes(fleets[Id(d)]) <= 8), "one or two flights of four each");
            Check(fleets.Values.All(f => Get(Place(definition, (string)Get(f, "BaseId")), "kind").ToString() == "AirBase" && Owner(state, (string)Get(f, "BaseId")) == side), "each at an airfield of its side");
            string other = side == "blue" ? "red" : "blue";
            Check(Fleets(state, other).Count == 0, "the computer's side gets none, as before");
            foreach (var d in depots.OrderBy(Id)) Console.WriteLine("    " + Id(d) + " at " + Get(fleets[Id(d)], "BaseId") + ", " + Planes(fleets[Id(d)]) + " " + Get(Each(fleets[Id(d)], "Airframes").First(), "UnitIni"));
            int count = Each(state, "Squadrons").Count();
            Call(airlift, "Update");
            Check(fleets.Values.All(f => Each(state, "Squadrons").Contains(f)) && Each(state, "Squadrons").Count() == count, "DCM's own update leaves the fleets where they are");

            // The player buys a transport squadron at an airfield, DCM's Shipyard way, and an airlift flight, the Supply window's.
            object depot = depots.First(d => Get(d, "kind").ToString() == "NavalBase"), fleet = fleets[Id(depot)];
            string at = (string)Get(fleet, "BaseId"), type = (string)Get(Each(fleet, "Airframes").First(), "UnitIni");
            int all = Fleets(state, side).Sum(Planes);
            Squadron(state, "Bought", side, at, type, 4);
            object theirs = Squadron(state, "Theirs", other, Id(Each(definition, "bases").First(b => Get(b, "kind").ToString() == "AirBase" && Owner(state, Id(b)) == other)), type, 4);
            Call(airlift, "Update");
            Check(Fleets(state, side).Sum(Planes) == all + 4 && Each(state, "Squadrons").Count() == count, side + "'s bought transports join an airlift");
            Check(!Each(state, "Squadrons").Contains(theirs), "the computer's stay DCM's affair");
            ((IDictionary)Get(state, "Points"))[side] = 100;
            Check(Call(airlift, "BuyAt", side, depot) == null && Fleets(state, side).Sum(Planes) == all + 8, "an airlift flight can be bought at " + Id(depot));

            // A base short of weapons that only the depot has: ordered, loaded, on its way.
            object to = Each(definition, "bases").Where(b => Get(b, "kind").ToString() == "AirBase" && Owner(state, Id(b)) == side && !(bool)Call(state, "IsDepot", b) && Id(b) != at)
                .OrderBy(b => Nm(b, depot)).First();
            ((Dictionary<string, int>)Get(Call(state, "TargetOf", Id(to)), "Ammo"))["test_round"] = 40;
            ((Dictionary<string, int>)Get(Call(state, "StockOf", Id(depot)), "Ammo"))["test_round"] = 400;
            var asked = new object[] { side, to, null };
            var request = airlift.GetType().GetMethods(All).Single(m => m.Name == "Request");
            string refused = (string)request.Invoke(airlift, asked);
            Console.WriteLine("    airlift to " + Id(to) + ": " + (refused ?? "ordered") + (asked[2] == null ? "" : " (" + asked[2] + ")"));
            Check(refused == null, "an airlift can be ordered: " + refused);
            object load = Each(state, "PendingFlights").Select(p => Get(p, "Airlift")).Single(l => l != null);
            Check((string)Get(load, "ToBaseId") == Id(to), "it flies to " + Id(to));
            var begin = (DateTime)Get(state, "Now");
            var there = (Dictionary<string, int>)Get(Call(state, "StockOf", Id(to)), "Ammo");
            for (var t = begin; t < begin.AddDays(2) && !there.ContainsKey("test_round");)
            {
                t = t.AddMinutes(30); Call(sim, "Advance", t);
                // Nobody fights here: a contact would stop the clock.
                Set(state, "PendingEngagement", null); Set(state, "PendingMerge", null);
            }
            there.TryGetValue("test_round", out int brought);
            Console.WriteLine("    " + brought + " rounds delivered " + ((DateTime)Get(state, "Now") - begin).TotalHours.ToString("0.0") + " hours later");
            Check(brought > 0, "what only the depot had arrives at " + Id(to));

            // Amphibious ships: with troops, a group may be ordered ashore.
            object invasions = Get(sim, "Invasions");
            var lift = (Dictionary<string, int>)Get(Get(definition, "ground"), "lift");
            var ships = Each(state, "TaskForces").Where(t => (string)Get(t, "SideId") == side).SelectMany(t => Each(t, "Ships")).Select(h => (string)Get(h, "UnitIni")).Where(lift.ContainsKey).GroupBy(u => u).ToList();
            Console.WriteLine("    amphibious ships afloat: " + string.Join(", ", ships.Select(g => g.Count() + " " + g.Key + " (" + lift[g.Key] + ")")));
            Check(ships.Count >= (side == "blue" ? 5 : 2), "amphibious ships of several classes");
            foreach (object t in Each(state, "TaskForces").Where(t => (string)Get(t, "SideId") == side))
            {
                int troops = Each(t, "Ships").Sum(h => lift.TryGetValue((string)Get(h, "UnitIni"), out int n) ? n : 0);
                if (troops == 0) continue;
                Check((int)invasions.GetType().GetMethod("LiftOf", All, null, new[] { T("Core.State.TaskForce") }, null).Invoke(invasions, new[] { t }) == troops, Get(t, "Name") + " has its battalions");
                var open = Each(definition, "bases").Where(b => Owner(state, Id(b)) == other && Call(invasions, "AssaultRefused", t, b, false) == null).ToList();
                object target = open.FirstOrDefault(b => Call(Get(sim, "Missions"), "Invade", t, b) == null);
                Check(target != null && Get(Get(t, "Mission"), "Kind").ToString() == "Invade", Get(t, "Name") + " accepts the order to invade");
                Console.WriteLine("    " + Get(t, "Name") + ": " + troops + " battalions, enough for " + open.Count + " enemy ports and island airfields; sails for " + Get(target, "name"));
            }
        }

        // The computer's landing ships are of classes in service.
        var pick = T("Core.AI.EnemyLandings").GetMethod("LiftClass", All);
        var lifts = (Dictionary<string, int>)Get(Get(definition, "ground"), "lift");
        string Pick(int battalions, params string[] of) => (string)pick.Invoke(null, new object[] { of, battalions, (Func<string, int>)(u => lifts[u]) });
        Check(Pick(1, "wp_bdk_alligator", "usn_lst_newport", "wp_bdk_ropucha") == "wp_bdk_ropucha", "a Ropucha before a museum ship");
        Check(Pick(1, "usn_lst_newport", "wp_bdk_alligator") == "usn_lst_newport", "DCM's own choice when no class of the list is in service");
        Check(!Stopped(), "no fault on the way");

        // A captain at Souda Bay asks for a landing ship, gets her and may take her ashore in Libya.
        object career = Captain(definition, "gco_us_navbase_souda", out object his);
        var shown = Offered(his).Where(c => landing.Contains((string)Get(c, "Unit"))).ToDictionary(c => (string)Get(c, "Unit"));
        Console.WriteLine("  a captain is shown: " + string.Join(", ", shown.Values.Select(c => Get(c, "Unit") + ((bool)Get(c, "Open") ? "" : " later"))));
        Check(new[] { "usn_lsd_whidbey_island", "usn_lpd_austin" }.All(u => shown.TryGetValue(u, out object c) && (bool)Get(c, "Open")), "a captain may ask for a dock landing ship");
        Check(!(bool)Get(shown["usn_lpd_san_antonio"], "Open") && !(bool)Get(shown["usn_lhd_wasp"], "Open") && (int)Get(shown["usn_lhd_wasp"], "Tier") == 2, "the larger ones one and two promotions later");
        ((IDictionary)Get(career, "Points"))["blue"] = 5000;
        object admiralty = Get(his, "Admiralty"); admiralty.GetType().GetProperty("NoCounterRoll", All).SetValue(admiralty, true, null);
        object answer = Call(admiralty, "Ask", shown["usn_lsd_whidbey_island"], false);
        Check((bool)Get(answer, "Granted"), "she is granted: " + Get(answer, "Refused") + Get(answer, "Reply"));
        // Her eight hours are cut short: a Career's world takes a minute an hour here.
        object due = Get(answer, "Order"); Check(((DateTime)Get(due, "Due") - (DateTime)Get(career, "Now")).TotalHours == 8, "in eight hours");
        Set(due, "Days", 1 / 1440.0);
        Call(his, "Advance", ((DateTime)Get(career, "Now")).AddMinutes(5));
        // She sails to join his group and merges as they meet: here at once.
        // Other groups of the world have ships of her class too, so the group is looked for that is on its way to him.
        bool Has(object g, string unit) => Each(g, "Ships").Any(h => (string)Get(h, "UnitIni") == unit);
        object post = Get(Get(career, "Command"), "PlayerNode");
        object group = Each(career, "TaskForces").Single(g => (int)Get(g, "Id") == (int)Get(post, "MoverId"));
        Check(!Has(group, "usn_lsd_whidbey_island"), "his group has none of her class yet");
        object joins = Each(career, "TaskForces").SingleOrDefault(g => ((List<int>)Get(Get(career, "Command"), "Reinforcing")).Contains((int)Get(g, "Id")) && Has(g, "usn_lsd_whidbey_island"));
        Check(joins != null, "she sails to join his group");
        Set(joins, "Position", Get(group, "Position"));
        Call(his, "Advance", ((DateTime)Get(career, "Now")).AddMinutes(5));
        Check(Has(group, "usn_lsd_whidbey_island"), "and is one of his ships");
        object tobruk = Each(definition, "bases").Single(b => Id(b) == "reg_rus_tobruk");
        string no = (string)Call(Get(his, "Invasions"), "AssaultRefused", group, tobruk, false) ?? (string)Call(Get(his, "Missions"), "Invade", group, tobruk);
        Check(no == null, Get(group, "Name") + " may land at Tobruk: " + no);
        Console.WriteLine("  " + Get(group, "Name") + " has her at " + Get(career, "Now") + " and sails to take " + Get(tobruk, "name"));
        Check(!Stopped(), "no fault on the way");

        // Another campaign keeps DCM's rules.
        object foreign = Load(); Set(foreign, "id", "someone.elses");
        object theirsState = Create(foreign, "blue");
        Open(theirsState);
        Check(Fleets(theirsState, "blue").Count == before.Count, "a campaign that is not GCO keeps DCM's own airfields");
        Check(Pick(1, "usn_lst_newport", "wp_bdk_ropucha") == "usn_lst_newport", "and its own landing ships");
        Check(!Stopped(), "no fault on the way");
        Console.WriteLine("World lift: " + checks + " checks passed");
    }
    static double Nm(object a, object b)
    {
        double R(object x, string f) => (double)Get(x, f) * Math.PI / 180;
        double h = Math.Pow(Math.Sin((R(b, "lat") - R(a, "lat")) / 2), 2) + Math.Cos(R(a, "lat")) * Math.Cos(R(b, "lat")) * Math.Pow(Math.Sin((R(b, "lon") - R(a, "lon")) / 2), 2);
        return 2 * 3440.065 * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }
}
