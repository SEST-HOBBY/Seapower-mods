using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// Saves of Dynamic Campaign Mod from before a mod renamed a unit
// (runtime/SaveUnitRenameRules.cs), on a piece of the owner's autosave of 30 Dec
// 2026 that DCM refused the day after ("this game has no usn_mh-60r_p2").
// 1. Every form the old name has in a save is replaced: a member's name, a
//    value, and the name before |nation. A longer name that begins alike, and
//    the rest of the save, are left alone.
// 2. Nothing changes while the game still has the old unit, or has not got the
//    new one, or when the save has no old name: the same text comes back.
// 3. A unit renamed twice goes to today's name from either old one.
// 4. Pairs written in sest_runtime.ini are read; what is no pair is left out.
// 5. The guard for a rename nobody has listed: a campaign's or a save's unit
//    the game no longer has goes to the one new unit of the same name with
//    another last part, else to the plain type; what the text names already
//    is no new name; with many units missing nothing is replaced.
// 6. With Dynamic Campaign Mod's own code: the hooks bind its save reader and
//    its campaign reader, and GCO's campaign.json with a helicopter under a
//    name the game does not have is read by DCM with the name it has.
// Usage: SaveUnitRenamesTests [a save file that names usn_mh-60r_p2]
//        SaveUnitRenamesTests --dcm <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class SaveUnitRenamesTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }

    const string Piece = "{\"Wing\":{\"Aircraft\":{\"usn_e-2d\":2,\"usn_mh-60r_p2\":7,\"usn_mh-60s\":4}},\"Airframes\":[{\"Id\":1494,\"UnitIni\":\"usn_mh-60r_p2\"}]," +
        "\"Files\":[\"usn_mh-60r|US\",\"usn_mh-60r_p2|US\",\"x|usn_mh-60r_p2|US\"],\"Other\":\"usn_mh-60r_p2_late\",\"Also\":\"my_usn_mh-60r_p2\"}";

    static List<KeyValuePair<string, string>> Derived(string text, string member, HashSet<string> units) =>
        SaveUnitRenameRules.Derive(SaveUnitRenameRules.Named(text, member), units.Contains, units, u => SaveUnitRenameRules.Mentions(text, u), u => !u.Contains("_ddg_") && !u.Contains("_ship_"));

    // A career's Burke with a battle flag fit gets the plain fit of the same name.
    static void Fits()
    {
        var done = new List<string>();
        string save = "{\"Loadout\":\"\u2265119_MSTBF\",\"Next\":{\"Loadout\": \"\u2265051sR_AABF\"},\"Escaped\":\"\\u2265125_ASWBF\"," +
            "\"Cruiser\":\"AABF\",\"Plain\":\"\u2265119_MST\",\"Name\":\"my \u2265119_MSTBF\"}";
        Check(SaveUnitRenameRules.PlainFits(save, done) == "{\"Loadout\":\"\u2265119_MST\",\"Next\":{\"Loadout\": \"\u2265051sR_AA\"},\"Escaped\":\"\\u2265125_ASW\"," +
            "\"Cruiser\":\"AABF\",\"Plain\":\"\u2265119_MST\",\"Name\":\"my \u2265119_MSTBF\"}", "battle flag fits: " + SaveUnitRenameRules.PlainFits(save, null));
        Check(done.Count == 1 && done[0].Contains("3 places"), "battle flag fits in the log: " + string.Join("; ", done));
        done.Clear();
        Check(ReferenceEquals(SaveUnitRenameRules.PlainFits(Piece, done), Piece) && done.Count == 0, "a save without them is the same text");
    }

    static void Guard()
    {
        // The week of December 2026 as it would have gone with the guard: the campaign names the
        // SH-60B of the day before, the mod has only the new one.
        const string campaign = "{\"catalogue\":[{\"unit\":\"usn_sh-60b_y2k\",\"side\":\"blue\"},{\"unit\" : \"usn_mh-60r_p2\"},{\"unit\":\"usn_mh-60s\"},{\"unit\":\"usn_ddg_burke\"}]," +
            "\"airWings\":{\"usn_ddg_burke\":{\"usn_sh-60b_y2k\":1,\"usn_mh-60r_p2\":1}}}";
        var game = new HashSet<string> { "usn_sh-60b", "usn_sh-60b_musn", "usn_mh-60r_musn", "usn_mh-60s", "usn_ddg_burke", "usn_ddg_burke_iii", "usn_ddg_burke_iia" };
        var named = SaveUnitRenameRules.Named(campaign, "unit");
        Check(named.Count == 4 && named[1] == "usn_mh-60r_p2", "the campaign's units are read: " + string.Join(",", named));
        var pairs = Derived(campaign, "unit", game);
        Check(pairs.Count == 2 && pairs[0].Key == "usn_sh-60b_y2k" && pairs[0].Value == "usn_sh-60b_musn" && pairs[1].Key == "usn_mh-60r_p2" && pairs[1].Value == "usn_mh-60r_musn",
            "both helicopters are found under their new names: " + string.Join(", ", pairs.Select(p => p.Key + ">" + p.Value)));
        var done = new List<string>();
        string read = SaveUnitRenameRules.Apply(campaign, pairs, game.Contains, done);
        Check(!read.Contains("_y2k") && !read.Contains("_p2") && read.Contains("\"usn_sh-60b_musn\":1,\"usn_mh-60r_musn\":1") && done.Count == 2, "the air wing follows: " + read);
        Check(Derived(read, "unit", game).Count == 0, "a campaign the game has every unit of is left alone");

        // Two new names to choose from: the plain type, where the game has it; else nothing.
        game.Add("usn_sh-60b_block2");
        pairs = Derived(campaign, "unit", game);
        Check(pairs.Count == 2 && pairs[0].Value == "usn_sh-60b" && pairs[1].Value == "usn_mh-60r_musn", "two candidates: the plain type: " + string.Join(", ", pairs.Select(p => p.Key + ">" + p.Value)));
        game.Remove("usn_sh-60b");
        pairs = Derived(campaign, "unit", game);
        Check(pairs.Count == 1 && pairs[0].Key == "usn_mh-60r_p2", "two candidates and no plain type: the name stays, DCM says what is missing");

        // A name the text has already is not a new name: the Burke's sisters are in the campaign.
        const string ships = "{\"catalogue\":[{\"unit\":\"usn_ddg_burke_ii\"},{\"unit\":\"usn_ddg_burke_iii\"},{\"unit\":\"usn_ddg_burke_iia\"},{\"unit\":\"usn_f-35c\"},{\"unit\":\"rnn_ddg_zeven\"}]}";
        game = new HashSet<string> { "usn_ddg_burke", "usn_ddg_burke_iii", "usn_ddg_burke_iia", "usn_f-35b", "usn_f-35c_blk4", "rnn_ddg_tromp", "rnn_ddg_zeven_2024", "rnn_ddg_zeven_2024_late" };
        pairs = Derived(ships, "unit", game);
        Check(pairs.Count == 3 && pairs[0].Key == "usn_ddg_burke_ii" && pairs[0].Value == "usn_ddg_burke", "her sisters are in the campaign already, so the plain class: " + pairs[0].Value);
        Check(pairs[1].Key == "usn_f-35c" && pairs[1].Value == "usn_f-35c_blk4", "a type that got a last part: " + pairs[1].Value);
        Check(pairs[2].Key == "rnn_ddg_zeven" && pairs[2].Value == "rnn_ddg_zeven_2024", "a ship with one more part to her name: " + pairs[2].Value);
        game.Remove("rnn_ddg_zeven_2024");
        Check(Derived(ships, "unit", game).All(p => p.Key != "rnn_ddg_zeven"), "a ship is never another class of her navy (the Tromp is new to the campaign too)");

        // A mod that is off is no rename.
        string many = "[" + string.Join(",", Enumerable.Range(0, 40).Select(i => "{\"unit\":\"xx_ship_" + i + "_a\"}")) + "]";
        game = new HashSet<string>(Enumerable.Range(0, 40).Select(i => "xx_ship_" + i + "_b"));
        Check(SaveUnitRenameRules.Most(40) == 3 && SaveUnitRenameRules.Most(1854) == 9 && Derived(many, "unit", game).Count == 0, "forty units missing: a mod is off, nothing is replaced");
        game = new HashSet<string>(Enumerable.Range(0, 40).Select(i => "xx_ship_" + i + (i < 3 ? "_a_b" : "_a")));
        Check(Derived(many, "unit", game).Count == 3, "three missing of forty are followed");

        // A save names its units after UnitIni.
        const string save = "{\"Airframes\":[{\"Id\":1,\"UnitIni\":\"usn_mh-60r_p9\"},{\"Id\":2,\"UnitIni\": \"usn_mh-60s\"}],\"Wing\":{\"usn_mh-60r_p9\":2}}";
        game = new HashSet<string> { "usn_mh-60r_musn", "usn_mh-60s" };
        pairs = Derived(save, "UnitIni", game);
        Check(pairs.Count == 1 && pairs[0].Value == "usn_mh-60r_musn" && SaveUnitRenameRules.Named(save, "unit").Count == 0, "a save's units");
        Check(SaveUnitRenameRules.Mentions(save, "usn_mh-60s") && !SaveUnitRenameRules.Mentions(save, "usn_mh-60r") && !SaveUnitRenameRules.Mentions(save, "mh-60s"), "a name is mentioned only as a whole name");
    }

    // The game as the test knows it: what DCM's UnitCatalog would answer in the game.
    static Dictionary<string, ValueTuple<string, object>> gameUnits;
    static List<string> UnknownHere(IEnumerable<string> units) => units.Where(u => !string.IsNullOrEmpty(u) && !gameUnits.ContainsKey(u)).Distinct().ToList();

    static void WithDcm(string[] args)
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        string refs = Path.GetFullPath(args[1]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Assembly rt = Assembly.LoadFrom(Path.GetFullPath(args[2])), dcm = Assembly.LoadFrom(Path.GetFullPath(args[3]));
        Type hook = rt.GetType("Sest.RuntimeFixes.SaveUnitRenames", true);
        try { hook.GetMethod("Install", All).Invoke(null, new object[] { dcm }); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
        Check(!(bool)hook.GetField("stopped", All).GetValue(null) && (bool)hook.GetField("guard", All).GetValue(null), "the hooks bind this Dynamic Campaign Mod, the guard with them");
        var kept = (FieldInfo)hook.GetField("units", All).GetValue(null);
        Check(kept != null && kept.IsStatic && typeof(System.Collections.IDictionary).IsAssignableFrom(kept.FieldType) && kept.FieldType.GetGenericArguments()[0] == typeof(string)
            && kept.FieldType.GetGenericArguments()[1].GetField("Item1")?.FieldType == typeof(string), "DCM keeps its units by name with their folder");

        // From here the game is the test's: every unit GCO names, the helicopter under its name of today.
        string path = Path.GetFullPath(args[4]), text = File.ReadAllText(path);
        const string today = "usn_mh-60r_musn", gone = "usn_mh-60r_p7";
        var named = SaveUnitRenameRules.Named(text, "unit");
        Check(named.Count > 1500 && named.Contains(today) && !text.Contains(gone), "GCO names " + named.Count + " units, the MH-60R among them");
        gameUnits = named.ToDictionary(n => n, n => new ValueTuple<string, object>(n.Contains("mh-60") ? "aircraft" : "vessels", null));
        hook.GetField("unknown", All).SetValue(null, typeof(SaveUnitRenamesTests).GetMethod(nameof(UnknownHere), All));
        hook.GetField("units", All).SetValue(null, typeof(SaveUnitRenamesTests).GetField(nameof(gameUnits), All));

        Type definition = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        MethodInfo fromText = definition.GetMethod("FromText", All);
        Func<string, List<string>> units = json =>
        {
            object read;
            try { read = fromText.Invoke(null, new object[] { json, path, null, null }); }
            catch (TargetInvocationException ex) { throw ex.InnerException; }
            return ((System.Collections.IEnumerable)definition.GetField("catalogue", All).GetValue(read)).Cast<object>().Select(c => (string)c.GetType().GetField("unit", All).GetValue(c)).ToList();
        };
        var asShipped = units(text);
        Check(asShipped.Contains(today) && ((System.Collections.IDictionary)hook.GetField("found", All).GetValue(null)).Count == 0, "GCO as shipped is read as it is");
        string old = System.Text.RegularExpressions.Regex.Replace(text, "(?<![A-Za-z0-9_-])" + today + "(?![A-Za-z0-9_-])", gone);
        Check(old != text && SaveUnitRenameRules.Named(old, "unit").Contains(gone), "the campaign of the day before the rename");
        var read2 = units(old);
        Check(read2.SequenceEqual(asShipped), "DCM reads the campaign with the helicopter's name of today");
        var found = (System.Collections.IDictionary)hook.GetField("found", All).GetValue(null);
        Check(found.Count == 1 && (string)found[gone] == today, "the guard remembers what it found");

        // A save of that campaign, and one from before a listed rename.
        object[] save = { "{\"Airframes\":[{\"UnitIni\":\"" + gone + "\"},{\"UnitIni\":\"usn_mh-60r_p2\"}]}" };
        hook.GetMethod("BeforeRead", All).Invoke(null, save);
        Check((string)save[0] == "{\"Airframes\":[{\"UnitIni\":\"" + today + "\"},{\"UnitIni\":\"" + today + "\"}]}", "saves follow: " + save[0]);

        // Switched off, only the list is followed.
        hook.GetField("guard", All).SetValue(null, false);
        found.Clear();
        Check(units(old).Contains(gone), "UnitRenameGuard=0: the campaign is read as written");
        hook.GetField("guard", All).SetValue(null, true);
        Check(!(bool)hook.GetField("stopped", All).GetValue(null), "nothing stopped the hooks");
    }

    static int Main(string[] args)
    {
        var game = new HashSet<string> { "usn_mh-60r_musn", "usn_sh-60b_musn", "usn_mh-60s" };
        var done = new List<string>();
        string read = SaveUnitRenameRules.Apply(Piece, SaveUnitRenameRules.Known, game.Contains, done);
        Check(read == Piece.Replace("\"usn_mh-60r_p2\"", "\"usn_mh-60r_musn\"").Replace("\"usn_mh-60r_p2|", "\"usn_mh-60r_musn|").Replace("|usn_mh-60r_p2|", "|usn_mh-60r_musn|"), "the old name is replaced where it is a whole name: " + read);
        Check(read.Contains("\"usn_mh-60r_p2_late\"") && read.Contains("\"my_usn_mh-60r_p2\"") && read.Contains("\"usn_mh-60r|US\""), "names that only begin or end alike stay");
        Check(done.Count == 1 && done[0] == "usn_mh-60r_p2 is now usn_mh-60r_musn (4 places)", "one line says what was replaced: " + string.Join("; ", done));

        done.Clear();
        Check(ReferenceEquals(SaveUnitRenameRules.Apply(Piece, SaveUnitRenameRules.Known, u => true, done), Piece) && done.Count == 0, "a game that still has the old unit reads the save as it is");
        Check(ReferenceEquals(SaveUnitRenameRules.Apply(Piece, SaveUnitRenameRules.Known, u => false, done), Piece) && done.Count == 0, "a game without the new unit reads the save as it is");
        Check(ReferenceEquals(SaveUnitRenameRules.Apply(read, SaveUnitRenameRules.Known, game.Contains, done), read) && done.Count == 0, "a save with the new names is not touched");
        Check(SaveUnitRenameRules.Apply(null, SaveUnitRenameRules.Known, game.Contains, done) == null && SaveUnitRenameRules.Apply("", SaveUnitRenameRules.Known, game.Contains, done) == "", "no save, no fault");

        string twice = SaveUnitRenameRules.Apply("[\"usn_sh-60b_late\",\"usn_sh-60b_y2k\"]", SaveUnitRenameRules.Known, game.Contains, done);
        Check(twice == "[\"usn_sh-60b_musn\",\"usn_sh-60b_musn\"]" && done.Count == 2, "both earlier names of the SH-60B: " + twice);
        Check(SaveUnitRenameRules.Known.All(r => SaveUnitRenameRules.Known.All(o => o.Key != r.Value)), "every old name goes straight to a name that is no old name");

        var pairs = SaveUnitRenameRules.Parse(" a_1>b-2 , c>d;e>e,f,>g,h>,i>j>k,\"x\">y ");
        Check(pairs.Count == 2 && pairs[0].Key == "a_1" && pairs[0].Value == "b-2" && pairs[1].Key == "c" && pairs[1].Value == "d", "pairs of the ini: " + pairs.Count);
        Check(SaveUnitRenameRules.Parse("1").Count == 0 && SaveUnitRenameRules.Parse(null).Count == 0, "the plain switch adds no pair");

        Guard();
        Fits();

        if (args.Length > 0 && args[0] == "--dcm") { WithDcm(args); args = new string[0]; }

        if (args.Length > 0)
        {
            string save = File.ReadAllText(args[0]);
            done.Clear();
            string now = SaveUnitRenameRules.Apply(save, SaveUnitRenameRules.Known, game.Contains, done);
            Check(save.Contains("usn_mh-60r_p2") && !now.Contains("usn_mh-60r_p2") && done.Count == 1, "the real save has no old name left: " + string.Join("; ", done));
            Check(now.Length == save.Length + 2 * (now.Split(new[] { "usn_mh-60r_musn" }, StringSplitOptions.None).Length - 1), "nothing else in it changed");
            Console.WriteLine(args[0] + ": " + done[0]);
        }
        Console.WriteLine("save unit renames: " + checks + " checks passed");
        return 0;
    }
}
