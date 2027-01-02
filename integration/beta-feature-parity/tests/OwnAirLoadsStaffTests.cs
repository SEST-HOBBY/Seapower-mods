using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// The player's own aircraft loadouts for GCO's commanders (OwnAirLoadsStaff.cs), in Dynamic Campaign Mod's own code.
// Usage: OwnAirLoadsStaffTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll>
static class OwnAirLoadsStaffTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static Assembly rt, dcm; static int checks;
    static Type T(string n) => dcm.GetType("DynamicCampaignMod.Core." + n, true);
    static Type R(string n) => rt.GetType("Sest.RuntimeFixes." + n, true);
    static void Check(bool ok, string what) { if (!ok) throw new Exception("FAILED: " + what); checks++; }
    static object New(Type t) => Activator.CreateInstance(t, true);
    static void Set(object o, string f, object v) => o.GetType().GetField(f, All).SetValue(o, v);

    sealed class Units : RealProxy
    {
        internal Units() : base(T("Data.IUnitCatalog")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message; object value = null; var method = (MethodInfo)call.MethodBase;
            if (method.Name == "Weapon")
            {
                string key = (string)call.InArgs[0]; value = New(T("Data.WeaponSpec")); Set(value, "Key", key);
                Set(value, "Category", Enum.Parse(T("Data.AmmoCategory"), "Missile")); Set(value, "RangeNm", key.Contains("far") ? 200.0 : 50.0);
                if (key.StartsWith("aam")) { Set(value, "Aaw", true); } if (key.StartsWith("ship")) Set(value, "Asuw", true); if (key.StartsWith("land") || key.Contains("W88")) Set(value, "Land", true);
            }
            else if (method.ReturnType.IsValueType && method.ReturnType != typeof(void)) value = Activator.CreateInstance(method.ReturnType);
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    static object Loadout(string name, string weapon) { object l = New(T("Data.LoadoutSpec")); Set(l, "Name", name); ((Dictionary<string, int>)l.GetType().GetField("Weapons", All).GetValue(l))[weapon] = 2; return l; }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll")); Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1])); dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Type own = R("OwnAirLoads"), load = R("OwnAirLoadsRules").GetNestedType("Load", All), staff = R("OwnAirLoadsStaff");
        var mine = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(load));
        void Mine(string key, string from, bool deleted = false) { object l = New(load); Set(l, "Unit", "test_f"); Set(l, "Base", from); Set(l, "Key", key); Set(l, "Name", key.Substring(3)); Set(l, "Deleted", deleted); mine.Add(l); }
        Mine("My_old", "AirToAir", true); Mine("My_bomb", "Strike_Nuclear"); Mine("My_cap", "AirToAirLong"); Mine("My_fast", "AirToAirIntercept"); Mine("My_ships", "AntiShip"); Mine("My_land", "Strike_JDAM"); Mine("My_odd", "AirToAir");
        own.GetField("loads", All).SetValue(null, mine); own.GetMethod("Index", All).Invoke(null, null);

        object Named(string type, string method, string name) => T(type).GetMethod(method, All, null, new[] { typeof(string) }, null).Invoke(null, new object[] { name });
        Check(Named("AI.AirRoles", "Of", "My_cap").ToString() == "Other", "without this an own loadout is for nothing");
        staff.GetMethod("Install", All).Invoke(null, new object[] { dcm });
        Check((bool)staff.GetField("on", All).GetValue(null), "installed");
        Check(Named("AI.AirRoles", "Of", "My_cap").ToString() == "AirSuperiority" && Named("AI.AirRoles", "Of", "My_ships").ToString() == "AntiShip" && Named("AI.AirRoles", "Of", "My_land").ToString() == "Strike", "it is for what it was made from");
        Check((bool)Named("AI.AirRoles", "Intercept", "My_fast") && !(bool)Named("AI.AirRoles", "Intercept", "My_cap"), "interceptors too");
        Check((bool)Named("Sim.BaseStrikes", "StrikeLoadout", "My_land") && !(bool)Named("Sim.BaseStrikes", "StrikeLoadout", "My_cap"), "and it can be sent against a base");
        Check(Named("AI.AirRoles", "Of", "My_unknown").ToString() == "Other" && Named("AI.AirRoles", "Of", "AntiShip_Harpoon").ToString() == "AntiShip", "every other name as before");

        object units = new Units().GetTransparentProxy(); var pick = T("AI.AirRoles").GetMethod("Pick", All);
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(T("Data.LoadoutSpec")));
        foreach (var (n, w) in new[] { ("AirToAir", "aam_a"), ("AntiShip", "ship_far"), ("Strike_JDAM", "land_a"), ("My_old", "aam_b"), ("My_odd", "land_b"), ("My_cap", "aam_c"), ("My_ships", "ship_near"), ("My_bomb", "USN_W88_MK5"), ("My_land", "land_c") }) list.Add(Loadout(n, w));
        string Pick(string role) { object l = pick.Invoke(null, new[] { list, Enum.Parse(T("AI.AirRole"), role), units, null }); return l == null ? null : (string)l.GetType().GetField("Name", All).GetValue(l); }
        Check((bool)R("WorldNuclear").GetMethod("IsNuclear", All).Invoke(null, new object[] { "USN_W88_MK5" }), "the test's warhead is one");
        Check(Pick("AirSuperiority") == "AirToAir" && Pick("AntiShip") == "AntiShip" && Pick("Strike") == "Strike_JDAM", "the enemy takes the author's");

        // Inside the planning of a side, as Commander.Launch and Fly are entered.
        object commander = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("AI.Commander")), state = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("State.CampaignState")), view = New(T("Intel.SideView"));
        Set(state, "PlayerSideId", "blue"); Set(commander, "_state", state);
        string During(string side, string role) { Set(view, "SideId", side); var a = new object[] { commander, view, null }; staff.GetMethod("BeforePlan", All).Invoke(null, a); try { return Pick(role); } finally { staff.GetMethod("FinallyPlan", All).Invoke(null, new[] { a[2] }); } }
        Check(During("blue", "AirSuperiority") == "My_cap", "our commanders take the player's, not a deleted one, nor one without the missiles: " + During("blue", "AirSuperiority"));
        Check(During("blue", "Strike") == "My_land", "no nuclear weapon by themselves: " + During("blue", "Strike"));
        Check(During("blue", "AntiShip") == "AntiShip", "against ships the longer reach");
        Check(During("red", "AirSuperiority") == "AirToAir" && Pick("AirSuperiority") == "AirToAir", "the enemy's do not, and nobody after them");
        // The real way in: the hooks sit on the planning itself. It fails at once on an empty commander, and leaves no trace.
        Set(view, "SideId", "blue"); try { var m = T("AI.Commander").GetMethod("CommandReact", All); m.Invoke(commander, new object[] { view, null, null, null }); } catch (TargetInvocationException) { }
        Check((int)staff.GetField("ours", All).GetValue(null) == 0 && !(bool)staff.GetField("stopped", All).GetValue(null), "an error in the planning leaves no trace");
        Check(R("DcmAttach") != null && Pick("AirSuperiority") == "AirToAir", "done");
        Console.WriteLine("Own loadouts for the commanders: " + checks + " checks passed.");
    }
}
