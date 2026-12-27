using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Threading.Tasks;

// Continue and Load on GCO's first page (runtime/WorldSavedGames.cs) with the
// real first page, save store and save files of Dynamic Campaign Mod in a
// folder of their own. Three wars are made, saved and listed: GCO's own sides,
// Turkey red with Egypt neutral, and Japan against China.
// 1. As DCM ships it GCO's page says "No save of this campaign yet." when the
//    only saves have other sides, which is the fault. With the hooks Continue
//    is the newest save of all, and Load lists every one with its sides.
// 2. A page that stands on other sides lists the same saves. The list inside a
//    campaign, another campaign's page and folders of other campaigns do not
//    change; a damaged save, or a folder that is no line-up, is left out.
// 3. Loading asks for the campaign of the save's own sides, and DCM reads the
//    save with it, also under an older and shorter code; without that DCM
//    refuses it. A save whose sides cannot be made is refused in words.
// 4. So does a save in which a neutral country has joined the war since, with
//    that country in it.
// Usage: WorldSavedGamesTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldSavedGamesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static string home;
    static object asked;
    static Func<string> make;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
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
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType : p.ParameterType.IsInstanceOfType(a) || p.ParameterType.IsByRef).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }

    // Any unit is the same ship with a gun; the saves need a fleet, not the game's.
    sealed class Units : RealProxy
    {
        readonly Dictionary<string, object> made = new Dictionary<string, object>();
        internal Units() : base(T("Core.Data.IUnitCatalog")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var type = ((MethodInfo)call.MethodBase).ReturnType;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "", key = call.MethodName + "|" + unit;
            if (!made.TryGetValue(key, out object value))
            {
                switch (call.MethodName)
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
                    default: value = type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null; break;
                }
                made[key] = value;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    // The game's folder, and the loading screen: what Unity does itself.
    static bool Folder(ref string __result) { __result = home; return false; }
    static bool Continued(object __0, Func<string> __1, ref bool __result) { asked = __0; make = __1; __result = true; return false; }

    static string Id(object definition) => (string)Get(definition, "id");

    static object State(object definition, int seed)
    {
        object options = New(T("Core.State.StartOptions"));
        Set(options, "PlayerSideId", "blue"); Set(options, "GroupSeed", seed); Set(options, "NewRules", true);
        Set(options, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "TheatreCommander"));
        return T("Core.Sim.StateFactory").GetMethod("Create", All).Invoke(null, new[] { definition, new Units().GetTransparentProxy(), options });
    }

    // As Saves.Save writes one; without a career it is a Theatre Commander's.
    static void Save(object definition, string slot, object state, DateTime saved, string commander = null, string id = null)
    {
        var save = T("Core.State.CampaignSave");
        object head = New(save.GetNestedType("Header", All));
        Set(head, "ModVersion", "1.0.7"); Set(head, "CampaignId", id ?? Id(definition)); Set(head, "CampaignName", Get(definition, "name")); Set(head, "Name", slot);
        Set(head, "SavedAt", saved); Set(head, "CampaignTime", Get(state, "Now")); Set(head, "PlayerSideId", "blue"); Set(head, "Rank", "Captain");
        Call(T("Core.Sim.SaveList"), "FillRun", head, state);
        if (commander != null) { Set(head, "Career", true); Set(head, "CommanderName", commander); }
        string folder = Path.Combine(home, "DynamicCampaignMod", "saves", id ?? Id(definition));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, slot + ".json"), (string)Call(save, "Write", state, head));
        File.WriteAllText(Path.Combine(folder, slot + ".meta.json"), (string)Call(save, "WriteHeader", head));
    }

    // The first page as StartScreen.Show makes it, between BeforeShow and FinishShow, once its list has come.
    static object Page(object definition, List<object> loads, bool shown = true)
    {
        var choice = R("WorldSideChoice");
        choice.GetField("campaign", All).SetValue(null, definition);
        choice.GetField("building", All).SetValue(null, shown);
        object page;
        try
        {
            var ctor = T("UI.Start.StartFirstPage").GetConstructors(All).Single(c => !c.IsStatic);
            var entry = T("Core.State.SaveEntry");
            var load = typeof(WorldSavedGamesTests).GetMethod("Loader", All).MakeGenericMethod(entry).Invoke(null, new object[] { loads });
            page = ctor.Invoke(new object[] { definition, "", New(T("UI.Saves.GameSaveStore"), definition), (Func<DateTime>)(() => new DateTime(2026, 12, 27, 20, 0, 0)),
                (Action)(() => { }), load, (Action<string>)(s => { }), (Func<bool>)(() => false) });
        }
        finally { Call(choice, "FinishShow", new object[] { null }); }
        Check(((Task)Get(page, "_listing")).Wait(20000), "the list comes");
        Call(page, "Refresh");
        return page;
    }
    static Action<TEntry> Loader<TEntry>(List<object> loads) => e => loads.Add(e);
    static string Line(object page, string plate) => (string)Get(Get(page, plate), "Line");
    static bool Enabled(object page, string plate) => (bool)Get(Get(page, plate), "Enabled");
    static void Press(object page, string plate) => ((System.Windows.Input.ICommand)Get(Get(page, plate), "Command")).Execute(null);
    static List<string> Runs(object page)
    {
        Press(page, "Load");
        return ((IEnumerable)Get(page, "Runs")).Cast<object>().Select(r => (string)Get(r, "Name") + " (" + ((ICollection)Get(r, "Rows")).Count + ")").ToList();
    }

    static object Read(string file, object definition, out string refused)
    {
        var a = new object[] { File.ReadAllText(file), definition, null, null };
        object state = T("Core.State.CampaignSave").GetMethod("Read", All).Invoke(null, a);
        refused = a[3] as string;
        return state;
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        if (dcm.GetType("DynamicCampaignMod.UI.Start.StartFirstPage", false) == null)
        {
            Console.WriteLine("World saved games: this Dynamic Campaign Mod has the one-page start screen, without the nation list. 0 checks passed here.");
            return;
        }
        home = Path.Combine(Path.GetTempPath(), "mno-saves-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);
        try { Run(game, Path.GetFullPath(args[3])); }
        finally { Directory.Delete(home, true); }
        Console.WriteLine("World saved games: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + "; real first page, store and save files, no Unity, nothing drawn.");
    }

    static void Run(Assembly game, string file)
    {
        var stand = new HarmonyLib.Harmony("test.stand-ins");
        foreach (string folder in new[] { "streamingAssetsPath", "persistentDataPath" })
            stand.Patch(typeof(UnityEngine.Application).GetProperty(folder).GetGetMethod(), new HarmonyLib.HarmonyMethod(typeof(WorldSavedGamesTests).GetMethod("Folder", All)));
        stand.Patch(T("Game.Session.CampaignSession").GetMethod("Continue", All), new HarmonyLib.HarmonyMethod(typeof(WorldSavedGamesTests).GetMethod("Continued", All)));
        var log = T("Plugin").GetField("Log", All);
        var source = new BepInEx.Logging.ManualLogSource("test");
        if (log.GetValue(null) == null) log.SetValue(null, log.FieldType == source.GetType() ? source : New(log.FieldType, source));

        var choice = R("WorldSideChoice");
        var saved = R("WorldSavedGames");
        choice.GetField("game", All).SetValue(null, game);
        Call(choice, "Bind", dcm);
        var own = (Dictionary<string, string>)Call(R("WorldSidesRules"), "Own", Call(R("StormSidecar"), "ParseJson", File.ReadAllText(file).TrimStart('\uFEFF')));
        object world = Call(choice, "Make", file, new Dictionary<string, string>(own));
        object turkey = Call(choice, "Make", file, own.ToDictionary(p => p.Key, p => p.Key == "Turkey" ? "red" : p.Key == "Egypt" ? "neutral" : p.Value));
        object asia = Call(choice, "Make", file, own.Keys.ToDictionary(n => n, n => n == "Japan" ? "blue" : n == "China" ? "red" : "neutral"));
        var day = new DateTime(2026, 12, 27);
        object turkeyState = State(turkey, 11), worldState = State(world, 12), asiaState = State(asia, 13);
        Save(turkey, "turkey-1", turkeyState, day.AddHours(9), "Smith");
        Save(turkey, "turkey-2", turkeyState, day.AddHours(13), "Smith");
        const string turkeySides = "Turkey red, Egypt neutral";
        var loads = new List<object>();

        // 1. The fault, then the same page with the hooks.
        object page = Page(world, loads);
        Check(Line(page, "Continue") == "No save of this campaign yet." && !Enabled(page, "Continue") && !Enabled(page, "Load"), "as DCM ships it GCO's page knows no save: " + Line(page, "Continue"));
        Call(saved, "Install", dcm);
        Check((bool)Get2(saved, "On"), "the hooks are on this Dynamic Campaign Mod");
        page = Page(world, loads);
        Check(Enabled(page, "Continue") && Line(page, "Continue").StartsWith("Career, Captain Smith, ") && Line(page, "Continue").EndsWith("Saved today, 13:00. " + turkeySides + "."), "Continue is the newest save and names its sides: " + Line(page, "Continue"));
        Check(Line(page, "Load") == "2 saved games" && Enabled(page, "Load"), "Load counts them: " + Line(page, "Load"));

        Save(world, "world-1", worldState, day.AddHours(10));
        Save(asia, "asia-1", asiaState, day.AddHours(15));
        string saves = Path.Combine(home, "DynamicCampaignMod", "saves");
        Save(world, "other", worldState, day.AddHours(18), null, "somebody.elses.campaign");
        Save(world, "nonsense", worldState, day.AddHours(18), null, "sest.world_sandbox_2028.sides.NO");
        File.WriteAllText(Path.Combine(saves, Id(asia), "damaged.json"), "{ broken");
        page = Page(world, loads);
        Check(Line(page, "Load") == "4 saved games", "all of GCO's saves, and only they: " + Line(page, "Load"));
        Check(Line(page, "Continue").StartsWith("Theatre Commander, ") && Line(page, "Continue").EndsWith(". Japan against China."), "Continue is the newest of all: " + Line(page, "Continue"));
        var runs = Runs(page);
        Check(runs.SequenceEqual(new[] { "Career · Smith · " + turkeySides + " (2)", "Theatre Commander · Japan against China (1)", "Theatre Commander (1)" }), "each war in the list with its sides: " + string.Join(" | ", runs));

        // 2. The page on other sides, and everything else as it was.
        page = Page(turkey, loads);
        runs = Runs(page);
        Check(runs.SequenceEqual(new[] { "Career · Smith (2)", "Theatre Commander · Japan against China (1)", "Theatre Commander · GCO's own sides (1)" }), "the page on other sides has the same saves: " + string.Join(" | ", runs));
        page = Page(turkey, loads, false);
        Check(Line(page, "Load") == "2 saved games", "outside the start window the list is DCM's own: " + Line(page, "Load"));
        object other = T("Core.Data.CampaignDefinition").GetMethod("FromText", All).Invoke(null, T("Core.Data.CampaignDefinition").GetMethod("FromText", All).GetParameters()
            .Select((p, i) => i == 0 ? File.ReadAllText(file).Replace("\"sest.world_sandbox_2028.regional\"", "\"somebody.elses.campaign\"") : i == 1 ? file : p.DefaultValue).ToArray());
        page = Page(other, loads);
        Check(Id(other) == "somebody.elses.campaign" && Line(page, "Load") == "1 saved game" && Line(page, "Continue").EndsWith("Saved today, 18:00."), "another campaign's page has its own saves: " + Line(page, "Load"));

        // 3. Loading, through DCM's own LoadUnder.
        page = Page(world, loads);
        Press(page, "Continue");
        object newest = loads.Single();
        string at = Path.Combine((string)Get(newest, "Folder"), (string)Get(newest, "Slot") + ".json"), refused;
        Check((string)Get(newest, "Slot") == "asia-1", "Continue loads the newest");
        Check(Read(at, world, out refused) == null && refused.Contains("another campaign"), "with GCO's own sides DCM refuses that save: " + refused);
        string failed = null;
        Action<string> done = why => failed = why;
        Check((bool)Call(T("Game.Session.Saves"), "LoadUnder", newest, world, done) && failed == null && asked != null && !ReferenceEquals(asked, world) && make != null, "LoadUnder goes on with another campaign");
        object read = Read(at, asked, out refused);
        Check(read != null && refused == null && Id(asked) == Id(asia) && ReferenceEquals(Get(read, "Definition"), asked), "which reads the save: " + refused);
        var line = (Dictionary<string, string>)Call(choice, "Lineup", asked);
        Check(line.Count == 2 && line["Japan"] == "blue" && line["China"] == "red", "and has its sides");

        object Entry(string id, string slot)
        {
            object e = New(T("Core.State.SaveEntry")), h = New(T("Core.State.CampaignSave").GetNestedType("Header", All));
            Set(h, "CampaignId", id); Set(h, "Name", slot); Set(e, "Header", h); Set(e, "Slot", slot); Set(e, "Folder", Path.Combine(saves, id ?? ""));
            return e;
        }
        Call(T("Game.Session.Saves"), "LoadUnder", Entry(Id(world), "world-1"), turkey, done);
        Check(failed == null && Id(asked) == Id(world) && Read(Path.Combine(saves, Id(world), "world-1.json"), asked, out refused) != null, "from another line-up's page GCO's own save opens GCO: " + refused);
        foreach (string id in new[] { Id(world), "somebody.elses.campaign", null })
        {
            Call(T("Game.Session.Saves"), "LoadUnder", Entry(id, "x"), world, done);
            Check(ReferenceEquals(asked, world), "nothing is exchanged for a save of " + (id ?? "no campaign"));
        }
        string older = Id(turkey).Substring(0, Id(turkey).Length - 1);
        Save(turkey, "older", turkeyState, day.AddHours(16), "Smith", older);
        page = Page(world, loads);
        Check(Line(page, "Load") == "5 saved games", "a save with an older, shorter code is listed");
        Call(T("Game.Session.Saves"), "LoadUnder", Entry(older, "older"), world, done);
        Check(failed == null && Id(asked) == older && Read(Path.Combine(saves, older, "older.json"), asked, out refused) != null, "and is read under its own id: " + refused);
        asked = null;
        Check((bool)Call(T("Game.Session.Saves"), "LoadUnder", Entry("sest.world_sandbox_2028.sides.NO", "nonsense"), world, done) && asked == null && failed != null && failed.Contains("choice of nations"), "sides that cannot be made are refused in words: " + failed);

        // 4. A war a neutral country has joined (WorldNeutrals.cs).
        var neutrals = R("WorldNeutrals");
        Call(neutrals, "Bind", dcm); Call(neutrals, "InstallSaves");
        var pair = own.ToDictionary(p => p.Key, p => p.Key == "Turkey" ? "red" : p.Key == "Egypt" ? "neutral" : p.Value);
        object grown = Call(choice, "Make", file, pair, new Dictionary<string, string> { ["Egypt"] = "blue" });
        Check(Id(grown) == Id(turkey), "a joined country leaves the id");
        foreach (string id in new[] { Id(turkey), Id(turkey).Substring(0, Id(turkey).Length - 1) })
        {
            Save(grown, "joined", State(grown, 14), day.AddHours(17), null, id);
            string path = Path.Combine(saves, id, "joined.json");
            Check(File.ReadAllText(path).Contains("SestJoined"), "the save has it");
            page = Page(world, loads);
            Check(Line(page, "Continue").EndsWith(turkeySides + "."), "listed under the sides of its start: " + Line(page, "Continue"));
            asked = null;
            Call(T("Game.Session.Saves"), "LoadUnder", Entry(id, "joined"), world, done);
            object back = Read(path, asked, out refused);
            Check(back != null, "read back: " + refused);
            object with = Get(back, "Definition");
            var sidesNow = (Dictionary<string, string>)Call(choice, "Lineup", with);
            Check(Id(with) == id && sidesNow["Turkey"] == "red" && sidesNow["Egypt"] == "blue", "the war with Egypt in it, under the save's own id: " + Id(with) + " for " + id);
            File.Delete(path); File.Delete(Path.ChangeExtension(path, ".meta.json"));
        }

        // DCM's own delete reaches the save in its own folder.
        Call(T("Game.Session.Saves"), "Delete", newest);
        Check(!File.Exists(at) && Line(Page(world, loads), "Load") == "4 saved games", "a deleted save is gone from its own folder and from the list");
        Check(!(bool)Get2(saved, "stopped"), "nothing was switched off on the way");
    }

    static object Get2(Type type, string name) => type.GetField(name, All)?.GetValue(null) ?? type.GetProperty(name, All).GetValue(null, null);
}
