using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// The GCO features that meet at a battle's end and in a save, all switched on
// at once as the game has them, on DCM's own campaign code (each has its own
// test alone): base access in a Career, campaign missiles flown through a
// battle, missiles and the clock moving on afterwards, pallet strikes, what
// aircraft have left, the fixed fleet, the score and the countries that join.
// 1. A naval base Career with a strike in the air: after a battle of two hours
//    the strike has lost what the battle cost it, has flown the two hours once,
//    the clock has too, and the host's job and the port are as they were.
// 2. A strike whose target stood in the battle does not strike it again.
// 3. Such a Career saved and loaded keeps all of it; a save from before these
//    features loads with every base open and is written without a new member.
// 4. With a save file given: that save is loaded, every base in it is open, it
//    is written without a new member, and its strikes can be looked at for a
//    battle without changing it.
// No Unity, no battle fought: the battle's outcome is made up here.
// Usage: GcoTogetherTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> [a save of this campaign]
static class GcoTogetherTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static object nav, units, definition, state, sim;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static FieldInfo Field(object value, string name)
    {
        for (Type t = value as Type ?? value.GetType(); t != null; t = t.BaseType) if (t.GetField(name, All | BindingFlags.DeclaredOnly) is FieldInfo f) return f;
        return null;
    }
    static object Get(object value, string name) => Field(value, name) is FieldInfo f ? f.GetValue(value is Type ? null : value) : (value as Type ?? value.GetType()).GetProperty(name, All).GetValue(value is Type ? null : value, null);
    static void Set(object value, string name, object to) => Field(value, name).SetValue(value is Type ? null : value, to);
    static object New(Type t, params object[] args) => args.Length == 0 ? Activator.CreateInstance(t, true) : Activator.CreateInstance(t, All, null, args, null);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).First(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType || Nullable.GetUnderlyingType(p.ParameterType) != null : p.ParameterType.IsInstanceOfType(a)).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static List<object> Each(object list) => ((IEnumerable)list).Cast<object>().ToList();
    static object Point(double lat, double lon) => New(T("Core.Geo.GeoPoint"), lat, lon);
    static object Offset(object from, double bearing, double nm) => Call(T("Core.Geo.GeoPoint"), "Offset", from, bearing, nm);
    static double Apart(object a, object b) => (double)Call(T("Core.Geo.GeoPoint"), "DistanceNm", a, b);
    static DateTime Now => (DateTime)Get(state, "Now");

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
                    case "Ship": value = New(T("Core.Data.ShipSpec")); Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true); break;
                    case "Aircraft":
                        value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0); Set(value, "CruiseKnots", 400.0);
                        object fit = New(T("Core.Data.LoadoutSpec")); Set(fit, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(fit); break;
                    case "Weapon":
                        value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); Set(value, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile"));
                        Set(value, "Land", true); Set(value, "RangeNm", 500.0); Set(value, "SpeedKnots", 500.0); Set(value, "Power", 100.0); Set(value, "AltitudeFt", 500.0); break;
                    case "AmmoCategory": value = Enum.Parse(T("Core.Data.AmmoCategory"), "Missile"); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": case "Equals": value = false; break;
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    static readonly string[] Features = { "WorldFixedFleet", "WorldBaseAccess", "WorldScore", "WorldNuclear", "WorldSpace", "WorldCalm", "WorldZones", "WorldSkip", "WorldWeek", "WorldBattleSize", "WorldNeutrals", "PalletStrikes", "FlightStores", "SalvosFlyOn", "WorldMovesOn", "BattleSalvos" };
    static void Runs(string after)
    {
        foreach (string f in Features) Check(!(bool)Get(R(f), "stopped"), f + " stopped itself " + after);
    }

    static void Career(string id)
    {
        object start = Each(Get(Get(definition, "careerStarts"), "starts")).Single(s => (string)Get(s, "id") == id), options = New(T("Core.State.StartOptions"));
        string nation = ((List<string>)Get(start, "nations"))[0];
        Set(options, "PlayerSideId", Get(Each(Get(definition, "sides")).First(s => ((List<string>)Get(s, "nations")).Contains(nation)), "id")); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career")); Set(options, "CareerStartId", id); Set(options, "CareerNation", nation);
        Set(options, "CareerPick", T("Core.Sim.CareerStarts").GetMethod("DefaultPick", All).Invoke(null, new[] { definition, units, start, nation, null }));
        state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        string why = (string)Call(T("Core.Sim.GameStart"), "Apply", sim, options);
        Check(why == null, id + " begins: " + why);
        Call(sim, "Open");
    }

    static int next = 900000;
    static object Group(string side, string name, object at)
    {
        object g = New(T("Core.State.TaskForce")), hull = New(T("Core.State.Hull"));
        Set(g, "Id", next += 10); Set(g, "Name", name); Set(g, "SideId", side); Set(g, "Position", at); Set(g, "SpeedKnots", 20.0);
        Set(hull, "Id", next += 10); Set(hull, "Name", name + " 1"); Set(hull, "UnitIni", "made_up_ship"); Set(hull, "Fuel", 0.9); ((IList)Get(g, "Ships")).Add(hull);
        ((IList)Get(state, "TaskForces")).Add(g);
        return g;
    }
    static object Strike(string name, object from, object aim, int count, string baseId = null)
    {
        object s = New(T("Core.State.Salvo")), leg = New(T("Core.State.RoutePoint"));
        Set(s, "Id", next += 10); Set(s, "Name", name); Set(s, "SideId", "blue"); Set(s, "Nation", "US"); Set(s, "Position", from); Set(s, "SpeedKnots", 500.0); Set(s, "Weapon", "made_up_missile"); Set(s, "Count", count);
        Set(s, "BaseId", baseId); Set(s, "LaunchedAt", Now); Set(s, "LaunchedFrom", from); Set(s, "UnitIni", "made_up_aircraft"); Set(s, "Aircraft", 2);
        Set(leg, "Point", aim); ((IList)Get(s, "Route")).Add(leg); ((IList)Get(state, "Salvos")).Add(s);
        return s;
    }

    // A battle the player fought, through DCM's own way out. `lost` of every strike in it were shot down.
    static void Fight(object us, object them, double hours, int lost, string targetBase = null, object targetAt = null)
    {
        object e = New(T("Core.State.Engagement")), plan = New(T("Core.State.BattlePlan"));
        Set(e, "Id", next += 10); Set(e, "Point", Get(us, "Position")); Set(e, "PlayerSideId", "blue"); Set(e, "EnemySideId", "red"); Set(e, "At", Now);
        Set(plan, "Engagement", e); Set(state, "PendingEngagement", e);
        var ended = (IDictionary)New(typeof(Dictionary<,>).MakeGenericType(typeof(string), T("Core.Geo.GeoPoint")));
        var away = new HashSet<string>();
        int n = 0;
        foreach (object g in new[] { us, them })
        {
            object u = New(T("Core.State.BattleUnit")), hull = Each(Get(g, "Ships")).Single(); string tag = "Ship " + ++n;
            Set(u, "Tag", tag); Set(u, "SideId", Get(g, "SideId")); Set(u, "UnitIni", "made_up_ship"); Set(u, "Kind", Enum.Parse(T("Core.State.BattleUnitKind"), "Ship")); Set(u, "Position", Get(g, "Position"));
            Set(u, "GroupId", Get(g, "Id")); Set(u, "GroupName", Get(g, "Name")); Set(u, "TaskForce", g); Set(u, "Hull", hull); if (g == them) away.Add(tag); ((IList)Get(plan, "Units")).Add(u); ended[tag] = Get(g, "Position");
        }
        if (targetBase != null)
        {
            object u = New(T("Core.State.BattleUnit"));
            Set(u, "Tag", "Land 1"); Set(u, "SideId", "red"); Set(u, "Kind", Enum.Parse(T("Core.State.BattleUnitKind"), "Land")); Set(u, "Position", targetAt); Set(u, "BaseId", targetBase); Set(u, "UnitIni", "x");
            ((IList)Get(plan, "Units")).Add(u); ended["Land 1"] = targetAt;
        }
        // What BattleSalvos knows at the end of such a battle.
        object battle = Call(R("BattleSalvos"), "Open", plan, sim);
        object gone = Enum.Parse(R("BattleSalvoRules").GetNestedType("Fate", All), "Lost");
        foreach (object strike in Each(Get(battle, "Strikes")))
        {
            int k = 0;
            foreach (object shot in Each(Get(strike, "Shots"))) { Set(shot, "Entered", true); if (k++ < lost) { Set(shot, "Fate", gone); Set(shot, "FateHours", 0.1); } }
            if (Each(Get(strike, "TargetSpots")).Count > 0) Set(strike, "TargetInBattle", true);
        }
        Set(R("BattleSalvos"), "battle", battle);
        object readback = New(T("Core.Sim.BattleExit").GetNestedType("Readback", All));
        Set(readback, "Hours", hours); Set(readback, "Alive", ended); Set(readback, "Ended", ended); Set(readback, "OutOfBattle", away);
        Call(T("Core.Sim.BattleExit"), "Leave", sim, plan, readback);
        Call(T("Game.Session.BrokenObjectsWatch"), "AfterBattle", state);
    }

    static object Record(object of) => Call(R("WorldBaseAccess"), "Of", of);
    static string Json(object o) => (string)Call(R("WorldSidesRules"), "Json", o);
    static List<string> Shut(object of) => Each(Get(definition, "bases")).Select(b => (string)Get(b, "id")).Where(id => (bool)R("WorldBaseAccess").GetMethod("Closed", All, null, new[] { typeof(object), typeof(string) }, null).Invoke(null, new[] { of, id })).ToList();
    static string Write(object of)
    {
        object header = New(T("Core.State.CampaignSave").GetNestedType("Header", All));
        Set(header, "CampaignId", Get(definition, "id")); Set(header, "CampaignTime", Get(of, "Now"));
        return (string)T("Core.State.CampaignSave").GetMethod("Write", All).Invoke(null, new[] { of, header });
    }
    static object Read(string text)
    {
        var args = new object[] { text, definition, null, null };
        object read = T("Core.State.CampaignSave").GetMethods(All).Single(m => m.Name == "Read" && m.GetParameters().Length == 4).Invoke(null, args);
        Check(read != null, "DCM reads the save: " + args[3]);
        return read;
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null) { Console.WriteLine("GCO together: this Dynamic Campaign Mod has no war to run"); return; }
        units = new Units().GetTransparentProxy();
        definition = Call(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
        object map = T("Core.Geo.Heightmap").GetMethod("Made", All).Invoke(null, new object[] { Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000) });
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });

        // The ammunition files, as far as this test has any: one missile, and a pallet box of eight of them.
        Func<string, Func<string, string, string>> files = ammo => (section, key) =>
            ammo == "made_up_box" ? key == "Type" ? "Missile" : key == "MaxVelocity" ? "85" : key == "NumberOfSubmunitionLaunchers" ? "1" : key == "Submunition1Ammunition" ? "made_up_missile" : key == "Submunition1Count" ? "8" : ""
            : key == "MaxVelocity" ? "500" : key == "Type" ? "Missile" : "";
        Set(R("PalletStrikes"), "Open", files);

        // All on, in the order RuntimeFixesMod.cs starts them.
        foreach (string f in Features)
        {
            if (f == "BattleSalvos") { Check((bool)Call(R(f), "Bind", dcm), f + " finds its members"); Call(R(f), "Install"); } // without the game's own frame
            else Call(R(f), "Start", game);
        }
        Runs("at the start");

        // 1. A naval base Career, a strike passing through a battle far from the port.
        const string port = "med_souda_bay_nsa";
        Career("gco_us_navbase_souda");
        object tree = Get(state, "Command");
        string goal = (string)Get(Record(state), "Goal");
        int order = (int)Get(Record(state), "Order");
        Check(goal != null && order != 0, "a host asks for help at Souda Bay: " + goal);
        ((IList)Get(state, "Salvos")).Clear();
        // Only his own group and this test's are at sea: the clock is to run on, not the whole war.
        int mine = (int)Get(Get(tree, "PlayerNode"), "MoverId");
        var groups = (IList)Get(state, "TaskForces");
        foreach (object g in Each(groups)) if ((int)Get(g, "Id") != mine) groups.Remove(g);
        object sea = Point(0, -30), us = Group("blue", "Ours", sea), them = Group("red", "Theirs", Offset(sea, 90, 20));
        object from = Offset(sea, 270, 60), strike = Strike("Eagle 7", from, Offset(from, 90, 2500), 24);
        DateTime start = Now;
        Fight(us, them, 2, 5);
        Runs("after the battle");
        double ran = (Now - start).TotalHours, flew = Apart(from, Get(strike, "Position"));
        Check((int)Get(strike, "Count") == 19, "24 flew in, 5 were lost: " + Get(strike, "Count") + " fly on");
        Check(Math.Abs(flew - 1000) < 20, "they flew the battle's two hours once: " + flew.ToString("0") + " nm");
        Check(ran > 0.1 && ran < 2.01, "the clock ran on: " + ran.ToString("0.00") + " h");
        Check(Call(Get(state, "Command"), "NodeOfBase", port) is object node && (int)Get(node, "ParentId") == (int)Get(Get(Get(state, "Command"), "PlayerNode"), "Id"), "Souda Bay is still under his command");
        Check((string)Get(Record(state), "Goal") == goal && (int)Get(Record(state), "Order") == order, "and the host's job still runs");
        Console.WriteLine("  Souda Bay: the battle took 2 h, the clock ran " + ran.ToString("0.00") + " h, 19 of 24 missiles flew " + flew.ToString("0") + " nm; job for " + goal + " runs on");

        // 3a. Saved and loaded.
        string text = Write(state);
        object back = Read(text);
        Check(Json(Call(Record(back), "Save")) == Json(Call(Record(state), "Save")) && Shut(back).SequenceEqual(Shut(state)) && Shut(back).Count > 0, "the loaded Career has the same bases closed: " + Shut(back).Count);
        Check(Each(Get(back, "Salvos")).Any(s => (string)Get(s, "Name") == "Eagle 7" && (int)Get(s, "Count") == 19), "and the strike with 19 missiles");
        foreach (string member in new[] { "SestAccess", "SestGco" }) Check(text.Split(new[] { ",\"" + member + "\":" }, StringSplitOptions.None).Length == 2, member + " is in the save once");
        string again = Write(back);
        Check(Json(Call(Record(Read(again)), "Save")) == Json(Call(Record(state), "Save")), "and a second time");
        // A member of another mod behind MNO's own (the Construction Extension's).
        object score = Get(Call(R("WorldScore"), "Of", state), "Score");
        string behind = text.Substring(0, text.LastIndexOf('}')) + ",\"DCMBuildings\":{\"v\":1}}";
        object beside = Read(behind);
        Check(Json(Call(Get(Call(R("WorldScore"), "Of", beside), "Score"), "Save")) == Json(Call(score, "Save")) && Record(beside) != null, "the score and the record are read with another mod's member behind them");
        string older = text.Replace(",\"SestAccess\":" + Json(Call(Record(state), "Save")), "");
        object old = Read(older);
        Check(older.Length < text.Length && Record(old) == null && Shut(old).Count == 0 && !Write(old).Contains("SestAccess"), "a save from before has every base open and stays so");

        // 2. The strike's target stands in the battle: nothing of it arrives again when the clock runs on.
        ((IList)Get(state, "Salvos")).Clear();
        object target = Each(Get(definition, "bases")).First(b => (string)Call(state, "OwnerOf", Get(b, "id")) == "red" && Get(b, "kind").ToString() == "AirBase");
        object at = Call(state, "Position", target);
        ((IList)Get(state, "TaskForces")).Remove(us); ((IList)Get(state, "TaskForces")).Remove(them);
        us = Group("blue", "Ours", Offset(at, 75, 59)); them = Group("red", "Theirs", Offset(at, 75, 70));
        strike = Strike("Eagle 8", Offset(at, 108, 110), at, 12, (string)Get(target, "id"));
        int told = Each(Get(state, "Messages")).Count;
        Fight(us, them, 1, 2, (string)Get(target, "id"), at);
        Runs("after the second battle");
        var said = Each(Get(state, "Messages")).Skip(told).Select(m => (string)Get(m, "Text") ?? "").ToList();
        Check(!Each(Get(state, "Salvos")).Contains(strike) && !said.Any(m => m.Contains("missiles shot down")), "all 12 were spent in the battle and none arrives on the map: " + string.Join(" | ", said));
        Check(said.Count(m => m.StartsWith("Eagle 8's 12 ")) == 1, "the player is told once");

        // Missiles still in their pallet on the map would only fall in a battle: they stay there, whole.
        object boxes = Strike("Hawk 7", Offset(at, 108, 110), at, 2), e0 = New(T("Core.State.Engagement")), p0 = New(T("Core.State.BattlePlan"));
        Set(boxes, "Weapon", "made_up_box");
        Strike("Eagle 9", Offset(at, 108, 110), at, 3);
        Set(e0, "Point", Offset(at, 75, 59)); Set(e0, "PlayerSideId", "blue"); Set(e0, "EnemySideId", "red"); Set(p0, "Engagement", e0);
        var inIt = Each(Get(Call(R("BattleSalvos"), "Open", p0, sim), "Strikes"));
        Check(inIt.Count == 1 && (string)Get(inIt[0], "Name") == "Eagle 9" && (int)Get(boxes, "Count") == 2, "an unopened pallet stays on the map");

        // 4. A real save.
        if (args.Length > 4)
        {
            string real = File.ReadAllText(Path.GetFullPath(args[4]));
            const string sided = "sest.world_sandbox_2028.sides.";
            int named = real.IndexOf("\"" + sided, StringComparison.Ordinal);
            if (named >= 0)
            {
                // Begun with the player's own sides: the campaign of that line-up, as WorldSideChoice makes it.
                string id = real.Substring(named + 1, real.IndexOf('"', named + 1) - named - 1);
                object root = Call(R("StormSidecar"), "ParseJson", File.ReadAllText(args[3]).TrimStart('\uFEFF')), own = Call(R("WorldSidesRules"), "Own", root);
                Call(R("WorldSidesRules"), "Apply", root, Call(R("WorldSidesRules"), "Decode", id.Substring(sided.Length), own), id);
                var make = T("Core.Data.CampaignDefinition").GetMethod("FromText", All);
                var a = make.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
                a[0] = Json(root); a[1] = Path.GetFullPath(args[3]);
                definition = make.Invoke(null, a);
            }
            state = Read(real);
            Runs("on the given save");
            Check(Record(state) == null && Shut(state).Count == 0, "the given save has every base open");
            sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
            string plain = Write(state);
            Check(!plain.Contains("SestAccess"), "it is written without a new member");
            var salvos = Each(Get(state, "Salvos"));
            foreach (object s in salvos)
            {
                object e = New(T("Core.State.Engagement")), plan = New(T("Core.State.BattlePlan"));
                Set(e, "Id", next += 10); Set(e, "Point", Get(s, "Position")); Set(e, "PlayerSideId", "blue"); Set(e, "EnemySideId", "red"); Set(plan, "Engagement", e);
                object battle = Call(R("BattleSalvos"), "Open", plan, sim);
                Console.WriteLine("  the save's strike " + Get(s, "Name") + ": " + Get(s, "Count") + " x " + Get(s, "Weapon") + ", in a battle beneath it " + Each(Get(battle, "Strikes")).Sum(x => Each(Get(x, "Shots")).Count));
            }
            Check(Write(state) == plain, "looking at its strikes changes nothing");
            Check(Write(Read(plain)) == plain, "written, loaded and written again it is the same");
            Runs("at the end");
            Console.WriteLine("  the given save: " + Each(Get(state, "TaskForces")).Count + " groups, " + Each(Get(state, "Flights")).Count + " flights, " + salvos.Count + " strikes, every base open");
        }
        Console.WriteLine("GCO together: " + checks + " checks passed");
    }
}
