using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using AnchorChain;

namespace Sest.RuntimeFixes;

// Optional integration with the inspected author DCM image. No DCM type is
// present in this assembly's signatures; disabling DCM keeps normal F11 costs.
internal static class WorldOperations
{
    private static readonly Dictionary<string, FieldInfo> fields = new Dictionary<string, FieldInfo>();
    private static Type session, battle;
    private static MethodInfo campaignTick;
    private static bool tickAttached;
    private static int lastFrame = int.MinValue;
    private static WorldServiceLedger ledger;
    private static bool stopped, shown, wasStrategic, mergeReported;
    private static double nextBind, nextSample, nextView, nextMerge;
    private static CampaignCosts.CostView report;
    private static object state, definition, currentPlan;
    private static string scope = "", campaignName = "", side = "";
    // The evidence last merged, and the view last built: a view is rebuilt
    // only when the data its tab shows has changed (RU-5).
    private static string serviceSignature, viewSignature;
    // One price catalogue per world-map visit. The UI cache is mission-scoped
    // and returns nothing on the map, where each build took up to ~300 ms.
    private static CombatPrices mapPrices;
    private static readonly Dictionary<int, Tuple<long, string>> positions = new Dictionary<int, Tuple<long, string>>();
    // Manual reports in the loaded save. They also link Combat Costs when the
    // profile service record is read-only or could not be written.
    private static readonly List<WorldServiceLedger.Entry> liveReports = new List<WorldServiceLedger.Entry>();
    // Admiralty results as Dynamic Campaign Mod files them (a postfix on
    // Admiralty.Queue, the only place a result is added). Kept by reference and
    // evaluated at the next service sample: Admiralty.OnCaptured resets an
    // unaccepted order's Issued after Queue returns. The unread-paper scan
    // stays as the fallback, so a result read within one sample still counts.
    internal sealed class Filed
    {
        internal object Outcome;
        internal string Scope, Side;
    }
    private sealed class SameObject : IEqualityComparer<object>
    {
        internal static readonly SameObject Instance = new SameObject();
        public new bool Equals(object x, object y) => ReferenceEquals(x, y);
        public int GetHashCode(object value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
    }
    private const int FiledLimit = 512;
    private static readonly List<Filed> filed = new List<Filed>();
    private static readonly object filedLock = new object();
    private static int filedRevision;
    private static bool filedDropReported, filedFailureReported, queueAttached;
    private static MethodInfo admiraltyQueue;
    private static Type partOwner;
    private static FieldInfo partField;
    internal static int Tab { get; private set; }
    internal static bool StrategicActive { get; private set; }
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal static void Install(string file)
    {
        ledger = new WorldServiceLedger(file);
        NativeCombatSurface.Bind();
        Api.Log("World Operations enabled: F11 overview, forces, costs and independent service record; Dynamic Campaign Mod state and saves are read, never written");
    }

    // Five pages in place of nine (owner, 2 Jan 2027): what happens and needs
    // you, what we have, what you can order, what it cost, and how you stand.
    internal static readonly string[] Tabs = { "Situation", "Forces", "Orders", "Costs", "Campaign" };
    private const int SituationTab = 0, ForcesTab = 1, OrdersTab = 2, CostsTab = 3, CampaignTab = 4;

    // What another plugin of MNO's brings along for these pages (the ground
    // missions of MNO.GroundWar.dll). Each may be null.
    internal sealed class Page
    {
        internal Func<object, string> Signature;                                     // state
        internal Func<object, object, string, List<PageOrder>> Orders;               // sim, state, side
        internal Func<object, object, string, CampaignCosts.CostView, List<PageChoice>> UnderWay;
        internal Action<object, object, string, CampaignCosts.CostView> Situation, Forces, Rules, Habits;
    }
    private static readonly List<Page> more = new List<Page>();
    internal static void Add(Page page) => more.Add(page);

    internal static void Open(string page) { int at = Array.IndexOf(Tabs, page); if (!StrategicActive || at < 0) return; shown = true; SelectTab(at); }

    // From the map: one order, on its page.
    internal static void OpenOrder(string key) { if (!StrategicActive) return; Open("Orders"); PageOrders.Show(key); }

    // For the tutorial's lesson on this window: is it there, and which tab shows (-1: closed).
    internal static bool Installed => ledger != null && !stopped;
    internal static int OpenTab => StrategicActive && shown ? Tab : -1;

    // Selecting the open tab again refreshes it (Forces is a snapshot).
    internal static void SelectTab(int value)
    {
        if (value < 0 || value >= Tabs.Length) return;
        Tab = value; PageOrders.Show(null); Refresh();
    }
    private static void Refresh() { report = null; nextView = 0; }

    internal static void OpenCosts() => Open("Costs");

    // F11: what needs the player comes first.
    internal static void ToggleMapReport()
    {
        if (!StrategicActive) return;
        if (shown) shown = false;
        else Open("Situation");
    }

    private static object Get(object value, string name)
    {
        if (value == null) return null;
        Type t = value as Type ?? value.GetType();
        string key = t.FullName + ":" + name;
        if (!fields.TryGetValue(key, out var f))
        {
            f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (f == null) throw new MissingFieldException(t.FullName, name);
            fields.Add(key, f);
        }
        return f.GetValue(value is Type ? null : value);
    }
    private static object Prop(Type t, string name) => t.GetProperty(name, Api.All)?.GetValue(null, null);
    private static string S(object value, string field) => Convert.ToString(Get(value, field), CultureInfo.InvariantCulture) ?? "";
    private static List<object> Rows(object value) => (value as IEnumerable)?.Cast<object>().Where(x => x != null).ToList() ?? new List<object>();
    private static string Clean(object value, int limit = 160)
    {
        string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        text = text.Replace('\r', ' ').Replace('\n', ' ');
        return text.Length > limit ? text.Substring(0, limit) : text;
    }
    private static string Dict(object value, string key)
    {
        var d = value as IDictionary;
        return d != null && d.Contains(key) ? Clean(d[key]) : "Not recorded";
    }
    private static object Lookup(object value, string key)
    {
        var d = value as IDictionary;
        return d != null && d.Contains(key) ? d[key] : null;
    }

