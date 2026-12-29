using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// Russian commanders from Dynamic Campaign Mod's own Soviet navy
// (runtime/WorldRussianNavy.cs) against a captured Dynamic Campaign Mod image,
// under Mono without Unity, as WorldCommanderBookTests: the image is staged in
// a temporary folder beside DCM's own commanders data from mods-source, and
// every check runs DCM's own CommanderBook.NavyOfNation, CampaignDefinition.Load
// and PlayerCommander.NavyOf on the shipped Global Command Operations and
// GCO: Northern Flank 2028 campaigns. Load also runs DCM's own validation of
// each campaign, fleets and Career starts included, against the real book.
//   mono WorldRussianNavyTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <mods-source/3813157776> <GCO campaign.json> <Northern Flank campaign.json>
static class WorldRussianNavyTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static TextWriter console;
    static StringWriter log;
    static void Check(bool ok, string why)
    {
        checks++;
        if (!ok)
        {
            Console.SetOut(console);
            Console.WriteLine(log.ToString());
            throw new Exception("FAILED: " + why);
        }
    }
    static object Get(object value, string field)
    {
        Type t = value as Type ?? value.GetType();
        var f = t.GetField(field, All) ?? throw new MissingFieldException(t.FullName, field);
        return f.GetValue(value is Type ? null : value);
    }
    static void Set(object value, string field, object data)
    {
        Type t = value as Type ?? value.GetType();
        (t.GetField(field, All) ?? throw new MissingFieldException(t.FullName, field)).SetValue(value is Type ? null : value, data);
    }
    static object Call(object target, string name, Type[] types, params object[] args)
    {
        Type t = target as Type ?? target.GetType();
        var m = t.GetMethod(name, All, null, types, null) ?? throw new MissingMethodException(t.FullName, name);
        try { return m.Invoke(target is Type ? null : target, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }
    static int Lines(string text) => log.ToString().Split('\n').Count(l => l.Contains(text));
    static string Id(object navy) => navy == null ? null : (string)Get(navy, "id");
    static string version = "?";
    // The book of one campaign file: 1.0.4's ForCampaign(string), from 1.0.5
    // ForCampaign(string, CampaignWording) with no wording.
    static object BookOf(Type t, string file)
    {
        var one = t.GetMethod("ForCampaign", All, null, new[] { typeof(string) }, null);
        if (one != null) return Call(t, "ForCampaign", new[] { typeof(string) }, file);
        var two = t.GetMethods(All).Single(m => m.Name == "ForCampaign" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(string));
        try { return two.Invoke(null, new object[] { file, null }); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }
    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        File.Copy(from, to, true);
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = typeof(SeaPower.GameMain).Assembly;
        string image = Path.GetFullPath(args[2]), data = Path.GetFullPath(args[3]), gco = Path.GetFullPath(args[4]), flank = Path.GetFullPath(args[5]), route = Path.GetFullPath(args[6]);
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string dir = Path.Combine(Path.GetFullPath(Path.GetTempPath()), "SEST-WorldRussianNavy-" + Guid.NewGuid().ToString("N"));
        try { Run(rt, game, image, data, gco, flank, route, dir); }
        finally { try { Directory.Delete(dir, true); } catch { } Console.SetOut(console); }
        if (Environment.GetEnvironmentVariable("SEST_RUSSIAN_NAVY_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("World Russian navy: " + checks + " checks passed against Dynamic Campaign Mod " + version + "; no Unity, no PC gameplay claim.");
    }

    static void Run(Assembly rt, Assembly game, string image, string data, string gco, string flank, string route, string dir)
    {
        var hook = rt.GetType("Sest.RuntimeFixes.WorldRussianNavy", true);
        string root = Path.Combine(dir, "content", "3813157776");
        Copy(image, Path.Combine(root, "DynamicCampaignMod.dll"));
        foreach (string file in new[] { "commanders/navies.json", "commanders/traits.json", "portraits/manifest.json", "career/awards.json" })
            Copy(Path.Combine(data, file), Path.Combine(root, file));

        // Switched off: one line, nothing bound, nothing waiting for DCM.
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool) }, game, false);
        Check(Lines("Russian navy: switched off (WorldRussianNavy=0)") == 1 && !(bool)Get(hook, "waiting"), "WorldRussianNavy=0 logs one line and does not wait for Dynamic Campaign Mod");

        var dcm = Assembly.LoadFrom(Path.Combine(root, "DynamicCampaignMod.dll"));
        version = dcm.GetName().Version.ToString(3);
        var book = dcm.GetType("DynamicCampaignMod.Core.Data.CommanderBook", true);
        var definition = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        var player = dcm.GetType("DynamicCampaignMod.Core.Sim.PlayerCommander", true);
        // DCM's own book for a campaign from another mod: what DCM 1.0.5's
        // GameFiles.UseModFolderFallback (on 1.0.4 WorldCommanderBook) stores.
        Set(book, "Fallback", root);
        object real = BookOf(book, gco);
        Check(((ICollection)Get(real, "navies")).Count == 29, "GCO reads Dynamic Campaign Mod's own book of 29 navies");
        Func<string, string> ofNation = n => Id(Call(real, "NavyOfNation", new[] { typeof(string) }, n));
        object gcoDef = Call(definition, "Load", new[] { typeof(string) }, gco);
        Func<object, string, string> career = (def, n) => Id(Call(player, "NavyOf", new[] { definition, typeof(string) }, def, n));

        // Off, DCM's own choice stands: no navy lists Russia, so the red side's
        // first navy (China's) is a Russian Career officer's.
        Check(ofNation("Russia") == null && career(gcoDef, "Russia") == "plan", "Switched off, Russia has no navy of its own and DCM gives a Russian Career officer the PLA Navy");

        // A ship that registers Soviet, on a side that does not list it.
        var stateType = dcm.GetType("DynamicCampaignMod.Core.State.CampaignState", true);
        object world = Activator.CreateInstance(stateType, true);
        Set(world, "Definition", gcoDef);
        Func<string, string, string> ship = (side, n) => (string)Call(world, "NationOf", new[] { typeof(string), typeof(string) }, side, n);
        Check(ship("red", "Soviet") == "China", "Switched off, DCM makes a ship that registers Soviet Chinese");
        // Groups of borrowed hulls: DCM accepted the nation on each (Load
        // validates it) and gives the group's ships that nation.
        var flags = dcm.GetType("DynamicCampaignMod.Core.Sim.Flags", true).GetMethod("OfShip", All);
        var hullType = dcm.GetType("DynamicCampaignMod.Core.State.Hull", true);
        var said1 = ((IEnumerable)Get(gcoDef, "forces")).Cast<object>().Where(f => Get(f, "nation") != null && Get(f, "type").ToString() == "Surface")
            .ToDictionary(f => (string)Get(f, "name"), f =>
            {
                object hull = Activator.CreateInstance(hullType, true);
                Set(hull, "Nation", Get(f, "nation"));
                return (string)flags.Invoke(null, new[] { world, null, Get(f, "side"), hull, null });
            });
        foreach (var pair in new Dictionary<string, string> { { "Casablanca Naval Base harbour", "Morocco" }, { "Haifa Naval Base submarines", "Israel" },
            { "Haakonsvern Naval Base (Bergen) submarines", "Norway" }, { "Mumbai (Western Naval Command) submarines", "India" }, { "Bandar Abbas Naval Base submarines", "Iran" } })
            Check(said1.TryGetValue(pair.Key, out var own) && own == pair.Value, "The ships of " + pair.Key + " are " + pair.Value + "'s");

        // On, with DCM loaded: hooked at once.
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool) }, game, true);
        Check(!(bool)Get(hook, "waiting") && Lines("Russian navy: CommanderBook.NavyOfNation hooked on Dynamic Campaign Mod ") == 1, "With Dynamic Campaign Mod loaded the hook binds at once and logs one line that names the image");
        Check(Lines("Russian navy unavailable") == 0 && Lines("Russian navy stood down") == 0, "Binding is not a failure");
        int before = SeaPower.GameMain.Updates;
        new SeaPower.GameMain().Update();
        Check(SeaPower.GameMain.Updates == before + 1, "The game's Update still runs");

        // DCM's own lookup: Russia asks for Soviet, nothing else changes.
        Check(ofNation("Russia") == "soviet", "NavyOfNation(\"Russia\") gives Dynamic Campaign Mod's Soviet navy");
        Check(Lines("this commander book has no navy for Russia; Russian commanders use its Soviet navy") == 1, "The first substitution logs one line");
        Check(ofNation("Russia") == "soviet" && Lines("this commander book has no navy for Russia") == 1, "Later lookups log nothing more");
        foreach (var pair in new Dictionary<string, string> { { "Soviet", "soviet" }, { "China", "plan" }, { "UK", "rn" }, { "Norway", "rnon" }, { "Germany", "bundesmarine" }, { "US", "usn" } })
            Check(ofNation(pair.Key) == pair.Value, "NavyOfNation(\"" + pair.Key + "\") is still " + pair.Value);
        foreach (string none in new[] { "Iran", "India", "russia", "" })
            Check(ofNation(none) == null, "NavyOfNation(\"" + none + "\") still finds no navy");
        Check(Call(real, "NavyOfNation", new[] { typeof(string) }, new object[] { null }) == null, "NavyOfNation(null) is still null");

        // Ships: Soviet is Russia where the side has Russia, and nothing else moves.
        Check(Lines("Russian ships: CampaignState.NationOf hooked") == 1, "The ships' hook logs one line");
        Check(ship("red", "Soviet") == "Russia", "A ship that registers Soviet is Russia's on GCO's red side");
        Check(ship("blue", "Soviet") == "US", "On a side without Russia DCM's answer stands");
        foreach (string same in new[] { "Russia", "China", "Iran", "Algeria" })
            Check(ship("red", same) == same, "A ship of " + same + " stays its own");
        Check(ship("red", "Chile") == "China" && ship("red", null) == "China", "Any other nation the side does not list is still DCM's to answer");
        var red = (List<string>)Get(Call(gcoDef, "Side", new[] { typeof(string) }, "red"), "nations");
        red.Add("Soviet");
        Check(ship("red", "Soviet") == "Soviet", "A side that lists Soviet keeps it");
        red.Remove("Soviet");

        // Career officers in GCO, through DCM's own PlayerCommander.NavyOf.
        var expected = new Dictionary<string, string> { { "Russia", "soviet" }, { "China", "plan" }, { "Iran", "plan" }, { "US", "usn" }, { "UK", "rn" }, { "India", "usn" } };
        foreach (var pair in expected)
            Check(career(gcoDef, pair.Key) == pair.Value, "GCO: PlayerCommander.NavyOf gives " + pair.Key + " the navy " + pair.Value);

        // Northern Flank: DCM's own Load accepts it with the real book (its
        // fleets' navies, sea regions and Career starts), and its Career
        // nations get their own navies.
        object nfDef = Call(definition, "Load", new[] { typeof(string) }, flank);
        Check((string)Get(nfDef, "id") == "sest.world_sandbox_2028.northern_flank", "CampaignDefinition.Load reads GCO: Northern Flank 2028");
        Check(ReferenceEquals(Get(nfDef, "commanders"), real), "Northern Flank reads the same real book");
        var fleets = ((IEnumerable)Get(nfDef, "fleets")).Cast<object>().ToList();
        Check(fleets.Select(f => (string)Get(f, "navy")).SequenceEqual(new[] { "rn", "rnon", "bundesmarine", "soviet", "soviet" }), "Northern Flank's five fleets load with their navies");
        var starts = ((IEnumerable)Get(Get(nfDef, "careerStarts"), "starts")).Cast<object>().ToList();
        Check(starts.Count == 7, "Northern Flank offers seven Career starts");
        foreach (var pair in new Dictionary<string, string> { { "Russia", "soviet" }, { "Norway", "rnon" }, { "Germany", "bundesmarine" }, { "UK", "rn" }, { "US", "usn" } })
            Check(career(nfDef, pair.Key) == pair.Value, "Northern Flank: PlayerCommander.NavyOf gives " + pair.Key + " the navy " + pair.Value);

        // Northern Sea Route: the same, with its four fleets and ten starts.
        object nsrDef = Call(definition, "Load", new[] { typeof(string) }, route);
        Check((string)Get(nsrDef, "id") == "sest.world_sandbox_2028.northern_sea_route", "CampaignDefinition.Load reads GCO: Northern Sea Route 2028");
        Check(ReferenceEquals(Get(nsrDef, "commanders"), real), "Northern Sea Route reads the same real book");
        var nsrFleets = ((IEnumerable)Get(nsrDef, "fleets")).Cast<object>().ToList();
        Check(nsrFleets.Select(f => (string)Get(f, "navy")).SequenceEqual(new[] { "rnon", "usn", "soviet", "soviet" }), "Northern Sea Route's four fleets load with their navies");
        var nsrStarts = ((IEnumerable)Get(Get(nsrDef, "careerStarts"), "starts")).Cast<object>().ToList();
        Check(nsrStarts.Count == 10, "Northern Sea Route offers ten Career starts");
        foreach (var pair in new Dictionary<string, string> { { "Russia", "soviet" }, { "Norway", "rnon" }, { "UK", "rn" }, { "US", "usn" } })
            Check(career(nsrDef, pair.Key) == pair.Value, "Northern Sea Route: PlayerCommander.NavyOf gives " + pair.Key + " the navy " + pair.Value);

        // A Career officer whose save holds a navy keeps it.
        object state = Activator.CreateInstance(dcm.GetType("DynamicCampaignMod.Core.State.CampaignState", true), true);
        Set(state, "Definition", gcoDef);
        object saved = Activator.CreateInstance(dcm.GetType("DynamicCampaignMod.Core.State.PlayerCharacter", true), true);
        Set(saved, "Navy", "plan"); Set(saved, "Nation", "Russia");
        Check(Id(Call(player, "NavyOf", new[] { state.GetType(), saved.GetType() }, state, saved)) == "plan", "A saved Russian Career officer with the PLA Navy keeps it");
        Set(saved, "Navy", null);
        Check(Id(Call(player, "NavyOf", new[] { state.GetType(), saved.GetType() }, state, saved)) == "soviet", "A Russian Career officer with no saved navy gets the Soviet navy");

        // A book that lists Russia is used as it is; one without Soviet is left alone.
        var navies = ((IEnumerable)Get(real, "navies")).Cast<object>().ToList();
        var rn = (List<string>)Get(navies.Single(n => Id(n) == "rn"), "nations");
        rn.Add("Russia");
        Check(ofNation("Russia") == "rn", "When a navy in the book lists Russia, NavyOfNation(\"Russia\") gives that navy");
        rn.Remove("Russia");
        var soviet = (List<string>)Get(navies.Single(n => Id(n) == "soviet"), "nations");
        soviet.Remove("Soviet");
        Check(ofNation("Russia") == null && ofNation("Soviet") == null, "Without a navy for Soviet, NavyOfNation(\"Russia\") is DCM's own answer");
        soviet.Add("Soviet");
        Check(ofNation("Russia") == "soviet", "With the book as shipped, Russia gets the Soviet navy again");

        // Not Dynamic Campaign Mod at all: nothing is hooked.
        string said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, rt);
        Check(said.StartsWith("not hooked: CommanderBook.NavyOfNation, CommanderBook.navies and NavyDefinition.nations are not as captured"), "An image without the members is refused: " + said);
        said = (string)Call(hook, "ApplyShips", new[] { typeof(Assembly) }, rt);
        Check(said.StartsWith("not hooked: CampaignState.NationOf"), "The ships' half refuses such an image too: " + said);
        said = (string)Call(hook, "ApplyShips", new[] { typeof(Assembly) }, dcm);
        Check(said.StartsWith("already hooked"), "A second ApplyShips leaves the one hook: " + said);
        // A second Apply on the same image does not hook twice.
        said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, dcm);
        Check(said.StartsWith("already hooked"), "A second Apply leaves the one hook: " + said);
        Check(ofNation("Russia") == "soviet" && Lines("Russian navy unavailable") == 0 && Lines("Russian navy stood down") == 0 && Lines("Russian ships stood down") == 0, "No branch reported a failure");
    }
}

namespace SeaPower
{
    // Stand-in for the game's GameMain: Start hooks its Update as the fallback.
    public class GameMain
    {
        public static int Updates;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void Update() { Updates++; }
    }
}
