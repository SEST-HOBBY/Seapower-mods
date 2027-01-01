using System;
using System.Collections.Generic;
using System.Linq;

namespace Sest.RuntimeFixes;

// What an aircraft of a campaign flight still carries when a battle begins,
// and how the battle's file says so (FlightStores.cs). No game types.
internal static class FlightStoresRules
{
    // The rounds one hardpoint system takes aboard with the loadout.
    internal sealed class Rack
    {
        internal string System;
        internal readonly Dictionary<string, int> Rounds = new Dictionary<string, int>(StringComparer.Ordinal);
    }

    // Dynamic Campaign Mod's own share of a flight's rounds for one of its
    // aircraft (WeaponExchange.FlightShare), so the shares add up to what the
    // flight has left.
    internal static int Share(int left, int count, int index)
    {
        if (left <= 0) return 0;
        count = Math.Max(1, count);
        return left / count + (index >= 0 && index < left % count ? 1 : 0);
    }

    // Does the flight have every round its loadout gives it? Then there is
    // nothing to say and no file to read.
    internal static bool Full(IReadOnlyDictionary<string, int> loadout, IReadOnlyDictionary<string, int> flight, bool unarmed, int aircraft) =>
        loadout.Count == 0 || !unarmed && flight.Count > 0 && loadout.All(w => !flight.TryGetValue(w.Key, out int left) || left >= w.Value * aircraft);

    // system -> "round,count|round,count" for the systems that are not full.
    // loadout is Dynamic Campaign Mod's own count for one aircraft, without
    // drop tanks: only a round both counts agree on is touched, so a tank, a gun
    // or a store read differently one day stays as the loadout has it. So does
    // a round the campaign does not know for this flight (a mod update gave the
    // loadout another missile since take-off). A flight that took off unarmed,
    // or has no list at all, carries nothing.
    internal static List<KeyValuePair<string, string>> Left(IList<Rack> racks, IReadOnlyDictionary<string, int> loadout, IReadOnlyDictionary<string, int> flight, bool unarmed, int aircraft, int index)
    {
        bool none = unarmed || flight.Count == 0;
        var gone = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string round in racks.SelectMany(r => r.Rounds.Keys).Distinct())
        {
            int left = 0, full = racks.Sum(r => r.Rounds.TryGetValue(round, out int n) ? n : 0);
            if (!loadout.TryGetValue(round, out int each) || each != full) continue;
            if (!none && !flight.TryGetValue(round, out left)) continue;
            int missing = full - (none ? 0 : Share(left, aircraft, index));
            if (missing > 0) gone[round] = missing;
        }
        var lines = new List<KeyValuePair<string, string>>();
        foreach (var rack in racks)
        {
            var parts = new List<string>();
            foreach (var held in rack.Rounds)
            {
                if (!gone.TryGetValue(held.Key, out int missing) || missing == 0) continue;
                int taken = Math.Min(missing, held.Value);
                gone[held.Key] = missing - taken;
                parts.Add(held.Key + "," + (held.Value - taken));
            }
            if (parts.Count > 0) lines.Add(new KeyValuePair<string, string>(rack.System, string.Join("|", parts)));
        }
        return lines;
    }

    // The hardpoint systems of an aircraft's file with the rounds the loadout
    // hangs on them, read as the game and Dynamic Campaign Mod read them: a
    // station names a round and a pattern of positions, or a rack (Type
    // Container) that names the round and its number. value(section, key) is the
    // aircraft's file; ammo(name) is an ammunition file's, null when absent;
    // dated turns a DateBased_ name into the year's round.
    internal static List<Rack> Racks(Func<string, string, string> value, Func<string, Func<string, string, string>> ammo, Func<string, string> dated, string loadout, string nation = null)
    {
        var racks = new List<Rack>();
        int systems = Number(value("WeaponSystems", "NumberOfWeaponSystems"), 0);
        for (int j = 1; j <= systems; j++)
        {
            string system = "WeaponSystem" + j;
            // The other kinds (gun, chaff) are no stores of the flight's.
            if (!Clean(value(system, "Type")).Equals("Hardpoint", StringComparison.OrdinalIgnoreCase)) continue;
            var rack = new Rack { System = system };
            int stations = Number(value(system, "NumberOfStations"), 1);
            // A nation's own version of the loadout, which the game prefers.
            string own = system + loadout + "_" + nation, section = !string.IsNullOrEmpty(nation) && Enumerable.Range(1, stations).Any(k => Clean(value(own, "Station" + k)).Length > 0) ? own : system + loadout;
            for (int k = 1; k <= stations; k++)
            {
                string[] station = Clean(value(section, "Station" + k)).Split('|');
                string round = (dated(station[0].Trim()) ?? "").Trim();
                if (round.Length == 0) continue;
                int count = station.Length > 1 ? Math.Max(1, Clean(value(system, station[1].Trim() + "Positions")).Split('|').Length) : 1;
                var file = ammo(round);
                if (file == null) continue;
                if (Clean(file("General", "Type")).Equals("Container", StringComparison.OrdinalIgnoreCase))
                {
                    round = Clean(file("Ammunition", "Ammunition"));
                    count *= Number(file("Ammunition", "NumberOfAttachments"), 1);
                }
                if (round.Length == 0 || count < 1) continue;
                rack.Rounds.TryGetValue(round, out int held);
                rack.Rounds[round] = held + count;
            }
            if (rack.Rounds.Count > 0) racks.Add(rack);
        }
        return racks;
    }

    private static string Clean(string text) => (text ?? "").Split(new[] { "//" }, StringSplitOptions.None)[0].Split('#')[0].Trim();

    private static int Number(string text, int missing) => int.TryParse(Clean(text), out int n) ? n : missing;
}
