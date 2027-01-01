using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Sest.RuntimeFixes;

// Base access in Global Command Operations.
// First the rules on their own (BaseAccessRules.cs is built into this test: it
// needs no game and no Dynamic Campaign Mod). Then WorldBaseAccess.cs on DCM's
// own campaign code: every air base, submarine and naval base start of GCO
// begun through GameStart.Apply, the closed ports and fields asked of DCM's
// own PortsOf, ReturnToPort, SetCourse and Rebases, a host's job carried out
// and failed through DCM's own Admiralty.Update, the base then under the
// player's command after DCM's own Sync, and DCM's own save written and read.
// No Unity, nothing drawn: an all-sea map and a made up unit list, so ways and
// prices are not the game's.
// Usage: WorldBaseAccessTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldBaseAccessTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static object nav, units, definition;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static FieldInfo Field(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType) if (t.GetField(name, All) is FieldInfo f) return f;
        return null;
    }
    static object Get(object value, string name) => Field(value, name) is FieldInfo f ? f.GetValue(value) : value.GetType().GetProperty(name, All).GetValue(value, null);
    static void Set(object value, string name, object to) => Field(value, name).SetValue(value, to);
    static object New(Type t) => Activator.CreateInstance(t, true);
    static object Call(object on, string method, params object[] args)
    {
        Type type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).First(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType || Nullable.GetUnderlyingType(p.ParameterType) != null : p.ParameterType.IsInstanceOfType(a)).All(y => y));
        try { return m.Invoke(on is Type ? null : on, args); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static List<object> Each(object list) => ((IEnumerable)list).Cast<object>().ToList();
    static Type Access => rt.GetType("Sest.RuntimeFixes.WorldBaseAccess", true);
    static object Record(object state) => Access.GetMethod("Of", All).Invoke(null, new[] { state });
    static bool Closed(object state, string id) => (bool)Access.GetMethod("Closed", All, null, new[] { typeof(object), typeof(string) }, null).Invoke(null, new[] { state, id });

    static bool Sub(string unit) => new[] { "_ssn", "_ssk", "_ss_", "ssb", "ssg" }.Any(unit.Contains);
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
                        Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0); Set(value, "CruiseKnots", 400.0);
                        object fit = New(T("Core.Data.LoadoutSpec")); Set(fit, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(fit);
                        ((List<string>)Get(value, "Roles")).AddRange(new[] { "MPA", "ASW" });
                        break;
                    case "Weapon": value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": value = Sub(unit); break;
                    case "Equals": value = false; break;
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    // ---- The rules alone ------------------------------------------------------------

    static void Rules()
    {
        var now = new DateTime(2028, 5, 1, 6, 0, 0);
        var a = new BaseAccess { Nation = "US", Mode = BaseAccess.Air, Next = now };
        var ours = new[] { "US", "Italy", "Greece" };
        Check(!a.Closed("own", "US", ours) && a.Closed("gioia", "Italy", ours) && !a.Closed("taken", "Russia", ours), "own bases open, an ally's closed, one taken from the enemy open");
        var near = new BaseAccess.Candidate { Id = "gioia", Nm = 223, EnemyNm = 541 };
        var far = new BaseAccess.Candidate { Id = "araxos", Nm = 312, EnemyNm = 370 };
        Check(a.Pick(new[] { far, near }) == near && a.Pick(new BaseAccess.Candidate[0]) == null, "near first");
        Check(a.Jobs(BaseAccess.Air, "gioia").SequenceEqual(new[] { "coverLane", "hunt", "intercept" }) && a.Jobs(BaseAccess.Sub, "x")[0] == "hold" && a.Jobs(BaseAccess.Port, "x")[1] == "defend", "jobs by what he commands");
        a.Goal = "gioia"; a.Order = 7; a.Failed(now);
        Check(a.Order == 0 && a.Goal == null && a.Next == now.AddHours(24) && a.Jobs(BaseAccess.Air, "gioia")[0] == "hunt" && a.Pick(new[] { far, near }) == near, "after a failure the same host asks for another job a day later");
        a.Goal = "gioia"; a.Failed(now);
        Check(a.Pick(new[] { far, near }) == far, "a host failed twice lets another go first");
        a.Goal = "araxos"; a.Withdrawn(now);
        Check(a.FailsOf("araxos") == 0 && a.Next == now.AddHours(6), "a job that fell away is no failure");
        a.Goal = "araxos"; a.Done(now);
        Check(!a.Closed("araxos", "Greece", ours) && a.Command("araxos") && !a.Command("araxos") && a.Command("b") && a.Command("c") && !a.Command("d"), "three bases at most come under his command");
        Check(BaseAccess.Days(BaseAccess.Air, 400, 0, 12) == 3 && BaseAccess.Days(BaseAccess.Sub, 411, 20, 18) == 3 && BaseAccess.Days(BaseAccess.Sub, 1600, 20, 18) == 6 && BaseAccess.Days(BaseAccess.Port, 10, 0, 12) > BaseAccess.MostDays, "days enough to get there");
        Check(BaseAccess.Country("United Kingdom") == "the United Kingdom" && BaseAccess.Country("Norway") == "Norway" && BaseAccess.Short("Haakonsvern Naval Base (Bergen)") == "Haakonsvern Naval Base", "names in a sentence");
        a.Home = "souda"; a.Opening = "gco_x"; a.Goal = "g"; a.Order = 12;
        string text = Json(a.Save());
        var b = BaseAccess.Load(a.Save());
        Check(Json(b.Save()) == text && b.Order == 12 && b.Home == "souda" && b.Commanded.Count == 3 && b.FailsOf("gioia") == 2 && b.Next == a.Next, "a saved record comes back the same");
        var other = a.Save(); other["format"] = "mno-base-access/2";
        bool refused = false; try { BaseAccess.Load(other); } catch (FormatException) { refused = true; }
        Check(refused, "a record of another version is refused");
    }
    static string Json(object o) => (string)rt.GetType("Sest.RuntimeFixes.WorldSidesRules", true).GetMethod("Json", All).Invoke(null, new[] { o });

    // ---- On DCM's own code --------------------------------------------------------------

    static object Begin(object start, out object sim)
    {
        string id = (string)Get(start, "id"), nation = ((List<string>)Get(start, "nations"))[0], kind = Get(start, "kind").ToString();
        string side = (string)Get(Each(Get(definition, "sides")).First(s => ((List<string>)Get(s, "nations")).Contains(nation)), "id");
        object options = New(T("Core.State.StartOptions")), pick;
        if (kind == "Air")
        {
            pick = New(T("Core.Sim.CareerStarts").GetNestedType("Pick", All));
            var types = Each(Call(T("Core.Sim.CareerStarts"), "AirTypes", definition, units, start, nation));
            ((List<string>)Get(pick, "Squadrons")).Add((string)Get(types[0], "Unit"));
        }
        else pick = T("Core.Sim.CareerStarts").GetMethod("DefaultPick", All).Invoke(null, new[] { definition, units, start, nation, null });
        Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career"));
        Set(options, "CareerStartId", id); Set(options, "CareerNation", nation); Set(options, "CareerPick", pick);
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        string why = (string)Call(T("Core.Sim.GameStart"), "Apply", sim, options);
        Check(why == null, id + " begins: " + why);
        return state;
    }
    static object Start(string id) => Each(Get(Get(definition, "careerStarts"), "starts")).Single(s => (string)Get(s, "id") == id);
    static List<object> Orders(object state) => Each(Get(state, "AdmiraltyOrders"));
    static object Running(object state) => Orders(state).FirstOrDefault(o => (int)Get(o, "Id") == (int)Get(Record(state), "Order"));
    static object Group(object state) => Each(Get(state, "TaskForces")).First(t => (int)Get(t, "Id") == (int)Get(Get(Get(state, "Command"), "PlayerNode"), "MoverId"));
    static object Base(object state, string id) => Call(state, "Base", id);
    static bool Commands(object state, string id) => (bool)Call(T("Core.Sim.Career"), "CommandsBase", state, id);
    static void Sync(object state) => Call(Get(state, "Command"), "Sync", state);
    static string Told(object state) => string.Join("\n", Each(Get(state, "Messages")).Select(m => (string)Get(m, "Text")));

    // The running job done as DCM judges it: its progress at what is asked, then DCM's own step.
    static void Finish(object sim, object state, bool well)
    {
        object order = Running(state);
        if (well) { Set(order, "Progress", 1000.0); Set(order, "TookPart", true); }
        else Set(state, "Now", ((DateTime)Get(order, "Deadline")).AddHours(1));
        Call(Get(sim, "Admiralty"), "Update", 0.0);
        Check(Get(order, "Status").ToString() == (well ? "Completed" : "Failed"), "DCM judges the job: " + Get(order, "Title") + " " + Get(order, "Status"));
    }
    static void Later(object sim, object state, double hours)
    {
        Set(state, "Now", ((DateTime)Get(state, "Now")).AddHours(hours));
        Call(Get(sim, "Admiralty"), "Update", 0.0);
    }

    // HQ's other orders done, so that there is room for the next.
    static void Clear(object state)
    {
        foreach (object o in Orders(state).Where(o => Get(o, "Status").ToString() == "Active" && (int)Get(o, "Id") != (int)Get(Record(state), "Order"))) { Set(o, "Progress", 1000.0); Set(o, "TookPart", true); }
    }

    static Func<string, bool, bool> only; // some kinds of start alone, while working on it
    static void Boats() { only = (kind, naval) => kind == "Sub"; EveryStart(); }
    static void Shores() { only = (kind, naval) => kind != "Sub"; EveryStart(); }
    static void EveryStart()
    {
        int asked = 0, all = 0;
        foreach (object start in Each(Get(Get(definition, "careerStarts"), "starts")))
        {
            string id = (string)Get(start, "id"), kind = Get(start, "kind").ToString();
            bool naval = id.Contains("_navbase_");
            if (only != null && !only(kind, naval)) continue;
            if (kind == "Tf" && !naval && id != "gco_us_guam" && id != "gco_ru_tartus") continue;
            object state = Begin(start, out object sim);
            if (kind == "Tf" && !naval)
            {
                Check(Record(state) == null && Orders(state).Any(o => (string)Get(o, "Title") == (string)Get(Get(start, "firstOrder"), "title")), id + ": a task force start is as it was");
                continue;
            }
            all++;
            object record = Record(state);
            Check(record != null, id + " has a record");
            object order = Running(state);
            string goal = (string)Get(record, "Goal");
            Console.WriteLine("  " + id + ": " + (order == null ? "no host in reach" : goal + " | " + Get(order, "Kind") + " | " + Get(order, "Title") + " | " + Math.Round(((DateTime)Get(order, "Deadline") - (DateTime)Get(state, "Now")).TotalDays) + " days"));
            if (naval) Check(Commands(state, (string)Get(Get(start, "firstOrder"), "base")), id + ": the port is under the player's command");
            if (order == null) { Check(Orders(state).Count > 0, id + ": the start's own order then"); continue; }
            asked++;
            Check(Get(order, "Status").ToString() == "Active" && ((string)Get(order, "Briefing")).Contains("In return"), id + ": the host's job is the first order, and says what it gives");
            Check(Orders(state).Count == 1, id + ": one order at a time");
            Check((string)Get(record, "Opening") == id, id + ": the start's own order waits");
        }
        Check(only != null || all == 32 && asked >= 30, all + " starts with closed bases, " + asked + " with a host in reach");
    }

    static void Submarine()
    {
        object state = Begin(Start("gco_us_kola"), out object sim), record = Record(state), group = Group(state), missions = Get(sim, "Missions");
        const string port = "nor_nsr_ramsund";
        Check((string)Get(record, "Goal") == port, "off the Kola, Ramsund asks first: " + Get(record, "Goal"));
        Func<List<string>> ports = () => Each(Call(missions, "PortsOf", group)).Select(p => (string)Get(p, "id")).ToList();
        Check(!ports().Contains(port) && ports().Contains("med_souda_bay_nsa") && ports().All(p => (string)Get(Base(state, p), "nation") == "US"), "only his own nation's ports are offered");
        string why = (string)Call(missions, "ReturnToPort", group, Base(state, port));
        Check(why != null && why.Contains("Norway has not opened Ramsund"), "DCM's own order is refused with the reason: " + why);
        object at = Call(state, "Position", Base(state, port));
        Call(Get(sim, "Orders"), "SetCourse", group, at, false, true, true, false);
        Check(Get(group, "DestinationPortId") == null && Told(state).Contains("will wait off Ramsund"), "a course drawn to the port ends off it");

        // In need he may always come in.
        object hull = Each(Get(group, "Ships"))[0];
        Set(hull, "Damage", 0.2);
        Check(ports().Contains(port), "a damaged boat may enter any port");
        Call(Get(sim, "Orders"), "SetCourse", group, at, false, true, true, false);
        Check((string)Get(group, "DestinationPortId") == port, "and sails into it");
        Set(hull, "Damage", 0.0);
        Check(!ports().Contains(port), "closed again when she is whole");

        // Another commander of the side is not held to it.
        object other = Each(Get(state, "TaskForces")).First(t => (string)Get(t, "SideId") == "blue" && Get(t, "Convoy") == null && !ReferenceEquals(t, group));
        Check(Each(Call(missions, "PortsOf", other)).Any(p => (string)Get(p, "id") == port), "the side's other groups keep every port");

        int points = Orders(state).Count;
        Finish(sim, state, true);
        Check(!Closed(state, port) && ports().Contains(port) && Call(missions, "ReturnToPort", group, Base(state, port)) == null, "the job done, Ramsund is open");
        Check(!Commands(state, port), "a submarine gets the port, not its command");
        Check(Told(state).Contains("Norway opens Ramsund"), "and is told so");
        Check(Get(record, "Opening") == null && Orders(state).Count == points + 1, "the start's own order follows at once");
        Check(Each(Get(Get(state, "Service"), "Events")).Any(e => (int)Get(e, "Points") == 10 && ((string)Get(e, "Text")).Contains("Ramsund")), "the job counted towards promotion");

        // A day later the next host, not while the start's own order runs.
        Later(sim, state, 25);
        Check((int)Get(record, "Order") == 0 || Orders(state).Count(o => Get(o, "Status").ToString() == "Active") == 1, "one order at a time");
        Clear(state);
        Later(sim, state, 1);
        Check((int)Get(record, "Order") != 0 && (string)Get(record, "Goal") != port, "then the next host asks: " + Get(record, "Goal"));
        string second = (string)Get(record, "Goal"); string title = (string)Get(Running(state), "Title");
        Finish(sim, state, false);
        Check(Closed(state, second) && Told(state).Contains("stays closed to you"), "failed, the base stays closed");
        Clear(state); Later(sim, state, 25); Clear(state); Later(sim, state, 1);
        Check((int)Get(record, "Order") != 0, "and a host asks again a day later");
        Console.WriteLine("  asked again: " + title + ", then " + Get(Running(state), "Title"));
    }

    static void AirBase()
    {
        object state = Begin(Start("gco_us_sigonella"), out object sim), record = Record(state), rebases = Get(sim, "Rebases");
        const string home = "med_sigonella_nas_sigonella", goal = "home_ita_gioia_del_colle";
        Check((string)Get(record, "Goal") == goal, "at Sigonella, Gioia del Colle asks first: " + Get(record, "Goal"));
        object squadron = Each(Get(state, "Squadrons")).First(q => (string)Get(q, "BaseId") == home);
        string type = (string)Get(Each(Get(squadron, "Airframes"))[0], "UnitIni");
        Func<string, string> noWay = f => (string)Get(Each(Call(rebases, "Choices", squadron, type, 1)).Single(c => Get(c, "Field") is object b && (string)Get(b, "id") == f), "NoWay");
        Check((noWay(goal) ?? "").Contains("Italy has not opened Gioia del Colle") && !(noWay("med_souda_bay_nsa_air") ?? "").Contains("opened"), "an ally's field is closed, his own nation's is not");
        var sent = new object[] { squadron, type, 1, "TEST", goal, null };
        Check(rebases.GetType().GetMethods(All).First(m => m.Name == "Send" && m.GetParameters()[0].ParameterType == squadron.GetType()).Invoke(rebases, sent) == null && ((string)sent[5]).Contains("Italy"), "DCM's own move order is refused: " + sent[5]);
        Check(!Commands(state, goal), "Gioia del Colle is another's command");
        Finish(sim, state, true);
        Check(Commands(state, goal) && Commands(state, home), "the job done, the field is under his command");
        Sync(state); Sync(state);
        Check(Commands(state, goal), "and stays so after DCM's own syncs");
        Check(!(noWay(goal) ?? "").Contains("opened"), "his aircraft may be based there");
        Check(Each(Get(state, "Squadrons")).Where(q => (string)Get(q, "BaseId") == goal).All(q => (bool)Call(T("Core.Sim.Career"), "CommandsSquadron", state, q)), "with the squadrons based there");
        Check(Told(state).Contains("under your command, with its squadrons"), "and he is told so");

        // The save: DCM's own text with the record in it, read back by DCM's own reader.
        Type save = T("Core.State.CampaignSave");
        object header = New(save.GetNestedType("Header", All));
        Set(header, "CampaignId", Get(definition, "id")); Set(header, "CampaignTime", Get(state, "Now"));
        string text = (string)save.GetMethod("Write", All).Invoke(null, new[] { state, header });
        Check(text.Contains(",\"SestAccess\":{"), "the save carries the record");
        object back = Read(text);
        Check(Record(back) != null && Commands(back, goal) && !Closed(back, goal) && Closed(back, "home_grc_araxos") && Json(Call(Record(back), "Save")) == Json(Call(record, "Save")), "and a loaded game goes on with it");
        string without = text.Replace(",\"SestAccess\":" + Json(Call(record, "Save")), "");
        object old = Read(without);
        Check(Record(old) == null && !Closed(old, "home_grc_araxos"), "a save from before it has every base open");
        string insert = (string)Access.GetMethod("Insert", All).Invoke(null, new object[] { "{\"a\":1,\"SestFleet\":{},\"SestGco\":{}}", "{\"x\":1}" });
        Check(insert == "{\"a\":1,\"SestAccess\":{\"x\":1},\"SestFleet\":{},\"SestGco\":{}}", "MNO's other members stay last: " + insert);

        var report = (List<string>)Access.GetMethod("Report", All).Invoke(null, new[] { state });
        Check(report.Count >= 4 && report[0].StartsWith("#BASE ACCESS") && string.Join("\n", report).Contains("Gioia del Colle"), "World Operations lists it");
        foreach (string line in report) Console.WriteLine("    " + line);

        // At a sector's command every base is open.
        object tree = Get(state, "Command"), node = Get(tree, "PlayerNode");
        int kept = (int)Get(node, "Id");
        Set(tree, "PlayerNodeId", Get(Each(Get(tree, "Nodes")).First(n => Get(n, "Level").ToString() == "Sector"), "Id"));
        Check(!Closed(state, "home_grc_araxos"), "a sector's commander has every base");
        Later(sim, state, 0);
        Check(Told(state).Contains("At your rank every base"), "and is told so");
        Set(tree, "PlayerNodeId", kept);

        // No ally in reach: his own nation's fields.
        state = Begin(Start("gco_ru_severomorsk"), out sim); record = Record(state);
        string own = (string)Get(record, "Goal");
        Check((string)Get(Base(state, own), "nation") == "Russia" && ((string)Get(Running(state), "Briefing")).Contains("one of our own"), "at Severomorsk-3 another Russian field: " + own);
        Finish(sim, state, true);
        Check(Commands(state, own), "and it comes under his command");
    }
    static object Read(string text)
    {
        var read = T("Core.State.CampaignSave").GetMethods(All).Single(m => m.Name == "Read" && m.GetParameters().Length == 4);
        var args = new object[] { text, definition, null, null };
        object state = read.Invoke(null, args);
        Check(state != null, "DCM reads the save: " + args[3]);
        return state;
    }

    static void NavalBase()
    {
        object state = Begin(Start("gco_us_navbase_souda"), out object sim), record = Record(state);
        const string home = "med_souda_bay_nsa";
        string goal = (string)Get(record, "Goal");
        Check(Get(Base(state, goal), "kind").ToString() != "AirBase" && (string)Get(Base(state, goal), "nation") != "US", "from Souda Bay an ally's port asks: " + goal);
        Check(Commands(state, home) && !Commands(state, goal), "he commands Souda Bay, not " + goal);
        Finish(sim, state, true);
        Check(Commands(state, home) && Commands(state, goal), "the job done, both ports are under his command");
        Check(Orders(state).Any(o => (string)Get(o, "Title") == "Guard Souda Bay" && Get(o, "Status").ToString() == "Active"), "and the start's own order follows");

        // Fly Out leaves the ports behind, what was opened stays open.
        Access.GetMethod("Moved", All).Invoke(null, new[] { state, Start("gco_us_guam") });
        Check(!Commands(state, home) && !Commands(state, goal) && !Closed(state, goal), "flown out, the ports stay with their own commanders and stay open to him");
    }

    // The campaign's own clock run on: nothing of DCM's stumbles over a port under a group's command.
    static int seconds = 15;
    static void Days()
    {
        object state = Begin(Start("gco_us_navbase_souda"), out object sim);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var from = (DateTime)Get(state, "Now");
        while (watch.Elapsed.TotalSeconds < seconds && ((DateTime)Get(state, "Now") - from).TotalDays < 3)
            Call(sim, "Advance", ((DateTime)Get(state, "Now")).AddMinutes(10));
        Check(Commands(state, "med_souda_bay_nsa") && Access.GetField("stopped", All).GetValue(null).Equals(false), "the port stays his as the days go by");
        Console.WriteLine("  ran " + ((DateTime)Get(state, "Now") - from).TotalHours.ToString("0.0") + " campaign hours from Souda Bay");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Rules();
        definition = Call(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
        object bounds = Get(definition, "bounds");
        object map = T("Core.Geo.Heightmap").GetMethod("Made", All).Invoke(null, new object[] { bounds, (Func<double, double, short>)((la, lo) => -2000) });
        // A height map of the game's own form (7200 by 3600 points, 16 bit) gives real coasts and straits; the review run uses the all-sea map.
        if (Environment.GetEnvironmentVariable("SEST_HEIGHTMAP") is string file)
            map = Call(T("Core.Geo.Heightmap").GetMethod("Load", All).Invoke(null, new[] { bounds, file }), "Carve", Get(definition, "straits"));
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
        units = new Units().GetTransparentProxy();
        Access.GetMethod("Bind", All).Invoke(null, new object[] { dcm });
        Access.GetMethod("Hook", All).Invoke(null, null);
        if (args.Length > 5) seconds = int.Parse(args[5]);
        if (args.Length > 4) { typeof(WorldBaseAccessTests).GetMethod(args[4], All).Invoke(null, null); return; } // one part alone, while working on it
        EveryStart(); Submarine(); AirBase(); NavalBase(); Days();
        Console.WriteLine("World base access: " + checks + " checks passed");
    }
}
