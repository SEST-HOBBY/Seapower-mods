using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// Stealth aircraft in the strikes DCM settles on the campaign map
// (StealthStrikes.cs) and the words of their reports (StrikeWording.cs), on the
// real DynamicCampaignMod.dll:
// 1. the chance a shot against aircraft of several radar sizes, before and
//    after the hooks; an infrared SAM does not care.
// 2. DCM's own campaign (an all-sea map, as in PalletStrikesTests.cs): pairs of
//    bombers at their firing point within reach of a base's SAM sites, with the
//    same dice before and after, and the losses DCM expects when it plans.
// 3. the report and the message in the words the player reads.
// No Unity, nothing drawn, no battle fought.
// Usage: StealthStrikesTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class StealthStrikesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static object Get(object value, string name) => value.GetType().GetField(name, All) is FieldInfo f ? f.GetValue(value) : value.GetType().GetProperty(name, All).GetValue(value, null);
    static void Set(object value, string name, object to) => value.GetType().GetField(name, All).SetValue(value, to);
    static object New(Type t) => Activator.CreateInstance(t, true);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType : p.ParameterType.IsInstanceOfType(a)).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();

    const string Missile = "test_standoff", Bomber = "test_bomber", Stealth = "test_stealth";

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
                        value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit);
                        if (unit == Missile) { Set(value, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile")); Set(value, "Land", true); Set(value, "RangeNm", 33.0); Set(value, "SpeedKnots", 500.0); Set(value, "Power", 400.0); }
                        break;
                    case "Ship": value = New(T("Core.Data.ShipSpec")); Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true); break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "RcsM2", unit == Stealth ? 0.001 : 10.0); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "AmmoCategory": value = Enum.Parse(T("Core.Data.AmmoCategory"), unit == Missile ? "Missile" : "Other"); break;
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

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Type strikesType = T("Core.Sim.BaseStrikes");
        var pk = strikesType.GetMethod("PkAtAircraft", All);

        // 1. The chance a shot, by radar size and seeker.
        double Chance(double m2, int seeker = 2, bool known = true)
        {
            object sam = New(pk.GetParameters()[0].ParameterType), raider = New(T("Core.Data.AircraftSpec"));
            if (known) { object spec = New(T("Core.Data.WeaponSpec")); Set(spec, "GuidanceType", seeker); Set(sam, "Spec", spec); }
            Set(raider, "RcsM2", m2);
            return (double)pk.Invoke(null, new[] { sam, null, raider, null, (object)20000.0 });
        }
        double plain = Chance(10);
        Check(plain > 0 && Chance(0.001) == plain && Chance(0.0001) == plain, "DCM alone: a B-2 is hit like any jet, " + plain);

        // 2. The campaign.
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
        object target = Each(Get(Get(state, "Definition"), "bases")).Where(b => (string)Call(state, "OwnerOf", Get(b, "id")) == "red" && Get(b, "kind").ToString() == "AirBase")
            .OrderByDescending(b => (int)Call(strikes, "SamsOver", b)).First();
        object at = Call(state, "Position", target);
        object Off(double nm) => T("Core.Geo.GeoPoint").GetMethod("Offset", All).Invoke(null, new[] { at, 270.0, nm });
        Console.WriteLine("  " + Get(target, "name") + ", " + Call(strikes, "SamsOver", target) + " SAM sites over it");
        double Expected(string unit) => (double)strikesType.GetMethod("ExpectedLosses", All).Invoke(strikes, new[] { target, Off(400), unit, null, (object)2, null });
        int next = 0;
        // n pairs at the firing point, 30 nm off; the same ids give the same dice.
        int Lost(string unit, int n, List<string> texts = null)
        {
            next = 0;
            int lost = 0;
            for (int k = 0; k < n; k++)
            {
                object flight = New(T("Core.State.Flight"));
                int id = 90000 + (next += 10);
                Set(flight, "Id", id); Set(flight, "Name", "Tiger 2"); Set(flight, "SideId", "blue"); Set(flight, "Nation", "USA"); Set(flight, "UnitIni", unit);
                Set(flight, "Position", Off(30)); Set(flight, "SpeedKnots", 450.0); Set(flight, "FuelNm", 4000.0); Set(flight, "MaxFuelNm", 5000.0);
                for (int i = 1; i <= 2; i++) { object a = New(T("Core.State.Airframe")); Set(a, "Id", id + i); Set(a, "UnitIni", unit); ((IList)Get(flight, "Airframes")).Add(a); }
                ((Dictionary<string, int>)Get(flight, "Weapons"))[Missile] = 4;
                ((IList)Get(state, "Flights")).Add(flight);
                string said = (string)strikesType.GetMethod("ReleaseAt", All).Invoke(strikes, new[] { flight, at, Get(target, "name"), Get(target, "id"), 0 });
                lost += 2 - ((IList)Get(flight, "Airframes")).Count;
                if (((IList)Get(flight, "Airframes")).Count == 0) texts?.Add(said);
                ((IList)Get(state, "Flights")).Remove(flight);
            }
            return lost;
        }
        const int pairs = 60;
        var old = new List<string>();
        double planned = Expected(Bomber);
        int before = Lost(Bomber, pairs, old), beforeStealth = Lost(Stealth, pairs);
        Check(before > 20 && beforeStealth == before && Expected(Stealth) == planned && planned > 0, "DCM alone: " + before + " and " + beforeStealth + " of 120 lost");
        Check(old.Count > 0 && old.All(t => t.Contains("before they launched")), "DCM's words: " + old.FirstOrDefault());

        // The hooks.
        object hook = R("StealthStrikes"), words = R("StrikeWording");
        Check((bool)Call(hook, "Bind", dcm) && (bool)Call(words, "Bind", dcm), "every member is found");
        Call(hook, "Install"); Call(words, "Install");
        Check((int)((Type)words).GetField("Changed", All).GetValue(null) == 4, "four texts reworded: " + ((Type)words).GetField("Changed", All).GetValue(null));
        foreach (double m2 in new[] { 1.0, 5, 10, 350, 0 }) Check(Chance(m2) == plain, m2 + " m2 is as before");
        foreach (var e in new[] { (0.1, 0.5623), (0.01, 0.3162), (0.001, 0.1778), (0.0001, 0.1), (0.00001, 0.1) })
            Check(Math.Abs(Chance(e.Item1) / plain - e.Item2) < 0.001, e.Item1 + " m2 keeps " + Chance(e.Item1) / plain);
        Check(Chance(0.001, seeker: 1) == plain, "an infrared SAM sees a stealth aircraft as any other");
        Check(Math.Abs(Chance(0.001, known: false) / Chance(10, known: false) - 0.1778) < 0.001, "a site DCM rates by hand too");

        var now = new List<string>();
        int after = Lost(Bomber, pairs, now), afterStealth = Lost(Stealth, pairs);
        Console.WriteLine("  lost of 120: ordinary " + before + " > " + after + ", stealth " + beforeStealth + " > " + afterStealth + "; expected of two: " + planned.ToString("0.00") + ", stealth " + Expected(Stealth).ToString("0.00"));
        Check(after == before && Expected(Bomber) == planned, "ordinary aircraft are lost as before");
        Check(afterStealth < before / 2 && Expected(Stealth) < planned / 2 && Expected(Stealth) > 0, "stealth aircraft are lost less than half as often, and the plan says so");

        // 3. The words.
        Console.WriteLine("  " + now[0]);
        Check(now.All(t => t.Contains("shot down by its SAM sites before they could fire their missiles (2 " + Bomber + "); no missile was fired.")), "the report: " + now[0]);
        var told = Each(Get(state, "Messages")).Select(m => Get(m, "Short") as string).Where(s => s != null && s.Contains("shot down before")).ToList();
        Console.WriteLine("  " + told.Last());
        Check(told.Last().EndsWith("shot down before firing any missiles."), "the short message: " + told.Last());
        object report = Each(Get(state, "Reports")).Last(r => Get(r, "StrikeFacts") is object f && (bool)Get(f, "BeforeLaunch"));
        var lines = Each(T("Core.Sim.StrikePaper").GetMethod("Key", All).Invoke(null, new[] { report, null, null })).SelectMany(e => e.GetType().GetFields(All).Where(f => f.FieldType == typeof(string)).Select(f => f.GetValue(e) as string)
            .Concat(e.GetType().GetProperties(All).Where(p => p.PropertyType == typeof(string)).Select(p => p.GetValue(e, null) as string))).Where(s => s != null).ToList();
        Check(lines.Any(s => s.Contains("before they could fire their missiles")) && !lines.Any(s => s.Contains("before they launched")), "the line beside the chart: " + string.Join(" / ", lines));
        Check(!(bool)((Type)hook).GetField("stopped", All).GetValue(null), "nothing stopped itself");
        // A DCM that counts the radar size itself one day: with the hook in place it looks like one.
        Check(!(bool)Call(hook, "Bind", dcm), "it stands aside where the chance already changes with the radar size");
        Console.WriteLine("StealthStrikesTests: " + checks + " checks passed");
    }
}
