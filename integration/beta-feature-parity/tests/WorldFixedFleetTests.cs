using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Sest.RuntimeFixes;

// The fixed fleet of Global Command Operations.
// First the fleet ledger on its own (FleetLedgerRules.cs is built into this
// test: it needs no game and no Dynamic Campaign Mod). Then WorldFixedFleet.cs
// on DCM's own campaign code, started from GCO's own campaign with a made up
// unit list: a new war with and without the choice, the Shipyard's and the
// Admiralty's own Order and Ask, an enemy group made from the reserve, a ship
// struck off by DCM's own HullNames.Sunk, and DCM's own save written and read.
// No Unity, nothing drawn, no battle fought, no days of war run.
// Usage: WorldFixedFleetTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldFixedFleetTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static FieldInfo Field(object value, string name)
    {
        for (Type t = value.GetType(); t != null; t = t.BaseType) if (t.GetField(name, All) is FieldInfo f) return f;
        return null;
    }
    static object Get(object value, string name) => Field(value, name) is FieldInfo f ? f.GetValue(value) : value.GetType().GetProperty(name, All).GetValue(value, null);
    static void Set(object value, string name, object to) => Field(value, name).SetValue(value, to);
    static object New(Type t) => Activator.CreateInstance(t, true);
    static object Static(Type t, string method, params object[] args)
    {
        var m = t.GetMethods(All).Single(x => x.IsStatic && x.Name == method && x.GetParameters().Length == args.Length);
        try { return m.Invoke(null, args); } catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static IEnumerable<object> Each(object list) => ((IEnumerable)list).Cast<object>();

    // Made up ships: a submarine by her name, a craft of 400 t by hers, every other ship 8,000 t; worth 100 to 499 by name.
    internal static int Worth(string unit) { int h = 17; foreach (char c in unit) h = unchecked(h * 31 + c); return 100 + (int)((uint)h % 400); }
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
                        Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", (double)Worth(unit)); Set(value, "IsMobile", true);
                        Set(value, "DisplacementT", unit.Contains("made_up_craft") ? 400.0 : 8000.0);
                        break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); break;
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
    static bool Sub(string unit) => new[] { "_ssn", "_ssk", "_ss_", "ssb", "ssg" }.Any(unit.Contains);

    // ---- The ledger alone ---------------------------------------------------------

    static void Ledger()
    {
        var l = new FleetLedger();
        Check(l.MayBuild(FleetLedger.Build.Aircraft, 0) && l.MayBuild(FleetLedger.Build.Troops, 0) && l.MayBuild(FleetLedger.Build.Ship, 999.9)
            && !l.MayBuild(FleetLedger.Build.Ship, 1000) && !l.MayBuild(FleetLedger.Build.Ship, 9000), "aircraft, troops and craft under 1,000 t are built, a ship of 1,000 t is not");
        l.SmallCraftTonnes = 0;
        Check(!l.MayBuild(FleetLedger.Build.Ship, 10), "at 0 t no ship at all is built");
        l.SmallCraftTonnes = FleetLedger.DefaultSmallCraftTonnes;

        var sea = new Dictionary<string, int> { ["dd"] = 3, ["ff"] = 2, ["ssk"] = 2 };
        l.Sight("red", sea);
        Check(l.Of("red").StartTotal == 7 && l.ReserveTotal("red", sea) == 0, "the first look takes in what is at sea, none in reserve");
        l.Sight("red", sea);
        Check(l.Of("red").StartTotal == 7, "a second look adds nothing");

        // Two destroyers and a submarine sail home; one destroyer at sea is sunk.
        sea = new Dictionary<string, int> { ["dd"] = 1, ["ff"] = 2, ["ssk"] = 1 };
        Check(l.Reserve("red", "dd", sea) == 2 && l.Reserve("red", "ssk", sea) == 1 && l.Reserve("red", "ff", sea) == 0, "ships off the map are the reserve");
        sea["dd"] = 0;
        Check(l.Lose("red", "dd", 41) && !l.Lose("red", "dd", 41) && l.Of("red").LostTotal == 1, "a loss told twice counts once");
        Check(l.Reserve("red", "dd", sea) == 2 && l.Of("red").StartTotal == 7, "a ship sunk at sea leaves the reserve as it was");
        l.Sight("red", sea);
        Check(l.Of("red").StartTotal == 7, "a look after a loss adds nothing");

        string Kind(string u) => u.StartsWith("ss") ? "submarine" : "surface";
        double Strength(string u) => u == "dd" ? 300 : u == "ff" ? 200 : u == "cg" ? 500 : 250;
        var given = l.Draw("red", new[] { "dd", "dd", "dd", "ssk", "ssk", "cg" }, sea, Kind, Strength);
        Check(given.SequenceEqual(new[] { "dd", "dd", null, "ssk", null, null }), "a group gets the ships there are: " + string.Join(",", given.Select(g => g ?? "-")));
        Check(l.Reserve("red", "dd", sea) == 2, "asking takes nothing: what is afloat is told by the host");

        // A frigate goes home: she stands in for a destroyer that is not there, never for a submarine.
        sea["ff"] = 1;
        given = l.Draw("red", new[] { "dd", "dd", "dd", "ssk", "ssk" }, sea, Kind, Strength);
        Check(given.SequenceEqual(new[] { "dd", "dd", "ff", "ssk", null }), "a like ship takes the place of one that is gone: " + string.Join(",", given.Select(g => g ?? "-")));

        // Nearest in strength, the first in order on a tie.
        var t = new FleetLedger();
        t.Sight("x", new Dictionary<string, int> { ["a"] = 1, ["b"] = 1, ["c"] = 1 });
        var none = new Dictionary<string, int>();
        double S(string u) => u == "a" ? 100 : u == "b" ? 300 : u == "c" ? 300 : 290;
        Check(t.Draw("x", new[] { "q" }, none, u => "s", S)[0] == "b" && t.Draw("x", new[] { "q", "q", "q", "q" }, none, u => "s", S).SequenceEqual(new[] { "b", "c", "a", null }), "the nearest in strength first, in the same order every time");

        // A country joins: its ships are taken in. A ship lost that was never seen was there all the same.
        sea["new_dd"] = 4;
        l.Sight("red", sea);
        Check(l.Of("red").StartTotal == 11, "ships that join the side are taken in");
        l.Lose("red", "raider");
        Check(l.Of("red").StartTotal == 12 && l.Reserve("red", "raider", sea) == 0, "an unseen ship lost was one of the fleet");

        // Held back (maintenance), and given back.
        Check(l.Hold("red", "dd", 5, sea) == 2 && l.Reserve("red", "dd", sea) == 0 && l.Release("red", "dd", 1) == 1 && l.Reserve("red", "dd", sea) == 1, "ships held back are not drawn until released");
        l.Sight("red", sea);
        Check(l.Of("red").StartTotal == 12, "a ship held back is not counted twice");

        // Saved and read: the same ledger, the same text.
        var saved = l.Save();
        var back = FleetLedger.Load(saved);
        Check(Text(back.Save()) == Text(saved) && back.Of("red").StartTotal == 12 && back.Of("red").LostTotal == 2 && !back.Lose("red", "dd", 41) && back.Reserve("red", "dd", sea) == 1, "a saved ledger comes back the same");
        saved["format"] = "mno-fleet-ledger/2";
        bool refused = false;
        try { FleetLedger.Load(saved); } catch (FormatException) { refused = true; }
        Check(refused, "a later format is refused, not guessed at");
    }

    static string Text(object value)
    {
        if (value is IDictionary<string, object> d) return "{" + string.Join(",", d.Select(p => p.Key + ":" + Text(p.Value))) + "}";
        if (value is IEnumerable e && !(value is string)) return "[" + string.Join(",", e.Cast<object>().Select(Text)) + "]";
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    // ---- On Dynamic Campaign Mod -----------------------------------------------------

    static void Main(string[] args)
    {
        Ledger();
        int alone = checks;

        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var harmony = Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string version = dcm.GetName().Version.ToString(3);
        Type hook = R("WorldFixedFleet");
        void Runs() => Check(!(bool)hook.GetField("stopped", All).GetValue(null), "the fixed fleet has not stopped itself");
        void Choose(bool on) => hook.GetField("Chosen", All).SetValue(null, on);
        bool On(object state) => (bool)Static(hook, "On", state);

        Static(hook, "Bind", dcm);
        Static(hook, "Hook");
        Runs();

        // Every hook is in DCM's own method.
        foreach (string name in new[] { "create", "write", "read", "sunk", "castMake", "subsMake", "order", "ask", "deliverShips" })
        {
            var target = (MethodBase)hook.GetField(name, All).GetValue(null);
            object info = harmony.GetType("HarmonyLib.Harmony", true).GetMethod("GetPatchInfo", All).Invoke(null, new object[] { target });
            Check(info != null && ((IEnumerable<string>)Get(info, "Owners")).Any(o => o.Contains("world-fixed-fleet")), name + " is hooked");
        }

        object units = new Units().GetTransparentProxy();
        object definition = Static(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
        object map = T("Core.Geo.Heightmap").GetMethods(All).Single(m => m.Name == "Made").Invoke(null, new[] { Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000) });
        object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
        object state = null, sim = null;
        void War()
        {
            object options = New(T("Core.State.StartOptions"));
            Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
            Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
            state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
            sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
            Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
        }
        object header = New(T("Core.State.CampaignSave").GetNestedType("Header", All));
        Set(header, "CampaignId", Get(definition, "id"));
        string Write(object of) => (string)Static(T("Core.State.CampaignSave"), "Write", of, header);
        object Read(string text)
        {
            var a = new object[] { text, definition, null, null };
            object loaded = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, a);
            Check(loaded != null, "DCM reads the save: " + a[3]);
            return loaded;
        }
        List<object> Groups(string side) => Each(Get(state, "TaskForces")).Where(g => (string)Get(g, "SideId") == side && Get(g, "Convoy") == null).ToList();
        int Hulls(string side) => Groups(side).Sum(g => Each(Get(g, "Ships")).Count());
        object ShipEntry(Func<object, bool> which) => Each(Get(definition, "catalogue")).First(e => (string)Get(e, "side") == "blue" && which(e));
        string Order(object entry)
        {
            object yards = Get(sim, "Shipyards");
            var m = yards.GetType().GetMethods(All).Single(x => x.Name == "Order" && !x.IsStatic);
            var a = m.GetParameters().Select((p, i) => i == 0 ? entry : p.HasDefaultValue ? p.DefaultValue : null).ToArray();
            try { return (string)m.Invoke(yards, a); } catch (TargetInvocationException ex) { return "DCM: " + ex.InnerException.GetType().Name; }
        }
        const string Ours = "fixed fleet";
        object warship = ShipEntry(e => !(bool)Get(e, "aircraft") && !(bool)Get(e, "ground")), aircraft = ShipEntry(e => (bool)Get(e, "aircraft"));

        // 1. Without the choice: DCM's own war, nothing kept, a plain save.
        Choose(false);
        War();
        Check(!On(state) && !(Order(warship) ?? "").Contains(Ours) && !Write(state).Contains("SestFleet") && ((List<string>)Static(hook, "Report", state, "blue")).Count == 0,
            "without the choice ships are ordered as before and the save is DCM's own");
        var asked = new List<string> { "anything", "at_all" };
        Static(hook, "FromReserve", state, units, "red", asked, null);
        Check(asked.Count == 2, "without the choice the enemy's groups are DCM's own");
        object plainState = state;
        object plainSim = sim;

        // 2. With it: the ledger holds the enemy's fleet of the first day.
        Choose(true);
        War();
        Runs();
        Check(On(state) && !On(plainState), "a new war with the choice has a fixed fleet, the other one still has none");
        object fleet = Static(hook, "Of", state), ledger = Get(fleet, "Ledger");
        var sides = (IDictionary)Get(ledger, "Sides");
        int redAtStart = Hulls("red");
        Check(redAtStart > 100 && sides.Contains("red") && !sides.Contains("blue") && (int)Get(sides["red"], "StartTotal") == redAtStart, "the enemy's " + redAtStart + " ships of the first day are his fleet; the player's are not counted");

        // 3. The yards: no warship, but aircraft and craft as DCM decides.
        string no = Order(warship);
        Check(no != null && no.Contains(Ours) && no.Contains("1,000 t") && Each(Get(state, "BuildOrders")).Count() == 0, "a warship is not built: " + no);
        Check(!(Order(aircraft) ?? "").Contains(Ours), "aircraft are DCM's to decide");
        object craft = New(T("Core.Data.CatalogueEntry"));
        Set(craft, "unit", "made_up_craft_1"); Set(craft, "side", "blue"); Set(craft, "nation", Get(warship, "nation"));
        Check(!(Order(craft) ?? "").Contains(Ours), "a craft of 400 t is DCM's to decide");

        // The Admiralty of a Career: the same answer for a ship, in DCM's own form.
        object request = New(T("Core.Sim.RequestClass"));
        Set(request, "Unit", Get(warship, "unit"));
        object admiralty = Get(sim, "Admiralty");
        object answer = admiralty.GetType().GetMethod("Ask", All).Invoke(admiralty, new[] { request, false });
        Check(Get(answer, "Answer").ToString() == "Refused" && ((string)Get(answer, "Refused")).Contains(Ours) && !(bool)Get(answer, "Granted"), "a request for a ship is refused the same way");

        // 4. The enemy's groups come from his reserve.
        asked = Groups("red").SelectMany(g => Each(Get(g, "Ships"))).Select(h => (string)Get(h, "UnitIni")).Take(3).ToList();
        Static(hook, "FromReserve", state, units, "red", asked, null);
        Check(asked.Count == 0 && (int)Get(fleet, "Refused") == 3, "with every ship at sea a new group has no ships");
        var mine = new List<string> { "anything" };
        Static(hook, "FromReserve", state, units, "blue", mine, null);
        Check(mine.Count == 1, "the player's own side is never touched");

        // Two groups go home, as when DCM takes them off the map.
        string Navy(string unit) => (string)Static(hook, "NavyOf", state, "red", unit);
        var home = Groups("red").Where(g => Each(Get(g, "Ships")).Count() >= 2 && Each(Get(g, "Ships")).All(h => !Sub((string)Get(h, "UnitIni")))
                && Each(Get(g, "Ships")).Select(h => Navy((string)Get(h, "UnitIni"))).Distinct().Count() == 1)
            .GroupBy(g => Navy((string)Get(Each(Get(g, "Ships")).First(), "UnitIni"))).Where(n => n.Select(g => (string)Get(Each(Get(g, "Ships")).First(), "UnitIni")).Distinct().Count() >= 2)
            .OrderBy(n => n.Key, StringComparer.Ordinal).First().GroupBy(g => (string)Get(Each(Get(g, "Ships")).First(), "UnitIni")).Select(c => c.First()).Take(2).ToList();
        Check(home.Count == 2, "two enemy surface groups of one navy to send home");
        foreach (object g in home) ((IList)Get(state, "TaskForces")).Remove(g);
        var gone = home.SelectMany(g => Each(Get(g, "Ships"))).ToList();
        var classes = gone.Select(h => (string)Get(h, "UnitIni")).ToList();
        asked = classes.ToList();
        var navies = classes.Select((c, i) => "navy" + i).ToList();
        Static(hook, "FromReserve", state, units, "red", asked, navies);
        Check(asked.SequenceEqual(classes) && navies.Count == classes.Count && (int)Get(fleet, "Drawn") == classes.Count, "the ships that went home come out again, and only they");
        asked = classes.Concat(classes).ToList();
        Static(hook, "FromReserve", state, units, "red", asked, null);
        Check(asked.Count == classes.Count, "never more of them than there are");

        // One of them is sunk, by DCM's own record, told twice.
        object lost = gone[0];
        string lostClass = (string)Get(lost, "UnitIni");
        Static(T("Core.Sim.HullNames"), "Sunk", state, "red", lost);
        Static(T("Core.Sim.HullNames"), "Sunk", state, "red", lost);
        Check((int)Get(sides["red"], "LostTotal") == 1 && (int)Get(sides["red"], "StartTotal") == redAtStart, "a ship struck off is lost once");
        asked = classes.ToList();
        Static(hook, "FromReserve", state, units, "red", asked, null);
        Check(asked.Count == classes.Count - 1, "the sunk ship does not come out again: " + asked.Count + " of " + classes.Count);
        // Asked for alone when none of her class is left, a like ship from the reserve sails in her place.
        var afloat = (Dictionary<string, int>)Static(hook, "Afloat", state, "red");
        int left = (int)ledger.GetType().GetMethod("Reserve", All).Invoke(ledger, new object[] { "red", lostClass, afloat });
        asked = Enumerable.Repeat(lostClass, left + 1).ToList();
        Static(hook, "FromReserve", state, units, "red", asked, null);
        Check(asked.Count == left + 1 && asked.Take(left).All(c => c == lostClass) && asked[left] != lostClass && classes.Contains(asked[left]) && (int)Get(fleet, "Stood") == 1,
            "a like ship from the reserve stands in for her: " + asked[left]);
        Check(Navy(asked[left]) == Navy(lostClass), "and she is of the same navy: " + Navy(lostClass));
        // A group that would sail at under half its strength does not sail.
        asked = new List<string> { asked[left], "zz_no_such_ship_1", "zz_no_such_ship_2", "zz_no_such_ship_3" };
        Static(hook, "FromReserve", state, units, "red", asked, null);
        Check(asked.Count == 0, "one ship of four asked is no group");
        asked = new List<string> { classes[1], "zz_no_such_ship_1" };
        Static(hook, "FromReserve", state, units, "red", asked, null);
        Check(asked.Count == 1 && asked[0] == classes[1], "one of two is");

        // 5. The page.
        var lines = (List<string>)Static(hook, "Report", state, "blue");
        Check(lines.Count == 4 && lines[0].StartsWith("#FIXED FLEET") && lines[1].Contains(redAtStart.ToString("N0")) && lines[1].EndsWith("1 lost for good"), "World Operations tells it: " + string.Join(" / ", lines));

        // 6. Saved and loaded by DCM; the member sits before MNO's others.
        string json = Write(state);
        var parsed = (Dictionary<string, object>)Static(R("StormSidecar"), "ParseJson", json);
        Check(parsed.Keys.Last() == "SestFleet" && ((Dictionary<string, object>)parsed["SestFleet"])["format"] as string == "mno-fleet-ledger/1", "the save is DCM's own with the ledger behind it: " + string.Join(" ", parsed.Keys));
        string member = (string)Static(hook, "Member", json);
        string others = (string)Static(hook, "Insert", "{\"State\":{\"a\":\"}\"},\"SestJoined\":[1],\"SestGco\":{\"b\":{}}}", member);
        Check(others.IndexOf("SestFleet", StringComparison.Ordinal) < others.IndexOf("SestJoined", StringComparison.Ordinal) && (string)Static(hook, "Member", others) == member
            && ((Dictionary<string, object>)Static(R("StormSidecar"), "ParseJson", others)).Keys.SequenceEqual(new[] { "State", "SestFleet", "SestJoined", "SestGco" }), "it goes before the score and the joined countries, and is found again between them");
        Choose(false);
        object loaded = Read(json);
        Set(loaded, "Definition", definition);
        object ledger2 = Get(Static(hook, "Of", loaded), "Ledger");
        var red2 = ((IDictionary)Get(ledger2, "Sides"))["red"];
        Check(On(loaded) && (int)Get(red2, "StartTotal") == redAtStart && (int)Get(red2, "LostTotal") == 1, "a loaded game keeps its fixed fleet and its losses, whatever the start page says now");
        Static(T("Core.Sim.HullNames"), "Sunk", loaded, "red", lost);
        Check((int)Get(red2, "LostTotal") == 1, "and knows the ships it has already counted");
        Choose(true);
        object plainLoaded = Read(Write(plainState));
        Check(!On(plainLoaded), "a game begun without it never gets it");
        Check(((Dictionary<string, object>)Static(R("StormSidecar"), "ParseJson", json.Replace((string)hook.GetField("Key", All).GetValue(null) + member, ""))).Keys.Last() != "SestFleet" && !On(Read(json.Replace((string)hook.GetField("Key", All).GetValue(null) + member, ""))),
            "without the member it is DCM's own save");

        // 7. Another author's campaign is left alone, also with the choice taken.
        Set(definition, "id", "somebody.elses");
        War();
        Check(!On(state) && !(Order(warship) ?? "").Contains(Ours) && !Write(state).Contains("SestFleet"), "other campaigns have no fixed fleet and plain saves");
        Runs();
        Console.WriteLine("World fixed fleet: " + checks + " checks passed (" + alone + " on the fleet ledger alone, the rest against Dynamic Campaign Mod " + version + "'s own campaign code: new war, Shipyard, Admiralty, enemy groups, losses, save and load); no Unity, stand-in units, no days of war run here. No PC gameplay claim.");
    }
}
