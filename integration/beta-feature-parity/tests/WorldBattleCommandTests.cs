using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// Friendly forces in a GCO battle are the player's unless they are on a
// planned task (WorldBattleCommandRules.cs, WorldBattleCommand.cs), with the
// hooks installed on the real DynamicCampaignMod.dll: DCM's own BattleSides.Mark
// marks battles built here on the shipped GCO campaign, first as DCM ships it
// and then with the hook, and DCM's own AlliedIn, BesideYouLine and JoinLine
// answer for a contact. The sea is a flat stand-in, and so is the unit list.
// Usage: WorldBattleCommandTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> [a GCO battle autosave]
// With a save, its battle is planned by DCM's own code and marked both ways.
static class WorldBattleCommandTests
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
    static object New(string type, params object[] args) => args.Length == 0 ? Activator.CreateInstance(T(type), true) : Activator.CreateInstance(T(type), All, null, args, null);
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

    // Any unit is a 20 knot ship with a gun; only what this run asks for.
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
                        Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true);
                        ((Dictionary<string, int>)Get(value, "Ammo"))["gun"] = 100;
                        break;
                    case "Aircraft": value = New("Core.Data.AircraftSpec"); Set(value, "IniName", unit); Set(value, "DisplayName", unit); break;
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

    // ---- The rules -----------------------------------------------------

    static void Rules()
    {
        var rules = R("WorldBattleCommandRules");
        var force = rules.GetNestedType("Force", All);
        Func<string, bool, string, object> f = (bond, aircraft, task) =>
        {
            object made = Activator.CreateInstance(force, true);
            Set(made, "Bond", bond); Set(made, "Aircraft", aircraft); Set(made, "Task", task);
            return made;
        };
        int Kept(params object[] forces)
        {
            var list = Array.CreateInstance(force, forces.Length);
            for (int i = 0; i < forces.Length; i++) list.SetValue(forces[i], i);
            return ((ICollection)Call(rules, "Kept", list)).Count;
        }
        Check(Kept(f("group 1", false, null), f("group 1", false, null)) == 0, "a group without a task is the player's");
        Check(Kept(f("group 1", false, "a convoy under way"), f("group 1", true, null), f("group 2", false, null)) == 2, "a group on a task stays, with the aircraft aboard");
        Check(Kept(f("base A", false, null), f("base A", true, "a planned strike on a base")) == 2, "a base whose only flight is on a strike stays with it");
        Check(Kept(f("base A", false, null), f("base A", true, "a planned strike on a base"), f("base A", true, null)) == 0, "a free flight brings its base and the rest there");
        Check(Kept(f("group 1", false, null), f("group 1", true, "a planned strike on a base")) == 2, "a free carrier with only a strike up stays with the strike");
        Check(Kept(f("flight 3", true, null), f("flight 4", true, "an airlift")) == 1, "flights from elsewhere are judged one by one");
        foreach (string free in new[] { null, "Patrol", "Hunt", "SearchRescue", "NoSuchKind" }) Check(Call(rules, "TaskOf", free) == null, free + " is no planned task");
        Check((string)Call(rules, "JoinLine", "TF 1 is yours; the others stay with their commanders.") == "TF 1 is yours; so are the others, but for those on a planned task.", "the joining line");
        Check(Call(rules, "JoinLine", new object[] { null }) == null && (string)Call(rules, "JoinLine", "Any other line.") == "Any other line.", "other lines are DCM's");
    }

    // ---- A Career war on the shipped GCO campaign ------------------------

    static object definition, state, sim, engagement;
    static int nextId = 9000;
    static object Point(double lat, double lon) => New("Core.Geo.GeoPoint", lat, lon);

    static object Group(string name, string side, string nation, double lat, double lon, params string[] units)
    {
        object tf = New("Core.State.TaskForce");
        Set(tf, "Id", nextId++); Set(tf, "Name", name); Set(tf, "SideId", side); Set(tf, "Nation", nation); Set(tf, "Position", Point(lat, lon));
        foreach (string u in units)
        {
            object h = New("Core.State.Hull");
            Set(h, "Id", nextId++); Set(h, "UnitIni", u); Set(h, "Name", u + " " + nextId);
            ((IList)Get(tf, "Ships")).Add(h);
        }
        ((IList)Get(state, "TaskForces")).Add(tf);
        return tf;
    }

    static object Flight(string name, string baseId, double lat, double lon)
    {
        object squadron = New("Core.State.Squadron");
        Set(squadron, "Id", nextId++); Set(squadron, "SideId", "blue"); Set(squadron, "BaseId", baseId); Set(squadron, "Name", name + " squadron");
        ((IList)Get(state, "Squadrons")).Add(squadron);
        object flight = New("Core.State.Flight");
        Set(flight, "Id", nextId++); Set(flight, "Name", name); Set(flight, "SideId", "blue"); Set(flight, "SquadronId", Get(squadron, "Id")); Set(flight, "UnitIni", "test_fighter"); Set(flight, "Position", Point(lat, lon));
        ((IList)Get(state, "Flights")).Add(flight);
        return flight;
    }

    static void Mission(object mover, string kind)
    {
        if (kind == null) { Set(mover, "Mission", null); return; }
        object mission = New("Core.State.GroupMission");
        Set(mission, "Kind", Named("Core.State.MissionKind", kind));
        Set(mover, "Mission", mission);
    }

    static object AirTask(object flight, string mission, string baseId)
    {
        object task = New("Core.AI.AirMissionTask");
        object tree = Get(state, "Command");
        if (Get(tree, "Memory") == null) { var f = tree.GetType().GetField("Memory", All); f.SetValue(tree, Activator.CreateInstance(f.FieldType, true)); }
        Set(task, "MoverId", Get(flight, "Id")); Set(task, "Mission", Named("Core.AI.AirMission", mission)); Set(task, "BaseId", baseId);
        ((IList)Get(Get(tree, "Memory"), "Tasks")).Add(task);
        return task;
    }

    // One battle with the given units, marked by DCM; who is left as an ally.
    sealed class Battle
    {
        internal readonly object Plan = New("Core.State.BattlePlan");
        readonly IList units;
        internal Battle() { Set(Plan, "Engagement", engagement); units = (IList)Get(Plan, "Units"); }
        object Add(string tag, string kind, string group)
        {
            object u = New("Core.State.BattleUnit");
            Set(u, "Tag", tag); Set(u, "SideId", "blue"); Set(u, "Kind", Named("Core.State.BattleUnitKind", kind)); Set(u, "GroupName", group);
            units.Add(u);
            return u;
        }
        internal Battle Ships(string tag, object tf)
        {
            int i = 0;
            foreach (object hull in Items(Get(tf, "Ships"))) { object u = Add(tag + (++i), "Ship", (string)Get(tf, "Name")); Set(u, "TaskForce", tf); Set(u, "Hull", hull); }
            return this;
        }
        internal Battle Field(string tag, string baseId) { Set(Add(tag, "Land", tag), "BaseId", baseId); return this; }
        internal Battle Air(string tag, object flight, string home) { object u = Add(tag, "Aircraft", (string)Get(flight, "Name")); Set(u, "Flight", flight); Set(u, "HomeTag", home); return this; }
        internal Battle Landed(string tag, object hull) { Set(Add(tag, "Land", tag), "AshoreShipId", Get(hull, "Id")); return this; }
        internal string Allies()
        {
            Call(T("Core.Sim.BattleSides"), "Mark", state, Plan);
            Check(!Stopped(), "the hook keeps running:\n" + log);
            // DCM's own rule: an aircraft and its home are on one side.
            foreach (object u in units)
                if (Get(u, "HomeTag") is string home && units.Cast<object>().FirstOrDefault(x => (string)Get(x, "Tag") == home) is object at)
                    Check((bool)Get(u, "Allied") == (bool)Get(at, "Allied"), Get(u, "Tag") + " and its home " + home + " are on one side");
            return string.Join(" ", units.Cast<object>().Where(u => (bool)Get(u, "Allied")).Select(u => (string)Get(u, "Tag")));
        }
    }

    static bool Stopped() => (bool)R("WorldBattleCommand").GetField("stopped", All).GetValue(null);
    static void Armed(bool on) => R("WorldBattleCommand").GetField("installed", All).SetValue(null, on);
    static void OwnSwitch(bool on) => T("Core.Sim.BattleSides").GetField("FriendlyAiDisabled", All).SetValue(null, (Func<bool>)(() => on));

    static object Simulation(object of)
    {
        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        return T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { of, nav, new Units().GetTransparentProxy() });
    }

    static void War()
    {
        state = New("Core.State.CampaignState");
        Set(state, "Definition", definition); Set(state, "PlayerSideId", "blue"); Set(state, "Mode", Named("Core.State.CampaignMode", "Career"));
        Set(state, "Now", new DateTime(2028, 10, 14, 6, 0, 0, DateTimeKind.Utc)); Set(state, "CareerNation", "US");
        var owner = (IDictionary)Get(state, "BaseOwner");
        foreach (object b in Items(Get(definition, "bases"))) owner[(string)Get(b, "id")] = (string)Get(b, "side");
        const string field = "med_sigonella_nas_sigonella";

        // The player's group south of Cyprus, Israeli boats and others by it.
        object mine = Group("TG Mine", "blue", "US", 34.0, 32.0, "usn_ddg_a", "usn_ddg_b");
        object boats = Group("Haifa Group", "blue", "Israel", 34.1, 32.2, "il_a", "il_b");
        object convoy = Group("Convoy 12", "blue", "UK", 34.2, 32.1, "mer_a", "mer_b");
        object enemy = Group("Red SAG", "red", "Russia", 34.3, 32.4, "ru_a", "ru_b");
        object fighters = Flight("Jester 5", field, 34.1, 32.3), strike = Flight("Raven 2", field, 34.2, 32.3);
        object tree = Get(state, "Command");
        Call(tree, "Sync", state);
        string why = (string)Call(T("Core.Sim.Career"), "SetPlayerNode", state, Call(tree, "NodeOf", Get(mine, "Id")), false);
        Check(why == null, "the officer commands TG Mine: " + why);
        engagement = New("Core.State.Engagement");
        Set(engagement, "Id", 900); Set(engagement, "Point", Point(34.1, 32.2)); Set(engagement, "PlayerSideId", "blue"); Set(engagement, "EnemySideId", "red"); Set(engagement, "At", Get(state, "Now"));
        foreach (object m in new[] { mine, enemy }) ((IList)Get(engagement, "Contacts")).Add(m);

        Func<Battle> boatsBattle = () => new Battle().Ships("mine", mine).Ships("boat", boats);
        Func<Battle> fieldBattle = () => new Battle().Ships("mine", mine).Field("sam", field).Air("jet", fighters, "sam").Air("bomber", strike, "sam");

        // As DCM ships it, then with the hook.
        Armed(false);
        Check(boatsBattle().Allies() == "boat1 boat2", "DCM leaves the Israeli boats to their commander");
        Check(fieldBattle().Allies() == "sam jet bomber", "DCM leaves the field and its aircraft to their commander");
        Armed(true);
        Check(boatsBattle().Allies() == "", "boats without a task are the player's");
        Check(fieldBattle().Allies() == "", "a field and its aircraft without a task are the player's");
        foreach (string kind in Enum.GetNames(T("Core.State.MissionKind")))
        {
            Mission(boats, kind);
            bool task = Call(R("WorldBattleCommandRules"), "TaskOf", kind) != null;
            Check(boatsBattle().Allies() == (task ? "boat1 boat2" : ""), "boats on " + kind);
        }
        Mission(boats, null);

        // A convoy keeps its commander; its escort's mission likewise; the free boats beside it are the player's.
        Set(convoy, "Convoy", New("Core.State.Convoy"));
        Check(new Battle().Ships("mine", mine).Ships("boat", boats).Ships("merchant", convoy).Allies() == "merchant1 merchant2", "a convoy stays with its commander");
        // Troops ashore go with the ship that landed them.
        Mission(boats, "Invade");
        Check(new Battle().Ships("mine", mine).Ships("boat", boats).Landed("troops", Items(Get(boats, "Ships"))[0]).Allies() == "boat1 boat2 troops", "a landing keeps its troops");
        Mission(boats, null);
        Check(new Battle().Ships("mine", mine).Ships("boat", boats).Landed("troops", Items(Get(boats, "Ships"))[0]).Allies() == "", "and gives them up together");

        // Flights: a planned strike alone keeps its field; a free flight there brings all; on its way home it is free.
        Func<Battle> strikeBattle = () => new Battle().Ships("mine", mine).Field("sam", field).Air("bomber", strike, "sam");
        object task1 = AirTask(strike, "StrikeBase", "some_base");
        Check(strikeBattle().Allies() == "sam bomber", "a planned strike keeps its commander and field");
        Check(fieldBattle().Allies() == "", "a free flight at the field brings both");
        Set(strike, "Returning", true);
        Check(strikeBattle().Allies() == "", "a strike on its way home is free");
        Set(strike, "Returning", false);
        var tasks = (IList)Get(Get(tree, "Memory"), "Tasks");
        tasks.Remove(task1);
        task1 = AirTask(strike, "Escort", "some_base");
        Check(strikeBattle().Allies() == "sam bomber", "the fighters sent with a strike stay with it");
        Set(task1, "BaseId", null);
        Check(strikeBattle().Allies() == "", "fighters guarding a group are free");
        tasks.Remove(task1);
        Set(strike, "FrontSupportId", 7);
        Check(strikeBattle().Allies() == "sam bomber", "support of a land front is a task");
        Set(strike, "FrontSupportId", 0);

        // Left alone: DCM's own switch, a Theatre Commander, other campaigns, DCM's test battles.
        Set(definition, "id", "somebody.elses");
        Check(boatsBattle().Allies() == "boat1 boat2", "another author's campaign is DCM's");
        Set(definition, "id", "sest.world_sandbox_2028.regional");
        var test = boatsBattle();
        Set(test.Plan, "TestBattle", true); Set(test.Plan, "TestAllies", new HashSet<int> { (int)Get(boats, "Id") });
        Check(test.Allies() == "boat1 boat2", "DCM's own test battle is DCM's");
        Mission(boats, "Escort");
        OwnSwitch(true);
        Check(boatsBattle().Allies() == "", "DCM's own switch gives every unit, those on a task too");
        OwnSwitch(false);
        Mission(boats, null);
        Check(log.ToString().Split('\n').Count(l => l.Contains("2 of 2 friendly units outside your command are yours in this battle")) >= 1, "the log says whose they are:\n" + log);
        Check(log.ToString().Contains("2 stay with their commanders: Convoy 12 (a convoy under way)"), "and who stays, and why");

        // Before the battle: DCM's own list and lines.
        sim = Simulation(state);
        // DCM clears away a convoy without a route when a campaign opens.
        if (!((IList)Get(state, "TaskForces")).Contains(convoy)) ((IList)Get(state, "TaskForces")).Add(convoy);
        var commands = T("Core.Sim.CommandBattles");
        Func<string> allies = () => string.Join(", ", Items(Call(commands, "AlliedIn", sim, engagement)).Select(m => (string)Get(m, "Name")).OrderBy(n => n, StringComparer.Ordinal));
        ((IList)Get(engagement, "Contacts")).Add(boats); ((IList)Get(engagement, "Contacts")).Add(convoy);
        Armed(false);
        string shipped = (string)Call(commands, "BesideYouLine", sim, engagement);
        Check(allies() == "Convoy 12, Haifa Group, Jester 5, Raven 2" && shipped != null && shipped.Contains("Haifa Group"), "DCM tags them all as beside you: " + allies() + " / " + shipped);
        Armed(true);
        Check(allies() == "Convoy 12", "only the convoy is beside you: " + allies());
        Check((string)Call(commands, "BesideYouLine", sim, engagement) == "You command every friendly group in this battle but those on a planned task, which fight beside you under their own commanders: Convoy 12 (a convoy under way).", "the Deploy tab says so: " + Call(commands, "BesideYouLine", sim, engagement));
        ((IList)Get(engagement, "Contacts")).Remove(convoy); ((IList)Get(state, "TaskForces")).Remove(convoy);
        Check(allies() == "" && (string)Call(commands, "BesideYouLine", sim, engagement) == "You command every friendly group in this battle.", "without the convoy all are yours");
        Check(Items(Call(commands, "AlliedIn", sim, engagement, true)).Count > 0, "DCM's question for its own switch keeps DCM's answer");
        Call(commands, "JoinLine", sim, engagement);
        Check(!Stopped(), "the lines leave the hook running");
    }

    // ---- A saved battle --------------------------------------------------

    static string Saved(string file)
    {
        var a = new object[] { File.ReadAllText(file), definition, null, null };
        object saved = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, a);
        Check(saved != null, "DCM reads the save: " + a[3]);
        object pending = Get(saved, "PendingEngagement");
        Check(pending != null, "the save stands before a battle");
        object world = Simulation(saved);
        object deployment = Call(T("Core.Sim.ContactDefaults"), "Preset", world, pending);
        object plan = Call(Get(world, "Battles"), "Plan", pending, deployment);
        Func<string> whose = () =>
        {
            Call(T("Core.Sim.BattleSides"), "Mark", saved, plan);
            Check(!Stopped(), "the hook keeps running:\n" + log);
            var ours = Items(Get(plan, "Units")).Where(u => (string)Get(u, "SideId") == (string)Get(pending, "PlayerSideId")).ToList();
            return string.Join("; ", new[] { false, true }.Select(allied => (allied ? "allied: " : "yours: ") + string.Join(", ", ours.Where(u => (bool)Get(u, "Allied") == allied)
                .GroupBy(u => (string)Get(u, "GroupName") ?? (string)Get(u, "BaseId") ?? "?").Select(g => g.Key + " x" + g.Count()))));
        };
        Armed(false); string before = whose();
        Armed(true); string after = whose();
        return "\n  saved battle as DCM ships it: " + before + "\n  with this: " + after + "\n  " + Call(T("Core.Sim.CommandBattles"), "BesideYouLine", world, pending);
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        var console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string saved = "";
        try
        {
            Rules();
            definition = Call(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
            Call(R("WorldBattleCommand"), "Install", dcm);
            Check(!Stopped() && log.ToString().Contains("command of friendly forces installed on Dynamic Campaign Mod"), "installed with one line:\n" + log);
            OwnSwitch(false);
            War();
            if (args.Length > 4) saved = Saved(Path.GetFullPath(args[4]));
        }
        finally { Console.SetOut(console); }
        Console.WriteLine("World battle command: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + "'s own marking of a battle; no Unity, stand-in units and sea, no PC gameplay claim." + saved);
    }
}
