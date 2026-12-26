using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// Who commands a friendly force in a GCO battle: the player, unless the force
// is on a planned task. Rules only, on plain values; WorldBattleCommand.cs
// reads Dynamic Campaign Mod.
internal static class WorldBattleCommandRules
{
    // One friendly unit or group that Dynamic Campaign Mod would leave to its
    // own commander. Bond: what it cannot be parted from in a battle, its task
    // force or the air base it flies from. The game bases an aircraft only on a
    // field or ship of its own side, so they change hands together.
    internal sealed class Force
    {
        internal object Item;
        internal string Bond;
        internal bool Aircraft;
        internal string Task;
    }

    // Dynamic Campaign Mod's MissionKind by name. A patrol, a hunt, a search,
    // air cover or guarding a base is waiting for the enemy, not a task a
    // battle would break off, so those are not here.
    private static readonly Dictionary<string, string> Tasks = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Escort"] = "escorting a convoy",
        ["Invade"] = "a landing",
        ["LandBeach"] = "a landing",
        ["CoverLanding"] = "covering a landing",
        ["StrikeBase"] = "a planned strike on a base",
        ["StrikeRail"] = "a planned strike on a rail target",
        ["StrikeSite"] = "a planned strike on a site",
        ["FrontSupport"] = "supporting a land front",
        ["SupplyHarbour"] = "supplying a harbour",
        ["Replenish"] = "replenishing at sea",
    };

    internal static IEnumerable<string> TaskKinds => Tasks.Keys;

    internal static string TaskOf(string missionKind) =>
        missionKind != null && Tasks.TryGetValue(missionKind, out string words) ? words : null;

    // The forces that stay with their own commander. A bond keeps its
    // commander when a ship group in it is on a task, or when every aircraft in
    // it is; one free aircraft at a base brings the base and its aircraft to
    // the player, because he could not fly it otherwise.
    internal static List<Force> Kept(IEnumerable<Force> forces)
    {
        var kept = new List<Force>();
        foreach (var bond in forces.GroupBy(f => f.Bond, StringComparer.Ordinal))
        {
            var aircraft = bond.Where(f => f.Aircraft).ToList();
            if (bond.Any(f => !f.Aircraft && f.Task != null) || (aircraft.Count > 0 && aircraft.All(f => f.Task != null)))
                kept.AddRange(bond);
        }
        return kept;
    }

    // "Convoy 12 (a convoy under way), Raven 2 (a planned strike on a base)"
    internal static string Named(IEnumerable<KeyValuePair<string, string>> forces) =>
        string.Join(", ", forces.Select(f => f.Value == null ? f.Key : f.Key + " (" + f.Value + ")").Distinct());

    // The line above the groups on DCM's Deploy tab.
    internal static string DeployLine(string kept) => string.IsNullOrEmpty(kept)
        ? "You command every friendly group in this battle."
        : "You command every friendly group in this battle but those on a planned task, which fight beside you under their own commanders: " + kept + ".";

    // DCM's line for joining another command's battle says "the others stay
    // with their commanders"; any other line is returned as it is.
    internal static string JoinLine(string line) =>
        line?.Replace("; the others stay with their commanders.", "; so are the others, but for those on a planned task.");
}
