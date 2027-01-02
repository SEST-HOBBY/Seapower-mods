using System;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Air strikes settled on the campaign map by Dynamic Campaign Mod (owner,
// 2 Jan 2027: four B-2 among the planes "shot down before launch"). The chance
// that a base's SAM hits a raider (BaseStrikes.PkFactorsAtAircraft) counts the
// missile, the height, jammers and chaff, not the aircraft's radar size, so a
// B-2 fell like any jet. DCM reads that size from the unit's file
// (AircraftSpec.RcsM2) and uses it to detect aircraft. Here a SAM guided by
// radar keeps StealthRules.Share of its chance. DCM's losses, the losses it
// expects when a strike is planned, and its AI's choices all ask the same
// method, for both sides.
// For every DCM campaign; battles the player fights are the game's own. A fault
// leaves DCM's own reckoning, with one log line.
internal static class StealthStrikes
{
    private const string HarmonyId = "io.github.sest-hobby.stealth-strikes";
    private const string Feature = "stealth aircraft in strikes";
    private const string Retained = "SAM sites hit stealth aircraft as easily as others in Dynamic Campaign Mod's strikes";
    private static MethodInfo factors;
    private static FieldInfo rcs, samSpec, guidance;
    private static bool installed, stopped;

    internal static void Start(Assembly native) => DcmAttach.When(native, Feature, a => { if (Bind(a)) Install(); }, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("stealth strikes unavailable; " + Retained, ex);
    }

    private static FieldInfo F(Type t, string name, Type expected)
    {
        var f = t.GetField(name, Api.All);
        if (f == null || f.IsStatic || f.FieldType != expected) throw new MissingMemberException("captured " + t.Name + "." + name + " : " + expected.Name);
        return f;
    }

    internal static bool Bind(Assembly a)
    {
        if (DcmAttach.Refusal(a, "stealth aircraft in strikes") is string refused)
        {
            Api.Log("stealth strikes not installed: " + refused + "; " + Retained);
            return false;
        }
        Type D(string name) => Api.Type(a, "DynamicCampaignMod." + name);
        Type aircraft = D("Core.Data.AircraftSpec"), weapon = D("Core.Data.WeaponSpec"), strikes = D("Core.Sim.BaseStrikes");
        factors = null;
        foreach (var m in strikes.GetMethods(Api.All))
            if (m.Name == "PkFactorsAtAircraft") factors = factors == null ? m : throw new AmbiguousMatchException("captured BaseStrikes.PkFactorsAtAircraft");
        var p = factors?.GetParameters();
        if (p == null || p.Length != 5 || p[2].ParameterType != aircraft || factors.ReturnType != typeof(ValueTuple<double, double, double, double, double, double>))
            throw new MissingMethodException("captured BaseStrikes.PkFactorsAtAircraft(SamProfile, IUnitCatalog, AircraftSpec, LoadoutSpec, double)");
        rcs = F(aircraft, "RcsM2", typeof(double));
        samSpec = F(p[0].ParameterType, "Spec", weapon);
        guidance = F(weapon, "GuidanceType", typeof(int));
        if (Counted(aircraft, weapon, p[0].ParameterType))
        {
            factors = null;
            Api.Log("stealth strikes not needed: this Dynamic Campaign Mod counts an aircraft's radar size in strikes itself");
            return false;
        }
        return true;
    }

    // Does DCM's own reckoning already tell a small radar target from a large one?
    private static bool Counted(Type aircraft, Type weapon, Type site)
    {
        object sam = Activator.CreateInstance(site, true);
        samSpec.SetValue(sam, Activator.CreateInstance(weapon, true));
        double Chance(double m2)
        {
            object raider = Activator.CreateInstance(aircraft, true);
            rcs.SetValue(raider, m2);
            return ((ValueTuple<double, double, double, double, double, double>)factors.Invoke(null, new[] { sam, null, raider, null, (object)20000.0 })).Item1;
        }
        return Chance(0.001) != Chance(10);
    }

    internal static void Install()
    {
        if (factors == null || installed || stopped) return;
        Api.Postfix(factors, typeof(StealthStrikes), nameof(AfterFactors), HarmonyId);
        installed = true;
        Api.Log("stealth strikes installed: SAM sites have less chance against stealth aircraft in strikes on the campaign map");
    }

    // Postfix on BaseStrikes.PkFactorsAtAircraft; Item1 is the chance a shot.
    internal static void AfterFactors(object __0, object __2, ref ValueTuple<double, double, double, double, double, double> __result)
    {
        if (stopped || __2 == null) return;
        try
        {
            object missile = samSpec.GetValue(__0);
            if (missile != null && (int)guidance.GetValue(missile) == StealthRules.Infrared) return;
            __result.Item1 *= StealthRules.Share((double)rcs.GetValue(__2));
        }
        catch (Exception ex) { Stop(ex); }
    }
}
