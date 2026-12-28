using System;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Who may order the first use of nuclear weapons in Global Command Operations
// (owner, 27 December 2026: "once you've reached a certain rank in career, it
// would make sense to be able to initiate"). NuclearRules.FirstUseRank has the
// rank. The same rank brings the missile forces ashore under his command. A
// Theatre Commander campaign keeps the lock of 26 December: it opens when the
// war escalates.
internal static class NuclearAuthority
{
    private static FieldInfo mode;
    private static MethodInfo rankIndex, rankName;
    private static bool bound;

    internal static void Install(Assembly a)
    {
        try { Bind(a); }
        catch (Exception ex) { bound = false; Api.LogFailure("GCO nuclear authority by rank not installed; nobody orders a first use", ex); }
    }

    internal static void Bind(Assembly a)
    {
        Type D(string n) => Api.Type(a, "DynamicCampaignMod.Core." + n);
        Type state = D("State.CampaignState");
        mode = WorldScore.F(state, "Mode");
        rankIndex = WorldScore.M(D("Sim.PlayerCommander"), "RankIndex", typeof(int), state);
        rankName = WorldScore.M(D("Sim.Promotions"), "RankName", typeof(string), state, typeof(int));
        bound = true;
    }

    private static bool Career(object state) => bound && !NuclearRules.Never && mode.GetValue(state).ToString() == "Career";

    internal static bool May(object state) => Career(state) && (int)rankIndex.Invoke(null, new[] { state }) >= NuclearRules.FirstUseRank;

    // The rank's name in his navy; null outside a Career, or if no rank may.
    internal static string Words(object state) => Career(state) && NuclearRules.FirstUseRank <= 5 ? rankName.Invoke(null, new[] { state, (object)Math.Max(0, NuclearRules.FirstUseRank) }) as string : null;
}
