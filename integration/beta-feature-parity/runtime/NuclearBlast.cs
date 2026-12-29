using System;
using System.Linq;
using System.Reflection;
using SeaPower;
using UnityEngine;

namespace Sest.RuntimeFixes;

// A nuclear blast that weakens with distance (owner, 26 Dec 2026: "I want Nuke
// stuff icbm"). The rounds are those of integration/nuclear-weapons.
//
// The game gives every ship and launcher inside a warhead's radius the full
// Power, a metre away or at the edge. For a bomb that is right enough; a
// Trident's radius is six kilometres. It also looks at 500 colliders at most,
// which a task group inside such a radius passes, and the rest go unhurt. And
// a missile shot down in flight shows its explosion in the air, which for
// these is a mushroom cloud over a warhead that never went off.
//
// So, for nuclear rounds only: the damage to a unit falls with the square of
// its distance beyond 0.4 of the radius (about 20 psi inside, 5 at the edge),
// every collider in the radius counts, and one shot down shows none.
// Every other weapon keeps the game's own rule. A fault leaves the game's.
internal static class NuclearBlast
{
    private const string HarmonyId = "io.github.sest-hobby.nuclear-blast";
    internal const float FullShare = 0.4f;
    internal const int Colliders = 4096;
    private static bool stopped;
    // By reflection: the plugin is built without Unity's physics library.
    private static FieldInfo results;

    internal static bool Nuclear(string round) => round != null && NuclearWeaponsData.Weapons.ContainsKey(round);

    // Share of the damage at this share of the radius: 1 up to 0.4, 0.16 at the edge.
    internal static float Falloff(float share) => share <= FullShare || float.IsNaN(share) ? 1f : FullShare * FullShare / (Math.Min(share, 1f) * Math.Min(share, 1f));

    private static MethodInfo damage, splash, effects;

    internal static void Bind(Assembly game)
    {
        Type blast = Api.Type(game, "SeaPower.Blastzone"), round = Api.Type(game, "SeaPower.AmmunitionParameters"), weapon = Api.Type(game, "SeaPower.WeaponBase");
        Field(blast, "_ap", round); Field(blast, "_blastPosition", typeof(Vector3)); Field(blast, "_impactSizeUnity", typeof(float));
        Field(blast, "_overlapSphereParams", typeof(OverlapSphereParams));
        results = typeof(OverlapSphereParams).GetField("results", Api.All);
        if (typeof(OverlapSphereParams).IsValueType || results?.FieldType.FullName != "UnityEngine.Collider[]") throw new MissingFieldException("SeaPower.OverlapSphereParams", "results");
        Field(round, "_ammunitionFileName", typeof(string)); Field(round, "_hitAirExplosionEffect", typeof(Effect)); Field(round, "_dudExplosionEffect", typeof(Effect));
        Field(weapon, "_ap", round); Field(weapon, "_blastzoneCreated", typeof(bool));
        damage = Api.Method(blast, "GetWeaponDamage", typeof(float), typeof(ObjectBase));
        splash = Api.Method(blast, "CalculateSplashDamage", typeof(void));
        effects = weapon.GetMethods(Api.All).Single(m => m.Name == "CreateDesctructionEffects");
    }

    internal static void Install(Assembly game)
    {
        Bind(game);
        Api.Hooks(damage, typeof(NuclearBlast), null, nameof(AfterDamage), HarmonyId);
        Api.Hooks(splash, typeof(NuclearBlast), nameof(BeforeSplash), null, HarmonyId);
        Api.Hooks(effects, typeof(NuclearBlast), nameof(BeforeEffects), null, HarmonyId, nameof(FinallyEffects));
        Api.Log("Nuclear blast installed: " + NuclearWeaponsData.Weapons.Count + " nuclear rounds lose force with distance; every other weapon as before");
    }

    private static void Field(Type t, string name, Type expected)
    {
        for (var b = t; b != null; b = b.BaseType)
            if (b.GetField(name, Api.All)?.FieldType == expected) return;
        throw new MissingFieldException(t.FullName, name);
    }

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("Nuclear blast stopped; the game's own rule applies", ex);
    }

    internal static void AfterDamage(ObjectBase __0, AmmunitionParameters ____ap, Vector3 ____blastPosition, float ____impactSizeUnity, ref float __result)
    {
        if (stopped || ____ap == null || !Nuclear(____ap._ammunitionFileName) || !(____impactSizeUnity > 0f)) return;
        try { __result *= Falloff((__0.transform.position - ____blastPosition).magnitude / ____impactSizeUnity); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void BeforeSplash(AmmunitionParameters ____ap, OverlapSphereParams ____overlapSphereParams)
    {
        if (stopped || ____ap == null || !Nuclear(____ap._ammunitionFileName)) return;
        try
        {
            if (((Array)results.GetValue(____overlapSphereParams)).Length < Colliders)
                results.SetValue(____overlapSphereParams, Array.CreateInstance(results.FieldType.GetElementType(), Colliders));
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Shot down: no blast was made, so no cloud either. The effect belongs to
    // the round, not the missile, so it is put back at once.
    internal static void BeforeEffects(WeaponBase __instance, out Effect __state)
    {
        __state = null;
        var ap = __instance?._ap;
        if (stopped || ap == null || __instance._blastzoneCreated || !Nuclear(ap._ammunitionFileName)) return;
        __state = ap._hitAirExplosionEffect;
        if (__state != null) ap._hitAirExplosionEffect = ap._dudExplosionEffect;
    }

    internal static void FinallyEffects(WeaponBase __instance, Effect __state)
    {
        if (__state != null) __instance._ap._hitAirExplosionEffect = __state;
    }
}
