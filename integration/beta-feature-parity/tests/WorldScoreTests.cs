using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's score and neutral countries (CampaignScoreRules.cs, WorldScore.cs),
// with the hooks installed on the real DynamicCampaignMod.dll: DCM's own
// campaign simulation runs a Japan against China war without Unity (an all-sea
// map, a stand-in unit list), so the seas, ships and prices are not the game's.
// Usage: WorldScoreTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> [days]
static class WorldScoreTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static void Near(double got, double want, string why) => Check(Math.Abs(got - want) < 1e-6, why + ": " + got + ", not " + want);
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
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType || p.ParameterType.IsGenericType : p.ParameterType.IsInstanceOfType(a) || p.ParameterType.IsByRef).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static double Opinion(object score, string nation) => ((IDictionary<string, double>)Get(score, "Opinions"))[nation];
    static double Tally(object score, string side, string what) => (double)Get(((IDictionary)Get(score, "Sides"))[side], what);

    // Any unit is a 300-credit ship with a gun; only what this run asks for.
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
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); break;
                    case "Weapon": value = New(T("Core.Data.WeaponSpec")); Set(value, "Key", unit); break;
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

    static object Score(object state)
    {
        object world = Call(R("WorldScore"), "Of", state);
        return world == null ? null : Get(world, "Score");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string file = Path.GetFullPath(args[3]);
        double days = args.Length > 4 ? double.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) : 1.5;

        // 1. The rules alone.
        var rules = R("CampaignScoreRules".Replace("Rules", ""));
        var start = new DateTime(2028, 10, 1, 6, 0, 0);
        object s1 = New(rules, start);
        int Points(object s, string side) => (int)Call(s, "Points", side);
        var opinions = (IDictionary<string, double>)Get(s1, "Opinions");
        foreach (string n in new[] { "Kenya", "India", "Chile" }) opinions[n] = 0;
        var none = new List<string>(); var kenya = new List<string> { "Kenya" };
        Call(s1, "Sunk", "red", 0.02, 900.0, 1, start);
        Check(Points(s1, "blue") == 20 && Points(s1, "red") == -20, "a merchant is worth 20 to the raider and costs its owner 20");
        Call(s1, "Delivered", "red", 1.0, 40000.0);
        Check(Points(s1, "blue") == 20 && Points(s1, "red") == -15, "a full day's supplies are worth 5, to their owner alone");
        Call(s1, "NeutralsSunk", "blue", 1, 1, kenya, start);
        Check(Points(s1, "blue") == -40, "a neutral merchant costs 40, a fishing boat 20");
        Near(opinions["Kenya"], -40, "Kenya, near the sinking"); Near(opinions["India"], -7, "India, far from it");
        var destroyed = new Dictionary<string, double> { ["blue"] = 500, ["red"] = 0 };
        Call(s1, "Battle", destroyed, "blue", none, "in the Coral Sea", start);
        Check(Points(s1, "blue") == 60 && Points(s1, "red") == -15, "500 credits' worth of warships are 100 points");
        Call(s1, "Battle", new Dictionary<string, double>(), "red", kenya, "off Mombasa", start);
        Check(Points(s1, "blue") == 55 && Points(s1, "red") == -10, "a battle off a neutral coast costs both 5 and gives the winner 10");
        Near(opinions["Kenya"], -45, "Kenya thanks the winner");
        Check(((List<string>)Call(s1, "Friends", "red")).SequenceEqual(kenya) && (int)Call(s1, "Pay", "red") == 10 && (int)Call(s1, "Pay", "blue") == 0, "beyond 40 a country is a friend and pays 10");
        var flags = new Dictionary<string, string> { ["India"] = "blue", ["Chile"] = "" };
        Call(s1, "NextDay", flags);
        Near(opinions["India"], -4.5, "the flag wins 2 a day, the war's course half a point"); Near(opinions["Chile"], -6.5, "ships of both sides win nobody");
        for (int i = 0; i < 200; i++) Call(s1, "NextDay", flags);
        Check(opinions["India"] <= 60.001 && opinions["India"] >= 57, "the flag alone makes a friend, not a partner: " + opinions["India"]);
        foreach (int hit in Enumerable.Range(0, 20)) Call(s1, "NeutralsSunk", "red", 3, 0, none, start);
        Check(opinions.Values.All(o => o == 100) && (int)Call(s1, "Pay", "blue") == 60, "opinions end at 100, where each partner pays 20");
        Check(((List<string>)Get(s1, "Recent")).Count == 12, "twelve lines are kept");
        object again = Call(rules, "Load", Call(R("StormSidecar"), "ParseJson", Call(R("WorldSidesRules"), "Json", Call(s1, "Save"))));
        string Text(object s) => (string)Call(R("WorldSidesRules"), "Json", Call(s, "Save"));
        Check(Text(again) == Text(s1) && Points(again, "blue") == Points(s1, "blue"), "a record is read back as it was written");
        var gco = new Dictionary<string, string> { ["US"] = "blue", ["Japan"] = "blue", ["Kenya"] = "blue", ["China"] = "red" };
        Near((double)Call(rules, "Start", "Kenya", gco, new Dictionary<string, string> { ["US"] = "blue", ["Japan"] = "blue", ["China"] = "red" }), 20, "Kenya starts towards its GCO partners' side");
        Near((double)Call(rules, "Start", "Kenya", gco, new Dictionary<string, string> { ["US"] = "red", ["Japan"] = "blue" }), 0, "divided partners, no start");

        // 2. On Dynamic Campaign Mod's own campaign.
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) == null)
        {
            // No nation list on this version, so no neutrals: the members are checked, no war is run.
            Call(R("WorldScore"), "Bind", dcm);
            Console.WriteLine("World score: " + checks + " rule checks passed; members found in this older Dynamic Campaign Mod, no war run.");
            return;
        }
        var choice = R("WorldSideChoice");
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        Call(R("WorldScore"), "Install", dcm);
        bool Stopped() => (bool)R("WorldScore").GetField("stopped", All).GetValue(null);
        var own = (Dictionary<string, string>)Call(R("WorldSidesRules"), "Own", Call(R("StormSidecar"), "ParseJson", File.ReadAllText(file).TrimStart('\uFEFF')));
        object definition = Call(choice, "Make", file, own.Keys.ToDictionary(n => n, n => n == "Japan" ? "blue" : n == "China" ? "red" : "neutral"));
        object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        object units = new Units().GetTransparentProxy();
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        object state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
        object sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
        Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
        Call(sim, "Open");
        var begin = (DateTime)Get(state, "Now");
        void Run(double toDay) { for (var t = (DateTime)Get(state, "Now"); t < begin.AddDays(toDay); ) { t = t.AddMinutes(30); Call(sim, "Advance", t); Check(!Stopped(), "the score keeps running"); } }
        Run(days);
        object score = Score(state);
        Check(score != null && Tally(score, "blue", "Arrived") > 0 && Tally(score, "red", "Arrived") > 0, "deliveries of both sides count");
        Console.WriteLine("  after " + days + " days: needs met Blue " + Tally(score, "blue", "Arrived").ToString("0.00") + ", Red " + Tally(score, "red", "Arrived").ToString("0.00") +
            "; lanes lost " + Tally(score, "blue", "Lost").ToString("0.000") + " / " + Tally(score, "red", "Lost").ToString("0.000") + "; points " + Points(score, "blue") + " / " + Points(score, "red"));
        Check(((IDictionary<string, double>)Get(score, "Opinions")).Count == own.Count - 2, "every neutral country has an opinion");

        // Losses and battles through DCM's own calls.
        object P(double la, double lo) => New(T("Core.Geo.GeoPoint"), la, lo);
        double before = Tally(score, "red", "Lost"), need = (double)Call(Get(sim, "Flow"), "NeedOf", "red");
        Call(Get(sim, "Lanes"), "RecordSinking", "red", P(20, 120), Get(state, "Now"), 2, 0.04 * need, 0.0);
        Near(Tally(score, "red", "Lost") - before, 0.04, "two merchants through RecordSinking");
        object report = New(T("Core.State.BattleReport"));
        Set(report, "EngagementId", 900); Set(report, "At", Get(state, "Now")); Set(report, "Where", "off Kenya"); Set(report, "PlayerSideId", "blue"); Set(report, "Point", P(-4.5, 40.5));
        foreach (string side in new[] { "blue", "red" })
        {
            object result = New(T("Core.State.SideResult"));
            Set(result, "SideId", side); Set(result, "Victory", side == "blue"); Set(result, "ValueDestroyed", side == "blue" ? 400.0 : 0.0);
            ((IDictionary)Get(report, "Sides"))[side] = result;
        }
        double kenyaWas = Opinion(score, "Kenya"), coast = Tally(score, "blue", "Coast");
        Call(T("Core.Sim.Battles"), "Keep", state, report);
        Near(Tally(score, "blue", "Coast") - coast, 1, "a battle off Kenya's coast"); Near(Opinion(score, "Kenya"), kenyaWas + 5, "Kenya thanks Blue");
        Near(Tally(score, "blue", "Destroyed"), 400, "what Blue destroyed");
        object engagement = New(T("Core.State.Engagement"));
        Set(engagement, "Id", 900); Set(engagement, "PlayerSideId", "blue"); Set(engagement, "Point", P(-4.5, 40.5));
        object plan = New(T("Core.State.BattlePlan"));
        Set(plan, "Engagement", engagement);
        foreach (string kind in new[] { "Merchant", "Fishing" })
        {
            object unit = New(T("Core.State.NeutralUnit"));
            Set(unit, "Kind", Enum.Parse(T("Core.State.NeutralKind"), kind)); Set(unit, "Tag", kind);
            ((IList)Get(plan, "Neutrals")).Add(unit);
        }
        double chile = Opinion(score, "Chile");
        kenyaWas = Opinion(score, "Kenya");
        Call(Get(sim, "Battles"), "NeutralShipsSunk", plan, new List<(string, string, string, bool)> { ("Merchant", "red", "a", false), ("Fishing", "red", "b", false), ("Merchant", null, "c", false), ("Whale", "red", "d", false) });
        Check(!Stopped(), "neutral losses are read");
        Near(Tally(score, "red", "Ships"), 1, "one neutral merchant by Red"); Near(Tally(score, "red", "Boats"), 1, "one boat by Red"); Near(Tally(score, "blue", "Ships"), 0, "none by Blue");
        Near(Opinion(score, "Kenya"), Math.Min(100, kenyaWas + 40), "Kenya turns from Red"); Near(Opinion(score, "Chile"), chile + 7, "Chile less so");

        // Friends: credits, and reports of the enemy off the coast.
        ((IDictionary<string, double>)Get(score, "Opinions"))["Kenya"] = 80;
        object raider = ((IEnumerable)Get(state, "TaskForces")).Cast<object>().First(t => (string)Get(t, "SideId") == "red" && !(bool)Get(t, "AtSea") && Get(t, "Convoy") == null &&
            Call(Get(sim, "Detection"), "KindOf", t).ToString() == "Surface");
        Set(raider, "PortId", null); Set(raider, "Position", P(-4.5, 40.5));
        var contacts = (IDictionary)Get(Call(state, "IntelOf", "blue"), "Contacts");
        contacts.Remove(Get(raider, "Id"));
        int friends = ((List<string>)Call(score, "Friends", "blue")).Count, pay = (int)Call(score, "Pay", "blue");
        Set(score, "Watch", Get(state, "Now"));
        object world = Call(R("WorldScore"), "Of", state);
        Call(R("WorldScore"), "Watch", world, state);
        Check(contacts.Contains(Get(raider, "Id")) && (string)Get(contacts[Get(raider, "Id")], "Source") == "Kenya's coast watch", "Kenya reports the raider to Blue");
        var purse = (Dictionary<string, int>)Get(state, "Points");
        int had = purse["blue"];
        Call(R("WorldScore"), "Pay", world, state);
        Check(friends >= 1 && pay >= 20 && purse["blue"] == had + pay, "friendly countries' credits arrive: " + pay);
        Check(((IEnumerable)Get(state, "Messages")).Cast<object>().Any(m => ((string)Get(m, "Text")).StartsWith("Credits from friendly countries: +" + pay)), "and are told");
        var flagsNow = (Dictionary<string, string>)Call(R("WorldScore"), "Flags", world, state);
        Check(flagsNow["Kenya"] == "red", "the raider shows Red's flag off Kenya");

        // The page.
        var lines = (List<string>)Call(R("WorldScore"), "Report", state, "blue");
        foreach (string line in lines) Console.WriteLine("  | " + line);
        Check(lines[0].StartsWith("#CAMPAIGN SCORE") && lines.Any(l => l.StartsWith("Partner: Kenya +80")), "the page shows the score and Kenya");

        // 3. Saved and loaded by DCM; and by DCM alone, as without MNO.
        object header = New(T("Core.State.CampaignSave").GetNestedType("Header", All));
        Set(header, "CampaignId", Get(definition, "id"));
        string json = (string)Call(T("Core.State.CampaignSave"), "Write", state, header);
        var parsed = (Dictionary<string, object>)Call(R("StormSidecar"), "ParseJson", json);
        Check(parsed.Keys.SequenceEqual(new[] { "$id", "Header", "State", "SestGco" }), "the save is DCM's own with the record behind it: " + string.Join(" ", parsed.Keys));
        object Load(string text)
        {
            var a = new object[] { text, definition, null, null };
            object loaded = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, a);
            Check(loaded != null, "DCM reads the save: " + a[3]);
            Set(loaded, "Definition", definition);
            return loaded;
        }
        object back = Score(Load(json));
        Check(!ReferenceEquals(back, score) && Text(back) == Text(score), "the loaded game has the saved game's score");
        object earlier = Score(Load(json.Substring(0, json.LastIndexOf(",\"SestGco\":", StringComparison.Ordinal)) + "}"));
        Check(Points(earlier, "blue") == 0 && (DateTime)Get(earlier, "Since") == (DateTime)Get(state, "Now"), "a save made before this counts from where it stands");
        object broken = Score(Load(json.Replace("\"since\":", "\"sunce\":")));
        Check(Points(broken, "blue") == 0 && !Stopped(), "a damaged record begins again and stops nothing");

        // The loaded game goes on.
        object state2 = Load(json);
        object sim2 = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state2, nav, units });
        double arrived = Tally(Score(state2), "blue", "Arrived");
        for (var t = (DateTime)Get(state2, "Now"); t < begin.AddDays(Math.Ceiling(days) + 0.1); ) { t = t.AddMinutes(30); Call(sim2, "Advance", t); }
        Check(!Stopped() && Tally(Score(state2), "blue", "Arrived") > arrived && Tally(Score(state2), "blue", "FriendDays") >= 1, "a loaded war counts on from there");

        // Another author's campaign is left alone.
        Set(definition, "id", "somebody.elses");
        Check(Score(state) == null && ((List<string>)Call(R("WorldScore"), "Report", state, "blue")).Count == 0 && !((string)Call(T("Core.State.CampaignSave"), "Write", state, header)).Contains("SestGco"), "other campaigns have no score and plain saves");
        Console.WriteLine("World score: " + checks + " checks passed against Dynamic Campaign Mod's own campaign simulation; no Unity, stand-in units and seas, no PC gameplay claim.");
    }
}
