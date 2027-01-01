using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Noesis;

namespace Sest.RuntimeFixes;

// GCO Career only: restationing after the campaign has started (owner,
// 16 Dec 2026: "the ability to go between some starting zones even after
// game start. like restationing"; chose "Fly out only"). A "Fly Out" button
// beside Dynamic Campaign Mod's Economy control lists the Career start zones
// of the officer's navy, then the allied navies' zones. Choosing one flies
// the officer out to take command of a group of ours already in that zone
// (the nearest within 600 nm that fits: a surface group for a task force
// zone, an all-submarine group for a submarine zone), or of the air base
// itself for an air base zone. The ships he leaves stay with their own
// commander; nothing sails, nothing is bought, no unit is moved.
//
// The move is DCM's own: Promotions.Relieve(..., demote: false), the path DCM
// takes when a field is lost, with the post DCM's ReliefPost would choose
// replaced by the chosen one for that one call. DCM then takes the post,
// re-chooses the flagship, files its "New orders" paper and the
// "Reassigned" line of the service record, and tells the fleet. The rank
// and promotion points are kept. HQ then offers the zone's opening order, as
// at a Career start (Admiralty.FirstOrder; WorldRestationOrders=0 leaves it
// out). Only task force and air base posts may restation, not with a
// promotion waiting, not in fast forward, and not again within
// WorldRestationDays (default 3) campaign days of the last one, read from the
// service record in the save. [Runtime] WorldRestation=0 leaves DCM as it is.
internal static class WorldRestation
{
    private const string HarmonyId = "io.github.sest-hobby.world-restation";
    private const string Retained = "Dynamic Campaign Mod's own Career posts retained";
    internal const string Marker = "Restationed at your request";
    internal const double ReachNm = 600;
    internal const int KindTf = 0, KindSub = 1, KindAir = 2;
    internal static double WaitDays = 3;
    internal static bool GiveOrders = true;

