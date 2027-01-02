using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's tutorial (WorldTutorial.cs, sest-tutorial.json) in Dynamic Campaign
// Mod's own code, no Unity and nothing drawn:
// 1. The row on GCO's first start page, and none on another campaign's.
// 2. The campaign made in memory passes DCM's own checks, has its own id and
//    so its own saved games, and GCO's campaign.json is not changed by it.
// 3. Every lesson is played through to "Free play" with DCM's own orders, on
//    an all-sea map with a stand-in unit list: the lessons, the orders and the
//    triggers are DCM's, the seas and the figures of the units are not the
//    game's. Then again with everything lost, so no lesson can hang.
// Usage: WorldTutorialTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> [land grid]
static class WorldTutorialTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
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
    static void Set(object value, string name, object to) => value.GetType().GetField(name, All).SetValue(value, to);
    static object New(Type t, params object[] args) => args.Length == 0 ? Activator.CreateInstance(t, true) : Activator.CreateInstance(t, All, null, args, null);
    static bool Takes(ParameterInfo p, object a) => a == null ? !p.ParameterType.IsValueType || p.ParameterType.IsGenericType || p.ParameterType.IsByRef : (p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : Nullable.GetUnderlyingType(p.ParameterType) ?? p.ParameterType).IsInstanceOfType(a);
    // Arguments left out take their defaults; the first method that fits, the shortest first.
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Where(x => x.Name == method && x.GetParameters().Length >= args.Length &&
            x.GetParameters().Skip(args.Length).All(p => p.HasDefaultValue) && x.GetParameters().Zip(args, Takes).All(ok => ok)).OrderBy(x => x.GetParameters().Length).FirstOrDefault()
            ?? throw new MissingMethodException(type.FullName, method + "/" + args.Length);
        var full = m.GetParameters().Select((p, i) => i < args.Length ? args[i] : p.DefaultValue).ToArray();
        try { return m.Invoke(on is Type ? null : on, full); }
        catch (TargetInvocationException ex) { throw new Exception(method + ": " + ex.InnerException, ex.InnerException); }
        finally { Array.Copy(full, args, args.Length); }
    }
    static string Name(object mover) => (string)Get(mover, "Name");
    static List<object> List(object value) => ((IEnumerable)value).Cast<object>().ToList();

    // Ships with a gun, missiles against aircraft and ships; the aircraft the
    // lessons use with the loadouts they name (test_gco_tutorial.py looks
    // those up in the real unit files).
    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal Units() : base(T("Core.Data.IUnitCatalog")) { }

        static object Loadout(string name, params (string Weapon, int Count)[] weapons)
        {
            object l = New(T("Core.Data.LoadoutSpec"));
            Set(l, "Name", name); Set(l, "FuelKg", 5000.0);
            foreach (var w in weapons) ((Dictionary<string, int>)Get(l, "Weapons"))[w.Weapon] = w.Count;
            return l;
        }

        static object Aircraft(string unit)
        {
            object a = New(T("Core.Data.AircraftSpec"));
            Set(a, "IniName", unit); Set(a, "DisplayName", unit); Set(a, "CruiseRangeNm", unit.Contains("p8") ? 4500.0 : 1900.0); Set(a, "Value", 60.0);
            var roles = (List<string>)Get(a, "Roles");
            var list = (IList)Get(a, "Loadouts");
            if (unit.Contains("p8")) { roles.Add("MPA"); roles.Add("ASW"); list.Add(Loadout("ASW", ("torpedo", 5))); list.Add(Loadout("AntiShip", ("ssm", 4))); }
            else
            {
                list.Add(Loadout("AntiAir", ("aam", 8)));
                list.Add(Loadout("StrikeJASSM", ("jassm", 2), ("aam", 4)));
                list.Add(Loadout("Strike", ("bomb", 4), ("aam", 2)));
            }
            return a;
        }

        static object Weapon(string key)
        {
            object w = New(T("Core.Data.WeaponSpec"));
            Set(w, "Key", key);
            object Category(string name) => Enum.Parse(T("Core.Data.AmmoCategory"), name);
            void Missile(double nm, double knots) { Set(w, "Category", Category("Missile")); Set(w, "RangeNm", nm); Set(w, "SpeedKnots", knots); Set(w, "Power", 300.0); }
            switch (key)
            {
                case "ssm": Missile(100, 550); Set(w, "Asuw", true); Set(w, "Primary", "ASuW"); break;
                case "torpedo": Set(w, "Asw", true); Set(w, "Primary", "ASW"); break;
                case "styx": Missile(40, 550); Set(w, "Asuw", true); Set(w, "Primary", "ASuW"); break;
                case "sam": Missile(60, 2000); Set(w, "Aaw", true); Set(w, "Primary", "AAW"); break;
                case "aam": Missile(50, 2200); Set(w, "Aaw", true); Set(w, "Primary", "AAW"); Set(w, "AirLaunched", true); break;
                case "jassm": Missile(500, 550); Set(w, "Land", true); Set(w, "AirLaunched", true); break;
                case "tlam": Missile(900, 500); Set(w, "Land", true); break;
                case "bomb": Set(w, "Land", true); Set(w, "Power", 400.0); Set(w, "RangeNm", 4.0); Set(w, "AirLaunched", true); break;
            }
            return w;
        }

        static object Ship(string unit)
        {
            object s = New(T("Core.Data.ShipSpec"));
            // "usn_ddg_burke...": the second word is the kind; a unit ashore is no ship's kind.
            string kind = unit.Split('_').Skip(1).FirstOrDefault() ?? "";
            bool sam = kind == "sam", boat = kind == "ptg", fights = boat || new[] { "ddg", "ffg", "cg", "cgn", "cvn", "ff", "cvt", "ssn", "ssk", "ssgn" }.Contains(kind);
            Set(s, "IniName", unit); Set(s, "TypeAbbr", kind.ToUpperInvariant()); Set(s, "FuelT", 1000.0); Set(s, "EnduranceNm", 6000.0); Set(s, "Value", boat ? 60.0 : 300.0); Set(s, "IsMobile", !sam);
            var ammo = (Dictionary<string, int>)Get(s, "Ammo");
            if (!sam && kind != "aor") ammo["gun"] = 100;
            if (fights) ammo[boat ? "styx" : "ssm"] = boat ? 4 : 16;
            if (kind == "ddg") ammo["tlam"] = 24;
            if (fights && !boat || sam || kind == "lhd") ammo["sam"] = kind == "lhd" ? 16 : 60;
            return s;
        }

        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "", key = method.Name + "|" + unit;
            if (!made.TryGetValue(key, out object value))
            {
                switch (method.Name)
                {
                    case "Ship": value = Ship(unit); break;
                    case "Aircraft": value = Aircraft(unit); break;
                    case "Weapon": value = Weapon(unit); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": value = new[] { "_ssn", "_ssk", "_ss_", "ssb", "ssg" }.Any(unit.Contains); break;
                    case "AmmoCategory": value = Get(Weapon(unit), "Category"); break;
                    case "Equals": value = false; break;
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    // A save store with nothing in it.
    sealed class Store : RealProxy
    {
        internal Store() : base(T("UI.Saves.ISaveStore")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var type = ((MethodInfo)call.MethodBase).ReturnType;
            object answer = null;
            if (typeof(System.Threading.Tasks.Task).IsAssignableFrom(type) && type.IsGenericType)
            {
                var list = type.GetGenericArguments()[0];
                answer = typeof(System.Threading.Tasks.Task).GetMethod("FromResult").MakeGenericMethod(list).Invoke(null, new[] { Activator.CreateInstance(list) });
            }
            return new ReturnMessage(answer, null, 0, call.LogicalCallContext, call);
        }
    }

    // The world's land in cells of 0.05 degrees from 90 N 180 W, one byte each
    // (1 = land), if a file is given; else the whole map is sea.
    static byte[] land;
    static bool Land(double lat, double lon) => land != null && land[Math.Max(0, Math.Min(3599, (int)((90 - lat) / 0.05))) * 7200 + ((int)Math.Floor((lon + 180) / 0.05) % 7200 + 7200) % 7200] == 1;

    // ------------------------------------------------ one war

    sealed class War
    {
        internal object Sim, State;
        internal object Lesson => Get(State, "Lesson");
        internal int Step => (int)Get(Lesson, "Step");
        internal object Definition => Get(State, "Definition");
        internal List<object> Steps => List(Get(Get(Definition, "lessons"), "steps"));
        internal string Id => Step > Steps.Count ? "last page" : (string)Get(Steps[Step - 1], "id");
        internal DateTime Now => (DateTime)Get(State, "Now");
        internal int IdOf(string key) => (int)Call(T("Core.Sim.Lessons"), "IdOf", State, key);
        internal object Group(string key) => List(Get(State, "TaskForces")).FirstOrDefault(t => (int)Get(t, "Id") == IdOf(key));
        internal object Squadron(string key) => Call(State, "Squadron", IdOf(key));
        internal object Flight(string key) => List(Get(State, "Flights")).FirstOrDefault(f => (int)Get(f, "SquadronId") == IdOf(key));
        internal object Base(string id) => Call(State, "Base", id);
        internal object Pending => Get(State, "PendingEngagement");
        internal void Note(string what) => Call(T("Core.Sim.Lessons"), "Note", State, what);
        internal bool Look() => (bool)T("Core.Sim.Lessons").GetMethod("Check", All, null, new[] { Sim.GetType() }, null).Invoke(null, new[] { Sim });
        internal object Point(double lat, double lon) => New(T("Core.Geo.GeoPoint"), lat, lon);
        internal bool Allows(string key) => (bool)Call(T("Core.Sim.Lessons"), "Allows", State, key);
        internal void Order(object refused, string what) => Check(refused == null, Id + ": " + what + ": " + refused);

        internal War(object definition)
        {
            object bounds = Get(definition, "bounds"), map = Call(T("Core.Geo.Heightmap"), "Made", bounds, (Func<double, double, short>)((la, lo) => Land(la, lo) ? (short)100 : (short)-2000));
            Call(map, "Carve", Get(definition, "straits"));
            object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
            object units = new Units().GetTransparentProxy(), options = New(T("Core.State.StartOptions"));
            Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
            Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
            State = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
            Sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { State, nav, units });
            Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { Sim, options }) == null, "the campaign starts");
            Call(Sim, "Open");
        }

        // Our own in each fight, or near enough to join it.
        internal readonly List<string> Fights = new List<string>();

        // The clock in half hours, as DCM's own tick does it, until something holds.
        internal void Run(double hours, Func<bool> until, string what)
        {
            for (var end = Now.AddHours(hours); Now < end;)
            {
                if (Pending != null) Settle();
                Look();
                if (until()) return;
                Call(Sim, "Advance", Now.AddMinutes(10));
            }
            Look();
            Check(until(), Id + ": " + what + " within " + hours + " h");
        }

        internal bool settle = true;
        internal void Settle()
        {
            object fight = Pending;
            Fights.Add(Id + ": " + string.Join(", ", List(Call(Get(Sim, "Battles"), "InReach", fight, "blue")).Select(Name)));
            Look();
            if (!settle) return;
            string told = (string)Call(T("Core.Sim.CommandBattles"), "Settle", Sim, fight);
            Check(told != null, "the battle is settled: " + T("Core.Sim.CommandBattles").GetField("LastError", All)?.GetValue(null));
            Check(Pending == null || !ReferenceEquals(Pending, fight), "the battle is over");
        }

        // Air operations as AIR OPS, LAUNCH gives them.
        internal void Launch(string squadron, string unit, string loadout, int count)
        {
            object s = Squadron(squadron);
            Check(Allows("launch:" + IdOf(squadron)) && Allows("airops:" + Get(s, "BaseId")) && Allows("loadout:" + unit + ":" + loadout), Id + ": the lesson opens the launch of " + squadron);
            var args = new object[] { s, unit, loadout, count, "TEST", true, null };
            Check(Call(Get(Sim, "Air"), "Prepare", args) != null, Id + ": " + squadron + " is armed: " + args[6]);
        }

        internal string Ended(string lesson) => ((IDictionary)Get(Lesson, "Endings"))[lesson] as string;
        internal void Passed(string lesson) { Look(); Check(Id != lesson, "the lesson \"" + lesson + "\" ends; ticked " + string.Join(",", List(Get(Lesson, "Ticked")))); }
    }

    static object Tutorial(string file, bool marks = true, bool operations = true) => Call(R("WorldTutorial"), "Make", file, marks, operations);

    // A player who does what each card says.
    static void Play(War w, bool marks, bool won)
    {
        void At(string id) { w.Look(); Check(w.Id == id, "now \"" + id + "\", not \"" + w.Id + "\""); }
        At("world");
        Check(!w.Allows("clock") && !w.Allows("sortie:" + w.IdOf("gravely")), "nothing is open before its lesson");
        w.Note("view"); w.Note("sitrep"); w.Passed("world");

        At("time");
        Call(w.Sim, "Advance", w.Now.AddMinutes(5)); w.Note("speed"); w.Look();
        Call(w.Sim, "Advance", w.Now.AddMinutes(5)); w.Note("paused"); w.Passed("time");

        At("sail");
        object gravely = w.Group("gravely");
        Check(gravely != null && w.Group("bataan") != null && w.Group("spetsai") != null, "the three groups are found");
        foreach (string s in new[] { "vp10", "eagles", "vipers" }) Check(w.Squadron(s) != null, "squadron " + s + " is found");
        w.Note("base:med_souda_bay_nsa");
        w.Order(Call(Get(w.Sim, "Orders"), "Sortie", gravely, true), "sortie");
        object mark = Get(w.Steps[2], "mark");
        w.Order(Call(Get(w.Sim, "Orders"), "SetCourse", gravely, w.Point((double)Get(mark, "lat"), (double)Get(mark, "lon")), false), "course");
        w.Run(48, () => w.Id != "sail", "Gravely reaches the ring");

        if (marks) { At("weather"); w.Note("window:weather"); w.Note("arctic"); w.Passed("weather"); }

        At("search");
        w.Launch("vp10", "usn_p8_2027", "ASW", 1);
        w.Run(12, () => w.Flight("vp10") != null, "the P-8A is up");
        mark = Get(w.Steps[w.Step - 1], "mark");
        w.Order(Call(Get(w.Sim, "Missions"), "Search", w.Flight("vp10"), w.Point((double)Get(mark, "lat"), (double)Get(mark, "lon")), 40.0), "search");
        w.Passed("search");

        At("battle");
        w.settle = false;
        w.Run(24, () => List(Get(w.Lesson, "Ticked")).Count > 0, "the P-8A finds the boats");
        object boats = List(Get(w.State, "TaskForces")).First(t => (int)Get(t, "Id") == (int)Get(w.Lesson, "ScriptedGroup"));
        w.Order(Call(Get(w.Sim, "Orders"), "SetCourse", gravely, Get(boats, "Position"), false), "course for the boats");
        w.Run(48, () => w.Pending != null, "Gravely meets the boats");
        w.settle = true;
        w.Note("deploy"); w.Settle(); w.Passed("battle");
        Check(w.Ended("battle") == "fought" && w.Fights[0].Contains(Name(gravely)), "Gravely fights the boats: " + w.Ended("battle") + "; " + w.Fights[0]);

        if (marks) { At("costs"); w.Note("f11:costs"); w.Note("f11:campaign"); w.Passed("costs"); }

        At("intel");
        w.Note("intel"); w.Note("intel.satellites"); w.Note("intel.base:reg_rus_alkhadim"); w.Passed("intel");

        At("strike");
        Check(w.Allows("order:strike:reg_rus_alkhadim") && !w.Allows("order:strike:reg_rus_tobruk"), "only Al-Khadim may be struck");
        w.Launch("eagles", "usaf_f-15ex_SEII", "StrikeJASSM", 4);
        w.Run(12, () => w.Flight("eagles") != null, "the F-15EX are up");
        w.Order(Call(Get(w.Sim, "Missions"), "StrikeBase", w.Flight("eagles"), w.Base("reg_rus_alkhadim")), "strike");
        w.Run(24, () => w.Id != "strike", "the strike's report");
        Check(w.Ended("strike") == "struck", "the strike ends with its report, not \"" + w.Ended("strike") + "\"");

        At("landing");
        object bataan = w.Group("bataan");
        w.Order(Call(Get(w.Sim, "Orders"), "Sortie", bataan, true), "sortie");
        w.Order(Call(Get(w.Sim, "Missions"), "Invade", bataan, w.Base("reg_rus_tobruk")), "invade");
        w.Look();
        w.Order(Call(Get(w.Sim, "Missions"), "CoverLanding", gravely, bataan), "cover the landing");
        w.Look();
        Check(List(Get(w.Lesson, "Ticked")).Count == 3, "sortie, invade and cover are ticked");
        // How the fight off Tobruk goes hangs on the units' figures, which are
        // not the game's here: one war sees what comes of it, the other is won.
        object tobruk = w.Point((double)Get(w.Base("reg_rus_tobruk"), "lat"), (double)Get(w.Base("reg_rus_tobruk"), "lon"));
        if (won)
        {
            w.Run(48, () => (double)Call(T("Core.Geo.GeoPoint"), "DistanceNm", Get(bataan, "Position"), tobruk) < 60, "the landing group is off Tobruk");
            Call(Get(w.Sim, "Invasions"), "Capture", w.Base("reg_rus_tobruk"), "blue", New(typeof(List<>).MakeGenericType(T("Core.State.GroundUnit"))), null, bataan);
        }
        w.Run(120, () => w.Id != "landing", "the landing is decided");
        string landing = w.Ended("landing");
        Check(won ? landing == "taken" : new[] { "taken", "called", "empty", "gone" }.Contains(landing), "the landing's end is told: " + landing);

        At("supply");
        w.Note("logistics"); w.Note("logistics.base:med_souda_bay_nsa");
        object spetsai = w.Group("spetsai");
        w.Order(Call(Get(w.Sim, "Orders"), "Sortie", spetsai, true), "sortie");
        // MISSION's list: the lanes near the group, the nearest first.
        object lane = List(Call(Get(w.Sim, "Admiralty"), "CoverLaneChoices", "blue", Get(spetsai, "Position"), 8)).First();
        w.Order(Call(Get(w.Sim, "Missions"), "CoverLane", spetsai, (string)Get(lane, "Id")), "cover the lane");
        w.Passed("supply");

        At("land");
        w.Note("fronts"); w.Look();
        Check(Get(w.Lesson, "AirSupportRefused") == null && (int)Get(w.Lesson, "AirSupportOrder") != 0, "the Admiralty orders air support on the Baltic front: " + Get(w.Lesson, "AirSupportRefused"));
        w.Order(Call(Get(w.Sim, "Supports"), "Assign", w.Squadron("vipers"), "usaf_f-16cm-bl52d", "Strike", 4, "TEST", "baltic"), "front support");
        w.Passed("land");

        At("yard");
        w.Note("shipyard"); w.Look();
        Check(Get(w.Lesson, "YardClass") is string && Convert.ToDouble(Get(w.Lesson, "YardPrice")) > 0, "the yard names its cheapest ship");
        object cheapest = Call(Get(w.Sim, "Shipyards"), "CheapestShip", "blue");
        w.Order(Call(Get(w.Sim, "Shipyards"), "Order", Get(cheapest, "Item1")), "ship ordered");
        w.Passed("yard");

        At("war");
        w.Note("victory"); w.Note("victory.warwill"); w.Passed("war");
    }

    // A player who loses everything on the way: the ships at sea, the strike
    // aircraft, the landing group and the escort. No lesson may wait for them.
    static void Lose(War w)
    {
        void Sink(string group) { if (w.Group(group) is object g) ((IList)Get(w.State, "TaskForces")).Remove(g); }
        void Down(string squadron) => ((IList)Get(w.Squadron(squadron), "Airframes")).Clear();
        w.Note("view"); w.Note("sitrep"); w.Passed("world");
        Call(w.Sim, "Advance", w.Now.AddMinutes(5)); w.Note("speed"); w.Look();
        Call(w.Sim, "Advance", w.Now.AddMinutes(5)); w.Note("paused"); w.Passed("time");
        Sink("gravely"); w.Passed("sail");
        w.Note("window:weather"); w.Note("arctic"); w.Passed("weather");
        w.Launch("vp10", "usn_p8_2027", "ASW", 1);
        w.Run(12, () => w.Flight("vp10") != null, "the P-8A is up");
        object mark = Get(w.Steps[w.Step - 1], "mark"), at = w.Point((double)Get(mark, "lat"), (double)Get(mark, "lon"));
        w.Order(Call(Get(w.Sim, "Missions"), "Search", w.Flight("vp10"), at, 40.0), "search"); w.Passed("search");
        // No destroyers: a P-8A with missiles opens the battle instead.
        Check(w.Id == "battle", "the battle, not " + w.Id);
        w.Launch("vp10", "usn_p8_2027", "AntiShip", 1);
        w.settle = false;
        Func<object> armed = () => List(Get(w.State, "Flights")).FirstOrDefault(f => (int)Get(f, "SquadronId") == w.IdOf("vp10") && (string)Get(f, "LoadoutName") == "AntiShip");
        w.Run(12, () => armed() != null, "the armed P-8A is up");
        w.Order(Call(Get(w.Sim, "Missions"), "Search", armed(), at, 40.0), "search");
        w.Run(24, () => w.Pending != null, "the P-8A meets the boats");
        w.settle = true; w.Settle(); w.Passed("battle");
        w.Note("f11:costs"); w.Note("f11:campaign"); w.Passed("costs");
        w.Note("intel"); w.Note("intel.satellites"); w.Note("intel.base:reg_rus_alkhadim"); w.Passed("intel");
        Down("eagles"); w.Passed("strike");
        Sink("bataan"); w.Passed("landing");
        w.Note("logistics"); w.Note("logistics.base:med_souda_bay_nsa"); Sink("spetsai"); w.Look();
        Check(w.Id == "supply" && ((string)Get(w.Lesson, "Aside") ?? "").Contains("patrol"), "a P-8A covers the lane instead");
        foreach (object f in List(Get(w.State, "Flights")).Where(f => (int)Get(f, "SquadronId") == w.IdOf("vp10"))) ((IList)Get(w.State, "Flights")).Remove(f);
        Down("vp10"); w.Passed("supply");
        w.Note("fronts"); Down("vipers"); w.Passed("land");
        w.Note("shipyard"); w.Look();
        Set(w.Lesson, "YardClass", null); w.Passed("yard");
        w.Note("victory"); w.Note("victory.warwill"); w.Passed("war");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string file = Path.GetFullPath(args[3]), before = File.ReadAllText(file);
        if (args.Length > 4) land = File.ReadAllBytes(args[4]);
        var tutorial = R("WorldTutorial");

        bool bound = (bool)Call(tutorial, "Bind", dcm);
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartFirstPage", false) == null)
        {
            Check(!bound, "a Dynamic Campaign Mod without the first page is left alone");
            Console.WriteLine("GCO tutorial: not offered on this older Dynamic Campaign Mod, as meant.");
            return;
        }
        Check(bound && (bool)tutorial.GetField("marks", All).GetValue(null), "every member is found, the marks' too");
        Call(tutorial, "Hook");

        // 1. The campaign.
        object gco = Call(T("Core.Data.CampaignDefinition"), "FromText", before, file);
        object made = Tutorial(file);
        string id = (string)Get(made, "id");
        Check(id == "sest.world_sandbox_2028.tutorial" && id != (string)Get(gco, "id"), "its own id: " + id);
        Check((bool)Call(R("GcoCampaigns"), "IsWorld", id) && (string)Call(R("GcoCampaigns"), "MadeFrom", id) == (string)Get(gco, "id"), "MNO's GCO features run in it");
        Check(List(Get(made, "bases")).Count == List(Get(gco, "bases")).Count, "the whole world is in it");
        Check((bool)Get(Get(made, "ai"), "hold") && !(bool)Get(Get(gco, "ai"), "hold"), "the enemy is held in the tutorial, not in GCO");
        string Hash(object d) => (string)Call(T("Core.Sim.LandMap"), "CampaignInputsHash", d);
        Check(Hash(made) == Hash(gco), "GCO's land grid fits it");
        int Steps(object d) => List(Get(Get(d, "lessons"), "steps")).Count;
        int full = Steps(made);
        Check(Steps(Tutorial(file, false, false)) == full - 2 && Steps(Tutorial(file, true, false)) == full - 1, "without the marks the weather and F11 lessons go, and no other");
        Check(File.ReadAllText(file) == before, "campaign.json is not written");

        // 2. The rows on the first page.
        object Page(object definition) => T("UI.Start.StartFirstPage").GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { definition, "Line.", new Store().GetTransparentProxy(), (Func<DateTime>)(() => new DateTime(2028, 1, 1)),
            (Action)(() => { }), null, (Action<string>)(_ => { }), (Func<bool>)(() => false) });
        List<string> Rows(object page) => List(Get(page, "Plates")).Select(p => (string)Get(p, "Name")).ToList();
        object first = Page(gco);
        Check(Rows(first).SequenceEqual(new[] { "New game", "Continue", "Load", "Tutorial", "Briefing" }), "the rows: " + string.Join(", ", Rows(first)));
        object row = List(Get(first, "Plates"))[3];
        Check((bool)Get(row, "Enabled") && ((string)Get(row, "Line")).Length > 10 && Get(row, "Command") != null, "the row can be pressed");
        float Head(object page) { Call(page, "Sized", 1920.0, 1080.0); return ((Noesis.Thickness)Get(Get(page, "Look"), "HeadMargin")).Bottom; }
        object own = Page(made);
        Check(Rows(own).SequenceEqual(new[] { "New game", "Continue", "Load", "Briefing" }), "no second row on the tutorial's own page");
        Check(((string)Get(Get(own, "NewGame"), "Line")).StartsWith("Lessons off the coast of Crete", StringComparison.Ordinal), "its New game says what it is");
        float four = Head(own), five = Head(first), height = (float)Get(Get(first, "Look"), "RowHeight");
        Check(Math.Abs(five - four - height) < 0.01, "GCO's name stands one row higher: " + five + " and " + four);
        Check(!(bool)tutorial.GetField("stopped", All).GetValue(null), "nothing stopped it");

        // 3. The lessons, as a player goes through them.
        foreach (string how in new[] { "all lessons", "without MNO's marks", "everything lost" })
        {
            bool marks = how != "without MNO's marks";
            var w = new War(marks ? made : Tutorial(file, false, false));
            if (how == "everything lost") Lose(w); else Play(w, marks, !marks);
            Check(w.Id == "last page" && (bool)Call(T("Core.Sim.Lessons"), "OnLastPage", w.State), "the last page");
            Call(T("Core.Sim.Lessons"), "Finish", w.State, Get(w.Sim, "Fronts"));
            Check(!(bool)Call(T("Core.Sim.Lessons"), "Running", w.State), "Free play");
            var free = w.Now;
            if (how == "all lessons") w.Run(6, () => w.Now >= free.AddHours(3), "the war goes on");
        }
        Console.WriteLine("GCO tutorial: " + checks + " checks passed, " + full + " lessons played through.");
    }
}
