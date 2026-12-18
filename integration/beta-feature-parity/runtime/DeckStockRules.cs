using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// The stores a ship's flight deck still holds when the ship is lost, as
// rounds the cost catalogs can price. Pure: no game types, so the rules are
// tested without the game (DeckStockTests).
//
// Sea Power keeps a deck's air-group stores in two forms (FlightDeck,
// 0.9.3-261216): a pool of ammunition points (_currentAmmo) that every round
// without a SupplyCategory draws on by its AmmoPoints, and a count per
// SupplyCategory (_accountableAmmunition, e.g. AirTorpedo or Harpoon) that
// rounds with that category draw on one by one. Neither names a round, so
// until Runtime 1.10.1 a lost deck left "+ ?" on the stores total.
//
// A category count becomes rounds of that category that this deck's own air
// group loads, split by how often its loadouts carry each one: a near-exact
// count. The points pool becomes the rounds without a category that the air
// group's loadouts carry, in their average share of each loadout's points
// (each aircraft type weighted by the number aboard, at least one; each of
// its loadouts equally), each round's count rounded to the nearest whole
// round: an estimate. Rounds the game charges no points for (AmmoPoints 0)
// cost the pool nothing, so the pool holds none of them. Both are written
// under Prefix, so the rows say they are deck stock and the price lookup,
// which reads the name after the last '/', still prices the round itself.
// Weapons already on an aircraft being readied (a pending launch) left the
// pool when it was readied: they are its loadout's rounds, exactly, and are
// written under their own names.
//
// Unresolved (the total keeps "+ ?") when a category or a positive points
// pool has no round of this air group to stand for it.
internal static class DeckStockRules
{
	internal const string Prefix = "deck/";

	internal sealed class RoundInfo
	{
		internal string Category;

		internal double Points;
	}

	internal sealed class VehicleType
	{
		internal int Aboard;

		internal readonly List<Dictionary<string, int>> Loadouts = new List<Dictionary<string, int>>();
	}

	internal sealed class Result
	{
		internal readonly Dictionary<string, long> Rounds = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

		internal bool Unresolved;

		internal readonly List<string> Notes = new List<string>();
	}

	internal static bool Empty(double points, IDictionary<string, int> categories)
	{
		if (points > 0.0)
		{
			return false;
		}
		if (categories != null)
		{
			foreach (KeyValuePair<string, int> item in categories)
			{
				if (item.Value > 0)
				{
					return false;
				}
			}
		}
		return true;
	}

	internal static Result Convert(double points, IDictionary<string, int> categories, IList<VehicleType> types, Func<string, RoundInfo> info)
	{
		Result result = new Result();
		if (Empty(points, categories))
		{
			return result;
		}
		Dictionary<string, RoundInfo> known = new Dictionary<string, RoundInfo>(StringComparer.OrdinalIgnoreCase);
		Func<string, RoundInfo> lookup = delegate(string name)
		{
			if (!known.TryGetValue(name, out var value))
			{
				value = info(name);
				known[name] = value;
			}
			return value;
		};
		if (categories != null)
		{
			foreach (KeyValuePair<string, int> item in Sorted(categories))
			{
				if (item.Value <= 0)
				{
					continue;
				}
				Dictionary<string, double> weights = CategoryWeights(item.Key, types, lookup);
				if (weights.Count == 0)
				{
					result.Unresolved = true;
					result.Notes.Add("no round of category " + item.Key + " in the air group");
					continue;
				}
				foreach (KeyValuePair<string, long> split in Split(item.Value, weights))
				{
					Add(result.Rounds, Prefix + split.Key, split.Value);
				}
			}
		}
		if (points > 0.0)
		{
			Dictionary<string, double> shares = PointShares(types, lookup);
			if (shares.Count == 0)
			{
				result.Unresolved = true;
				result.Notes.Add("no round without a category draws on the points pool");
			}
			else
			{
				foreach (KeyValuePair<string, double> share in Sorted(shares))
				{
					double each = lookup(share.Key).Points;
					long count = (long)Math.Floor(points * share.Value / each + 0.5);
					if (count > 0)
					{
						Add(result.Rounds, Prefix + share.Key, count);
					}
				}
			}
		}
		return result;
	}

	// Rounds already loaded on aircraft being readied: their loadout, times
	// the number launching.
	internal static void AddLoadout(Dictionary<string, long> rounds, IDictionary<string, int> loadout, int count)
	{
		if (loadout == null || count <= 0)
		{
			return;
		}
		foreach (KeyValuePair<string, int> item in loadout)
		{
			if (!string.IsNullOrWhiteSpace(item.Key) && item.Value > 0)
			{
				Add(rounds, item.Key, checked((long)item.Value * count));
			}
		}
	}

	internal static string Display(string key)
	{
		return (key != null && key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) ? (key.Substring(Prefix.Length) + " (deck stock, est.)") : key;
	}

	private static double Weight(VehicleType type)
	{
		return Math.Max(1, type.Aboard);
	}

