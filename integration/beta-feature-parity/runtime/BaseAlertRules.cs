using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// What BaseAlerts.cs says about a base that is hit, and how it is kept in a
// save. Plain values only, so BaseAlertTests can check every case.
internal static class BaseAlertRules
{
    internal enum Kind
    {
        AirBase,
        Port,
        Site,
        Bridge,
        OilRig
    }

    internal enum Side
    {
        Ours,
        Allied,
        Enemy,
        Neutral
    }

    // One base destroyed, or an air base that stands but can fly nothing.
    internal struct Hit
    {
        internal Kind Kind;
        internal Side Side;
        internal bool Destroyed;
        internal string Name;
    }

    // The key added to a side's section of a save and to a campaign mission's
    // debrief section. The game ignores a key it does not know.
    internal const string SaveKey = "SESTBasesHit";

    // The game's own land unit classes. Launchers, radars, guns and vehicles
    // are left out: a site has several of each, and the closing report counts
    // them.
    internal static bool TryKind(string subType, out Kind kind)
    {
        switch (subType)
        {
            case "AirBase": kind = Kind.AirBase; return true;
            case "Port": kind = Kind.Port; return true;
            case "Installation": kind = Kind.Site; return true;
            case "Bridge": kind = Kind.Bridge; return true;
            case "OilRig": kind = Kind.OilRig; return true;
            default: kind = Kind.Site; return false;
        }
    }

    private static string Word(Kind kind)
    {
        switch (kind)
        {
            case Kind.AirBase: return "air base";
            case Kind.Port: return "port";
            case Kind.Bridge: return "bridge";
            case Kind.OilRig: return "oil rig";
            default: return "site";
        }
    }

    // "Enemy air base destroyed", "Our air base destroyed", "Enemy runway out".
    internal static string What(Hit hit)
    {
        string whose = hit.Side == Side.Ours ? "Our" : hit.Side == Side.Allied ? "Allied" : hit.Side == Side.Enemy ? "Enemy" : "Neutral";
        return whose + " " + (hit.Destroyed ? Word(hit.Kind) + " destroyed" : "runway out");
    }

    // The line in the mission. name is the game's ${ForcedName}, a link to the
    // base, or the plain name.
    internal static string Alert(Hit hit, string name)
    {
        string colour = hit.Side == Side.Enemy ? "lime" : hit.Side == Side.Neutral ? "yellow" : "red";
        return "<color=" + colour + ">" + What(hit) + ":</color> " + name + "."
            + (hit.Kind == Kind.AirBase ? " No aircraft can take off or land there." : "");
    }

    // The row in the closing report's list.
    internal static string ReportLine(Hit hit) => What(hit) + ": " + hit.Name;

    // The game puts a base's name into markup as it is.
    internal static bool SafeInMarkup(string name) => name.IndexOfAny(new[] { '&', '<', '>', '{', '}' }) < 0;

    internal static string Plain(string name)
    {
        string text = (name ?? "").Replace("&", "and");
        foreach (char c in "<>{}\r\n") text = text.Replace(c.ToString(), "");
        text = text.Trim();
        return text.Length == 0 ? "unnamed" : text;
    }

    // A base destroyed after its runway went out stays one line.
    internal static void Add(List<Hit> list, Hit hit)
    {
        int before = hit.Destroyed ? list.FindIndex(h => !h.Destroyed && h.Kind == hit.Kind && h.Side == hit.Side && h.Name == hit.Name) : -1;
        if (before >= 0) list[before] = hit;
        else list.Add(hit);
    }

    internal static string Write(IEnumerable<Hit> list) =>
        string.Join(",", list.Select(h => (h.Destroyed ? "D" : "R") + ":" + h.Kind + ":" + h.Side + ":" + Uri.EscapeDataString(h.Name)).ToArray());

    internal static List<Hit> Read(string text)
    {
        var list = new List<Hit>();
        foreach (string row in (text ?? "").Split(','))
        {
            string[] part = row.Trim().Split(':');
            if (part.Length != 4 || (part[0] != "D" && part[0] != "R")) continue;
            if (!Enum.IsDefined(typeof(Kind), part[1]) || !Enum.IsDefined(typeof(Side), part[2])) continue;
            list.Add(new Hit
            {
                Destroyed = part[0] == "D",
                Kind = (Kind)Enum.Parse(typeof(Kind), part[1]),
                Side = (Side)Enum.Parse(typeof(Side), part[2]),
                Name = Plain(Uri.UnescapeDataString(part[3]))
            });
        }
        return list;
    }

    // The campaign debrief: one entry for each kind of news, with the names.
    internal static List<KeyValuePair<Hit, string>> Grouped(IEnumerable<Hit> list) =>
        list.GroupBy(What).Select(g => new KeyValuePair<Hit, string>(g.First(), string.Join(", ", g.Select(h => h.Name).ToArray()))).ToList();
}
