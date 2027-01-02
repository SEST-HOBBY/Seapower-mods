using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's newspapers, memos and medals of 2028 (WorldPress.cs, PressText.cs) on the
// real DynamicCampaignMod.dll and its own events folder: every story in both
// voices, a front page for the outbreak of war on each side, and DCM's own book
// and another author's campaign left alone. No Unity, nothing drawn.
// Usage: WorldPressTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> <DCM's folder>
static class WorldPressTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static object Get(object value, string name) => value.GetType().GetField(name, All) is FieldInfo f ? f.GetValue(value) : value.GetType().GetProperty(name, All).GetValue(value, null);
    static void Set(object value, string name, object to) => value.GetType().GetField(name, All).SetValue(value, to);
    static object New(Type t, params object[] args) => args.Length == 0 ? Activator.CreateInstance(t, true) : Activator.CreateInstance(t, All, null, args, null);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType : p.ParameterType.IsInstanceOfType(a)).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();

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
                        
                        break;
                    case "Ship": value = New(T("Core.Data.ShipSpec")); Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true); break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); Set(value, "RcsM2", 10.0); break;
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

    static HashSet<string> Names(object version) => new HashSet<string>(version.GetType().GetFields(All).Where(f => f.FieldType == typeof(string) || f.FieldType == typeof(List<string>))
        .SelectMany(f => f.GetValue(version) is string one ? new[] { one } : f.GetValue(version) is List<string> many ? many.ToArray() : new string[0])
        .SelectMany(t => Regex.Matches(t, @"\{\w+\}").Cast<Match>().Select(m => m.Value)));

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll")); Assembly.LoadFrom(Path.Combine(refs, "Newtonsoft.Json.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        // Without the game DCM has no mod folder to fall back to: its own book, from the captured files.
        object own = Call(T("Core.Data.EventBook"), "Load", Path.GetFullPath(args[4]));
        var none = T("Core.Data.EventBook").GetField("None", All); string file = Path.GetFullPath(args[3]), json = File.ReadAllText(file);
        none.SetValue(null, own);
        Check((bool)R("WorldPress").GetMethod("Bind", All).Invoke(null, new object[] { dcm }), "bound");
        R("WorldPress").GetMethod("Install", All).Invoke(null, null);

        object definition = Call(T("Core.Data.CampaignDefinition"), "Load", file), book = Get(definition, "eventBook");
        Check(!(bool)R("WorldPress").GetField("stopped", All).GetValue(null), "nothing failed");
        Check(!ReferenceEquals(book, own) && Each(Get(own, "papers")).Count() == 4, "DCM's own book is left alone");
        var sides = Each(Get(definition, "sides")).ToDictionary(s => (string)Get(s, "id"), s => (string)Get(s, "newspaper"));
        foreach (var s in sides) Check(Call(book, "Paper", s.Value) != null, s.Key + " has the paper " + s.Value);
        Check(sides["blue"] != sides["red"], "one each");

        // Every story of DCM's, in both voices, with nothing in braces that DCM would not fill.
        foreach (object theirs in Each(Get(own, "stories")))
        {
            string story = (string)Get(theirs, "id"); object ours = Call(book, "Story", story);
            Check(ours != null, story + " is there");
            foreach (object v in Each(Get(theirs, "versions")))
            {
                string voice = (string)Get(v, "voice"); object mine = Each(Get(ours, "versions")).Single(x => (string)Get(x, "voice") == voice);
                var odd = Names(mine).Except(Names(v)).Except(Each(Get(theirs, "versions")).SelectMany(Names)).ToList();
                Check(odd.Count == 0, story + ", " + voice + ": " + string.Join(" ", odd));
                string text = string.Join(" ", (List<string>)Get(mine, "body")) + Get(mine, "headline");
                Check(!Regex.IsMatch(text, "Soviet|USSR|Communis|Motherland|Pentagon|Moscow|\u2014"), story + ": " + text);
            }
        }
        Check(Each(Get(book, "stories")).Count() == Each(Get(own, "stories")).Count(), "no story of our own without a trigger");

        object credit = Each(Get(book, "events")).Single(e => (string)Get(e, "id") == "who_gets_the_credit");
        Check((int)Get(credit, "maxPerWar") == 2 && (double)Get(credit, "gapDays") == 14, "the credit is asked about twice a war at most");
        Check((int)Get(Each(Get(own, "events")).Single(e => (string)Get(e, "id") == "who_gets_the_credit"), "maxPerWar") == 0, "in our copy only");
        Check(Each(Get(own, "events")).Count() - Each(Get(book, "events")).Count() == 2 && !Each(Get(book, "events")).Any(e => ((string)Get(e, "id")).Contains("chess")), "no Soviet chess champion");
        foreach (object n in Each(Get(Get(definition, "awards"), "navies")))
            foreach (string f in new[] { "issuer", "issuance", "signatory" }) Check(!Regex.IsMatch((string)Get(n, f) ?? "", "Queen|Soviet|Defense Agency|People's Republic of (?!China)|Socialist"), Get(n, "id") + ": " + Get(n, f));

        // One Germany in GCO, two in DCM's own campaigns.
        var story2 = T("Core.Sim.Story"); var today = R("GroundNames").GetField("today", All);
        Check((string)Call(story2, "Adjective", "Germany") == "West German", "elsewhere as DCM has it");
        today.SetValue(null, true);
        Check((string)Call(story2, "Adjective", "Germany") == "German" && (string)Call(T("Core.Sim.Events.EventTriggers"), "Country", "Germany") == "Germany" && (string)Call(T("Core.Sim.CareerRecord"), "NationName", "Germany") == "Germany", "in GCO one Germany");

        // The war breaks out: a front page for whichever side is played.
        foreach (string side in new[] { "blue", "red" })
        {
            object units = new Units().GetTransparentProxy();
            object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
            object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
            object options = New(T("Core.State.StartOptions"));
            Set(options, "PlayerSideId", side); Set(options, "GroupSeed", 7); Set(options, "NewRules", true); Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
            object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
            object sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
            Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
            Call(sim, "Open");
            object campaignEvents = New(T("Core.Sim.Events.CampaignEvents"), sim);
            foreach (object story in Each(Get(book, "stories")).Take(1)) Call(campaignEvents, "Open");
            var page = Each(Get(Get(state, "Events"), "Pending")).FirstOrDefault(f => (bool)Get(f, "Story"));
            Check(page != null && (string)Get(page, "EventId") == "war_breaks_out", side + ": a front page for the war");
            object paper = Call(book, "Paper", sides[side]), version = Each(Get(Call(book, "Story", "war_breaks_out"), "versions")).Single(v => (string)Get(v, "voice") == (string)Get(paper, "voice"));
            var values = Get(page, "Values");
            var fill = T("Core.Sim.Events.CampaignEvents").GetMethods(All).Single(m => m.Name == "Fill" && m.GetParameters().Length == 2);
            foreach (string line in new[] { (string)Get(version, "headline") }.Concat((List<string>)Get(version, "body")))
            {
                string told = (string)fill.Invoke(null, new[] { line, values });
                Check(!told.Contains("{"), "all filled in: " + told); Console.WriteLine("  " + told);
            }
        }

        Set(definition, "id", "x");
        object other = Call(T("Core.Data.CampaignDefinition"), "FromText", Regex.Replace(json, "\"id\": *\"sest\\.world_sandbox_2028\\.regional\"", "\"id\": \"someone.else\""), file, null, null);
        Check((string)Get(other, "id") == "someone.else" && ReferenceEquals(Get(other, "eventBook"), own) && Each(Get(other, "sides")).All(s => Get(s, "newspaper") == null), "another campaign keeps DCM's book");
        Check(!(bool)R("WorldPress").GetField("stopped", All).GetValue(null), "nothing failed on the way");
        Console.WriteLine("WorldPressTests: " + checks + " checks passed");
    }
}
