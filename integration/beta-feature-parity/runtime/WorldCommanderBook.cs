using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using AnchorChain;

namespace Sest.RuntimeFixes;

// Dynamic Campaign Mod's own navies, traits, portraits and awards for a
// campaign that another mod ships (owner, 29 Nov 2026: GCO's Career page
// said "This navy has no portraits yet" and showed no strengths or flaws).
// DCM reads <mod>/commanders/navies.json three folders above the
// campaign.json; when the campaign's own mod has none it tries the public
// static string CommanderBook.Fallback, and with that empty it uses
// CommanderBook.Builtin: one generic navy, no traits, no portraits.
// AwardBook reads <mod>/career/awards.json through the same field.
//
// DCM 1.0.4 never assigns Fallback. On that image this sets it, once, to
// DCM's own folder (the folder of the loaded DCM image), so those campaigns
// read DCM's files where they are; nothing of DCM's is copied, shipped or
// patched. DCM 1.0.5 sets the field itself (GameFiles.UseModFolderFallback,
// called when the menu is up and again before the campaign menu loads any
// campaign), so on an image that stores the field itself this stands down
// and says so: the author's own code does the job.
//
// The field is global: every dynamic campaign without its own commanders
// folder gets DCM's book, which is what DCM's field means. With a real book
// DCM also checks each fleet's "navy" and "sectorNavies" ids against it and
// refuses a campaign that names an unknown one, so
// tools/tests/test_world_commander_book.py pins the pack's own campaigns.
//
// CampaignDefinition.Load asks the book each time the campaign menu lists
// a campaign and again when one is started (CampaignMenuPatch.Start loads the
// definition afresh), and a save is attached to that fresh definition, so no
// definition built earlier with Builtin is kept. Nothing is set when the
// image is not a reviewed one (data/dcm-images.json), when the field is not
// as captured, when another mod has already set it, or when DCM's book is
// missing or unreadable.
internal static class WorldCommanderBook
{
    private const string HarmonyId = "io.github.sest-hobby.world-commander-book";
    private const string BookType = "DynamicCampaignMod.Core.Data.CommanderBook";
    private const string FilesType = "DynamicCampaignMod.Game.Session.GameFiles";
    private const string Retained = "campaigns without their own commanders folder keep Dynamic Campaign Mod's built-in book";
    private static bool waiting, stopped;
    private static double nextBind;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // As WorldSideChoice.Start: now if DCM is loaded, else when its assembly
    // loads (before any of its code has run), with GameMain.Update every 2 s
    // as the fallback.
    internal static void Start(Assembly native, bool enabled)
    {
        if (!enabled)
        {
            Api.Log("commander book: switched off (WorldCommanderBook=0); " + Retained);
            return;
        }
        try
        {
            if (TryBind()) return;
            waiting = true;
            Api.Log("commander book: Dynamic Campaign Mod is not loaded; nothing set, and it is set when the mod loads");
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WorldCommanderBook), nameof(Poll), HarmonyId + ".bootstrap");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (waiting && args.LoadedAssembly.GetType(BookType, false) != null) { nextBind = 0; Poll(); }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Poll()
    {
        if (!waiting || stopped || Now < nextBind) return;
        nextBind = Now + 2;
        try { TryBind(); }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool TryBind()
    {
        var a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetType(BookType, false) != null);
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        Api.Log("commander book: " + Apply(a));
        return true;
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true; waiting = false;
        if (first) Api.LogFailure("commander book unavailable; " + Retained, ex);
    }

    // Hash-locked; the field and both lookups are checked before the write,
    // and the write is taken back when DCM cannot read its own book through
    // it. Returns the one line that says what was done.
    internal static string Apply(Assembly a)
    {
        string image = BetaAssemblyPolicy.OriginalLocation(a), sha;
        using (var hash = SHA256.Create())
        using (var stream = File.OpenRead(image))
            sha = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        if (DcmImages.Refusal(sha, "the commander book") is string refused)
            return "not set: " + refused + "; " + Retained;
        var book = a.GetType(BookType, false);
        var awards = a.GetType("DynamicCampaignMod.Core.Data.AwardBook", false);
        var fallback = book?.GetField("Fallback", BindingFlags.Public | BindingFlags.Static);
        var builtin = book?.GetField("Builtin", BindingFlags.Public | BindingFlags.Static);
        if (fallback == null || fallback.FieldType != typeof(string) || fallback.IsInitOnly || fallback.IsLiteral || builtin?.FieldType != book)
            return "not set: CommanderBook.Fallback and Builtin are not as captured; " + Retained;
        var own = a.GetType(FilesType, false)?.GetMethod("UseModFolderFallback", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
        if (own != null && Stores(own, fallback))
            return "left to Dynamic Campaign Mod " + DcmImages.Name(sha) + ", which sets CommanderBook.Fallback to its own folder itself (GameFiles.UseModFolderFallback); nothing set here";
        var commanders = Lookup(book);
        var medals = Lookup(awards);
        if (commanders?.ReturnType != book || medals?.ReturnType != awards)
            return "not set: the CommanderBook and AwardBook lookups by campaign file are not as captured; " + Retained;
        string root = Path.GetDirectoryName(Path.GetFullPath(image));
        string now = fallback.GetValue(null) as string;
        if (!string.IsNullOrEmpty(now))
            return SameFolder(now, root) ? "already set to Dynamic Campaign Mod's own folder " + now + "; left as it is" :
                "not set: CommanderBook.Fallback is already " + now + ", set by another mod; left as it is";
        string navies = Path.Combine(root, "commanders", "navies.json");
        if (!File.Exists(navies))
            return "not set: " + navies + " is missing beside the Dynamic Campaign Mod image; " + Retained;
        fallback.SetValue(null, root);
        try
        {
            // DCM's own lookups with no campaign file: only the fallback is tried.
            object read = commanders.Invoke(null, new object[] { null });
            if (read == null || ReferenceEquals(read, builtin.GetValue(null))) throw new InvalidDataException("Dynamic Campaign Mod did not read " + navies);
            medals.Invoke(null, new object[] { null });
        }
        catch (Exception ex)
        {
            fallback.SetValue(null, null);
            while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
            return "not set: Dynamic Campaign Mod could not read its own book in " + root + " (" + ex.GetType().Name + ": " + ex.Message + "); " + Retained;
        }
        return "CommanderBook.Fallback set to " + root + "; campaigns without their own commanders folder (Global Command Operations) use Dynamic Campaign Mod's navies, traits, portraits and awards";
    }

    // The book of one campaign file, before any wording is applied: 1.0.4's
    // ForCampaign(string), from 1.0.5 ModBook(string).
    private static MethodInfo Lookup(Type type) =>
        type?.GetMethod("ForCampaign", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null) ??
        type?.GetMethod("ModBook", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(string) }, null);

    // True when the method's body stores the field (stsfld, 0x80 and a field token).
    internal static bool Stores(MethodInfo method, FieldInfo field)
    {
        byte[] il = method.GetMethodBody()?.GetILAsByteArray() ?? new byte[0];
        for (int i = 0; i + 4 < il.Length; i++)
        {
            if (il[i] != 0x80) continue;
            try
            {
                var f = method.Module.ResolveField(BitConverter.ToInt32(il, i + 1));
                if (f != null && f.MetadataToken == field.MetadataToken && f.Module == field.Module) return true;
            }
            catch { }
        }
        return false;
    }

    private static bool SameFolder(string a, string b)
    {
        try { return string.Equals(Path.GetFullPath(a).TrimEnd('/', '\\'), Path.GetFullPath(b).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }
}
