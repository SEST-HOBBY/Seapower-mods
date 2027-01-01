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
// portraits and one test picture. Every check runs DCM's own CampaignDefinition.Load, CommanderBook
// lookups and PlayerCommander.PortraitPath. With a stand-in assembly named
// DynamicCampaignMod.Fork (Pacific 2027's), a Workshop folder 3820272150 with
// a portraits manifest in that fork's format checks the external source: its
// naval faces are read in place while it is loaded and its switch is on.
//   mono WorldCommandersTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <mods-source/3813157776> <GCO campaign.json> <gco_commanders/manifest.json> <another pack's campaign.json> [<DynamicCampaignMod.Fork.dll stand-in>]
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
        string fork = args.Length > 7 ? Path.GetFullPath(args[7]) : null;
        try { Run(rt, game, Path.GetFullPath(args[2]), Path.GetFullPath(args[3]), Path.GetFullPath(args[4]), Path.GetFullPath(args[5]), Path.GetFullPath(args[6]), fork, dir); }
        finally { try { Directory.Delete(dir, true); } catch { } Console.SetOut(console); }
        if (Environment.GetEnvironmentVariable("SEST_COMMANDERS_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("World commanders: " + checks + " checks passed against Dynamic Campaign Mod " + version + "; stand-in pictures, no Unity, no PC gameplay claim.");
    }

    static List<string> First(object book, string navy) => ((IEnumerable)Get(Call(book, "Navy", new[] { typeof(string) }, navy), "first")).Cast<string>().ToList();

    // An officer's name and face go together (WorldCommanderWomen.cs), through
    // DCM's own draws of names, portraits and the signature of a message, and
    // on the Career page (WorldCommanderName.cs).
    static void Women(Assembly rt, Assembly dcm, object loaded, object dcmBook, object manifest, string ownFolder, string dcmFolder)
    {
        Type T(string name) => dcm.GetType("DynamicCampaignMod.Core." + name, true);
        Type state = T("State.CampaignState"), person = T("State.CommanderPerson"), navyType = T("Data.NavyDefinition"), character = T("State.PlayerCharacter");
        object book = Get(loaded, "commanders");
        var faces = new HashSet<string>(((IList)Get(manifest, "Portraits")).Cast<object>().Where(o => (bool)Get(o, "Woman")).Select(o => (string)Get(o, "File")));
        var women = new Dictionary<string, object>();
        foreach (DictionaryEntry e in (IDictionary)Get(manifest, "Women")) women[(string)e.Key] = e.Value;
        Check(women.Count == 10 && faces.Count == 21, "The shipped manifest has women's names for 10 navies and 21 women's portraits (" + women.Count + ", " + faces.Count + ")");
        Check(Lines("women's names in 10 navies") == 1 && Lines("no women's names and portraits") == 0, "The line counts the navies with women");
        Check(women.Keys.All(n => ((IEnumerable<string>)Get(women[n], "First")).All(First(book, n).Contains)), "Each of those navies has its women's names in GCO's book");
        Check(!First(dcmBook, "usn").Contains("Katherine") && !First(dcmBook, "soviet").Contains("Yelena"), "DCM's own book keeps its names");
        object campaign = Activator.CreateInstance(state);
        Set(campaign, "Definition", loaded);
        Set(campaign, "PlayerSideId", (string)Get(((IEnumerable)Get(loaded, "sides")).Cast<object>().First(), "id"));

        // Faces: every navy, women's names and men's, many officers.
        var portraitOf = T("Sim.CommanderView").GetMethod("PortraitOf", All);
        int wrong = 0, asked = 0;
        var shown = new HashSet<string>();
        foreach (string navy in women.Keys)
        {
            var hers = (HashSet<string>)Get(women[navy], "First");
            foreach (string first in First(book, navy))
                for (int id = 1; id <= 12; id++)
                {
                    object officer = Activator.CreateInstance(person);
                    Set(officer, "Id", id * 37); Set(officer, "First", first); Set(officer, "Last", "Test"); Set(officer, "Navy", navy); Set(officer, "RankKey", "captain");
                    string face = (string)portraitOf.Invoke(null, new[] { campaign, officer, null });
                    asked++;
                    if (face == null || !File.Exists(face) || faces.Contains(Path.GetFileName(face)) != hers.Contains(first)) wrong++;
                    else shown.Add(Path.GetFileName(face));
                }
        }
        Check(wrong == 0 && asked > 200 * women.Count, "CommanderView.PortraitOf shows a woman's face for a woman's name and a man's for a man's, a file on disk each time (" + wrong + " of " + asked + " wrong)");
        Check(faces.All(shown.Contains), "Every woman's portrait is shown to someone");

        // Names: DCM's three draws of a first and a last name, and the player's.
        var nameFor = T("Sim.Commanders").GetMethod("NameFor", All);
        var senders = T("Sim.Events.EventSenders");
        var senderName = senders.GetMethod("DrawName", All);
        var officerName = T("Sim.Events.EventLevers").GetMethod("OfficerName", All);
        var playerName = T("Sim.PlayerCommander").GetMethod("DrawName", All, null, new[] { navyType, typeof(string) }, null);
        foreach (string navy in new[] { "egyptian", "qatari", "usn", "kpan" })
        {
            object definition = Call(book, "Navy", new[] { typeof(string) }, navy);
            var hers = (HashSet<string>)Get(women[navy], "First");
            var forms = (Dictionary<string, string>)Get(women[navy], "Last");
            var draws = new Dictionary<string, Func<string, (string, string)>>
            {
                ["Commanders.NameFor"] = key => ((string, string))nameFor.Invoke(null, new object[] { definition, key, new HashSet<string>() }),
                ["EventSenders.DrawName"] = key => ((string, string))senderName.Invoke(null, new[] { campaign, definition, key, null }),
                ["EventLevers.OfficerName"] = key => ((string, string))officerName.Invoke(null, new[] { campaign, definition, key }),
                ["PlayerCommander.DrawName"] = key =>
                {
                    string all = (string)playerName.Invoke(null, new[] { definition, key });
                    foreach (string f in First(book, navy))
                    {
                        if (all.StartsWith(f + " ")) return (f, all.Substring(f.Length + 1));
                        if (all.EndsWith(" " + f)) return (f, all.Substring(0, all.Length - f.Length - 1));
                    }
                    return (all, "");
                }
            };
            foreach (var draw in draws)
            {
                int w = 0, m = 0, bad = 0;
                for (int i = 0; i < 300; i++)
                {
                    var (first, last) = draw.Value("test/" + i);
                    bool her = hers.Contains(first);
                    if (her) w++; else m++;
                    if (last == "" || (her ? forms.ContainsKey(last) : forms.ContainsValue(last) && !forms.ContainsKey(last))) bad++;
                }
                Check(w > 0 && m > w && bad == 0, draw.Key + " draws women and men of " + navy + ", each with the surname's own form (" + w + " women, " + m + " men, " + bad + " wrong)");
            }
        }

        // Who signs a message, and the picture beside the signature.
        var made = senders.GetMethods(All).Single(x => x.Name == "Made");
        var paper = senders.GetMethods(All).Single(x => x.Name == "Paper");
        int signedBy = 0, ladies = 0;
        foreach (object side in ((IEnumerable)Get(loaded, "sides")).Cast<object>())
            foreach (object fleet in ((IEnumerable)Get(loaded, "fleets")).Cast<object>().Where(f => Equals(Get(f, "side"), Get(side, "id"))))
            {
                // The fleet's own name, and others beside it: 10 navies have women, too few for one draw a fleet.
                for (int i = 0; i < 12; i++)
                {
                    object sender = made.Invoke(null, new[] { campaign, Get(side, "id"), (string)Get(fleet, "name") + (i == 0 ? "" : " " + i), null, null });
                    string navy = (string)Get(sender, "Navy"), file = (string)Get(sender, "Portrait");
                    if (file == null || navy == null) continue;
                    bool her = women.ContainsKey(navy) && ((HashSet<string>)Get(women[navy], "First")).Contains((string)Get(sender, "First"));
                    Check(faces.Contains(file) == her, "The officer who signs for " + Get(fleet, "name") + " has a face to go with the name " + Get(sender, "First") + " (" + file + ")");
                    string beside = (string)Get(paper.Invoke(null, new[] { campaign, sender }), "Portrait");
                    if (beside != null) Check(beside == Path.Combine(file.StartsWith("mno_") ? ownFolder : dcmFolder, file) && File.Exists(beside), "The picture beside the signature is found where it is (" + beside + ")");
                    signedBy++; if (her) ladies++;
                }
            }
        Check(signedBy > 120 && ladies > 0, "Messages signed " + signedBy + " times for the fleets, " + ladies + " by women");

        // The Career page: the name drawn again until it goes with the face.
        var page = rt.GetType("Sest.RuntimeFixes.WorldCommanderName", true);
        page.GetMethod("Bind", All).Invoke(null, new object[] { dcm, false });
        var setup = dcm.GetType("DynamicCampaignMod.UI.Start.CareerSetupViewModel", true);
        object open = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(setup);
        object egyptian = Call(book, "Navy", new[] { typeof(string) }, "egyptian");
        Set(open, "_campaign", loaded); Set(open, "_nation", "Egypt"); Set(open, "_navy", egyptian); Set(open, "_random", new Random(5));
        page.GetMethod("Opened", All).Invoke(null, new[] { open, loaded });
        bool Her() => ((HashSet<string>)Get(women["egyptian"], "First")).Any(f => ((string)Get(open, "_name")).StartsWith(f + " "));
        int right = 0;
        for (int i = 0; i < 40; i++)
        {
            bool her = i % 2 == 0;
            Set(open, "_portrait", her ? "mod:mno_egyptian_06.jpg" : "mod:mno_egyptian_01.jpg");
            Call(open, "DrawName", Type.EmptyTypes);
            page.GetMethod("NameDrawn", All).Invoke(null, new[] { open });
            if (Her() == her) right++;
        }
        Check(right == 40, "On the Career page a woman's picture gets a woman's name and a man's a man's (" + right + " of 40)");
        string typed = "Someone Else";
        Set(open, "_portrait", "mod:mno_egyptian_06.jpg"); Set(open, "_name", typed);
        page.GetMethod("NameDrawn", All).Invoke(null, new[] { open });
        Check((string)Get(open, "_name") == typed, "A name the player typed stays");
        Set(open, "_portrait", "mine:me.png"); Call(open, "DrawName", Type.EmptyTypes);
        string before = (string)Get(open, "_name");
        page.GetMethod("NameDrawn", All).Invoke(null, new[] { open });
        Check((string)Get(open, "_name") == before, "A picture of the player's own takes any name");
        Check(Lines("one name or face left as") == 0, "No name or face was left on a fault");
    }

    static void Run(Assembly rt, Assembly game, string image, string data, string gco, string shipped, string other, string fork, string dir)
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
        Check(swapped == 76, "The test's manifest takes the stand-ins' hashes for 76 of the 77 hidden portraits");
        // SEST's own pictures as shipped (the pictures beside the manifest),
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
        Check(((IList)Get(parsed, "Hide")).Count == 77 && ((IList)Get(parsed, "Portraits")).Count == ownShipped.Count && ((IDictionary)Get(parsed, "Traits")).Count == 27 && ((IDictionary)Get(parsed, "Navies")).Count == 1 && ((IList)Get(parsed, "Added")).Count == 21,
              "The shipped manifest reads as 77 hidden portraits, " + ownShipped.Count + " SEST ones, 27 traits, 1 navy reworded and 21 added");
        bool refused = false;
        try { Call(hook, "Parse", new[] { typeof(string) }, "{ \"format\": 2 }"); } catch (InvalidDataException) { refused = true; }
        Check(refused, "A manifest of another format is refused");

        // Switched off: one line, nothing bound.
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool), typeof(string) }, game, false, pack);
        Check(Lines("commanders: switched off (WorldCommanders=0)") == 1 && !(bool)Get(hook, "waiting"), "WorldCommanders=0 logs one line and does not wait for Dynamic Campaign Mod");
        // On before DCM is loaded: waits, then binds as the image loads. The
        // Pacific 2027 source's switch is 1 here ([Runtime] as RuntimeFixesMod reads it).
        Set(hook, "Option", (Func<string, string>)(option => option == "WorldCommandersPacific2027" ? "1" : "0"));
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool), typeof(string) }, game, true, pack);
        Check(Lines("commanders: Pacific 2027 - Dynamic Campaign (TofuFallingFromSky, Workshop 3820272150) portraits on (WorldCommandersPacific2027=1)") == 1,
              "The shipped manifest's Pacific 2027 source reads its switch at start and says so in one line");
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
        Check(files.Count == 10 + ownCount, "GCO's book has DCM's 86 portraits less 76 left out, plus SEST's " + ownCount + " on disk (" + files.Count + ")");
        Check(ownShipped.All(files.Contains) && !files.Contains("mno_rn_test_02.png"), "Every shipped SEST picture is added; a listed one missing on disk is not");
        foreach (string gone in new[] { "usn_03.png", "usn_05.png", "usn_07.png", "usn_13.png", "usn_17.png", "soviet_03.png", "soviet_13.png", "plan_05.png", "jmsdf_01.png", "rn_05.png", "rcn_01.png", "rcn_02.png" })
            Check(!files.Contains(gone), gone + " is left out of GCO's book");
        Check(files.Contains("usn_18.png"), "usn_18, whose picture differs from the reviewed one, is shown");
        Check(files.Contains("mno_rn_test_01.png"), "SEST's picture is added");
        Check(Files(dcmBook).Count == 86 && Files(dcmBook).Contains("usn_13.png"), "DCM's cached book still has all 86");
        Check(Lines("76 of DCM's 86 portraits left out") == 1 && Lines("1 listed picture(s) differ from the reviewed one") == 1 && Lines("kept the last picture(s)") == 0,
              "One line says what was left out and what was shown again; no navy needs a picture kept, now that SEST has some of the Royal Canadian Navy");
        Check((string)Get(gcoBook, "PortraitsPath") == Path.Combine(root, "portraits"), "DCM's pictures are still read from DCM's own folder");

        // DCM's own lookups on GCO's book.
        int usnOwn = ownShipped.Count(f => f.StartsWith("mno_usn_"));
        var seen = new HashSet<string>();
        for (int id = 0; id < 400; id++)
        {
            object e = Call(gcoBook, "Portrait", new[] { typeof(string), typeof(string), typeof(int), typeof(int), typeof(string) }, "usn", "rear_admiral", 2028, id, null);
            seen.Add((string)Get(e, "file"));
        }
        Check(!seen.Contains("usn_13.png") && !seen.Contains("usn_17.png") && seen.Count == 1 + usnOwn, "DCM's Portrait lookup gives US commanders the one US picture kept (usn_18, changed) and SEST's " + usnOwn + " (" + seen.Count + ")");
        object own = Items(gcoBook, "portraits").Single(p => (string)Get(p, "file") == "mno_rn_test_01.png");
        object kept = Items(gcoBook, "portraits").First(p => (string)Get(p, "file") == "egyptian_01.png");
        Check((string)Call(gcoBook, "PortraitFile", new[] { entry }, own) == mine, "CommanderBook.PortraitFile finds SEST's picture in the pack's folder");
        Check((string)Call(gcoBook, "PortraitFile", new[] { entry }, kept) == Path.Combine(root, "portraits", "egyptian_01.png"), "CommanderBook.PortraitFile finds DCM's picture in DCM's folder");
        string pictures = (string)Get(gcoBook, "PortraitsPath"), mineFolder = Path.Combine(dir, "My portraits");
        Check((string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mod:mno_rn_test_01.png", pictures, mineFolder) == mine,
              "The player's own choice of SEST's picture resolves to the pack's folder");
        Check((string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mod:egyptian_01.png", pictures, mineFolder) == Path.Combine(root, "portraits", "egyptian_01.png"),
              "The player's own choice of DCM's picture still resolves to DCM's folder");
        string left = (string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mod:mno_ran_07.jpg", pictures, mineFolder);
        Check(!ownShipped.Contains("mno_ran_07.jpg") && File.Exists(left) && Path.GetFileName(left).StartsWith("mno_ran_"),
              "A career whose face MNO no longer ships gets another of the same navy's (" + Path.GetFileName(left) + ")");
        foreach (string navy in new[] { "jmsdf", "ran", "rn", "soviet", "plan", "rokn", "rnln", "pakistani", "marine_nationale", "marina_militare", "rdn", "hellenic", "rnon", "rsn", "israeli", "bundesmarine", "rcn", "rnzn", "rtn", "swedish", "polish", "philippine", "belgian", "chilean", "saudi", "south_african", "rocn", "indian", "brazilian", "iranian", "kenyan", "spanish", "vpn", "turkish", "indonesian", "nigerian", "algerian", "moroccan" })
            Check(files.Where(f => f.StartsWith(navy + "_") || f.StartsWith("mno_" + navy + "_")).All(f => f.EndsWith(".png") && f.StartsWith("mno_")), navy + " is shown by photographs only");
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
        Check(Items(gcoBook, "navies").Count == 50 && Items(dcmBook, "navies").Count == 29, "GCO's book has DCM's 29 navies and 21 of its own; DCM's keeps 29");
        Check((string)Get(Items(gcoBook, "navies")[0], "id") == "usn", "DCM's own navies come first, so its last resort is unchanged");
        // DCM's own check of a book, and its own lookups for every GCO nation.
        Call(gcoBook, "Validate", new[] { typeof(string) }, "GCO's book");
        var nations = ((IEnumerable)Get(loaded, "sides")).Cast<object>().SelectMany(s => ((IEnumerable)Get(s, "nations")).Cast<string>()).ToList();
        var without = nations.Where(n => n != "Russia" && Call(gcoBook, "NavyOfNation", new[] { typeof(string) }, n) == null).ToList();
        Check(nations.Count == 44 && without.Count == 0, "Every GCO nation but Russia (WorldRussianNavy) has a navy of its own" + string.Concat(without.Select(n => " " + n)));
        // No officer in GCO without a picture, whatever the nation, rank or number.
        var portraitArgs = new[] { typeof(string), typeof(string), typeof(int), typeof(int), typeof(string) };
        Func<string, string, int, string, string> faceOf = (navy, rank, id, except) =>
        {
            object entry = Call(gcoBook, "Portrait", portraitArgs, navy, rank, 2028, id, except);
            return entry == null ? null : (string)Get(entry, "file");
        };
        foreach (string nation in nations)
        {
            object navy = Call(gcoBook, "NavyOfNation", new[] { typeof(string) }, nation);
            string id = navy == null ? "soviet" : (string)Get(navy, "id");
            var blank = new[] { "captain", "flag1", "rear_admiral", "vice_admiral" }.Where(r => Enumerable.Range(1, 40).Any(i => faceOf(id, r, i, null) == null)).ToList();
            Check(blank.Count == 0, "Every officer of " + nation + " has a portrait" + string.Concat(blank.Select(r => " " + r)));
        }
        // When the player takes one of Singapore's faces the other officers have the rest
        // (DCM alone ships one for that navy and never shows the player's twice).
        Check(Enumerable.Range(1, 40).All(i => { string file = faceOf("rsn", "rear_admiral", i, "mno_rsn_01.png"); return file != null && file != "mno_rsn_01.png"; }),
              "Singapore's officers have faces left when the player takes one");
        foreach (var kv in new Dictionary<string, string> { ["India"] = "Indian Navy", ["Iran"] = "Islamic Republic of Iran Navy", ["US"] = "US Navy" })
        {
            object navy = Call(player, "NavyOf", new[] { definition, typeof(string) }, loaded, kv.Key);
            Check((string)Get(navy, "name") == kv.Value, "DCM gives an officer of " + kv.Key + " the " + kv.Value);
            string officer = (string)Call(player, "DrawName", new[] { navy.GetType(), typeof(string) }, navy, "test/" + kv.Key);
            Check(((IEnumerable)Get(navy, "last")).Cast<string>().Any(officer.EndsWith), "and a name from that navy's list (" + officer + ")");
        }
        Check(Lines("21 navies added for nations without one") == 1, "The line counts the added navies");

        Women(rt, dcm, loaded, dcmBook, parsed, Path.Combine(pack, "gco_commanders"), Path.Combine(root, "portraits"));

        // Again: a new book for the new definition, the line said once.
        object again = Get(Call(definition, "Load", new[] { typeof(string) }, campaign), "commanders");
        Check(!ReferenceEquals(again, gcoBook) && Files(again).Count == 10 + ownCount && Lines("76 of DCM's 86 portraits left out") == 1, "Each load gets its own book; the line is said once");

        // A campaign of another pack keeps DCM's book.
        object otherBook = Get(Call(definition, "Load", new[] { typeof(string) }, other), "commanders");
        Check(ReferenceEquals(otherBook, dcmBook) && Files(otherBook).Count == 86, "A campaign of another pack keeps Dynamic Campaign Mod's own book");

        // Pacific 2027's portraits (manifest "external"), read in place.
        Check(Lines("Pacific 2027 - Dynamic Campaign is not loaded, so none of its portraits") == 1 && files.All(f => !f.StartsWith("ext_")),
              "While Pacific 2027 is not loaded GCO adds none of its portraits and says so once");
        if (fork == null) version += "; no Pacific 2027 stand-in given, its loaded case not run";
        else
        {
            string p27 = Path.Combine(dir, "content", "3820272150"), there = Path.Combine(p27, "portraits");
            Copy(fork, Path.Combine(p27, "DynamicCampaignMod.Fork.dll"));
            Directory.CreateDirectory(there);
            File.WriteAllText(Path.Combine(there, "manifest.json"), "{ \"_about\": \"stand-in in the fork's format\", \"portraits\": [\n" +
                " { \"navy\": \"usn\", \"file\": \"usn27_01.png\", \"from\": 2000, \"role\": \"flag\" },\n" +
                " { \"navy\": \"usn\", \"file\": \"usn27_02.png\", \"from\": 2000, \"role\": \"aviator\" },\n" +
                " { \"navy\": \"usn\", \"file\": \"usn27_03.png\", \"from\": 2000, \"role\": \"any\", \"sex\": \"f\" },\n" +
                " { \"navy\": \"plaaf\", \"file\": \"plaaf27_01.png\", \"from\": 2000, \"role\": \"flag\" },\n" +
                " { \"navy\": \"plan\", \"file\": \"plan27_01.png\", \"from\": 2000, \"role\": \"surface\" },\n" +
                " { \"navy\": \"jmsdf\", \"file\": \"jmsdf27_01.png\", \"from\": 2000, \"role\": \"carrier\" },\n" +
                " { \"navy\": \"rokn\", \"file\": \"../rokn27_01.png\", \"from\": 2000, \"role\": \"flag\" },\n" +
                " { \"navy\": \"ran\", \"file\": \"ran27_01.png\" }\n] }\n");
            foreach (string f in new[] { "usn27_01.png", "usn27_02.png", "usn27_03.png", "plaaf27_01.png", "plan27_01.png", "ran27_01.png" })
                File.WriteAllBytes(Path.Combine(there, f), Encoding.UTF8.GetBytes("Pacific 2027 stand-in " + f));
            File.WriteAllBytes(Path.Combine(p27, "rokn27_01.png"), Encoding.UTF8.GetBytes("outside its portraits folder"));
            var forkImage = Assembly.LoadFrom(Path.Combine(p27, "DynamicCampaignMod.Fork.dll"));
            Check(forkImage.GetName().Name == "DynamicCampaignMod.Fork", "The stand-in carries Pacific 2027's assembly name");
            object withFork = Get(Call(definition, "Load", new[] { typeof(string) }, campaign), "commanders");
            var withFiles = Files(withFork);
            var ext = withFiles.Where(f => f.StartsWith("ext_")).OrderBy(f => f, StringComparer.Ordinal).ToList();
            Check(ext.SequenceEqual(new[] { "ext_pacific_2027_plan27_01.png", "ext_pacific_2027_ran27_01.png", "ext_pacific_2027_usn27_01.png" }),
                  "Pacific 2027's naval flag, surface and untagged faces are added; an aviator, a face tagged f, an air force's, a missing file and a path outside its folder are not (" + string.Join(", ", ext) + ")");
            Check(withFiles.Count == 10 + ownCount + 3, "GCO's book is DCM's kept portraits, SEST's and Pacific 2027's three (" + withFiles.Count + ")");
            Check(Lines("3 of Pacific 2027 - Dynamic Campaign's 8 portraits added from " + there + " (plan 1, ran 1, usn 1)") == 1,
                  "One line says how many of Pacific 2027's were added, from where and for which navies");
            object usn27 = Items(withFork, "portraits").Single(p => (string)Get(p, "file") == "ext_pacific_2027_usn27_01.png");
            Check((string)Get(usn27, "navy") == "usn" && (int?)Get(usn27, "from") == 2000 && Get(usn27, "to") == null && Get(usn27, "rank") == null,
                  "The entry keeps Pacific 2027's navy and years, with no rank (a promotion keeps the face)");
            Check((string)Call(withFork, "PortraitFile", new[] { entry }, usn27) == Path.Combine(there, "usn27_01.png"),
                  "CommanderBook.PortraitFile finds Pacific 2027's picture in Pacific 2027's own folder");
            Check((string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mod:ext_pacific_2027_usn27_01.png", pictures, mineFolder) == Path.Combine(there, "usn27_01.png"),
                  "The player's own choice of a Pacific 2027 picture resolves to Pacific 2027's folder");
            Check((string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mod:ext_pacific_2027_usn27_02.png", pictures, mineFolder) != Path.Combine(there, "usn27_02.png"),
                  "A Pacific 2027 picture that was not added is not resolved to its folder");
            var plan = new HashSet<string>();
            for (int id = 0; id < 400; id++)
                plan.Add((string)Get(Call(withFork, "Portrait", new[] { typeof(string), typeof(string), typeof(int), typeof(int), typeof(string) }, "plan", "rear_admiral", 2028, id, null), "file"));
            Check(plan.Contains("ext_pacific_2027_plan27_01.png") && plan.Count > 1, "DCM's Portrait lookup gives PLA Navy commanders Pacific 2027's face among the others");
            Check(Files(dcmBook).Count == 86 && Files(dcmBook).All(f => !f.StartsWith("ext_")), "DCM's cached book still has its own 86 only");
            // Its switch off: nothing, even while loaded.
            object source = ((IList)Get(Get(hook, "manifest"), "External"))[0];
            Set(source, "On", false);
            var offFiles = Files(Get(Call(definition, "Load", new[] { typeof(string) }, campaign), "commanders"));
            Check(offFiles.All(f => !f.StartsWith("ext_")) && offFiles.Count == 10 + ownCount, "With its switch off Pacific 2027 adds nothing, even while loaded");
            Set(source, "On", true);
            // Loaded, but its portraits folder is not there: nothing, one line.
            Directory.Move(there, there + "-moved");
            var goneFiles = Files(Get(Call(definition, "Load", new[] { typeof(string) }, campaign), "commanders"));
            Check(goneFiles.All(f => !f.StartsWith("ext_")) && Lines("Pacific 2027 - Dynamic Campaign is loaded but its portraits/manifest.json was not found") == 1,
                  "Loaded without its portraits folder, Pacific 2027 adds nothing and says so once");
            Check((string)Call(player, "PortraitPath", new[] { typeof(string), typeof(string), typeof(string) }, "mod:ext_pacific_2027_usn27_01.png", pictures, mineFolder) != Path.Combine(there, "usn27_01.png"),
                  "A Pacific 2027 picture no longer on disk is left to DCM");
            Directory.Move(there + "-moved", there);
        }

        // Without SEST's pictures of a navy: its fallback picture is kept, and an added navy shows none.
        object manifest = Get(hook, "manifest");
        var listed = (IList)Get(manifest, "Portraits");
        foreach (object o in listed.Cast<object>().Where(o => new[] { "rcn", "qatari" }.Contains((string)Get(o, "Navy"))).ToList()) listed.Remove(o);
        object fewer = Get(Call(definition, "Load", new[] { typeof(string) }, campaign), "commanders");
        Check(Files(fewer).Contains("rcn_02.png") && Files(fewer).Count(f => f.Contains("rcn_")) == 1 && Lines("kept the last picture(s) of rcn") == 1,
              "Without SEST's, the Royal Canadian Navy keeps its fallback picture, its last, and the line says so");
        Check(Call(fewer, "Portrait", new[] { typeof(string), typeof(string), typeof(int), typeof(int), typeof(string) }, "qatari", "captain", 2028, 7, null) == null,
              "An added navy without portraits shows none, not another country's");
        Check(!First(fewer, "qatari").Contains("Noor") && First(fewer, "usn").Contains("Katherine"), "A navy without a woman's portrait gets no women's names");

        // No picture left at all for a navy without fallback marks: all of its own stay.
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
