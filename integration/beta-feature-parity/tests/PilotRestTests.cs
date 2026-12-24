using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

// "The pilots are worn out" for crewed squadrons only (owner, 24 Dec 2026),
// against the Dynamic Campaign Mod image under review, with no Unity and
// nothing drawn:
// 1. UncrewedRules on named cases: uncrewed types by word, designation and
//    name; crewed types that look alike (squadron numbers, KQ-200, a P-3
//    Orion, an S-70B Seahawk, aircraft whose description speaks of drones).
// 2. UncrewedRules on every aircraft of the captured mods (mods-source: unit
//    ids from aircraft/, names and type lines from language_en): the known
//    uncrewed types are found, the known crewed ones are not.
// 3. PilotRest bound and its hooks installed on DCM's real
//    EventTriggers.WornOutNow, called the way DCM calls it
//    (EventTriggers.Read) on a state made of the shipped GCO campaign with
//    squadrons at Kadena: DCM alone sends the memo for an MQ-25 squadron;
//    with the hooks the MQ-25 squadron gets none and the F-15 squadron behind
//    it gets DCM's memo unchanged; the context keeps its own Used function
//    and its answer still counts; the two ini lists win over the rule.
static class PilotRestTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Memo = "the_pilots_are_worn_out";
    static int checks;
    static StringWriter log;
    static TextWriter console;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static object Get(object value, string name)
    {
        Type t = value as Type ?? value.GetType();
        object target = value is Type ? null : value;
        var f = t.GetField(name, All);
        if (f != null) return f.GetValue(target);
        var p = t.GetProperty(name, All);
        if (p != null) return p.GetValue(target, null);
        throw new MissingMemberException(t.FullName, name);
    }
    static void Set(object value, string name, object data)
    {
        Type t = value as Type ?? value.GetType();
        (t.GetField(name, All) ?? throw new MissingMemberException(t.FullName, name)).SetValue(value is Type ? null : value, data);
    }
    static object Call(object value, string method, Type[] types, params object[] args)
    {
        Type type = value as Type ?? value.GetType();
        var m = type.GetMethod(method, All, null, types, null) ?? throw new MissingMethodException(type.FullName, method);
        try { return m.Invoke(value is Type ? null : value, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static int Lines(string text) => log.ToString().Split('\n').Count(l => l.Contains(text));

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string gco = Path.GetFullPath(args[3]);
        string mods = Path.GetFullPath(args[4]);
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string summary;
        try { summary = Rules() + "; " + Captured(mods) + "; " + Hooks(gco); }
        finally { Console.SetOut(console); }
        if (Environment.GetEnvironmentVariable("SEST_PILOT_REST_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("Pilot rest for crewed squadrons: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + " (" + summary + "); no Unity, nothing drawn, no PC gameplay claim.");
    }

    static string Sign(string id, string name, string type) =>
        (string)Call(rt.GetType("Sest.RuntimeFixes.UncrewedRules", true), "Sign", new[] { typeof(string), typeof(string), typeof(string) }, id, name, type);

    // 1. The rule on named cases.
    static string Rules()
    {
        var uncrewed = new[]
        {
            new[] { "usn_mq-25a", "MQ-25 T1 Stingray", "UAV Carrier UAV", "designation mq-25a" },
            new[] { "raaf_mq-28a", "MQ-28A Ghost Bat (ATS-008)", "F Strike Fighter", "designation mq-28a" },
            new[] { "usn_fury_sead", "Anduril FQ-44 SEAD", "Anduril FQ-44", "designation FQ-44" },
            new[] { "swe_loyaleye", "MQ-9B LoyalEye", "AEW&C", "designation MQ-9B" },
            new[] { "usaf_rq-180", "RQ-180 \u201cWhite Bat\u201d", "", "designation rq-180" },
            new[] { "usn_rq7705", "RQ-7 UAV", "", "designation rq7705" },
            new[] { "plaaf_wz-7_r7", "WZ-7 Soaring Dragon", "UAV", "designation wz-7" },
            new[] { "plaaf_gj11", "GJ-11 Sharp Sword", "Attack", "designation gj11" },
            new[] { "plaaf_yl-2", "Wing Loong II", "UAV", "name Wing Loong" },
            new[] { "plaaf_jiutian", "Jiutian", "UAV", "word UAV" },
            new[] { "plaaf_53536_cca", "WJ-25 CCA", "UAV", "word cca" },
            new[] { "fr_vsr700", "VSR 700 (drone helicopter)", "Helicopter", "word drone" },
            new[] { "some_wingman", "Loyal Wingman", "Fighter", "word Loyal Wingman" },
            new[] { "tur_tb2", "Bayraktar TB2", "Attack", "name Bayraktar" },
            new[] { "usaf_qf-16", "QF-16", "Target", "designation qf-16" },
            new[] { "usaf_xq58", "XQ-58A Valkyrie", "", "designation xq58" },
            new[] { "x_a", "Model 9", "Unmanned combat aircraft", "word Unmanned" },
        };
        foreach (var u in uncrewed)
            Check(Sign(u[0], u[1], u[2]) == u[3], u[0] + " (" + u[1] + ") is uncrewed by " + u[3] + ": " + (Sign(u[0], u[1], u[2]) ?? "crewed"));
        var crewed = new[]
        {
            new[] { "usn_f-15c", "F-15C Eagle", "F Fighter" },
            new[] { "usn_fa-18f_b3", "F/A-18F Super Hornet Block III", "F Fighter" },
            new[] { "usn_ea-18g", "EA-18G Growler (VAQ-130)", "EW Electronic Warfare" },
            new[] { "usn_ep-3e", "EP-3E Aries II (VQ-1)", "ELINT" },
            new[] { "usn_p-3c", "P-3C Orion", "MPA" },
            new[] { "plan_kq200", "KQ-200", "MPA" },
            new[] { "plan_kq100", "KQ-100", "MPA" },
            new[] { "ran_S-70B-2_Seahawk", "S-70B-2 Seahawk", "Helicopter" },
            new[] { "usmc_ch-53k", "CH-53K King Stallion", "Helicopter" },
            new[] { "plaaf_h-6n", "H-6N", "Bomber,Strategic Bomber" },
            new[] { "usaf_f_47", "F-47A Talon", "Fighter" },
            new[] { "plan_y10d", "Y-10D", "EW Aircraft" },
            new[] { "rn_sea_fury", "Sea Fury FB.11", "Fighter" },
            new[] { "raaf_e-7a", "E-7A Wedgetail (No. 2 Sqn)", "AEW&C" },
            new[] { "usn_e-2d", "E-2D Advanced Hawkeye", "AEW" },
            new[] { "usn_mh-60r", "MH-60R Seahawk (HSM-71)", "Helicopter" },
            new[] { "uk_typhoon_fgr4", "Typhoon FGR4 (No. 1 SQN-1)", "Fighter" },
        };
        foreach (var c in crewed)
            Check(Sign(c[0], c[1], c[2]) == null, c[0] + " (" + c[1] + ") is crewed: " + Sign(c[0], c[1], c[2]));
        Check(Sign(null, null, null) == null && Sign("", "", "") == null, "Nothing to read is crewed");

        var rules = rt.GetType("Sest.RuntimeFixes.UncrewedRules", true);
        var ids = (HashSet<string>)Call(rules, "Ids", new[] { typeof(string) }, " usn_f-15c , X_Y.ini;;z ");
        Check(ids.Count == 3 && ids.Contains("USN_F-15C") && ids.Contains("x_y") && ids.Contains("z"), "An ini list reads as unit ids in any letter case");
        Func<string, string, string, string, string> why = (id, name, un, cr) => (string)Call(rules, "Why",
            new[] { typeof(string), typeof(string), typeof(string), typeof(ICollection<string>), typeof(ICollection<string>) },
            id, name, "", Call(rules, "Ids", new[] { typeof(string) }, un), Call(rules, "Ids", new[] { typeof(string) }, cr));
        Check(why("usn_f-15c", "F-15C Eagle", "usn_f-15c", "") == "listed in sest_runtime.ini", "UncrewedAircraft makes a type uncrewed");
        Check(why("usn_mq-25a", "MQ-25 T1 Stingray", "", "usn_mq-25a") == null, "CrewedAircraft makes a type crewed");
        Check(why("usn_mq-25a", "MQ-25 T1 Stingray", "usn_mq-25a", "usn_mq-25a") == null, "CrewedAircraft wins over UncrewedAircraft");
        return uncrewed.Length + " uncrewed and " + crewed.Length + " crewed named cases";
    }

    // 2. Every aircraft of the captured mods.
    static string Captured(string mods)
    {
        var units = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (string dir in Directory.GetDirectories(mods))
        {
            string aircraft = Path.Combine(dir, "aircraft");
            if (!Directory.Exists(aircraft)) continue;
            foreach (string f in Directory.GetFiles(aircraft, "*.ini"))
            {
                string id = Path.GetFileNameWithoutExtension(f);
                if (id.EndsWith("_squadrons", StringComparison.Ordinal) || id.EndsWith("_variants", StringComparison.Ordinal)) continue;
                if (!units.ContainsKey(id)) units[id] = new string[2];
            }
        }
        var section = new Regex(@"^\s*\[(.+?)\]\s*$");
        foreach (string dir in Directory.GetDirectories(mods))
        {
            string names = Path.Combine(dir, "language_en");
            if (!Directory.Exists(names)) continue;
            foreach (string f in Directory.GetFiles(names, "*.ini"))
            {
                string[] at = null;
                foreach (string line in File.ReadLines(f))
                {
                    var m = section.Match(line);
                    if (m.Success) { units.TryGetValue(m.Groups[1].Value, out at); continue; }
                    int eq = line.IndexOf('=');
                    if (at == null || eq < 0) continue;
                    string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                    // The game shows the first of "long name,short name".
                    if (key == "Default" && at[0] == null) at[0] = value.Split(',')[0];
                    if (key == "Type" && at[1] == null) at[1] = value;
                }
            }
        }
        Check(units.Count >= 500, "The captured mods hold aircraft (" + units.Count + ")");
        var found = units.Where(u => Sign(u.Key, u.Value[0], u.Value[1]) != null).Select(u => u.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        log.WriteLine("captured uncrewed aircraft: " + string.Join(", ", found.Select(k => k + " [" + Sign(k, units[k][0], units[k][1]) + "]")));
        foreach (string id in new[] { "usn_mq-25a", "raaf_mq-28a", "usn_mq-28n", "usaf_mq-9a", "usaf_rq-180", "plaaf_wz-7_r7", "plaaf_yl-2", "plaaf_jiutian", "usn_fury_strike", "swe_loyaleye" })
            Check(!units.ContainsKey(id) || found.Contains(id), "Captured " + id + " is uncrewed");
        foreach (string id in new[] { "plan_y10d", "plaaf_h-6n", "plaaf_j_36", "usaf_f_47", "plan_kq100", "usmc_ch-53k", "ran_S-70B-2_Seahawk", "usn_ch-46" })
            Check(!found.Contains(id), "Captured " + id + " is crewed");
        Check(found.Count >= 20 && found.Count * 10 < units.Count, "A small share of the captured aircraft is uncrewed (" + found.Count + " of " + units.Count + ")");
        return found.Count + " of " + units.Count + " captured aircraft uncrewed";
    }

    // A stand-in for DCM's (internal) IUnitCatalog: DisplayName from a table.
    sealed class FakeCatalog : System.Runtime.Remoting.Proxies.RealProxy
    {
        readonly Dictionary<string, string> names;
        internal FakeCatalog(Type catalog, Dictionary<string, string> names) : base(catalog) { this.names = names; }
        public override System.Runtime.Remoting.Messaging.IMessage Invoke(System.Runtime.Remoting.Messaging.IMessage msg)
        {
            var call = (System.Runtime.Remoting.Messaging.IMethodCallMessage)msg;
            var m = (MethodInfo)call.MethodBase;
            object ret = null;
            string ini = call.InArgs.Length > 0 ? call.InArgs[0] as string : null;
            if (m.Name == "DisplayName") ret = ini != null && names.TryGetValue(ini, out string n) ? n : ini;
            else if (m.ReturnType.IsValueType && m.ReturnType != typeof(void)) ret = Activator.CreateInstance(m.ReturnType);
            return new System.Runtime.Remoting.Messaging.ReturnMessage(ret, null, 0, call.LogicalCallContext, call);
        }
    }

    // 3. The hooks on DCM's real trigger.
    static string Hooks(string gco)
    {
        var hook = rt.GetType("Sest.RuntimeFixes.PilotRest", true);
        object definition = Call(T("Core.Data.CampaignDefinition"), "Load", new[] { typeof(string) }, gco);
        Check((string)Get(definition, "id") == "sest.world_sandbox_2028.regional", "The shipped GCO campaign loads with DCM's own loader");
        var bases = ((IEnumerable)Get(definition, "bases")).Cast<object>().ToList();
        object kadena = bases.Single(b => (string)Get(b, "id") == "ops_usa_kadena");
        Check(Get(kadena, "kind").ToString() == "AirBase" && (string)Get(kadena, "side") == "blue", "Kadena is a Blue air base in GCO");

        var names = new Dictionary<string, string> { { "usn_mq-25a", "MQ-25 T1 Stingray" }, { "usn_f-15c", "F-15C Eagle" }, { "usn_e-3c", "E-3C Sentry" } };
        var types = new Dictionary<string, string> { { "usn_mq-25a", "UAV Carrier UAV" }, { "usn_f-15c", "F Fighter" }, { "usn_e-3c", "AEW AEW&C" } };
        Set(hook, "TypeLine", (Func<string, string>)(id => types.TryGetValue(id, out string t) ? t : ""));
        object catalog = new FakeCatalog(T("Core.Data.IUnitCatalog"), names).GetTransparentProxy();
        var stateType = T("Core.State.CampaignState");
        var squadronType = T("Core.State.Squadron");
        var airframeType = T("Core.State.Airframe");
        var noteType = T("Core.State.AirNote");
        var contextType = T("Core.Sim.Events.TriggerContext");
        var triggers = T("Core.Sim.Events.EventTriggers");
        DateTime start = (DateTime)Get(definition, "start");
        DateTime now = start.AddHours(30);

        object state = Activator.CreateInstance(stateType, true);
        Set(state, "Definition", definition);
        Set(state, "PlayerSideId", "blue");
        Set(state, "Now", now);
        ((IDictionary)Get(state, "BaseOwner"))["ops_usa_kadena"] = "blue";
        object sim = FormatterServices.GetUninitializedObject(T("Core.Sim.CampaignSim"));
        Set(sim, "State", state); Set(sim, "Catalog", catalog);
        var squadrons = (IList)Get(state, "Squadrons");
        var airLog = (IList)Get(Get(state, "Events"), "AirLog");
        Action<int, string, string, int, int> add = (id, name, unit, frames, flights) =>
        {
            object s = Activator.CreateInstance(squadronType, true);
            Set(s, "Id", id); Set(s, "Name", name); Set(s, "SideId", "blue"); Set(s, "BaseId", "ops_usa_kadena");
            var list = (IList)Get(s, "Airframes");
            for (int i = 0; i < frames; i++) { object a = Activator.CreateInstance(airframeType, true); Set(a, "Id", id * 100 + i); Set(a, "UnitIni", unit); list.Add(a); }
            squadrons.Add(s);
            for (int i = 0; i < flights; i++)
            {
                object n = Activator.CreateInstance(noteType, true);
                Set(n, "At", now.AddHours(-2 - i * 5)); Set(n, "SquadronId", id); Set(n, "BaseId", "ops_usa_kadena"); Set(n, "UnitIni", unit); Set(n, "Count", 1);
                airLog.Add(n);
            }
        };
        const string Stingrays = "MQ-25 T1 Stingray Squadron, Kadena Air Base", Eagles = "44th Fighter Squadron", Sentries = "961st Airborne Air Control Squadron";
        add(5, Stingrays, "usn_mq-25a", 3, 3);
        add(9, Eagles, "usn_f-15c", 4, 3);
        add(12, Sentries, "usn_e-3c", 3, 2);
        int day = (int)Math.Floor((now - start).TotalDays) + 1;
        Func<string, bool> never = key => false;
        var asked = new List<string>();
        Func<Func<string, bool>, object> context = used =>
        {
            object c = Activator.CreateInstance(contextType, true);
            Set(c, "Sim", sim); Set(c, "Used", used);
            return c;
        };
        Func<object, object> read = c => Call(triggers, "Read", new[] { contextType, typeof(string) }, c, Memo);
        Func<object, string> key = m => m == null ? null : (string)Get(m, "Key");
        Func<object, string, string> value = (m, k) => ((Dictionary<string, string>)Get(m, "Values"))[k];

        // DCM alone: the first squadron with three aircraft and three flights, a drone squadron or not.
        object alone = read(context(never));
        Check(key(alone) == "squadron/5/" + day && value(alone, "squadron") == Stingrays && value(alone, "aircraft") == "MQ-25 T1 Stingrays",
            "Dynamic Campaign Mod alone sends the memo for the MQ-25 squadron: " + key(alone));
        object crewedAlone = null;
        {
            object c = context(k => k == "squadron/5/" + day);
            crewedAlone = read(c);
            Check(key(crewedAlone) == "squadron/9/" + day, "DCM alone, the MQ-25 squadron's memo already sent: the F-15 squadron's turn");
        }

        // Switched off: nothing bound.
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool), typeof(string), typeof(string) }, typeof(object).Assembly, false, "", "");
        Check(Lines("pilot rest: switched off (PilotRestCrewedOnly=0)") == 1 && !(bool)Get(hook, "bound"), "PilotRestCrewedOnly=0 leaves DCM alone, with one line");

        // Bound and installed.
        Check((bool)Call(hook, "Bind", new[] { typeof(Assembly) }, dcm), "Every DCM member binds on the image under review: " + log);
        Call(hook, "Install", Type.EmptyTypes);
        Check((bool)Get(hook, "installed") && Lines("pilot rest installed") == 1, "The hooks are installed with one line: " + log);

        object ours = context(k => { asked.Add(k); return false; });
        object own = Get(ours, "Used");
        object m1 = read(ours);
        Check(key(m1) == "squadron/9/" + day, "With the hooks the memo is the F-15 squadron's, not the MQ-25 squadron's: " + key(m1));
        var a = (Dictionary<string, string>)Get(m1, "Values"); var b = (Dictionary<string, string>)Get(crewedAlone, "Values");
        Check(a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out string v) && v == p.Value) && value(m1, "squadron") == Eagles && value(m1, "aircraft") == "F-15C Eagles" && value(m1, "count") == "4",
            "The F-15 squadron's memo is DCM's own, value for value");
        Check(ReferenceEquals(Get(ours, "Used"), own), "The context has its own Used function back");
        Check(asked.SequenceEqual(new[] { "squadron/9/" + day }), "DCM's own function is asked about the crewed squadron only: " + string.Join(",", asked));
        Check(Lines("pilot rest: no \"pilots are worn out\" memo for " + Stingrays + ": MQ-25 T1 Stingray (usn_mq-25a) is uncrewed (designation mq-25a)") == 1, "One log line names the squadron and why: " + log);

        // Its own answer still counts; a second call logs nothing new.
        Check(read(context(k => k == "squadron/9/" + day)) == null, "The F-15 squadron's memo already sent: no memo, the E-3 squadron flew twice");
        Check(Lines("pilot rest: no \"pilots are worn out\" memo") == 1, "The squadron is logged once");

        // A drone squadron alone: no memo. A null Used function is survived.
        squadrons.RemoveAt(1);
        Check(read(context(never)) == null, "Only the MQ-25 squadron has flown three times: no memo");
        object bare = context(null);
        Check(read(bare) == null && Get(bare, "Used") == null, "A context without a Used function gets none back and no memo for the MQ-25 squadron");

        // A trigger that throws still gives the function back.
        object broken = context(never);
        Set(sim, "State", null);
        bool threw = false;
        try { read(broken); } catch (Exception) { threw = true; }
        Set(sim, "State", state);
        Check(ReferenceEquals(Get(broken, "Used"), never), "A context whose trigger cannot run keeps its own function" + (threw ? "" : " (the trigger returned)"));
        Check(!(bool)Get(hook, "stopped"), "The feature is still running");

        // The ini lists win over the rule.
        Call(hook, "Lists", new[] { typeof(string), typeof(string) }, "", "usn_mq-25a");
        Check(key(read(context(never))) == "squadron/5/" + day, "CrewedAircraft=usn_mq-25a: the MQ-25 squadron gets DCM's memo");
        Call(hook, "Lists", new[] { typeof(string), typeof(string) }, "usn_e-3c", "");
        var notes = airLog.Cast<object>().Where(n => (int)Get(n, "SquadronId") == 12).ToList();
        object third = Activator.CreateInstance(noteType, true);
        Set(third, "At", now.AddHours(-1)); Set(third, "SquadronId", 12); Set(third, "Count", 1);
        airLog.Add(third);
        Check(read(context(never)) == null, "UncrewedAircraft=usn_e-3c: neither the MQ-25 nor the E-3 squadron gets a memo");
        Check(Lines("is uncrewed (listed in sest_runtime.ini)") == 1, "The log says the list decided");
        Call(hook, "Lists", new[] { typeof(string), typeof(string) }, "", "");
        Check(key(read(context(never))) == "squadron/12/" + day, "Without the lists the E-3 squadron gets its memo after three flights");

        // Other memos are not touched: another key passes straight through.
        Check(!(bool)Call(hook, "Uncrewed", new[] { typeof(object), typeof(object), typeof(string) }, state, catalog, "squadron/5") &&
              !(bool)Call(hook, "Uncrewed", new[] { typeof(object), typeof(object), typeof(string) }, state, catalog, "parts/5/" + day) &&
              !(bool)Call(hook, "Uncrewed", new[] { typeof(object), typeof(object), typeof(string) }, state, catalog, "squadron/77/" + day),
              "Keys of other memos and unknown squadrons are DCM's to answer");
        Check(!(bool)Get(hook, "stopped") && Lines("pilot rest unavailable") == 0, "No fault was logged: " + log);
        return "DCM's trigger hooked: MQ-25 squadron skipped, F-15 squadron's memo unchanged";
    }
}
