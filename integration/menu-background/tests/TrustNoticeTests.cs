using System;
using System.Linq;
using System.Reflection;
using Sest.MenuBackground;

// The Trust notice's rules (TrustNoticeRules in SestMenuBackground.cs), without
// Unity: Keel's trusted list and the game's mod list as files hold them, and
// the two marks the DLL must carry. Arg: the SEST.MenuBackground.dll to test.
// What the line looks like on screen is the PC test's.
static class TrustNoticeTests
{
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static int Main(string[] args)
    {
        const string id = TrustNoticeRules.PackId, sha = "690a0b1de8c8179dc736d1d5978ce64caedaa4e4482bbe282ad326c5f4f1e9d6";
        Func<string[], bool> trusted = lines => TrustNoticeRules.Trusted(lines, id, sha);

        Check(id == "io.github.sest-hobby.mno-loader" && TrustNoticeRules.LoaderWorkshopId == "3857664985"
            && TrustNoticeRules.LoaderFile == "MNO.Preparer.dll", "the pack Keel asks about");
        Check(trusted(new[] { "[Loading]", "## Compat packs Keel runs", "# Default value: ", "TrustedCompatPacks = " + id + "=" + sha }), "Keel's own line, as written on the PC");
        Check(trusted(new[] { "TrustedCompatPacks = other.pack=abc, " + id + " = " + sha.ToUpperInvariant() + " " }), "second of two, spaces and upper case");
        Check(!trusted(new[] { "TrustedCompatPacks = " }), "an empty list (a new player)");
        Check(!trusted(new string[0]) && !trusted(null), "no line, no file");
        Check(!trusted(new[] { "TrustedCompatPacks = " + id + "=" + sha.Replace('6', '7') }), "an older MNO Loader's hash: Keel asks again after an update");
        Check(!trusted(new[] { "TrustedCompatPacks = someone.else=" + sha }), "another pack with the same hash");
        Check(!trusted(new[] { "# TrustedCompatPacks = " + id + "=" + sha, "## TrustedCompatPacks = " + id + "=" + sha }), "a commented line is not trust");
        Check(!trusted(new[] { "DisabledCompatPacks = " + id + "=" + sha, "TrustedCompatPacksOld = " + id + "=" + sha }), "only that key");
        Check(!TrustNoticeRules.Trusted(new[] { "TrustedCompatPacks = " + id + "=" }, id, "") && !TrustNoticeRules.Trusted(new[] { "TrustedCompatPacks = " + id + "=" }, id, null), "no hash is never trust");

        Func<string[], bool> off = lines => TrustNoticeRules.SwitchedOff(lines, "3857664985");
        Check(!off(null) && !off(new string[0]), "no mod list yet: the first start after subscribing");
        Check(!off(new[] { "[LoadOrder]", "NumberOfModFiles=2", "Mod1Directory=3857664985,True,3857664985", "Mod2Directory=3849057685,True,3849057685" }), "ticked");
        Check(!off(new[] { "[LoadOrder]", "NumberOfModFiles=1", "Mod1Directory=3857664985" }), "no flag means ticked, as in the game");
        Check(off(new[] { "[Other]", "x=1", "[LoadOrder]", "NumberOfModFiles=2", "Mod1Directory=3849057685,True,3849057685", " Mod2Directory = 3857664985 , false , 3857664985" }), "unticked: the player plays without it and is not told again");
        Check(!off(new[] { "[LoadOrder]", "NumberOfModFiles=1", "Mod1Directory=3849057685,True,3849057685" }), "not listed is not switched off");
        Check(!off(new[] { "[LoadOrder]", "NumberOfModFiles=1", "Mod1Directory=3857664985,True,3857664985", "Mod2Directory=3857664985,False,3857664985" }), "a leftover row past the count is ignored");
        Check(!off(new[] { "[LoadOrderProfile_Mine]", "NumberOfModFiles=1", "Mod1Directory=3857664985,False,3857664985", "[LoadOrder]", "NumberOfModFiles=1", "Mod1Directory=3857664985,True,3857664985" }), "a saved profile is not the list in use");
        Check(!off(new[] { "[LoadOrder]", "NumberOfModFiles=1", "Mod1Directory=3857664985,True,3857664985", "[LoadOrder]", "NumberOfModFiles=1", "Mod1Directory=3857664985,False,3857664985" }), "the first [LoadOrder] wins");
        Check(!TrustNoticeRules.SwitchedOff(new[] { "[LoadOrder]", "Mod1Directory=MNO-Loader,False" }, "3857664985") && TrustNoticeRules.SwitchedOff(new[] { "[LoadOrder]", "Mod1Directory=MNO-Loader,False" }, "mno-loader"), "by folder name, for a local copy too");

        Check(TrustNoticeRules.Sha256(new byte[0]) == "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", "SHA-256 in Keel's spelling: lower case hex");
        Check(TrustNoticeRules.Title.Contains("MNO Loader") && TrustNoticeRules.Body.Contains("Ctrl+Shift+K") && TrustNoticeRules.Body.Contains("Trust")
            && TrustNoticeRules.Body.Contains("start the game again"), "the line names Keel's report, its key and the restart");

        Assembly dll = typeof(TrustNoticeRules).Assembly;
        Check(dll.GetCustomAttributesData().Any(a => a.AttributeType.Name == "AssemblyMetadataAttribute"
            && (string)a.ConstructorArguments[0].Value == "Keel.BlockingStart" && (string)a.ConstructorArguments[1].Value == "true"), "the DLL asks Keel for the blocking start");
        Console.WriteLine("trust notice: " + checks + " checks passed");
        return 0;
    }
}