    private static Type session, battle, fastForward, geoPoint, alerts;
    private static MethodInfo tick, relieve, reliefPost, offerOf, on, flagshipGroupId, own, carrierGroup, nationName, distance, firstOrder, raise;
    private static FieldInfo strategyView;
    private static readonly Dictionary<string, MemberInfo> members = new Dictionary<string, MemberInfo>();
    [ThreadStatic] private static object nextPost;
    private static bool stopped, installed;
    private static double nextLook;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal static void Start(Assembly native, double waitDays, bool orders)
    {
        WaitDays = Math.Max(0, waitDays);
        GiveOrders = orders;
        try { DcmAttach.When(native, "GCO restationing", Install, Stop); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true; nextPost = null;
        try { Remove(); } catch { }
        if (first) Api.LogFailure("GCO restationing unavailable; " + Retained, ex);
    }

    // Reviewed or fitting image only (DcmAttach.Refusal); every member is checked before anything is patched.
    internal static void Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "GCO restationing") is string refused) throw new InvalidOperationException(refused);
        Type T(string name) => a.GetType("DynamicCampaignMod." + name, true);
        var state = T("Core.State.CampaignState");
        var catalog = T("Core.Data.IUnitCatalog");
        var node = T("Core.State.CommandNode");
        var offer = T("Core.State.PostOffer");
        var paper = T("Core.State.CareerPaper");
        var taskForce = T("Core.State.TaskForce");
        var start = T("Core.Data.CareerStartDefinition");
        var promotions = T("Core.Sim.Promotions");
        geoPoint = T("Core.Geo.GeoPoint");
        session = T("Game.Session.CampaignSession");
        battle = T("Game.Battle.BattleSession");
        fastForward = T("Game.Session.FastForwarding");
        alerts = T("Game.Session.GameAlerts");
        var ui = T("UI.CampaignUI");
        MethodInfo M(Type t, string name, Type returns, params Type[] args)
        {
            var m = t.GetMethod(name, Api.All, null, args, null);
            if (m == null || m.ReturnType != returns) throw new MissingMemberException("captured " + t.Name + "." + name);
            return m;
        }
        tick = M(ui, "Tick", typeof(void));
        relieve = M(promotions, "Relieve", paper, state, catalog, typeof(string), typeof(bool));
        reliefPost = M(promotions, "ReliefPost", offer, state, catalog, typeof(int), node, typeof(Nullable<>).MakeGenericType(geoPoint), typeof(int));
        offerOf = M(promotions, "Of", offer, state, node, typeof(string));
        on = M(promotions, "On", typeof(bool), state);
        flagshipGroupId = M(promotions, "FlagshipGroupId", typeof(int), state);
        own = M(promotions, "Own", taskForce, state);
        carrierGroup = M(T("Core.Sim.Commanders"), "CarrierGroup", typeof(bool), state, taskForce);
        nationName = M(T("Core.Sim.CareerRecord"), "NationName", typeof(string), typeof(string));
        distance = M(geoPoint, "DistanceNm", typeof(double), geoPoint, geoPoint);
        firstOrder = M(T("Core.Sim.Admiralty"), "FirstOrder", T("Core.State.AdmiraltyOrder"), start);
        raise = M(alerts, "Raise", typeof(void), typeof(string));
        if (!relieve.IsStatic || !reliefPost.IsStatic || !offerOf.IsStatic || relieve.GetParameters()[3].Name != "demote")
            throw new MissingMemberException("captured Promotions.Relieve(state, catalog, why, demote), ReliefPost and Of");
        strategyView = ui.GetField("_strategyView", Api.All);
        if (strategyView == null || !typeof(FrameworkElement).IsAssignableFrom(strategyView.FieldType)) throw new MissingMemberException("captured CampaignUI._strategyView");
        if (geoPoint.GetConstructor(new[] { typeof(double), typeof(double) }) == null) throw new MissingMemberException("captured GeoPoint(lat, lon)");
        // The data read by name below, checked here once.
        Need(session, "Active", typeof(bool)); Need(session, "Sim", null); Need(session, "Definition", null); Need(session, "UI", ui);
        Need(battle, "Plan", null); Need(fastForward, "Active", typeof(bool));
        var sim = T("Core.Sim.CampaignSim");
        Need(sim, "State", state); Need(sim, "Catalog", catalog); Need(sim, "Admiralty", T("Core.Sim.Admiralty")); Need(sim, "FlagshipId", typeof(int));
        Need(state, "Definition", null); Need(state, "Now", typeof(DateTime)); Need(state, "PlayerSideId", typeof(string)); Need(state, "TaskForces", null);
        Need(state, "Squadrons", null); Need(state, "CareerNation", typeof(string)); Need(state, "Service", null); Need(state, "CareerProgress", null); Need(state, "Command", null);
        var career = T("Core.State.CareerState");
        Need(career, "Rank", typeof(int)); Need(career, "PostShips", typeof(int)); Need(career, "PendingOffer", paper);
        var tree = T("Core.State.CommandTree");
        Need(tree, "PlayerNode", node);
        Need(node, "Id", typeof(int)); Need(node, "Level", null); Need(node, "Lost", typeof(bool));
        Need(taskForce, "Id", typeof(int)); Need(taskForce, "SideId", typeof(string)); Need(taskForce, "Nation", typeof(string)); Need(taskForce, "Name", typeof(string));
        Need(taskForce, "Position", geoPoint); Need(taskForce, "Ships", null); Need(taskForce, "Convoy", null);
        Need(T("Core.State.Hull"), "UnitIni", typeof(string));
        Need(T("Core.State.Squadron"), "BaseId", typeof(string)); Need(T("Core.State.Squadron"), "SideId", typeof(string));
        var evt = T("Core.State.ServiceEvent");
        Need(T("Core.State.ServiceRecord"), "Events", null); Need(evt, "At", typeof(DateTime)); Need(evt, "Kind", typeof(string)); Need(evt, "Text", typeof(string));
        var definition = T("Core.Data.CampaignDefinition");
        Need(definition, "id", typeof(string)); Need(definition, "careerStarts", null); Need(definition, "sides", null);
        Need(T("Core.Data.CareerStartsDefinition"), "starts", null);
        Need(T("Core.Data.SideDefinition"), "id", typeof(string)); Need(T("Core.Data.SideDefinition"), "nations", typeof(List<string>));
        Need(start, "id", typeof(string)); Need(start, "name", typeof(string)); Need(start, "nations", typeof(List<string>)); Need(start, "kind", null);
        Need(start, "lat", typeof(double?)); Need(start, "lon", typeof(double?)); Need(start, "base", typeof(string));
        var baseDef = T("Core.Data.BaseDefinition");
        Need(baseDef, "id", typeof(string)); Need(baseDef, "name", typeof(string));
        if (M(state, "Base", baseDef, typeof(string)) == null || M(state, "OwnerOf", typeof(string), typeof(string)) == null || M(state, "IsPlayerSide", typeof(bool), typeof(string)) == null ||
            M(tree, "NodeOf", node, typeof(int)) == null || M(tree, "NodeOfBase", node, typeof(string)) == null || M(catalog, "IsSubmarine", typeof(bool), typeof(string)) == null)
            throw new MissingMemberException("captured CampaignState.Base/OwnerOf/IsPlayerSide, CommandTree.NodeOf/NodeOfBase, IUnitCatalog.IsSubmarine");
        if (Enum.GetName(node.GetField("Level").FieldType, 0) == null || Enum.Parse(node.GetField("Level").FieldType, "TaskForce") == null || Enum.Parse(node.GetField("Level").FieldType, "Base") == null)
            throw new MissingMemberException("captured CommandLevel.TaskForce and Base");
    }

    private static void Need(Type t, string name, Type type)
    {
        MemberInfo m = (MemberInfo)t.GetField(name, Api.All) ?? t.GetProperty(name, Api.All);
        Type actual = (m as FieldInfo)?.FieldType ?? (m as PropertyInfo)?.PropertyType;
        if (m == null || (type != null && actual != type)) throw new MissingMemberException("captured " + t.Name + "." + name);
        members[t.FullName + ":" + name] = m;
    }

    // A field or property by name; static when value is a Type.
    internal static object V(object value, string name)
    {
        if (value == null) return null;
        Type t = value as Type ?? value.GetType();
        string key = t.FullName + ":" + name;
        if (!members.TryGetValue(key, out var m))
        {
            m = (MemberInfo)t.GetField(name, Api.All) ?? t.GetProperty(name, Api.All);
            if (m == null) throw new MissingMemberException(t.FullName, name);
            members[key] = m;
        }
        object target = value is Type ? null : value;
        return m is FieldInfo f ? f.GetValue(target) : ((PropertyInfo)m).GetValue(target, null);
    }

    private static object Call(object target, string name, params object[] args)
    {
        var m = target.GetType().GetMethod(name, Api.All, null, args.Select(x => x.GetType()).ToArray(), null)
            ?? target.GetType().GetInterfaces().Select(i => i.GetMethod(name, args.Select(x => x.GetType()).ToArray())).FirstOrDefault(x => x != null);
        if (m == null) throw new MissingMethodException(target.GetType().FullName, name);
        return m.Invoke(target, args);
    }

    private static void Install(Assembly a)
    {
        if (stopped || installed) return;
        Bind(a);
        installed = true;
        Api.Hooks(reliefPost, typeof(WorldRestation), nameof(BeforeReliefPost), null, HarmonyId);
        Api.Postfix(tick, typeof(WorldRestation), nameof(Poll), HarmonyId + ".map");
        Api.Log("GCO restationing installed on Dynamic Campaign Mod " + DcmAttach.Version(a) + ": Fly Out beside Economy in a Global Command Operations Career, " +
                (WaitDays > 0 ? WaitDays.ToString("0.#", CultureInfo.InvariantCulture) + " days between moves" : "no wait between moves") + (GiveOrders ? ", the zone's opening order offered" : ""));
    }

    // Prefix on Promotions.ReliefPost: only inside our own Relieve call.
    internal static bool BeforeReliefPost(ref object __result)
    {
        if (nextPost == null) return true;
        __result = nextPost;
        nextPost = null;
        return false;
    }

    // ---- What may move, and where to ----------------------------------

    internal sealed class Zone
    {
        internal object Start;
        internal string Name, Nation, Kind;
        internal object Node;      // the post to take, or null
        internal string Take;      // "Fly out: take command of ..."
        internal string Refused;   // why not, or null
    }

    internal static int KindOf(object start)
    {
        object k = V(start, "kind");
        return k == null ? KindTf : Convert.ToInt32(k, CultureInfo.InvariantCulture);
    }

    private static object Point(double lat, double lon) => Activator.CreateInstance(geoPoint, lat, lon);
    private static double Nm(object a, object b) => (double)distance.Invoke(null, new[] { a, b });
    private static List<object> Rows(object value) => (value as IEnumerable)?.Cast<object>().Where(x => x != null).ToList() ?? new List<object>();
    private static string Level(object node) => node == null ? null : V(node, "Level").ToString();

    // Null when the officer may restation now, else why not.
    internal static string Refusal(object state)
    {
        if (!(bool)on.Invoke(null, new[] { state })) return "Restationing is for a Career.";
        if ((bool)V(fastForward, "Active")) return "Not while the clock runs ahead: stop fast forward first.";
        object career = V(state, "CareerProgress"), post = V(V(state, "Command"), "PlayerNode");
        if (V(career, "PendingOffer") != null) return "A promotion waits for your choice: answer HQ's paper first.";
        if (post == null) return "You wait at HQ for a post: HQ gives you one at the next step.";
        string level = Level(post);
        if ((int)V(career, "Rank") > 0 || (level != "TaskForce" && level != "Base"))
            return "Restationing is for the command of a task force or an air base. From a task group up, your post changes by promotion.";
        DateTime? last = LastMove(state);
        if (last.HasValue && WaitDays > 0)
        {
            DateTime next = last.Value.AddDays(WaitDays), now = (DateTime)V(state, "Now");
            if (now < next) return "You were restationed on " + last.Value.ToString("d MMM HHmm'Z'", CultureInfo.InvariantCulture) + ": the next move from " + next.ToString("d MMM HHmm'Z'", CultureInfo.InvariantCulture) + ".";
        }
        return null;
    }

    // The last restationing, from the service record DCM saves.
    internal static DateTime? LastMove(object state)
    {
        DateTime? last = null;
        foreach (var e in Rows(V(V(state, "Service"), "Events")))
            if (V(e, "Kind") as string == "reassigned" && ((V(e, "Text") as string) ?? "").IndexOf(Marker, StringComparison.Ordinal) >= 0)
            {
                var at = (DateTime)V(e, "At");
                if (!last.HasValue || at > last.Value) last = at;
            }
        return last;
    }

    // The zones open to the player's side, the officer's navy first.
    internal static List<Zone> Zones(object state, object catalog)
    {
        object definition = V(state, "Definition");
        string side = V(state, "PlayerSideId") as string, nation = V(state, "CareerNation") as string;
        var ours = Rows(V(definition, "sides")).Where(s => V(s, "id") as string == side).SelectMany(s => (List<string>)V(s, "nations")).ToList();
        var zones = new List<Zone>();
        foreach (var start in Rows(V(V(definition, "careerStarts"), "starts")))
        {
            var nations = (List<string>)V(start, "nations") ?? new List<string>();
            string of = nation != null && nations.Contains(nation) ? nation : nations.FirstOrDefault(ours.Contains);
            if (of == null) continue;
            var z = new Zone { Start = start, Name = V(start, "name") as string ?? V(start, "id") as string, Nation = of };
            Fill(state, catalog, z, nation);
            zones.Add(z);
        }
        return zones.Select((z, i) => (z, i)).OrderBy(x => x.z.Nation == nation ? 0 : 1).ThenBy(x => x.z.Nation == nation ? "" : x.z.Nation).ThenBy(x => x.i).Select(x => x.z).ToList();
    }

    // The post to take in one zone: the field itself, or the nearest fitting group.
    internal static void Fill(object state, object catalog, Zone z, string officerNation)
    {
        int kind = KindOf(z.Start);
        z.Kind = kind == KindAir ? "air base" : kind == KindSub ? "submarine" : "task force";
        string side = V(state, "PlayerSideId") as string;
        object tree = V(state, "Command"), post = V(tree, "PlayerNode");
        if (kind == KindAir)
        {
            string id = V(z.Start, "base") as string;
            object field = id == null ? null : Call(state, "Base", id);
            object node = field == null ? null : Call(tree, "NodeOfBase", id);
            if (field == null) z.Refused = "The field is not in this campaign.";
            else if (Call(state, "OwnerOf", id) as string != side) z.Refused = V(field, "name") + " is the enemy's now.";
            else if (node == null || (bool)V(node, "Lost")) z.Refused = "No command of ours holds " + V(field, "name") + ".";
            else if (ReferenceEquals(node, post)) z.Refused = "You command " + V(field, "name") + " now.";
            else
            {
                int squadrons = Rows(V(state, "Squadrons")).Count(s => V(s, "BaseId") as string == id && V(s, "SideId") as string == side);
                z.Node = node;
                z.Take = "Fly out: take command of " + V(field, "name") + " (an air base, " + squadrons + (squadrons == 1 ? " squadron)" : " squadrons)");
            }
            return;
        }
        double? lat = (double?)V(z.Start, "lat"), lon = (double?)V(z.Start, "lon");
        if (!lat.HasValue || !lon.HasValue) { z.Refused = "The zone has no position."; return; }
        object at = Point(lat.Value, lon.Value), mine = own.Invoke(null, new[] { state });
        int cap = Math.Max(6, (int)V(V(state, "CareerProgress"), "PostShips"));
        var fits = new List<(object Group, object Node, double Nm, int Ships)>();
        foreach (var g in Rows(V(state, "TaskForces")))
        {
            var ships = Rows(V(g, "Ships"));
            if (ships.Count == 0 || V(g, "Convoy") != null || ReferenceEquals(g, mine) || !(bool)Call(state, "IsPlayerSide", V(g, "SideId"))) continue;
            object node = Call(tree, "NodeOf", V(g, "Id"));
            if (node == null || ReferenceEquals(node, post)) continue;
            bool boats = ships.All(h => (bool)Call(catalog, "IsSubmarine", (V(h, "UnitIni") as string) ?? ""));
            if (boats != (kind == KindSub)) continue;
            double nm = Nm(at, V(g, "Position"));
            if (nm <= ReachNm) fits.Add((g, node, nm, ships.Count));
        }
        // As DCM's ReliefPost orders a relief post, nearest first within each step.
        var best = fits.OrderBy(f => f.Ships > cap ? 1 : 0).ThenBy(f => (bool)carrierGroup.Invoke(null, new[] { state, f.Group }) ? 1 : 0)
            .ThenBy(f => officerNation != null && !string.Equals(V(f.Group, "Nation") as string, officerNation, StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(f => f.Ships < 3 || f.Ships > 5 ? 1 : 0).ThenBy(f => f.Nm).ThenBy(f => (int)V(f.Group, "Id")).FirstOrDefault();
        if (best.Group == null)
        {
            z.Refused = "No " + (kind == KindSub ? "submarine group" : "surface group") + " of ours within " + ReachNm.ToString("0", CultureInfo.InvariantCulture) + " nm of the zone.";
            return;
        }
        z.Node = best.Node;
        z.Take = "Fly out: take command of " + V(best.Group, "Name") + " (" + best.Ships + (best.Ships == 1 ? " ship, " : " ships, ") +
                 best.Nm.ToString("0", CultureInfo.InvariantCulture) + " nm from the zone)";
    }

    // The move itself; null when done, else why not.
    internal static string Move(object sim, Zone z)
    {
        object state = V(sim, "State"), catalog = V(sim, "Catalog");
        if (Refusal(state) is string refused) return refused;
        object start = z.Start;
        var fresh = new Zone { Start = start, Name = z.Name, Nation = z.Nation };
        Fill(state, catalog, fresh, V(state, "CareerNation") as string);
        if (fresh.Refused != null) return fresh.Refused;
        if (!ReferenceEquals(fresh.Node, z.Node)) return "The zone has changed since the list was drawn: open Fly Out again.";
        object tree = V(state, "Command"), was = V(tree, "PlayerNode");
        nextPost = offerOf.Invoke(null, new[] { state, z.Node, null });
        try { relieve.Invoke(null, new object[] { state, catalog, Marker + ": " + z.Name + ".", false }); }
        finally { nextPost = null; }
        object now = V(tree, "PlayerNode");
        sim.GetType().GetField("FlagshipId", Api.All).SetValue(sim, flagshipGroupId.Invoke(null, new[] { state }));
        if (!ReferenceEquals(now, z.Node))
            return "HQ could not give you that post" + (now == null ? ": you wait at HQ for one." : ".");
        WorldBaseAccess.Moved(state, start);
        if (GiveOrders)
        {
            try { firstOrder.Invoke(V(sim, "Admiralty"), new[] { start }); }
            catch (Exception ex) { Api.LogFailure("GCO restationing: the zone's opening order was not offered", ex); }
        }
        Api.Log("GCO restationing: " + Level(was) + " " + V(was, "Id") + " -> " + Level(now) + " " + V(now, "Id") + " in " + z.Name);
        return null;
    }

    // ---- The map: a button beside Economy, a menu in DCM's style -------

    private static FrameworkElement view;
    private static StackPanel strip;
    private static Button button;
    private static double nextProbe;

    internal static void Poll()
    {
        if (stopped || Now < nextLook) return;
        nextLook = Now + 0.25;
        try
        {
            object sim = V(session, "Sim"), definition = V(session, "Definition");
            bool onMap = (bool)V(session, "Active") && V(battle, "Plan") == null && sim != null && definition != null &&
                         DcmAttach.IsGco(V(definition, "id") as string) && (bool)on.Invoke(null, new[] { V(sim, "State") });
            object ui = onMap ? V(session, "UI") : null;
            if (ui == null) { Remove(); return; }
            Ensure(strategyView.GetValue(ui) as FrameworkElement);
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Ensure(FrameworkElement current)
    {
        if (NoesisTeardown.InProgress) return;
        if (ReferenceEquals(view, current) && button != null) return;
        if (Now < nextProbe) return;
        nextProbe = Now + 1;
        Remove();
        if (current == null || !current.IsLoaded) return;
        var economy = NativeCombatSurface.Walk(current).OfType<ToggleButton>().FirstOrDefault(b =>
            BindingOperations.GetBinding(b, ToggleButton.IsCheckedProperty)?.Path?.Path == "EconomyOpen");
        var parent = economy == null ? null : VisualTreeHelper.GetParent(economy) as StackPanel;
        if (parent == null) return;
        var entry = new Button {
            Name = "SestWorldRestation", Focusable = false, Width = 44f, Height = 44f, Padding = new Thickness(0f),
            ToolTip = "Fly Out (restation): go to another start zone and take command of a group or an air base already there. Your present ships stay with their commander.",
            Content = new TextBlock { Text = "Fly\nOut", TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, FontSize = 10f, FontWeight = FontWeight.DemiBold }
        };
        if (current.TryFindResource("ToolButton") is Style style) entry.Style = style;
        entry.Click += Open;
        parent.Children.Insert(parent.Children.IndexOf(economy) + 1, entry);
        view = current; strip = parent; button = entry;
        Api.Log("GCO restationing: Fly Out attached beside Economy");
    }

    internal static void Remove()
    {
        if (!NoesisTeardown.InProgress && button != null)
        {
            button.Click -= Open;
            if (button.ContextMenu != null) { button.ContextMenu.IsOpen = false; button.ContextMenu = null; }
            strip?.Children.Remove(button);
        }
        button = null; strip = null; view = null;
    }

    private static void Open(object sender, RoutedEventArgs args)
    {
        args.Handled = true;
        if (stopped || button == null || view == null) return;
        try
        {
            object sim = V(session, "Sim");
            object state = V(sim, "State"), catalog = V(sim, "Catalog");
            var menu = new ContextMenu { Placement = (PlacementMode)8, PlacementTarget = button };
            if (view.TryFindResource(typeof(ContextMenu)) is Style menuStyle) menu.Style = menuStyle;
            Style item = view.TryFindResource(typeof(MenuItem)) as Style, separator = null;
            try { separator = view.TryFindResource(MenuItem.SeparatorStyleKey) as Style; } catch (ArgumentException) { }
            var owner = button;
            menu.Closed += (s, e) => { if (owner.ContextMenu == menu) owner.ContextMenu = null; };
            menu.Items.Add(Label("FLY OUT", true, item));
            menu.Items.Add(Label("Take command of a group or an air base already in another start zone. Your present ships stay with their commander; your rank and points go with you.", false, item));
            menu.Items.Add(separator == null ? new Separator() : new Separator { Style = separator });
            string refused = Refusal(state);
            if (refused != null) menu.Items.Add(Label(refused, false, item));
            else
            {
                string nation = V(state, "CareerNation") as string;
                var zones = Zones(state, catalog);
                foreach (var z in zones.Where(z => z.Nation == nation)) menu.Items.Add(ZoneItem(sim, z, menu, item));
                var allied = zones.Where(z => z.Nation != nation).GroupBy(z => z.Nation).ToList();
                if (allied.Count > 0)
                {
                    var more = new MenuItem { Header = "Allied navies' zones" };
                    if (item != null) more.Style = item;
                    foreach (var g in allied)
                    {
                        var navy = new MenuItem { Header = nationName.Invoke(null, new object[] { g.Key }) as string ?? g.Key };
                        if (item != null) navy.Style = item;
                        foreach (var z in g) navy.Items.Add(ZoneItem(sim, z, menu, item));
                        more.Items.Add(navy);
                    }
                    menu.Items.Add(more);
                }
                if (zones.Count == 0) menu.Items.Add(Label("This campaign has no start zones for your side.", false, item));
            }
            button.ContextMenu = menu;
            menu.IsOpen = true;
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static MenuItem Label(string text, bool title, Style style)
    {
        var m = new MenuItem {
            Header = new TextBlock { Text = text, FontSize = title ? 12f : 10f, FontWeight = title ? (FontWeight)500 : (FontWeight)400, MaxWidth = 380f, TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(title ? Color.FromArgb(255, 240, 160, 52) : Color.FromArgb(255, 154, 160, 166)) },
            IsHitTestVisible = false, Focusable = false
        };
        if (style != null) m.Style = style;
        return m;
    }

    private static MenuItem ZoneItem(object sim, Zone z, ContextMenu menu, Style style)
    {
        var m = new MenuItem { Header = z.Name + "  ·  " + z.Kind, IsEnabled = z.Refused == null };
        if (style != null) m.Style = style;
        if (z.Refused != null)
        {
            m.ToolTip = z.Refused;
            ToolTipService.SetShowOnDisabled(m, true);
            return m;
        }
        var go = new MenuItem { Header = z.Take, ToolTip = "At once. HQ's paper follows" + (GiveOrders ? " with the zone's opening order" : "") + ". Orders you already hold stay yours." };
        if (style != null) go.Style = style;
        go.Click += (s, e) =>
        {
            e.Handled = true;
            menu.IsOpen = false;
            try
            {
                if (Move(sim, z) is string why) raise.Invoke(null, new object[] { why });
            }
            catch (Exception ex) { Stop(ex); }
        };
        m.Items.Add(go);
        return m;
    }
}
