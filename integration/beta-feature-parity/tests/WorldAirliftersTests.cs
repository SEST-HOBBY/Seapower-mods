using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// The aircraft of GCO's airlift on the real DynamicCampaignMod.dll, without
// Unity (an all-sea map and a stand-in unit list): a campaign begun with one type
// per nation is re-equipped once and not while its aircraft are up, a new one has
// each nation's types, what they carry, the smallest load, a bought flight, a mod
// that is missing, the ships of a division, and a campaign that is not GCO's.
// Usage: WorldAirliftersTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldAirliftersTests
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

    static readonly Dictionary<string, object> made = new Dictionary<string, object>();
    sealed class Units : RealProxy
    {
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
                        Set(value, "IniName", unit); Set(value, "TypeAbbr", "DDG"); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true);
                        ((Dictionary<string, int>)Get(value, "Ammo"))["gun"] = 100;
                        break;
                    case "Aircraft":
                        value = New("Core.Data.AircraftSpec");
                        Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0);
                        object fit = New("Core.Data.LoadoutSpec"); Set(fit, "Name", "Default");
                        Set(fit, "FuelKg", unit == "usaf_c-17a" ? 107600.0 : unit.StartsWith("civ_b747") ? 173000.0 : 27808.0);
                        ((IList)Get(value, "Loadouts")).Add(fit);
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
    static object Create(object definition, string side)
    {
        object options = New("Core.State.StartOptions");
        Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        return T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
    }
    // As a new campaign and as a loaded one.
    static object Open(object state) => T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
    static string Owner(object state, string at) => (string)Call(state, "OwnerOf", at);
    static Dictionary<string, object> Fleets(object state, string side) => Each(state, "Squadrons").Where(s => Get(s, "AirliftOf") != null && (string)Get(s, "SideId") == side).ToDictionary(s => (string)Get(s, "AirliftOf"));
    static string Types(object fleet) => string.Join(" + ", Each(fleet, "Airframes").GroupBy(a => (string)Get(a, "UnitIni")).Select(g => g.Count() + " " + g.Key));
    static string Ids(object fleet) => string.Join(",", Each(fleet, "Airframes").Select(a => Get(a, "Id")));
    static double Fuel(object state, string stock, string at) => (double)Get(Call(state, stock, at), "JetFuelT");

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var runtime = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        Type airfields = runtime.GetType("Sest.RuntimeFixes.WorldLift", true), aircraft = runtime.GetType("Sest.RuntimeFixes.WorldAirlifters", true), list = runtime.GetType("Sest.RuntimeFixes.AirliftTypes", true), sealift = runtime.GetType("Sest.RuntimeFixes.WorldSealift", true);
        bool Stopped() => (bool)airfields.GetField("stopped", All).GetValue(null) || (bool)aircraft.GetField("stopped", All).GetValue(null) || (bool)sealift.GetField("stopped", All).GetValue(null);
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        object Load() => T("Core.Data.CampaignDefinition").GetMethods(All).Single(m => m.Name == "Load" && m.GetParameters().Length == 1).Invoke(null, new object[] { Path.GetFullPath(args[3]) });
        object definition = Load(), bounds = Get(definition, "bounds");
        object map = T("Core.Geo.Heightmap").GetMethod("Made", All).Invoke(null, new object[] { bounds, (Func<double, double, short>)((la, lo) => -2000) });
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
        units = new Units().GetTransparentProxy();
        var fleets = (IReadOnlyDictionary<string, string[]>)list.GetProperty("All", All).GetValue(null, null);
        var payload = T("Core.Sim.Airlift").GetMethod("PayloadT", All);
        double Payload(string unit) => (double)payload.Invoke(null, new object[] { unit });
        bool Transport(object of, string unit) => (bool)T("Core.Sim.Airlift").GetMethod("IsTransport", All).Invoke(null, new[] { of, unit });
        object Spec(string unit) => units.GetType().GetMethod("Aircraft") is MethodInfo m ? m.Invoke(units, new object[] { unit }) : T("Core.Data.IUnitCatalog").GetMethod("Aircraft").Invoke(units, new object[] { unit });

        airfields.GetMethod("Install", All).Invoke(null, new object[] { dcm });

        // Begun under 1.2.25: KC-130Ts for nearly everybody, no flag on the squadron.
        var named = (Dictionary<string, string>)Get(Get(definition, "convoys"), "airlifts");
        var today = new Dictionary<string, string>(named);
        foreach (string n in named.Keys.ToList()) if (named[n] == "usaf_c-17a") named[n] = n == "UK" ? "uk_a400m_airdroop-para" : "usmc_kc-130t";
        object old = Create(definition, "blue");
        Open(old);
        foreach (var pair in today) named[pair.Key] = pair.Value;
        var was = Fleets(old, "blue");
        Check(was.Count > 30 && was.Values.All(f => Each(f, "Airframes").Select(a => Get(a, "UnitIni")).Distinct().Count() == 1 && Get(f, "Nation") == null), "before: one type each, no flag");
        // An air station of eight aircraft, and a harbour with four.
        const string rota = "med_sigonella_nas_sigonella"; string away = was.Keys.First(k => (string)Get(Call(old, "Base", k), "nation") == "US" && Types(was[k]) == "4 usmc_kc-130t");
        Check(Types(was[rota]) == "8 usmc_kc-130t", "the US flew KC-130Ts: " + Types(was[rota]));
        var counts = was.ToDictionary(p => p.Key, p => Each(p.Value, "Airframes").Count());
        // One of the first's is lost, and one squadron has aircraft up.
        ((IList)Get(was[rota], "Airframes")).RemoveAt(0); counts[rota]--;
        object up = New("Core.State.Flight"); Set(up, "SquadronId", Get(was[away], "Id")); Set(up, "SideId", "blue"); ((IList)Get(old, "Flights")).Add(up);
        string at = (string)Get(was[rota], "BaseId");
        double target = Fuel(old, "TargetOf", at), stock = Fuel(old, "StockOf", at), all = Each(definition, "bases").Where(b => Owner(old, Id(b)) == "blue").Sum(b => Fuel(old, "TargetOf", Id(b)));

        aircraft.GetMethod("Install", All).Invoke(null, new object[] { dcm });
        object Shown(object state, string depot) => Fleets(state, "blue")[depot];
        Open(old);
        Check(!Stopped(), "no fault on the way");
        foreach (var f in Fleets(old, "blue").OrderBy(f => f.Key)) Console.WriteLine("  " + f.Key + " (" + Get(f.Value, "Nation") + "): " + Types(f.Value));
        Check(Types(Shown(old, rota)) == "3 usaf_c-17a + 2 civ_b747_8f_atlas_air + 2 civ_b777_300ersf_kalitta", "seven KC-130Ts became C-17As and civil freighters: " + Types(Shown(old, rota)));
        Check(Types(Shown(old, away)) == "4 usmc_kc-130t" && Get(Shown(old, away), "Nation") == null, "a squadron with aircraft in the air waits");
        Check(Fleets(old, "blue").All(f => Each(f.Value, "Airframes").Count() == counts[f.Key]), "nobody gained or lost an aircraft");
        double grown = Fuel(old, "TargetOf", at) - target;
        Check(grown > 0 && Math.Abs(Fuel(old, "StockOf", at) - stock - grown) < 1, "the field holds the fuel the larger aircraft need: " + grown + " t more");
        Console.WriteLine("  aviation fuel the side keeps: " + all.ToString("0") + " t, now " + Each(definition, "bases").Where(b => Owner(old, Id(b)) == "blue").Sum(b => Fuel(old, "TargetOf", Id(b))).ToString("0") + " t");
        ((IList)Get(old, "Flights")).Remove(up);
        string same = Ids(Shown(old, rota));
        Open(old);
        Check(Ids(Shown(old, rota)) == same && Types(Shown(old, away)) == "2 usaf_c-17a + 2 civ_b747_8f_atlas_air", "once, and the one that waited follows at the next load");
        // The flag is in the save.
        var save = T("Core.State.CampaignSave");
        object header = Activator.CreateInstance(save.GetMethod("Write", All).GetParameters()[1].ParameterType, true);
        Set(header, "CampaignId", Id(definition));
        var read = new object[] { save.GetMethod("Write", All).Invoke(null, new[] { old, header }), definition, null, null };
        object again = save.GetMethod("Read", All).Invoke(null, read);
        Check(again != null, "the campaign can be saved and read: " + read[3]);
        Open(again);
        Check(Ids(Shown(again, rota)) == same && (string)Get(Shown(again, rota), "Nation") == "US", "saved and loaded, they stay");

        // What they carry, and what they are called.
        Check(Payload("usaf_c-17a") == 58 && Payload("civ_b747_8f_atlas_air") == 100 && Payload("civ_b777_300ersf_kalitta") == 76 && Payload("usmc_kc-130t") == 15 && Payload("usaf_c-141b") == 30, "each its own load");
        Check((string)Get(Spec("civ_b747_8f_atlas_air"), "DisplayName") == "747-8F (Atlas Air)", "the freighter has its type's name");
        Check(fleets.Values.SelectMany(f => f).All(u => Transport(definition, u)) && !Transport(definition, "usaf_c-17a_rd"), "all are transports, the missile carrier is not");

        foreach (string side in new[] { "blue", "red" })
        {
            object state = Create(definition, side), sim = Open(state), airlift = Get(sim, "Airlift");
            var mine = Fleets(state, side);
            foreach (var f in mine)
            {
                string nation = (string)Get(Call(state, "Base", f.Key), "nation"), types = Types(f.Value);
                var want = fleets[nation];
                Check((string)Get(f.Value, "Nation") == nation, f.Key + " flies " + nation + "'s flag");
                int n = (int)Call(airlift, "Wanted", Call(state, "Base", f.Key));
                // Pairs in the order of the list, and round again.
                Check(n % 2 == 0 && types == string.Join(" + ", want.Select((u, i) => new { u, k = 2 * Enumerable.Range(0, n / 2).Count(p => p % want.Length == i) }).Where(x => x.k > 0).Select(x => x.k + " " + x.u)), f.Key + ": " + types);
                if (side == "red") Console.WriteLine("  " + f.Key + " (" + nation + "): " + types);
            }
            Call(airlift, "Update");
            Check(Fleets(state, side).Count == mine.Count, "DCM's own update leaves them");
            // Bought: first a pair of the type the depot has fewest of.
            string depot = side == "blue" ? rota : mine.Keys.First(k => (string)Get(Call(state, "Base", k), "nation") == "China");
            object port = Call(state, "Base", depot), home = Call(state, "Base", (string)Get(mine[depot], "BaseId"));
            string first = fleets[side == "blue" ? "US" : "China"][0], second = fleets[side == "blue" ? "US" : "China"][1];
            int half = Each(mine[depot], "Airframes").Count() / 2;
            ((IList)Get(mine[depot], "Airframes")).Remove(Each(mine[depot], "Airframes").Last());
            ((IDictionary)Get(state, "Points"))[side] = 100;
            string bought = side == "blue" ? "3 " + first + " + 4 " + second + " + 4 civ_b777_300ersf_kalitta" : (half + 2) + " " + first + " + " + (half + 1) + " " + second;
            Check(Call(airlift, "BuyAt", side, port) == null && Types(mine[depot]) == bought, "a flight bought at " + depot + ": " + Types(mine[depot]));

            // Nine tonnes are worth one aircraft, whatever it could carry; six are not.
            object to = Each(definition, "bases").Where(b => Get(b, "kind").ToString() == "AirBase" && Owner(state, Id(b)) == side && !(bool)Call(state, "IsDepot", b) && mine.Values.All(f => (string)Get(f, "BaseId") != Id(b)) && Get(b, "port") == null)
                .OrderBy(b => Nm(b, home)).First();
            var request = airlift.GetType().GetMethods(All).Single(m => m.Name == "Request");
            string Order(double tonnes)
            {
                // The field lacks that much aviation fuel and nothing else; every depot has plenty.
                ((IDictionary)Get(state, "Garrisons"))[Id(to)] = 1e6;
                Set(Call(state, "StockOf", Id(to)), "JetFuelT", Fuel(state, "TargetOf", Id(to)) - tonnes);
                foreach (string b in mine.Values.Select(f => (string)Get(f, "BaseId")).Concat(mine.Keys).Distinct()) Set(Call(state, "StockOf", b), "JetFuelT", 1e6);
                return (string)request.Invoke(airlift, new object[] { side, to, null });
            }
            string no = Order(6), yes = Order(9);
            object load = Each(state, "PendingFlights").Select(p => Get(p, "Airlift")).SingleOrDefault(l => l != null);
            object sent = Each(state, "PendingFlights").SingleOrDefault(p => Get(p, "Airlift") != null);
            Console.WriteLine("  " + side + ": six tonnes to " + Id(to) + ": " + no + "; nine: " + (yes ?? "ordered") + (load == null ? "" : ", " + Get(load, "Airframes") + " " + Get(sent, "UnitIni")));
            Check(no != null && no.StartsWith("Too little") && yes == null && load != null && (int)Get(load, "Airframes") == 1, "nine tonnes go in one aircraft, six wait: " + yes);
        }

        // A division's convoy, and a supply convoy after it.
        var ships = (IReadOnlyDictionary<string, string[]>)sealift.GetProperty("All", All).GetValue(null, null);
        sealift.GetMethod("Install", All).Invoke(null, new object[] { dcm });
        foreach (var way in new[] { ("blue", "usa_norfolk_naval_station_norfolk", "home_fra_toulon", "US"), ("blue", "home_ita_taranto", "home_fra_toulon", ""), ("red", "home_chn_zhanjiang", "chn_hainan_yulin_naval_base", "China") })
        {
            object state = Create(definition, way.Item1), sim = Open(state), supply = Get(sim, "Supply");
            object convoy = Call(supply, "SailTroops", way.Item1, Call(state, "Base", way.Item2), Call(state, "Base", way.Item3), "voyage:1");
            int escort = (int)Get(Get(convoy, "Convoy"), "EscortId");
            var aboard = Each(convoy, "Ships").Where(h => (int)Get(h, "Id") != escort).Select(h => (string)Get(h, "UnitIni")).ToList();
            Console.WriteLine("  a division from " + way.Item2 + ": " + string.Join(", ", aboard));
            Check(aboard.Count == 4 && aboard.Select((u, i) => u == ships[way.Item4][i % ships[way.Item4].Length]).All(b => b), "roll-on ships of " + way.Item2);
            Call(supply, "AddMerchant", convoy, null);
            Check(((Dictionary<string, List<string>>)Get(Get(definition, "convoys"), "merchants"))[(string)Get(convoy, "Nation")].Contains((string)Get(Each(convoy, "Ships").Last(), "UnitIni")), "any other convoy keeps its merchants");
        }

        // A mod that is not there has no aircraft to fly.
        object gone = Spec("civ_b747_8f_atlas_air"), other = Spec("civ_b777_300ersf_kalitta"); Set(gone, "CruiseRangeNm", 0.0); Set(other, "CruiseRangeNm", 0.0);
        object without = Create(definition, "blue"); Open(without);
        Check(Types(Shown(without, rota)) == "8 usaf_c-17a", "without the airliners' mod the US flies C-17As only: " + Types(Shown(without, rota)));
        object c17 = Spec("usaf_c-17a"); Set(c17, "CruiseRangeNm", 0.0);
        without = Create(definition, "blue"); Open(without);
        Check(Types(Shown(without, rota)) == "8 usaf_c-17a" && Get(Shown(without, rota), "Nation") == null, "with none of them the campaign file's choice stands");
        Set(gone, "CruiseRangeNm", 4000.0); Set(other, "CruiseRangeNm", 4000.0); Set(c17, "CruiseRangeNm", 4000.0);

        // Another campaign keeps DCM's rules.
        object foreign = Load(); Set(foreign, "id", "someone.elses");
        object theirs = Create(foreign, "blue"); Open(theirs);
        Check(Fleets(theirs, "blue").Values.All(f => Each(f, "Airframes").Select(a => Get(a, "UnitIni")).Distinct().Count() == 1), "a campaign that is not GCO has one type per nation");
        Check(Payload("usaf_c-17a") == 15 && !Transport(foreign, "civ_b747_8f_atlas_air"), "and DCM's loads");
        Check(!Stopped(), "no fault on the way");
        Console.WriteLine("World airlifters: " + checks + " checks passed");
    }
    static double Nm(object a, object b)
    {
        double R(object x, string f) => (double)Get(x, f) * Math.PI / 180;
        double h = Math.Pow(Math.Sin((R(b, "lat") - R(a, "lat")) / 2), 2) + Math.Cos(R(a, "lat")) * Math.Cos(R(b, "lat")) * Math.Pow(Math.Sin((R(b, "lon") - R(a, "lon")) / 2), 2);
        return 2 * 3440.065 * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }
}
