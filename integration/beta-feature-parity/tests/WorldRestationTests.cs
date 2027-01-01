using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

// GCO Career additions of 16 Dec 2026 against the Dynamic Campaign Mod image
// under review, with no Unity and nothing drawn:
// 1. WorldStartChart: the declutter rule, then every GCO start of every navy
//    charted as DCM's CareerSetupViewModel.ShowBrief charts it (its frame,
//    its eight nearest bases), run through the real postfix on a real
//    CareerSetupViewModel object: no kept base name crosses another or the
//    chosen start's own label.
// 2. WorldRestation: bound, its ReliefPost prefix installed, then a Career
//    state built from the shipped GCO campaign with DCM's own CommandTree.Sync.
//    The fly-out runs DCM's own Promotions.Relieve: the post changes to the
//    chosen group or field, the ships left behind keep their commander, rank
//    is kept, DCM files its Reassigned paper and service line, and the wait
//    and the refusals hold. Admiralty.FirstOrder is bound, not run here.
static class WorldRestationTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static StringWriter log;
    static TextWriter console;
    static Assembly dcm;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Type T(string name) => dcm.GetType("DynamicCampaignMod." + name, true);
    static object Get(object value, string name)
    {
        Type t = value as Type ?? value.GetType();
        object target = value is Type ? null : value;
        var f = t.GetField(name, All);
        if (f != null) return f.GetValue(target);
        var p = t.GetProperty(name, All);
        if (p != null) return p.GetValue(target, null);
        throw new MissingMemberException(t.FullName, name);
    }
    static void Set(object value, string name, object data)
    {
        Type t = value as Type ?? value.GetType();
        object target = value is Type ? null : value;
        var f = t.GetField(name, All);
        if (f != null) { f.SetValue(target, data); return; }
        t.GetProperty(name, All).GetSetMethod(true).Invoke(target, new[] { data });
    }
    static object Call(object value, string method, Type[] types, params object[] args)
    {
        Type type = value as Type ?? value.GetType();
        var m = type.GetMethod(method, All, null, types, null) ?? throw new MissingMethodException(type.FullName, method);
        try { return m.Invoke(value is Type ? null : value, args); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }
    }
    static int Lines(string text) => log.ToString().Split('\n').Count(l => l.Contains(text));

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        string gco = Path.GetFullPath(args[3]);
        console = Console.Out;
        log = new StringWriter();
        Console.SetOut(log);
        string summary;
        try
        {
            object definition = Call(T("Core.Data.CampaignDefinition"), "Load", new[] { typeof(string) }, gco);
            Check((string)Get(definition, "id") == "sest.world_sandbox_2028.regional", "The shipped GCO campaign loads with DCM's own loader");
            summary = Chart(rt, definition) + "; " + Restation(rt, definition);
        }
        finally { Console.SetOut(console); }
        if (Environment.GetEnvironmentVariable("SEST_RESTATION_LOG") == "1") Console.Write(log.ToString());
        Console.WriteLine("World restation and start chart: " + checks + " checks passed against Dynamic Campaign Mod " + dcm.GetName().Version.ToString(3) + " (" + summary + "); no Unity, nothing drawn, no PC gameplay claim.");
    }

    // ---- 1. The start chart -------------------------------------------

    static double[] Box(double l, double t, string name) => new[] { l + 17, t - 3, l + 17 + name.Length * 8.4, t + 17 };
    static bool Cross(double[] a, double[] b) => Math.Min(a[2], b[2]) - Math.Max(a[0], b[0]) > 0 && Math.Min(a[3], b[3]) - Math.Max(a[1], b[1]) > 0;

    static string Chart(Assembly rt, object definition)
    {
        var chart = rt.GetType("Sest.RuntimeFixes.WorldStartChart", true);
        Func<double[], double[], string[], double[], int[]> declutter = (l, t, n, c) => (int[])Call(chart, "Declutter", new[] { typeof(double[]), typeof(double[]), typeof(string[]), typeof(double[]) }, l, t, n, c);
        // The rule.
        Check(declutter(new[] { 100.0, 400.0 }, new[] { 100.0, 100.0 }, new[] { "Karlskrona", "Ronneby" }, null).SequenceEqual(new[] { 0, 0 }), "Far apart, both names stay");
        Check(declutter(new[] { 100.0, 104.0 }, new[] { 100.0, 102.0 }, new[] { "Karlskrona", "Ronneby" }, null).SequenceEqual(new[] { 0, 2 }), "A square on a kept square is left out");
        Check(declutter(new[] { 100.0, 60.0 }, new[] { 100.0, 110.0 }, new[] { "Karlskrona", "Ronneby" }, null).SequenceEqual(new[] { 0, 1 }), "A name across a nearer base's name loses its name and keeps its square");
        Check(declutter(new[] { 100.0, 100.0 }, new[] { 100.0, 130.0 }, new[] { "Karlskrona", "Ronneby" }, null).SequenceEqual(new[] { 0, 0 }), "One line apart, both names stay");
        Check(declutter(new[] { 250.0 }, new[] { 350.0 }, new[] { "Taranto" }, new[] { 300.0, 300.0, 20.0 }).SequenceEqual(new[] { 1 }), "A name across the chosen start's own label loses its name");
        Check(declutter(new[] { 300.0 }, new[] { 365.0 }, new[] { "Taranto" }, new[] { 300.0, 300.0, 20.0 }).SequenceEqual(new[] { 2 }), "A square on the chosen start's own label is left out");
        Check(declutter(new[] { 100.0, 150.0 }, new[] { 100.0, 100.0 }, new[] { "Karlskrona", "Ronneby" }, null).SequenceEqual(new[] { 0, 2 }), "A square on a nearer base's name is left out");
        Check(declutter(new[] { 100.0, 100.0, 400.0 }, new[] { 100.0, 130.0, 100.0 }, new[] { "Karlskrona", "", "Faslane" }, null).SequenceEqual(new[] { 0, 0, 0 }), "A base with no name crosses nothing");

        // Dynamic Campaign Mod 1.0.7 rebuilt its start pages: the Start page
        // draws its own map of the starts (StartChart, StartPainter) and the
        // list this fix thinned (CareerSetupViewModel.ChartBases) is gone. The
        // fix is withheld there by name (data/dcm-images.json), or on a version not
        // listed by its contract (data/dcm-contracts.json), and must say so
        // before it looks for any member.
        if (dcm.GetType("DynamicCampaignMod.UI.Start.ChartBase", false) == null)
        {
            string refused = null;
            try { Call(chart, "Bind", new[] { typeof(Assembly) }, dcm); }
            catch (InvalidOperationException e) { refused = e.Message; }
            Check(refused != null && (refused.StartsWith("the GCO start chart labels is not carried over to Dynamic Campaign Mod ") || refused.Contains(" and does not fit it: ")) &&
                  dcm.GetType("DynamicCampaignMod.UI.Start.StartChart", false) != null,
                  "On an image without ChartBase the start chart fix stands down by name and DCM's own StartChart is there: " + refused);
            if (refused.Contains("not carried over"))
            {
                Call(chart, "Install", new[] { typeof(Assembly) }, dcm);
                Check(Lines("GCO start chart labels: not needed there") == 1 && Lines("start chart labels unavailable") == 0, "The log says the fix is not needed there, not that it is missing");
            }
            return "8 declutter rules; start chart fix withheld on this image (DCM draws its own start map)";
        }

        // The real postfix, on every GCO start as DCM charts it.
        Call(chart, "Bind", new[] { typeof(Assembly) }, dcm);
        var view = T("UI.Start.CareerSetupViewModel");
        var chartBase = T("UI.Start.ChartBase");
        var pinType = T("UI.Start.StartPin");
        var map = T("Core.Sim.StartMap");
        var starts = T("Core.Sim.CareerStarts");
        var geo = T("Core.Geo.GeoPoint");
        var tuple = typeof(ValueTuple<double, double>);
        var after = chart.GetMethod("AfterShowBrief", All);
        int charts = 0, before = 0, left = 0, unnamed = 0, dropped = 0;
        string worst = "";
        foreach (string nation in ((IEnumerable)Call(starts, "Nations", new[] { definition.GetType() }, definition)).Cast<string>())
        {
            var list = ((IEnumerable)Call(starts, "For", new[] { definition.GetType(), typeof(string) }, definition, nation)).Cast<object>().ToList();
            string side = (string)Get(Call(starts, "SideOf", new[] { definition.GetType(), typeof(string) }, definition, nation), "id");
            var points = new List<ValueTuple<double, double>>();
            foreach (var s in list)
            {
                var at = Call(map, "PointOf", new[] { definition.GetType(), s.GetType() }, definition, s);
                if (at != null) points.Add((ValueTuple<double, double>)at);
            }
            object frame = Call(map, "ChartFrame", new[] { typeof(IEnumerable<ValueTuple<double, double>>), Get(definition, "bounds").GetType(), typeof(int), typeof(int), typeof(int) },
                points, Get(definition, "bounds"), 1000, 690, 0);
            Func<double, double, ValueTuple<double, double>> place = (lat, lon) =>
                (ValueTuple<double, double>)Call(map, "Place", new[] { frame.GetType(), typeof(double), typeof(double), typeof(int), typeof(int) }, frame, lat, lon, 1000, 690);
            foreach (var s in list)
            {
                var at = Call(map, "PointOf", new[] { definition.GetType(), s.GetType() }, definition, s);
                if (at == null) continue;
                var p = (ValueTuple<double, double>)at;
                object vm = FormatterServices.GetUninitializedObject(view);
                Set(vm, "_campaign", definition);
                var bases = (IList)Activator.CreateInstance(typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(chartBase));
                var pins = (IList)Activator.CreateInstance(typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(pinType));
                view.GetField("<ChartBases>k__BackingField", All).SetValue(vm, bases);
                view.GetField("<Pins>k__BackingField", All).SetValue(vm, pins);
                object pin = Activator.CreateInstance(pinType, true);
                var xy = place(p.Item1, p.Item2);
                Set(pin, "Left", xy.Item1 - 12); Set(pin, "Top", xy.Item2 - 12); Set(pin, "Name", (string)Get(s, "name")); Set(pin, "_selected", true);
                pins.Add(pin);
                // DCM's ShowBrief: the side's bases nearest the start, on the chart, eight at most.
                object here = Activator.CreateInstance(geo, p.Item1, p.Item2);
                foreach (var b in ((IEnumerable)Get(definition, "bases")).Cast<object>().Where(b => (string)Get(b, "side") == side)
                    .OrderBy(b => (double)Call(geo, "DistanceNm", new[] { geo, geo }, Activator.CreateInstance(geo, (double)Get(b, "lat"), (double)Get(b, "lon")), here)))
                {
                    var bxy = place((double)Get(b, "lat"), (double)Get(b, "lon"));
                    if (bxy.Item1 < 10 || bxy.Item1 > 990 || bxy.Item2 < 10 || bxy.Item2 > 680) continue;
                    object cb = Activator.CreateInstance(chartBase, true);
                    Set(cb, "Left", bxy.Item1 - 6); Set(cb, "Top", bxy.Item2 - 6); Set(cb, "Name", (string)Get(b, "name"));
                    bases.Add(cb);
                    if (bases.Count >= 8) break;
                }
                var was = bases.Cast<object>().Select(b => ((double)Get(b, "Left"), (double)Get(b, "Top"), (string)Get(b, "Name"))).ToList();
                before += Crossings(was, xy, (string)Get(s, "name"));
                after.Invoke(null, new[] { vm });
                charts++;
                var now = bases.Cast<object>().Select(b => ((double)Get(b, "Left"), (double)Get(b, "Top"), (string)Get(b, "Name"))).ToList();
                int crossing = Crossings(now, xy, (string)Get(s, "name"));
                left += crossing;
                if (crossing > 0) worst = nation + " " + Get(s, "id") + " pin " + xy.Item1.ToString("0") + "," + xy.Item2.ToString("0") + ": " +
                    string.Join("; ", now.Select(n => n.Item3 + " @" + n.Item1.ToString("0") + "," + n.Item2.ToString("0")));
                Check(now.All(n => was.Any(w => w.Item1 == n.Item1 && w.Item2 == n.Item2 && (w.Item3 == n.Item3 || n.Item3 == ""))), "Only names are left off and squares left out; nothing moves (" + Get(s, "id") + ")");
                // The nearest base keeps its name unless it would print over the chosen start's own label.
                var pinLabel = new[] { xy.Item1 - Math.Min(240, ((string)Get(s, "name")).Length * 11) / 2.0, xy.Item2 + 50, xy.Item1 + Math.Min(240, ((string)Get(s, "name")).Length * 11) / 2.0, xy.Item2 + 74 };
                Check(now.Count >= 1 && (now[0].Item3 == was[0].Item3 || Cross(Box(was[0].Item1, was[0].Item2, was[0].Item3), pinLabel) || Cross(new[] { was[0].Item1, was[0].Item2, was[0].Item1 + 12, was[0].Item2 + 12 }, pinLabel)),
                      "The nearest base keeps its name unless it lies under the chosen start's label (" + Get(s, "id") + ")");
                unnamed += now.Count(n => n.Item3 == "" ) - was.Count(w => w.Item3 == "");
                dropped += was.Count - now.Count;
            }
        }
        Check(charts == 71, "All 71 GCO starts were charted (" + charts + ")");
        Check(before > 0, "DCM's own charts have base names across each other (" + before + " crossings), as the owner's screenshot shows");
        Check(left == 0, "After the postfix no kept base name crosses another, a kept square or the chosen start's label (" + worst + ")");

        // Another campaign's chart is never changed.
        object other = FormatterServices.GetUninitializedObject(view);
        object foreign = Activator.CreateInstance(definition.GetType(), true);
        Set(foreign, "id", "sest.test.other");
        Set(other, "_campaign", foreign);
        var otherBases = (IList)Activator.CreateInstance(typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(chartBase));
        view.GetField("<ChartBases>k__BackingField", All).SetValue(other, otherBases);
        view.GetField("<Pins>k__BackingField", All).SetValue(other, Activator.CreateInstance(typeof(System.Collections.ObjectModel.ObservableCollection<>).MakeGenericType(pinType)));
        for (int i = 0; i < 2; i++) { object cb = Activator.CreateInstance(chartBase, true); Set(cb, "Left", 100.0 + i); Set(cb, "Top", 100.0); Set(cb, "Name", "Base " + i); otherBases.Add(cb); }
        after.Invoke(null, new[] { other });
        Check(otherBases.Count == 2 && (string)Get(otherBases[1], "Name") == "Base 1", "Another campaign's chart keeps DCM's list exactly");
        return charts + " start charts: " + before + " name crossings in DCM's lists, " + unnamed + " names left off, " + dropped + " squares left out, 0 crossings left";
    }

    static int Crossings(List<(double, double, string)> bases, ValueTuple<double, double> pin, string pinName)
    {
        var label = new[] { pin.Item1 - Math.Min(240, pinName.Length * 11) / 2, pin.Item2 - 12 + 62, pin.Item1 + Math.Min(240, pinName.Length * 11) / 2, pin.Item2 - 12 + 86 };
        var named = bases.Where(b => b.Item3 != "").ToList();
        int n = 0;
        for (int i = 0; i < named.Count; i++)
        {
            var bi = Box(named[i].Item1, named[i].Item2, named[i].Item3);
            if (Cross(bi, label)) n++;
            for (int j = 0; j < i; j++) if (Cross(bi, Box(named[j].Item1, named[j].Item2, named[j].Item3))) n++;
            foreach (var b in bases) if (!ReferenceEquals(b.Item3, named[i].Item3) || b.Item1 != named[i].Item1)
                    if (Cross(bi, new[] { b.Item1, b.Item2, b.Item1 + 12, b.Item2 + 12 })) n++;
        }
        return n;
    }

    // ---- 2. Restationing --------------------------------------------

    sealed class FakeCatalog : System.Runtime.Remoting.Proxies.RealProxy
    {
        internal FakeCatalog(Type catalog) : base(catalog) { }
        public override System.Runtime.Remoting.Messaging.IMessage Invoke(System.Runtime.Remoting.Messaging.IMessage msg)
        {
            var call = (System.Runtime.Remoting.Messaging.IMethodCallMessage)msg;
            var m = (MethodInfo)call.MethodBase;
            object ret = null;
            string ini = call.InArgs.Length > 0 ? call.InArgs[0] as string : null;
            if (m.Name == "IsSubmarine") ret = ini != null && ini.Contains("_ss");
            else if (m.ReturnType.IsValueType && m.ReturnType != typeof(void)) ret = Activator.CreateInstance(m.ReturnType);
            return new System.Runtime.Remoting.Messaging.ReturnMessage(ret, null, 0, call.LogicalCallContext, call);
        }
    }

    static string Restation(Assembly rt, object definition)
    {
        var hook = rt.GetType("Sest.RuntimeFixes.WorldRestation", true);
        Call(hook, "Install", new[] { typeof(Assembly) }, dcm);
        Check(Lines("GCO restationing installed on Dynamic Campaign Mod") == 1, "Installed with one line");
        Set(hook, "GiveOrders", false); // Admiralty needs a whole CampaignSim; FirstOrder is bound above, not run.
        var stateType = T("Core.State.CampaignState");
        var tfType = T("Core.State.TaskForce");
        var hullType = T("Core.State.Hull");
        var geo = T("Core.Geo.GeoPoint");
        var promotions = T("Core.Sim.Promotions");
        object catalog = new FakeCatalog(T("Core.Data.IUnitCatalog")).GetTransparentProxy();
        object state = Activator.CreateInstance(stateType, true);
        Set(state, "Definition", definition);
        Set(state, "PlayerSideId", "blue");
        Set(state, "Mode", Enum.Parse(T("Core.State.CampaignMode"), "Career"));
        Set(state, "Now", new DateTime(2028, 10, 14, 6, 0, 0, DateTimeKind.Utc));
        Set(state, "CareerNation", "US");
        var owner = (IDictionary)Get(state, "BaseOwner");
        foreach (var b in ((IEnumerable)Get(definition, "bases")).Cast<object>()) owner[(string)Get(b, "id")] = (string)Get(b, "side");
        int nextId = 9000;
        object Group(string name, string nation, double lat, double lon, params string[] units)
        {
            object tf = Activator.CreateInstance(tfType, true);
            Set(tf, "Id", nextId++); Set(tf, "Name", name); Set(tf, "SideId", "blue"); Set(tf, "Nation", nation);
            Set(tf, "Position", Activator.CreateInstance(geo, lat, lon));
            var ships = (IList)Get(tf, "Ships");
            foreach (var u in units) { object h = Activator.CreateInstance(hullType, true); Set(h, "Id", nextId++); Set(h, "UnitIni", u); Set(h, "Name", u + " " + nextId); ships.Add(h); }
            ((IList)Get(state, "TaskForces")).Add(tf);
            return tf;
        }
        // Hatteras is the player's; the eastern Mediterranean zone is at 33.6N 33.2E.
        object mine = Group("TF Hatteras", "US", 35.4, -74.2, "usn_ddg_a", "usn_ddg_b", "usn_ffg_c");
        object nearSurface = Group("TG East Med", "US", 34.0, 32.0, "usn_ddg_d", "usn_ddg_e", "usn_ffg_f", "usn_ffg_g");
        object nearBoats = Group("SSN Pair", "US", 33.0, 33.0, "usn_ssn_h", "usn_ssn_i");
        object nearAlly = Group("FS Aconit group", "France", 33.7, 33.1, "fr_ffg_j", "fr_ffg_k", "fr_ffg_l");
        object farSurface = Group("TG Far", "US", 20.0, 60.0, "usn_ddg_m", "usn_ddg_n", "usn_ddg_o");
        var tree = Get(state, "Command");
        Call(tree, "Sync", new[] { stateType }, state);
        var nodeOf = new Func<object, object>(g => Call(tree, "NodeOf", new[] { typeof(int) }, (int)Get(g, "Id")));
        Check(nodeOf(mine) != null && nodeOf(nearSurface) != null && Call(tree, "NodeOfBase", new[] { typeof(string) }, "med_sigonella_nas_sigonella") != null,
              "DCM's CommandTree.Sync gives every group and field of ours a node");
        // 1.0.6 adds a fourth, optional parameter (CommandNode kept = null).
        var nodeType = nodeOf(mine).GetType();
        string why = T("Core.Sim.Career").GetMethod("SetPlayerNode", All, null, new[] { stateType, nodeType, typeof(bool), nodeType }, null) is MethodInfo setNode4
            ? (string)setNode4.Invoke(null, new[] { state, nodeOf(mine), false, null })
            : (string)Call(T("Core.Sim.Career"), "SetPlayerNode", new[] { stateType, nodeType, typeof(bool) }, state, nodeOf(mine), false);
        Check(why == null && ReferenceEquals(Get(tree, "PlayerNode"), nodeOf(mine)), "The officer commands TF Hatteras (" + why + ")");
        Func<string> refusal = () => (string)Call(hook, "Refusal", new[] { typeof(object) }, state);
        Check(refusal() == null, "A task force post may fly out: " + refusal());

        // The zones: the US Navy's own first, then the allies'.
        var zones = ((IEnumerable)Call(hook, "Zones", new[] { typeof(object), typeof(object) }, state, catalog)).Cast<object>().ToList();
        Func<object, string> zid = z => (string)Get(Get(z, "Start"), "id");
        int us = zones.TakeWhile(z => (string)Get(z, "Nation") == "US").Count();
        Check(us == 12 && zones.Skip(us).All(z => (string)Get(z, "Nation") != "US") && zones.All(z => (string)Get(z, "Nation") != "Russia" && (string)Get(z, "Nation") != "China"),
              "Twelve US zones first, then allied zones only (" + zones.Count + " in all)");
        object eastMed = zones.Single(z => zid(z) == "gco_us_east_med");
        Check(ReferenceEquals(Get(eastMed, "Node"), nodeOf(nearSurface)) && ((string)Get(eastMed, "Take")).StartsWith("Fly out: take command of TG East Med (4 ships, ", StringComparison.Ordinal),
              "The eastern Mediterranean zone offers the nearest US surface group, not the submarines or the French group: " + Get(eastMed, "Take") + Get(eastMed, "Refused"));
        object hatteras = zones.Single(z => zid(z) == "gco_us_hatteras");
        Check(Get(hatteras, "Node") == null && ((string)Get(hatteras, "Refused")).StartsWith("No surface group of ours within 600 nm", StringComparison.Ordinal),
              "The officer's own group is never offered: " + Get(hatteras, "Refused"));
        object kola = zones.Single(z => zid(z) == "gco_us_kola");
        Check(((string)Get(kola, "Refused")).StartsWith("No submarine group of ours within 600 nm", StringComparison.Ordinal), "A submarine zone with no boats near is refused");
        object sigonella = zones.Single(z => zid(z) == "gco_us_sigonella");
        Check(ReferenceEquals(Get(sigonella, "Node"), Call(tree, "NodeOfBase", new[] { typeof(string) }, "med_sigonella_nas_sigonella")) &&
              ((string)Get(sigonella, "Take")).StartsWith("Fly out: take command of Naval Air Station Sigonella (an air base, 0 squadrons)", StringComparison.Ordinal),
              "An air base zone offers the field itself: " + Get(sigonella, "Take") + Get(sigonella, "Refused"));

        // DCM's ReliefPost is DCM's own outside a fly-out.
        var reliefPost = promotions.GetMethod("ReliefPost", All);
        object own = reliefPost.Invoke(null, new object[] { state, catalog, 0, nodeOf(mine), null, 0 });
        Check(own != null && (int)Get(own, "NodeId") != (int)Get(nodeOf(mine), "Id"), "Outside a fly-out ReliefPost answers as DCM does, with a post of its own choosing");

        // Fly out to the eastern Mediterranean.
        object sim = FormatterServices.GetUninitializedObject(T("Core.Sim.CampaignSim"));
        Set(sim, "State", state); Set(sim, "Catalog", catalog);
        int shipsLeft = ((IList)Get(mine, "Ships")).Count, rank = (int)Get(Get(state, "CareerProgress"), "Rank");
        string moved = (string)Call(hook, "Move", new[] { typeof(object), eastMed.GetType() }, sim, eastMed);
        Check(moved == null, "The fly-out is done: " + moved);
        Check(ReferenceEquals(Get(tree, "PlayerNode"), nodeOf(nearSurface)), "The officer now commands TG East Med");
        Check(((IList)Get(state, "TaskForces")).Contains(mine) && ((IList)Get(mine, "Ships")).Count == shipsLeft && nodeOf(mine) != null &&
              Math.Abs(((double)Get(Get(mine, "Position"), "Lat")) - 35.4) < 1e-9, "TF Hatteras stays where it was, every ship with it, under its own commander");
        Check((int)Get(Get(state, "CareerProgress"), "Rank") == rank, "The rank is kept");
        var papers = ((IEnumerable)Get(Get(state, "CareerProgress"), "Papers")).Cast<object>().ToList();
        Check(papers.Count == 1 && Get(papers[0], "Kind").ToString() == "Reassigned" && ((string)Get(papers[0], "Why")).StartsWith("Restationed at your request: ", StringComparison.Ordinal),
              "DCM files its Reassigned paper (\"New orders\"), not a relief");
        var events = ((IEnumerable)Get(Get(state, "Service"), "Events")).Cast<object>().ToList();
        Check(events.Count == 1 && (string)Get(events[0], "Kind") == "reassigned" && ((string)Get(events[0], "Text")).Contains("TG East Med"), "The service record says where he went: " + (events.Count > 0 ? Get(events[0], "Text") : ""));
        Check((int)Get(sim, "FlagshipId") == (int)Get(nearSurface, "Id"), "The flag flies in TG East Med");
        Check(Lines("GCO restationing: TaskForce") == 1, "One log line for the move");

        // The wait, then refusals.
        string wait = refusal();
        Check(wait != null && wait.Contains("the next move from 17 Oct 0600Z"), "Another move waits three campaign days: " + wait);
        Set(state, "Now", new DateTime(2028, 10, 17, 6, 1, 0, DateTimeKind.Utc));
        Check(refusal() == null, "After three days he may move again");
        Call(T("Core.Sim.Promotions"), "Read", new[] { stateType, papers[0].GetType() }, state, papers[0]);
        object paper = Activator.CreateInstance(papers[0].GetType(), true);
        Set(paper, "Kind", Enum.Parse(Get(paper, "Kind").GetType(), "Promotion"));
        ((IList)Get(Get(state, "CareerProgress"), "Papers")).Add(paper);
        Check(refusal().StartsWith("A promotion waits", StringComparison.Ordinal), "Not with a promotion waiting");
        ((IList)Get(Get(state, "CareerProgress"), "Papers")).Remove(paper);
        Set(Get(state, "CareerProgress"), "Rank", 1);
        Check(refusal().StartsWith("Restationing is for the command of a task force or an air base", StringComparison.Ordinal), "Not from a task group up");
        Set(Get(state, "CareerProgress"), "Rank", 0);

        // Fly out to Sigonella: the field itself.
        zones = ((IEnumerable)Call(hook, "Zones", new[] { typeof(object), typeof(object) }, state, catalog)).Cast<object>().ToList();
        sigonella = zones.Single(z => zid(z) == "gco_us_sigonella");
        moved = (string)Call(hook, "Move", new[] { typeof(object), sigonella.GetType() }, sim, sigonella);
        Check(moved == null && Get(Get(tree, "PlayerNode"), "Level").ToString() == "Base" && (string)Get(Get(tree, "PlayerNode"), "BaseId") == "med_sigonella_nas_sigonella",
              "Flown out to Sigonella, he commands the air base: " + moved);
        Check(((IList)Get(nearSurface, "Ships")).Count == 4 && nodeOf(nearSurface) != null, "TG East Med stays with its commander");
        Check(Lines("GCO restationing: TaskForce") == 2 && Lines(" -> Base ") == 1, "Each move is logged once");
        // A stale list: the group sails out of reach before the click.
        zones = ((IEnumerable)Call(hook, "Zones", new[] { typeof(object), typeof(object) }, state, catalog)).Cast<object>().ToList();
        Set(state, "Now", new DateTime(2028, 10, 21, 6, 1, 0, DateTimeKind.Utc));
        eastMed = zones.Single(z => zid(z) == "gco_us_east_med");
        Set(nearSurface, "Position", Activator.CreateInstance(geo, 0.0, 0.0));
        moved = (string)Call(hook, "Move", new[] { typeof(object), eastMed.GetType() }, sim, eastMed);
        Check(moved == "The zone has changed since the list was drawn: open Fly Out again." && (string)Get(Get(tree, "PlayerNode"), "BaseId") == "med_sigonella_nas_sigonella",
              "A group gone since the list was drawn (the French group is now the one on offer) is refused and the post stays: " + moved);
        Set(nearAlly, "Position", Activator.CreateInstance(geo, 0.0, 1.0));
        moved = (string)Call(hook, "Move", new[] { typeof(object), eastMed.GetType() }, sim, eastMed);
        Check(moved != null && moved.StartsWith("No surface group of ours within 600 nm", StringComparison.Ordinal) && (string)Get(Get(tree, "PlayerNode"), "BaseId") == "med_sigonella_nas_sigonella",
              "With no group left in the zone the move is refused and the post stays: " + moved);
        Check(Get(hook, "nextPost") == null, "Nothing is left waiting for DCM's next relief");
        return "fly-out to a task force and an air base through DCM's Promotions.Relieve, " + zones.Count + " zones open to a US officer";
    }
}
