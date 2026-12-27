using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// WorldMovesOn.cs on Dynamic Campaign Mod's own war, started from GCO's own
// campaign with a made up unit list: DCM's BattleExit.Leave brings in a battle
// of some hours, the hook where DCM looks after its objects runs the clock on by
// DCM's own CampaignSim.Advance, and what sailed, flew, burned and waited is
// compared with what it should have.
// No Unity, nothing drawn, no battle fought.
// Usage: WorldMovesOnTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldMovesOnTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static FieldInfo Field(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType) if (t.GetField(name, All) is FieldInfo f) return f;
        return null;
    }
    static object Get(object value, string name) => Field(value, name) is FieldInfo f ? f.GetValue(value) : value.GetType().GetProperty(name, All).GetValue(value, null);
    static void Set(object value, string name, object to) => Field(value, name).SetValue(value, to);
    static object New(Type t, params object[] args) => args.Length == 0 ? Activator.CreateInstance(t, true) : Activator.CreateInstance(t, All, null, args, null);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType || p.ParameterType.IsGenericType : p.ParameterType.IsInstanceOfType(a)).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();

    // The unit list the campaign asks, made up: this test is about time, not ships.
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
                    case "Weapon": value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); Set(value, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile")); Set(value, "Asuw", true); Set(value, "Primary", "ASuW"); Set(value, "RangeNm", 100.0); Set(value, "SpeedKnots", 500.0); Set(value, "Power", 25.0); break;
                    case "Ship": value = New(T("Core.Data.ShipSpec")); Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true); break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); object load = New(T("Core.Data.LoadoutSpec")); Set(load, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(load); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "AmmoCategory": value = Enum.Parse(T("Core.Data.AmmoCategory"), "Other"); break;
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

    static object Point(double lat, double lon) => New(T("Core.Geo.GeoPoint"), lat, lon);
    static double Apart(object a, object b) => (double)T("Core.Geo.GeoPoint").GetMethod("DistanceNm", All).Invoke(null, new[] { a, b });
    static object Offset(object from, double bearing, double nm) => T("Core.Geo.GeoPoint").GetMethod("Offset", All).Invoke(null, new[] { from, bearing, nm });

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Type hook = R("WorldMovesOn"), salvosHook = R("SalvosFlyOn");
        void Runs() => Check(!(bool)hook.GetField("stopped", All).GetValue(null) && !(bool)salvosHook.GetField("stopped", All).GetValue(null), "nothing stopped itself");
        string version = dcm.GetName().Version.ToString(3);
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            Check((bool)Call(hook, "Bind", dcm), "every member is found");
            Runs();
            Console.WriteLine("World moves on: members found in Dynamic Campaign Mod " + version + ", no war run. No PC gameplay claim.");
            return;
        }

        object units = new Units().GetTransparentProxy();
        object definition = Call(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
        Set(definition, "fogOfWar", false);
        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });

        object state = null, sim = null;
        int next = 0;
        DateTime Now() => (DateTime)Get(state, "Now");
        void War()
        {
            object options = New(T("Core.State.StartOptions"));
            Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
            Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
            state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
            sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
            Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
            Call(sim, "Open");
            // Only the groups of this test are at sea, far from everyone.
            ((IList)Get(state, "TaskForces")).Clear();
            next = 900000;
        }
        object Group(string side, string name, object at, double toNm)
        {
            object g = New(T("Core.State.TaskForce")), hull = New(T("Core.State.Hull"));
            Set(g, "Id", next += 10); Set(g, "Name", name); Set(g, "SideId", side); Set(g, "Position", at); Set(g, "SpeedKnots", 20.0);
            Set(hull, "Id", next += 10); Set(hull, "Name", name + " 1"); Set(hull, "UnitIni", "made_up_ship"); Set(hull, "Fuel", 0.9);
            ((Dictionary<string, int>)Get(hull, "Ammo"))["made_up_missile"] = 8; ((IList)Get(g, "Ships")).Add(hull);
            if (toNm > 0) { object leg = New(T("Core.State.RoutePoint")); Set(leg, "Point", Offset(at, 270, toNm)); Set(leg, "IsWaypoint", true); ((IList)Get(g, "Route")).Add(leg); }
            ((IList)Get(state, "TaskForces")).Add(g);
            return g;
        }
        object Plane(string name, object at, double toNm)
        {
            object f = New(T("Core.State.Flight")), a = New(T("Core.State.Airframe"));
            Set(f, "Id", next += 10); Set(f, "Name", name); Set(f, "SideId", "blue"); Set(f, "Nation", "USA"); Set(f, "UnitIni", "made_up_aircraft"); Set(f, "Position", at);
            Set(f, "SpeedKnots", 400.0); Set(f, "FuelNm", 5000.0); Set(f, "MaxFuelNm", 6000.0); Set(f, "LoadoutName", "Default");
            Set(a, "Id", next += 10); Set(a, "UnitIni", "made_up_aircraft"); ((IList)Get(f, "Airframes")).Add(a);
            object leg = New(T("Core.State.RoutePoint")); Set(leg, "Point", Offset(at, 180, toNm)); Set(leg, "IsWaypoint", true); ((IList)Get(f, "Route")).Add(leg);
            ((IList)Get(state, "Flights")).Add(f);
            return f;
        }
        object Missiles(object from, double toNm)
        {
            object s = New(T("Core.State.Salvo")), leg = New(T("Core.State.RoutePoint"));
            Set(s, "Id", next += 10); Set(s, "Name", "Falcon 4"); Set(s, "SideId", "blue"); Set(s, "Position", from); Set(s, "SpeedKnots", 500.0); Set(s, "Weapon", "made_up_missile"); Set(s, "Count", 4);
            Set(leg, "Point", Offset(from, 90, toNm)); ((IList)Get(s, "Route")).Add(leg);
            ((IList)Get(state, "Salvos")).Add(s);
            return s;
        }
        // DCM's own way out of a battle the player fought, then its look at its objects on the way back to the map.
        void Fight(object ours, object theirs, double hours, object endedAt, object flown = null, Action after = null)
        {
            object plan = New(T("Core.State.BattlePlan")), contact = New(T("Core.State.Engagement"));
            Set(contact, "Id", next += 10); Set(contact, "PlayerSideId", "blue"); Set(contact, "EnemySideId", "red"); Set(contact, "At", Now()); Set(contact, "Point", Get(ours, "Position"));
            Set(plan, "Engagement", contact); Set(state, "PendingEngagement", contact);
            var ended = (IDictionary)New(typeof(Dictionary<,>).MakeGenericType(typeof(string), T("Core.Geo.GeoPoint")));
            var away = new HashSet<string>();
            foreach (object g in new[] { ours, theirs })
            {
                object hull = Each(Get(g, "Ships")).Single(), unit = New(T("Core.State.BattleUnit"));
                string tag = (string)Get(hull, "Name");
                Set(unit, "Tag", tag); Set(unit, "SideId", Get(g, "SideId")); Set(unit, "UnitIni", "made_up_ship"); Set(unit, "Kind", Enum.Parse(T("Core.State.BattleUnitKind"), "Ship"));
                Set(unit, "Position", Get(g, "Position")); Set(unit, "GroupId", Get(g, "Id")); Set(unit, "GroupName", Get(g, "Name")); Set(unit, "TaskForce", g); Set(unit, "Hull", hull);
                ((IList)Get(plan, "Units")).Add(unit);
                ended[tag] = g == ours ? endedAt : Get(g, "Position");
                if (g == theirs) away.Add(tag);
            }
            if (flown != null)
            {
                object plane = New(T("Core.State.BattleUnit")), frame = Each(Get(flown, "Airframes")).Single();
                Set(plane, "Tag", "Plane 1"); Set(plane, "SideId", "blue"); Set(plane, "UnitIni", "made_up_aircraft"); Set(plane, "Kind", Enum.Parse(T("Core.State.BattleUnitKind"), "Aircraft"));
                Set(plane, "Position", Get(flown, "Position")); Set(plane, "GroupId", Get(flown, "Id")); Set(plane, "GroupName", Get(flown, "Name")); Set(plane, "Flight", flown); Set(plane, "Airframe", frame);
                ((IList)Get(plan, "Units")).Add(plane); ended["Plane 1"] = Get(flown, "Position");
            }
            object readback = New(T("Core.Sim.BattleExit").GetNestedType("Readback", All));
            Set(readback, "Hours", hours); Set(readback, "Alive", ended); Set(readback, "Ended", ended); Set(readback, "OutOfBattle", away);
            Call(T("Core.Sim.BattleExit"), "Leave", sim, plan, readback);
            after?.Invoke();
            Call(T("Game.Session.BrokenObjectsWatch"), "AfterBattle", state);
        }
        string LastTold() => Each(Get(state, "Messages")).Select(m => (string)Get(m, "Text")).LastOrDefault(t => t != null && t.StartsWith("The battle took "));
        double Fuel(object g) => (double)Get(Each(Get(g, "Ships")).Single(), "Fuel");
        object sea = Point(40, -40);

        // DCM alone.
        War();
        object alone = Group("blue", "Bystander", Offset(sea, 180, 900), 600), us = Group("blue", "Ours", sea, 600), them = Group("red", "Theirs", Offset(sea, 90, 60), 600);
        object patrol = Plane("Patrol", Offset(sea, 0, 700), 1500);
        DateTime start = Now();
        object was = Get(alone, "Position");
        Fight(us, them, 3, Offset(sea, 0, 40));
        Check(Now() == start && Apart(was, Get(alone, "Position")) == 0, "DCM alone: three hours of battle take no time and move nobody");

        // The same three hours on DCM's own clock, without a battle.
        for (int minute = 1; minute <= 180; minute++) Call(sim, "Advance", start.AddMinutes(minute));
        Check(Now() == start.AddHours(3), "DCM's clock runs three hours");
        object thereByDcm = Get(alone, "Position");
        double fuelByDcm = Fuel(alone), patrolByDcm = (double)Get(patrol, "FuelNm");
        object patrolThere = Get(patrol, "Position");
        Check(Apart(was, thereByDcm) > 100 && fuelByDcm < 0.9, "a group sails and burns in them: " + Apart(was, thereByDcm).ToString("0.0") + " nm");

        Check((bool)Call(hook, "Bind", dcm), "every member is found");
        Call(hook, "Install");
        Call(salvosHook, "Bind", dcm); Call(salvosHook, "Install");
        Runs();

        // Three hours.
        War();
        alone = Group("blue", "Bystander", Offset(sea, 180, 900), 600); us = Group("blue", "Ours", sea, 600); them = Group("red", "Theirs", Offset(sea, 90, 60), 600);
        object missiles = Missiles(Point(0, -30), 2500);
        patrol = Plane("Patrol", Offset(sea, 0, 700), 1500);
        object fighter = Plane("Fighter", Offset(sea, 0, 45), 1500), fighterAt = Get(fighter, "Position");
        object rested = Each(Get(state, "Squadrons")).SelectMany(q => Each(Get(q, "Airframes"))).First(a => Get(a, "Status").ToString() == "Ready");
        double fighterFuel = 0;
        start = Now(); was = Get(alone, "Position");
        object missilesWere = Get(missiles, "Position"), end = Offset(sea, 0, 40);
        double fuel = Fuel(alone), oursFuel = Fuel(us);
        Fight(us, them, 3, end, fighter, () =>
        {
            fighterFuel = (double)Get(fighter, "FuelNm");
            Set(rested, "Status", Enum.Parse(Field(rested, "Status").FieldType, "Maintenance")); Set(rested, "Until", start.AddMinutes(45));
        });
        Runs();
        Console.WriteLine("  " + LastTold());
        Check(Now() == start.AddHours(3), "the clock is three hours on: " + Now().ToString("HH:mm") + " from " + start.ToString("HH:mm"));
        double sailed = Apart(was, Get(alone, "Position")), flown = Apart(missilesWere, Get(missiles, "Position"));
        Check(Apart(Get(alone, "Position"), thereByDcm) < 0.1 && sailed > 100, "a group elsewhere is where DCM's own clock takes it in three hours: " + sailed.ToString("0.0") + " nm on");
        Check(Fuel(alone) < fuel && Math.Abs(Fuel(alone) - fuelByDcm) < 1e-6, "and burned the same fuel");
        Check(Math.Abs(flown - 1500) < 15, "missiles flew three hours, once: " + flown.ToString("0") + " nm");
        Check(Apart(Get(us, "Position"), end) < 5 && Fuel(us) == oursFuel, "those who fought are where the battle ended, no fuel burned: " + Apart(Get(us, "Position"), end).ToString("0.0"));
        Check(Apart(Get(patrol, "Position"), patrolThere) < 0.1 && Math.Abs((double)Get(patrol, "FuelNm") - patrolByDcm) < 0.1 && patrolByDcm < 4000, "an aircraft elsewhere flew and burned what DCM's own clock has it do: " + Get(patrol, "FuelNm") + " nm of fuel left");
        Check(Apart(Get(fighter, "Position"), fighterAt) == 0 && (double)Get(fighter, "FuelNm") == fighterFuel && Each(Get(state, "Flights")).Contains(fighter), "one that fought waits, and does not burn the battle's hours again");
        Check((DateTime)Get(rested, "Until") == start.AddHours(3.75) && Get(rested, "Status").ToString() == "Maintenance", "an aircraft landed from the battle has its whole turnaround before it");
        Check(LastTold() == "The battle took 3 h, and the war went on meanwhile: it is now " + Now().ToString("HH:mm") + "Z.", "and the player is told");
        var quiet = Each(Get(state, "Disengaged")).Where(d => Get(d, "A").Equals(Get(us, "Id")) || Get(d, "B").Equals(Get(us, "Id"))).ToList();
        Check(quiet.Count > 0 && quiet.All(d => (DateTime)Get(d, "Until") == start.AddHours(4)), "the two sides still have DCM's hour before they meet again");
        Check(Get(state, "PendingEngagement") == null, "and no battle waits");
        Call(sim, "Advance", Now().AddMinutes(30));
        Check(Apart(Get(us, "Position"), end) > 5, "with the clock running they sail on");

        // A battle nobody played, and a result that never came.
        start = Now();
        Call(hook, "BackOnMap", state);
        Check(Now() == start, "coming back to the map without a battle moves nothing");
        Check(!(bool)Call(hook, "Takes", state), "and the missiles are SalvosFlyOn's again");

        // A contact on the way stops the clock; the missiles fly the rest.
        War();
        us = Group("blue", "Ours", sea, 0); them = Group("red", "Theirs", Offset(sea, 90, 60), 0);
        alone = Group("blue", "Bystander", Offset(sea, 180, 900), 600);
        object foe = Group("red", "Raider", Offset(Offset(sea, 180, 900), 270, 260), 0);
        missiles = Missiles(Point(0, -30), 2500); missilesWere = Get(missiles, "Position");
        start = Now();
        Fight(us, them, 4, sea);
        Runs();
        Console.WriteLine("  " + LastTold());
        double on = (Now() - start).TotalHours;
        Check(on > 0.2 && on < 4 && Get(state, "PendingEngagement") != null, "a new contact stops the clock after " + on.ToString("0.00") + " h");
        Check(LastTold().Contains("until a new contact at"), "and the player is told why");
        flown = Apart(missilesWere, Get(missiles, "Position"));
        Check(Math.Abs(flown - 2000) < 20, "the missiles still flew the whole four hours, once: " + flown.ToString("0") + " nm");
        quiet = Each(Get(state, "Disengaged")).Where(d => Get(d, "A").Equals(Get(us, "Id")) || Get(d, "B").Equals(Get(us, "Id"))).ToList();
        Check(quiet.Count > 0 && quiet.All(d => Math.Abs(((DateTime)Get(d, "Until") - Now()).TotalHours - 1) < 0.001), "and DCM's hour counts from where the clock stopped");
        Check(!Each(Get(Get(state, "PendingEngagement"), "Contacts")).Contains(us), "the new contact is not for those who just fought");

        // An enemy close to those who fought waits until the clock has caught up.
        War();
        us = Group("blue", "Ours", sea, 0); them = Group("red", "Theirs", Offset(sea, 90, 60), 0);
        foe = Group("red", "Raider", Offset(sea, 0, 30), 0);
        start = Now();
        Fight(us, them, 0.5, sea);
        Runs();
        Check(Now() == start.AddMinutes(30), "nobody meets those who are still in the battle");
        for (int minute = 0; minute < 5 && Get(state, "PendingEngagement") == null; minute++) Call(sim, "Advance", Now().AddMinutes(1));
        Check(Get(state, "PendingEngagement") != null, "but after it the enemy is there");
        Console.WriteLine("World moves on: " + checks + " checks passed against Dynamic Campaign Mod " + version + "; battles of half an hour to four hours brought in by its own code, the clock run on by its own steps. No PC gameplay claim.");
    }
}
