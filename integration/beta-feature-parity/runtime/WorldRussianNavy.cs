using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using AnchorChain;

namespace Sest.RuntimeFixes;

// Russia's commanders from Dynamic Campaign Mod's own Soviet navy (owner,
// 29 Nov 2026: on by default; WorldRussianNavy=0 under [Runtime] turns it
// off).
//
// DCM's commander book (commanders/navies.json in DCM's folder, which
// Global Command Operations and its Northern Flank read through
// WorldCommanderBook or, from DCM 1.0.5, DCM's own fallback) has a navy for
// "Soviet" and none for "Russia". CommanderBook.NavyOfNation("Russia") is
// therefore null, and DCM falls back to the first nation of the side that has
// a navy: on GCO's red side China, so a Russian Career officer, and Russian
// task forces outside a fleet with a navy, got the PLA Navy's names, ranks
// and portraits.
//
// This prefix on CommanderBook.NavyOfNation(string nation) asks for "Soviet"
// in place of "Russia" when no navy in that book lists Russia and one lists
// Soviet. Nothing else changes: no file or book is edited, a book that gains a
// Russian navy is used as it is (the prefix then passes "Russia" through), and
// a Career officer whose save already holds a navy keeps it (1.0.5's
// PlayerCommander.NavyOf reads PlayerCharacter.Navy first). Iran and the
// other nations without a navy get theirs from WorldCommanders (addNavies).
//
// A second prefix, on CampaignState.NationOf(string sideId, string nation),
// does the same for ships (26 Dec 2026). A hull that registers the game's
// Soviet key (Delta IV, Oscar II, the older Akulas, Udaloy, Ropucha) has a
// nation no side of a 2028 campaign lists, and DCM answers with the side's
// first nation: Russia's ballistic missile submarines at Gadzhiyevo sailed as
// Chinese, with Chinese commanders. Asked for "Soviet" on a side that lists
// Russia and not Soviet, it now answers Russia. A campaign with a Soviet side
// is untouched.
//
// Hash-locked to the reviewed DCM images (data/dcm-images.json); BetaApiTests
// pins NavyOfNation and its callers (BetaApiTests.WorldRussianNavy.cs). It
// hooks Bungalow's DCM: permission draft 42 asks for it, and it comes out if
// the author says no.
internal static class WorldRussianNavy
{
    private const string HarmonyId = "io.github.sest-hobby.world-russian-navy";
    private const string BookType = "DynamicCampaignMod.Core.Data.CommanderBook";
    private const string NavyType = "DynamicCampaignMod.Core.Data.NavyDefinition";
    private const string Retained = "Russian commanders keep the navy Dynamic Campaign Mod picks (the side's first navy)";
    private const string StateType = "DynamicCampaignMod.Core.State.CampaignState";
    private const string SideType = "DynamicCampaignMod.Core.Data.SideDefinition";
    private const string DefinitionType = "DynamicCampaignMod.Core.Data.CampaignDefinition";
    private static FieldInfo navies, nations, definition, sideNations;
    private static MethodInfo sideOf;
    private static bool waiting, stopped, told, failed, hooked, shipsFailed;
    private static double nextBind;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // As WorldCommanderBook.Start: now if DCM is loaded, else when its
    // assembly loads, with GameMain.Update every 2 s as the fallback.
    internal static void Start(Assembly native, bool enabled)
    {
        if (!enabled)
        {
            Api.Log("Russian navy: switched off (WorldRussianNavy=0); " + Retained);
            return;
        }
        try
        {
            if (TryBind()) return;
            waiting = true;
            Api.Log("Russian navy: Dynamic Campaign Mod is not loaded; nothing hooked, and it is hooked when the mod loads");
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WorldRussianNavy), nameof(Poll), HarmonyId + ".bootstrap");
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
        var a = DcmAttach.Find(BookType);
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        Api.Log("Russian navy: " + Apply(a));
        Api.Log("Russian ships: " + ApplyShips(a));
        return true;
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true; waiting = false;
        if (first) Api.LogFailure("Russian navy unavailable; " + Retained, ex);
    }

    // Reviewed or fitting image only (DcmAttach.Refusal); the method and both fields are checked before the hook.
    // Returns the one line that says what was done.
    internal static string Apply(Assembly a)
    {
        string image = BetaAssemblyPolicy.OriginalLocation(a), sha = Api.FileSha256Hex(image);
        if (DcmAttach.Refusal(a, "the Russian navy") is string refused)
            return "not hooked: " + refused + "; " + Retained;
        var book = a.GetType(BookType, false);
        var navy = a.GetType(NavyType, false);
        var lookup = book?.GetMethod("NavyOfNation", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
        var list = book?.GetField("navies", BindingFlags.Public | BindingFlags.Instance);
        var names = navy?.GetField("nations", BindingFlags.Public | BindingFlags.Instance);
        if (lookup == null || lookup.ReturnType != navy || list?.FieldType != typeof(List<>).MakeGenericType(navy) || names?.FieldType != typeof(List<string>))
            return "not hooked: CommanderBook.NavyOfNation, CommanderBook.navies and NavyDefinition.nations are not as captured; " + Retained;
        if (hooked)
            return "already hooked on Dynamic Campaign Mod " + DcmImages.Name(sha) + "; left as it is";
        navies = list; nations = names;
        Api.Hooks(lookup, typeof(WorldRussianNavy), nameof(Prefix), null, HarmonyId);
        hooked = true;
        return "CommanderBook.NavyOfNation hooked on Dynamic Campaign Mod " + DcmImages.Name(sha) +
            ": where the book has no navy for Russia and one for Soviet, Russian commanders use the Soviet navy";
    }

    // The ships' half, with its own checks: neither half needs the other.
    internal static string ApplyShips(Assembly a)
    {
        const string retained = "ships that register Soviet keep the nation Dynamic Campaign Mod picks (the side's first)";
        if (DcmAttach.Refusal(a, "the Russian navy") is string refused)
            return "not hooked: " + refused + "; " + retained;
        const BindingFlags open = BindingFlags.Public | BindingFlags.Instance;
        Type state = a.GetType(StateType, false), campaign = a.GetType(DefinitionType, false), side = a.GetType(SideType, false);
        var lookup = state?.GetMethod("NationOf", open, null, new[] { typeof(string), typeof(string) }, null);
        var held = state?.GetField("Definition", open);
        var one = campaign?.GetMethod("Side", open, null, new[] { typeof(string) }, null);
        var listed = side?.GetField("nations", open);
        if (lookup?.ReturnType != typeof(string) || held?.FieldType != campaign || one == null || one.ReturnType != side || listed?.FieldType != typeof(List<string>))
            return "not hooked: CampaignState.NationOf, CampaignState.Definition, CampaignDefinition.Side and SideDefinition.nations are not as captured; " + retained;
        if (definition != null)
            return "already hooked; left as it is";
        sideOf = one; sideNations = listed; definition = held;
        Api.Hooks(lookup, typeof(WorldRussianNavy), nameof(ShipPrefix), null, HarmonyId + ".ships");
        return "CampaignState.NationOf hooked: a ship that registers Soviet is Russia's on a side that lists Russia and not Soviet";
    }

    // Harmony prefix: __0 is NationOf's side id, __1 its nation, passed on by ref.
    internal static void ShipPrefix(object __instance, string __0, ref string __1)
    {
        if (__1 != "Soviet" || shipsFailed) return;
        try
        {
            var campaign = definition.GetValue(__instance);
            var side = campaign == null ? null : sideOf.Invoke(campaign, new object[] { __0 });
            if (side != null && sideNations.GetValue(side) is List<string> listed && !listed.Contains("Soviet") && listed.Contains("Russia")) __1 = "Russia";
        }
        catch (Exception ex)
        {
            shipsFailed = true;
            Api.LogFailure("Russian ships stood down; ships that register Soviet keep the nation Dynamic Campaign Mod picks", ex);
        }
    }

    // Harmony prefix: __0 is NavyOfNation's nation argument, passed on by ref.
    internal static void Prefix(object __instance, ref string __0)
    {
        if (__0 != "Russia" || failed) return;
        try
        {
            if (Asks(__instance, "Russia") || !Asks(__instance, "Soviet")) return;
            __0 = "Soviet";
            if (!told)
            {
                told = true;
                Api.Log("Russian navy: this commander book has no navy for Russia; Russian commanders use its Soviet navy (WorldRussianNavy=0 turns this off)");
            }
        }
        catch (Exception ex)
        {
            failed = true;
            Api.LogFailure("Russian navy stood down; " + Retained, ex);
        }
    }

    // True when a navy in the book lists the nation, as NavyOfNation asks.
    private static bool Asks(object book, string nation)
    {
        if (book == null || !(navies.GetValue(book) is System.Collections.IEnumerable all)) return false;
        foreach (object navy in all)
            if (navy != null && nations.GetValue(navy) is List<string> listed && listed.Contains(nation)) return true;
        return false;
    }
}
