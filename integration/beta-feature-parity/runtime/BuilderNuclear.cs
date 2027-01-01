using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sest.RuntimeFixes;

// The silos and nuclear launchers a side builds with the Construction Extension
// for Dynamic Campaign Mod (Workshop 3849094699, DCMBuildings.dll), under the
// nuclear rules of Global Command Operations (WorldNuclear.cs).
//
// The add-on has "Strategic warfare" and "Nuclear warfare" among its options. With
// both on, its missiles fly as salvos of its own and carry a conventional round's
// name, so MNO's lock, costs and answer never saw them. In GCO only:
//   - Nuclear.Refusal, which its windows, its AI and its battles ask before each
//     launch, refuses while the side is locked. An AI side never fires on its own
//     account: WorldNuclear.cs decides when, and its answers may use these silos.
//   - A missile that arrives (Strategic.Arrive), or went off in a battle
//     (Nuclear.Detonate alone), is charged as any other: score, neutral opinion,
//     war will, release and answer. A missile with several warheads counts once.
//   - War will: the side hit loses the larger of the two mods' amounts, not both;
//     the attacker pays MNO's price for the first use, not the add-on's a warhead.
//   - A base in the blast is devastated as by a submarine's missile. By then the
//     add-on's missile defence has had its turn and the warhead has gone off, so
//     DCM's SAM sites do not shoot it down again, or the report would deny it.
// Blast, cities, fallout, missile defence, uranium and building are the add-on's.
//
// The add-on is optional and may change: without it, or when it no longer has
// these parts, nothing is patched and it runs as its author made it.
internal static class BuilderNuclear
{
    private const string HarmonyId = "io.github.sest-hobby.builder-nuclear";
    internal const string Locked = "Nuclear weapons are locked (F11, Nuclear)";
    internal static bool Wanted = true; // WorldBuilderNuclear in sest_runtime.ini
    private static bool tried, on, stopped;
    private static int asking; // inside MNO's own question or launch: the lock does not answer

    // A missile that is arriving or going off, and the war will the add-on took for it.
    private sealed class Hit { internal object Shot; internal int Landed; internal readonly Dictionary<string, double> Took = new Dictionary<string, double>(); }
    private static Hit arriving, bursting;
    private static object last; // the add-on forgets a shot before Dynamic Campaign Mod's own part of the arrival

    private static MethodInfo tryGet, refusal, rangeRefusal, fire, kindOf;
    private static FieldInfo shots, sites, siteSide, siteLaunchers, shotSalvo, shotNuclear, shotDecoy, shotChild, shotLead, shotAttacker, shotDefender, shotTarget, salvoId, salvoSide;
    private static PropertyInfo isSilo, isLauncher;