    private static void Bind()
    {
        if (session != null || Now < nextBind) return;
        nextBind = Now + 2;
        var a = DcmAttach.Find("DynamicCampaignMod.Game.Session.CampaignSession");
        if (a == null) return;
        string campaignSha = Api.FileSha256Hex(BetaAssemblyPolicy.OriginalLocation(a));
        if (DcmAttach.Refusal(a, "World Operations") is string refused)
            throw new InvalidOperationException(refused);
        session = a.GetType("DynamicCampaignMod.Game.Session.CampaignSession", true);
        battle = a.GetType("DynamicCampaignMod.Game.Battle.BattleSession", true);
        if (session.GetProperty("Active", Api.All)?.PropertyType != typeof(bool) || battle.GetProperty("Active", Api.All)?.PropertyType != typeof(bool))
            throw new MissingMemberException("inspected DCM session lifecycle");
        WorldOpeningBriefing.Bind(a);
        WorldShipyard.Bind(a); // never throws; logs and keeps DCM's shipyard on a mismatch
        campaignTick = a.GetType("DynamicCampaignMod.UI.CampaignUI", true).GetMethod("Tick", Api.All, null, Type.EmptyTypes, null);
        if (campaignTick?.ReturnType != typeof(void)) throw new MissingMemberException("captured strategic UI update");
        try
        {
            var admiralty = a.GetType("DynamicCampaignMod.Core.Sim.Admiralty", true);
            var queue = admiralty.GetMethod("Queue", Api.All, null, new[] { a.GetType("DynamicCampaignMod.Core.State.OrderOutcome", true) }, null);
            if (queue == null || queue.IsStatic || queue.ReturnType != typeof(void) || admiralty.GetField("_state", Api.All)?.FieldType != a.GetType("DynamicCampaignMod.Core.State.CampaignState", true))
                throw new MissingMemberException("captured DCM Admiralty.Queue(OrderOutcome)");
            admiraltyQueue = queue;
        }
        catch (Exception ex)
        {
            admiraltyQueue = null;
            Api.LogFailure("Admiralty filing observation unavailable; unread papers are still recorded", ex);
        }
        Api.Log("World Operations attached to Dynamic Campaign Mod " + DcmImages.Name(campaignSha));
    }

    internal static bool ReadContext()
    {
        // DCM sets CampaignSession.Active=false when unloading its strategy
        // scene for battle. Sim/definition survive; BattleSession.Plan is a
        // PROPERTY and remains the authoritative live-battle context.
        bool onMap = session != null && (bool)Prop(session, "Active");
        currentPlan = battle == null ? null : Prop(battle, "Plan");
        object sim = session == null ? null : Prop(session, "Sim");
        // Sim is cleared by Teardown, not by temporary scene unloading.
        // Keep evidence through the return gap after Plan resets and before
        // the strategic scene has finished loading.
        bool active = sim != null;
        state = active ? Get(sim, "State") : null;
        definition = active ? Prop(session, "Definition") : null;
        active = active && state != null && definition != null;
        StrategicActive = active && onMap && currentPlan == null;
        return active;
    }

