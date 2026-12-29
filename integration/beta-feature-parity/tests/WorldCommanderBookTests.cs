using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// Dynamic Campaign Mod's own commander book for a campaign from another mod
// (runtime/WorldCommanderBook.cs) against a captured Dynamic Campaign Mod
// image, under Mono without Unity. The capture holds the image only, so the
// image is staged in a temporary folder beside the mod's own commanders,
// portraits manifest and awards from mods-source (portrait pictures are not
// in the repository; the manifest's entries are checked). Every branch runs
// DCM's own CommanderBook and AwardBook lookups and CampaignDefinition.Load
// on the shipped GCO campaign.json.
//
// On 1.0.4 (b816459d) the runtime sets CommanderBook.Fallback. From 1.0.5
// (c6b7b7b1) DCM sets it itself (GameFiles.UseModFolderFallback) and the
// runtime stands down; the test then gives the field the value DCM gives it
// (its own folder, which ModFolder finds by commanders/navies.json beside
// the image) and checks GCO reads the same book through DCM's own code.
//   mono WorldCommanderBookTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <mods-source/3813157776> <GCO campaign.json> <test campaigns' dynamic_campaigns>
static class WorldCommanderBookTests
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
    static string version = "?", named = "?", mode = "?";
    // Every string literal a method loads (ldstr, 0x72 and a 0x70 token).
    static HashSet<string> Literals(MethodInfo method)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        byte[] il = method.GetMethodBody()?.GetILAsByteArray() ?? new byte[0];
        for (int i = 0; i + 4 < il.Length; i++)
        {
            if (il[i] != 0x72 || il[i + 4] != 0x70) continue;
            try { found.Add(method.Module.ResolveString(BitConverter.ToInt32(il, i + 1))); } catch { }
        }
        return found;
    }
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
    static int Count(object book, string list) => ((ICollection)Get(book, list)).Count;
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
        // The GameMain.Update fallback is hooked on the stand-in below: Mono
        // cannot compile the game's own Update without Unity.
        var game = typeof(SeaPower.GameMain).Assembly;
        string image = Path.GetFullPath(args[2]), data = Path.GetFullPath(args[3]), gco = Path.GetFullPath(args[4]);
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        // Mono's own temporary folder may be a symbolic link; DCM and the hook both take full paths.
        string dir = Path.Combine(Path.GetFullPath(Path.GetTempPath()), "SEST-WorldCommanderBook-" + Guid.NewGuid().ToString("N"));
        string[] others = Directory.GetFiles(Path.GetFullPath(args[5]), "campaign.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
        try { Run(rt, game, image, data, gco, dir, others); }
        finally { try { Directory.Delete(dir, true); } catch { } Console.SetOut(console); }
        // SEST_COMMANDER_BOOK_LOG=1 prints the runtime's log lines and the navy each career nation gets.
        if (Environment.GetEnvironmentVariable("SEST_COMMANDER_BOOK_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("World commander book: " + checks + " checks passed against Dynamic Campaign Mod " + version + " (" + mode + "); no Unity, no portrait pictures, no PC gameplay claim.");
    }

    static void Run(Assembly rt, Assembly game, string image, string data, string gco, string dir, string[] others)
    {
        var hook = rt.GetType("Sest.RuntimeFixes.WorldCommanderBook", true);
        string root = Path.Combine(dir, "content", "3813157776");
        Copy(image, Path.Combine(root, "DynamicCampaignMod.dll"));
        foreach (string file in new[] { "commanders/navies.json", "commanders/traits.json", "portraits/manifest.json", "career/awards.json" })
            Copy(Path.Combine(data, file), Path.Combine(root, file));
        string navies = Path.Combine(root, "commanders", "navies.json");
        Check(!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType("DynamicCampaignMod.Core.Data.CommanderBook", false) != null), "Dynamic Campaign Mod is not loaded when the test starts");

        // Switched off: one line, nothing bound, nothing waiting for DCM.
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool) }, game, false);
        Check(Lines("commander book: switched off (WorldCommanderBook=0)") == 1 && !(bool)Get(hook, "waiting"), "WorldCommanderBook=0 logs one line and does not wait for Dynamic Campaign Mod");

        // On before DCM is loaded: one line, then the field is set as the image loads, before any DCM code has run.
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool) }, game, true);
        Check(Lines("commander book: Dynamic Campaign Mod is not loaded; nothing set") == 1 && (bool)Get(hook, "waiting"), "Without Dynamic Campaign Mod the hook logs one line and waits");
        Check(Lines("commander book unavailable") == 0, "Waiting for Dynamic Campaign Mod is not a failure");
        var dcm = Assembly.LoadFrom(Path.Combine(root, "DynamicCampaignMod.dll"));
        var book = dcm.GetType("DynamicCampaignMod.Core.Data.CommanderBook", true);
        var awards = dcm.GetType("DynamicCampaignMod.Core.Data.AwardBook", true);
        var definition = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        object builtin = Get(book, "Builtin"), builtinAwards = Get(awards, "Builtin");
        version = dcm.GetName().Version.ToString(3);
        // What the log calls it: the version, or the short hash of one MNO has not reviewed.
        named = (string)Call(rt.GetType("Sest.RuntimeFixes.DcmImages", true), "Name", new[] { typeof(string) }, Call(rt.GetType("Sest.RuntimeFixes.Api", true), "FileSha256Hex", new[] { typeof(string) }, image));
        var own = dcm.GetType("DynamicCampaignMod.Game.Session.GameFiles", false)?.GetMethod("UseModFolderFallback", All, null, Type.EmptyTypes, null);
        bool native = own != null;
        mode = native ? "Dynamic Campaign Mod sets the fallback itself; the runtime stands down" : "the runtime sets the fallback";
        Check(!(bool)Get(hook, "waiting"), "Loading Dynamic Campaign Mod ends the wait");
        if (!native)
        {
            Check((string)Get(book, "Fallback") == root, "Loading Dynamic Campaign Mod sets CommanderBook.Fallback to the image's own folder");
            Check(Lines("commander book: CommanderBook.Fallback set to " + root) == 1, "Setting the field logs one line that names the folder");
        }
        else
        {
            var field = book.GetField("Fallback", All);
            Check((bool)Call(hook, "Stores", new[] { typeof(MethodInfo), typeof(FieldInfo) }, own, field), "GameFiles.UseModFolderFallback stores CommanderBook.Fallback itself");
            var folder = dcm.GetType("DynamicCampaignMod.Game.Session.GameFiles", true).GetMethod("ModFolder", All, null, Type.EmptyTypes, null);
            Check(folder?.ReturnType == typeof(string) && Literals(folder).Contains("commanders/navies.json"), "GameFiles.ModFolder finds the mod's folder by its commanders/navies.json");
            Check(Get(book, "Fallback") == null, "Loading Dynamic Campaign Mod " + version + " leaves CommanderBook.Fallback to Dynamic Campaign Mod");
            Check(Lines("commander book: left to Dynamic Campaign Mod " + named) == 1 && Lines("nothing set here") == 1, "Standing down logs one line that names the image");
            // What DCM's own UseModFolderFallback stores once the menu is up:
            // ModFolder(), the mod folder holding this image and commanders/navies.json.
            Set(book, "Fallback", root);
        }
        int before = SeaPower.GameMain.Updates;
        new SeaPower.GameMain().Update();
        Check(SeaPower.GameMain.Updates == before + 1 && Lines("] commander book: ") == 3, "The GameMain.Update fallback runs and does nothing once the field is set");

        // GCO is outside DCM's folder and its mod has no commanders folder.
        string gcoRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(gco)));
        Check(!File.Exists(Path.Combine(gcoRoot, "commanders", "navies.json")) && !gco.StartsWith(root, StringComparison.Ordinal), "The GCO campaign ships no commanders folder and lies outside Dynamic Campaign Mod's folder");
        object real = BookOf(book, gco);
        Check(!ReferenceEquals(real, builtin) && Count(builtin, "navies") == 1 && Count(builtin, "traits") == 0 && Count(builtin, "portraits") == 0,
              "ForCampaign no longer answers GCO with the built-in book (one navy, no traits, no portraits)");
        Check(Count(real, "navies") == 29 && Count(real, "traits") == 44 && Count(real, "portraits") == 86, "GCO gets Dynamic Campaign Mod's 29 navies, 44 traits and 86 portrait manifest entries");
        Check((string)Get(real, "PortraitsPath") == Path.Combine(root, "portraits"), "Portrait pictures are read from Dynamic Campaign Mod's own portraits folder");
        var kinds = ((IEnumerable)Get(real, "traits")).Cast<object>().Select(t => (string)Get(t, "kind")).ToList();
        Check(kinds.Contains("personality") && kinds.Contains("flaw"), "The book has the personality traits and flaws the Career page lists as STRENGTHS and FLAWS");
        var pictured = new HashSet<string>(((IEnumerable)Get(real, "portraits")).Cast<object>().Select(p => (string)Get(p, "navy")));
        foreach (string navy in new[] { "usn", "rn", "jmsdf", "ran", "soviet", "plan", "marine_nationale" })
            Check(Call(real, "Navy", new[] { typeof(string) }, navy) != null && pictured.Contains(navy), "The book has the navy " + navy + " and portrait manifest entries for it");
        object realAwards = BookOf(awards, gco);
        Check(!ReferenceEquals(realAwards, builtinAwards) && Call(realAwards, "Navy", new[] { typeof(string) }, "usn") != null, "AwardBook.ForCampaign answers GCO with Dynamic Campaign Mod's own awards");

        // DCM's own Load of the shipped campaign with the real book: every
        // fleet's navy and sectorNavies id is checked there and an unknown
        // one throws.
        object loaded = Call(definition, "Load", new[] { typeof(string) }, gco);
        Check(ReferenceEquals(Get(loaded, "commanders"), real) && ReferenceEquals(Get(loaded, "awards"), realAwards), "CampaignDefinition.Load reads GCO with the real books and accepts every fleet navy");
        var player = dcm.GetType("DynamicCampaignMod.Core.Sim.PlayerCommander", true);
        // Recorded, not chosen: the navy DCM 1.0.4 gives each GCO Career nation
        // with its own data. India, Russia and Iran have no navy in the book.
        var expected = new Dictionary<string, string> {
            { "US", "usn" }, { "UK", "rn" }, { "France", "marine_nationale" }, { "Japan", "jmsdf" }, { "Australia", "ran" },
            { "India", "usn" }, { "Russia", "plan" }, { "China", "plan" }, { "Iran", "plan" } };
        foreach (var pair in expected)
        {
            object ofNation = Call(real, "NavyOfNation", new[] { typeof(string) }, pair.Key);
            object navy = Call(player, "NavyOf", new[] { definition, typeof(string) }, loaded, pair.Key);
            Console.WriteLine("career nation " + pair.Key + ": NavyOfNation " + (ofNation == null ? "none" : (string)Get(ofNation, "id")) + ", PlayerCommander.NavyOf " + (string)Get(navy, "id"));
            Check((string)Get(navy, "id") == pair.Value, "PlayerCommander.NavyOf gives " + pair.Key + " the navy " + pair.Value);
        }
        foreach (string none in new[] { "India", "Russia", "Iran" })
            Check(Call(real, "NavyOfNation", new[] { typeof(string) }, none) == null, "Dynamic Campaign Mod's book has no navy for " + none + "; SEST adds none here");

        // A career saved under the built-in book stores the navy id "navy".
        // CampaignSave.Read attaches the save to the freshly loaded
        // definition; the real book has no such id and DCM falls back.
        Check((string)Get(((IEnumerable)Get(builtin, "navies")).Cast<object>().Single(), "id") == "navy" && Call(real, "Navy", new[] { typeof(string) }, "navy") == null,
              "The built-in book's only navy is \"navy\", which the real book does not have");
        object state = Activator.CreateInstance(dcm.GetType("DynamicCampaignMod.Core.State.CampaignState", true), true);
        Set(state, "Definition", loaded);
        object oldPlayer = Activator.CreateInstance(dcm.GetType("DynamicCampaignMod.Core.State.PlayerCharacter", true), true);
        Set(oldPlayer, "Navy", "navy"); Set(oldPlayer, "Nation", "UK");
        Check((string)Get(Call(player, "NavyOf", new[] { state.GetType(), oldPlayer.GetType() }, state, oldPlayer), "id") == "rn",
              "A saved Career commander with the built-in navy id gets his nation's navy from the real book");
        object oldPerson = Activator.CreateInstance(dcm.GetType("DynamicCampaignMod.Core.State.CommanderPerson", true), true);
        Set(oldPerson, "Navy", "navy");
        var commanders = dcm.GetType("DynamicCampaignMod.Core.Sim.Commanders", true);
        Check(ReferenceEquals(Call(commanders, "Book", new[] { state.GetType() }, state), real) &&
              (string)Get(Call(commanders, "NavyOf", new[] { state.GetType(), oldPerson.GetType() }, state, oldPerson), "id") == "usn",
              "A saved commander with the built-in navy id gets the book's first navy, without an exception");

        // Switched off: the field stays empty and GCO keeps the built-in book.
        Set(book, "Fallback", null);
        Call(hook, "Start", new[] { typeof(Assembly), typeof(bool) }, game, false);
        Check(Get(book, "Fallback") == null && Lines("commander book: switched off") == 2, "WorldCommanderBook=0 leaves CommanderBook.Fallback empty with Dynamic Campaign Mod loaded");
        Check(ReferenceEquals(BookOf(book, gco), builtin) && ReferenceEquals(BookOf(awards, gco), builtinAwards),
              "Switched off, ForCampaign answers GCO with the built-in books as before");
        Check(ReferenceEquals(Get(Call(definition, "Load", new[] { typeof(string) }, gco), "commanders"), builtin), "Switched off, CampaignDefinition.Load reads GCO with the built-in book as before");

        // Another mod's value is never overwritten.
        string foreign = Path.Combine(dir, "another-mod");
        Set(book, "Fallback", foreign);
        string said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, dcm);
        Check((string)Get(book, "Fallback") == foreign && said.StartsWith(native ? "left to Dynamic Campaign Mod " + named : "not set: CommanderBook.Fallback is already " + foreign + ", set by another mod"),
              "A CommanderBook.Fallback set by another mod is left as it is");

        if (!native)
        {
            // DCM's book missing beside the image.
            Set(book, "Fallback", null);
            File.Move(navies, navies + ".away");
            said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, dcm);
            Check(Get(book, "Fallback") == null && said.StartsWith("not set: " + navies + " is missing"), "Without commanders/navies.json beside the image nothing is set");
            File.Move(navies + ".away", navies);

            // DCM's book unreadable: the write is taken back. DCM keeps each
            // folder's book once read, so its cache is emptied for this one case.
            ((IDictionary)Get(book, "Loaded")).Clear();
            string good = File.ReadAllText(navies);
            File.WriteAllText(navies, "{ \"navies\": [ { \"id\": ");
            said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, dcm);
            Check(Get(book, "Fallback") == null && said.StartsWith("not set: Dynamic Campaign Mod could not read its own book in " + root), "An unreadable book is not left as the fallback");
            Check(ReferenceEquals(BookOf(book, gco), builtin), "After an unreadable book GCO still loads with the built-in book");
            File.WriteAllText(navies, good);
        }
        else
        {
            // Standing down never writes, also with the field empty.
            Set(book, "Fallback", null);
            said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, dcm);
            Check(Get(book, "Fallback") == null && said.Contains("nothing set here"), "On an image that sets the field itself nothing is written, also with the field empty");
        }

        // Not Dynamic Campaign Mod at all: nothing is written.
        Set(book, "Fallback", null);
        said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, rt);
        Check(Get(book, "Fallback") == null && said.StartsWith("not set: CommanderBook.Fallback and Builtin are not as captured"), "An image without the members is refused");

        if (!native)
        {
            // Set again, and a second run leaves its own value alone.
            said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, dcm);
            Check((string)Get(book, "Fallback") == root && said.StartsWith("CommanderBook.Fallback set to " + root), "With the book back the field is set");
            said = (string)Call(hook, "Apply", new[] { typeof(Assembly) }, dcm);
            Check((string)Get(book, "Fallback") == root && said.StartsWith("already set to Dynamic Campaign Mod's own folder"), "A second run finds its own value and leaves it");
        }
        else Set(book, "Fallback", root);
        Check(Count(BookOf(book, gco), "navies") == 29, "GCO reads the real book again");
        // The pack's other dynamic campaigns still load once the real book is the fallback.
        foreach (string other in others)
        {
            object def = Call(definition, "Load", new[] { typeof(string) }, other);
            Check(Count(Get(def, "commanders"), "navies") == 29, "With the real book DCM's own Load accepts " + Path.GetFileName(Path.GetDirectoryName(other)));
        }
        Check(others.Length >= 3, "The pack's test campaigns were loaded with the real book");
        Check(Lines("commander book unavailable") == 0, "No branch reported a failure");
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
