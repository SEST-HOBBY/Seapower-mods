using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Sest.RuntimeFixes;

// A strike's missiles in a battle fought where they pass (BattleSalvos.cs and
// its rules), outside the game:
// 1. The rules alone (BattleSalvoRules.cs is compiled into this test): the
//    owner's strike of 1 Jan 2027 (24 JASSM-ER, 110 nm from Ningbo, a battle
//    59 nm from it), the way in, the limit, a battle loaded again, the count.
// 2. Every member of the game the feature uses, on each game build given.
// 3. With the real DynamicCampaignMod.dll and its own campaign (an all-sea
//    map, as in PalletStrikesTests.cs): the strikes a battle takes in, and the
//    strike on the campaign map after it, which DCM's own arrival then
//    settles with the smaller number.
// No Unity, nothing drawn, no battle fought: that missiles placed by the
// game's developer call fly and strike is for the play test.
// Usage: BattleSalvosTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> <Seapower-Scripts.dll>...
static class BattleSalvosTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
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
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType || p.ParameterType.IsGenericType : p.ParameterType.IsInstanceOfType(a) || p.ParameterType.IsByRef).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();

    // The unit list the campaign asks: every weapon a land-attack missile at 500 ft.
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
                    case "Weapon":
                        value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); Set(value, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile"));
                        Set(value, "Land", true); Set(value, "RangeNm", 500.0); Set(value, "SpeedKnots", 595.0); Set(value, "Power", 100.0); Set(value, "AltitudeFt", 500.0); break;
                    case "Ship": value = New(T("Core.Data.ShipSpec")); Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true); break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); break;
                    case "DisplayName": value = unit; break;
                    case "AmmoName": value = unit == "usn_agm-158b-2" ? "AGM-158B-2 (JASSM-ER)" : unit; break;
                    case "AmmoCategory": value = Enum.Parse(T("Core.Data.AmmoCategory"), "Missile"); break;
                    case "ShipSpeedKnots": value = 20.0; break;
                    case "IsSubmarine": value = false; break;
                    case "Equals": value = ReferenceEquals(call.InArgs[0], GetTransparentProxy()); break; // equal to itself, or DCM works its medians out anew each time
                    case "GetHashCode": value = 1; break;
                    default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
                }
                if (method.Name != "Equals") made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    static void Rules()
    {
        // The owner's strike: Eagle 7's 24 JASSM-ER at 29.348N 123.700E for Ningbo Naval Base (29.9N 121.7E) at 595 kn.
        var line = new BattleSalvoRules.Line { Lat = 29.347937874513438, Lon = 123.69985835367318, AimLat = 29.9, AimLon = 121.7, Knots = 595 };
        Check(Math.Abs(line.Nm - 109.3) < 1.5, "the strike was about 110 nm from Ningbo: " + line.Nm.ToString("0.0"));
        Check(Math.Abs(line.Hours * 60 - 11) < 0.5, "and 11 minutes from it: " + (line.Hours * 60).ToString("0.0"));
        // A battle 59 nm from Ningbo, on the seaward side and to the north of the line.
        BattleSalvoRules.Offset(29.9, 121.7, 75, 59, out double cLat, out double cLon);
        Check(Math.Abs(BattleSalvoRules.DistanceNm(29.9, 121.7, cLat, cLon) - 59) < 0.01, "a point 59 nm off is 59 nm off");
        Check(BattleSalvoRules.EntryHours(line, cLat, cLon, 120) == 0, "inside 120 nm of the battle at its first minute");
        double late = BattleSalvoRules.EntryHours(line, cLat, cLon, 40);
        Check(late > 0 && late < line.Hours, "a ring of 40 nm is reached some minutes in: " + (late * 60).ToString("0.0"));
        BattleSalvoRules.Along(line, late * line.Knots, out double gLat, out double gLon);
        Check(Math.Abs(BattleSalvoRules.DistanceNm(gLat, gLon, cLat, cLon) - 40) < 1.1, "and that is where the line crosses it");
        Check(BattleSalvoRules.EntryHours(line, cLat + 8, cLon, 120) == -1, "a battle 480 nm to the north never sees them");
        Check(BattleSalvoRules.EntryHours(new BattleSalvoRules.Line { Lat = 29, Lon = 123, AimLat = 29.9, AimLon = 121.7 }, cLat, cLon, 120) == -1, "missiles without a speed come nowhere");
        Check(BattleSalvoRules.Along(line, 1e6, out double eLat, out double eLon) && eLat == 29.9 && eLon == 121.7, "the line ends at the target");
        Check(Math.Abs(BattleSalvoRules.BearingDeg(line.Lat, line.Lon, line.AimLat, line.AimLon) - 288) < 2, "they flew west-north-west");

        Check(BattleSalvoRules.Shares(new[] { 24 }, 36).SequenceEqual(new[] { 24 }), "24 under a limit of 36 are all shown");
        Check(BattleSalvoRules.Shares(new[] { 24, 24, 8 }, 36).SequenceEqual(new[] { 24, 12, 0 }), "the limit is used up in the order they come");
        Check(BattleSalvoRules.Shares(new[] { 5 }, 0).SequenceEqual(new[] { 0 }), "no limit, none");

        var places = Enumerable.Range(0, 24).Select(k => { BattleSalvoRules.Place(k, out double r, out double b); return r.ToString("0.00") + "/" + b.ToString("0.0"); }).ToList();
        Check(places.Distinct().Count() == 24 && places[0] == "0.00/0.0" && places[6] == "0.00/0.5", "24 missiles, 24 places, rows of six: " + string.Join(" ", places.Take(7)));

        Check(BattleSalvoRules.Spent(false, 24, 5) == 5 && BattleSalvoRules.Spent(false, 24, 0) == 0, "passing through, the strike loses what was lost");
        Check(BattleSalvoRules.Spent(true, 24, 5) == 24 && BattleSalvoRules.Spent(true, 10, 0) == 10, "its target in the battle, all that entered are spent");
        Check(BattleSalvoRules.Spent(false, 3, 9) == 3, "never more than entered");

        Check(BattleSalvoRules.ByLine(line, 0, 0, 0.05) == BattleSalvoRules.Fate.Flying && BattleSalvoRules.ByLine(line, 0, 0, 0.2) == BattleSalvoRules.Fate.Reached, "by its line a missile is there after 11 minutes");
        Check(BattleSalvoRules.ByLine(line, 0, 1.5, line.Hours) == BattleSalvoRules.Fate.Flying, "the fourth row a little later");

        string a = BattleSalvoRules.Told("Eagle 7", "AGM-158B-2 (JASSM-ER)", "Ningbo Naval Base", false, 24, 24, 5, 0);
        Check(a == "Eagle 7's 24 AGM-158B-2 (JASSM-ER) flew through the battle: 5 lost on the way, 19 fly on to Ningbo Naval Base.", a);
        string b2 = BattleSalvoRules.Told("Eagle 7", "JASSM", "Ningbo Naval Base", false, 24, 24, 0, 0);
        Check(b2 == "Eagle 7's 24 JASSM flew through the battle untouched, on their way to Ningbo Naval Base.", b2);
        string c = BattleSalvoRules.Told("Eagle 7", "JASSM", "Ningbo Naval Base", true, 50, 36, 6, 28);
        Check(c == "Eagle 7's 36 of 50 JASSM flew through the battle: 6 lost on the way, 28 reached Ningbo Naval Base, 2 still on their way in when we left. The other 14 fly on.", c);
        string d = BattleSalvoRules.Told("Eagle 7", "JASSM", "Ningbo Naval Base", false, 4, 4, 4, 0);
        Check(d == "Eagle 7's 4 JASSM flew through the battle: 4 lost on the way, none left for Ningbo Naval Base.", d);
    }

    // The game's members the feature calls, read from the file (never loaded).
    static void Game(string path)
    {
        var module = Mono.Cecil.ModuleDefinition.ReadModule(path);
        Mono.Cecil.TypeDefinition Type(string name) => module.GetType("SeaPower." + name) ?? throw new Exception(Path.GetFileName(path) + " has no SeaPower." + name);
        bool Has(string type, string member)
        {
            for (var t = Type(type); t != null; t = t.BaseType?.Resolve())
                if (t.Fields.Any(f => f.Name == member && (f.IsPublic || f.IsAssembly)) || t.Properties.Any(p => p.Name == member) || t.Methods.Any(m => m.Name == member && m.IsPublic)) return true;
            return false;
        }
        string tag = Path.GetFileName(Path.GetDirectoryName(path)) + ": ";
        foreach (string need in new[] {
            "DevModeUtils.createAmmunitionObjectInstance", "Ammunition._ap", "AmmunitionParameters._type", "AmmunitionParameters._ballisticLoft",
            "WeaponBase.Container_Launch", "ObjectBase._velocityInKnots", "ObjectBase._velocityInUnity", "ObjectBase._velocityVecInUnity", "ObjectBase._geoPosition", "ObjectBase.IsDestroyed", "ObjectBase.UniqueID",
            "Taskforce._taskforceLandUnits", "Taskforce._taskforceVessels", "Taskforce._nameInMissionFile", "TaskforceManager._taskForces",
            "Globals._playerTaskforce", "Globals._enemyTaskforce", "Globals._currentCenterTile", "Globals._mainGameViewModel",
            "Utils.longLatToLocalV3", "Utils.worldPositionFromUnityToLongLat", "GameTime.missionElapsedTime", "GeoPosition.Latitude", "GeoPosition.Longitude" })
        {
            string[] p = need.Split('.');
            Check(Has(p[0], p[1]), tag + "the game has no " + need);
        }
        var make = Type("DevModeUtils").Methods.Single(m => m.Name == "createAmmunitionObjectInstance");
        Check(string.Join(",", make.Parameters.Select(p => p.ParameterType.Name)) == "Ammunition,Taskforce,String,ObjectBase" && make.IsStatic && make.ReturnType.Name == "GameObject", tag + "createAmmunitionObjectInstance(Ammunition, Taskforce, String, ObjectBase) : GameObject");
        var launch = Type("WeaponBase").Methods.Single(m => m.Name == "Container_Launch");
        Check(string.Join(",", launch.Parameters.Select(p => p.ParameterType.Name)) == "ObjectBase,Vector3,Vector3,WeaponSystem" && launch.IsVirtual, tag + "Container_Launch(ObjectBase, Vector3, Vector3, WeaponSystem)");
        Check(Type("Ammunition").Methods.Any(m => m.IsConstructor && string.Join(",", m.Parameters.Select(p => p.ParameterType.Name)) == "String,Int32,WeaponSystem"), tag + "new Ammunition(String, Int32, WeaponSystem)");
        Check(Type("GeoPosition").Methods.Any(m => m.IsConstructor && string.Join(",", m.Parameters.Select(p => p.ParameterType.Name)) == "Double,Double,Double"), tag + "new GeoPosition(Double, Double, Double)");
        var alert = module.GetType("SeapowerUI.ViewModels.MainGameViewModel")?.Methods.Where(m => m.Name == "RaiseAlert").Select(m => string.Join(",", m.Parameters.Select(p => p.ParameterType.Name))).ToList();
        Check(alert != null && alert.Contains("String"), tag + "MainGameViewModel.RaiseAlert(String): " + (alert == null ? "no such type" : string.Join(" | ", alert)));
        // The developer console's own use of the call, without a launcher: what this feature copies.
        var console = Type("DM").Methods.Single(m => m.Name == "SpawnWeapon");
        var calls = console.Body.Instructions.Where(i => i.Operand is Mono.Cecil.MethodReference).Select(i => ((Mono.Cecil.MethodReference)i.Operand).Name).ToList();
        Check(calls.Contains("createAmmunitionObjectInstance") && calls.Contains("Container_Launch"), tag + "the developer console still places weapons in flight this way");
        Console.WriteLine("  " + tag + "24 members and 5 calls of the game are as used" + (Has("WeaponBase", "_skipWeaponReportLaunch") ? "" : "; no _skipWeaponReportLaunch here (the launch is counted by the side)"));
    }

    static void Main(string[] args)
    {
        Rules();
        Console.WriteLine("  rules: " + checks + " checks");
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        foreach (string game in args.Skip(4)) Game(Path.GetFullPath(game));
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Type feature = R("BattleSalvos");
        Check((bool)Call(feature, "Bind", dcm), "every member of Dynamic Campaign Mod is as captured");
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null) { Console.WriteLine("BattleSalvosTests: " + checks + " checks passed (this Dynamic Campaign Mod has no war to run)"); return; }

        object units = new Units().GetTransparentProxy();
        object definition = Call(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        object sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
        Call(sim, "Open");
        object strikes = Get(sim, "Strikes");
        object target = Each(Get(Get(state, "Definition"), "bases")).First(b => (string)Call(state, "OwnerOf", Get(b, "id")) == "red" && Get(b, "kind").ToString() == "AirBase");
        string baseId = (string)Get(target, "id"), baseName = (string)Get(target, "name");
        object at = Call(state, "Position", target);
        double tLat = (double)Get(at, "Lat"), tLon = (double)Get(at, "Lon");
        Type point = T("Core.Geo.GeoPoint");
        object P(double la, double lo) => New(point, la, lo);
        IList Salvos() => (IList)Get(state, "Salvos");
        Salvos().Clear();
        int next = 9000;
        object Salvo(string side, int count, double bearing, double nm, string weapon = "usn_agm-158b-2", string name = "Eagle 7")
        {
            BattleSalvoRules.Offset(tLat, tLon, bearing, nm, out double la, out double lo);
            object s = New(T("Core.State.Salvo"));
            Set(s, "Id", next += 10); Set(s, "Name", name); Set(s, "SideId", side); Set(s, "Nation", "US"); Set(s, "Position", P(la, lo)); Set(s, "SpeedKnots", 595.0);
            Set(s, "Weapon", weapon); Set(s, "Count", count); Set(s, "BaseId", baseId); Set(s, "LaunchedAt", Get(state, "Now")); Set(s, "LaunchedFrom", P(la, lo));
            Set(s, "UnitIni", "usaf_mc-130j_rd"); Set(s, "Aircraft", 2); Set(s, "ByHisCommand", true);
            object leg = New(T("Core.State.RoutePoint")); Set(leg, "Point", at);
            ((IList)Get(s, "Route")).Add(leg);
            Salvos().Add(s);
            return s;
        }
        // A battle 59 nm from the base, as the owner's; with or without the base's own units in it.
        object Plan(bool baseIn, int id)
        {
            BattleSalvoRules.Offset(tLat, tLon, 75, 59, out double la, out double lo);
            object e = New(T("Core.State.Engagement"));
            Set(e, "Id", id); Set(e, "Point", P(la, lo)); Set(e, "PlayerSideId", "blue"); Set(e, "EnemySideId", "red");
            object plan = New(T("Core.State.BattlePlan")); Set(plan, "Engagement", e);
            if (baseIn)
                foreach (string kind in new[] { "Field", "Land" })
                {
                    object u = New(T("Core.State.BattleUnit"));
                    Set(u, "SideId", "red"); Set(u, "Kind", Enum.Parse(T("Core.State.BattleUnitKind"), kind)); Set(u, "Position", at); Set(u, "BaseId", baseId); Set(u, "UnitIni", "x");
                    ((IList)Get(plan, "Units")).Add(u);
                }
            return plan;
        }
        IList StrikesOf(object battle) => (IList)Get(battle, "Strikes");
        IList Shots(object strike) => (IList)Get(strike, "Shots");
        object lost = Enum.Parse(R("BattleSalvoRules").GetNestedType("Fate", All), "Lost"), reached = Enum.Parse(R("BattleSalvoRules").GetNestedType("Fate", All), "Reached"), flying = Enum.Parse(R("BattleSalvoRules").GetNestedType("Fate", All), "Flying");
        void Fates(object strike, int nLost, int nReached, int nEntered, double hours = 0.1)
        {
            int k = 0;
            foreach (object shot in Shots(strike))
            {
                bool entered = k < nEntered;
                Set(shot, "Entered", entered);
                Set(shot, "Fate", k < nLost ? lost : k < nLost + nReached ? reached : flying);
                Set(shot, "FateHours", k < nLost + nReached ? hours : -1.0);
                k++;
            }
        }
        int Messages() => ((ICollection)Get(state, "Messages")).Count;
        string LastMessage() => (string)Get(Each(Get(state, "Messages")).Last(), "Text");

        // 3a. What a battle takes in.
        object own = Salvo("blue", 24, 108, 110);
        object far = Salvo("blue", 12, 0, 900, name: "Hawk 7");          // from the north, far from the battle for the first hour
        object theirs = Salvo("red", 8, 100, 150, "plaaf_cj-20", "Raid 3"); // the enemy's, aimed at the same point for the test's sake
        object elsewhere = Salvo("blue", 6, 0, 100, name: "Cobra 1");
        BattleSalvoRules.Offset(tLat, tLon, 0, 700, out double oLat, out double oLon);
        Set(Each(Get(elsewhere, "Route")).Single(), "Point", P(oLat, oLon)); // flying away from the battle, to a point 700 nm north
        BattleSalvoRules.Offset(tLat, tLon, 0, 400, out oLat, out oLon);
        Set(elsewhere, "Position", P(oLat, oLon));

        object battle = Call(feature, "Open", Plan(false, 41), sim);
        var taken = StrikesOf(battle).Cast<object>().ToList();
        Check(taken.Count == 3 && taken.Select(s => Get(s, "Salvo")).SequenceEqual(new[] { own, theirs, far }), "three strikes cross the battle, in the order they come: " + string.Join(", ", taken.Select(s => Get(s, "Name"))));
        Check(Shots(taken[0]).Count == 24 && (double)Get(taken[0], "EntryHours") == 0, "all 24 of the player's are in it from the first minute");
        Check((bool)Get(taken[0], "Ours") && !(bool)Get(taken[0], "Allied") && !(bool)Get(taken[1], "Ours"), "whose they are");
        Check((string)Get(taken[0], "WeaponName") == "AGM-158B-2 (JASSM-ER)" && (string)Get(taken[0], "Target") == baseName && (double)Get(taken[0], "AltitudeFt") == 500, "weapon, target and height from the campaign: " + Get(taken[0], "Target"));
        Check(Shots(taken[1]).Count == 8 && Shots(taken[2]).Count == 4, "the limit of 36 is used up in that order: " + Shots(taken[1]).Count + ", " + Shots(taken[2]).Count);
        Check((double)Get(taken[2], "EntryHours") > 1, "the strike from 900 nm comes in after more than an hour");
        Check(((IList)Get(taken[0], "TargetSpots")).Count == 0, "its target is not in this battle");
        Check(((IList)Get(StrikesOf(Call(feature, "Open", Plan(true, 42), sim))[0], "TargetSpots")).Count == 2, "and is in one that has the base's units");

        feature.GetField("Limit", All).SetValue(null, 10);
        Check(StrikesOf(Call(feature, "Open", Plan(false, 43), sim)).Cast<object>().Select(s => Shots(s).Count).SequenceEqual(new[] { 10 }), "a limit of 10 puts 10 in and leaves the other strikes whole");
        feature.GetField("Limit", All).SetValue(null, 36);
        feature.GetField("RadiusNm", All).SetValue(null, 20.0);
        Check(StrikesOf(Call(feature, "Open", Plan(false, 44), sim)).Count == 0, "with a ring of 20 nm none of these lines touches the battle");
        feature.GetField("RadiusNm", All).SetValue(null, 120.0);

        // 3b. The strike on the campaign map after a battle it passed through.
        int before = Messages();
        Fates(taken[0], 5, 0, 24); Fates(taken[1], 0, 0, 8); Fates(taken[2], 0, 0, 0);
        Call(feature, "Settle", battle, state);
        Check((int)Get(own, "Count") == 19 && Salvos().Contains(own), "5 of 24 lost in the battle: 19 fly on");
        Check((int)Get(theirs, "Count") == 8 && (int)Get(far, "Count") == 12 && (int)Get(elsewhere, "Count") == 6, "the others are as they were");
        Check(Messages() == before + 2 && Each(Get(state, "Messages")).Any(m => (string)Get(m, "Text") == "Eagle 7's 24 AGM-158B-2 (JASSM-ER) flew through the battle: 5 lost on the way, 19 fly on to " + baseName + "."), "each side is told of its own: " + LastMessage());

        // A battle loaded again from a save 3 minutes in: what came later did not happen.
        Fates(taken[0], 5, 0, 24, 0.1);
        Set(Shots(taken[0])[0], "FateHours", 0.02);
        Call(feature, "Rewind", battle, 0.05);
        Check(Shots(taken[0]).Cast<object>().Count(s => Get(s, "Fate").Equals(lost)) == 1 && Shots(taken[0]).Cast<object>().Count(s => (bool)Get(s, "Entered")) == 1, "only the loss before that minute stands; the rest are placed again by their line");

        // 3c. Its target in the battle: all that entered are spent, and DCM settles only the rest.
        Set(own, "Count", 50);
        object second = Call(feature, "Open", Plan(true, 45), sim);
        object mine = StrikesOf(second)[0];
        Check(Get(mine, "Salvo") == own && Shots(mine).Count == 36, "50 for a base in the battle: 36 are put in");
        Set(mine, "TargetInBattle", true);
        Fates(mine, 6, 28, 36);
        Call(feature, "Settle", second, state);
        Check((int)Get(own, "Count") == 14 && Salvos().Contains(own), "36 spent in the battle, 14 left on the campaign map");
        Check(LastMessage().StartsWith("Eagle 7's 36 of 50 AGM-158B-2 (JASSM-ER) flew through the battle: 6 lost on the way, 28 reached " + baseName + ", 2 still on their way in when we left. The other 14 fly on."), LastMessage());

        // DCM's own arrival then settles 14, not 50.
        object arrival = Call(strikes, "Arrive", own);
        Check(!Salvos().Contains(own), "the rest arrives by Dynamic Campaign Mod's own rules");
        Check(Each(Get(state, "Messages")).Any(m => ((string)Get(m, "Text")).Contains(" of 14 missiles shot down")), "and it counts 14 missiles: " + arrival);

        // All of a strike spent: it is off the campaign map, and nothing arrives.
        object third = Call(feature, "Open", Plan(true, 46), sim);
        object red = StrikesOf(third).Cast<object>().Single(s => Get(s, "Salvo") == theirs);
        Set(red, "TargetInBattle", true);
        Fates(red, 8, 0, 8);
        foreach (object s in StrikesOf(third)) if (s != red) Fates(s, 0, 0, 0);
        Call(feature, "Settle", third, state);
        Check(!Salvos().Contains(theirs), "8 of 8 lost: the strike is gone from the campaign map");

        // 3d. The hook on DCM's way out of a battle, and a battle that is not ours.
        Call(feature, "Install");
        Check((bool)Get(feature, "installed") && !(bool)Get(feature, "stopped"), "the hook on BattleExit.Leave goes in");
        object fourth = Call(feature, "Open", Plan(false, 47), sim);
        Fates(StrikesOf(fourth)[0], 2, 0, 4);
        Set(feature, "battle", fourth);
        Call(feature, "BeforeLeave", sim, Plan(false, 48));
        Check((int)Get(far, "Count") == 12 && Get(feature, "battle") == null, "another battle's result changes nothing");
        Set(feature, "battle", fourth);
        Call(feature, "BeforeLeave", sim, Get(fourth, "Plan"));
        Check((int)Get(far, "Count") == 10, "this battle's does: 2 of Hawk 7's 12 lost");
        Check(!(bool)Get(feature, "stopped"), "nothing stopped itself");
        Console.WriteLine("BattleSalvosTests: " + checks + " checks passed");
    }
}
