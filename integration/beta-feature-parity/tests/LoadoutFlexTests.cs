using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Runtime.Serialization;
using HarmonyLib;
using SeaPower;
using Sest.RuntimeFixes;
using SeapowerUI.ViewModels;

// Launchers that share missiles (LauncherShare.cs), saved ship loadouts
// (SavedLoadouts.cs) and the player's own aircraft loadouts (OwnAirLoads.cs).
// 1. The rules of the three, and their files.
// 2. Every captured aircraft file: each loadout copied unchanged is the
//    author's; with everything swapped it still goes in, on places that take it.
// 3. On the game: every member the three hold on to, and its editor made to
//    pool a ship's only launcher; a ship of bare game objects whose Tomahawk
//    cells get an SM-2 (sensors borrowed, none guides the other's missile) and
//    whose single cells get ESSM (four to a cell).
// 4. A set saved in the game's editor goes aboard in Dynamic Campaign Mod's on
//    the real DynamicCampaignMod.dll, and back.
// No Unity: how the line and the window look, and a shot fired, are PC checks.
// Usage: LoadoutFlexTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <mods-source>
static class LoadoutFlexTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly rt, dcm;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }
    static FieldInfo Field(object value, string name)
    {
        for (Type t = value as Type ?? value.GetType(); t != null; t = t.BaseType) if (t.GetField(name, All | BindingFlags.DeclaredOnly) is FieldInfo f) return f;
        throw new MissingFieldException(value.ToString(), name);
    }
    static object Get(object value, string name) => Field(value, name).GetValue(value is Type ? null : value);
    static void Set(object value, string name, object to) => Field(value, name).SetValue(value is Type ? null : value, to);
    static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    static Type R(string name) => rt.GetType("Sest.RuntimeFixes." + name, true);
    static object Call(Type t, string name, params object[] args)
    {
        try { return t.GetMethod(name, All).Invoke(null, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }

    static int Main(string[] a)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(a[0], new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        try
        {
            Shares(); SavedRules(); AirRules(); AirFiles(a[3]);
            rt = Assembly.LoadFrom(Path.GetFullPath(a[1])); dcm = Assembly.LoadFrom(Path.GetFullPath(a[2]));
            Battle(); Deck(); Editors();
            Console.WriteLine("LoadoutFlexTests: " + checks + " checks passed");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }

    // ---- 1

    static void Shares()
    {
        var map = new Dictionary<string, Dictionary<string, int>>
        {
            ["MK41_RSA"] = new Dictionary<string, int> { ["sm2"] = 1 }, ["MK41_H"] = new Dictionary<string, int> { ["sm6"] = 1, ["sm2copy"] = 1 },
            ["MK41_TLAM"] = new Dictionary<string, int> { ["tlam"] = 1 },
            ["eu_mk41"] = new Dictionary<string, int> { ["eusm2"] = 1 }, ["eu_mk41_quad"] = new Dictionary<string, int> { ["usn_rim-162a"] = 4, ["nofile"] = 4 },
            ["MK41_VLS"] = new Dictionary<string, int> { ["old"] = 1 }, ["Other"] = new Dictionary<string, int> { ["x"] = 1 },
            ["UKSK"] = new Dictionary<string, int> { ["kalibr"] = 1 }, ["rfn_3s14"] = new Dictionary<string, int> { ["zircon"] = 1 },
        };
        var added = LauncherShareRules.Widen(map, s => s == "eu_mk41_quad" ? 4 : s == "rfn_3s14" ? 2 : 1, m => m == "sm2copy" ? "sm2" : m == "nofile" ? null : m);
        Check(map["MK41_TLAM"].ContainsKey("sm2") && map["MK41_TLAM"].ContainsKey("sm6") && map["MK41_RSA"].ContainsKey("tlam"), "the three Mk 41 names take each other's missiles");
        Check(!map["MK41_RSA"].ContainsKey("sm2copy"), "the same missile of another mod is not offered twice");
        Check(map["eu_mk41"]["usn_rim-162a"] == 4 && map["MK41_VLS"]["usn_rim-162a"] == 1 == false, "ESSM stands four to a cell in the launcher that knows it");
        Check(map["MK41_VLS"].ContainsKey("eusm2") && !map["eu_mk41"].ContainsKey("old"), "one way where the other way would not fit");
        Check(!map["UKSK"].ContainsKey("zircon"), "launchers with other cells never share");
        Check(map["Other"].Count == 1 && !added.ContainsKey("Other"), "a launcher of its own is left alone");
        Check(added["MK41_TLAM"].SetEquals(new[] { "sm2", "sm6" }), "what was added is known");
        var ship = new Dictionary<string, string> { ["WeaponSystem1|AssociatedSensors"] = "SensorSystem1", ["WeaponSystem1|AssociatedMagazine"] = "WeaponMagazineSystem1", ["WeaponMagazineSystem1|NumberOfAmmunitionTypes"] = "1", ["WeaponMagazineSystem1|Ammunition1"] = "sm2", ["WeaponSystem2|Ammunition"] = "tlam" };
        Func<string, string, string> read = (s, k) => ship.TryGetValue(s + "|" + k, out string v) ? v : "";
        Check(LauncherShareRules.HasFireControl(new[] { "WeaponSystem1", "WeaponSystem2" }, read, m => m, "sm2"), "a ship with the missile and sensors has the fire control");
        Check(!LauncherShareRules.HasFireControl(new[] { "WeaponSystem1", "WeaponSystem2" }, read, m => m, "tlam"), "a launcher without sensors is none");
    }

    static SavedLoadoutsRules.Saved Ship(string unit, string name, params (string Key, string Round, int N)[] what)
    {
        var s = new SavedLoadoutsRules.Saved { Unit = unit, Loadout = "Default", Name = name };
        foreach (var g in what.GroupBy(w => w.Key)) { var p = new SavedLoadoutsRules.Pool { Key = g.Key }; foreach (var w in g) p.Rounds[w.Round] = w.N; s.Pools.Add(p); }
        return s;
    }

    static void SavedRules()
    {
        Check(SavedLoadoutsRules.Keys(new[] { "A", "B", "A", "" }).SequenceEqual(new[] { "A", "B", "A#2", "launcher" }), "launchers of one name are told apart");
        var one = Ship("ddg1", "Strike = all", ("A", "tlam", 50), ("A", "sm2", 3), ("B", "essm", 8));
        var all = new List<SavedLoadoutsRules.Saved> { one };
        var back = SavedLoadoutsRules.Parse(SavedLoadoutsRules.Encode(all));
        Check(back.Count == 1 && back[0].Name == "Strike = all" && back[0].Pools[0].Rounds["tlam"] == 50 && back[0].Pools[1].Rounds["essm"] == 8, "the file says what was saved");
        Check(SavedLoadoutsRules.Parse("rubbish\n[ship]\nname=x\nin A=q").Count == 0, "a broken set is left out");
        Check(SavedLoadoutsRules.For(all, "ddg2", "Default", new[] { "A", "B" }).Count == 1, "a sister with the same launchers has it");
        Check(SavedLoadoutsRules.For(all, "ddg2", "Default", new[] { "A", "B", "C" }).Count == 0 && SavedLoadoutsRules.For(all, "ddg1", "ASW", new[] { "A" }).Count == 0, "another ship does not");
        Check(SavedLoadoutsRules.For(all, "ddg1", null, new[] { "A" }).Count == 1, "the ship it was made on always has it");
        SavedLoadoutsRules.Put(all, Ship("ddg1", "strike = ALL", ("A", "sm2", 1)));
        Check(all.Count == 1 && all[0].Pools.Count == 1, "the same name takes the old one's place");
        Check(SavedLoadoutsRules.FreeName(new[] { Ship("x", "Loadout 1") }) == "Loadout 2", "a name when none was given");
        var aboard = new Dictionary<string, IDictionary<string, int>> { ["A"] = new Dictionary<string, int> { ["tlam"] = 48, ["sm2"] = 3 } };
        Check(SavedLoadoutsRules.Short(one, aboard, n => n) == "Left out: 2 tlam, 8 essm", "what stayed ashore is told");
    }

    static Dictionary<string, Dictionary<string, string>> Ini(params string[] lines)
    {
        var d = new Dictionary<string, Dictionary<string, string>>();
        Dictionary<string, string> now = null;
        foreach (string raw in lines)
        {
            string line = raw.Trim(); int cut = line.IndexOf("//", StringComparison.Ordinal);
            if (cut >= 0) line = line.Substring(0, cut).Trim();
            if (line.StartsWith("[") && line.Contains("]")) { string s = line.Substring(1, line.IndexOf(']') - 1); if (!d.TryGetValue(s, out now)) d[s] = now = new Dictionary<string, string>(); }
            else if (now != null && line.Length > 0 && line[0] != '#' && line[0] != ';' && line.IndexOf('=') is int at && at > 0) now[line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim();
        }
        return d;
    }

    static readonly string[] Plane =
    {
        "[WeaponSystems]", "AvailableLoadouts=CAP,Strike,Pod", "LoadoutDate_Strike=2020", "CAP_SensorsToRemove=5", "Strike_SensorsToRemove=5", "CAP_AllowedSquadrons=a",
        "[WeaponSystem1]", "Type=Hardpoint", "NumberOfStations=6", "Station1=0.09,0,0", "Station2=-0.09,0,0", "Station3=0.05,0,0", "Station4=-0.05,0,0", "Station5=0.051,0.001,0.01", "Station6=-0.051,0.001,0.01",
        "[WeaponSystem1CAP]", "ReadyUpTime=10", "SubModelsToHide=rack,pod", "Station1=aim9", "Station2=aim9", "Station3=aim120", "Station4=aim120",
        "[WeaponSystem1Strike]", "ReadyUpTime=30", "SubModelsToHide=rail,pod", "SalvoFireAmount=bomb,2", "Station1=aim9", "Station2=aim9", "Station5=bomb", "Station6=bomb",
        "[WeaponSystem1Pod]", "SubModelsToHide=rail", "Station1=aim9", "Station2=aim9", "Station5=laser", "Station6=laser",
        "[WeaponSystem2]", "Type=Gun",
    };

    static void AirRules()
    {
        var d = Ini(Plane);
        var places = OwnAirLoadsRules.Places(d);
        Check(places.Count == 3 && places.All(p => p.Stations.Count == 2), "both wings are one place");
        var bombs = places.Single(p => p.Options.Contains("bomb"));
        Check(bombs.Options.SequenceEqual(new[] { "bomb", "laser" }), "a place takes what any loadout hangs there");
        var load = new OwnAirLoadsRules.Load { Unit = "x", Base = "CAP", Name = "Empty  Räder 7" };
        load.Key = OwnAirLoadsRules.KeyFor(load.Name, new[] { "My_empty_R_der_7" });
        Check(load.Key == "My_empty_R_der_7_2", "the game's own words never stand in a key: " + load.Key);
        var cleared = OwnAirLoadsRules.Hang(d, load, places, bombs, "laser");
        Check(cleared.Count == 1 && cleared[0].Options.Contains("aim120"), "what hung at the same spot is taken down");
        Check(OwnAirLoadsRules.Apply(d, load, out int dropped) == null && dropped == 0, "it goes in");
        var s = d["WeaponSystem1" + load.Key];
        Check(s["Station5"] == "laser" && s["Station6"] == "laser" && !s.ContainsKey("Station3") && s["Station1"] == "aim9", "what was chosen hangs");
        Check(s["SubModelsToHide"].Split(',').OrderBy(x => x).SequenceEqual(new[] { "rail" }), "the rack and the pod come with the bomb, the empty rail goes: " + s["SubModelsToHide"]);
        Check(!d["WeaponSystems"].ContainsKey(load.Key + "_SensorsToRemove"), "the sensor of the pod is kept");
        Check(d["WeaponSystems"]["AvailableLoadouts"] == "CAP,Strike,Pod," + load.Key && d["WeaponSystems"][load.Key + "_AllowedSquadrons"] == "a", "it is one of the aircraft's loadouts");
        OwnAirLoadsRules.Hang(d, load, places, bombs, "bomb");
        OwnAirLoadsRules.Apply(d, load, out _);
        s = d["WeaponSystem1" + load.Key];
        Check(s["SalvoFireAmount"] == "bomb,2" && s["ReadyUpTime"] == "30" && d["WeaponSystems"]["LoadoutDate_" + load.Key] == "2020" && d["WeaponSystems"][load.Key + "_SensorsToRemove"] == "5", "salvo, time and year follow the weapon");
        Check(d["WeaponSystems"]["AvailableLoadouts"].Split(',').Length == 4, "a changed load is not listed twice");
        Check(OwnAirLoadsRules.Loadouts(d).SequenceEqual(new[] { "CAP", "Strike", "Pod" }), "the player's own are not the author's");
        load.Deleted = true;
        OwnAirLoadsRules.Apply(d, load, out _);
        Check(d["WeaponSystems"]["LoadoutDate_" + load.Key] == "9999" && d.ContainsKey("WeaponSystem1" + load.Key), "a deleted one is out of reach but known");
        var later = Ini(Plane);
        load.Deleted = false;
        later["WeaponSystem1Strike"].Remove("Station5"); later["WeaponSystem1Strike"].Remove("Station6");
        Check(OwnAirLoadsRules.Apply(later, load, out dropped) == null && dropped == 1, "a weapon the author took off a place gives way");
        load.Base = "Gone";
        int before = later.Count;
        Check(OwnAirLoadsRules.Apply(later, load, out _) != null && later.Count == before, "a lost base loadout leaves the aircraft alone");
        var back = OwnAirLoadsRules.Parse(OwnAirLoadsRules.Encode(new[] { load }));
        Check(back.Count == 1 && back[0].Name == load.Name && back[0].Changes.Count == load.Changes.Count && back[0].Changes["WeaponSystem1/Station5"] == "bomb", "the file says what was made");
    }

    // ---- 2

    static void AirFiles(string source)
    {
        int planes = 0, loads = 0, swaps = 0;
        foreach (string file in Directory.GetDirectories(source).OrderBy(x => x).SelectMany(m => Directory.Exists(Path.Combine(m, "aircraft")) ? Directory.GetFiles(Path.Combine(m, "aircraft"), "*.ini") : new string[0]).Where((f, i) => i % 3 == 0))
        {
            string text = File.ReadAllText(file);
            if (text.IndexOf("Hardpoint", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var d = Ini(text.Split('\n'));
            var names = OwnAirLoadsRules.Loadouts(d);
            var places = OwnAirLoadsRules.Places(d);
            if (names.Count == 0 || places.Count == 0) continue;
            planes++;
            var c = d.ToDictionary(x => x.Key, x => new Dictionary<string, string>(x.Value));
            foreach (string b in names)
            {
                loads++;
                Check(OwnAirLoadsRules.Apply(c, new OwnAirLoadsRules.Load { Base = b, Key = "My_" + b }, out _) == null, file + " " + b + " goes in");
                foreach (string h in OwnAirLoadsRules.Hardpoints(d))
                {
                    if (!d.TryGetValue(h + b, out var was)) continue;
                    var now = c[h + "My_" + b];
                    Check(was.Where(k => k.Key.StartsWith("Station")).All(k => now[k.Key] == k.Value), file + " " + b + " hangs the same");
                    foreach (string k in was.Keys.Where(k => k.Equals("SubModelsToHide", StringComparison.OrdinalIgnoreCase)))
                        Check(new HashSet<string>(was[k].Split(',').Select(x => x.Trim()).Where(x => x != "")).SetEquals((now.TryGetValue(k, out string v) ? v : "").Split(',').Where(x => x != "")), file + " " + b + " hides the same");
                }
            }
            var all = new OwnAirLoadsRules.Load { Base = names[0], Key = "My_all" };
            foreach (var p in places) { OwnAirLoadsRules.Hang(d, all, places, p, p.Options.Last()); swaps++; }
            Check(OwnAirLoadsRules.Apply(c, all, out int dropped) == null && dropped == 0, file + " takes what it offers");
        }
        Check(planes > 100, "aircraft files were read: " + planes);
        Console.WriteLine("  " + planes + " aircraft files, " + loads + " loadouts copied, " + swaps + " swaps");
    }

    // ---- 3

    static AmmunitionParameters Round(Ammunition.Target target, AmmunitionParameters.GuidanceType guidance, AmmunitionParameters.MidCourseCorrection middle, string name)
    {
        var p = Bare<AmmunitionParameters>();
        p._type = Ammunition.Type.Missile; p._targetType = target; p._guidanceType = guidance; p._midCourseCorrection = middle; p._ammunitionFileName = name; p._density = 1;
        p._compatibleGuidanceSystems = new List<string>();
        return p;
    }
    static Ammunition Shell(AmmunitionParameters p) { var a = Bare<Ammunition>(); a._ap = p; return a; }

    static WeaponSystemLauncher Cells(ObjectBase ship, string system, SensorSystem sensor, Ammunition native)
    {
        var w = Bare<WeaponSystemLauncher>();
        w._baseObject = ship; w._systemName = system;
        Set(w, "_loadedAmmunitionCount", new Dictionary<string, int>());
        w._vwp = new WeaponParameters();
        w._vwp._associatedSensors.Clear(); w._vwp._associatedSearchSensors.Clear();
        if (sensor != null) w._vwp._associatedSensors.Add(sensor);
        var m = Bare<WeaponMagazineSystem>();
        m._ammunitionDictionary = new Dictionary<string, Ammunition> { [native._ap._ammunitionFileName] = native }; m._ammunitionList = new List<Ammunition> { native };
        m._associatedWeaponSystem = w; m._associatedWeaponSystems = new List<WeaponSystem> { w };
        w._vwp._associatedMagazine = m;
        ship._obp._weaponSystems.Add(w);
        return w;
    }

    static void Battle()
    {
        Type share = R("LauncherShare");
        var code = (IEnumerable<CodeInstruction>)Call(share, "OneIsEnough", PatchProcessor.GetOriginalInstructions((MethodBase)Call(share, "PoolTarget")));
        Check(code.Any(), "the game's editor pools a ship's only launcher");
        // Mono cannot put a hook in some of these without Unity; that they are there is what an update changes.
        var bound = new object[5];
        share.GetMethod("Bind", All).Invoke(null, bound);
        Check(bound.All(m => m is MethodInfo), "every member of the game is there");

        ObjectBase ship = Bare<Vessel>(); ship._type = ObjectBase.ObjectType.Vessel; ship._obp = Bare<ObjectBaseParameters>(); ship._obp._weaponSystems = new List<WeaponSystem>();
        SensorSystem gps = Bare<SensorSystemRadar>(), spg = Bare<SensorSystemRadar>();
        gps._systemName = "GPS"; spg._systemName = "SPG-62";
        var command = AmmunitionParameters.MidCourseCorrection.RadioCommand; var none = AmmunitionParameters.MidCourseCorrection.None;
        var tlam = Round(Ammunition.Target.ASuW, AmmunitionParameters.GuidanceType.None, command, "tlam");
        var sm2 = Round(Ammunition.Target.AAW, AmmunitionParameters.GuidanceType.SemiActiveRadarHoming, none, "sm2");
        var essm = Round(Ammunition.Target.AAW, AmmunitionParameters.GuidanceType.ActiveRadarHoming, none, "essm");
        var strike = Cells(ship, "MK41_TLAM", gps, Shell(tlam)); var air = Cells(ship, "MK41_RSA", spg, Shell(sm2));
        bool Guides(SensorSystem s, AmmunitionParameters p) { var args = new object[] { s, p, true }; share.GetMethod("AfterCanGuide", All).Invoke(null, args); return (bool)args[2]; }
        void Swap(WeaponSystemLauncher w, AmmunitionParameters p)
        {
            var m = w._vwp._associatedMagazine;
            Call(share, "BeforeMagazine", m);
            m._ammunitionDictionary[p._ammunitionFileName] = Shell(p); m._ammunitionList.Add(m._ammunitionDictionary[p._ammunitionFileName]);
            Call(share, "AfterMagazine", m, p._ammunitionFileName);
            Check(!Get(share, "stopped").Equals(true), "no fault in a swap");
        }
        Check(Guides(gps, sm2), "a ship as built is the game's own");
        Set(share, "added", new Dictionary<string, HashSet<string>> { ["MK41_RSA"] = new HashSet<string> { "essm", "tlam" }, ["MK41_TLAM"] = new HashSet<string> { "sm2" } });
        Set(share, "list", new Dictionary<string, Dictionary<string, int>> { ["MK41_RSA"] = new Dictionary<string, int> { ["essm"] = 4, ["tlam"] = 1 }, ["MK41_TLAM"] = new Dictionary<string, int> { ["sm2"] = 1 } });
        Swap(air, essm);
        Check(essm._density == 4 && air._vwp._associatedSensors.Count == 1, "ESSM stands four to a cell and borrows nothing");
        Swap(strike, sm2);
        Check(strike._vwp._associatedSensors.SequenceEqual(new[] { gps, spg }) && sm2._density == 1, "the Tomahawk cell borrows the illuminator for its SM-2");
        Check(Guides(spg, sm2) && !Guides(gps, sm2), "the stand-in for GPS does not guide an SM-2");
        Check(Guides(gps, tlam) && !Guides(spg, tlam), "the illuminator does not guide a Tomahawk");
        Check(Guides(gps, essm) && Guides(spg, essm), "a missile that finds its own way is left alone");
        Swap(air, tlam);
        Check(air._vwp._associatedSensors.SequenceEqual(new[] { spg, gps }), "and the other way round");
        ObjectBase plane = Bare<Aircraft>(); plane._type = ObjectBase.ObjectType.Aircraft; plane._obp = Bare<ObjectBaseParameters>(); plane._obp._weaponSystems = new List<WeaponSystem>();
        Cells(plane, "MK41_RSA", spg, Shell(sm2)); var rack = Cells(plane, "MK41_TLAM", gps, Shell(tlam)); Swap(rack, sm2);
        Check(rack._vwp._associatedSensors.Count == 1, "only ships");
        foreach (var t in new[] { "OwnAirLoads", "SavedLoadouts" }) Check(R(t) != null, t);
        Check(typeof(Utils).GetField("_loadoutCache", All)?.GetValue(null) is IDictionary, "the game's list of loadouts can be made anew");
        Check(typeof(VehicleTypeOnBoard).GetField("_loadouts", All) != null && typeof(SimpleObjectParameters).GetField("_loadouts", All)?.FieldType == typeof(Dictionary<string, Loadout>), "a deck's and an aircraft's loadouts");
    }

    // A loadout saved at a flight deck: the one on the screen is the one the deck finds when it launches.
    static void Deck()
    {
        Type own = R("OwnAirLoads");
        Loadout Made(string key) => new Loadout(key);
        var list = new System.Collections.ObjectModel.ObservableCollection<Loadout> { Made("CAP"), Made("My_x"), Made("Strike") };
        var again = Made("My_x");
        Check(Call(own, "Into", list, "My_x", again) == again && list.Count == 3 && list[1] == again, "a changed loadout takes its old place, so waiting launches keep theirs");
        var more = Made("My_y");
        Check(Call(own, "Into", list, "My_y", more) == more && list[3] == more && Call(own, "Into", list, "My_z", null) == null && list.Count == 4, "a new one goes to the end");
        foreach (var model in new[] { typeof(FlightDeckViewModel), typeof(FlightDeckEditorViewModel) })
            Check(model.GetProperty("SelectedAircraftType", All)?.PropertyType == typeof(VehicleTypeOnBoard) && model.GetMethod("GetAvailableLoadouts", All, null, Type.EmptyTypes, null) != null, model.Name + " fills its list again");
        var args = new object[] { new object(), "x", Activator.CreateInstance(R("OwnAirLoadsRules").GetNestedType("Load", All), true), null };
        Check(!(bool)own.GetMethod("ShowOnDeck", All).Invoke(null, args) && args[3] == null, "another window is none of its business");
        var text = typeof(LanguageResourceHandler).GetMethod("getText", All, null, new[] { typeof(string), typeof(string), typeof(bool), typeof(bool) }, null);
        Check(text?.ReturnType == typeof(string), "the game's words for a deck's task");
        var ask = new object[] { "LoadoutNames", "Strike", null };
        Check((bool)own.GetMethod("BeforeText", All).Invoke(null, ask) && ask[2] == null, "the author's loadouts keep the game's name");
        // A missile steered by data link (SM-2 and SM-6 of U.S. Navy 2027's Burke: 3606774881, usn_ddg_arleigh_flt1_051_2027).
        Type share = R("LauncherShare");
        Check(((MethodInfo)Call(share, "UplinkTarget")).ReturnType == typeof(bool), "the game's question about the uplink");
        bool Steers(string sensors, string round)
        {
            var ship = new Dictionary<string, string> { ["WeaponSystem4/AssociatedSensors"] = sensors, ["WeaponSystem4/AssociatedMagazine"] = "WeaponMagazineVLS_1", ["WeaponMagazineVLS_1/NumberOfAmmunitionTypes"] = "1", ["WeaponMagazineVLS_1/Ammunition1"] = round };
            return LauncherShareRules.HasFireControl(new[] { "WeaponSystem4", "WeaponMagazineVLS_1" }, (at, key) => ship.TryGetValue(at + "/" + key, out string v) ? v : "", m => m == "sm2" ? "link" : null, "link");
        }
        Check(Steers("SensorSystem14", "sm2"), "a ship built with such missiles can steer them from its other cells");
        Check(!Steers("SensorSystem15", "tlam") && !Steers("", "sm2"), "one without them, or without a sensor for them, cannot");
    }

    // ---- 4

    sealed class Editor : MissionEditorStoresViewModel
    {
        internal Editor(SimpleObjectParameters ship) : base(ship, "Default") { }
        internal AmmunitionEntry Cell(LauncherPool pool, string round, int n) { var e = new AmmunitionEntry(round, round, Ammunition.Type.Missile, pool.SystemName, pool.SystemName, "Default", "WeaponSystem1", n, pool, this); pool.OptionEntries.Add(e); AmmoEntries.Add(e); return e; }
        internal AmmunitionEntry Store(MagazinePool pool, string system, string round, int pack) { var e = new AmmunitionEntry(round, round, Ammunition.Type.Missile, system, system, pool.MagazineReferenceID, pack, pool, this); pool.DistinctEntries.Add(e); pool.AllEntries.Add(e); AmmoEntries.Add(e); return e; }
        protected override int ClampProposedAmount(AmmunitionEntry e, int now, int asked) => asked;
    }

    sealed class Units : RealProxy
    {
        internal Units() : base(dcm.GetType("DynamicCampaignMod.Core.Data.IUnitCatalog", true)) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message; var m = (MethodInfo)call.MethodBase;
            object value = m.ReturnType == typeof(string) ? call.InArgs[0] : m.Name == "Weapon" ? Activator.CreateInstance(m.ReturnType, true) : m.ReturnType.IsValueType && m.ReturnType != typeof(void) ? Activator.CreateInstance(m.ReturnType) : null;
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    static object New(string type) => Activator.CreateInstance(dcm.GetType("DynamicCampaignMod." + type, true), true);
    static object Pool(string id, string kind, string system, int cells, string standard, int rounds, params string[] allowed)
    {
        object p = New("Core.Data.StorePool");
        Set(p, "Id", id); Set(p, "System", system); Set(p, "Cells", cells); Set(p, "Kind", Enum.Parse(dcm.GetType("DynamicCampaignMod.Core.Data.PoolKind"), kind));
        ((List<(string, int)>)Get(p, "Standard")).Add((standard, rounds)); ((List<string>)Get(p, "Allowed")).AddRange(allowed);
        return p;
    }

    static string Text(object ship)
    {
        var pools = (IEnumerable)ship.GetType().GetMethod("Pools", All).Invoke(ship, null);
        return string.Join(" ", pools.Cast<object>().Select(p => Get(p, "Key") + ":" + string.Join(",", ((Dictionary<string, int>)Get(p, "Rounds")).OrderBy(r => r.Key).Select(r => r.Key + "=" + r.Value))));
    }
    static object Set(string unit, object ship)
    {
        object saved = Activator.CreateInstance(R("SavedLoadoutsRules").GetNestedType("Saved", All), true);
        Set(saved, "Unit", unit); Set(saved, "Name", "n");
        var pools = (IList)Get(saved, "Pools");
        foreach (object p in (IEnumerable)ship.GetType().GetMethod("Pools", All).Invoke(ship, null)) pools.Add(p);
        return saved;
    }
    static object Load(object ship, object saved) => ship.GetType().GetMethod("Load", All).Invoke(ship, new[] { saved });

    static void Editors()
    {
        var sop = Bare<SimpleObjectParameters>(); sop._objectType = ObjectBase.ObjectType.Vessel; sop._objectIniName = "ddg";
        var editor = new Editor(sop);
        var cells = new MissionEditorStoresViewModel.LauncherPool { SystemName = "SSM", DisplayedSystemName = "SSM", LoadoutReference = "Default", TotalCapacity = 8 };
        cells.Loadouts.Add("Default");
        cells.Sections.Add(new MissionEditorStoresViewModel.LauncherSection { SectionId = "WeaponSystem1", Capacity = 8, OriginalAmmo = "harpoon" });
        ((HashSet<string>)Get(editor, "_launcherPoolLoadouts")).Add("Default");
        editor.LauncherPools.Add(cells);
        var harpoon = editor.Cell(cells, "harpoon", 8); var nsm = editor.Cell(cells, "nsm", 0);
        var store = new MissionEditorStoresViewModel.MagazinePool { MagazineReferenceID = "WeaponMagazineSystem1", TotalCells = 32 };
        editor.MagazinePools.Add(store);
        var sm2 = editor.Store(store, "MK41", "sm2", 1); var essm = editor.Store(store, "MK41", "essm", 4);
        editor.RefreshGroupsFromAmounts();
        sm2.CurrentInMagazineAmmoAmountDisplay = "20"; essm.CurrentInMagazineAmmoAmountDisplay = "48"; harpoon.CurrentOnWeaponAmmoAmountDisplay = "3"; nsm.CurrentOnWeaponAmmoAmountDisplay = "5";
        Type saves = R("SavedLoadouts");
        object game = Call(saves, "Of", editor);
        Check(Text(game) == "MK41:essm=48,sm2=20 SSM:harpoon=3,nsm=5", "the game's editor is read: " + Text(game));
        object mixed = Set("ddg", game);

        object spec = New("Core.Data.ShipSpec");
        Set(spec, "IniName", "ddg");
        object magazine = Pool("WeaponMagazineSystem1", "Magazine", "MK41", 32, "sm2", 32, "essm"), rails = Pool("WeaponSystem1", "Launcher", "SSM", 8, "harpoon", 8);
        ((Dictionary<string, int>)Get(magazine, "Density"))["essm"] = 4;
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(magazine.GetType())); list.Add(magazine); list.Add(rails);
        ((IDictionary)Get(spec, "Pools")).Add("Default", list);
        ((Dictionary<string, double>)Get(spec, "RoundPrice"))["essm"] = 1; ((Dictionary<string, double>)Get(spec, "RoundPrice"))["sm2"] = 2; ((Dictionary<string, double>)Get(spec, "RoundPrice"))["harpoon"] = 2;
        var kit = dcm.GetType("DynamicCampaignMod.UI.Kit.StoresEditor", true);
        object theirs = kit.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single().Invoke(new[] { new Units().GetTransparentProxy() });
        kit.GetMethods(All).Single(m => m.Name == "Load" && m.GetParameters().Length == 4).Invoke(theirs, new[] { spec, "Default", null, null });
        object campaign = Call(saves, "Of", theirs);
        Check(Text(campaign) == "MK41:sm2=32 SSM:harpoon=8", "DCM's editor is read: " + Text(campaign));
        Check(Load(campaign, mixed) == null, "DCM takes it");
        Check(Text(Call(saves, "Of", theirs)) == "MK41:essm=48,sm2=20 SSM:harpoon=3", "aboard by DCM's own rules, without what it does not offer: " + Text(Call(saves, "Of", theirs)));
        Set(theirs, "SpendMost", (Func<int>)(() => 0));
        object full = Set("ddg", game);
        var first = (Dictionary<string, int>)Get(((IList)Get(full, "Pools"))[0], "Rounds"); first["essm"] = 128; first["sm2"] = 0;
        Check(((string)Load(Call(saves, "Of", theirs), full)).Contains("oints") && Text(Call(saves, "Of", theirs)).Contains("essm=48"), "no more points than there are");

        sm2.CurrentInMagazineAmmoAmountDisplay = "0"; essm.CurrentInMagazineAmmoAmountDisplay = "0"; harpoon.CurrentOnWeaponAmmoAmountDisplay = "8";
        Load(Call(saves, "Of", editor), mixed);
        Check(Text(Call(saves, "Of", editor)) == "MK41:essm=48,sm2=20 SSM:harpoon=3,nsm=5", "and back in the game's editor: " + Text(Call(saves, "Of", editor)));
        Check(editor.Groups.SelectMany(g => g.Entries).Count() == 4, "the editor shows all four");
        sop._objectType = ObjectBase.ObjectType.Aircraft;
        Check(Call(saves, "Of", editor) == null, "an aircraft has no line there");
    }
}
