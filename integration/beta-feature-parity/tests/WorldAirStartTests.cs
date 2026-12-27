using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's air base starts on the real DynamicCampaignMod.dll: a Career begun at a
// field through DCM's own GameStart.Apply, without Unity (an all-sea map and a
// stand-in unit list, so routes and prices are not the game's). A start must
// give the player the field with the squadrons picked, and its written first
// order. DCM counts only fixed-wing MPA or ASW aircraft for a lane cover order:
// that is why Germany has a Poseidon of its own (world-sandbox/own_aircraft.py).
// Usage: WorldAirStartTests <flat refs> <DynamicCampaignMod.dll> <campaign.json>
static class WorldAirStartTests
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

    // The patrol aircraft and helicopters the test flies; any other unit is a ship or a plain aircraft.
    static readonly Dictionary<string, string> Roles = new Dictionary<string, string>
    {
        ["ger_p-8a"] = "MPA,ASW", ["usn_p8_2027"] = "MPA,ASW", ["jmsdf_ps-1"] = "MPA,ASW", ["raaf_p8"] = "MPA,ASW", ["wp_il-38N"] = "MPA,ASW", ["plan_y-9fq"] = "MPA,ASW", ["de_nh90"] = "ASW"
    };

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
                    case "Aircraft":
                        value = New("Core.Data.AircraftSpec");
                        Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "CruiseRangeNm", 4000.0); Set(value, "Helicopter", unit == "de_nh90");
                        object fit = New("Core.Data.LoadoutSpec"); Set(fit, "Name", "Default"); ((IList)Get(value, "Loadouts")).Add(fit);
                        if (Roles.TryGetValue(unit, out string roles)) ((List<string>)Get(value, "Roles")).AddRange(roles.Split(','));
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

    // Begins the Career and returns the state; the refusal, if any, in why.
    static object Begin(object definition, string start, string nation, string side, out string why, params string[] squadrons)
    {
        object options = New("Core.State.StartOptions"), pick = Activator.CreateInstance(T("Core.Sim.CareerStarts").GetNestedType("Pick", All), true);
        ((List<string>)Get(pick, "Squadrons")).AddRange(squadrons);
        Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career"));
        Set(options, "CareerStartId", start); Set(options, "CareerNation", nation); Set(options, "CareerPick", pick);
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        object sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        why = (string)T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options });
        return state;
    }
    static object Order(object state) => ((IEnumerable)Get(state, "AdmiraltyOrders")).Cast<object>().FirstOrDefault(o => Get(o, "Kind").ToString() == "CoverLane");

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        object definition = T("Core.Data.CampaignDefinition").GetMethods(All).Single(m => m.Name == "Load" && m.GetParameters().Length == 1).Invoke(null, new object[] { Path.GetFullPath(args[2]) });
        object bounds = Get(definition, "bounds");
        object map = T("Core.Geo.Heightmap").GetMethod("Made", All).Invoke(null, new object[] { bounds, (Func<double, double, short>)((la, lo) => -2000) });
        nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, bounds });
        units = new Units().GetTransparentProxy();

        object state = Begin(definition, "gco_de_nordholz", "Germany", "blue", out string why, "ger_p-8a", "ger_p-8a", "de_nh90");
        Check(why == null, "the Nordholz start begins: " + why);
        var mine = ((IEnumerable)Get(state, "Squadrons")).Cast<object>().Where(q => (string)Get(q, "BaseId") == "ops_deu_nordholz").ToList();
        Check(mine.Count > 0 && mine.All(q => (string)Get(q, "Nation") == "Germany"), "the squadrons at Nordholz are German");
        var aircraft = mine.SelectMany(q => ((IEnumerable)Get(q, "Airframes")).Cast<object>()).GroupBy(a => (string)Get(a, "UnitIni")).ToDictionary(g => g.Key, g => g.Count());
        Check(aircraft["ger_p-8a"] == 8 && aircraft["de_nh90"] == 4, "eight Poseidons and four Sea Tigers: " + string.Join(", ", aircraft.Select(a => a.Key + " " + a.Value)));
        Check((string)Get(Get(Get(state, "Command"), "PlayerNode"), "BaseId") == "ops_deu_nordholz", "the player commands Nordholz");
        object order = Order(state);
        Check(order != null && (string)Get(order, "Title") == "Cover the German Bight lane" && (int)Get(order, "Required") == 12, "the written first order is given: " + (order == null ? "none" : Get(order, "Title")));
        Console.WriteLine("  Nordholz: " + Get(order, "SegmentId") + " at " + Get(Get(order, "Area"), "Lat") + ", " + Get(Get(order, "Area"), "Lon"));
        foreach (object q in ((IEnumerable)Get(state, "Squadrons")).Cast<object>().Where(q => ((string)Get(q, "Name")).StartsWith("Nordholz"))) Console.WriteLine("  " + Get(q, "Name") + " now at " + Get(q, "BaseId"));

        state = Begin(definition, "gco_de_nordholz", "Germany", "blue", out why, "eu_ef2000_fgr4_late", "de_nh90");
        Check(why == null && Order(state) == null, "without a patrol aircraft DCM gives no lane order, as its rule says");

        foreach (var s in new[] { ("gco_us_sigonella", "US", "blue", "usn_p8_2027"), ("gco_us_kadena", "US", "blue", "usn_p8_2027"), ("gco_jp_naha", "Japan", "blue", "jmsdf_ps-1"),
                                  ("gco_au_darwin", "Australia", "blue", "raaf_p8"), ("gco_ru_severomorsk", "Russia", "red", "wp_il-38N"), ("gco_cn_woody_island", "China", "red", "plan_y-9fq") })
        {
            state = Begin(definition, s.Item1, s.Item2, s.Item3, out why, s.Item4);
            Check(why == null && Order(state) != null, s.Item1 + " begins with its order: " + why);
        }
        Console.WriteLine("World air starts: " + checks + " checks passed");
    }
}
