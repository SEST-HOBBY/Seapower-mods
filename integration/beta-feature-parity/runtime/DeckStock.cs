using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Sest.RuntimeFixes;

// Reads a lost ship's flight deck for DeckStockRules (Runtime 1.10.1). Bound
// on its own: if a game build lacks any of these members, the deck stays
// "+ ?" as before and the rest of the combat inventory capture is unchanged.
internal static class DeckStock
{
	private static FieldInfo vehicles;

	private static FieldInfo loadouts;

	private static FieldInfo vehicleKind;

	private static PropertyInfo numbers;

	private static PropertyInfo amounts;

	private static PropertyInfo tasks;

	private static PropertyInfo taskVehicle;

	private static PropertyInfo taskCount;

	private static FieldInfo taskLoadout;

	private static Type pendingType;

	private static MethodInfo openIni;

	private static MethodInfo readValue;

	// The deck's task list, read through FlightDeck.FlightDeckTasks. A
	// delegate so the type-level test can read the same list without running
	// FlightDeck's static constructor, which needs Unity's class library.
	private static Func<object, IEnumerable> readTasks;

	private static readonly Dictionary<string, DeckStockRules.RoundInfo> rounds = new Dictionary<string, DeckStockRules.RoundInfo>(StringComparer.OrdinalIgnoreCase);

	internal static bool Bound { get; private set; }

	internal static void Bind(Assembly game, Type deckType, MethodInfo iniReadValue)
	{
		Bound = false;
		Type vehicle = Api.Type(game, "SeaPower.VehicleTypeOnBoard");
		Type loadout = Api.Type(game, "SeaPower.Loadout");
		Type task = Api.Type(game, "SeaPower.FlightDeckTask");
		pendingType = Api.Type(game, "SeaPower.PendingLaunchTask");
		Type ini = Api.Type(game, "SeaPower.IniHandler");
		vehicles = Field(deckType, "_vehiclesOnBoard");
		loadouts = Field(vehicle, "_loadouts");
		vehicleKind = Field(vehicle, "_objectType");
		numbers = Property(vehicle, "Numbers", typeof(int));
		amounts = Property(loadout, "AmmunitionAmounts", typeof(Dictionary<string, int>));
		tasks = Property(deckType, "FlightDeckTasks");
		taskVehicle = Property(task, "VehicleType", vehicle);
		taskCount = Property(pendingType, "LaunchCount", typeof(int));
		taskLoadout = Field(pendingType, "_loadoutIndex", typeof(int));
		openIni = Api.Method(Api.Type(game, "SeaPower.Utils"), "openIniFile", ini, typeof(string), typeof(string), typeof(bool), typeof(bool));
		readValue = iniReadValue;
		readTasks = (object owner) => (IEnumerable)tasks.GetValue(owner, null);
		if (!typeof(IEnumerable).IsAssignableFrom(vehicles.FieldType) || !typeof(IList).IsAssignableFrom(loadouts.FieldType) || !typeof(IEnumerable).IsAssignableFrom(tasks.PropertyType) || !vehicleKind.FieldType.IsEnum || !pendingType.IsSubclassOf(task))
		{
			throw new MissingMemberException("flight deck stock API");
		}
		rounds.Clear();
		Bound = true;
	}

	private static FieldInfo Field(Type type, string name, Type expected = null)
	{
		FieldInfo field = type.GetField(name, Api.All);
		if (field == null || (expected != null && field.FieldType != expected))
		{
			throw new MissingFieldException(type.FullName, name);
		}
		return field;
	}

	private static PropertyInfo Property(Type type, string name, Type expected = null)
	{
		PropertyInfo property = type.GetProperty(name, Api.All);
		if (property == null || property.GetGetMethod(true) == null || (expected != null && property.PropertyType != expected))
		{
			throw new MissingMemberException(type.FullName, name);
		}
		return property;
	}

	// The object type of a vehicle aboard (Aircraft, Helicopter, ...), for an
	// aircraft lost on deck.
	internal static string VehicleKind(object vehicle)
	{
		return (!Bound || vehicle == null) ? null : vehicleKind.GetValue(vehicle)?.ToString();
	}

