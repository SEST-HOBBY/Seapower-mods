using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

// GCO's ship prices (WorldHullPrices) on the real DynamicCampaignMod.dll with
// the shipped GCO campaign, no Unity. DCM prices the same ships before and
// after the hooks:
// 1. a hull of 1 point costs a quarter of the ship's standard weapons, or three
//    times her value; a hull DCM asks more for keeps its price; another
//    campaign's ships keep theirs;
// 2. a change between two fits costs what it did, and a ship taken out of
//    service pays what it did, whatever is left of her weapons;
// 3. the points for ships at the start buy no fewer of those ships than before,
//    air and submarine starts and other campaigns keep theirs, and DCM's own
//    check of a chosen force goes by the new figures;
// 4. after a fault both the prices and the points are DCM's again.
// The ships are stand-ins with one weapon each; those named after a class have the
// prices seen in the game (integration/world-sandbox/hull-prices-seen.tsv).
// Usage: WorldHullPricesTests <flat refs> <SEST.RuntimeFixes.dll> <DynamicCampaignMod.dll> <campaign.json>
static class WorldHullPricesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static Assembly dcm, rt;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static void Same(object is_, object should, string why) => Check(Equals(is_, should), why + ": " + is_ + ", should be " + should);
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static object Get(object value, string name) => value.GetType().GetField(name, All).GetValue(value);
    static void Set(object value, string name, object to) => value.GetType().GetField(name, All).SetValue(value, to);
    static object New(string type) => Activator.CreateInstance(T(type), true);
    static object Call(object on, string method, params object[] args)
    {
        var type = on as Type ?? on.GetType();
        var m = type.GetMethods(All).Single(x => x.Name == method && x.GetParameters().Length == args.Length &&
            x.GetParameters().Zip(args, (p, a) => a == null ? !p.ParameterType.IsValueType : p.ParameterType.IsInstanceOfType(a)).All(ok => ok));
        try { return m.Invoke(on is Type ? null : on, args); }
        catch (TargetInvocationException ex) { throw new Exception(method + ": " + ex.InnerException, ex.InnerException); }
    }

    // Hands DCM the ships made here; any other unit is a small one without weapons.
    sealed class Units : RealProxy
    {
        internal readonly Dictionary<string, object> Ships = new Dictionary<string, object>();
        internal Units() : base(T("Core.Data.IUnitCatalog")) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            var method = (MethodInfo)call.MethodBase;
            string unit = call.InArgs.Length > 0 ? call.InArgs[0] as string ?? "" : "";
            object value;
            switch (method.Name)
            {
                case "Ship": if (!Ships.TryGetValue(unit, out value)) Ships[unit] = value = Ship(unit, 100, new[] { 0 }); break;
                case "Aircraft": value = New("Core.Data.AircraftSpec"); Set(value, "IniName", unit); Set(value, "CostValue", 50.0); break;
                case "DisplayName": case "AmmoName": value = unit; break;
                case "IsSubmarine": value = unit.Contains("_ssn"); break;
                default: value = method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null; break;
            }
            return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
        }
    }

    // A ship of this campaign value whose fits carry weapons worth so many points (0: a fit DCM cannot take apart).
    static object Ship(string unit, double value, int[] fits)
    {
        object spec = New("Core.Data.ShipSpec");
        Set(spec, "IniName", unit); Set(spec, "Value", value); Set(spec, "IsMobile", true);
        for (int i = 0; i < fits.Length; i++)
        {
            string fit = i == 0 ? "Default" : "Fit" + i;
            object loadout = New("Core.Data.ShipLoadout");
            Set(loadout, "Name", fit);
            ((IList)Get(spec, "Loadouts")).Add(loadout);
            if (fits[i] == 0) continue;
            object pool = New("Core.Data.StorePool");
            Set(pool, "Id", "vls"); Set(pool, "Cells", 100);
            ((List<(string, int)>)Get(pool, "Standard")).Add(("round", 100));
            object pools = Activator.CreateInstance(typeof(List<>).MakeGenericType(pool.GetType()));
            ((IList)pools).Add(pool);
            ((IDictionary)Get(spec, "Pools"))[fit] = pools;
            ((Dictionary<string, Dictionary<string, double>>)Get(spec, "LoadoutRoundPrice"))[fit] = new Dictionary<string, double> { ["round"] = fits[i] / 100.0 };
            ((Dictionary<string, int>)Get(loadout, "Ammo"))["round"] = 100;
        }
        if (fits[0] > 0) ((Dictionary<string, int>)Get(spec, "Ammo"))["round"] = 100;
        if (unit == "ticonderoga_1983") ((Dictionary<string, int>)Get(spec, "LoadoutCost"))["Default"] = 241;
        return spec;
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        Run(Path.GetFullPath(args[3]));
    }

    // name, campaign value, weapons of each fit, the hull's price in the usual fit
    static readonly (string Unit, double Value, int[] Fits, int Hull)[] Fleet =
    {
        ("burke_f3_125", 245, new[] { 1280 }, 320),
        ("burke_f1", 233, new[] { 497 }, 124),
        ("burke_two_fits", 245, new[] { 884, 1772 }, 221),
        ("la_111e_ssn", 195, new[] { 1571 }, 393),
        ("bunker_hill_111e", 243, new[] { 5282 }, 729),        // three times her value
        ("ticonderoga_1983", 243, new[] { 361 }, 123),         // 241 dearer in this fit: DCM's own price stands
        ("boat", 40, new[] { 36 }, 9),
        ("mixed_fits", 245, new[] { 100, 1200 }, 145),         // dear hull in one fit, 1 point in the other
        ("sealed_fit", 245, new[] { 1280, 0 }, 320),           // a second fit DCM cannot take apart
        ("unarmed", 100, new[] { 0 }, 100),
    };

    static void Run(string file)
    {
        var rule = rt.GetType("Sest.RuntimeFixes.WorldHullPrices", true);
        if (dcm.GetType("DynamicCampaignMod.Core.Sim.StartWords", false) == null)
        {
            // Before 1.0.7: the start page's sentence about the points is made elsewhere, so nothing is changed there.
            bool refused = false;
            try { Call(rule, "Bind", dcm); } catch { refused = true; }
            Check(refused, "nothing is hooked unless every part is there");
            Console.WriteLine("GCO ship prices: this Dynamic Campaign Mod is older than 1.0.7 and keeps its own prices; " + checks + " check passed");
            return;
        }
        Type yardsType = T("Core.Sim.Shipyards"), starts = T("Core.Sim.CareerStarts"), words = T("Core.Sim.StartWords"), definitionType = T("Core.Data.CampaignDefinition"), catalogType = T("Game.Units.UnitCatalog");
        string json = File.ReadAllText(file);
        object Read(string id) => definitionType.GetMethod("FromText", All).Invoke(null, new object[] { id == null ? json : json.Replace("\"sest.world_sandbox_2028.regional\"", "\"" + id + "\""), file, null, null });

        // ---- DCM's own figures first
        object plain = Read(null);
        Same(Get(plain, "id"), "sest.world_sandbox_2028.regional", "the shipped campaign");
        object[] all = ((IEnumerable)Get(Get(plain, "careerStarts"), "starts")).Cast<object>().ToArray();
        int points = (int)Call(starts, "Budget", plain);
        object Start(object definition, string kind) => ((IEnumerable)Get(Get(definition, "careerStarts"), "starts")).Cast<object>().First(s => Get(s, "kind").ToString() == kind && ((List<string>)Get(s, "nations")).Contains("US"));
        int Points(object definition, string kind) => (int)Call(starts, "Budget", definition, Start(definition, kind));
        string Words(object definition, string kind) => (string)Call(words, "YouGet", definition, Start(definition, kind));
        int air = Points(plain, "Air");
        Same(Points(plain, "Tf"), points, "DCM gives every ship start the same points");

        // What DCM asks and pays for every ship here, in one list of units made for this campaign.
        (Units units, object yards, object catalog) Yard(object definition)
        {
            var units = new Units();
            object unity = units.GetTransparentProxy();
            object state = New("Core.State.CampaignState");
            Set(state, "Definition", definition);
            object game = catalogType.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { 2028, null, Get(definition, "values"), null, null });
            foreach (var ship in Fleet)
            {
                object spec = Ship(ship.Unit, ship.Value, ship.Fits);
                // DCM's own last step for a unit; "civ_" ends it before it opens the unit's file.
                Call(game, "AddPools", spec, "civ_" + ship.Unit);
                units.Ships[ship.Unit] = spec;
            }
            return (units, yardsType.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { state, unity }), unity);
        }
        object Entry(string unit) { object e = New("Core.Data.CatalogueEntry"); Set(e, "unit", unit); Set(e, "side", "blue"); return e; }
        string Fit(int i) => i == 0 ? "Default" : "Fit" + i;
        int Hull(object yards, string unit, int fit) => (int)Call(yards, "EmptyCostOf", Entry(unit), Fit(fit));
        int Price(object yards, string unit, int fit) => (int)Call(yards, "ShipCostOf", Entry(unit), Fit(fit), null);
        int Worth(object yards, string unit, int fit) => (int)Call(yards, "WorthOf", Entry(unit), Fit(fit), null);
        int Pays(object yards, string unit, int fit, int rounds)
        {
            object hull = New("Core.State.Hull");
            Set(hull, "UnitIni", unit); Set(hull, "Loadout", Fit(fit)); if (rounds > 0) ((Dictionary<string, int>)Get(hull, "Ammo"))["round"] = rounds;
            return (int)Call(yards, "DecommissionPoints", hull, "blue");
        }
        Dictionary<string, int> Figures(object yards)
        {
            var figures = new Dictionary<string, int>();
            foreach (var ship in Fleet)
                for (int i = 0; i < ship.Fits.Length; i++)
                {
                    figures["hull " + ship.Unit + i] = Hull(yards, ship.Unit, i);
                    figures["price " + ship.Unit + i] = Price(yards, ship.Unit, i);
                    figures["worth " + ship.Unit + i] = Worth(yards, ship.Unit, i);
                    foreach (int rounds in new[] { 0, 1, 40, 100 }) figures["pays " + ship.Unit + i + " " + rounds] = Pays(yards, ship.Unit, i, rounds);
                }
            return figures;
        }
        var before = Figures(Yard(plain).yards);
        Same(before["hull burke_f3_1250"], 1, "the fault: a new destroyer's hull at 1 point");
        Same(before["price burke_f3_1250"], 1281, "and her price as seen in the game");
        Same(before["hull ticonderoga_19830"], 123, "an old cruiser's hull");
        Same(before["price ticonderoga_19830"], 484, "and her price as seen in the game");

        // ---- the hooks
        Call(rule, "Bind", dcm);
        Call(rule, "Hook");
        var stopped = rule.GetField("stopped", All);
        object gco = Read(null), lineup = Read("sest.world_sandbox_2028.sides.test"), other = Read("north-atlantic-1985");
        foreach (object definition in new[] { gco, lineup })
        {
            var (units, yards, catalog) = Yard(definition);
            var after = Figures(yards);
            foreach (var ship in Fleet)
            {
                Same(after["hull " + ship.Unit + 0], ship.Hull, ship.Unit + ": the hull");
                for (int i = 0; i < ship.Fits.Length; i++)
                {
                    string at = ship.Unit + i;
                    Check(after["hull " + at] >= before["hull " + at], at + ": never cheaper");
                    int more = after["hull " + at] - before["hull " + at];
                    Same(after["price " + at], before["price " + at] + more, at + ": the price is the hull and the weapons as before");
                    Same(after["worth " + at], before["worth " + at] + more, at + ": and so is what a refit counts with");
                    if (ship.Fits[i] == 0) Same(more, 0, at + ": a fit DCM cannot take apart keeps its price");
                }
            }
            Same(after["worth burke_two_fits1"] - after["worth burke_two_fits0"], before["worth burke_two_fits1"] - before["worth burke_two_fits0"], "a refit between two fits costs what it did");
            Same(after["hull burke_two_fits1"], 221, "one hull price in every fit");
            Same(after["hull mixed_fits1"], 25, "a hull at 1 point in one fit only goes by the usual fit's weapons");
            foreach (var paid in before.Where(f => f.Key.StartsWith("pays "))) Same(after[paid.Key], paid.Value, paid.Key + ": points for a ship taken out of service");
            Same(Hull(yards, "burke_f3_125", 0), 320, "and the prices are the new ones again afterwards");
            Same((int)Call(yardsType, "EmptyCostOf", catalog, Entry("burke_f3_125")), 320, "the start page's question gets the same answer");

            // ---- the start of a Career
            int now = Points(definition, "Tf");
            Same(now, 4375, "points for ships, up from " + points);
            Same(Points(definition, "Air"), air, "points for squadrons");
            Same(Points(definition, "Sub"), points, "a submarine start");
            Same((int)Call(starts, "Budget", definition), points, "the campaign's own figure");
            Check(Words(definition, "Tf") == "4375 points for ships", "the start page's sentence: " + Words(definition, "Tf"));
            Check(Words(definition, "Air").StartsWith(air + " points for squadrons") && Words(definition, "Sub").EndsWith("free"), "the other two sentences are DCM's");
            object start = Start(definition, "Tf"), pick = Activator.CreateInstance(starts.GetNestedType("Pick", All), true);
            var chosen = (IList)Get(pick, "Units");
            string ddg = ((IEnumerable)Call(starts, "Catalogue", definition, catalog, "US")).Cast<object>().Where(c => !(bool)Get(c, "Submarine")).Select(c => (string)Get(c, "Unit")).First();
            object real = Ship(ddg, 241, new[] { 831 });         // a Flight IIA destroyer: 832 points in DCM
            Call(catalogType.GetConstructors(All).Single(c => !c.IsStatic).Invoke(new[] { 2028, null, Get(definition, "values"), null, null }), "AddPools", real, "civ_" + ddg);
            units.Ships[ddg] = real;
            for (int i = 0; i < 4; i++) chosen.Add(ddg);
            Same((int)Call(starts, "CostOf", definition, catalog, start, "US", pick), 4 * 1039, "four new destroyers");
            Check(4 * 832 <= points && 4 * 1039 <= now, "are in reach as they were");
            chosen.Add(ddg);
            Check(5 * 832 > points && (int)Call(starts, "CostOf", definition, catalog, start, "US", pick) > now, "and a fifth is not, as before");
        }
        // Any ship at 1 point so far: the start buys no fewer of them.
        var hullPrice = rule.GetMethod("HullPrice", All);
        for (int weapons = 20; weapons < points; weapons++)
        {
            int cost = weapons + (int)hullPrice.Invoke(null, new object[] { weapons, 1e6 });
            Check(4375 / cost >= points / (weapons + 1), "ships with weapons of " + weapons + " points: " + 4375 / cost + " instead of " + points / (weapons + 1));
        }

        // ---- another campaign, and a campaign read before the hooks
        var theirs = Figures(Yard(other).yards);
        Check(before.All(f => theirs[f.Key] == f.Value), "another campaign keeps every price");
        Same(Points(other, "Tf"), points, "and its points");
        Same(Words(other, "Tf"), points + " points for ships", "and its sentence");

        // ---- a fault leaves DCM's own prices and points together
        var last = Yard(gco).yards;
        Same(Hull(last, "burke_f3_125", 0), 320, "before the fault");
        var bound = rule.GetField("hasPools", All);
        object method = bound.GetValue(null);
        bound.SetValue(null, null);
        Same(Hull(last, "burke_f3_125", 0), 1, "a fault: DCM's price");
        Check((bool)stopped.GetValue(null) && Points(gco, "Tf") == points && Words(gco, "Tf") == points + " points for ships", "and DCM's points");
        bound.SetValue(null, method);
        Console.WriteLine("GCO ship prices: " + checks + " checks passed (hulls at 1 point now cost a quarter of their weapons, refits and decommissioning unchanged, " + points + " -> 4375 points for ships); no Unity, no PC gameplay claim.");
    }
}
