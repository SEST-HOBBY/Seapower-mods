using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

// The Construction Extension's starting sites in GCO (runtime/WorldSites.cs).
// The add-on itself is not in the references and may not be passed on, so the
// types below stand in for it: the names, parameters and fields the runtime
// looks for, with the least code that shows what reaches them. What the real
// add-on does with them: integration/land-warfare/headless (--construction).
namespace DCMBuildings
{
    internal sealed class ModState { public DateTime NextScout; }
    internal sealed class Installation { public bool Seeded; public string Side; public double Lat, Lon; }
    internal sealed class InstallationDef { public double nearPortNm, maxFromBaseNm = 100; }
    internal static class Seeding
    {
        internal static List<string> Seen;
        internal static bool Fail;
        private sealed class StartSites
        {
            private readonly Dictionary<string, string> owners = new Dictionary<string, string>();
            internal StartSites(object campaign, ModState state) { if (campaign != null) owners["norway"] = "blue"; }
        }
        internal static object Start(object s) => new StartSites(s, null);
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Run(object s, ModState m)
        {
            Seen = WorldSitesTests.Nations(s);
            if (Fail) throw new InvalidOperationException("as a failing add-on would");
        }
    }
    internal static class Installations
    {
        internal static string Holder;
        public static bool Quiet;
        internal static List<bool> Heard = new List<bool>();
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Scout(object s, ModState m)
        {
            Heard.Add(!Quiet);
            m.NextScout = new DateTime(2028, 3, 1);
            if (Seeding.Fail) throw new InvalidOperationException("as a failing add-on would");
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string CutOff(object s, Installation i, InstallationDef d) => Holder;
    }
}

static class WorldSitesTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        var dcm = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var sites = Assembly.LoadFrom(Path.GetFullPath(args[1])).GetType("Sest.RuntimeFixes.WorldSites", true);
        var campaign = dcm.GetType("DynamicCampaignMod.Core.Data.CampaignDefinition", true);
        try { sites.GetMethod("Install", All).Invoke(null, new object[] { typeof(WorldSitesTests).Assembly, campaign }); }
        catch (TargetInvocationException ex) { throw ex.InnerException; }

        object definition = campaign.GetMethods(All).First(m => m.IsStatic && m.ReturnType == campaign && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string) && m.Name != "FromText")
            .Invoke(null, new object[] { Path.GetFullPath(args[3]) });
        var stateType = dcm.GetType("DynamicCampaignMod.Core.State.CampaignState", true);
        object state = FormatterServices.GetUninitializedObject(stateType);
        Field(stateType, "Definition").SetValue(state, definition);
        var lands = (Dictionary<string, string>)Get(definition, "landNations");
        var bases = ((IEnumerable)Get(definition, "bases")).Cast<object>().Select(b => new { Side = (string)Get(b, "side"), Lat = (double)Get(b, "lat"), Lon = (double)Get(b, "lon") }).ToList();
        string before = string.Join(";", Nations(state));

        // 1. The land war's countries are there while the sites are placed, and only then.
        DCMBuildings.Seeding.Run(state, null);
        var seen = DCMBuildings.Seeding.Seen;
        foreach (string more in new[] { "blue finland", "blue estonia", "blue latvia", "blue lithuania", "blue taiwan", "red belarus", "blue saudiarabia" })
            Check(seen.Contains(more), more + " is there");
        Check(!seen.Contains("blue norway") && seen.Contains("blue Norway"), "a nation that is there already is not added again");
        Check(seen.Distinct().Count() == seen.Count, "nobody is there twice");
        Check(string.Join(";", Nations(state)) == before, "the sides have their own nations back");
        DCMBuildings.Seeding.Fail = true;
        bool came = false;
        try { DCMBuildings.Seeding.Run(state, null); } catch (InvalidOperationException) { came = true; }
        DCMBuildings.Seeding.Fail = false;
        Check(came, "the add-on's own error still comes through");
        Check(string.Join(";", Nations(state)) == before, "and the sides have their nations back then too");

        // 2. The same for the add-on's own reader of the sides.
        var owners = (Dictionary<string, string>)Get(DCMBuildings.Seeding.Start(state), "owners");
        Check(owners["finland"] == "blue" && owners["belarus"] == "red" && owners["norway"] == "blue", "the reader knows the land war's countries");

        // 3. A neutral country gets nothing, in a war of the player's own.
        lands["Finland"] = "neutral";
        DCMBuildings.Seeding.Run(state, null);
        Check(!DCMBuildings.Seeding.Seen.Contains("blue finland") && DCMBuildings.Seeding.Seen.Contains("blue estonia"), "neutral Finland has no sites");
        lands["Finland"] = "blue";

        // 4. A site falls with the bases that served it, not for want of them.
        var kind = new DCMBuildings.InstallationDef();
        string Fate(double lat, double lon, bool seeded) => DCMBuildings.Installations.CutOff(state, new DCMBuildings.Installation { Seeded = seeded, Side = "blue", Lat = lat, Lon = lon }, kind);
        var ours = bases.First(b => b.Side == "blue");
        double off = Enumerable.Range(0, 60).Select(i => i * 1.0).First(lat => bases.All(b => Math.Abs(b.Lat - lat) > 2 || Math.Abs(b.Lon + 140) > 10));     // the empty Pacific
        DCMBuildings.Installations.Holder = "red";
        Check(Fate(ours.Lat + 0.5, ours.Lon, true) == "red", "beside a base that has fallen it falls");
        Check(Fate(off, -140, true) == null, "where its side never had a base it stays");
        Check(Fate(off, -140, false) == "red", "a site built in play follows the add-on's rule");
        DCMBuildings.Installations.Holder = null;
        Check(Fate(ours.Lat, ours.Lon, true) == null, "a site in reach of its own base is left alone");

        // The first look is silent, the next ones are not.
        var mod = new DCMBuildings.ModState();
        DCMBuildings.Installations.Scout(state, mod);
        DCMBuildings.Installations.Scout(state, mod);
        DCMBuildings.Seeding.Fail = true;
        try { DCMBuildings.Installations.Scout(state, new DCMBuildings.ModState()); } catch (InvalidOperationException) { }
        DCMBuildings.Seeding.Fail = false;
        Check(DCMBuildings.Installations.Heard.SequenceEqual(new[] { false, true, false }) && !DCMBuildings.Installations.Quiet, "only the first look is silent, and messages are on again after an error");

        // 5. Other campaigns are not touched.
        Field(campaign, "id").SetValue(definition, "somebody.elses.campaign");
        DCMBuildings.Seeding.Run(state, null);
        Check(!DCMBuildings.Seeding.Seen.Contains("blue finland"), "another campaign keeps the add-on's own reading");
        DCMBuildings.Installations.Scout(state, new DCMBuildings.ModState());
        Check(DCMBuildings.Installations.Heard.Last(), "and its messages");
        DCMBuildings.Installations.Holder = "red";
        Check(Fate(off, -140, true) == "red", "and its own rule for sites");
        Console.WriteLine("World sites: " + checks + " checks passed with stand-ins for the Construction Extension; no Unity, nothing drawn, no PC gameplay claim.");
    }

    internal static List<string> Nations(object state) => ((IEnumerable)Get(Get(state, "Definition"), "sides")).Cast<object>()
        .SelectMany(side => ((List<string>)Get(side, "nations")).Select(n => Get(side, "id") + " " + n)).ToList();
    static FieldInfo Field(Type t, string name) => t.GetField(name, All) ?? throw new MissingFieldException(t.FullName, name);
    static object Get(object value, string name) => Field(value.GetType(), name).GetValue(value);
}