	// What the game's loadout reader reads for a round (Utils.GetAmmoLoadInfo
	// on 261216): its SupplyCategory, and its AmmoPoints with 0 when absent.
	// Null when the round has no file, as the game skips it then.
	private static DeckStockRules.RoundInfo Round(string name)
	{
		if (rounds.TryGetValue(name, out var value))
		{
			return value;
		}
		value = null;
		object ini = openIni.Invoke(null, new object[4]
		{
			"/ammunition",
			"/" + name + ".ini",
			false,
			true
		});
		if (ini != null)
		{
			string category = (string)readValue.Invoke(ini, new object[4] { "General", "SupplyCategory", string.Empty, false });
			string text = (string)readValue.Invoke(ini, new object[4] { "General", "AmmoPoints", string.Empty, false });
			double result;
			value = new DeckStockRules.RoundInfo
			{
				Category = category ?? string.Empty,
				Points = (double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out result) && result > 0.0 && !double.IsInfinity(result)) ? result : 0.0
			};
		}
		rounds[name] = value;
		return value;
	}

	private static Dictionary<string, int> Amounts(object loadout)
	{
		Dictionary<string, int> dictionary = (loadout != null) ? (amounts.GetValue(loadout, null) as Dictionary<string, int>) : null;
		return (dictionary != null) ? new Dictionary<string, int>(dictionary, StringComparer.OrdinalIgnoreCase) : null;
	}

	// Adds the deck's stores to ammo. True when all of it became rounds;
	// false leaves the capture "+ ?".
	internal static bool Capture(object deck, double points, IDictionary categories, Dictionary<string, long> ammo)
	{
		if (!Bound || deck == null || double.IsNaN(points) || points < 0.0)
		{
			return false;
		}
		Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		if (categories != null)
		{
			foreach (DictionaryEntry item in categories)
			{
				int value = Convert.ToInt32(item.Value, CultureInfo.InvariantCulture);
				if (item.Key is string key && value > 0)
				{
					counts[key] = value;
				}
			}
		}
		Dictionary<string, long> loaded = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
		List<DeckStockRules.VehicleType> list = new List<DeckStockRules.VehicleType>();
		foreach (object vehicle in (IEnumerable)vehicles.GetValue(deck))
		{
			if (vehicle == null)
			{
				continue;
			}
			DeckStockRules.VehicleType type = new DeckStockRules.VehicleType
			{
				Aboard = (int)numbers.GetValue(vehicle, null)
			};
			foreach (object loadout in (IEnumerable)loadouts.GetValue(vehicle))
			{
				Dictionary<string, int> amounts = Amounts(loadout);
				if (amounts != null)
				{
					type.Loadouts.Add(amounts);
				}
			}
			list.Add(type);
		}
		foreach (object task in readTasks(deck) ?? new object[0])
		{
			if (task == null || !pendingType.IsInstanceOfType(task))
			{
				continue;
			}
			object vehicle = taskVehicle.GetValue(task, null);
			int count = (int)taskCount.GetValue(task, null);
			int index = (int)taskLoadout.GetValue(task);
			IList list2 = (vehicle != null) ? (loadouts.GetValue(vehicle) as IList) : null;
			if (list2 == null || index < 0 || index >= list2.Count)
			{
				if (count > 0)
				{
					return false;
				}
				continue;
			}
			DeckStockRules.AddLoadout(loaded, Amounts(list2[index]), count);
		}
		DeckStockRules.Result result = DeckStockRules.Convert(points, counts, list, Round);
		foreach (KeyValuePair<string, long> item2 in loaded)
		{
			ammo[item2.Key] = checked(InventoryLedger.Get(ammo, item2.Key) + item2.Value);
		}
		foreach (KeyValuePair<string, long> item3 in result.Rounds)
		{
			ammo[item3.Key] = checked(InventoryLedger.Get(ammo, item3.Key) + item3.Value);
		}
		return !result.Unresolved;
	}
}
