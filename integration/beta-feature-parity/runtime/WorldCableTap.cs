using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using AnchorChain;

namespace Sest.RuntimeFixes;

// The right cable for Dynamic Campaign Mod's cable-tap order in a campaign
// the player may start on either side (Global Command Operations; owner,
// 16 Dec 2026: "maybe recon mission or just progress unlocks clearer picture
// after intel from sat etc").
//
// DCM's Admiralty offers its cable-tap recon order only when the campaign
// names a cable (CampaignDefinition.cableTap: name, sea, story, lat, lon),
// and reads that one field wherever the order appears: the offer
// (OfferCableTap), a planned operation (PlannedTap), its title, briefing and
// Admiralty card. One cable fits one side; GCO's campaign.json names the cable
// a Blue player taps. A campaign folder that also holds sest-cable-taps.json
// beside campaign.json (CableTapSidecar.cs) gives a cable for each side the
// player may take. Each time DCM builds its Admiralty for a campaign state
// (Admiralty(CampaignState, ...), once per started or loaded campaign, the
// state already holding the player's side), a postfix puts the player's
// side's cable into that state's own definition, or takes the order away
// when the file names no cable for that side. DCM's own code then runs as
// written: offer, order, briefing and seven days of "Cable tap" reports.
//
// The definition is the one DCM loaded for this start or load (the campaign
// menu loads a fresh one each time), so nothing is kept across campaigns and
// no file or save is written. Campaigns without the file are never touched.
// Hash-locked to the reviewed DCM images (data/dcm-images.json); every member
// is checked before the postfix is installed; on any fault the campaign keeps
// its campaign.json cable, with one log line.
internal static class WorldCableTap
{
    private const string HarmonyId = "io.github.sest-hobby.world-cable-tap";
    private const string MarkerType = "DynamicCampaignMod.Core.Sim.Admiralty";
    private const string Retained = "campaigns keep the cable their campaign.json names";
    private static readonly object gate = new object();
    private static readonly Dictionary<string, Dictionary<string, CableTapSpec>> files = new Dictionary<string, Dictionary<string, CableTapSpec>>(StringComparer.Ordinal);
    private static readonly HashSet<string> logged = new HashSet<string>(StringComparer.Ordinal);
    private static ConstructorInfo admiraltyNew, tapNew;
    private static FieldInfo stateField, playerSide, definitionField, cableTap, filePath, campaignId;
    private static FieldInfo tapName, tapSea, tapStory, tapLat, tapLon;
    private static bool waiting, stopped, bound, installed;
    private static double nextBind;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // As WorldCommanderBook.Start: now if DCM is loaded, else when its
    // assembly loads, with GameMain.Update every 2 s as the fallback.
    internal static void Start(Assembly native, bool enabled)
    {
        if (!enabled)
        {
            Api.Log("cable tap: switched off (WorldCableTap=0); " + Retained);
            return;
        }
        try
        {
            if (TryBind()) return;
            waiting = true;
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WorldCableTap), nameof(Poll), HarmonyId + ".bootstrap");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (waiting && args.LoadedAssembly.GetType(MarkerType, false) != null) { nextBind = 0; Poll(); }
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
        var a = DcmAttach.Find(MarkerType);
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        if (Bind(a)) Install();
        return true;
    }

    private static void Stop(Exception ex)
    {
        bool first;
        lock (gate) { first = !stopped; stopped = true; waiting = false; }
        if (first) Api.LogFailure("cable tap unavailable; " + Retained, ex);
    }

    private static void Member(string name, bool ok)
    {
        if (!ok) throw new MissingMemberException("captured " + name);
    }

    private static FieldInfo F(Type t, string name, Type expected)
    {
        var f = t.GetField(name, Api.All);
        Member(t.Name + "." + name + " : " + expected.Name, f != null && !f.IsStatic && !f.IsLiteral && f.FieldType == expected);
        return f;
    }

    // Reviewed or fitting image only (DcmAttach.Refusal), all members checked; false (one log line) on any mismatch.
    internal static bool Bind(Assembly a)
    {
        try
        {
            if (DcmAttach.Refusal(a, "the cable tap") is string refused)
            {
                Api.Log("cable tap not installed: " + refused + "; " + Retained);
                return false;
            }
            var admiralty = Api.Type(a, MarkerType);
            var state = Api.Type(a, "DynamicCampaignMod.Core.State.CampaignState");
            var definition = Api.Type(a, "DynamicCampaignMod.Core.Data.CampaignDefinition");
            var tap = Api.Type(a, "DynamicCampaignMod.Core.Data.CableTapDefinition");
            var built = admiralty.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Member("one Admiralty(CampaignState, ...) constructor", built.Length == 1 && built[0].GetParameters().Length >= 1 && built[0].GetParameters()[0].ParameterType == state);
            admiraltyNew = built[0];
            stateField = F(admiralty, "_state", state);
            playerSide = F(state, "PlayerSideId", typeof(string));
            definitionField = F(state, "Definition", definition);
            cableTap = F(definition, "cableTap", tap);
            filePath = F(definition, "FilePath", typeof(string));
            campaignId = F(definition, "id", typeof(string));
            tapName = F(tap, "name", typeof(string)); tapSea = F(tap, "sea", typeof(string)); tapStory = F(tap, "story", typeof(string));
            tapLat = F(tap, "lat", typeof(double)); tapLon = F(tap, "lon", typeof(double));
            tapNew = tap.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            Member("CableTapDefinition()", tapNew != null);
            // The order DCM builds from the field: OfferCableTap(string) and
            // CableTapOrder(CableTapDefinition) as reviewed.
            Member("Admiralty.OfferCableTap(string)", admiralty.GetMethod("OfferCableTap", Api.All, null, new[] { typeof(string) }, null) != null);
            Member("Admiralty.CableTapOrder(CableTapDefinition)", admiralty.GetMethod("CableTapOrder", Api.All, null, new[] { tap }, null) != null);
            bound = true;
            return true;
        }
        catch (Exception ex)
        {
            bound = false;
            Stop(ex);
            return false;
        }
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        try
        {
            Api.Postfix(admiraltyNew, typeof(WorldCableTap), nameof(AfterNew), HarmonyId);
            installed = true;
            Api.Log("cable tap installed: campaigns with " + CableTapSidecar.FileName + " beside campaign.json offer the player's side its enemy's cable; other campaigns unchanged");
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Postfix on Admiralty(CampaignState state, ...).
    internal static void AfterNew(object __instance)
    {
        if (stopped || !installed || __instance == null) return;
        try { Apply(stateField.GetValue(__instance)); }
        catch (Exception ex) { Stop(ex); }
    }

    // Puts the player's side's cable into the state's definition. Returns what
    // was done, for the log and the tests; null when the campaign has no file.
    internal static string Apply(object state)
    {
        object definition = state == null ? null : definitionField.GetValue(state);
        string path = definition == null ? null : filePath.GetValue(definition) as string;
        if (string.IsNullOrEmpty(path)) return null;
        string file = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? "", CableTapSidecar.FileName);
        if (!File.Exists(file)) return null;
        string id = campaignId.GetValue(definition) as string;
        string key = file + "|" + File.GetLastWriteTimeUtc(file).Ticks + "|" + id;
        Dictionary<string, CableTapSpec> taps;
        bool known;
        lock (gate) known = files.TryGetValue(key, out taps);
        if (!known)
        {
            string error = null;
            try { taps = CableTapSidecar.Parse(File.ReadAllText(file), GcoCampaigns.IsLineup(id) ? GcoCampaigns.World : id, out error); }
            catch (Exception ex) { taps = null; error = ex.GetType().Name + ": " + ex.Message; }
            lock (gate) files[key] = taps;
            if (taps == null)
            {
                Once(key, "cable tap: " + file + " not used (" + error + "); " + Retained);
                return "not used: " + error;
            }
        }
        if (taps == null) return "not used";
        string side = playerSide.GetValue(state) as string ?? "";
        string done;
        // With the player's own Red and Blue a cable is only the enemy's while
        // the nation at its ends is.
        string cable = GcoCampaigns.IsLineup(id) ? WorldSidesRules.CableSide(side, WorldSideChoice.SideOf(definition)) : side;
        if (cable != null && taps.TryGetValue(cable, out var spec))
        {
            object made = tapNew.Invoke(null);
            tapName.SetValue(made, spec.Name); tapSea.SetValue(made, spec.Sea); tapStory.SetValue(made, spec.Story);
            tapLat.SetValue(made, spec.Lat); tapLon.SetValue(made, spec.Lon);
            cableTap.SetValue(definition, made);
            done = "a " + side + " player is offered the " + spec.Name + " cable (" + spec.Sea + ")";
        }
        else
        {
            cableTap.SetValue(definition, null);
            done = "no cable for a " + side + " player: the cable-tap order is not offered";
        }
        Once(key + "|" + side, "cable tap: " + id + ": " + done);
        return done;
    }

    private static void Once(string key, string line)
    {
        bool first;
        lock (gate) first = logged.Add(key);
        if (first) Api.Log(line);
    }
}
