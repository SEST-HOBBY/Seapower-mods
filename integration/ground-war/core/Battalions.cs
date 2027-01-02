using System;
using System.Collections.Generic;
using System.Linq;

namespace Mno.Ground;

// What a battalion of a nation's army, and of its marines, goes into battle
// with (pack/battalions.tsv, written by data/battalions.py from the sourced
// list data/battalions.json).
internal sealed class Battalion
{
    internal const string Format = "mno-ground-battalions/1";
    internal string Nation, Name;
    internal bool Landing;
    internal List<(string Unit, int Count, string Role)> Vehicles;
    internal (string Unit, string Role) Support;
    internal IEnumerable<(string Unit, string Role)> Units => Vehicles.Select(v => (v.Unit, v.Role)).Append(Support);

    internal static List<Battalion> Read(string text)
    {
        string[] lines = text.Replace("\r", "").Split('\n');
        if (lines[0] != Format) throw new FormatException("not a list of battalions");
        var list = new List<Battalion>();
        foreach (string line in lines.Skip(1).Where(l => l.Length > 0))
        {
            string[] f = line.Split('\t'), support = f[4].Split(':');
            list.Add(new Battalion
            {
                Nation = f[0], Landing = f[1] == "landing", Name = f[2], Support = (support[0], support[1]),
                Vehicles = f[3].Split(',').Select(v => { string[] p = v.Split('*', ':'); return (p[1], int.Parse(p[0]), p[2]); }).ToList()
            });
        }
        return list;
    }

    // The marines where a nation has them and they are asked for, else its army.
    // The map calls Taiwan by its name, the campaign RoC.
    internal static Battalion Of(IReadOnlyList<Battalion> all, string nation, bool landing)
    {
        if (nation == "Taiwan") nation = "RoC";
        return (landing ? all.FirstOrDefault(b => b.Landing && b.Nation == nation) : null) ?? all.FirstOrDefault(b => !b.Landing && b.Nation == nation);
    }
}
