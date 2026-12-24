using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using AnchorChain;

namespace Sest.RuntimeFixes;

// Dynamic Campaign Mod's decision memo "The pilots are worn out" for crewed
// squadrons only (owner, 24 Dec 2026, on a memo from Kadena's flight surgeon
// about an MQ-25 Stingray squadron: "pilots being tired flying drones doesn't
// make as much sense ... planes and jets yes").
//
// DCM's trigger (EventTriggers.WornOutNow) walks the squadrons at the
// player's fields in order and returns the first with three or more aircraft
// and three or more flights in 24 hours whose key, "squadron/<id>/<day of
// war>", its caller has not used yet. That last question goes through the
// trigger context's Used function. While WornOutNow runs, this feature stands
// in front of that function and answers "used" for a squadron whose main
// aircraft type is uncrewed (UncrewedRules.cs: by the type's id, name and
// type line, no list of units), so DCM's own loop goes on to the next
// squadron: a crewed squadron behind a drone squadron still gets its memo,
// with DCM's text, choices and effects. The context gets its own function
// back when WornOutNow returns or throws. Nothing in DCM's files, the
// campaign state or a save changes, and every other memo is as DCM sends it.
//
// For every Dynamic Campaign Mod campaign, not only MNO's. Hash-locked to the
// reviewed DCM images (data/dcm-images.json); every member is checked before
// the hooks go in; on any fault DCM's memo is as DCM sends it, with one log
// line.
internal static class PilotRest
{
    private const string HarmonyId = "io.github.sest-hobby.pilot-rest";
    private const string MarkerType = "DynamicCampaignMod.Core.Sim.Events.EventTriggers";
    private const string KeyStart = "squadron/";
    private const string Retained = "Dynamic Campaign Mod sends its \"The pilots are worn out\" memo for every squadron, as it does on its own";
    private static readonly object gate = new object();
    private static readonly Dictionary<string, string> signs = new Dictionary<string, string>(StringComparer.Ordinal);
    private static readonly HashSet<string> logged = new HashSet<string>(StringComparer.Ordinal);
    private static HashSet<string> uncrewedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static HashSet<string> crewedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static MethodInfo wornOut, mainType, displayName, typeOf;
    private static FieldInfo usedField, simField, stateField, catalogField, squadronsField, squadronId, squadronName;
    private static bool waiting, stopped, bound, installed;
    private static double nextBind;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    // The type line of a unit id ("Carrier UAV"); null for DCM's own
    // UnitCatalog.TypeOf, which asks the running game. The tests, with no
    // game running, put a table here.
    internal static Func<string, string> TypeLine;

