using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Land-based intercontinental missiles in Global Command Operations (owner, 27
// December 2026: "Land-based ICBMs in GCO. Nuclear strikes there only come
// from submarines"). LandMissilesRules.cs has the sites and the page.
//
// Dynamic Campaign Mod fires land-attack missiles from ships and aircraft
// only, so a launch here puts DCM's own salvo on the map, as BaseStrikes.Launch
// does, with the site where the ship would be. All else is as for a
// submarine's nuclear missiles: flight, air defences, the strike and its
// report are DCM's; the lock, the costs, the devastation and the answer are
// WorldNuclear.cs's, which also asks for a launch when an AI side strikes.
// The sites are no bases: nothing in the campaign's map or land grid changes,
// and a campaign under way has them too. What was fired is saved with the
// nuclear rules.
internal static class LandMissiles
{
    private const string HarmonyId = "io.github.sest-hobby.land-missiles", Core = "DynamicCampaignMod.Core.";
    private static bool on, stopped;
    internal const string SitePrefix = "site:"; // before a missile site's id where a target is a base's id
    private static FieldInfo siteOrder, id, name, side, nation, position, speed, route, weapon, count, baseOf, at, from, group, hulls, his, point, mode, sides, sideId, sideNations, baseNation, rangeNm, minRangeNm, speedKnots, fields, lat, lon;
    private static MethodInfo nextId, countWeapons, ammoName, colocated, view;
    private static ConstructorInfo place;
    private static Type salvoType, routeType;
    private static MissileOrder order;
    private static object orderOf;

    internal static bool On => on && !stopped;

    // Asked by WorldNuclear.Install, after its own hooks stand.
    internal static void Install(Assembly a)
    {
        try
        {
            Bind(a);
            Api.Postfix(view, typeof(LandMissiles), nameof(AfterView), HarmonyId);
            on = true;
            Api.Log("GCO land-based missiles installed: " + MissileSite.All.Length + " sites, fired from F11, Orders");
            MissileSiteStrikes.Install(a);
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO land-based missiles stopped; submarines keep theirs", ex);
    }

    internal static void Ready(Assembly a) { if (view == null) Bind(a); } // for WorldSpace.cs

    private static void Bind(Assembly a)
    {
        Type D(string n) => Api.Type(a, Core + n);
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] parameters) => WorldScore.M(t, n, returns, parameters);
        Type salvo = D("State.Salvo"), geo = D("Geo.GeoPoint"), state = D("State.CampaignState"), plan = D("Data.CampaignDefinition"), site = D("Data.BaseDefinition"), spec = D("Data.WeaponSpec"),
            catalog = D("Data.IUnitCatalog"), text = typeof(string), whole = typeof(int), number = typeof(double), date = typeof(DateTime);
        salvoType = salvo; routeType = D("State.RoutePoint");
        id = F(salvo, "Id", whole); name = F(salvo, "Name", text); side = F(salvo, "SideId", text); nation = F(salvo, "Nation", text); position = F(salvo, "Position", geo); speed = F(salvo, "SpeedKnots", number);
        route = F(salvo, "Route", typeof(List<>).MakeGenericType(routeType)); point = F(routeType, "Point", geo);
        weapon = F(salvo, "Weapon", text); count = F(salvo, "Count", whole); baseOf = F(salvo, "BaseId", text); siteOrder = F(salvo, "SiteOrderId", whole); at = F(salvo, "LaunchedAt", date); from = F(salvo, "LaunchedFrom", geo);
        group = F(salvo, "GroupId", whole); hulls = F(salvo, "Hulls", typeof(List<int>)); his = F(salvo, "ByHisCommand", typeof(bool));
        lat = F(geo, "Lat", number); lon = F(geo, "Lon", number);
        place = geo.GetConstructor(new[] { number, number }) ?? throw new MissingMethodException(geo.FullName, ".ctor");
        mode = F(state, "Mode"); sides = F(plan, "sides"); Type member = sides.FieldType.GetGenericArguments()[0];
        sideId = F(member, "id", text); sideNations = F(member, "nations", typeof(List<string>)); baseNation = F(site, "nation", text);
        rangeNm = F(spec, "RangeNm", number); minRangeNm = F(spec, "MinRangeNm", number); speedKnots = F(spec, "SpeedKnots", number);
        nextId = M(state, "NextId", whole); ammoName = M(catalog, "AmmoName", text, text); colocated = M(plan, "ColocatedPort", site, site);
        countWeapons = M(D("Sim.Recaps"), "CountWeapons", typeof(void), state, catalog, text, text, whole, D("State.UnitHonours"));
        Type shown = D("Intel.SalvoView");
        view = M(shown, "Of", shown, state, catalog, salvo); fields = F(shown, "Fields", typeof(List<ValueTuple<string, string>>));
    }

    // "Launched by Uzhur silos, 0 ships", as DCM counts ships of a group.
    internal static void AfterView(object __2, object __result)
    {
        if (!On || __result == null || __2 == null) return;
        try
        {
            if ((int)group.GetValue(__2) == 0 || ((List<int>)hulls.GetValue(__2)).Count > 0) return;
            string by = name.GetValue(__2) as string;
            if (MissileSite.All.All(s => s.Name != by)) return;
            var rows = (List<ValueTuple<string, string>>)fields.GetValue(__result);
            int row = rows.FindIndex(r => r.Item1 == "Launched by");
            if (row >= 0) rows[row] = new ValueTuple<string, string>("Launched by", by);
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- What a side has ----------------------------------------------------

    // The side a country fights on now, null for a neutral one. Not kept: a
    // country can join during the campaign.
    internal static string SideOf(object state, string country)
    {
        foreach (object s in (IEnumerable)sides.GetValue(WorldNuclear.Definition(state)))
            if (((List<string>)sideNations.GetValue(s)).Contains(country)) return sideId.GetValue(s) as string;
        return null;
    }

    internal static List<MissileSite> Of(object state, string of) => MissileSite.All.Where(s => SideOf(state, s.Nation) == of).ToList();
    internal static int Left(object state, MissileSite s) => WorldNuclear.Rules(state) is NuclearRules rules ? Math.Max(0, s.Missiles - rules.FiredFrom(s.Id) - rules.LostAt(s.Id)) : 0;

    internal static DateTime? Shut(object state, MissileSite s) => WorldNuclear.Rules(state)?.ShutUntil(s.Id, WorldNuclear.Now(state));

    // When a side's struck sites can fire again, null if none of them holds missiles.
    internal static DateTime? Again(object state, string of) => !On ? null : Of(state, of).Where(s => Left(state, s) > 0).Select(s => Shut(state, s)).Where(t => t != null).Min();

    // Whether a side has any left to fire.
    internal static bool Any(object state, string of)
    {
        if (!On) return false;
        try { return Of(state, of).Any(s => Left(state, s) > 0); }
        catch (Exception ex) { Stop(ex); return false; }
    }

    private static bool Reaches(object spec, double nm) => spec != null && nm <= (double)rangeNm.GetValue(spec) && nm >= (double)minRangeNm.GetValue(spec);

    private static double Miles(object state, MissileSite s, object b)
    {
        object to = WorldNuclear.Position(state, b);
        return WorldScore.Miles(s.Lat, s.Lon, (double)lat.GetValue(to), (double)lon.GetValue(to));
    }

    // A missile site as a target.
    private static double Between(MissileSite s, MissileSite at) => WorldScore.Miles(s.Lat, s.Lon, at.Lat, at.Lon);

    // ---- A launch -------------------------------------------------------------

    // For an AI side: at the first of the targets that a site reaches, from the
    // site with the most missiles left. Returns the missiles fired.
    internal static int Answer(object sim, object state, string of, List<object> targets, int missiles)
    {
        if (!On) return 0;
        try
        {
            object catalog = WorldNuclear.Catalog(sim);
            var ready = Of(state, of).Where(s => Left(state, s) > 0 && Shut(state, s) == null).OrderByDescending(s => Left(state, s)).ThenBy(s => s.Id, StringComparer.Ordinal)
                .Select(s => new KeyValuePair<MissileSite, object>(s, WorldNuclear.Spec(catalog, s.Round))).ToList();
            // Every second strike goes for a missile site of the other side: the
            // one with the most left that nothing is flying to.
            if (MissileSiteStrikes.On && WorldNuclear.Rules(state).TurnsOf(of) % 2 == 1)
            {
                var under = new HashSet<int>(WorldNuclear.Salvos(state).Cast<object>().Select(x => (int)siteOrder.GetValue(x)));
                foreach (var target in Of(state, CampaignScore.Other(of)).Where(x => Left(state, x) > 0 && !under.Contains(x.Order)).OrderByDescending(x => Left(state, x)).ThenBy(x => x.Id, StringComparer.Ordinal))
                    foreach (var s in ready)
                        if (Reaches(s.Value, Between(s.Key, target)))
                        {
                            int n = Math.Min(missiles, Left(state, s.Key));
                            Launch(catalog, state, of, s.Key, s.Value, null, target, n);
                            Turned(state, of);
                            WorldNuclear.Warn(state, n, target.Name);
                            return n;
                        }
            }
            foreach (object b in targets)
                foreach (var s in ready)
                    if (Reaches(s.Value, Miles(state, s.Key, b)))
                    {
                        int n = Math.Min(missiles, Left(state, s.Key));
                        Launch(catalog, state, of, s.Key, s.Value, b, null, n);
                        Turned(state, of);
                        WorldNuclear.Warn(state, n, WorldNuclear.Name(b));
                        return n;
                    }
        }
        catch (Exception ex) { Stop(ex); }
        return 0;
    }

    private static void Turned(object state, string of) => WorldScore.Change(state, score => score.Nuclear.Turns[of] = score.Nuclear.TurnsOf(of) + 1);

    // At a base, or at a missile site.
    private static void Launch(object catalog, object state, string of, MissileSite s, object spec, object b, MissileSite target, int n)
    {
        object to = target != null ? place.Invoke(new object[] { target.Lat, target.Lon }) : WorldNuclear.Position(state, b), start = place.Invoke(new object[] { s.Lat, s.LonFor((double)lon.GetValue(to)) }), salvo = Activator.CreateInstance(salvoType, true), end = Activator.CreateInstance(routeType, true);
        double knots = (double)speedKnots.GetValue(spec);
        id.SetValue(salvo, nextId.Invoke(state, null)); name.SetValue(salvo, s.Name); side.SetValue(salvo, of); nation.SetValue(salvo, s.Nation);
        position.SetValue(salvo, start); from.SetValue(salvo, start); at.SetValue(salvo, WorldNuclear.Now(state)); speed.SetValue(salvo, knots > 0 ? knots : 500);
        weapon.SetValue(salvo, s.Round); count.SetValue(salvo, n);
        if (target != null) siteOrder.SetValue(salvo, target.Order); else baseOf.SetValue(salvo, WorldNuclear.Id(b));
        // A number of its own where a ship's group would be: DCM then reports a
        // missile strike, not an air raid, and looks for no ship to credit.
        group.SetValue(salvo, nextId.Invoke(state, null)); his.SetValue(salvo, WorldNuclear.Player(state, of));
        point.SetValue(end, to); ((IList)route.GetValue(salvo)).Add(end);
        WorldScore.Change(state, score => score.Nuclear.Fire(s.Id, n));
        WorldNuclear.Salvos(state).Add(salvo);
        countWeapons.Invoke(null, new[] { state, catalog, of, s.Round, n, null });
    }

    // ---- The page -----------------------------------------------------------------

    private static MissileOrder Order(object state)
    {
        if (!ReferenceEquals(orderOf, state)) { orderOf = state; order = new MissileOrder(); }
        return order;
    }

    // Changes with whatever the page shows.
    internal static string Signature(object state)
    {
        if (!On || state == null || !(WorldNuclear.Rules(state) is NuclearRules rules)) return "";
        var o = Order(state);
        return string.Join(",", rules.Released.Keys.OrderBy(k => k, StringComparer.Ordinal)) + "|" + string.Join(",", rules.Fired.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + p.Value)) + "|" +
            string.Join(",", rules.Lost.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + p.Value)) + "|" + string.Join(",", MissileSite.All.Where(s => Shut(state, s) != null).Select(s => s.Id + rules.Shut[s.Id].Ticks)) + "|" + NuclearAuthority.May(state) + "|" + o.Releasing + "|" +
            o.Site + "|" + o.Base + "|" + o.Missiles + "|" + o.Armed + "|" + o.Said + "|" + string.Concat(WorldNuclear.Owners(state));
    }

    internal const string Key = "nuclear";

    // Its line among the orders, or null where these missiles are switched off.
    internal static PageOrder Entry(object sim, object state, string of)
    {
        if (state == null || !On || !(WorldNuclear.Rules(state) is NuclearRules rules)) return null;
        if (PageOrders.Open != Key) { var o = Order(state); o.Armed = o.Releasing = false; o.Said = null; } // nothing stays armed behind a closed page
        bool open = rules.Open(of);
        return new PageOrder { Key = Key, Title = "Nuclear missiles", Note = (open ? "Ours are released" : "Ours are locked") + (rules.Open(CampaignScore.Other(of)) ? ", the enemy's are released" : ", the enemy's are locked"),
            Lock = Closed(state) == null ? null : (NuclearAuthority.Words(state) ?? "not in a Career") + (open ? "" : ", when released"),
            Draw = v =>
            {
                v.Notes[0] = "The enemy answers a nuclear strike in kind. The first use costs score, war will and the goodwill of neutral countries.";
                v.Notes[1] = "Missiles aboard submarines are fired from the submarine's own orders menu.";
                v.AddCard("Our nuclear missiles", open ? "Released" : "Locked");
                v.AddCard("The enemy's", rules.Open(CampaignScore.Other(of)) ? "Released" : "Locked", null, 1);
                if (!Page(sim, state, of, v, out string reason)) v.AddDetail(CostLineKind.Body, reason);
            } };
    }

    // False with the reason where there is no such page.
    internal static bool Page(object sim, object state, string of, CampaignCosts.CostView v, out string reason)
    {
        reason = "Nuclear rules apply in Global Command Operations only.";
        if (state == null || !(WorldNuclear.Rules(state) is NuclearRules rules)) return false;
        reason = "Land-based missiles are switched off, or could not be read.";
        if (!On) return false;
        try
        {
            object catalog = WorldNuclear.Catalog(sim);
            string enemy = CampaignScore.Other(of);
            MissileOrder.Silo Silo(MissileSite s)
            {
                object spec = WorldNuclear.Spec(catalog, s.Round);
                return new MissileOrder.Silo { Site = s, Missile = (string)ammoName.Invoke(catalog, new object[] { s.Round }), Left = Left(state, s), Lost = rules.LostAt(s.Id), Shut = Shut(state, s), From = (double)minRangeNm.GetValue(spec), To = (double)rangeNm.GetValue(spec) };
            }
            var p = new MissileOrder.Picture
            {
                Open = rules.Open(of), EnemyOpen = rules.Open(enemy), Rules = WorldNuclear.Report(state, of).Where(l => l[0] != '#').ToList(),
                Ours = Of(state, of).Select(Silo).ToList(), Theirs = Of(state, enemy).Select(Silo).ToList(),
                Closed = Closed(state), Struck = MissileSiteStrikes.On,
                Release = rules.Open(of) || !NuclearAuthority.May(state) || !WorldNuclear.Armed(state, of) ? (Func<string>)null : () => Release(state, of),
                Reach = s =>
                {
                    object spec = WorldNuclear.Spec(catalog, s.Round);
                    return Targets(state, enemy).Select(b => new MissileOrder.Target { Id = WorldNuclear.Id(b), Name = WorldNuclear.Name(b), Country = baseNation.GetValue(b) as string ?? "", Nm = Miles(state, s, b) })
                        .Concat(!MissileSiteStrikes.On ? new MissileOrder.Target[0] : Of(state, enemy).Where(x => Left(state, x) > 0).Select(x => new MissileOrder.Target { Id = SitePrefix + x.Id, Name = x.Name + " (missile site)", Country = x.Nation, Nm = Between(s, x) }))
                        .Where(t => Reaches(spec, t.Nm)).OrderBy(t => WorldSidesRules.Name(t.Country), StringComparer.Ordinal).ThenBy(t => !t.Id.StartsWith(SitePrefix, StringComparison.Ordinal)).ThenBy(t => t.Name, StringComparer.Ordinal).ToList();
                }
            };
            Order(state).Page(p, v, (s, b, n) => Fire(sim, state, of, s, b, n));
            return true;
        }
        catch (Exception ex) { Stop(ex); return false; }
    }

    private static string Closed(object state) => mode.GetValue(state).ToString() == "TheatreCommander" || NuclearAuthority.May(state) ? null :
        "The missile forces are not under your command" + (NuclearAuthority.Words(state) is string rank ? ": they come with the rank of " + rank + "." : " in a Career.");

    // The first use, ordered by a commander of high enough rank.
    internal static string Release(object state, string of)
    {
        try
        {
            if (NuclearRules.Never || !NuclearAuthority.May(state) || !(WorldNuclear.Rules(state) is NuclearRules rules) || rules.Open(of)) return "The order was refused.";
            WorldScore.Change(state, score => score.Nuclear.Release(of, NuclearRules.Ordered, WorldNuclear.Now(state)));
            WorldNuclear.Notice(state, "You have released our nuclear missiles. " + WorldNuclear.How(state, of) + ".");
            return "Our nuclear missiles are released.";
        }
        catch (Exception ex) { Stop(ex); return "The order could not be given."; }
    }

    // A port and its airfield are one target, as in DCM's own strike menu.
    private static IEnumerable<object> Targets(object state, string enemy)
    {
        object plan = WorldNuclear.Definition(state);
        return WorldNuclear.Bases(state).Where(b => WorldNuclear.Owner(state, b) == enemy && colocated.Invoke(plan, new[] { b }) == null);
    }

    // The player's order, checked again at the moment it is given.
    internal static string Fire(object sim, object state, string of, MissileSite s, string target, int n)
    {
        try
        {
            var site = MissileSiteStrikes.On && target.StartsWith(SitePrefix, StringComparison.Ordinal) ? MissileSite.Of(target.Substring(SitePrefix.Length)) : null;
            object catalog = WorldNuclear.Catalog(sim), spec = WorldNuclear.Spec(catalog, s.Round), b = site != null ? null : Targets(state, CampaignScore.Other(of)).FirstOrDefault(x => WorldNuclear.Id(x) == target);
            if (!On || Closed(state) != null || WorldNuclear.Rules(state)?.Open(of) != true || SideOf(state, s.Nation) != of) return "The order was refused: our nuclear missiles are locked.";
            if (site == null ? b == null : SideOf(state, site.Nation) != CampaignScore.Other(of)) return "The order was refused: that target is no longer the enemy's.";
            string where = site?.Name ?? WorldNuclear.Name(b);
            if (n < 1 || n > Left(state, s)) return "The order was refused: " + s.Name + " has not that many missiles left.";
            if (Shut(state, s) is DateTime until) return "The order was refused: " + s.Name + " is out of action until " + MissileSite.At(until) + ".";
            if (!Reaches(spec, site != null ? Between(s, site) : Miles(state, s, b))) return "The order was refused: " + where + " is out of reach.";
            Launch(catalog, state, of, s, spec, b, site, n);
            string words = n + (n == 1 ? " missile" : " missiles") + " launched at " + where;
            WorldNuclear.Notice(state, s.Name + ": " + words + ". The map shows " + (n == 1 ? "it" : "them") + " on the way.");
            return words + ". The enemy will answer.";
        }
        catch (Exception ex) { Stop(ex); return "The order could not be given."; }
    }
}
