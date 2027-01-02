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
    internal string Nation, Kind, Name; // Kind: garrison, garrison 2 and so on, landing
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
                Nation = f[0], Kind = f[1], Landing = f[1] == "landing", Name = f[2], Support = (support[0], support[1]),
                Vehicles = f[3].Split(',').Select(v => { string[] p = v.Split('*', ':'); return (p[1], int.Parse(p[0]), p[2]); }).ToList()
            });
        }
        return list;
    }

    // The marines where a nation has them and they are asked for, else its army.
    // An army may have several (garrison, garrison 2): a place keeps the one
    // its name falls on, so that what was lost there is still of the same kind
    // after a battle and a saved game. Without a place it is the first. The map
    // calls Taiwan by its name, the campaign RoC.
    internal static Battalion Of(IReadOnlyList<Battalion> all, string nation, bool landing, string place = null) => Choice(all, nation, landing, place).FirstOrDefault();

    // The same, and after it the others in turn, for one whose vehicles an add-on no longer has.
    internal static IEnumerable<Battalion> Choice(IReadOnlyList<Battalion> all, string nation, bool landing, string place)
    {
        if (nation == "Taiwan") nation = "RoC";
        if (landing && all.FirstOrDefault(b => b.Landing && b.Nation == nation) is Battalion marines) return new[] { marines };
        var army = all.Where(b => !b.Landing && b.Nation == nation).ToList(); int first = place == null || army.Count < 2 ? 0 : Turn(place, army.Count);
        return army.Skip(first).Concat(army.Take(first));
    }

    // Fowler, Noll and Vo's hash (FNV-1a): the same on every computer, as string.GetHashCode is not.
    private static int Turn(string place, int of) { uint h = 2166136261; foreach (char c in place) h = (h ^ c) * 16777619; h ^= h >> 15; return (int)(h % (uint)of); }
}
