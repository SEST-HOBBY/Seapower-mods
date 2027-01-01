using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Runtime.Serialization;

// Missiles dropped from a transport in a pallet box (PalletStrikes.cs and its
// rules), with the hooks installed on the real DynamicCampaignMod.dll:
// 1. every missile of the captured mods and of MNO: the boxes are found by
//    their own files, with their round, count and speed, and nothing else is.
// 2. DCM's own unit list gives a box its round's speed and all its power.
// 3. DCM's own campaign (an all-sea map, as in WorldNuclearTests.cs): four
//    C-17A release sixteen boxes 380 nm from a base. DCM alone makes them
//    sixteen missiles at 85 kn. With the hooks they are 256 at 500 kn, a
//    strike already on its way flies on at 500 kn, and it hits as 256 do.
// 4. SalvosFlyOn.cs: a battle's result brought in by DCM's own Battles.Apply
//    moves the missiles on by the hours it took.
// 5. DecoyRounds.cs: the MALD decoys lose the warhead DCM gave them.
// No Unity, nothing drawn, no battle fought.
// Usage: PalletStrikesTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json> <mods-source> <SEST_Integration>
static class PalletStrikesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Box16 = "usaf_rd_box16", Round = "usaf_agm-189a_rdp";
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

    // Section|key -> text of an ammunition file, an alias on top of the file it names.
    static readonly Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string, string> Ini(string ammo)
    {
        if (!files.TryGetValue(ammo, out string path)) return null;
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        foreach (string raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.StartsWith("#!alias ")) foreach (var v in Ini(Path.GetFileNameWithoutExtension(line.Substring(8).Trim())) ?? new Dictionary<string, string>()) values[v.Key] = v.Value;
            else if (line.StartsWith("[") && line.Contains("]")) section = line.Substring(1, line.IndexOf(']') - 1);
            else if (line.Length > 0 && line[0] != '#' && line.IndexOf('=') is int at && at > 0) values[section + "|" + line.Substring(0, at).Trim()] = line.Substring(at + 1);
        }
        return values;
    }
    static Func<string, string, string> Reader(string ammo) => Ini(ammo) is Dictionary<string, string> ini ? (section, key) => ini.TryGetValue(section + "|" + key, out string v) ? v : "" : (Func<string, string, string>)null;
    static double Number(Func<string, string, string> file, string section, string key) =>
        double.TryParse(file(section, key).Split(new[] { "//" }, StringSplitOptions.None)[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : 0;

    // What DCM's unit list reads from the file, for what this test needs.
    static object Spec(string ammo)
    {
        object spec = New(T("Core.Data.WeaponSpec"));
        Set(spec, "Key", ammo);
        if (Reader(ammo) is Func<string, string, string> file)
        {
            Set(spec, "Category", Enum.Parse(T("Core.Data.AmmoCategory"), "Missile"));
            Set(spec, "Asuw", true); Set(spec, "Land", file("General", "LandAttackCapability").Trim().Length > 0);
            Set(spec, "RangeNm", Number(file, "Guidance", "MaxLaunchRange")); Set(spec, "SpeedKnots", Number(file, "Guidance", "MaxVelocity")); Set(spec, "Power", Number(file, "WarheadData", "Power") is double stated && stated > 0 ? stated : 25.0);
            Set(spec, "TerminalKnots", Get(spec, "SpeedKnots")); Set(spec, "AltitudeFt", Number(file, "Guidance", "SeaSkimmingAlt")); Set(spec, "WeightKg", Number(file, "General", "Mass"));
        }
        return spec;
    }

    // DCM's own UnitCatalog with its weapons already read: its Weapon method answers without the game.
    static object Catalog()
    {
        object made = FormatterServices.GetUninitializedObject(T("Game.Units.UnitCatalog"));
        var specs = (IDictionary)New(typeof(Dictionary<,>).MakeGenericType(typeof(string), T("Core.Data.WeaponSpec")));
        foreach (string ammo in files.Keys) specs[ammo] = Spec(ammo);
        // A round named by a file but not captured, as DCM reads a missing file: nothing known.
        foreach (string ammo in files.Keys)
            for (int i = 1; i < 6; i++)
                if (Reader(ammo)("Models", "Submunition" + i + "Ammunition").Split('/')[0].Trim() is string inside && inside.Length > 0 && !specs.Contains(inside)) specs[inside] = Spec(inside);
        Set(made, "_weapons", specs);
        return made;
    }

    // The unit list the campaign asks: weapons from DCM's UnitCatalog, the rest made up.
    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal object Weapons;
        internal Units() : base(T("Core.Data.IUnitCatalog")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "", key = method.Name + "|" + unit;
            if (method.Name == "Weapon") return new ReturnMessage(files.ContainsKey(unit) ? Call(Weapons, "Weapon", unit) : Spec(unit), null, 0, call.LogicalCallContext, call);
            if (!made.TryGetValue(key, out object value))
            {
                switch (method.Name)
                {
                    case "Ship": value = New(T("Core.Data.ShipSpec")); Set(value, "IniName", unit); Set(value, "FuelT", 1000.0); Set(value, "EnduranceNm", 6000.0); Set(value, "Value", 300.0); Set(value, "IsMobile", true); break;
                    case "Aircraft": value = New(T("Core.Data.AircraftSpec")); Set(value, "IniName", unit); Set(value, "DisplayName", unit); break;
                    case "DisplayName": case "AmmoName": value = unit; break;
                    case "AmmoCategory": value = Enum.Parse(T("Core.Data.AmmoCategory"), files.ContainsKey(unit) ? "Missile" : "Other"); break;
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
        foreach (string mod in Directory.GetDirectories(Path.GetFullPath(args[4])).OrderBy(d => d, StringComparer.Ordinal).Concat(new[] { Path.GetFullPath(args[5]) }))
            if (Directory.Exists(Path.Combine(mod, "ammunition")))
                foreach (string f in Directory.GetFiles(Path.Combine(mod, "ammunition"), "*.ini"))
                    if (!File.ReadLines(f).Any(l => l.StartsWith("#!extend") || l.StartsWith("#!prepend"))) files[Path.GetFileNameWithoutExtension(f)] = f;

        // 1. Every ammunition file.
        var read = R("PalletBox").GetMethod("Read", All);
        var boxes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string ammo in files.Keys)
        {
            object box = read.Invoke(null, new object[] { Reader(ammo) });
            if (box == null || !(Reader((string)Get(box, "Round")) is Func<string, string, string> inside) || !(bool)Call(box, "Carries", Number(inside, "Guidance", "MaxVelocity"))) continue;
            boxes[ammo] = Get(box, "Count") + " " + Get(box, "Round") + " " + Get(box, "Knots") + " > " + Number(inside, "Guidance", "MaxVelocity");
        }
        foreach (var b in boxes) Console.WriteLine("  " + b.Key + ": " + b.Value);
        var expected = new Dictionary<string, string>
        {
            { "usaf_rd_box12", "9 usaf_agm-189a_rdp 85 > 500" }, { "usaf_rd_box16", "16 usaf_agm-189a_rdp 85 > 500" },
            { "usaf_rd_box158b", "9 usn_agm-158b-2 85 > 595" }, { "usaf_rd_box158b6", "6 usn_agm-158b-2 85 > 595" },
            { "usaf_rd_box158c", "9 usn_agm-158c-3 85 > 595" }, { "usaf_rd_box158c6", "6 usn_agm-158c-3 85 > 595" },
            { "mno_rd_box_taurus6", "6 eu_kepd_350 85 > 650" }, { "mno_rd_box_scalp6", "6 fr_scalp-eg 85 > 550" }, { "mno_rd_box_stormshadow6", "6 eu_scalp-eg 85 > 550" },
            { "mno_rd_box_cj20_6", "6 plaaf_cj-20 85 > 520" }, { "mno_rd_box_akf98_6", "6 plaaf_yj-98 85 > 550" }, { "mno_rd_box_kh101_4", "4 KH-101 85 > 496" },
        };
        foreach (var e in expected) Check(boxes.TryGetValue(e.Key, out string got) && got == e.Value, e.Key + " holds " + e.Value + ": " + got);
        // The strike planner's timing (owner's play test, 1 January 2027: boxes of LRASM at 75 to 118 nm read "flight 0:40").
        object lrasm = read.Invoke(null, new object[] { Reader("usaf_rd_box158c6") });
        double out6 = Convert.ToDouble(Get(lrasm, "Release")), flight = Convert.ToDouble(Call(lrasm, "Flight", 118.0, 595.0));
        Check(out6 > 10 && out6 < 30, "the last LRASM has left its box after " + out6 + " s");
        Check(Math.Abs(flight - (out6 + 118.0 / 595 * 3600)) < 0.01 && flight > 700, "a box at 118 nm needs " + flight + " s to the hit, not the box's 40 s");
        Check((double)R("PalletBox").GetMethod("Speed", All).Invoke(null, new object[] { Reader("usn_agm-158c-3") }) == 595, "the round's own speed is read from its file");
        // MNO's own release (PalletRelease.cs): every box lets out as many missiles as it holds, before it is gone itself.
        foreach (string name in expected.Keys)
        {
            object b = read.Invoke(null, new object[] { Reader(name) });
            int Due(double at) => (int)Call(b, "Due", at);
            double gone = Number(Reader(name), "Guidance", "MaxFlightTime");
            Check(Due(0) == 0 && Due(8.9) == 0 && Due(9) == 1 && Due(gone - 5) == (int)Get(b, "Count"), name + ": none at once, the first after 9 s, all well before " + gone + " s");
            var places = Each(Get(b, "Drops")).Select(d => Get(d, "X") + "," + Get(d, "Y") + "," + Get(d, "Z")).ToList();
            Check(places.Distinct().Count() == places.Count, name + ": each missile has its own place in the box");
            var looks = Each(Get(b, "Looks")).ToList();
            Check(looks.Count >= 2 && Convert.ToDouble(Get(looks[0], "From")) == 4 && Convert.ToSingle(Get(looks[0], "X")) == 78, name + ": packed for 4 s, then hanging under its parachute");
        }
        Check((int)Call(lrasm, "Due", 9.3) == 2 && (int)Call(lrasm, "Due", 10.9) == 3 && (int)Call(lrasm, "Due", 11.0) == 4, "the six LRASM leave in two rows of three");
        string Split(int targets, int missiles)
        {
            var sent = new int[targets];
            for (int i = 0; i < missiles; i++) sent[(int)R("PalletBox").GetMethod("Next", All).Invoke(null, new object[] { sent })]++;
            return string.Join(",", sent);
        }
        Check(Split(1, 6) == "6" && Split(4, 6) == "2,2,1,1" && Split(4, 24) == "6,6,6,6" && Split(8, 6) == "1,1,1,1,1,1,0,0", "missiles shared out evenly, the one aimed at first");
        Check(files.Count > 1000 && !boxes.ContainsKey("wp_r-500"), "a missile that sheds chaff is not a box (" + files.Count + " files)");
        // Another mod's box is welcome, but it is to be looked at once.
        Check(boxes.Count == expected.Count, "and nobody else's missile is taken for one: " + string.Join(", ", boxes.Keys.Except(expected.Keys)));

        // 2 and 3 before the hooks: Dynamic Campaign Mod's own reading.
        var hook = R("PalletStrikes");
        hook.GetField("Open", All).SetValue(null, (Func<string, Func<string, string, string>>)Reader);
        void Runs() => Check(!(bool)hook.GetField("stopped", All).GetValue(null), "nothing stopped itself");
        object own = Catalog();
        Check((double)Get(Call(own, "Weapon", Box16), "SpeedKnots") == 85 && (double)Get(Call(own, "Weapon", Box16), "Power") == 1, "DCM alone reads the box: 85 kn, warhead power 1");
        var unitProxy = new Units { Weapons = own };
        object units = unitProxy.GetTransparentProxy();
        bool war = dcm.GetType("DynamicCampaignMod.UI.Start.StartPage", false) != null;
        object state = null, sim = null, strikes = null;
        if (war)
        {
            object definition = Call(T("Core.Data.CampaignDefinition"), "Load", Path.GetFullPath(args[3]));
            object map = Call(T("Core.Geo.Heightmap"), "Made", Get(definition, "bounds"), (Func<double, double, short>)((la, lo) => -2000));
            object nav = T("Core.Geo.NavGrid").GetConstructors(All).First(c => c.GetParameters().Length == 2).Invoke(new[] { map, Get(definition, "bounds") });
            object options = New(T("Core.State.StartOptions"));
            Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", 7); Set(options, "NewRules", true);
            Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
            state = T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, units, options });
            sim = T("Core.Sim.CampaignSim").GetConstructors(All).First(c => c.GetParameters().Length == 3).Invoke(new[] { state, nav, units });
            Check(T("Core.Sim.GameStart").GetMethod("Apply", All).Invoke(null, new[] { sim, options }) == null, "the war starts");
            Call(sim, "Open");
            strikes = Get(sim, "Strikes");
        }
        object target = !war ? null : Each(Get(Get(state, "Definition"), "bases")).First(b => (string)Call(state, "OwnerOf", Get(b, "id")) == "red" && Get(b, "kind").ToString() == "AirBase");
        IList Salvos() => (IList)Get(state, "Salvos");
        int next = 9000;
        // Four transports 380 nm from the base, at the release point; DCM's own release makes the salvos.
        List<object> Release(string box, int n, out object flight)
        {
            object at = Call(state, "Position", target);
            flight = New(T("Core.State.Flight"));
            Set(flight, "Id", next += 100); Set(flight, "Name", "Falcon 4"); Set(flight, "SideId", "blue"); Set(flight, "Nation", "USA"); Set(flight, "UnitIni", "usaf_c-17a_rd");
            Set(flight, "Position", T("Core.Geo.GeoPoint").GetMethod("Offset", All).Invoke(null, new[] { at, 270.0, 380.0 }));
            Set(flight, "SpeedKnots", 450.0); Set(flight, "FuelNm", 4000.0); Set(flight, "MaxFuelNm", 5000.0);
            for (int i = 1; i <= 4; i++) { object a = New(T("Core.State.Airframe")); Set(a, "Id", next + i); Set(a, "UnitIni", "usaf_c-17a_rd"); ((IList)Get(flight, "Airframes")).Add(a); }
            ((Dictionary<string, int>)Get(flight, "Weapons"))[box] = n;
            ((IList)Get(state, "Flights")).Add(flight);
            var before = Each(Salvos()).ToList();
            strikes.GetType().GetMethod("ReleaseAt", All).Invoke(strikes, new[] { flight, at, Get(target, "name"), Get(target, "id"), 0 });
            return Each(Salvos()).Except(before).ToList();
        }
        string Told() => Each(Get(state, "Messages")).Select(m => (string)Get(m, "Text")).Last(t => t.StartsWith("Falcon 4: ") && t.Contains(" launched at "));
        object old = null;
        if (war)
        {
            old = Release(Box16, 16, out _).Single();
            Check((string)Get(old, "Weapon") == Box16 && (int)Get(old, "Count") == 16 && (double)Get(old, "SpeedKnots") == 85, "DCM alone sends sixteen boxes across the map at 85 kn, as in the owner's war");
            Console.WriteLine("  DCM alone: " + Told());
        }

        // 2. The hooks, and DCM's unit list.
        Check((bool)Call(hook, "Bind", dcm), "every member is found");
        Call(hook, "Install");
        unitProxy.Weapons = own = Catalog();
        double Fact(string ammo, string fact) => Convert.ToDouble(Get(Call(own, "Weapon", ammo), fact));
        foreach (var e in expected)
        {
            string[] part = e.Value.Split(' ');
            double each = Number(Reader(part[1]), "WarheadData", "Power"), weight = Number(Reader(e.Key), "General", "Mass"), range = Number(Reader(e.Key), "Guidance", "MaxLaunchRange");
            for (int again = 0; again < 2; again++)
                Check(Fact(e.Key, "SpeedKnots") == double.Parse(part[4]) && Fact(e.Key, "TerminalKnots") == double.Parse(part[4]) && Fact(e.Key, "Power") == int.Parse(part[0]) * each && Fact(e.Key, "AltitudeFt") == Fact(part[1], "AltitudeFt"),
                    e.Key + " flies and hits as its rounds, however often it is asked: " + Fact(e.Key, "SpeedKnots") + " kn, " + Fact(e.Key, "Power"));
            Check(Fact(e.Key, "WeightKg") == weight && Fact(e.Key, "RangeNm") == range && Fact(part[1], "Power") == each, e.Key + " keeps its weight and range, and the round its own power");
        }
        foreach (string ammo in files.Keys.Where(f => !expected.ContainsKey(f)))
        {
            object plain = Spec(ammo), now = Call(own, "Weapon", ammo);
            Check(((double)Get(plain, "SpeedKnots")).Equals(Get(now, "SpeedKnots")) && ((double)Get(plain, "Power")).Equals(Get(now, "Power")), ammo + " is as DCM read it");
        }
        // DecoyRounds.cs: a missile whose own file says it has no warhead, and no other.
        Check(Fact("usn_adm-160b", "Power") == 25, "DCM alone gives a decoy the warhead of an ordinary missile");
        Call(R("DecoyRounds"), "Bind", dcm); Call(R("DecoyRounds"), "Install");
        var harmless = files.Keys.Where(f => Fact(f, "Power") < 1 && Convert.ToDouble(Get(Spec(f), "Power")) == 25).OrderBy(f => f, StringComparer.Ordinal).ToList();
        Console.WriteLine("  decoys: " + string.Join(", ", harmless));
        Check(harmless.SequenceEqual(new[] { "usn_adm-160b", "usn_adm-160n" }), "the two decoys and nothing else: " + string.Join(", ", harmless));
        Check(Fact("usn_adm-160b", "Power") > 0 && Fact("usn_adm-160b", "RangeNm") == Number(Reader("usn_adm-160b"), "Guidance", "MaxLaunchRange"), "a decoy is still fired from its own range");
        Check(Fact("usn_rum-139c", "Power") == 25, "a rocket that carries a torpedo keeps the usual power");
        // DCM's own reckoning of a hit: 25 rounds on a ship that takes 200 of damage.
        var struck = T("Core.Sim.WeaponExchange").GetNestedTypes(All).SelectMany(t => t.GetMethods(All)).Concat(T("Core.Sim.WeaponExchange").GetMethods(All)).Single(m => m.Name == "Struck" && m.GetParameters().Length == 3 && m.GetParameters()[2].ParameterType == typeof(Random));
        bool Lost(string ammo)
        {
            object ship = FormatterServices.GetUninitializedObject(struck.GetParameters()[0].ParameterType);
            Set(ship, "Kind", Enum.Parse(Field(ship, "Kind").FieldType, "Ship")); Set(ship, "Capacity", 200.0);
            var luck = new Random(1);
            return Enumerable.Range(0, 25).Any(_ => (bool)struck.Invoke(null, new object[] { ship, Fact(ammo, "Power"), luck }));
        }
        Check(Lost("usn_rum-139c") && !Lost("usn_adm-160b") && !Lost("usn_adm-160n"), "25 decoys do not sink a ship that 25 usual missiles do");
        Check(!(bool)R("DecoyRounds").GetField("stopped", All).GetValue(null), "nothing stopped itself over decoys");
        // Were DCM to read a box another way one day, that stands.
        object later = Catalog();
        Set(((IDictionary)Get(later, "_weapons"))[Box16], "SpeedKnots", 480.0);
        Check((double)Get(Call(later, "Weapon", Box16), "SpeedKnots") == 480 && (double)Get(Call(later, "Weapon", Box16), "Power") == 1, "a box DCM reads its own way is left alone");
        Call(R("SalvosFlyOn"), "Bind", dcm);
        Runs();
        string done = "members found in this older Dynamic Campaign Mod, no war run";
        if (war)
        {
            // 3. The strike.
            DateTime Now() => (DateTime)Get(state, "Now");
            object made = Release(Box16, 16, out object falcon).Single();
            Console.WriteLine("  with MNO:  " + Told());
            Check((string)Get(made, "Weapon") == Round && (int)Get(made, "Count") == 256 && (double)Get(made, "SpeedKnots") == 500, "sixteen boxes are 256 missiles at 500 kn");
            Check(((Dictionary<string, int>)Get(falcon, "Weapons")).Values.All(n => n == 0) && Told().Contains("256 " + Round), "nothing is left aboard, and the message says what was launched");
            Check((string)Get(Release("usaf_rd_box158b", 2, out _).Single(), "Weapon") == "usn_agm-158b-2" && (int)Get(Each(Salvos()).Last(), "Count") == 18, "two boxes of JASSM-ER are eighteen");
            Check(Release("usaf_rd_box158c", 2, out object ships).Count == 0 && ((Dictionary<string, int>)Get(ships, "Weapons"))["usaf_rd_box158c"] == 2, "missiles for ships stay aboard over a base, still in their boxes");
            Check((int)Get(Release("eu_kepd_350", 4, out _).Single(), "Count") == 4, "missiles without a box are launched as ever");
            Runs();

            // Already on its way in an older save.
            Check((string)Get(old, "Weapon") == Box16, "the old strike is still sixteen boxes");
            object here = Get(old, "Position");
            Call(strikes, "FlySalvos", 0.1);
            double flown = (double)T("Core.Geo.GeoPoint").GetMethod("DistanceNm", All).Invoke(null, new[] { here, Get(old, "Position") });
            Check((string)Get(old, "Weapon") == Round && (int)Get(old, "Count") == 256 && Math.Abs(flown - 50) < 0.5, "it flies on from where it was at 500 kn: " + flown.ToString("0.0") + " nm in six minutes");
            Call(strikes, "FlySalvos", 0.1);
            Check((int)Get(old, "Count") == 256, "and is counted once");

            // A battle of 12 minutes: the missiles fly on by it, the clock does not. One of six
            // hours leaves them a mile short, for DCM's next step to land.
            Call(R("SalvosFlyOn"), "Bind", dcm); Call(R("SalvosFlyOn"), "Install");
            double Left(object s) => (double)T("Core.Geo.GeoPoint").GetMethod("DistanceNm", All).Invoke(null, new[] { Get(s, "Position"), Call(state, "Position", target) });
            void Battle(double hours, bool settled)
            {
                object plan = New(T("Core.State.BattlePlan")), contact = New(T("Core.State.Engagement"));
                Set(contact, "Id", next += 100); Set(contact, "PlayerSideId", "blue"); Set(contact, "EnemySideId", "red"); Set(contact, "At", Now()); Set(plan, "Engagement", contact);
                object battles = Get(sim, "Battles");
                var apply = battles.GetType().GetMethods(All).Single(m => m.Name == "Apply");
                var given = apply.GetParameters().Select(q => q.HasDefaultValue ? q.DefaultValue : null).ToArray();
                given[0] = plan; given[1] = new HashSet<string>(); given[2] = hours; given[4] = settled;
                apply.Invoke(battles, given);
            }
            DateTime clock = Now();
            double before = Left(old), beforeMade = Left(made);
            Battle(0.2, true);
            Check(Left(old) == before, "a battle settled without the player moves nothing");
            Battle(0.2, false);
            Check(Math.Abs(before - Left(old) - 100) < 0.5 && Math.Abs(beforeMade - Left(made) - 100) < 0.5 && Now() == clock, "twelve minutes of battle are 100 nm at 500 kn: " + (before - Left(old)).ToString("0.0"));
            Battle(6, false);
            Check(Salvos().Contains(old) && Left(old) > 0.5 && Left(old) < 1.5, "after a long battle they are a mile short, not landed: " + Left(old).ToString("0.0"));
            Check(!(bool)R("SalvosFlyOn").GetField("stopped", All).GetValue(null), "nothing stopped itself after a battle");

            // It arrives.
            int flying = Salvos().Count;
            Call(strikes, "FlySalvos", 0.7);
            Check(Salvos().Count < flying && !Salvos().Contains(old) && !Salvos().Contains(made), "all of it is over the base within the hour");
            var runway = (IDictionary)Get(state, "RunwayDamagedUntil");
            Check(runway.Contains(Get(target, "id")) && (DateTime)runway[Get(target, "id")] > Now(), "and the runway is out");
            Runs();
            done = "a strike of four C-17A released, flown and landed in DCM's own campaign, one from an older save too, and moved on by a battle's time";
        }
        Console.WriteLine("Pallet strikes: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + "; " + boxes.Count + " boxes among " + files.Count + " ammunition files; " + done + ". No PC gameplay claim.");
    }
}
