using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's score and neutral countries (CampaignScoreRules.cs, WorldScore.cs),
// with the hooks installed on the real DynamicCampaignMod.dll: DCM's own
// campaign simulation runs a Japan against China war without Unity (an all-sea
// map, a stand-in unit list), so the seas, ships and prices are not the game's.
// Usage: WorldScoreTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> [days]
static class WorldScoreTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static void Near(double got, double want, string why) => Check(Math.Abs(got - want) < 1e-6, why + ": " + got + ", not " + want);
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
    static object New(Type t, params object[] args) => args.Length == 0 ? Activator.CreateInstance(t, true) : Activator.CreateInstance(t, All, null, args, null);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType || p.ParameterType.IsGenericType : p.ParameterType.IsInstanceOfType(a) || p.ParameterType.IsByRef).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static double Opinion(object score, string nation) => ((IDictionary<string, double>)Get(score, "Opinions"))[nation];
    static double Tally(object score, string side, string what) => (double)Get(((IDictionary)Get(score, "Sides"))[side], what);

    // Any unit is a 300-credit ship with a gun; only what this run asks for.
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
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); break;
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

    static T Self<T>(T value) => value;

    static object Score(object state)
    {
        object world = Call(R("WorldScore"), "Of", state);
        return world == null ? null : Get(world, "Score");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string file = Path.GetFullPath(args[3]);
        double days = args.Length > 4 ? double.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) : 1.5;

        // 1. The rules alone.
        var rules = R("CampaignScoreRules".Replace("Rules", ""));
        var start = new DateTime(2028, 10, 1, 6, 0, 0);
        object s1 = New(rules, start);
        int Points(object s, string side) => (int)Call(s, "Points", side);
        var opinions = (IDictionary<string, double>)Get(s1, "Opinions");
        foreach (string n in new[] { "Kenya", "India", "Chile" }) opinions[n] = 0;
        var none = new List<string>(); var kenya = new List<string> { "Kenya" };
        Call(s1, "Sunk", "red", 0.02, 900.0, 1, start);
        Check(Points(s1, "blue") == 20 && Points(s1, "red") == -20, "a merchant is worth 20 to the raider and costs its owner 20");
        Call(s1, "Delivered", "red", 1.0, 40000.0);
        Check(Points(s1, "blue") == 20 && Points(s1, "red") == -15, "a full day's supplies are worth 5, to their owner alone");
        Call(s1, "NeutralsSunk", "blue", 1, 1, kenya, start);
        Check(Points(s1, "blue") == -40, "a neutral merchant costs 40, a fishing boat 20");
        Near(opinions["Kenya"], -40, "Kenya, near the sinking"); Near(opinions["India"], -7, "India, far from it");
        var destroyed = new Dictionary<string, double> { ["blue"] = 500, ["red"] = 0 };
        Call(s1, "Battle", destroyed, "blue", none, "in the Coral Sea", start);
        Check(Points(s1, "blue") == 60 && Points(s1, "red") == -15, "500 credits' worth of warships are 100 points");
        Call(s1, "Battle", new Dictionary<string, double>(), "red", kenya, "off Mombasa", start);
        Check(Points(s1, "blue") == 55 && Points(s1, "red") == -10, "a battle off a neutral coast costs both 5 and gives the winner 10");
        Near(opinions["Kenya"], -45, "Kenya thanks the winner");
        Check(((List<string>)Call(s1, "Friends", "red")).SequenceEqual(kenya) && (int)Call(s1, "Pay", "red") == 10 && (int)Call(s1, "Pay", "blue") == 0, "beyond 40 a country is a friend and pays 10");
        var flags = new Dictionary<string, string> { ["India"] = "blue", ["Chile"] = "" };
        Call(s1, "NextDay", flags);
        Near(opinions["India"], -4.5, "the flag wins 2 a day, the war's course half a point"); Near(opinions["Chile"], -6.5, "ships of both sides win nobody");
        for (int i = 0; i < 200; i++) Call(s1, "NextDay", flags);
        Check(opinions["India"] <= 60.001 && opinions["India"] >= 57, "the flag alone makes a friend, not a partner: " + opinions["India"]);
        foreach (int hit in Enumerable.Range(0, 20)) Call(s1, "NeutralsSunk", "red", 3, 0, none, start);
        Check(opinions.Values.All(o => o == 100) && (int)Call(s1, "Pay", "blue") == 60, "opinions end at 100, where each partner pays 20");
        Check(((List<string>)Get(s1, "Recent")).Count == 12, "twelve lines are kept");
        object prize = New(rules, start);
        ((IDictionary<string, double>)Get(prize, "Opinions"))["Chile"] = 0;
        Call(prize, "Sunk", "red", 0.02, 900.0, 1, start);
        Call(prize, "Prizes", "blue", 1, 0, start);
        Check(Points(prize, "blue") == 60 && Points(prize, "red") == -20, "a merchant taken over is worth 60, three times one sunk");
        Near(Opinion(prize, "Chile"), 3, "and neutral countries like it");
        Call(prize, "Sunk", "red", 0.02, 900.0, 1, start);
        Call(prize, "Prizes", "blue", 0, 1, start);
        Check(Points(prize, "blue") == 100, "one abandoned is worth 40");
        var older = (Dictionary<string, object>)Call(prize, "Save");
        foreach (var kept in ((Dictionary<string, object>)older["sides"]).Values.Cast<List<object>>()) kept.RemoveRange(10, 2);
        Check(Points(Call(rules, "Load", older), "blue") == 40, "a record without prizes is read");

        // Who loses a supply ship: [side, supply, armed, dead, nm east of the first].
        var afloat = R("SupplyPrizes").GetNestedType("Afloat", All);
        object Ship(string tag, string side, bool supply, bool dead, double nm)
        {
            object ship = New(afloat);
            Set(ship, "Tag", tag); Set(ship, "Side", side); Set(ship, "Supply", supply); Set(ship, "Armed", !supply); Set(ship, "Dead", dead); Set(ship, "Lon", nm / 60);
            return ship;
        }
        IList Sea(params object[] ships) { var l = (IList)New(typeof(List<>).MakeGenericType(afloat)); foreach (object x in ships) l.Add(x); return l; }
        string Judge(params object[] ships) => string.Join(" ", ((IEnumerable)Call(R("SupplyPrizes"), "Judge", Sea(ships))).Cast<object>().Select(p => Get(Get(p, "Ship"), "Tag") + ((bool)Get(p, "Taken") ? ">" : "~") + Get(p, "By")));
        Check(Judge(Ship("m", "red", true, false, 0), Ship("w", "blue", false, false, 1.5)) == "m>blue", "a warship alongside takes her");
        Check(Judge(Ship("m", "red", true, false, 0), Ship("w", "blue", false, false, 3)) == "", "three miles off is not alongside");
        Check(Judge(Ship("m", "red", true, true, 0), Ship("w", "blue", false, false, 30)) == "m~blue", "crippled and alone she is abandoned");
        Check(Judge(Ship("m", "red", true, true, 0), Ship("w", "blue", false, false, 1), Ship("e", "red", false, false, 15)) == "", "her escort saves her");
        Check(Judge(Ship("m", "red", true, true, 0), Ship("w", "blue", false, false, 1), Ship("e", "red", false, true, 15)) == "m>blue", "a crippled escort does not");
        Check(Judge(Ship("m", "blue", true, false, 0), Ship("w", "red", false, false, 1), Ship("t", "red", true, false, 1)) == "m>red", "the enemy does the same to us, and supply ships take nobody");
        Check(Judge(Ship("d", "red", false, true, 0), Ship("w", "blue", false, false, 1)) == "", "warships are not prizes");
        object again = Call(rules, "Load", Call(R("StormSidecar"), "ParseJson", Call(R("WorldSidesRules"), "Json", Call(s1, "Save"))));
        string Text(object s) => (string)Call(R("WorldSidesRules"), "Json", Call(s, "Save"));
        Check(Text(again) == Text(s1) && Points(again, "blue") == Points(s1, "blue"), "a record is read back as it was written");
        var gco = new Dictionary<string, string> { ["US"] = "blue", ["Japan"] = "blue", ["Kenya"] = "blue", ["China"] = "red" };
        Near((double)Call(rules, "Start", "Kenya", gco, new Dictionary<string, string> { ["US"] = "blue", ["Japan"] = "blue", ["China"] = "red" }), 20, "Kenya starts towards its GCO partners' side");
        Near((double)Call(rules, "Start", "Kenya", gco, new Dictionary<string, string> { ["US"] = "red", ["Japan"] = "blue" }), 0, "divided partners, no start");

        // Joining the war: three days a partner, two at a time, three days apart.
        object call = New(rules, start);
        var minds = (IDictionary<string, double>)Get(call, "Opinions");
        minds["Kenya"] = 80; minds["Chile"] = 90; minds["India"] = -75; minds["Brazil"] = 85; minds["Egypt"] = 74;
        Func<string, string, bool> anyone = (n, side) => n != "Brazil";
        List<string> readyNow = null, cooledNow = null;
        List<string> Muster(int day)
        {
            var a = new object[] { start.Date.AddDays(day), anyone, null, null };
            var due = (List<string>)rules.GetMethod("Muster", All).Invoke(call, a);
            readyNow = (List<string>)a[2]; cooledNow = (List<string>)a[3];
            return due;
        }
        Check(Muster(0).Count == 0 && readyNow.SequenceEqual(new[] { "Chile", "India", "Kenya" }) && cooledNow.Count == 0, "partners announce themselves, one that may not does not: " + string.Join(" ", readyNow));
        call = Call(rules, "Load", Call(R("StormSidecar"), "ParseJson", Call(R("WorldSidesRules"), "Json", Call(call, "Save"))));
        minds = (IDictionary<string, double>)Get(call, "Opinions");
        minds["Kenya"] = 70;
        Check(Muster(1).Count == 0 && readyNow.Count == 0 && cooledNow.SequenceEqual(new[] { "Kenya" }), "one whose goodwill falls stays out, also after a save");
        minds["Kenya"] = 100;
        Check(Muster(2).Count == 0 && readyNow.SequenceEqual(new[] { "Kenya" }) && Muster(3).SequenceEqual(new[] { "Chile", "India" }), "on the third day they come in, the warmest first");
        Call(call, "Join", "Chile", "blue", start.AddDays(3)); Call(call, "Join", "India", "red", start.AddDays(3));
        Check(Points(call, "blue") == 50 && Points(call, "red") == 50 && !minds.ContainsKey("Chile"), "each is worth 50 points and has no opinion any more");
        Check(Muster(5).Count == 0 && Muster(6).SequenceEqual(new[] { "Kenya" }), "the next no sooner than three days later");

        // 2. On Dynamic Campaign Mod's own campaign.
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            // No nation list on this version, so no neutrals: the members are checked, no war is run.
            Call(R("WorldScore"), "Bind", dcm);
            Console.WriteLine("World score: " + checks + " rule checks passed; members found in this older Dynamic Campaign Mod, no war run.");
            return;
        }
        var choice = R("WorldSideChoice");
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        Call(R("WorldScore"), "Install", dcm);
        Call(R("WorldLand"), "Install", dcm);
        Call(R("WorldNeutrals"), "Install", dcm, game);
        Check((bool)R("WorldNeutrals").GetProperty("Joining", All).GetValue(null, null), "neutral countries can join on this Dynamic Campaign Mod");
        bool Stopped() => (bool)R("WorldScore").GetField("stopped", All).GetValue(null);
        var own = (Dictionary<string, string>)Call(R("WorldSidesRules"), "Own", Call(R("StormSidecar"), "ParseJson", File.ReadAllText(file).TrimStart('\uFEFF')));
        object definition = Call(choice, "Make", file, own.Keys.ToDictionary(n => n, n => n == "Japan" ? "blue" : n == "China" ? "red" : "neutral"));
        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        object units = new Units().GetTransparentProxy();
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        object sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
        Call(sim, "Open");
        var begin = (DateTime)Get(state, "Now");
        void Run(double toDay) { for (var t = (DateTime)Get(state, "Now"); t < begin.AddDays(toDay); ) { t = t.AddMinutes(30); Call(sim, "Advance", t); Check(!Stopped(), "the score keeps running"); } }
        Run(days);
        object score = Score(state);
        Check(score != null && Tally(score, "blue", "Arrived") > 0 && Tally(score, "red", "Arrived") > 0, "deliveries of both sides count");
        Console.WriteLine("  after " + days + " days: needs met Blue " + Tally(score, "blue", "Arrived").ToString("0.00") + ", Red " + Tally(score, "red", "Arrived").ToString("0.00") +
            "; lanes lost " + Tally(score, "blue", "Lost").ToString("0.000") + " / " + Tally(score, "red", "Lost").ToString("0.000") + "; points " + Points(score, "blue") + " / " + Points(score, "red"));
        Check(((IDictionary<string, double>)Get(score, "Opinions")).Count == own.Count - 2, "every neutral country has an opinion");

        // Losses and battles through DCM's own calls.
        object P(double la, double lo) => New(T("Core.Geo.GeoPoint"), la, lo);
        double before = Tally(score, "red", "Lost"), need = (double)Call(Get(sim, "Flow"), "NeedOf", "red");
        Call(Get(sim, "Lanes"), "RecordSinking", "red", P(20, 120), Get(state, "Now"), 2, 0.04 * need, 0.0);
        Near(Tally(score, "red", "Lost") - before, 0.04, "two merchants through RecordSinking");
        object report = New(T("Core.State.BattleReport"));
        Set(report, "EngagementId", 900); Set(report, "At", Get(state, "Now")); Set(report, "Where", "off Kenya"); Set(report, "PlayerSideId", "blue"); Set(report, "Point", P(-4.5, 40.5));
        foreach (string side in new[] { "blue", "red" })
        {
            object result = New(T("Core.State.SideResult"));
            Set(result, "SideId", side); Set(result, "Victory", side == "blue"); Set(result, "ValueDestroyed", side == "blue" ? 400.0 : 0.0);
            ((IDictionary)Get(report, "Sides"))[side] = result;
        }
        double kenyaWas = Opinion(score, "Kenya"), coast = Tally(score, "blue", "Coast");
        Call(T("Core.Sim.Battles"), "Keep", state, report);
        Near(Tally(score, "blue", "Coast") - coast, 1, "a battle off Kenya's coast"); Near(Opinion(score, "Kenya"), kenyaWas + 5, "Kenya thanks Blue");
        Near(Tally(score, "blue", "Destroyed"), 400, "what Blue destroyed");
        object engagement = New(T("Core.State.Engagement"));
        Set(engagement, "Id", 900); Set(engagement, "PlayerSideId", "blue"); Set(engagement, "Point", P(-4.5, 40.5));
        object plan = New(T("Core.State.BattlePlan"));
        Set(plan, "Engagement", engagement);
        foreach (string kind in new[] { "Merchant", "Fishing" })
        {
            object unit = New(T("Core.State.NeutralUnit"));
            Set(unit, "Kind", Enum.Parse(T("Core.State.NeutralKind"), kind)); Set(unit, "Tag", kind);
            ((IList)Get(plan, "Neutrals")).Add(unit);
        }
        double chile = Opinion(score, "Chile");
        kenyaWas = Opinion(score, "Kenya");
        Call(Get(sim, "Battles"), "NeutralShipsSunk", plan, new List<(string, string, string, bool)> { ("Merchant", "red", "a", false), ("Fishing", "red", "b", false), ("Merchant", null, "c", false), ("Whale", "red", "d", false) });
        Check(!Stopped(), "neutral losses are read");
        Near(Tally(score, "red", "Ships"), 1, "one neutral merchant by Red"); Near(Tally(score, "red", "Boats"), 1, "one boat by Red"); Near(Tally(score, "blue", "Ships"), 0, "none by Blue");
        Near(Opinion(score, "Kenya"), Math.Min(100, kenyaWas + 40), "Kenya turns from Red"); Near(Opinion(score, "Chile"), chile + 7, "Chile less so");

        // Three merchants of a Red lane, off a battle the player leaves: one with
        // a Blue warship alongside, one dead in the water, one under way.
        object lane = ((IEnumerable)Call(Get(Get(sim, "Lanes"), "Network"), "LanesOf", "red")).Cast<object>().First();
        object convoy = New(T("Core.State.Convoy")), traffic = New(T("Core.State.TaskForce"));
        Set(convoy, "FromBaseId", Get(lane, "FromId")); Set(convoy, "ToBaseId", Get(lane, "ToId")); Set(convoy, "Ships", 3); Set(convoy, "LaneKey", Get(lane, "Key"));
        Set(traffic, "Id", 9001); Set(traffic, "Name", "Lane traffic"); Set(traffic, "SideId", "red"); Set(traffic, "Nation", "China"); Set(traffic, "Position", P(20, 125)); Set(traffic, "Convoy", convoy);
        object fight = New(T("Core.State.Engagement")), exitPlan = New(T("Core.State.BattlePlan"));
        Set(fight, "Id", 901); Set(fight, "PlayerSideId", "blue"); Set(fight, "EnemySideId", "red"); Set(fight, "Point", P(20, 125)); Set(fight, "At", Get(state, "Now"));
        ((IList)Get(fight, "Contacts")).Add(traffic);
        Set(exitPlan, "Engagement", fight);
        object blueForce = ((IEnumerable)Get(state, "TaskForces")).Cast<object>().First(t => (string)Get(t, "SideId") == "blue" && Get(t, "Convoy") == null && Call(Get(sim, "Detection"), "KindOf", t).ToString() == "Surface");
        ((IList)Get(fight, "Contacts")).Add(blueForce);
        var seen = Sea();
        var places = (IDictionary)New(typeof(Dictionary<,>).MakeGenericType(typeof(string), T("Core.Geo.GeoPoint")));
        void Afloat(string tag, string side, object force, object hull, bool dead, double nm)
        {
            object unit = New(T("Core.State.BattleUnit"));
            Set(unit, "Tag", tag); Set(unit, "SideId", side); Set(unit, "UnitIni", Get(hull, "UnitIni")); Set(unit, "Kind", Enum.Parse(T("Core.State.BattleUnitKind"), "Ship"));
            Set(unit, "TaskForce", force); Set(unit, "Hull", hull); Set(unit, "GroupId", Get(force, "Id")); Set(unit, "GroupName", Get(force, "Name")); Set(unit, "Position", P(20, 125 + nm / 56.4));
            ((IList)Get(exitPlan, "Units")).Add(unit);
            object ship = Ship(tag, null, false, dead, 0);
            Set(ship, "Lat", 20.0); Set(ship, "Lon", 125 + nm / 56.4); Set(ship, "Armed", side == "blue");
            seen.Add(ship);
            places[tag] = P(20, 125 + nm / 56.4);
        }
        for (int i = 0; i < 3; i++)
        {
            object hull = New(T("Core.State.Hull"));
            Set(hull, "Id", 90010 + i); Set(hull, "UnitIni", "civ_ms_freighter_a"); Set(hull, "Name", "Freighter " + (i + 1)); Set(hull, "Fuel", 1.0);
            ((IList)Get(traffic, "Ships")).Add(hull);
            Afloat("m" + i, "red", traffic, hull, i == 1, i * 40);
        }
        Afloat("w", "blue", blueForce, ((IList)Get(blueForce, "Ships"))[0], false, 1);
        R("WorldScore").GetField("Sea", All).SetValue(null, Delegate.CreateDelegate(typeof(Func<>).MakeGenericType(seen.GetType()), seen, typeof(WorldScoreTests).GetMethod(nameof(Self), All).MakeGenericMethod(seen.GetType())));
        object readback = New(T("Core.Sim.BattleExit").GetNestedType("Readback", All));
        Set(readback, "Hours", 1.0); Set(readback, "Alive", places); Set(readback, "Ended", places);
        object pool = Get(state, "SeaLanes");
        double need20 = 0.02 * (double)Call(Get(sim, "Flow"), "NeedOf", "red"), redHad = (double)Call(pool, "TonnageOf", "red"), blueNeed = (double)Call(Get(sim, "Flow"), "NeedOf", "blue");
        ((IDictionary<string, double>)Get(pool, "Tonnage"))["blue"] = blueNeed / 2;
        before = Tally(score, "red", "Lost");
        T("Core.Sim.BattleExit").GetMethods(All).Single(m => m.Name == "Leave" && m.GetParameters().Length == 3).Invoke(null, new[] { sim, exitPlan, readback });
        Check(!Stopped(), "a battle is left");
        Near(Tally(score, "blue", "Taken"), 1, "one merchant taken over"); Near(Tally(score, "blue", "Abandoned"), 1, "one abandoned");
        Near(Tally(score, "red", "Lost") - before, 0.04, "DCM itself counts both as lost to their lane");
        Near(redHad - (double)Call(pool, "TonnageOf", "red"), 2 * need20, "and takes them from Red's merchant fleet");
        Near((double)Call(pool, "TonnageOf", "blue") - blueNeed / 2, 0.02 * blueNeed, "the one taken over joins Blue's");
        var told = ((IEnumerable)Get(state, "Messages")).Cast<object>().Select(m => (string)Get(m, "Text")).ToList();
        foreach (string text in told.Where(m => m.Contains("Freighter"))) Console.WriteLine("  > " + text);
        Check(told.Any(m => m.StartsWith("We boarded and took over 1 enemy supply ship: Freighter 1.")) && told.Any(m => m.StartsWith("1 enemy supply ship abandoned by the crew") && m.Contains("Freighter 2")), "and the player is told");

        // Friends: credits, and reports of the enemy off the coast.
        ((IDictionary<string, double>)Get(score, "Opinions"))["Kenya"] = 80;
        object raider = ((IEnumerable)Get(state, "TaskForces")).Cast<object>().First(t => (string)Get(t, "SideId") == "red" && !(bool)Get(t, "AtSea") && Get(t, "Convoy") == null &&
            Call(Get(sim, "Detection"), "KindOf", t).ToString() == "Surface");
        Set(raider, "PortId", null); Set(raider, "Position", P(-4.5, 40.5));
        var contacts = (IDictionary)Get(Call(state, "IntelOf", "blue"), "Contacts");
        contacts.Remove(Get(raider, "Id"));
        int friends = ((List<string>)Call(score, "Friends", "blue")).Count, pay = (int)Call(score, "Pay", "blue");
        Set(score, "Watch", Get(state, "Now"));
        object world = Call(R("WorldScore"), "Of", state);
        Call(R("WorldScore"), "Watch", world, state);
        Check(contacts.Contains(Get(raider, "Id")) && (string)Get(contacts[Get(raider, "Id")], "Source") == "Kenya's coast watch", "Kenya reports the raider to Blue");
        var purse = (Dictionary<string, int>)Get(state, "Points");
        int had = purse["blue"];
        Call(R("WorldScore"), "Pay", world, state);
        Check(friends >= 1 && pay >= 20 && purse["blue"] == had + pay, "friendly countries' credits arrive: " + pay);
        Check(((IEnumerable)Get(state, "Messages")).Cast<object>().Any(m => ((string)Get(m, "Text")).StartsWith("Credits from friendly countries: +" + pay)), "and are told");
        var flagsNow = (Dictionary<string, string>)Call(R("WorldScore"), "Flags", world, state);
        Check(flagsNow["Kenya"] == "red", "the raider shows Red's flag off Kenya");

        // The page.
        var lines = (List<string>)Call(R("WorldScore"), "Report", state, "blue");
        foreach (string line in lines) Console.WriteLine("  | " + line);
        Check(lines[0].StartsWith("#CAMPAIGN SCORE") && lines.Any(l => l.StartsWith("Partner: Kenya +80")), "the page shows the score and Kenya");

        // 3. Saved and loaded by DCM; and by DCM alone, as without MNO.
        object header = New(T("Core.State.CampaignSave").GetNestedType("Header", All));
        Set(header, "CampaignId", Get(definition, "id"));
        string json = (string)Call(T("Core.State.CampaignSave"), "Write", state, header);
        var parsed = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", json);
        Check(parsed.Keys.SequenceEqual(new[] { "$id", "Header", "State", "SestGco" }), "the save is DCM's own with the record behind it: " + string.Join(" ", parsed.Keys));
        object Load(string text)
        {
            var a = new object[] { text, definition, null, null };
            object loaded = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, a);
            Check(loaded != null, "DCM reads the save: " + a[3]);
            Set(loaded, "Definition", definition);
            return loaded;
        }
        object back = Score(Load(json));
        Check(!ReferenceEquals(back, score) && Text(back) == Text(score), "the loaded game has the saved game's score");
        object earlier = Score(Load(json.Substring(0, json.LastIndexOf(",\"SestGco\":", StringComparison.Ordinal)) + "}"));
        Check(Points(earlier, "blue") == 0 && (DateTime)Get(earlier, "Since") == (DateTime)Get(state, "Now"), "a save made before this counts from where it stands");
        object broken = Score(Load(json.Replace("\"since\":", "\"sunce\":")));
        Check(Points(broken, "blue") == 0 && !Stopped(), "a damaged record begins again and stops nothing");

        // The loaded game goes on.
        object state2 = Load(json);
        object sim2 = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state2, nav, units });
        double arrived = Tally(Score(state2), "blue", "Arrived");
        for (var t = (DateTime)Get(state2, "Now"); t < begin.AddDays(Math.Ceiling(days) + 0.1); ) { t = t.AddMinutes(30); Call(sim2, "Advance", t); }
        Check(!Stopped() && Tally(Score(state2), "blue", "Arrived") > arrived && Tally(Score(state2), "blue", "FriendDays") >= 1, "a loaded war counts on from there");

        // 4. A neutral country joins the war (WorldNeutrals.cs): India for Blue, Russia for Red.
        var neutrals = R("WorldNeutrals");
        string At(object of, string nation) => (string)Call(neutrals, "SideOf", of, nation);
        bool Strike(object of, string side, string nation) => (bool)Call(neutrals, "MayStrike", of, side, nation);
        Check(At(state2, "India") == "neutral" && !Strike(state2, "blue", "India") && Strike(state2, "blue", "China") && !Strike(state2, "blue", "Japan") && At(state2, "Atlantis") == null, "who may be struck, before");
        var may = (Func<string, string, bool>)Call(neutrals, "May", state2);
        Check(may("India", "blue") && may("Russia", "red") && !may("Japan", "red"), "neutral countries may join, those at war may not");
        object score2 = Score(state2);
        var asked = (IDictionary<string, double>)Get(score2, "Opinions");
        foreach (string n in asked.Keys.ToList()) asked[n] = 0;
        asked["India"] = 90; asked["Russia"] = -90;
        List<string> due = null;
        for (var t = (DateTime)Get(state2, "Now"); (due = (List<string>)neutrals.GetField("due", All).GetValue(null)).Count == 0 && t < begin.AddDays(9); )
        {
            // Nobody answers a contact here: the groups pass each other.
            t = t.AddMinutes(30); Set(state2, "PendingEngagement", null); Call(sim2, "Advance", t);
            asked["India"] = 90; asked["Russia"] = -90;
        }
        Check(!Stopped() && due.SequenceEqual(new[] { "India", "Russia" }), "after three days both are due: " + string.Join(" ", due));
        var warned = ((IEnumerable)Get(state2, "Messages")).Cast<object>().Select(m => (string)Get(m, "Text")).ToList();
        Check(warned.Any(m => m.StartsWith("India is ready to join the war on our side")) && warned.Any(m => m.StartsWith("Russia is ready to join the war on the enemy's side")), "both were announced");
        Set(state2, "PendingEngagement", null);
        string untouched = (string)Call(T("Core.State.CampaignSave"), "Write", state2, header);
        int groups = ((ICollection)Get(state2, "TaskForces")).Count, wings = ((ICollection)Get(state2, "Squadrons")).Count;
        object grown = Call(neutrals, "Grown", sim2, due);
        Check((string)Call(T("Core.State.CampaignSave"), "Write", state2, header) == untouched, "the running game is not changed by it");
        // DCM's session cannot open a game without Unity: the way a fault in the game goes.
        Call(neutrals, "Enter", sim2, state2, due);
        var sulking = (HashSet<string>)neutrals.GetField("refused", All).GetValue(null);
        Check(sulking.SetEquals(due) && !((Func<string, string, bool>)Call(neutrals, "May", state2))("India", "blue") && (string)Call(T("Core.State.CampaignSave"), "Write", state2, header) == untouched && At(state2, "India") == "neutral",
            "when a country cannot be brought in it stays neutral and the war goes on as it was");
        sulking.Clear();
        grown = Call(neutrals, "Grown", sim2, due);
        object wide = Get(grown, "Definition");
        var bases = ((IEnumerable)Get(wide, "bases")).Cast<object>().ToList();
        var held = (IDictionary<string, string>)Get(grown, "BaseOwner");
        Check((string)Get(wide, "id") == (string)Get(definition, "id") && !ReferenceEquals(wide, definition), "the same campaign id, so the same saves");
        Check(((IEnumerable)Get(definition, "bases")).Cast<object>().Select(b => (string)Get(b, "id")).SequenceEqual(bases.Take(((ICollection)Get(definition, "bases")).Count).Select(b => (string)Get(b, "id"))), "the bases it had stand as they were");
        foreach (var p in new[] { new[] { "India", "blue" }, new[] { "Russia", "red" } })
        {
            var mine = bases.Where(b => (string)Get(b, "nation") == p[0]).Select(b => (string)Get(b, "id")).ToList();
            var fleet = ((IEnumerable)Get(grown, "TaskForces")).Cast<object>().Where(t => ((IEnumerable)Get(t, "Ships")).Cast<object>().Any(h => mine.Contains((string)Get(h, "HomeId")))).ToList();
            var air = ((IEnumerable)Get(grown, "Squadrons")).Cast<object>().Where(q => mine.Contains((string)Get(q, "BaseId"))).ToList();
            Check(mine.Count > 1 && mine.All(b => held[b] == p[1]) && fleet.Count > 0 && air.Count > 0 && fleet.All(t => (string)Get(t, "SideId") == p[1] && !(bool)Get(t, "AtSea")) && air.All(q => (string)Get(q, "SideId") == p[1]), p[0] + " brings bases, ships in port and aircraft");
            Check(At(grown, p[0]) == p[1] && Strike(grown, p[1] == "blue" ? "red" : "blue", p[0]) && !Strike(grown, p[1], p[0]), p[0] + " may be struck by its enemy alone");
        }
        var ids = ((IEnumerable)Get(grown, "TaskForces")).Cast<object>().Concat(((IEnumerable)Get(grown, "Squadrons")).Cast<object>()).Select(m => (int)Get(m, "Id"))
            .Concat(((IEnumerable)Get(grown, "Squadrons")).Cast<object>().SelectMany(q => ((IEnumerable)Get(q, "Airframes")).Cast<object>()).Select(f => (int)Get(f, "Id"))).ToList();
        var hulls = ((IEnumerable)Get(grown, "TaskForces")).Cast<object>().SelectMany(t => ((IEnumerable)Get(t, "Ships")).Cast<object>()).Select(h => (int)Get(h, "Id")).ToList();
        Check(ids.Distinct().Count() == ids.Count && hulls.Distinct().Count() == hulls.Count && ((ICollection)Get(grown, "TaskForces")).Count > groups && ((ICollection)Get(grown, "Squadrons")).Count > wings, "every ship and aircraft has a number of its own");
        // Russia brings its soil and its divisions into the land war.
        var landsBefore = (IDictionary<string, string>)Get(definition, "landNations"); var landsNow = (IDictionary<string, string>)Get(wide, "landNations");
        Check(landsBefore["Russia"] == "neutral" && landsNow["Russia"] == "red" && landsNow["Belarus"] == "red" && landsNow["Poland"] == "neutral", "Russia's and Belarus' soil is Red's now");
        var army = ((IEnumerable)Get(Get(grown, "Fronts"), "Divisions")).Cast<object>().ToList();
        Check(army.Count(d => (string)Get(d, "Nation") == "Russia") > 3 && army.Select(d => (string)Get(d, "Id")).Distinct().Count() == army.Count, "with its divisions: " + army.Count);
        object score3 = Score(grown);
        Check(!((IDictionary<string, double>)Get(score3, "Opinions")).ContainsKey("India") && Tally(score3, "blue", "Allies") == 1 && Tally(score3, "red", "Allies") == 1, "their opinions are settled and count");
        foreach (string text in ((IEnumerable)Get(grown, "Messages")).Cast<object>().Select(m => (string)Get(m, "Text")).Where(m => m.Contains("joined the war"))) Console.WriteLine("  > " + text);
        Check(((List<string>)Call(R("WorldScore"), "Report", grown, "blue")).Contains("On our side: India"), "F11 names them");

        // The war goes on with them, through a save, and the save from before still opens.
        object sim3 = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { grown, nav, units });
        var joinedAt = (DateTime)Get(grown, "Now");
        for (var t = joinedAt; t < joinedAt.AddDays(1.5); ) { t = t.AddMinutes(30); Set(grown, "PendingEngagement", null); Call(sim3, "Advance", t); }
        Check(!Stopped() && !(bool)neutrals.GetField("stopped", All).GetValue(null), "the war runs on with both");
        foreach (string b in held.Keys.Where(b => bases.Any(x => (string)Get(x, "id") == b && (string)Get(x, "nation") == "Russia"))) Check(held[b] == "red", "Russia holds " + b);
        Check(!((IEnumerable)Get(Get(grown, "Fronts"), "Threats")).Cast<object>().Any(), "and no base is cut off on its own soil");
        string after = (string)Call(T("Core.State.CampaignSave"), "Write", grown, header);
        var keys = ((Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", after)).Keys;
        Check(keys.SequenceEqual(new[] { "$id", "Header", "State", "SestJoined", "SestGco" }), "the save names them: " + string.Join(" ", keys));
        object Open(string text, object with)
        {
            var a = new object[] { text, with, null, null };
            object loaded = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, a);
            Check(loaded != null, "DCM reads the save: " + a[3]);
            return loaded;
        }
        object later = Open(after, definition);
        Check(At(later, "India") == "blue" && At(later, "Russia") == "red" && Text(Score(later)) == Text(Score(grown)), "opened from the start page with the line-up's own campaign, they are still in the war");
        object sim4 = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { later, nav, units });
        Call(sim4, "Advance", ((DateTime)Get(later, "Now")).AddHours(3));
        Check(!((IEnumerable)Get(later, "Messages")).Cast<object>().Any(m => ((string)Get(m, "Text")).StartsWith("New on the campaign's map")), "with nothing left to add");
        object past = Open(json, wide);
        Check(At(past, "India") == "neutral" && !((IDictionary<string, string>)Get(past, "BaseOwner")).ContainsKey(bases.Last() is object b0 ? (string)Get(b0, "id") : ""), "an earlier save opened from the grown war has them neutral");
        var follow = new object[] { definition, later };
        neutrals.GetMethod("BeforeMakeLoaded", All).Invoke(null, follow);
        Check(ReferenceEquals(follow[0], Get(later, "Definition")), "DCM goes on with the campaign of the save");

        // A save from before a nation joined GCO's list has a shorter code: it opens
        // under that id (WorldSavedGames.cs) and keeps it with its joined countries.
        string code = (string)Get(definition, "id"), shorter = code.Substring(0, code.Length - 1);
        object old = Call(R("WorldSideChoice"), "MakeFor", definition, shorter), opened = Open(after.Replace(code, shorter), old);
        Check((string)Get(Get(opened, "Definition"), "id") == shorter && At(opened, "India") == "blue", "an older, shorter code stays the save's id when countries have joined");

        // Another author's campaign is left alone.
        Set(definition, "id", "somebody.elses");
        Check(Score(state) == null && ((List<string>)Call(R("WorldScore"), "Report", state, "blue")).Count == 0 && !((string)Call(T("Core.State.CampaignSave"), "Write", state, header)).Contains("SestGco"), "other campaigns have no score and plain saves");
        Console.WriteLine("World score: " + checks + " checks passed against Dynamic Campaign Mod's own campaign simulation; no Unity, stand-in units and seas, no PC gameplay claim.");
    }
}