    internal static void Poll()
    {
        if (stopped || ledger == null) return;
        try
        {
            Bind();
            WorldOpeningBriefing.Install();
            WorldShipyard.Install();
            if (!tickAttached && campaignTick != null)
            {
                Api.Postfix(campaignTick, typeof(WorldOperations), nameof(Poll), "io.github.sest-hobby.world-map-update");
                tickAttached = true;
            }
            if (!queueAttached && admiraltyQueue != null)
            {
                queueAttached = true;
                AttachOutcomeObserver();
            }
            bool active = ReadContext();
            if (active && !EnterFrame(UnityEngine.Time.frameCount)) return;
            bool inBattle = currentPlan != null;
            if (StrategicActive != wasStrategic)
            {
                shown = false; report = null; nextSample = 0; mapPrices = null;
                WorldMapCostsButton.Remove();
                if (StrategicActive) CombatHistory.Observe(null, null);
                if (wasStrategic) NativeCombatSurface.Close();
                wasStrategic = StrategicActive;
            }
            if (!active) { FlushFiled(); state = null; scope = ""; positions.Clear(); liveReports.Clear(); serviceSignature = null; mapPrices = null; return; }
            if (Now >= nextSample)
            {
                nextSample = Now + 1;
                side = S(state, "PlayerSideId");
                // One record per playthrough (owner, 26 Nov 2026: ribbons are
                // kept per save, not shared by every save of the same world and
                // coalition). DCM draws GroupSeed once, when the campaign is
                // started, and saves it with the state, so every save of one
                // playthrough shares it and a new start gets its own.
                string nextScope = S(definition, "id") + ":" + side + ":" + S(state, "GroupSeed");
                if (nextScope != scope) { scope = nextScope; positions.Clear(); liveReports.Clear(); serviceSignature = null; report = null; mapPrices = null; }
                campaignName = Clean(Get(definition, "name"));
                RememberEngagement(inBattle ? currentPlan : null);
                UpdateService();
            }
            if (!StrategicActive || !NativeCombatSurface.EnsureReady(false)) return;
            WorldMapCostsButton.Ensure(Get(Prop(session, "UI"), "_strategyView") as Noesis.FrameworkElement, Now);
            if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.F11) && !Modified())
                ToggleMapReport();
            if (shown && (report == null || Now >= nextView))
            {
                nextView = Now + 1;
                string signature = Signature();
                if (report == null || signature != viewSignature) { report = View(); viewSignature = Signature(); }
                // The clock is a bound line: updating it never rebuilds rows.
                string subtitle = Subtitle();
                if (report.Subtitle != subtitle) report.Subtitle = subtitle;
            }
            NativeCombatSurface.Tick(false, shown, report, shown ? "world:" + scope + ":" + Tab : null, () => shown = false, Now);
        }
        catch (Exception ex)
        {
            if (wasStrategic) NativeCombatSurface.Close();
            WorldMapCostsButton.Remove();
            stopped = true; StrategicActive = false;
            Api.LogFailure("World Operations unavailable; native campaign and combat costs retained", ex);
        }
    }

    internal static bool EnterFrame(int frame)
    {
        if (frame == lastFrame) return false;
        lastFrame = frame;
        return true;
    }

    private static bool Modified() => UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftControl) || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightControl) || UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftAlt) || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightAlt) || UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftShift) || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightShift);

    private static void RememberEngagement(object plan)
    {
        if (plan == null) return;
        var e = Get(plan, "Engagement");
        if (e == null) return;
        var point = Get(e, "Point");
        int id = Convert.ToInt32(Get(e, "Id"));
        if (positions.Count > 4096) positions.Clear();
        positions[id] = Tuple.Create(((DateTime)Get(e, "At")).Ticks, WorldServiceLedger.Theatre(Convert.ToDouble(Get(point, "Lat")), Convert.ToDouble(Get(point, "Lon"))));
    }

    private static void UpdateService()
    {
        var reports = Rows(Get(state, "Reports"));
        var outcomes = Rows(Get(state, "Outcomes"));
        // Merge only when DCM's reports, unread or filed results or observed
        // positions change, and retry a failed write later instead of every second.
        if (EvidenceSignature(reports, outcomes) == serviceSignature || Now < nextMerge) return;
        var events = new List<WorldServiceLedger.Entry>();
        liveReports.Clear();
        foreach (var r in reports)
        {
            if (S(r, "PlayerSideId") != side) continue;
            int id = Convert.ToInt32(Get(r, "EngagementId"));
            var at = (DateTime)Get(r, "At");
            string theatre = positions.TryGetValue(id, out var p) && p.Item1 == at.Ticks ? p.Item2 : "";
            var entry = new WorldServiceLedger.Entry { Scope = scope, Key = scope + ":" + id + ":" + at.Ticks, At = at.Ticks, Where = Clean(Get(r, "Where"), 512), Manual = !(bool)Get(r, "AutoResolved"), Theatre = theatre };
            events.Add(entry);
            if (entry.Manual) liveReports.Add(entry);
        }
        var taken = TakeFiled();
        events.AddRange(AdmiraltyEvidence(outcomes, scope, side, taken));
        try
        {
            ledger.Merge(events);
            ReleaseFiled(taken);
            serviceSignature = EvidenceSignature(reports, outcomes);
            mergeReported = false;
        }
        catch (Exception ex)
        {
            // The record is profile data, not a reason to close World
            // Operations: keep the window, costs and live evidence.
            nextMerge = Now + 30;
            if (!mergeReported) { mergeReported = true; Api.LogFailure("world service record not updated; World Operations stays open and retries in 30 s", ex); }
        }
    }

    private static string EvidenceSignature(List<object> reports, List<object> outcomes)
    {
        var last = reports.Count == 0 ? null : reports[reports.Count - 1];
        int revision, count;
        lock (filedLock) { revision = filedRevision; count = filed.Count; }
        return scope + "|" + reports.Count + "|" + (last == null ? "" : S(last, "EngagementId") + ":" + ((DateTime)Get(last, "At")).Ticks) + "|" +
            outcomes.Count + "|" + (outcomes.Count == 0 ? "" : S(outcomes[outcomes.Count - 1], "Id")) + "|" + positions.Count + "|" + ledger.Revision + "|" + ledger.ReadOnly +
            "|" + revision + "|" + count;
    }

    internal static void AttachOutcomeObserver()
    {
        try
        {
            Api.Postfix(admiraltyQueue, typeof(WorldOperations), nameof(Queued), "io.github.sest-hobby.world-admiralty-outcome");
            Api.Log("World Operations records each Admiralty result when Dynamic Campaign Mod files it; unread papers are also scanned");
        }
        catch (Exception ex)
        {
            Api.LogFailure("Admiralty filing observation unavailable; unread papers are still recorded", ex);
        }
    }

    // Postfix on DCM's Admiralty.Queue(OrderOutcome). Only the reference and
    // its campaign are kept; nothing of the outcome is read here. Never throws
    // into DCM's simulation.
    internal static void Queued(object __instance, object __0)
    {
        try
        {
            if (stopped || __instance == null || __0 == null) return;
            object filedState = Get(__instance, "_state");
            if (filedState == null) return;
            string filedSide = S(filedState, "PlayerSideId");
            // The current campaign's own definition when it is the live one,
            // and the playthrough's GroupSeed, so these keys match the unread
            // scan's (Poll: id:side:GroupSeed) exactly. Without the seed a
            // result read before the next unread scan was filed under a scope
            // the ledger never counts, so it was lost to ribbons and tasks.
            object filedDefinition = ReferenceEquals(filedState, state) && definition != null ? definition : Get(filedState, "Definition");
            var entry = new Filed { Outcome = __0, Scope = S(filedDefinition, "id") + ":" + filedSide + ":" + S(filedState, "GroupSeed"), Side = filedSide };
            lock (filedLock)
            {
                if (filed.Count >= FiledLimit)
                {
                    filed.RemoveAt(0);
                    if (!filedDropReported) { filedDropReported = true; Api.Log("World Operations: more than " + FiledLimit + " Admiralty results waiting; the oldest is left to the unread-paper scan"); }
                }
                filed.Add(entry);
                filedRevision++;
            }
        }
        catch (Exception ex)
        {
            if (!filedFailureReported) { filedFailureReported = true; Api.LogFailure("Admiralty result not observed; unread papers are still recorded", ex); }
        }
    }

    private static List<Filed> TakeFiled()
    {
        lock (filedLock) return filed.ToList();
    }

    private static void ReleaseFiled(List<Filed> taken)
    {
        if (taken.Count == 0) return;
        var done = new HashSet<object>(taken, SameObject.Instance);
        lock (filedLock) filed.RemoveAll(f => done.Contains(f));
    }

    // When the campaign closes before the next sample: record what was filed,
    // each under the campaign it was filed in.
    private static void FlushFiled()
    {
        int count;
        lock (filedLock) count = filed.Count;
        if (count == 0 || ledger == null || Now < nextMerge) return;
        var taken = TakeFiled();
        try
        {
            ledger.Merge(AdmiraltyEvidence(new List<object>(), "", "", taken));
            ReleaseFiled(taken);
            mergeReported = false;
        }
        catch (Exception ex)
        {
            nextMerge = Now + 30;
            if (!mergeReported) { mergeReported = true; Api.LogFailure("world service record not updated; filed Admiralty results are retried in 30 s", ex); }
        }
    }

    // The unread papers in this save, then every result filed since the last
    // merge, each outcome once and under the unchanged keys and rules.
    internal static List<WorldServiceLedger.Entry> AdmiraltyEvidence(IEnumerable<object> unread, string campaignScope, string playerSide, IEnumerable<Filed> taken)
    {
        var seen = new HashSet<object>(SameObject.Instance);
        var events = new List<WorldServiceLedger.Entry>();
        void Add(object outcome, string inScope, string inSide)
        {
            if (outcome == null || !seen.Add(outcome)) return;
            var entry = CompletedOrder(outcome, inScope, inSide) ?? CompletedOperation(outcome, inScope, inSide);
            // A result Runtime 1.6.3 already recorded under its outcome key
            // keeps that single entry.
            if (entry != null && !ledger.Contains(LegacyOrderKey(outcome, inScope))) events.Add(entry);
        }
        foreach (var outcome in unread) Add(outcome, campaignScope, playerSide);
        foreach (var f in taken) Add(f.Outcome, f.Scope, f.Side);
        return events;
    }

    // A standalone Admiralty order's result: DCM's Paper(AdmiraltyOrder) sets
    // OrderId and leaves OperationId 0. Phases of an operation are never
    // papered (Admiralty.End skips Paper when OperationId != 0).
    internal static WorldServiceLedger.Entry CompletedOrder(object outcome, string campaignScope, string playerSide)
    {
        if (!Completed(outcome, playerSide) || Convert.ToInt32(Get(outcome, "OrderId")) <= 0 || Convert.ToInt32(Get(outcome, "OperationId")) != 0) return null;
        return TaskEvidence(outcome, campaignScope, WorldServiceLedger.OrderPrefix, S(outcome, "Kind"), Convert.ToInt32(Get(outcome, "OrderId")));
    }

    // A whole multi-phase operation's result: Paper(AdmiraltyOperation) sets
    // OperationId and Template and leaves OrderId 0. It is papered once, when
    // the final phase completes, so each operation counts once.
    internal static WorldServiceLedger.Entry CompletedOperation(object outcome, string campaignScope, string playerSide)
    {
        if (!Completed(outcome, playerSide) || Convert.ToInt32(Get(outcome, "OrderId")) != 0 || Convert.ToInt32(Get(outcome, "OperationId")) <= 0) return null;
        return TaskEvidence(outcome, campaignScope, WorldServiceLedger.OperationPrefix, S(outcome, "Template"), Convert.ToInt32(Get(outcome, "OperationId")));
    }

    private static bool Completed(object outcome, string playerSide)
    {
        if (outcome == null || S(outcome, "SideId") != playerSide || S(outcome, "Status") != "Completed" || (bool)Get(outcome, "Moot") ||
            PartDone(outcome) || Convert.ToInt32(Get(outcome, "Id")) <= 0) return false;
        var issued = (DateTime)Get(outcome, "Issued");
        // Accepting sets Issued; an order DCM completed while still only on
        // offer has its Issued reset to default (Admiralty.OnCaptured).
        return issued != DateTime.MinValue && (DateTime)Get(outcome, "At") >= issued;
    }

    // OrderOutcome.Part (Dynamic Campaign Mod 1.0.0, kept in 1.0.1 and 1.0.2). A SEAL order or operation
    // "carried out in part: the boat was lost. No pay." is filed with
    // Status=Completed and Part set (both Admiralty.Paper overloads); it is
    // not a completed task. An image without the field files no such result.
    private static bool PartDone(object outcome)
    {
        Type t = outcome.GetType();
        if (t != partOwner) { partField = t.GetField("Part", Api.All); partOwner = t; }
        return partField != null && partField.FieldType == typeof(bool) && (bool)partField.GetValue(outcome);
    }

    // Keyed on the order or operation and its acceptance time, both kept in
    // saves, so a completion replayed after reloading counts once (WSA-6).
    private static WorldServiceLedger.Entry TaskEvidence(object outcome, string campaignScope, string prefix, string kind, int id) => new WorldServiceLedger.Entry {
        Scope = campaignScope,
        Key = campaignScope + prefix + kind + ":" + id + ":" + ((DateTime)Get(outcome, "Issued")).Ticks,
        At = ((DateTime)Get(outcome, "At")).Ticks, Manual = false, Where = Clean(Get(outcome, "Title"), 512), Theatre = ""
    };

    internal static string LegacyOrderKey(object outcome, string campaignScope) =>
        campaignScope + WorldServiceLedger.LegacyOrderPrefix + S(outcome, "Kind") + ":" + Convert.ToInt32(Get(outcome, "Id")) + ":" + ((DateTime)Get(outcome, "At")).Ticks;

    internal static void Stamp(CombatGameRecord record)
    {
        if (stopped || state == null || battle == null || !(bool)Prop(battle, "Active")) return;
        var e = Get(Prop(battle, "Plan"), "Engagement");
        if (e != null)
        {
            record.Source = "DCM:" + scope + ":" + ((DateTime)Get(e, "At")).Ticks.ToString(CultureInfo.InvariantCulture);
            record.MissionIndex = Convert.ToInt32(Get(e, "Id"));
        }
    }

    // What this campaign's battle total rests on; null outside such a battle.
    internal static string BattleState()
    {
        if (stopped || state == null || battle == null || scope.Length == 0 || !(bool)Prop(battle, "Active") || Get(Prop(battle, "Plan"), "Engagement") == null) return null;
        return scope + "|" + liveReports.Count;
    }

    // The campaign's recorded battles without the one being fought.
    internal static List<CombatGameRecord> EarlierBattles(CombatGameRecord live) =>
        RecordedGames(CombatHistory.Games, liveReports, scope).Where(g => g.Source != live.Source || g.MissionIndex != live.MissionIndex).ToList();

    private static string Subtitle() => campaignName + " | " + ((DateTime)Get(state, "Now")).ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + " | F11 closes";

    // What the open tab shows, without building it. The campaign clock is
    // excluded: it is shown in the bound subtitle.
    private static string[] dispatches = new string[0];
    private static List<string> score = new List<string>();
    private static Type unsupportedDispatchState;
    private static bool IsRegional => GcoCampaigns.IsWorld(S(definition,"id"));

    internal static string Signature()
    {
        var b = new StringBuilder(scope).Append('|').Append(Tab).Append('|').Append(campaignName);
        int Size(string field) => (Get(state, field) as ICollection)?.Count ?? -1;
        b.Append('|').Append(PageOrders.Signature(state, (DateTime)Get(state, "Now")));
        void More() { b.Append('|').Append(SituationPage.Signature(state)).Append('|').Append(SpacePage.Signature(state)); foreach (var p in more) b.Append('|').Append(p.Signature(state)); }
        switch (Tab)
        {
            case SituationTab:
                dispatches = new string[0];
                if (IsRegional && state != null && unsupportedDispatchState != state.GetType())
                {
                    try { dispatches = RegionalWatch.Read(Get(state,"Messages") as IList, side, (DateTime)Get(state,"Now"), Get); }
                    catch (Exception ex)
                    {
                        unsupportedDispatchState = state.GetType();
                        Api.Log("Regional dispatches unavailable for this campaign API: " + ex.Message);
                    }
                    foreach (string line in dispatches) b.Append('|').Append(line);
                }
                foreach (var order in Rows(Get(state, "AdmiraltyOrders"))) b.Append('|').Append(S(order, "Id")).Append(':').Append(S(order, "Status"));
                b.Append('|').Append(WorldRules.Until(state) == null);
                More();
                break;
            case ForcesTab:
                // A snapshot: rebuilt when task forces or squadrons are added
                // or removed, the land war moves, or when Forces is selected again.
                var owners = Get(state, "BaseOwner") as IDictionary;
                b.Append('|').Append(owners == null ? 0 : owners.Values.Cast<object>().Count(x => Convert.ToString(x) == side));
                b.Append('|').Append(Size("TaskForces")).Append('|').Append(Size("Squadrons")).Append('|').Append(mapPrices != null).Append('|').Append(WorldLandWar.Signature(state));
                foreach (var p in more) b.Append('|').Append(p.Signature(state));
                break;
            case OrdersTab:
                b.Append('|').Append(WorldLandWar.Signature(state)).Append('|').Append(LandMissiles.Signature(state));
                More();
                break;
            case CostsTab:
                var games = CombatHistory.Games;
                b.Append('|').Append(Dict(Get(state, "Points"), side)).Append('|').Append(ledger.Revision).Append('|').Append(ledger.ReadOnly).Append('|').Append(liveReports.Count)
                 .Append('|').Append(games.Count).Append('|').Append(games.Count == 0 ? "" : games[0].Id + ":" + games[0].EndedUtc).Append('|').Append(mapPrices != null);
                break;
            case CampaignTab:
                b.Append('|').Append(Dict(Get(state, "Points"), side)).Append('|').Append(Lookup(Get(state, "Renown"), side)).Append('|').Append(Lookup(Get(state, "Ranks"), side));
                b.Append('|').Append(ledger.Revision).Append('|').Append(ledger.ReadOnly).Append('|').Append(WorldRules.Until(state) == null);
                score = WorldScore.Report(state, side);
                foreach (string line in score) b.Append('|').Append(line);
                More();
                break;
        }
        return b.ToString();
    }

    private static CombatPrices MapPrices() => mapPrices ?? (mapPrices = CampaignCosts.Catalogue());

    private static CampaignCosts.CostView View()
    {
        string key = Tab == CostsTab || Tab == ForcesTab || Tab == CampaignTab ? null : PageOrders.Open;
        var v = new CampaignCosts.CostView { Title = Tab == CostsTab ? "COMBAT COSTS: THIS CAMPAIGN" : "GLOBAL COMMAND OPERATIONS: " + Tabs[Tab].ToUpperInvariant(), Subtitle = Subtitle(), World = true, Changed = Refresh, Place = Tab + "|" + key };
        if (!IsRegional && Tab != CostsTab) v.Title = "CAMPAIGN: " + Tabs[Tab].ToUpperInvariant();
        v.Notes[0] = v.Notes[1] = v.Notes[2] = "";
        object sim = Prop(session, "Sim");
        if (key != null && Alone(v, sim, key)) return v;
        switch (Tab) {
            case SituationTab: Situation(v, sim); break;
            case ForcesTab: Forces(v, sim); break;
            case OrdersTab: OrdersPage(v, sim); break;
            case CostsTab: Costs(v); break;
            case CampaignTab: Campaign(v, sim); break;
        }
        return v;
    }

    // ---- One order, or one list, on a page of its own ------------------------------------

    private static bool Alone(CampaignCosts.CostView v, object sim, string key)
    {
        PageOrder order = key == SpacePage.Satellites ? new PageOrder { Key = key, Title = "Satellites and ground stations", Draw = x => SpacePage.All(x, state, side) }
            : SituationPage.Zone(sim, state) ?? AllOrders(sim).FirstOrDefault(o => o.Key == key);
        if (order?.Draw == null) return false;
        v.Back = order.Title; v.Return = () => { PageOrders.Show(null); Refresh(); };
        Answer(v);
        order.Draw(v);
        return true;
    }

    private static void Answer(CampaignCosts.CostView v) { if (PageOrders.Said is string said) v.AddDetail(CostLineKind.Amount, said); }

    private static List<PageOrder> AllOrders(object sim)
    {
        var all = new List<PageOrder>();
        foreach (var p in more) all.AddRange(p.Orders(sim, state, side));
        all.AddRange(SpacePage.Orders(state, side));
        if (WorldLandWar.Read(sim, out _) is LandWarRules.Picture war && LandWarRules.Order(war, change => WorldScore.Change(state, s => change(s.Land))) is PageOrder next) all.Add(next);
        if (LandMissiles.Entry(sim, state, side) is PageOrder nuclear) all.Add(nuclear);
        return all;
    }

    private static List<PageChoice> UnderWay(CampaignCosts.CostView v, object sim) => more.SelectMany(p => p.UnderWay(sim, state, side, v)).Concat(SpacePage.UnderWay(state, side)).ToList();

    private static void OrdersPage(CampaignCosts.CostView v, object sim)
    {
        v.Notes[0] = "Ships, aircraft, strikes, supplies and purchases are ordered in the campaign's own windows.";
        Answer(v);
        var all = AllOrders(sim);
        if (all.Count == 0) { v.AddDetail(CostLineKind.Body, IsRegional ? "The orders of this page are switched off, or could not be read." : "The orders of this page belong to Global Command Operations."); return; }
        void Line(PageOrder o)
        {
            var row = new PageChoice { Label = o.Title, Note = o.Lock == null ? o.Note : null, Value = o.Lock, Locked = o.Lock != null };
            if (o.Draw != null) row.Button(o.Lock == null ? o.Verb : "Look", () => { PageOrders.Show(o.Key); Refresh(); });
            v.AddChoice(row);
        }
        v.AddHeading("ORDERS YOU CAN GIVE");
        foreach (var o in all.Where(o => o.Lock == null)) Line(o);
        var way = UnderWay(v, sim);
        v.AddHeading("UNDER WAY", way.Count == 0 ? "nothing" : way.Count.ToString());
        foreach (var c in way) v.AddChoice(c);
        var held = all.Where(o => o.Lock != null).ToList();
        if (held.Count > 0) v.AddHeading("NOT YOURS YET", held.Count.ToString());
        foreach (var o in held) Line(o);
    }

    // ---- Situation -----------------------------------------------------------------------

    private static void Situation(CampaignCosts.CostView v, object sim)
    {
        v.Notes[0] = "The board shows what our side knows. What nobody has seen is not on it.";
        v.Notes[1] = "A fight you take stops the clock when it comes. What you decide here holds for two days.";
        Answer(v);
        if (!SituationPage.Page(sim, state, v, out string reason) && IsRegional) v.AddDetail(CostLineKind.Body, reason);
        foreach (var p in more) p.Situation?.Invoke(sim, state, side, v);
        Tasks(v, state, definition, side);
        if (IsRegional)
        {
            var way = UnderWay(v, sim);
            v.AddHeading("YOUR ORDERS UNDER WAY", way.Count == 0 ? "none" : way.Count.ToString(), way.Count == 0);
            foreach (var c in way) v.AddChoice(c);
            if (way.Count == 0) v.AddDetail(CostLineKind.Body, "Orders has what you can send, look at or jam.");
        }
        SpacePage.Short(v, state, side);
        SituationPage.Settled(v, state);
        if (IsRegional && dispatches.Length > 0)
        {
            v.AddHeading("CONTACT AND SUPPLY REPORTS", dispatches.Length + " in 24 hours", true);
            foreach (string line in dispatches) v.AddDetail(CostLineKind.Item, line);
        }
    }

    // ---- Campaign ------------------------------------------------------------------------

    private static void Campaign(CampaignCosts.CostView v, object sim)
    {
        Progression(v, state, definition, side);
        v.AddCard("Campaign budget", Dict(Get(state, "Points"), side) + " credits");
        foreach (string line in score)
        {
            if (line[0] != '#') { v.AddDetail(CostLineKind.Item, line); continue; }
            var parts = line.TrimStart('#').Split(new[] { "  |  " }, StringSplitOptions.None);
            v.AddHeading(parts[0], parts.Length < 2 ? null : string.Join("  |  ", parts.Skip(1).Select(PageBoardRules.Sentence)), true);
        }
        Service(v);
        if (IsRegional)
        {
            int at = v.DetailRows.Count;
            SituationPage.Rules(v, state);
            SpacePage.Rule(v, state);
            foreach (var p in more) p.Rules?.Invoke(sim, state, side, v);
            if (v.DetailRows.Count > at)
            {
                var until = WorldRules.Until(state); bool free = WorldRules.Free(state);
                v.Insert(at, "RULES OF THIS CAMPAIGN", until is DateTime last ? "open until " + MissileSite.At(last) : free ? "change at any time" : "fixed");
                if (until is DateTime end) v.AddChoice(new PageChoice { Label = "As you want them?", Note = "They change how hard the war is, so they are chosen once. They fix themselves on " + MissileSite.At(end) + "." }.Button("Fix them now", () => { WorldRules.Fix(state); Refresh(); }, true));
            }
            at = v.DetailRows.Count;
            SituationPage.Habits(v, state);
            foreach (var p in more) p.Habits?.Invoke(sim, state, side, v);
            if (v.DetailRows.Count > at) v.Insert(at, "HOW YOU LIKE TO PLAY", "change at any time");
        }
        v.AddDetail(CostLineKind.Help, "HOW TO EARN AND SUPPLY");
        v.AddDetail(CostLineKind.Body, "Renown and budget come from battle results and from Admiralty tasks you accept and complete. Escort, area control, shadowing and tasks in several phases are worth looking for. Read each task's conditions: moving about, or ending a battle, earns nothing by itself.");
        v.AddDetail(CostLineKind.Body, "Supplies: depots feed convoys, airlift brings urgent ammunition, and loaded supply ships support forces at sea. Protect deliveries, and raise the supply priority of a base that runs short. Credits buy things; they are not supplies.");
        WhatCounts(v);
        v.AddDetail(CostLineKind.Help, "ABOUT THIS CAMPAIGN");
        v.AddDetail(CostLineKind.Body, WorldOpeningBriefing.CampaignTitle + " is fiction: who fights with whom, the forces and the stocks are assumptions. New bases and command stages apply to campaigns started after they were added; an older save keeps its forces and stocks. Dynamic Campaign Mod does not open saves made with its version 0.25 or older.");
    }

    private static string N(int number) => number.ToString("N0", CultureInfo.InvariantCulture);
    // Dynamic Campaign Mod keeps damage and fuel as a share of one.
    private static string Percent(object share) => Math.Round(Math.Max(0, Math.Min(1, Convert.ToDouble(share))) * 100).ToString("0", CultureInfo.InvariantCulture) + " %";

    // Read the author's live definitions and orders. No reward, stock or save
    // mutation here: DCM alone decides completion and applies its own rewards.
    internal static void Progression(CampaignCosts.CostView v, object gameState, object def, string ours)
    {
        int renown = Convert.ToInt32(Lookup(Get(gameState, "Renown"), ours) ?? 0);
        var stages = Rows(Lookup(Get(def, "ranks"), ours));
        int rank = Math.Max(0, stages.FindLastIndex(x => Convert.ToInt32(Get(x, "renown")) <= renown));
        // DCM keeps an announced promotion after a later renown penalty.
        rank = Math.Min(Math.Max(0, stages.Count - 1), Math.Max(rank, Convert.ToInt32(Lookup(Get(gameState, "Ranks"), ours) ?? 0)));
        if (stages.Count > 0)
        {
            int more = rank + 1 < stages.Count ? Math.Max(0, Convert.ToInt32(Get(stages[rank + 1], "renown")) - renown) : 0;
            v.AddCard("Command stage " + (rank + 1) + "/" + stages.Count, Clean(Get(stages[rank], "name")), null, 2);
            v.AddCard("Renown", N(renown), rank + 1 < stages.Count ? N(more) + " to go" : null, 2);
            v.AddDetail(CostLineKind.Section, "COMMAND PROGRESS");
            if (rank + 1 < stages.Count)
            {
                int target = Convert.ToInt32(Get(stages[rank + 1], "renown"));
                int unlocks = Rows(Get(def, "catalogue")).Count(x => S(x, "side") == ours && Convert.ToInt32(Get(x, "tier")) == rank + 1);
                v.AddDetail(CostLineKind.Body, "Next: " + Clean(Get(stages[rank + 1], "name")) + " at " + N(target) + " renown, " + N(more) + " to go. It opens " + unlocks + " more units to buy.");
            }
            else v.AddDetail(CostLineKind.Body, "Final command stage reached.");
        }
    }

    internal static void Tasks(CampaignCosts.CostView v, object gameState, object def, string ours)
    {
        var orders = Rows(Get(gameState, "AdmiraltyOrders")).Where(x => S(x, "SideId") == ours && (S(x, "Status") == "Offered" || S(x, "Status") == "Active")).OrderBy(x => (DateTime)Get(x, "Deadline")).ToList();
        int running = orders.Count(x => S(x, "Status") == "Active");
        v.AddHeading("YOUR ADMIRALTY TASKS", orders.Count == 0 ? "none on offer" : running + " active, " + (orders.Count - running) + " on offer");
        if (GcoCampaigns.IsWorld(S(def, "id")))
        {
            var support = orders.Where(x => RegionalWatch.Priority(S(x, "Kind"))).ToList();
            foreach (var task in support.Where(x => !orders.Take(4).Contains(x)).Take(3))
                v.AddDetail(CostLineKind.Item, Clean(Get(task,"Title")) + " | " + S(task,"Status"));
        }
        foreach (var order in orders.Take(4))
        {
            bool offered = S(order, "Status") == "Offered";
            v.AddDetail(CostLineKind.Mission, Clean(Get(order, "Title")) + (offered ? " | Offered" : " | Active"));
            v.AddDetail(CostLineKind.Item, "+" + Clean(Get(order, "RewardRenown")) + " renown | +" + Clean(Get(order, "RewardPoints")) + " credits on completion | Failure penalty: " + Clean(Get(order, "PenaltyRenown")) + " renown");
            var when = (DateTime)Get(order, offered ? "OfferLapses" : "Deadline");
            v.AddDetail(CostLineKind.Time, (offered ? "Offer expires " : "Deadline ") + when.ToString("d MMM HH:mm", CultureInfo.InvariantCulture) + ". " + (offered ? "Accept it" : "See its conditions and progress") + " in the Admiralty window.");
        }
        if (orders.Count == 0) v.AddDetail(CostLineKind.Body, "None on offer now. New ones appear in the Admiralty window as the campaign goes on.");
        if (orders.Count > 4) v.AddDetail(CostLineKind.Body, (orders.Count - 4) + " more in the Admiralty window.");
    }

    private static void Forces(CampaignCosts.CostView v, object sim)
    {
        var prices = MapPrices();
        var total = new CombatAmount();
        int ships = 0, airframes = 0;
        v.AddDetail(CostLineKind.Basis, "As of " + ((DateTime)Get(state, "Now")).ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + ". Click Forces again for the latest. Click a group for what is in it.");
        // The groups come first; every ship and aircraft stands one click deeper.
        var fleet = Rows(Get(state, "TaskForces")).Where(x => S(x, "SideId") == side).OrderBy(x => S(x, "Name")).ToList();
        double Fuel(object hull) => Convert.ToDouble(Get(hull, "Fuel"));
        double Damage(object hull) => Convert.ToDouble(Get(hull, "Damage"));
        var all = fleet.SelectMany(f => Rows(Get(f, "Ships"))).ToList();
        v.AddHeading("OUR FLEET", all.Count == 0 ? "no ships" : "lowest fuel " + Percent(all.Min(Fuel)), fleet.Count > 12);
        foreach (var force in fleet)
        {
            var hulls = Rows(Get(force, "Ships"));
            int hurt = hulls.Count(h => Damage(h) > 0);
            v.AddHeading(Clean(Get(force, "Name")), hulls.Count + (hulls.Count == 1 ? " ship" : " ships") + (hulls.Count == 0 ? "" : ", fuel " + Percent(hulls.Min(Fuel))) + (hurt > 0 ? ", " + hurt + " damaged" : ""), true, CostLineKind.Mission);
            foreach (var hull in hulls)
            {
                ships++;
                string uid = S(hull, "UnitIni");
                var price = prices?.Read("vessel", uid, "vessels") ?? new CombatPrice();
                total.Add(price, 1);
                v.AddRow(Clean(Get(hull, "Name")) + "  |  " + CostNames.Of("vessel", uid) + "  |  " + (Damage(hull) > 0 ? "damage " + Percent(Damage(hull)) + ", " : "") + "fuel " + Percent(Fuel(hull)),
                    price.Amount.HasValue ? CombatAmount.Money(price.Amount.Value) : "no price", Clean(uid) + (price.Amount.HasValue ? ". Price from " + Clean(price.Source) : ""));
            }
        }
        bool Ready(object frame) => S(frame, "Status") == "Ready" || S(frame, "Status") == "Armed";
        var wings = Rows(Get(state, "Squadrons")).Where(x => S(x, "SideId") == side).OrderBy(x => S(x, "Name")).ToList();
        var frames = wings.SelectMany(w => Rows(Get(w, "Airframes"))).ToList();
        v.AddHeading("AIRCRAFT ASHORE", frames.Count(Ready) + " of " + frames.Count + " ready", true);
        var bases = Rows(Get(definition, "bases")).GroupBy(b => S(b, "id")).ToDictionary(g => g.Key, g => Clean(Get(g.First(), "name")), StringComparer.Ordinal);
        foreach (var squadron in wings)
        {
            var rows = Rows(Get(squadron, "Airframes"));
            airframes += rows.Count;
            v.AddHeading(Clean(Get(squadron, "Name")) + ", " + BaseName(S(squadron, "BaseId"), bases), rows.Count(Ready) + " of " + rows.Count + " ready", true, CostLineKind.Mission);
            foreach (var g in rows.GroupBy(x => S(x, "UnitIni")))
            {
                var price = prices?.Read("aircraft", g.Key, "aircraft") ?? new CombatPrice();
                total.Add(price, g.Count());
                v.AddRow(g.Count() + " x " + CostNames.Of("aircraft", g.Key) + "  |  " + g.Count(Ready) + " ready",
                    price.Amount.HasValue ? CombatAmount.Money(price.Amount.Value * g.Count()) : "no price", Clean(g.Key) + (price.Amount.HasValue ? ". Price from " + Clean(price.Source) : ""));
            }
        }
        LandWar(v, sim);
        foreach (var p in more) p.Forces?.Invoke(sim, state, side, v);
        var owners = Get(state, "BaseOwner") as IDictionary;
        v.AddCard("Ships", N(ships), fleet.Count + (fleet.Count == 1 ? " task force" : " task forces"), 2);
        v.AddCard("Aircraft ashore", N(airframes), wings.Count + (wings.Count == 1 ? " squadron" : " squadrons"), 2);
        v.AddCard("Bases we hold", N(owners == null ? 0 : owners.Values.Cast<object>().Count(x => Convert.ToString(x) == side)), "of " + bases.Count, 2);
        v.AddCard("Estimated worth", total.Text, "ships and aircraft ashore" + (total.Unknown > 0 ? ", " + total.Unknown + " without a price" : ""));
        v.Notes[0] = "Prices are estimates in US dollars" + (prices == null ? ", and none could be read" : " (" + prices.Basis + ")") + ". Aircraft aboard ships, weapons, cargo and ground units are not counted.";
    }

    private static string BaseName(string id, Dictionary<string, string> names) => names.TryGetValue(id, out var name) && name.Length > 0 ? name : Clean(id);

    private static void Costs(CampaignCosts.CostView v)
    {
        // The loaded save's own reports only. The profile record is keyed by
        // world and coalition, and Dynamic Campaign Mod keeps no run id, so it
        // also holds earlier campaigns' battles; those count towards Service,
        // not towards this campaign's costs. A read-only or unwritable record
        // still cannot hide them (RU-7).
        var completed = liveReports.Where(e => e.Scope == scope)
            .GroupBy(e => e.Key, StringComparer.Ordinal).Select(g => g.First()).ToList();
        var games = RecordedGames(CombatHistory.Games, completed, scope);
        var costs = CampaignCosts.PricedCampaignView(games, MapPrices());
        v.Sheets = costs.Sheets;
        string lead = "Campaign budget: " + Dict(Get(state, "Points"), side) + " credits. Combat costs are in US dollars and are not taken from it.";
        if (completed.Count > games.Count) lead += " Costs are known for " + games.Count + " of the " + completed.Count + " battles you fought.";
        if (ledger.ReadOnly) lead += " Your service record could not be read and is left as it is; these costs come from the save itself.";
        v.AddDetail(CostLineKind.Basis, lead);
        v.Lead = lead + (costs.Lead == null ? "" : "\n" + costs.Lead);
        foreach (var row in costs.SummaryRows) v.AddSummary(row.Kind, row.Text);
        foreach (var row in costs.DetailRows) v.AddDetail(row.Kind, row.Text);
        v.Notes[0] = "Counted: the battles you fought yourself in this campaign, up to the latest 100. Battles resolved automatically have no costs. A battle fought again after loading a save counts once.";
        v.Notes[1] = costs.Notes[1]; v.Notes[2] = costs.Notes[2];
    }

    internal static List<CombatGameRecord> RecordedGames(IEnumerable<CombatGameRecord> history, IEnumerable<WorldServiceLedger.Entry> reports, string scope)
    {
        var keys = new HashSet<string>(reports.Where(e => e.Scope == scope && e.Manual).Select(e => e.Key), StringComparer.Ordinal);
        // A record with no sides is a fragment (restart, or End battle while
        // loading); it must not outrank the attempt that has costs (RU-12).
        var games = history.Where(g => g.Sides.Count > 0 && g.Source.StartsWith("DCM:" + scope + ":", StringComparison.Ordinal))
            .Where(g => keys.Contains(scope + ":" + g.MissionIndex + ":" + g.Source.Substring(g.Source.LastIndexOf(':') + 1)))
            .GroupBy(g => g.Source + ":" + g.MissionIndex).Select(g => g.OrderByDescending(x => x.EndedUtc).First()).ToList();
        foreach (var game in games)
        {
            if (long.TryParse(game.Source.Substring(game.Source.LastIndexOf(':') + 1), out var ticks) && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks)
                game.CompletedAt = new DateTime(ticks);
        }
        return games;
    }

    // LandWarRules.cs has the lines; WorldLandWar.cs reads them.
    private static void LandWar(CampaignCosts.CostView v, object sim)
    {
        v.Notes[1] = "Air support, strikes and convoys are ordered in the campaign's own windows; its Fronts window has the map. What is said of the enemy is what our troops and reconnaissance see.";
        var war = WorldLandWar.Read(sim, out string reason);
        if (war != null) { LandWarRules.Page(war, v); return; }
        v.AddHeading("THE LAND WAR", null, true);
        v.AddDetail(CostLineKind.Body, reason);
    }

    private static void Service(CampaignCosts.CostView v)
    {
        var ribbons = ledger.Ribbons(scope);
        int earned = ribbons.Count(r => r.Earned);
        var tasks = ledger.AdmiraltyTasks(scope);
        int operations = tasks.Count(t => t.Operation);
        v.AddHeading("SERVICE RIBBONS", earned + " of " + ribbons.Count() + " earned", true);
        v.AddRow("Battles you fought", N(ledger.Entries.Count(e => e.Scope == scope && e.Manual)));
        v.AddDetail(CostLineKind.Item, "Admiralty tasks completed: " + N(tasks.Count) + " (" + (tasks.Count - operations) + (tasks.Count - operations == 1 ? " order, " : " orders, ") + operations + (operations == 1 ? " operation)" : " operations)"));
        v.AddDetail(CostLineKind.Time, "These ribbons are MNO's own and fictional. They bring no renown, credits or supplies. The record belongs to this campaign and your side, across all its saves.");
        if (ledger.ReadOnly) v.AddDetail(CostLineKind.Body, "The service record could not be read. The file is left as it is, and nothing new is added.");
        foreach (var r in ribbons.OrderByDescending(r => r.Earned))
        {
            string name = r.Name + " | " + (r.Earned ? "Awarded" : r.Progress + "/" + r.Required);
            v.Details.Add(name);
            v.DetailRows.Add(new CostReportLine(r.Earned ? CostLineKind.Ribbon : CostLineKind.Mission, name, r.Earned ? r.Colours : null));
            v.AddDetail(CostLineKind.Breakdown, r.Citation);
        }
    }

    private static void WhatCounts(CampaignCosts.CostView v)
    {
        v.AddDetail(CostLineKind.Help, "WHAT COUNTS FOR THE RIBBONS");
        v.AddDetail(CostLineKind.Body, "Battles: the ones you fought yourself, to their report. Battles resolved automatically do not count. Theatre ribbons need a battle in that theatre. Watch ribbons count the campaign days on which you fought.");
        v.AddDetail(CostLineKind.Body, "Admiralty tasks: each completed order counts once, and each multi-phase operation once when its final phase completes. Failed, lapsed, declined and cancelled tasks do not count, nor do those carried out in part. A task completed again after loading a save counts once.");
        v.AddDetail(CostLineKind.Body, "Convoy Protection counts convoy-escort orders and convoy-run operations. Route Security counts convoy-run operations, whose first phase clears the convoy's route. Maritime Surveillance counts shadowing orders and fleet-action operations, which open with shadowing. Every kind of task counts towards the Commendation and Versatility.");
        v.AddDetail(CostLineKind.Body, "Results are recorded when Dynamic Campaign Mod files them, whether or not you read the paper. Campaign, operation and national awards are in the Service Records of the Task Force campaigns. Dynamic Campaign Mod's own service record, medals and ribbons are separate.");
    }
}
