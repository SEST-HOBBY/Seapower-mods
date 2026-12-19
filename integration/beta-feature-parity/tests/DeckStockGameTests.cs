using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

// Runtime 1.10.1 DeckStock against the real game types (Seapower-Scripts as
// captured): binds through CampaignInventory.Bind, then walks a FlightDeck,
// its VehicleTypeOnBoard list, their Loadouts and a PendingLaunchTask built
// from the game's own classes. The game's ini reader is replaced by a
// stand-in holding the rounds' AmmoPoints and SupplyCategory, since the game's
// file system needs Unity. No game execution.
static class DeckStockGameTests
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }

    sealed class FakeIni
    {
        public string Name;
        static readonly Dictionary<string, string[]> Rounds = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) {
            ["wp_umgt-1"] = new[] { "AirTorpedo", "" },
            ["wp_rgb-nm1"] = new[] { "", "5" },
            ["wp_fab-250"] = new[] { "", "50" },
        };
        public static object Open(string root, string name, bool log, bool cache)
        {
            string stem = Path.GetFileNameWithoutExtension(name.TrimStart('/'));
            return root == "/ammunition" && Rounds.ContainsKey(stem) ? new FakeIni { Name = stem } : null;
        }
        public string Read(string section, string key, string fallback, bool log)
        {
            if (section != "General") return fallback;
            string[] v = Rounds[Name];
            string value = key == "SupplyCategory" ? v[0] : key == "AmmoPoints" ? v[1] : null;
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
    }

    static object New(Type type) => FormatterServices.GetUninitializedObject(type);
    static void Set(object o, string field, object value) => o.GetType().GetField(field, All).SetValue(o, value);
    static void SetIn(Type type, object o, string field, object value) => type.GetField(field, All).SetValue(o, value);

    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            string p = Path.Combine(args[0], new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        var game = Assembly.LoadFrom(Path.Combine(args[0], "Seapower-Scripts.dll"));
        var rt = Assembly.LoadFrom(args[1]);
        rt.GetType("Sest.RuntimeFixes.CampaignInventory", true).GetMethod("Bind", All).Invoke(null, new object[] { game });
        Type deckStock = rt.GetType("Sest.RuntimeFixes.DeckStock", true);
        Check((bool)deckStock.GetProperty("Bound", All).GetValue(null), "DeckStock binds on this game build through CampaignInventory.Bind");
        deckStock.GetField("openIni", All).SetValue(null, typeof(FakeIni).GetMethod("Open"));
        deckStock.GetField("readValue", All).SetValue(null, typeof(FakeIni).GetMethod("Read"));
        // FlightDeck's static constructor needs Unity's class library, so the
        // task list is read from the property's own backing field here.
        Type deckTypeForTasks = game.GetType("SeaPower.FlightDeck", true);
        Check(deckTypeForTasks.GetProperty("FlightDeckTasks", All).GetGetMethod(true) != null, "FlightDeck.FlightDeckTasks has a getter");
        deckStock.GetField("readTasks", All).SetValue(null, (Func<object, IEnumerable>)(o => (IEnumerable)deckTypeForTasks.GetField("<FlightDeckTasks>k__BackingField", All).GetValue(o)));

        Type deckType = game.GetType("SeaPower.FlightDeck", true);
        Type vehicleType = game.GetType("SeaPower.VehicleTypeOnBoard", true);
        Type loadoutType = game.GetType("SeaPower.Loadout", true);
        Type taskType = game.GetType("SeaPower.FlightDeckTask", true);
        Type pendingType = game.GetType("SeaPower.PendingLaunchTask", true);
        Type objectType = game.GetType("SeaPower.ObjectBase+ObjectType", true);

        Func<Dictionary<string, int>, object> loadout = amounts => {
            object l = New(loadoutType);
            loadoutType.GetProperty("AmmunitionAmounts", All).SetValue(l, amounts);
            return l;
        };
        // A Ka-27 type, launched (none aboard): an ASW fit and a bomb fit.
        object ka27 = New(vehicleType);
        Set(ka27, "_fileName", "wp_ka-27");
        Set(ka27, "_objectType", Enum.Parse(objectType, "Helicopter"));
        Set(ka27, "_numbers", 0);
        var loadouts = (IList)Activator.CreateInstance(vehicleType.GetField("_loadouts", All).FieldType);
        loadouts.Add(loadout(new Dictionary<string, int> { ["wp_umgt-1"] = 1, ["wp_rgb-nm1"] = 12 }));
        loadouts.Add(loadout(new Dictionary<string, int> { ["wp_fab-250"] = 2 }));
        Set(ka27, "_loadouts", loadouts);

        object deck = New(deckType);
        var vehicles = (IList)Activator.CreateInstance(deckType.GetField("_vehiclesOnBoard", All).FieldType);
        vehicles.Add(ka27);
        Set(deck, "_vehiclesOnBoard", vehicles);
        var tasks = (IList)Activator.CreateInstance(deckType.GetProperty("FlightDeckTasks", All).PropertyType);
        // One Ka-27 being readied with the ASW fit, and a plain deck task.
        object pending = New(pendingType);
        SetIn(taskType, pending, "<VehicleType>k__BackingField", ka27);
        SetIn(pendingType, pending, "_launchCount", 1);
        SetIn(pendingType, pending, "_loadoutIndex", 0);
        tasks.Add(pending);
        tasks.Add(New(taskType));
        SetIn(deckType, deck, "<FlightDeckTasks>k__BackingField", tasks);
        var categories = new Dictionary<string, int> { ["AirTorpedo"] = 4 };
        Set(deck, "_currentAmmo", 200f);
        Set(deck, "_accountableAmmunition", categories);

        var ammo = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase) { ["wp_cal_130mm"] = 998 };
        var capture = deckStock.GetMethod("Capture", All);
        bool complete = (bool)capture.Invoke(null, new object[] { deck, 200.0, (IDictionary)categories, ammo });
        string shown = string.Join(", ", ammo.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));
        Check(complete, "The deck resolves into rounds: " + shown);
        Check(ammo["deck/wp_umgt-1"] == 4, "Four AirTorpedo are four of the Ka-27's torpedo: " + shown);
        Check(ammo["deck/wp_rgb-nm1"] == 20 && ammo["deck/wp_fab-250"] == 2, "200 points split over the two fits, 100 each: " + shown);
        Check(ammo["wp_umgt-1"] == 1 && ammo["wp_rgb-nm1"] == 12, "The readied Ka-27 carries its ASW fit under the rounds' own names: " + shown);
        Check(ammo["wp_cal_130mm"] == 998 && ammo.Count == 6, "The ship's own magazine is kept: " + shown);
        Check((string)deckStock.GetMethod("VehicleKind", All).Invoke(null, new[] { ka27 }) == "Helicopter", "An aircraft aboard reports its object type");

        // A Harpoon count this air group cannot load stays unknown.
        var harpoon = new Dictionary<string, int> { ["Harpoon"] = 8 };
        var ammo2 = new Dictionary<string, long>();
        Check(!(bool)capture.Invoke(null, new object[] { deck, 0.0, (IDictionary)harpoon, ammo2 }), "A category with no round in the air group leaves the deck + ?");
        Check(!(bool)capture.Invoke(null, new object[] { deck, -5.0, (IDictionary)categories, new Dictionary<string, long>() }), "A negative pool leaves the deck + ?");
        Console.WriteLine("Deck stock game-type checks passed: " + checks + " assertions on Seapower-Scripts types; stand-in ini reader, no game execution.");
        return 0;
    }
}
