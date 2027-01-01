using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// The thin layer between MNO's ground war and Dynamic Campaign Mod: every member
// of DCM's campaign that more than one part of this project reads is bound here
// once, by name and type, and refused if DCM has changed it. The rules in core/
// know nothing of DCM.
internal sealed class GroundRecord : CampaignScore.IPart
{
    internal Pace Pace = new Pace();
    internal GroundWar War = new GroundWar();
    public Dictionary<string, object> Save() => new Dictionary<string, object> { ["pace"] = Pace.Save(), ["war"] = War.Save() };
    internal static GroundRecord Load(Dictionary<string, object> kept) => new GroundRecord
    {
        Pace = kept.TryGetValue("pace", out object pace) ? Pace.Load((Dictionary<string, object>)pace) ?? new Pace() : new Pace(),
        War = kept.TryGetValue("war", out object war) ? GroundWar.Load((Dictionary<string, object>)war) ?? new GroundWar() : new GroundWar()
    };
}

internal static class Dcm
{
    internal const string Core = "DynamicCampaignMod.Core.";
    internal static Type State, Sim, Definition, Base, Point, Kinds, Level;
    internal static FieldInfo SimState, Now, Player, Pending, DefinitionOf, Bases, BaseId, BaseName, BaseKind, Lat, Lon;
    internal static MethodInfo Advance, OwnerOf, BaseOf, Position, TellOf;
    internal static object Notice, Routine;
    private static bool bound;

    internal static Type T(Assembly a, string name) => Api.Type(a, Core + name);
    internal static FieldInfo F(Type t, string name, Type expected = null) => WorldScore.F(t, name, expected);
    internal static MethodInfo M(Type t, string name, Type returns, params Type[] parameters) => WorldScore.M(t, name, returns, parameters);
    internal static Type List(Type of) => typeof(List<>).MakeGenericType(of);
    internal static Type Maybe(Type of) => typeof(Nullable<>).MakeGenericType(of);
    internal static IEnumerable<object> Each(object list) => list == null ? Enumerable.Empty<object>() : ((IEnumerable)list).Cast<object>();

    internal static void Bind(Assembly a)
    {
        if (bound) return;
        Type text = typeof(string), number = typeof(double);
        State = T(a, "State.CampaignState"); Sim = T(a, "Sim.CampaignSim"); Definition = T(a, "Data.CampaignDefinition"); Base = T(a, "Data.BaseDefinition"); Point = T(a, "Geo.GeoPoint"); Kinds = T(a, "State.MessageKind"); Level = T(a, "State.MessageLevel");
        SimState = F(Sim, "State", State); Now = F(State, "Now", typeof(DateTime)); Player = F(State, "PlayerSideId", text); Pending = F(State, "PendingEngagement"); DefinitionOf = F(State, "Definition", Definition);
        Bases = F(Definition, "bases", List(Base)); BaseId = F(Base, "id", text); BaseName = F(Base, "name", text); BaseKind = F(Base, "kind"); Lat = F(Point, "Lat", number); Lon = F(Point, "Lon", number);
        Advance = M(Sim, "Advance", typeof(void), typeof(DateTime)); OwnerOf = M(State, "OwnerOf", text, text); BaseOf = M(State, "Base", Base, text); Position = M(State, "Position", Point, Base);
        TellOf = M(State, "Tell", T(a, "State.SideMessage"), text, text, Kinds, Level, Maybe(Point), typeof(int));
        Notice = Enum.Parse(Level, "Notice"); Routine = Enum.Parse(Level, "Routine");
        foreach (string k in new[] { "Battle", "Supply", "Landing" }) Enum.Parse(Kinds, k);
        bound = true;
    }

    // The ground war's own record of this campaign; null outside Global Command Operations.
    internal static GroundRecord Record(object state) => WorldScore.ScoreOf(state)?.Part("ground", GroundRecord.Load);
    internal static DateTime Time(object state) => (DateTime)Now.GetValue(state);
    internal static (double Lat, double Lon) At(object point) => ((double)Lat.GetValue(point), (double)Lon.GetValue(point));
    internal static object Spot(double lat, double lon) => Activator.CreateInstance(Point, lat, lon);
    internal static object Tell(object state, string side, string what, string kind = "Battle", bool notice = true, object where = null) =>
        TellOf.Invoke(state, new[] { side, what, Enum.Parse(Kinds, kind), notice ? Notice : Routine, where, 0 });
    internal static double Nm(object state, string from, string to)
    {
        object a = from == null ? null : BaseOf.Invoke(state, new object[] { from }), b = to == null ? null : BaseOf.Invoke(state, new object[] { to });
        if (a == null || b == null) return 0;
        var p = At(Position.Invoke(state, new[] { a })); var q = At(Position.Invoke(state, new[] { b }));
        return WorldScore.Miles(p.Lat, p.Lon, q.Lat, q.Lon);
    }
}