	private static bool Usable(RoundInfo round)
	{
		return round != null;
	}

	private static Dictionary<string, double> CategoryWeights(string category, IList<VehicleType> types, Func<string, RoundInfo> lookup)
	{
		Dictionary<string, double> weights = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
		if (types == null)
		{
			return weights;
		}
		foreach (VehicleType type in types)
		{
			if (type == null || type.Loadouts.Count == 0)
			{
				continue;
			}
			double each = Weight(type) / (double)type.Loadouts.Count;
			foreach (Dictionary<string, int> loadout in type.Loadouts)
			{
				if (loadout == null)
				{
					continue;
				}
				foreach (KeyValuePair<string, int> item in loadout)
				{
					if (item.Value <= 0 || string.IsNullOrWhiteSpace(item.Key))
					{
						continue;
					}
					RoundInfo round = lookup(item.Key);
					if (Usable(round) && string.Equals(round.Category, category, StringComparison.OrdinalIgnoreCase))
					{
						weights[item.Key] = (weights.TryGetValue(item.Key, out var value) ? value : 0.0) + each * item.Value;
					}
				}
			}
		}
		return weights;
	}

	private static Dictionary<string, double> PointShares(IList<VehicleType> types, Func<string, RoundInfo> lookup)
	{
		Dictionary<string, double> shares = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
		double total = 0.0;
		if (types == null)
		{
			return shares;
		}
		foreach (VehicleType type in types)
		{
			if (type == null)
			{
				continue;
			}
			List<Dictionary<string, double>> drawing = new List<Dictionary<string, double>>();
			foreach (Dictionary<string, int> loadout in type.Loadouts)
			{
				if (loadout == null)
				{
					continue;
				}
				Dictionary<string, double> points = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
				double sum = 0.0;
				foreach (KeyValuePair<string, int> item in loadout)
				{
					if (item.Value <= 0 || string.IsNullOrWhiteSpace(item.Key))
					{
						continue;
					}
					RoundInfo round = lookup(item.Key);
					if (Usable(round) && string.IsNullOrEmpty(round.Category) && round.Points > 0.0 && !double.IsInfinity(round.Points))
					{
						double value = round.Points * item.Value;
						points[item.Key] = (points.TryGetValue(item.Key, out var old) ? old : 0.0) + value;
						sum += value;
					}
				}
				if (sum > 0.0)
				{
					foreach (string key in new List<string>(points.Keys))
					{
						points[key] /= sum;
					}
					drawing.Add(points);
				}
			}
			if (drawing.Count == 0)
			{
				continue;
			}
			double each = Weight(type) / (double)drawing.Count;
			foreach (Dictionary<string, double> loadout in drawing)
			{
				foreach (KeyValuePair<string, double> item in loadout)
				{
					shares[item.Key] = (shares.TryGetValue(item.Key, out var value) ? value : 0.0) + each * item.Value;
				}
			}
			total += Weight(type);
		}
		if (total > 0.0)
		{
			foreach (string key in new List<string>(shares.Keys))
			{
				shares[key] /= total;
			}
		}
		return shares;
	}

	// Largest remainder: the parts always add up to the whole count.
	private static List<KeyValuePair<string, long>> Split(int count, Dictionary<string, double> weights)
	{
		double total = 0.0;
		foreach (double value in weights.Values)
		{
			total += value;
		}
		List<KeyValuePair<string, double>> order = Sorted(weights);
		List<KeyValuePair<string, long>> parts = new List<KeyValuePair<string, long>>();
		List<KeyValuePair<int, double>> remainders = new List<KeyValuePair<int, double>>();
		long given = 0L;
		for (int i = 0; i < order.Count; i++)
		{
			double exact = count * order[i].Value / total;
			long whole = (long)Math.Floor(exact);
			parts.Add(new KeyValuePair<string, long>(order[i].Key, whole));
			remainders.Add(new KeyValuePair<int, double>(i, exact - whole));
			given += whole;
		}
		remainders.Sort(delegate(KeyValuePair<int, double> a, KeyValuePair<int, double> b)
		{
			int num = b.Value.CompareTo(a.Value);
			return (num != 0) ? num : a.Key.CompareTo(b.Key);
		});
		for (int j = 0; given < count && j < remainders.Count; j++, given++)
		{
			int index = remainders[j].Key;
			parts[index] = new KeyValuePair<string, long>(parts[index].Key, parts[index].Value + 1);
		}
		parts.RemoveAll((KeyValuePair<string, long> p) => p.Value <= 0);
		return parts;
	}

	private static List<KeyValuePair<string, T>> Sorted<T>(IEnumerable<KeyValuePair<string, T>> items)
	{
		List<KeyValuePair<string, T>> list = new List<KeyValuePair<string, T>>(items);
		list.Sort((KeyValuePair<string, T> a, KeyValuePair<string, T> b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
		return list;
	}

	private static void Add(Dictionary<string, long> rounds, string key, long count)
	{
		rounds[key] = checked((rounds.TryGetValue(key, out var value) ? value : 0) + count);
	}
}
