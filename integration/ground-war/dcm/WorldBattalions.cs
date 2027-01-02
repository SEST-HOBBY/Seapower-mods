using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// The vehicles of 2028 in Global Command Operations' battles ashore. Dynamic
// Campaign Mod has twelve battalions of the 1970s and 1980s for every nation in
// every year: M60 tanks for Germany, T-55s for Poland. In GCO a garrison and a
// landing force are the nation's own instead (core/Battalions.cs), of the same
// size. Any other campaign keeps DCM's, and so does a nation here whose
// vehicles an add-on no longer has.
internal static class WorldBattalions
{
    private const string HarmonyId = "io.github.sest-hobby.ground-war.battalions", Feature = "the battalions of 2028";
    private static bool on, stopped, here;
    internal static bool Running => on && !stopped;
    private static Type mixType;
    private static string place; // the base whose garrison DCM is putting together
    private static FieldInfo mixId, mixName, mixFlag, mixVehicles, mixSupport, roles, definitionId, invasionsState;
    private static MethodInfo unknown, garrisonUnits, portOf;
    internal static Func<string[], List<string>> Missing; // the units the game does not have; a test without the game answers itself
    private static List<Battalion> battalions;
    private static readonly Dictionary<Battalion, object> mixes = new Dictionary<Battalion, object>();

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("The battalions of 2028 stopped; battles ashore use Dynamic Campaign Mod's own", ex);
    }

    internal static void Bind(Assembly a)
    {
        Dcm.Bind(a);
        Type text = typeof(string), tables = Dcm.T(a, "Data.PortAssaultTables"), role = Dcm.T(a, "Data.GroundRole"), pair = typeof(ValueTuple<string, int>);
        mixType = Dcm.T(a, "Data.BattalionMix");
        mixId = Dcm.F(mixType, "Id", text); mixName = Dcm.F(mixType, "Name", text); mixFlag = Dcm.F(mixType, "Flag", text); mixSupport = Dcm.F(mixType, "Support", text); mixVehicles = Dcm.F(mixType, "Vehicles", pair.MakeArrayType());
        roles = tables.GetField("Roles", Api.All);
        if (roles == null || !roles.IsStatic || roles.FieldType != typeof(Dictionary<,>).MakeGenericType(text, role)) throw new MissingFieldException(tables.FullName, "Roles");
        definitionId = Dcm.F(Dcm.Definition, "id", text);
        unknown = Dcm.M(Api.Type(a, "DynamicCampaignMod.Game.Units.UnitCatalog"), "Unknown", typeof(List<string>), typeof(IEnumerable<string>));
        garrisonUnits = Dcm.M(Dcm.T(a, "Sim.Invasions"), "GarrisonUnits", typeof(List<string>), Dcm.Base); portOf = Dcm.M(Dcm.Definition, "ColocatedPort", Dcm.Base, Dcm.Base);
        invasionsState = Dcm.F(Dcm.T(a, "Sim.Invasions"), "_state", Dcm.State);
        Missing ??= units => (List<string>)unknown.Invoke(null, new object[] { units });
        foreach (string name in new[] { "Tank", "LightTank", "AntiTank", "Carrier", "AntiAir", "Artillery" }) Enum.Parse(role, name);
        battalions = Battalion.Read(File.ReadAllText(Path.Combine(WorldGround.Folder, "battalions.tsv")));
    }

    private static void Install(Assembly a)
    {
        Bind(a);
        Type tables = Dcm.T(a, "Data.PortAssaultTables"), invasions = Dcm.T(a, "Sim.Invasions"), list = typeof(IReadOnlyList<string>);
        ConstructorInfo made = invasions.GetConstructors(Api.All).Single(c => !c.IsStatic && c.GetParameters().Length > 0 && c.GetParameters()[0].ParameterType == Dcm.State);
        MethodInfo garrison = Dcm.M(tables, "GarrisonMixOf", mixType, typeof(string), list), landing = Dcm.M(tables, "LandingMixOf", mixType, typeof(string), list);
        Api.Hooks(made, typeof(WorldBattalions), null, nameof(Made), HarmonyId);
        Api.Hooks(garrisonUnits, typeof(WorldBattalions), nameof(BeforeUnits), null, HarmonyId, nameof(AfterUnits));
        Api.Hooks(garrison, typeof(WorldBattalions), null, nameof(Garrison), HarmonyId);
        Api.Hooks(landing, typeof(WorldBattalions), null, nameof(Landing), HarmonyId);
        on = true;
        Api.Log("battles ashore in Global Command Operations use the battalions of 2028: " + battalions.Count + " of " + battalions.Select(b => b.Nation).Distinct().Count() + " nations");
    }

    // One campaign runs at a time, and DCM's trial battles copy it: which one
    // it is, is known when its landings are set up.
    private static void Made(object __0)
    {
        if (stopped) return;
        try { here = __0 != null && GcoCampaigns.Is(definitionId.GetValue(Dcm.DefinitionOf.GetValue(__0)) as string); }
        catch (Exception ex) { here = false; Stop(ex); }
    }

    // A harbour and the airfield that belongs to it have one garrison.
    private static void BeforeUnits(object __instance, object __0)
    {
        place = null; if (!here || stopped || __0 == null) return;
        try { place = (string)Dcm.BaseId.GetValue(portOf.Invoke(Dcm.DefinitionOf.GetValue(invasionsState.GetValue(__instance)), new[] { __0 }) ?? __0); } catch (Exception ex) { Stop(ex); }
    }
    private static void AfterUnits() => place = null;

    private static void Garrison(string __0, object __1, ref object __result) { if (here && !stopped) __result = Mix(__0, __1, false, place) ?? __result; }
    private static void Landing(string __0, object __1, ref object __result) { if (here && !stopped) __result = Mix(__0, __1, true) ?? __result; }

    // A country of the land war without a battalion here fights with its side's first, as in DCM.
    internal static object Mix(string nation, object side, bool landing, string at = null)
    {
        try
        {
            var choice = Battalion.Choice(battalions, nation, landing, at).ToList();
            if (choice.Count == 0 && side is IEnumerable<string> others) choice = others.Select(n => Battalion.Choice(battalions, n, landing, at).ToList()).FirstOrDefault(x => x.Count > 0) ?? choice;
            return choice.Select(Built).FirstOrDefault(x => x != null);
        }
        catch (Exception ex) { Stop(ex); return null; }
    }

    private static object Built(Battalion b) => mixes.TryGetValue(b, out object known) ? known : mixes[b] = Make(b);

    // The battalion a column of ours is made of: its nation's at the base it comes from, else its side's first that the game has every vehicle of.
    internal static Battalion Army(string nation, string side, string from)
    {
        if (!Running) return null;
        string[] first = side == GroundSim.Blue ? new[] { "US", "UK" } : new[] { "Russia", "China" };
        return new[] { nation }.Concat(first).SelectMany(n => Battalion.Choice(battalions, n, false, from)).FirstOrDefault(b => Built(b) != null);
    }

    private static object Make(Battalion b)
    {
        string[] units = b.Units.Select(u => u.Unit).Distinct().ToArray();
        List<string> missing = Missing(units);
        if (missing.Count > 0) { Api.Log("The " + b.Name + " of 2028 is left out: the game has no " + string.Join(", ", missing)); return null; }
        var known = (IDictionary)roles.GetValue(null);
        Type role = roles.FieldType.GetGenericArguments()[1];
        foreach (var (unit, what) in b.Units) if (!known.Contains(unit)) known[unit] = Enum.Parse(role, what);
        object mix = Activator.CreateInstance(mixType, true);
        mixId.SetValue(mix, "mno." + b.Nation + (b.Kind == "garrison" ? "" : "." + b.Kind.Replace(' ', '_'))); mixName.SetValue(mix, b.Name); mixFlag.SetValue(mix, b.Nation); mixSupport.SetValue(mix, b.Support.Unit);
        mixVehicles.SetValue(mix, b.Vehicles.Select(v => (v.Unit, v.Count)).ToArray());
        return mix;
    }
}