    internal static bool On => on && !stopped && WorldNuclear.Running;

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("Construction Extension's nuclear missiles no longer under GCO's nuclear rules; its own apply", ex);
    }

    // Called when a campaign is made, after every mod has loaded.
    internal static void Attach(Assembly dcm)
    {
        if (tried || !Wanted) return;
        tried = true;
        var addOn = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "DCMBuildings");
        if (addOn == null) return;
        try { Install(addOn, dcm); }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Install(Assembly a, Assembly dcm)
    {
        Type T(string n) => a.GetType("DCMBuildings." + n, true);
        FieldInfo F(Type t, string n, Type expected = null) => WorldScore.F(t, n, expected);
        MethodInfo M(Type t, string n, Type returns, params Type[] parameters) => WorldScore.M(t, n, returns, parameters);
        Type state = Api.Type(dcm, "DynamicCampaignMod.Core.State.CampaignState"), salvo = Api.Type(dcm, "DynamicCampaignMod.Core.State.Salvo"), geo = Api.Type(dcm, "DynamicCampaignMod.Core.Geo.GeoPoint"),
            text = typeof(string), whole = typeof(int), flag = typeof(bool), none = typeof(void),
            nuclear = T("Nuclear"), mod = T("ModState"), site = T("Installation"), kind = T("InstallationDef"), shot = T("SiloShot");
        tryGet = M(T("Store"), "TryGet", flag, state, mod.MakeByRefType());
        refusal = M(nuclear, "Refusal", text, state, site, flag, whole);
        rangeRefusal = M(nuclear, "RangeRefusal", text, site, geo, whole);
        fire = M(nuclear, "Fire", text, state, site, geo, flag, flag, flag.MakeByRefType(), whole, typeof(List<>).MakeGenericType(geo));
        kindOf = M(T("Installations"), "Def", kind, site);
        MethodInfo arrive = M(T("Strategic"), "Arrive", flag, state, salvo, text.MakeByRefType()), detonate = M(nuclear, "Detonate", flag, state, salvo, shot), will = M(nuclear, "Will", none, state, text, typeof(double), text);
        MethodInfo sams = Api.Type(dcm, "DynamicCampaignMod.Core.Sim.BaseStrikes").GetMethods(Api.All).Single(m => m.Name == "Resolve" && m.IsStatic && m.ReturnType == typeof(bool[]));
        shots = F(mod, "SiloShots", typeof(List<>).MakeGenericType(shot)); sites = F(mod, "Installations", typeof(List<>).MakeGenericType(site));
        siteSide = F(site, "Side", text); siteLaunchers = F(site, "Launchers");
        shotSalvo = F(shot, "SalvoId", whole); shotNuclear = F(shot, "Nuclear", flag); shotDecoy = F(shot, "Decoy", flag); shotChild = F(shot, "Child", flag); shotLead = F(shot, "Lead", flag);
        shotAttacker = F(shot, "Attacker", text); shotDefender = F(shot, "Defender", text); shotTarget = F(shot, "Target", text);
        salvoId = F(salvo, "Id", whole); salvoSide = F(salvo, "SideId", text);
        isSilo = kind.GetProperty("IsSilo", Api.All); isLauncher = kind.GetProperty("IsLauncher", Api.All);
        if (isSilo?.PropertyType != flag || isLauncher?.PropertyType != flag || !typeof(ICollection).IsAssignableFrom(siteLaunchers.FieldType)) throw new MissingMemberException(kind.FullName, "IsSilo, IsLauncher");
        // The lock last: with a fault before it, it would hold what nothing releases.
        Api.Hooks(arrive, typeof(BuilderNuclear), nameof(BeforeArrive), nameof(AfterArrive), HarmonyId, nameof(FinallyArrive));
        Api.Hooks(detonate, typeof(BuilderNuclear), nameof(BeforeDetonate), nameof(AfterDetonate), HarmonyId, nameof(FinallyDetonate));
        Api.Hooks(will, typeof(BuilderNuclear), nameof(BeforeWill), null, HarmonyId);
        Api.Postfix(sams, typeof(BuilderNuclear), nameof(AfterSams), HarmonyId);
        Api.Postfix(refusal, typeof(BuilderNuclear), nameof(AfterRefusal), HarmonyId);
        on = true;
        Api.Log("GCO nuclear rules cover the Construction Extension's silos and launchers");
    }

    private static bool Here(object state) => On && WorldNuclear.InWorld(state);

    // ---- The lock ------------------------------------------------------------

    internal static void AfterRefusal(object __0, object __1, ref string __result)
    {
        if (__result != null || asking > 0 || __0 == null || __1 == null) return;
        try
        {
            if (!Here(__0)) return;
            string side = siteSide.GetValue(__1) as string;
            if (!WorldNuclear.Player(__0, side) || WorldNuclear.Rules(__0)?.Open(side) != true) __result = Locked;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // ---- What a side has, and the AI's use -------------------------------------

    // For WorldSpace.cs: a side's finished and undamaged installations of a kind, by the add-on's own word for it.
    internal static int Built(object state, string side, string what)
    {
        if (!On || uncounted) return 0;
        try
        {
            object kept = Record(state);
            if (kept == null) return 0;
            if (built == null)
            {
                Type site = sites.FieldType.GetGenericArguments()[0];
                damaged = site.GetField("DamagedUntil", Api.All);
                built = WorldScore.F(site, "Built", typeof(bool));
            }
            int n = 0;
            foreach (object s in (IEnumerable)sites.GetValue(kept))
                if ((string)siteSide.GetValue(s) == side && (bool)built.GetValue(s) && !(damaged?.GetValue(s) is DateTime until && until > WorldNuclear.Now(state)) && kindOf.Invoke(null, new[] { s }) is object kind &&
                    kind.GetType().GetProperty(what, Api.All)?.GetValue(kind, null) is bool yes && yes) n++;
            return n;
        }
        catch (Exception ex) { uncounted = true; Api.LogFailure("Construction Extension's installations not counted for GCO's satellites", ex); return 0; } // the nuclear rules stay
    }
    private static FieldInfo built, damaged;
    private static bool uncounted;

    private static object Record(object state)
    {
        var asked = new[] { state, null };
        return (bool)tryGet.Invoke(null, asked) ? asked[1] : null;
    }

    // Each silo and launcher of a side that could fire now, were it released:
    // ready, with a warhead and the uranium for it.
    private static IEnumerable<KeyValuePair<object, int>> Ready(object state, string side)
    {
        object kept = Record(state);
        if (kept == null) yield break;
        foreach (object s in ((IEnumerable)sites.GetValue(kept)).Cast<object>().Where(s => (string)siteSide.GetValue(s) == side).ToList())
        {
            object kind = kindOf.Invoke(null, new[] { s });
            if (kind == null) continue;
            if ((bool)isLauncher.GetValue(kind, null))
            {
                for (int i = 0; i < ((ICollection)siteLaunchers.GetValue(s) ?? new object[0]).Count; i++) if (Free(state, s, i)) yield return new KeyValuePair<object, int>(s, i);
            }
            else if ((bool)isSilo.GetValue(kind, null) && Free(state, s, -1)) yield return new KeyValuePair<object, int>(s, -1);
        }
    }

    private static bool Free(object state, object site, int launcher)
    {
        asking++;
        try { return refusal.Invoke(null, new[] { state, site, false, launcher }) == null; }
        finally { asking--; }
    }

    internal static bool Any(object state, string side)
    {
        if (!On) return false;
        try { return Ready(state, side).Any(); }
        catch (Exception ex) { Stop(ex); return false; }
    }

    // For an AI side: at the first of the targets that one of them reaches, one
    // missile from each silo or launcher in reach. Returns the missiles fired.
    internal static int Answer(object state, string side, List<object> targets, int missiles)
    {
        if (!On) return 0;
        int sent = 0;
        try
        {
            var ready = Ready(state, side).ToList();
            if (ready.Count == 0) return 0;
            foreach (object b in targets)
            {
                object at = WorldNuclear.Position(state, b);
                foreach (var one in ready)
                {
                    if (sent == missiles) break;
                    if (rangeRefusal.Invoke(null, new[] { one.Key, at, one.Value }) != null) continue;
                    var order = new object[] { state, one.Key, at, false, true, false, one.Value, null };
                    asking++;
                    try { fire.Invoke(null, order); }
                    finally { asking--; }
                    if ((bool)order[5]) sent++;
                }
                if (sent == 0) continue;
                WorldNuclear.Warn(state, sent, WorldNuclear.Name(b));
                break;
            }
        }
        catch (Exception ex) { Stop(ex); }
        return sent;
    }

    // ---- A missile that arrives ----------------------------------------------------

    private static object ShotOf(object state, object salvo)
    {
        if (!(Record(state) is object kept) || !(shots.GetValue(kept) is IList all) || all.Count == 0) return null;
        int id = (int)salvoId.GetValue(salvo);
        return all.Cast<object>().FirstOrDefault(s => (int)shotSalvo.GetValue(s) == id);
    }

    private static bool Warhead(object shot) => shot != null && (bool)shotNuclear.GetValue(shot) && !(bool)shotDecoy.GetValue(shot);

    // Whether a salvo is one of the add-on's nuclear missiles or warheads, asked
    // before or after its own part of the arrival.
    internal static bool Is(object state, object salvo)
    {
        if (!On || salvo == null) return false;
        try { return ReferenceEquals(last, salvo) || Warhead(ShotOf(state, salvo)); }
        catch (Exception ex) { Stop(ex); return false; }
    }

    internal static void BeforeArrive(object __0, object __1)
    {
        arriving = null; last = null;
        if (__0 == null || __1 == null) return;
        try
        {
            if (!Here(__0) || !(ShotOf(__0, __1) is object shot) || !Warhead(shot)) return;
            last = __1;
            arriving = new Hit { Shot = shot };
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void AfterArrive(object __0, object __1)
    {
        if (arriving == null) return;
        try { Charge(__0, __1, arriving); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void FinallyArrive() => arriving = null;

    // Which of the missiles Dynamic Campaign Mod's SAM sites shot down.
    internal static void AfterSams(bool[] __result)
    {
        if (On && __result != null && WorldNuclear.Burst) Array.Clear(__result, 0, __result.Length);
    }

    internal static void BeforeDetonate(object __0, object __2)
    {
        bursting = null;
        if (__0 == null || __2 == null) return;
        try
        {
            if (!Here(__0) || !Warhead(__2)) return;
            bursting = arriving ?? new Hit { Shot = __2 };
            bursting.Landed = 1;
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Fired in a battle, a missile goes off without an arrival.
    internal static void AfterDetonate(object __0, object __1)
    {
        if (bursting == null || arriving != null) return;
        try { Charge(__0, __1, bursting); }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void FinallyDetonate() => bursting = null;

    // False: the add-on does not take it.
    internal static bool BeforeWill(object __0, string __1, double __2, string __3)
    {
        try
        {
            if (__0 == null || !Here(__0)) return true;
            // Its price for the attacker, a warhead at a time.
            if (__3 == null || !__3.StartsWith("Nuclear strike on", StringComparison.Ordinal)) return false;
            if (bursting != null && __1 != null) bursting.Took[__1] = (bursting.Took.TryGetValue(__1, out double had) ? had : 0) + Math.Max(0, __2);
        }
        catch (Exception ex) { Stop(ex); }
        return true;
    }

    private static void Charge(object state, object salvo, Hit hit)
    {
        // The warheads of one missile are one use, counted with the first of them.
        bool part = (bool)shotChild.GetValue(hit.Shot);
        if (part && !(bool)shotLead.GetValue(hit.Shot)) return;
        string by = shotAttacker.GetValue(hit.Shot) as string ?? salvoSide.GetValue(salvo) as string, on = CampaignScore.Other(by);
        hit.Took.TryGetValue(on, out double took);
        // Aimed at open sea or empty land it costs the other side nothing.
        double will = hit.Landed > 0 && shotDefender.GetValue(hit.Shot) as string == on ? Math.Min(0, NuclearRules.StruckWill + took) : 0;
        WorldNuclear.Charge(state, by, 1, shotTarget.GetValue(hit.Shot) as string ?? "a target ashore", will,
            hit.Landed > 0 ? "it got through. " : part ? "the first warhead was shot down. " : "it was shot down. ");
    }
}
