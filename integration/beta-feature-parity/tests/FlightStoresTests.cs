using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Sest.RuntimeFixes;

// Aircraft that have fired come into a battle with what their flight has left
// (FlightStores.cs, FlightStoresRules.cs).
// 1. The rules: shares, racks, drop tanks, unarmed flights, unknown rounds.
// 2. Every captured aircraft file: for each loadout an emptied flight leaves
//    only tanks and guns, and a flight one round short loses one round.
// 3. The hook on the real DynamicCampaignMod.dll: DCM's own MissionWriter.Write
//    for the owner's battle of 1 Jan 2027 (two MC-130J, pallets dropped). DCM
//    alone writes their whole loadout; with the hook the file says 0 of 2, and
//    a full flight's battle is DCM's file byte for byte.
// 4. The members of the game the line relies on, on each game build given.
// No Unity, no battle fought: that the pallets are gone to the eye is a PC check.
// Usage: FlightStoresTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <mods-source> <Seapower-Scripts.dll> [another Seapower-Scripts.dll]
static class FlightStoresTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Plane = "usaf_mc-130j_rd", Heavy = "StrikeRapidDragon158CHeavy", Box = "usaf_rd_box158c6";
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static FieldInfo Field(object value, string name)
    {
        for (Type t = value as Type ?? value.GetType(); t != null; t = t.BaseType) if (t.GetField(name, All) is FieldInfo f) return f;
        throw new MissingFieldException(value.ToString(), name);
    }
    static object Get(object value, string name) => Field(value, name).GetValue(value is Type ? null : value);
    static void Set(object value, string name, object to) => Field(value, name).SetValue(value is Type ? null : value, to);
    static object New(string type) => Activator.CreateInstance(T(type), true);
    static Dictionary<string, int> D(params object[] pairs)
    {
        var d = new Dictionary<string, int>();
        for (int i = 0; i < pairs.Length; i += 2) d[(string)pairs[i]] = (int)pairs[i + 1];
        return d;
    }

    // section|key -> text
    static Dictionary<string, string> Ini(string path)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        foreach (string raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.StartsWith("[") && line.Contains("]")) section = line.Substring(1, line.IndexOf(']') - 1);
            else if (line.Length > 0 && line[0] != '#' && line[0] != ';' && line.IndexOf('=') is int at && at > 0) values[section + "|" + line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim();
        }
        return values;
    }
    static Func<string, string, string> Reader(Dictionary<string, string> ini) => ini == null ? null : (Func<string, string, string>)((s, k) => ini.TryGetValue(s + "|" + k, out string v) ? v : "");
    static readonly Dictionary<string, string> ammoFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, Func<string, string, string>> ammoRead = new Dictionary<string, Func<string, string, string>>(StringComparer.OrdinalIgnoreCase);
    static Func<string, string, string> Ammo(string name)
    {
        if (!ammoRead.TryGetValue(name, out var read)) ammoRead[name] = read = Reader(ammoFiles.TryGetValue(name, out string path) ? Ini(path) : new Dictionary<string, string>());
        return read;
    }
    static string Text(List<KeyValuePair<string, string>> lines) => string.Join(" ", lines.Select(l => l.Key + "=" + l.Value));
    static Dictionary<string, int> Total(IEnumerable<FlightStoresRules.Rack> racks) =>
        racks.SelectMany(r => r.Rounds).GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.Sum(r => r.Value));

    static void Rules()
    {
        for (int left = 0; left < 12; left++)
            for (int n = 1; n < 5; n++)
                Check(Enumerable.Range(0, n).Sum(i => FlightStoresRules.Share(left, n, i)) == left, "the shares of " + left + " among " + n + " add up");
        var racks = new List<FlightStoresRules.Rack> { new FlightStoresRules.Rack { System = "WeaponSystem1" }, new FlightStoresRules.Rack { System = "WeaponSystem3" } };
        racks[0].Rounds["asm"] = 2; racks[0].Rounds["aam"] = 2; racks[1].Rounds["asm"] = 2; racks[1].Rounds["tank"] = 1;
        var load = D("asm", 4, "aam", 2);
        string Left(Dictionary<string, int> flight, bool bare = false, int n = 2, int i = 0) => Text(FlightStoresRules.Left(racks, load, flight, bare, n, i));
        Check(Left(D("asm", 8, "aam", 4)) == "", "a full flight gets no line");
        Check(Left(D("asm", 0, "aam", 4)) == "WeaponSystem1=asm,0 WeaponSystem3=asm,0", "strike missiles gone, air-to-air missiles kept: " + Left(D("asm", 0, "aam", 4)));
        Check(Left(D("asm", 5, "aam", 4), i: 0) == "WeaponSystem1=asm,1" && Left(D("asm", 5, "aam", 4), i: 1) == "WeaponSystem1=asm,0", "five of eight: three and two");
        Check(Left(D("asm", 8, "aam", 3), i: 1) == "WeaponSystem1=aam,1", "one air-to-air missile short");
        Check(Left(D("asm", 8)) == "", "a round the flight's list does not know stays");
        Check(Left(D()) == "WeaponSystem1=asm,0|aam,0 WeaponSystem3=asm,0" && Left(D("asm", 8, "aam", 4), true) == Left(D()), "no list or unarmed: no weapons, the drop tank stays");
        Check(Text(FlightStoresRules.Left(racks, D("asm", 3, "aam", 2), D("asm", 0, "aam", 0), false, 1, 0)) == "WeaponSystem1=aam,0", "a round counted otherwise by DCM is left alone");
        Check(FlightStoresRules.Full(load, D("asm", 8, "aam", 4), false, 2) && !FlightStoresRules.Full(load, D("asm", 7, "aam", 4), false, 2) && !FlightStoresRules.Full(load, D("asm", 8, "aam", 4), true, 2)
            && !FlightStoresRules.Full(load, D(), false, 2) && FlightStoresRules.Full(D(), D(), false, 2), "Full");
    }

    static void Files(string mods)
    {
        int files = 0, loadouts = 0;
        foreach (string path in Directory.GetDirectories(mods).OrderBy(d => d, StringComparer.Ordinal).Select(d => Path.Combine(d, "aircraft")).Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.ini")))
        {
            if (File.ReadLines(path).Any(l => l.StartsWith("#!"))) continue;
            var file = Reader(Ini(path));
            string names = file("WeaponSystems", "AvailableLoadouts");
            if (names.Length == 0) continue;
            files++;
            foreach (string loadout in names.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0))
            {
                var racks = FlightStoresRules.Racks(file, Ammo, r => r.StartsWith("DateBased_") ? "" : r, loadout);
                var load = Total(racks);
                if (load.Count == 0) continue;
                loadouts++;
                string where = Path.GetFileName(path) + " " + loadout;
                var none = FlightStoresRules.Left(racks, load, load.ToDictionary(w => w.Key, w => 0), false, 1, 0);
                Check(none.SelectMany(l => l.Value.Split('|')).All(w => w.EndsWith(",0")) && none.SelectMany(l => l.Value.Split('|')).Select(w => w.Split(',')[0]).Distinct().Count() == load.Count, where + ": emptied");
                string first = load.Keys.First();
                var less = FlightStoresRules.Left(racks, load, load.ToDictionary(w => w.Key, w => w.Key == first ? w.Value - 1 : w.Value), false, 1, 0);
                Check(less.Count == 1 && !less[0].Value.Contains("|"), where + ": one round short changes one system");
                Check(FlightStoresRules.Left(racks, load, load, false, 1, 0).Count == 0, where + ": full");
            }
        }
        Check(files > 100 && loadouts > 500, "the captured aircraft were read (" + files + ", " + loadouts + " loadouts)");
        Console.WriteLine(files + " aircraft files, " + loadouts + " loadouts");
    }

    static object catalog, weather;
    static object Geo(double lat, double lon) => Activator.CreateInstance(T("Core.Geo.GeoPoint"), lat, lon);

    static object Plan(Dictionary<string, int> left, bool bare = false, string loadout = Heavy, bool flown = true, int lost = 0)
    {
        object eng = New("Core.State.Engagement");
        Set(eng, "Id", 3230); Set(eng, "Point", Geo(28.63, 123.39)); Set(eng, "At", new DateTime(2028, 10, 1, 7, 8, 0, DateTimeKind.Utc)); Set(eng, "PlayerSideId", "blue"); Set(eng, "EnemySideId", "red");
        object plan = New("Core.State.BattlePlan");
        Set(plan, "Engagement", eng); Set(plan, "Weather", weather);
        object flight = New("Core.State.Flight");
        Set(flight, "Name", "Hawk 7"); Set(flight, "UnitIni", Plane); Set(flight, "LoadoutName", loadout); Set(flight, "Unarmed", bare); Set(flight, "Returning", true);
        foreach (var w in left) ((IDictionary)Get(flight, "Weapons"))[w.Key] = w.Value;
        var units = (IList)Get(plan, "Units");
        for (int i = 0; i < 2 - lost; i++)
        {
            object frame = New("Core.State.Airframe"), u = New("Core.State.BattleUnit");
            ((IList)Get(flight, "Airframes")).Add(frame);
            Set(u, "Tag", "dcm3230-" + (10 + i)); Set(u, "SideId", "blue"); Set(u, "Nation", "US"); Set(u, "UnitIni", Plane); Set(u, "Kind", Enum.Parse(T("Core.State.BattleUnitKind"), "Aircraft"));
            Set(u, "Position", Geo(28.92, 125.70 + 0.01 * i)); Set(u, "GroupName", "Hawk 7"); Set(u, "GroupId", 2972); Set(u, "AltitudeFt", 20000.0); Set(u, "LoadoutName", loadout);
            Set(u, "Airframe", frame); if (flown) Set(u, "Flight", flight);
            units.Add(u);
        }
        return plan;
    }
    static string folder;
    static string Write(object plan)
    {
        var write = T("Game.Battle.MissionWriter").GetMethods(All).Single(m => m.Name == "Write");
        object[] args = write.GetParameters().Length == 7 ? new object[] { plan, "t", folder, catalog, null, null, "en" } : new object[] { plan, "t", folder, catalog, null, null };
        try { return File.ReadAllText((string)write.Invoke(null, args)); }
        catch (TargetInvocationException e) { throw new Exception(e.InnerException.ToString()); }
    }
    static string[] Loaded(string ini) => ini.Replace("\r", "").Split('\n').Where(l => l.StartsWith("LoadedAmmunitions=")).Select(l => l.Substring(18)).ToArray();

    static bool Known(ref bool __result) { __result = true; return false; }

    static void Hook(string mods)
    {
        string plane = Directory.GetFiles(mods, Plane + ".ini", SearchOption.AllDirectories).FirstOrDefault(p => Path.GetFileName(Path.GetDirectoryName(p)) == "aircraft");
        Check(plane != null, "the MC-130J of the pallet mod is captured");
        var file = Reader(Ini(plane));
        var racks = FlightStoresRules.Racks(file, Ammo, r => r, Heavy);
        Check(racks.Count == 1 && racks[0].System == "WeaponSystem1" && racks[0].Rounds.Count == 1 && racks[0].Rounds[Box] == 2, "the heavy loadout is two pallets on WeaponSystem1");

        // DCM's own unit list with the aircraft already read.
        catalog = FormatterServices.GetUninitializedObject(T("Game.Units.UnitCatalog"));
        object spec = New("Core.Data.AircraftSpec");
        foreach (string name in new[] { "StrikeRapidDragon158C", Heavy, "Empty" })
        {
            object load = New("Core.Data.LoadoutSpec");
            Set(load, "Name", name);
            foreach (var w in Total(FlightStoresRules.Racks(file, Ammo, r => r, name))) ((IDictionary)Get(load, "Weapons"))[w.Key] = w.Value;
            ((IList)Get(spec, "Loadouts")).Add(load);
        }
        var specs = (IDictionary)Activator.CreateInstance(Field(catalog, "_aircraft").FieldType);
        specs[Plane] = spec;
        Set(catalog, "_aircraft", specs); Set(catalog, "_weaponsYear", 2028);
        // "Is this unit installed" asks the running game.
        new HarmonyLib.Harmony("test.flight-stores").Patch(T("Game.Units.UnitCatalog").GetMethod("Known", All), new HarmonyLib.HarmonyMethod(typeof(FlightStoresTests).GetMethod("Known", All)));
        weather = Activator.CreateInstance(T("Core.Sim.BattleWeather"), true);

        string empty = Write(Plan(D(Box, 0))), full = Write(Plan(D(Box, 4)));
        Check(Loaded(empty).Length == 0 && empty == full && empty.Contains("LoadoutVariant=" + Heavy), "DCM alone: an emptied flight's battle file is the full flight's (the fault)");

        var hook = rt.GetType("Sest.RuntimeFixes.FlightStores", true);
        Set(hook, "OpenAircraft", (Func<string, Func<string, string, string>>)(u => u == Plane ? file : null));
        Set(hook, "OpenAmmo", (Func<string, Func<string, string, string>>)Ammo);
        Check((bool)hook.GetMethod("Bind", All).Invoke(null, new object[] { dcm }), "binds the captured DCM");
        hook.GetMethod("Install", All).Invoke(null, null);
        Check((bool)Get(hook, "installed"), "installed");

        string now = Write(Plan(D(Box, 0)));
        string[] sections = now.Replace("\r", "").Split('\n').Where(l => l.EndsWith("_WeaponSystem1]")).ToArray();
        Check(Loaded(now).SequenceEqual(new[] { Box + ",0", Box + ",0" }) && sections.SequenceEqual(new[] { "[Taskforce1Aircraft1_WeaponSystem1]", "[Taskforce1Aircraft2_WeaponSystem1]" }), "the emptied flight comes in empty: " + string.Join(" ", Loaded(now)) + " " + string.Join(" ", sections));
        string stripped = now;
        foreach (string s in sections) stripped = stripped.Replace(s + Environment.NewLine + "LoadedAmmunitions=" + Box + ",0" + Environment.NewLine + Environment.NewLine, "");
        Check(stripped == empty, "nothing else of DCM's file changed");
        Check(Write(Plan(D(Box, 4))) == full, "a full flight's battle is DCM's file, byte for byte");
        Check(Loaded(Write(Plan(D(Box, 3)))).SequenceEqual(new[] { Box + ",1" }), "three of four: one aircraft full, the other with one");
        Check(Loaded(Write(Plan(D(Box, 2), lost: 1))).Length == 0, "one aircraft lost, the other still full: no line");
        Check(Loaded(Write(Plan(D(Box, 0, "usn_agm-158b-2", 0)))).Length == 2, "the round PalletStrikes adds to the list is no store of its own");
        Check(Loaded(Write(Plan(D(), bare: true))).Length == 2, "a flight sent unarmed comes in unarmed");
        Check(Loaded(Write(Plan(D(), loadout: "Empty"))).Length == 0, "an empty loadout needs no line");
        Check(Loaded(Write(Plan(D(Box, 0), flown: false))).Length == 0, "aircraft that start in the battle are fresh");
        Check(!(bool)Get(hook, "stopped"), "no fault");
        // A fault leaves DCM's file and switches the feature off.
        Set(hook, "OpenAircraft", (Func<string, Func<string, string, string>>)(u => throw new IOException("test")));
        Check(Write(Plan(D(Box, 0))) == empty && (bool)Get(hook, "stopped"), "a fault leaves DCM's file");
    }

    // What the line relies on in the game: read by name for a hardpoint, outside saves.
    static void Game(string path)
    {
        using (var module = Mono.Cecil.ModuleDefinition.ReadModule(path))
        {
            var system = module.GetType("SeaPower.WeaponSystem");
            var load = system.Methods.Single(m => m.Name == "LoadAmmoCountFromFile");
            var strings = load.Body.Instructions.Select(i => i.Operand as string).Where(s => s != null).ToList();
            Check(strings.Contains("LoadedAmmunitions") && load.Body.Instructions.Any(i => i.Operand is Mono.Cecil.TypeReference t && t.Name == "WeaponSystemHardpoint"), path + ": hardpoints read LoadedAmmunitions");
            Check(module.GetType("SeaPower.SceneCreator").Methods.Where(m => m.HasBody).Any(m => m.Body.Instructions.Any(i => i.Operand is Mono.Cecil.MethodReference r && r.Name == "LoadAmmoCountFromFile" && r.DeclaringType.Name == "WeaponSystem")), path + ": missions read it");
        }
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Run(args, refs);
    }
    static void Run(string[] args, string refs)
    {
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        foreach (string dir in Directory.GetDirectories(args[3]).OrderBy(d => d, StringComparer.Ordinal).Select(d => Path.Combine(d, "ammunition")).Where(Directory.Exists))
            foreach (string f in Directory.GetFiles(dir, "*.ini"))
                if (!File.ReadLines(f).Any(l => l.StartsWith("#!"))) ammoFiles[Path.GetFileNameWithoutExtension(f)] = f;
        Rules();
        Files(args[3]);
        folder = Path.Combine(Path.GetTempPath(), "SEST-FlightStores-" + Guid.NewGuid().ToString("N"));
        try { Hook(args[3]); }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        foreach (string game in args.Skip(4)) Game(game);
        Console.WriteLine("Flight stores: " + checks + " checks passed");
    }
}
