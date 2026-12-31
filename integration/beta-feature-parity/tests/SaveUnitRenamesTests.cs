using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
// Usage: SaveUnitRenamesTests [a save file that names usn_mh-60r_p2]
static class SaveUnitRenamesTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }

    const string Piece = "{\"Wing\":{\"Aircraft\":{\"usn_e-2d\":2,\"usn_mh-60r_p2\":7,\"usn_mh-60s\":4}},\"Airframes\":[{\"Id\":1494,\"UnitIni\":\"usn_mh-60r_p2\"}]," +
        "\"Files\":[\"usn_mh-60r|US\",\"usn_mh-60r_p2|US\",\"x|usn_mh-60r_p2|US\"],\"Other\":\"usn_mh-60r_p2_late\",\"Also\":\"my_usn_mh-60r_p2\"}";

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