    // As WorldCableTap.Start: now if DCM is loaded, else when its assembly
    // loads, with GameMain.Update every 2 s as the fallback.
    internal static void Start(Assembly native, bool enabled, string uncrewed, string crewed)
    {
        if (!enabled)
        {
            Api.Log("pilot rest: switched off (PilotRestCrewedOnly=0); " + Retained);
            return;
        }
        try
        {
            Lists(uncrewed, crewed);
            if (TryBind()) return;
            waiting = true;
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(PilotRest), nameof(Poll), HarmonyId + ".bootstrap");
        }
        catch (Exception ex) { Stop(ex); }
    }

    // [Runtime] UncrewedAircraft and CrewedAircraft: unit ids the signs get wrong.
    internal static void Lists(string uncrewed, string crewed)
    {
        var u = UncrewedRules.Ids(uncrewed);
        var c = UncrewedRules.Ids(crewed);
        lock (gate) { uncrewedIds = u; crewedIds = c; signs.Clear(); }
        if (u.Count + c.Count > 0)
            Api.Log("pilot rest: sest_runtime.ini names " + u.Count + " aircraft as uncrewed and " + c.Count + " as crewed");
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (waiting && args.LoadedAssembly.GetType(MarkerType, false) != null) { nextBind = 0; Poll(); }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Poll()
    {
        if (!waiting || stopped || Now < nextBind) return;
        nextBind = Now + 2;
        try { TryBind(); }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool TryBind()
    {
        var a = DcmAttach.Find(MarkerType);
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        if (Bind(a)) Install();
        return true;
    }

    private static void Stop(Exception ex)
    {
        bool first;
        lock (gate) { first = !stopped; stopped = true; waiting = false; }
        if (first) Api.LogFailure("pilot rest unavailable; " + Retained, ex);
    }

    private static void Member(string name, bool ok)
    {
        if (!ok) throw new MissingMemberException("captured " + name);
    }

    private static FieldInfo F(Type t, string name, Type expected)
    {
        var f = t.GetField(name, Api.All);
        Member(t.Name + "." + name + " : " + expected.Name, f != null && !f.IsStatic && !f.IsLiteral && f.FieldType == expected);
        return f;
    }

    // Hash-locked, all members checked; false (one log line) on any mismatch.
    internal static bool Bind(Assembly a)
    {
        try
        {
            string sha = Api.FileSha256Hex(BetaAssemblyPolicy.OriginalLocation(a));
            if (DcmImages.Refusal(sha, "pilot rest") is string refused)
            {
                Api.Log("pilot rest not installed: " + refused + "; " + Retained);
                return false;
            }
            var triggers = Api.Type(a, MarkerType);
            var context = Api.Type(a, "DynamicCampaignMod.Core.Sim.Events.TriggerContext");
            var match = Api.Type(a, "DynamicCampaignMod.Core.Sim.Events.EventMatch");
            var sim = Api.Type(a, "DynamicCampaignMod.Core.Sim.CampaignSim");
            var state = Api.Type(a, "DynamicCampaignMod.Core.State.CampaignState");
            var squadron = Api.Type(a, "DynamicCampaignMod.Core.State.Squadron");
            var catalog = Api.Type(a, "DynamicCampaignMod.Core.Data.IUnitCatalog");
            var units = Api.Type(a, "DynamicCampaignMod.Game.Units.UnitCatalog");
            wornOut = triggers.GetMethod("WornOutNow", Api.All, null, new[] { context }, null);
            Member("static EventMatch EventTriggers.WornOutNow(TriggerContext)", wornOut != null && wornOut.IsStatic && wornOut.ReturnType == match);
            // The key the trigger asks about: "squadron/<id>/<day>".
            Member("EventTriggers.WornOutNow asks for a key that starts \"" + KeyStart + "\"", Strings(wornOut).Any(s => s.StartsWith(KeyStart, StringComparison.Ordinal)));
            mainType = triggers.GetMethod("MainType", Api.All, null, new[] { squadron }, null);
            Member("static string EventTriggers.MainType(Squadron)", mainType != null && mainType.IsStatic && mainType.ReturnType == typeof(string));
            usedField = F(context, "Used", typeof(Func<string, bool>));
            simField = F(context, "Sim", sim);
            stateField = F(sim, "State", state);
            catalogField = F(sim, "Catalog", catalog);
            squadronsField = F(state, "Squadrons", typeof(List<>).MakeGenericType(squadron));
            squadronId = F(squadron, "Id", typeof(int));
            squadronName = F(squadron, "Name", typeof(string));
            displayName = catalog.GetMethod("DisplayName", new[] { typeof(string) });
            Member("string IUnitCatalog.DisplayName(string)", displayName != null && displayName.ReturnType == typeof(string));
            typeOf = units.GetMethod("TypeOf", Api.All, null, new[] { typeof(string) }, null);
            Member("static (string, string, string) UnitCatalog.TypeOf(string)", typeOf != null && typeOf.IsStatic && typeOf.ReturnType == typeof(ValueTuple<string, string, string>));
            bound = true;
            return true;
        }
        catch (Exception ex)
        {
            bound = false;
            Stop(ex);
            return false;
        }
    }

    // Every string a method's code loads (ldstr), read from its IL.
    private static List<string> Strings(MethodInfo method)
    {
        var found = new List<string>();
        byte[] il = method.GetMethodBody()?.GetILAsByteArray();
        if (il == null) return found;
        for (int i = 0; i + 4 < il.Length; i++)
        {
            if (il[i] != 0x72) continue;
            int token = BitConverter.ToInt32(il, i + 1);
            if ((token >> 24) != 0x70) continue;
            try { found.Add(method.Module.ResolveString(token)); }
            catch (ArgumentException) { }
        }
        return found;
    }

    internal static void Install()
    {
        if (!bound || installed || stopped) return;
        try
        {
            Api.Hooks(wornOut, typeof(PilotRest), nameof(Before), null, HarmonyId, nameof(Done));
            installed = true;
            Api.Log("pilot rest installed: Dynamic Campaign Mod's \"The pilots are worn out\" memo is for crewed squadrons; a squadron of uncrewed aircraft gets none");
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Prefix on EventTriggers.WornOutNow(TriggerContext): stand in front of
    // the context's Used function for this one call. __state holds DCM's own
    // function for Done.
    internal static void Before(object __0, out object[] __state)
    {
        __state = null;
        if (stopped || !installed || __0 == null) return;
        try
        {
            var own = usedField.GetValue(__0) as Func<string, bool>;
            object sim = simField.GetValue(__0);
            object state = sim == null ? null : stateField.GetValue(sim);
            if (state == null) return;
            object catalog = catalogField.GetValue(sim);
            usedField.SetValue(__0, (Func<string, bool>)(key => Uncrewed(state, catalog, key) || (own != null && own(key))));
            __state = new object[] { own };
        }
        catch (Exception ex) { Stop(ex); }
    }

    // Finalizer on the same method: DCM's own function back, also when the
    // trigger threw or this feature stopped in between.
    internal static void Done(object __0, object[] __state)
    {
        if (__state == null || __0 == null) return;
        try { usedField.SetValue(__0, __state[0]); }
        catch (Exception ex) { Stop(ex); }
    }

    // True for the key of a squadron whose main aircraft type is uncrewed.
    // Any other key, an unknown squadron or a fault: false, DCM's own answer
    // decides.
    internal static bool Uncrewed(object state, object catalog, string key)
    {
        if (stopped || key == null || !key.StartsWith(KeyStart, StringComparison.Ordinal)) return false;
        try
        {
            string[] parts = key.Split('/');
            if (parts.Length != 3 || !int.TryParse(parts[1], out int id)) return false;
            object squadron = null;
            foreach (object s in (IEnumerable)squadronsField.GetValue(state))
                if (s != null && (int)squadronId.GetValue(s) == id) { squadron = s; break; }
            if (squadron == null) return false;
            string unit = mainType.Invoke(null, new[] { squadron }) as string;
            if (string.IsNullOrEmpty(unit)) return false;
            string name = null;
            string sign = Sign(catalog, unit, out name);
            if (sign == null) return false;
            Once("s|" + id + "|" + unit, "pilot rest: no \"pilots are worn out\" memo for " + (squadronName.GetValue(squadron) as string ?? "squadron " + id)
                + ": " + (string.IsNullOrEmpty(name) ? unit : name) + " (" + unit + ") is uncrewed (" + sign + ")");
            return true;
        }
        catch (Exception ex)
        {
            Stop(ex);
            return false;
        }
    }

    // The sign that makes the type uncrewed, or null; kept per unit id.
    private static string Sign(object catalog, string unit, out string name)
    {
        name = null;
        // A name or type line that cannot be read is left out, not a fault:
        // the unit id alone still decides for most types.
        try { name = catalog == null ? null : displayName.Invoke(catalog, new object[] { unit }) as string; }
        catch (Exception) { name = null; }
        lock (gate) { if (signs.TryGetValue(unit, out string known)) return known; }
        string type = null;
        try
        {
            if (TypeLine != null) type = TypeLine(unit);
            else
            {
                var t = (ValueTuple<string, string, string>)typeOf.Invoke(null, new object[] { unit });
                type = t.Item1 + " " + t.Item2;
            }
        }
        catch (Exception) { type = null; }
        string sign;
        lock (gate)
        {
            sign = UncrewedRules.Why(unit, name, type, uncrewedIds, crewedIds);
            signs[unit] = sign;
        }
        return sign;
    }

    private static void Once(string key, string line)
    {
        bool first;
        lock (gate) first = logged.Add(key);
        if (first) Api.Log(line);
    }
}
