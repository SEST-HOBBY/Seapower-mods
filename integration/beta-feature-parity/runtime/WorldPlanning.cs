using System;
using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Sest.RuntimeFixes;

// GCO's fast-forward (owner, 2 Jan 2027: "Smooth the gameplay through high time
// warp"). Every half hour of campaign time the computer's side plans. In that
// round Dynamic Campaign Mod asks Cast.Decide for a group made from the
// campaign's patterns (groupTemplates): in GCO some two hundred times a round,
// each time counting every ship of the side. GCO has no patterns, so the answer
// is always that there is none, and the map stands still for it: about half a
// second in the cloud test.
//
// Here that answer comes at once when the campaign has no patterns. Nothing the
// war depends on is left out: without a pattern DCM's method makes nothing and
// counts at most a refusal for its own diagnosis. The random numbers it draws
// are its own, made anew in each call. A campaign with patterns is not touched.
internal static class WorldPlanning
{
    internal const string HarmonyId = "io.github.sest-hobby.world-planning";

    // Cast.Decide as read on 2 Jan 2027, the same in DCM 1.0.4, 1.0.5 and 1.0.7.
    // Another one stays as its author has it.
    internal const uint Known = 4178792236;

    private static Func<object, object> patterns, sides;
    private static bool stopped;

    internal static void Start(Assembly native) => DcmAttach.When(native, "the GCO planning rounds", Install, Stop);

    private static void Stop(Exception ex)
    {
        if (stopped) return;
        stopped = true;
        Api.LogFailure("GCO planning rounds left as Dynamic Campaign Mod has them", ex);
    }

    private static FieldInfo F(Type t, string name) => t.GetField(name, Api.All) ?? throw new MissingFieldException(t.FullName, name);

    internal static void Install(Assembly a)
    {
        if (DcmAttach.Refusal(a, "the GCO planning rounds") is string why) { Api.Log("GCO planning rounds left as Dynamic Campaign Mod has them: " + why); return; }
        var decide = MethodOf(a);
        uint print = Print(decide);
        if (print != Known) { Api.Log("GCO planning rounds left as Dynamic Campaign Mod has them: Cast.Decide is another one there (" + print + ")"); return; }
        var state = F(decide.DeclaringType, "_state");
        var definition = (MemberInfo)state.FieldType.GetField("Definition", Api.All) ?? state.FieldType.GetProperty("Definition", Api.All) ?? throw new MissingMemberException(state.FieldType.FullName, "Definition");
        var x = Expression.Parameter(typeof(object));
        Expression war = Expression.Field(Expression.Convert(x, decide.DeclaringType), state);
        var groups = Expression.PropertyOrField(Expression.MakeMemberAccess(war, definition), "groupTemplates");
        var memories = Expression.PropertyOrField(war, "AiSides");
        if (!typeof(ICollection).IsAssignableFrom(groups.Type) || !typeof(IDictionary).IsAssignableFrom(memories.Type)) throw new MissingMemberException("captured groupTemplates and AiSides");
        patterns = Expression.Lambda<Func<object, object>>(Expression.Convert(groups, typeof(object)), x).Compile();
        sides = Expression.Lambda<Func<object, object>>(Expression.Convert(memories, typeof(object)), x).Compile();
        Api.Hooks(decide, typeof(WorldPlanning), nameof(BeforeDecide), null, HarmonyId);
        Api.Log("GCO planning rounds installed: no search for group patterns in a campaign that has none");
    }

    internal static MethodInfo MethodOf(Assembly a)
    {
        var cast = a.GetType("DynamicCampaignMod.Core.AI.Cast", true);
        foreach (var m in cast.GetMethods(Api.All)) if (m.Name == "Decide" && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(string) && !m.ReturnType.IsValueType) return m;
        throw new MissingMethodException(cast.FullName, "Decide");
    }

    // What the method does: its instructions and the members they name, without
    // the compiler's own names.
    internal static uint Print(MethodInfo method)
    {
        uint h = 2166136261;
        void Add(string s) { foreach (char c in s) h = (h ^ c) * 16777619; }
        foreach (var i in PatchProcessor.GetOriginalInstructions(method))
        {
            Add(i.opcode.Name);
            if (i.operand is MemberInfo m && m.Name.IndexOf('<') < 0) Add(m.Name);
            else if (i.operand is string || i.operand is int || i.operand is sbyte || i.operand is double) Add(Convert.ToString(i.operand, System.Globalization.CultureInfo.InvariantCulture));
        }
        return h;
    }

    internal static bool BeforeDecide(object __instance, string __0, ref object __result)
    {
        if (stopped || __0 == null) return true;
        try
        {
            if (patterns(__instance) is ICollection c && c.Count > 0) return true;
            // DCM's method also starts the side's memory; a side without one is asked as before.
            if (!((IDictionary)sides(__instance)).Contains(__0)) return true;
            __result = null;
            return false;
        }
        catch (Exception ex) { Stop(ex); return true; }
    }
}
