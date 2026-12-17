using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

// GCO's look for Dynamic Campaign Mod's commanders (runtime/WorldCommanders.cs)
// against a captured Dynamic Campaign Mod image, under Mono without Unity.
// The image is staged in a temporary folder beside DCM's own commanders,
// portraits manifest and awards from mods-source; DCM's portrait pictures are
// not in the repository, so each is a stand-in file, and the test's copy of
// the shipped manifest takes the stand-ins' SHA-256 (all but usn_18's, which
// stands for a picture the author has changed since the review). A pack
// folder holds the shipped GCO campaign.json, that manifest, SEST's shipped
// photographs and one test picture. Every check runs DCM's own CampaignDefinition.Load, CommanderBook
// lookups and PlayerCommander.PortraitPath.
//   mono WorldCommandersTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <mods-source/3813157776> <GCO campaign.json> <gco_commanders/manifest.json> <another pack's campaign.json>
static class WorldCommandersTests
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
    static string Sha(byte[] data) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); }
    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        File.Copy(from, to, true);
    }
    static List<object> Items(object book, string list) => ((IEnumerable)Get(book, list)).Cast<object>().ToList();
    static List<string> Files(object book) => Items(book, "portraits").Select(p => (string)Get(p, "file")).ToList();
    static string version = "?";

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = typeof(SeaPower.GameMain).Assembly;
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string dir = Path.Combine(Path.GetFullPath(Path.GetTempPath()), "SEST-WorldCommanders-" + Guid.NewGuid().ToString("N"));
        try { Run(rt, game, Path.GetFullPath(args[2]), Path.GetFullPath(args[3]), Path.GetFullPath(args[4]), Path.GetFullPath(args[5]), Path.GetFullPath(args[6]), dir); }
        finally { try { Directory.Delete(dir, true); } catch { } Console.SetOut(console); }
        if (Environment.GetEnvironmentVariable("SEST_COMMANDERS_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("World commanders: " + checks + " checks passed against Dynamic Campaign Mod " + version + "; stand-in pictures, no Unity, no PC gameplay claim.");
    }

    static void Run(Assembly rt, Assembly game, string image, string data, string gco, string shipped, string other, string dir)
    {
        var hook = rt.GetType("Sest.RuntimeFixes.WorldCommanders", true);
        string root = Path.Combine(dir, "content", "3813157776");
        Copy(image, Path.Combine(root, "DynamicCampaignMod.dll"));
        foreach (string file in new[] { "commanders/navies.json", "commanders/traits.json", "portraits/manifest.json", "career/awards.json" })
            Copy(Path.Combine(data, file), Path.Combine(root, file));
        // Stand-in pictures, one per manifest entry.
        var dcmFiles = File.ReadAllLines(Path.Combine(data, "portraits/manifest.json")).Select(l => l.Trim())
            .Where(l => l.Contains("\"file\"")).Select(l => l.Substring(l.IndexOf("\"file\": \"") + 9).Split('"')[0]).ToList();
        Check(dcmFiles.Count == 86, "Dynamic Campaign Mod's manifest lists 86 portraits");
        var standIn = new Dictionary<string, string>();
        foreach (string f in dcmFiles)
        {
            byte[] bytes = Encoding.UTF8.GetBytes("stand-in for " + f);
            File.WriteAllBytes(Path.Combine(root, "portraits", f), bytes);
            standIn[f] = Sha(bytes);
        }
        // The pack: GCO's campaign, the manifest with the stand-ins' hashes
        // (usn_18 keeps its reviewed hash: "changed by its author"), one SEST picture.
        string pack = Path.Combine(dir, "SEST_Integration");
        string campaign = Path.Combine(pack, "dynamic_campaigns", "sest-world-regions-2028", "campaign.json");
        Copy(gco, campaign);
        // DCM reads the campaign's sea regions from beside the campaign folders.
        foreach (string regions in Directory.GetFiles(Path.GetDirectoryName(Path.GetDirectoryName(gco)), "sea_regions_*.json"))
            Copy(regions, Path.Combine(pack, "dynamic_campaigns", Path.GetFileName(regions)));
        string text = File.ReadAllText(shipped);
        int swapped = 0;
        foreach (var kv in standIn)
        {
            if (kv.Key == "usn_18.png") continue;
            int at = text.IndexOf("\"file\": \"" + kv.Key + "\"", StringComparison.Ordinal);
            if (at < 0) continue;
            int sha = text.IndexOf("\"sha256\": \"", at, StringComparison.Ordinal) + 11;
            text = text.Substring(0, sha) + kv.Value + text.Substring(sha + 64);
            swapped++;
        }
        Check(swapped == 18, "The test's manifest takes the stand-ins' hashes for 18 of the 19 hidden portraits");
        // SEST's own photographs as shipped (the pictures beside the manifest),
        // plus one test picture listed first. A listed picture that is not on
        // disk is skipped: the test picture's twin mno_rn_test_02 has no file.
        var ownShipped = text.Split('\n').Select(l => l.Trim()).Where(l => l.Contains("\"file\": \"mno_"))
            .Select(l => l.Substring(l.IndexOf("\"file\": \"mno_") + 9).Split('"')[0]).ToList();
        Check(ownShipped.Count == ownShipped.Distinct().Count() && ownShipped.All(f => File.Exists(Path.Combine(Path.GetDirectoryName(shipped), f))),
              "Each SEST picture the shipped manifest lists is beside it, once (" + ownShipped.Count + ")");
        const string list = "\"portraits\": [";
        int open = text.IndexOf(list, StringComparison.Ordinal) + list.Length;
        Check(open >= list.Length && text.IndexOf(list, open, StringComparison.Ordinal) < 0, "The shipped manifest has one portraits list");
        bool none = text.Substring(open).TrimStart().StartsWith("]");
        text = text.Substring(0, open) + " { \"navy\": \"rn\", \"rank\": null, \"file\": \"mno_rn_test_01.png\", \"kind\": \"photograph\" }," +
               " { \"navy\": \"rn\", \"file\": \"mno_rn_test_02.png\", \"kind\": \"photograph\" }" + (none ? " " : ",") + text.Substring(open);
        Directory.CreateDirectory(Path.Combine(pack, "gco_commanders"));
        File.WriteAllText(Path.Combine(pack, "gco_commanders", "manifest.json"), text);
        string mine = Path.Combine(pack, "gco_commanders", "mno_rn_test_01.png");
        File.WriteAllBytes(mine, Encoding.UTF8.GetBytes("SEST picture"));
        foreach (string f in ownShipped) Copy(Path.Combine(Path.GetDirectoryName(shipped), f), Path.Combine(pack, "gco_commanders", f));
        int ownCount = ownShipped.Count + 1;

        // The shipped manifest parses, and a wrong format is refused.
        object parsed = Call(hook, "Parse", new[] { typeof(string) }, File.ReadAllText(shipped));
        Check(((IList)Get(parsed, "Hide")).Count == 19 && ((IList)Get(parsed, "Portraits")).Count == ownShipped.Count && ((IDictionary)Get(parsed, "Traits")).Count == 27 && ((IDictionary)Get(parsed, "Navies")).Count == 1,
              "The shipped manifest reads as 19 hidden portraits, " + ownShipped.Count + " SEST ones, 27 traits and 1 navy");
        bool refused = false;
        try { Call(hook, "Parse", new[] { typeof(string) }, "{ \"format\": 2 }"); } catch (InvalidDataException) { refused = true; }
        Check(refused, "A manifest of another format is refused");

        // Switched off: one line, nothing bound.
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool), typeof(string) }, game, false, pack);
        Check(Lines("commanders: switched off (WorldCommanders=0)") == 1 && !(bool)Get(hook, "waiting"), "WorldCommanders=0 logs one line and does not wait for Dynamic Campaign Mod");
        // On before DCM is loaded: waits, then binds as the image loads.
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool), typeof(string) }, game, true, pack);
        Check(Lines("commanders: Dynamic Campaign Mod is not loaded") == 1 && (bool)Get(hook, "waiting"), "Without Dynamic Campaign Mod the feature logs one line and waits");
        var dcm = Assembly.LoadFrom(Path.Combine(root, "DynamicCampaignMod.dll"));
        version = dcm.GetName().Version.ToString(3);
        Check(!(bool)Get(hook, "waiting"), "Loading Dynamic Campaign Mod ends the wait");
        var fromText = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true).GetMethod("FromText", All, null, new[] { typeof(string), typeof(string), typeof(string), typeof(string) }, null);
        var portraitFile = dcm.GetType("DynamicCampaignMod.Core.Data.CommanderBook", true).GetMethod("PortraitFile", All);
        if (fromText == null || portraitFile == null)
        {
            // An image before 1.0.5 (1.0.4 has neither FromText nor PortraitFile):
            // the feature stays off with one line and GCO keeps DCM's book.
            version += " (no CampaignDefinition.FromText or CommanderBook.PortraitFile: refused, as designed)";
            Check(!(bool)Get(hook, "installed") && Lines("commanders: not installed: CampaignDefinition.FromText, CommanderBook.PortraitFile or PlayerCommander.PortraitPath is not as captured") == 1,
                  "On an image without the members the feature binds, it is not installed and says so in one line");
            Check(Lines("commanders unavailable") == 0, "Refusing is not a failure");
            return;
        }
        Check((bool)Get(hook, "installed"), "Loading Dynamic Campaign Mod installs the feature");
        Check(Lines("commanders: installed on Dynamic Campaign Mod CampaignDefinition.FromText") == 1 && Lines("commanders unavailable") == 0 && Lines("not installed") == 0,
              "Installing logs one line and no failure");
        var book = dcm.GetType("DynamicCampaignMod.Core.Data.CommanderBook", true);
        var definition = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        var entry = dcm.GetType("DynamicCampaignMod.Core.Data.PortraitEntry", true);
        var player = dcm.GetType("DynamicCampaignMod.Core.Sim.PlayerCommander", true);
        // What DCM's own UseModFolderFallback (1.0.5) or WorldCommanderBook (1.0.4) stores.
        Set(book, "Fallback", root);
        object dcmBook = Call(book, "Load", new[] { typeof(string) }, root);
        Check(Items(dcmBook, "portraits").Count == 86 && Items(dcmBook, "traits").Count == 44, "DCM's own book has 86 portraits and 44 traits");

        // GCO through DCM's own Load.
        object loaded = Call(definition, "Load", new[] { typeof(string) }, campaign);
        object gcoBook = Get(loaded, "commanders");
        Check(!ReferenceEquals(gcoBook, dcmBook), "GCO's definition gets a book of its own, not DCM's cached one");
        var files = Files(gcoBook);
        Check(files.Count == 69 + ownCount, "GCO's book has DCM's 86 portraits less 17 left out, plus SEST's " + ownCount + " on disk (" + files.Count + ")");
        Check(ownShipped.All(files.Contains) && !files.Contains("mno_rn_test_02.png"), "Every shipped SEST picture is added; a listed one missing on disk is not");
        foreach (string gone in new[] { "usn_03.png", "usn_05.png", "usn_07.png", "usn_13.png", "usn_17.png", "soviet_03.png", "soviet_13.png", "plan_05.png", "jmsdf_01.png", "rn_05.png", "rcn_01.png" })
            Check(!files.Contains(gone), gone + " is left out of GCO's book");
        Check(files.Contains("usn_18.png"), "usn_18, whose picture differs from the reviewed one, is shown");
        Check(files.Contains("rcn_02.png") && files.Count(f => f.StartsWith("rcn_")) == 1, "The Royal Canadian Navy keeps its fallback picture, its last");
        Check(files.Contains("mno_rn_test_01.png"), "SEST's picture is added");
        Check(Files(dcmBook).Count == 86 && Files(dcmBook).Contains("usn_13.png"), "DCM's cached book still has all 86");
        Check(Lines("17 of DCM's 86 portraits left out") == 1 && Lines("1 listed picture(s) differ from the reviewed one") == 1 && Lines("kept the last picture(s) of rcn") == 1,
              "One line says what was left out, what was shown again and which navy kept its last picture");
        Check((string)Get(gcoBook, "PortraitsPath") == Path.Combine(root, "portraits"), "DCM's pictures are still read from DCM's own folder");

        // DCM's own lookups on GCO's book.
        var seen = new HashSet<string>();
        for (int id = 0; id < 400; id++)
        {
            object e = Call(gcoBook, "Portrait", new[] { typeof(string), typeof(string), typeof(int), typeof(int), typeof(string) }, "usn", "rear_admiral", 2028, id, null);
            seen.Add((string)Get(e, "file"));
        }
        Check(!seen.Contains("usn_13.png") && !seen.Contains("usn_17.png") && seen.Count == 14, "DCM's Portrait lookup gives US commanders only the 14 US pictures kept (" + seen.Count + ")");
        object own = Items(gcoBook, "portraits").Single(p => (string)Get(p, "file") == "mno_rn_test_01.png");
        object kept = Items(gcoBook, "portraits").First(p => (string)Get(p, "file") == "usn_01.png");
        Check((string)Call(gcoBook, "PortraitFile", new[] { entry }, own) == mine, "CommanderBook.PortraitFile finds SEST's picture in the pack's folder");
        Check((string)Call(gcoBook, "PortraitFile", new[] { entry }, kept) == Path.Combine(root, "portraits", "usn_01.png"), "CommanderBook.PortraitFile finds DCM's picture in DCM's folder");
        string pictures = (string)Get(gcoBook, "PortraitsPath"), mineFolder = Path.Combine(dir, "My portraits");
        Check((string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mod:mno_rn_test_01.png", pictures, mineFolder) == mine,
              "The player's own choice of SEST's picture resolves to the pack's folder");
        Check((string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mod:usn_01.png", pictures, mineFolder) == Path.Combine(root, "portraits", "usn_01.png"),
              "The player's own choice of DCM's picture still resolves to DCM's folder");
        Check((string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mine:mno_rn_test_01.png", pictures, mineFolder) == Path.Combine(mineFolder, "mno_rn_test_01.png"),
              "A picture of the player's own (My portraits) is left to DCM");

        // Words.
        object craven = Call(gcoBook, "Trait", new[] { typeof(string) }, "craven"), dcmCraven = Call(dcmBook, "Trait", new[] { typeof(string) }, "craven");
        Check((string)Get(craven, "name") == "Risk-averse" && (string)Get(dcmCraven, "name") == "Craven", "Craven reads Risk-averse in GCO and stays Craven in DCM's book");
        Check((string)Get(craven, "text") == (string)Get(dcmCraven, "text") && (string)Get(craven, "kind") == "flaw" && ReferenceEquals(Get(craven, "excludes"), Get(dcmCraven, "excludes")),
              "A trait given only a new name keeps DCM's text, kind and exclusions");
        object logistician = Call(gcoBook, "Trait", new[] { typeof(string) }, "logistician");
        Check(((string)Get(logistician, "enemyText")).Contains("their groups") && (string)Get(logistician, "name") == "Logistician", "An enemy dossier line reads they/their");
        Check(Items(gcoBook, "traits").Count == 44 && Items(gcoBook, "traits").Count(t => !Items(dcmBook, "traits").Contains(t)) == 27, "GCO's book has all 44 traits, 27 of them reworded copies");
        Check((string)Get(Call(gcoBook, "Navy", new[] { typeof(string) }, "soviet"), "name") == "Russian Navy" && (string)Get(Call(dcmBook, "Navy", new[] { typeof(string) }, "soviet"), "name") == "Soviet Navy",
              "The navy soviet is the Russian Navy in GCO and stays the Soviet Navy in DCM's book");
        Check(Items(gcoBook, "navies").Count == 29, "GCO's book keeps all 29 navies");

        // Again: a new book for the new definition, the line said once.
        object again = Get(Call(definition, "Load", new[] { typeof(string) }, campaign), "commanders");
        Check(!ReferenceEquals(again, gcoBook) && Files(again).Count == 69 + ownCount && Lines("17 of DCM's 86 portraits left out") == 1, "Each load gets its own book; the line is said once");

        // A campaign of another pack keeps DCM's book.
        object otherBook = Get(Call(definition, "Load", new[] { typeof(string) }, other), "commanders");
        Check(ReferenceEquals(otherBook, dcmBook) && Files(otherBook).Count == 86, "A campaign of another pack keeps Dynamic Campaign Mod's own book");

        // No picture left at all for a navy without fallback marks: all of its own stay.
        object manifest = Get(hook, "manifest");
        var hide = (IList)Get(manifest, "Hide");
        foreach (object h in hide) if ((string)Get(h, "File") == "rcn_02.png") Set(h, "Fallback", false);
        object noMark = Get(Call(definition, "Load", new[] { typeof(string) }, campaign), "commanders");
        Check(Files(noMark).Count(f => f.StartsWith("rcn_")) == 2, "Without a fallback mark a navy that would lose every picture keeps all of its own");

        // Not a reviewed image.
        string said = (string)Call(hook, "Bind", new[] { typeof(Assembly) }, rt);
        Check(said != null && said.StartsWith("GCO's commander look requires a reviewed Dynamic Campaign Mod image"), "An image that is not on the reviewed list is refused");
        Check(Lines("commanders unavailable") == 0, "No branch reported a failure");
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
