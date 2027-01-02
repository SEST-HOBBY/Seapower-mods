using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

namespace Mno.Ground;

// A bridge of the world's roads and railways as a target for Dynamic Campaign
// Mod's own strikes, by the way the missile sites go (MissileSiteStrikes.cs):
// what the player has picked on F11, Orders or on the road map is in the strike
// menus of ships and aircraft in reach of it. Number -20000 and below.
internal sealed class BridgeSite : AddedSite
{
    private readonly int key, wide;

    private BridgeSite(int key, GroundRoads.Bridge s, bool rail, string nation) : base(First - key, "bridge_" + key, nation, Called(s, rail), s.Lat, s.Lon) { this.key = key; wide = s.Wide; }

    internal static string Called(GroundRoads.Bridge s, bool rail) => (rail ? "Railway bridge over the " : "Road bridge over the ") + s.River + (s.Town.Length == 0 ? "" : " at " + s.Town);

    private static readonly Dictionary<int, BridgeSite> made = new Dictionary<int, BridgeSite>();
    private static BridgeSite Of(int order)
    {
        int key = First - order; if (key < 0) return null;
        if (made.TryGetValue(key, out var known)) return known;
        bool rail = GroundSim.OfRail(key); var net = rail ? WorldGround.Rails : WorldGround.Roads; int n = key - (rail ? GroundWar.RailBridges : 0);
        return made[key] = n >= net.Spans.Length ? null : new BridgeSite(key, net.Spans[n], rail, net.Countries[net.Roads[net.Spans[n].Road].Country].Nation ?? "");
    }

    private static bool open;
    internal static void Open(Assembly a)
    {
        if (open) return; open = true;
        Books.Add(new Book { Of = Of, Targets = Targets, Report = Report });
        if (!MissileSiteStrikes.Hook(a)) Api.Log("bridges cannot be struck by hand: Dynamic Campaign Mod's strikes could not be read");
    }

    private static IEnumerable<AddedSite> Targets(object state, string side) =>
        !WorldGround.Running || !(Dcm.Record(state)?.War is GroundWar war) ? Enumerable.Empty<AddedSite>() : war.Targets.Where(t => t.Value == side).Select(t => Of(First - t.Key)).Where(s => s != null).ToList();

    internal override string Label => "bridge";
    internal override string Kind => "bridge" + (Nation.Length == 0 ? "" : ", " + WorldSidesRules.Name(Nation));
    internal override string Done => "bridge down";
    internal override string Effect => "While it is down every column and every lorry that comes this way loses about " + GroundWar.WaitAt(wide).ToString("0") + " hours at it, ours too.";
    // Whoever did not pick it defends it.
    internal override string Holder(object state)
    {
        var war = Dcm.Record(state)?.War; string by = war?.Targets.Where(t => t.Key == key).Select(t => t.Value).FirstOrDefault();
        return by != null ? GroundSim.Other(by) : WorldGround.With(state)?.Sim.SideAt(key);
    }
    internal override string Hopes(double weight)
    {
        double needs = GroundWar.BreakWeight(wide), share = weight / needs;
        return share < GroundWar.Holds ? "This is too light to bring it down: it takes " + (needs * GroundWar.Holds).ToString("0") + " of warhead weight at least, and this is " + weight.ToString("0") + "."
            : "If all get through, it is down for about " + Math.Round(GroundWar.RepairFor(wide, share)) + " days.";
    }
    internal override string Landed(object state, string by, double weight, bool nuclear, out bool finished)
    {
        var t = WorldGround.With(state) ?? throw new InvalidOperationException("no ground war in this campaign");
        string said = null; bool down = false;
        t.Change(() => said = t.Sim.Hit(key, weight, nuclear, by, Dcm.Time(state), out down));
        finished = down; return said;
    }

    private static Dictionary<string, int> widths;
    private static Paper Report(string name, string done)
    {
        if (!name.StartsWith("Road bridge over the ", StringComparison.Ordinal) && !name.StartsWith("Railway bridge over the ", StringComparison.Ordinal)) return null;
        if (widths == null)
        {
            widths = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (bool rail in new[] { false, true }) foreach (var s in (rail ? WorldGround.Rails : WorldGround.Roads).Spans) { string n = Called(s, rail); widths[n] = Math.Max(s.Wide, widths.TryGetValue(n, out int w) ? w : 0); }
        }
        double needs = GroundWar.BreakWeight(widths.TryGetValue(name, out int wide) ? wide : 2); int at = done.IndexOf("about ", StringComparison.Ordinal);
        bool down = done.StartsWith("down", StringComparison.Ordinal) && at > 0;
        return new Paper { Stamp = down ? "BRIDGE DOWN" : "STILL STANDING", Label = "BRIDGE", Value = down ? "DOWN" : null, Sub = down ? "to about " + done.Substring(at + 6) : null, Needs = needs, Note = needs.ToString("0") + " brings it down for its full time of repair" };
    }
}
