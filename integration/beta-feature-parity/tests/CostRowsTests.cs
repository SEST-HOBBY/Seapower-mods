using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// Prices and item rows against in-memory catalogs: SEST's own catalog file
// supplies a section the merged catalog lacks, the merged catalog still wins
// where it has the section, every row names its source, and the saved
// quantity record is not changed by building the rows. No game execution.
static class CostRowsTests
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static Dictionary<string, Dictionary<string, string>> Ini(params KeyValuePair<string, Dictionary<string, string>>[] sections)
    {
        var ini = new Dictionary<string, Dictionary<string, string>>();
        foreach (var s in sections) ini[s.Key] = s.Value;
        return ini;
    }
    static KeyValuePair<string, Dictionary<string, string>> Section(string name, params string[] pairs)
    {
        var keys = new Dictionary<string, string>();
        for (int i = 0; i + 1 < pairs.Length; i += 2) keys[pairs[i]] = pairs[i + 1];
        return new KeyValuePair<string, Dictionary<string, string>>(name, keys);
    }
    static object Prices(Assembly runtime, bool current)
    {
        var lists = new Dictionary<string, Dictionary<string, Dictionary<string, string>>> {
            ["weapon"] = Ini(Section("Costs", "UseCurrentYearCosts", current.ToString(), "CurrentYear", "2026"),
                             Section("usn_agm-114l", "WeaponCosts", "100000", "CurrentYearCost", "200000", "Category", "ATGM")),
            ["vessel"] = Ini(Section("Costs")), ["aircraft"] = Ini(Section("Costs")), ["land"] = Ini(),
        };
        var own = new Dictionary<string, Dictionary<string, Dictionary<string, string>>> {
            ["weapon"] = Ini(Section("sest_agr-30", "WeaponCosts", "70000", "CurrentYearCost", "150000", "Category", "ATGM"),
                             Section("usn_agm-114l", "WeaponCosts", "1", "CurrentYearCost", "1", "Category", "Wrong")),
            ["vessel"] = Ini(), ["aircraft"] = Ini(),
        };
        // Every round has a readable unit file (an anti-ship missile); only one
        // carries its own inline price. A round with no unit file at all is
        // Ignored by the existing category rule, as in Runtime 1.5.0.
        Func<string, string, Dictionary<string, string>> unit = (folder, reference) =>
            reference == "inline_round" ? new Dictionary<string, string> { ["WeaponCosts"] = "42", ["CurrentYearCost"] = "84", ["Type"] = "Missile", ["TargetType"] = "ASuW" }
                                        : new Dictionary<string, string> { ["Type"] = "Missile", ["TargetType"] = "ASuW" };
        Type type = runtime.GetType("Sest.RuntimeFixes.CombatPrices", true);
        var ctor = type.GetConstructors(All).Single(c => c.GetParameters().Length == 4);
        return ctor.Invoke(new object[] { lists, Ini(Section("Costs")), unit, own });
    }
    static object Read(object prices, string reference)
    {
        return prices.GetType().GetMethod("Read", All).Invoke(prices, new object[] { "weapon", reference, "ammunition", null });
    }
    static T Get<T>(object o, string field) { return (T)o.GetType().GetField(field, All).GetValue(o); }
    // The compact mission panel: the same live report without its category and
    // item rows, MNO's wording, a Details button to the full window and back,
    // its own place and size, and the choice kept in a file of its own.
    // Lost ships, aircraft and land units are listed by type under their count:
    // how many, the unit price, the line total and the price's source; dearest
    // first; a unit with no price shows "?" and still appears.
    static void LossRows(Assembly runtime, Type ledgerType)
    {
        var lists = new Dictionary<string, Dictionary<string, Dictionary<string, string>>> {
            ["weapon"] = Ini(Section("Costs")),
            ["vessel"] = Ini(Section("Costs"), Section("plan_type_052d", "VesselCosts", "600000000"), Section("plan_type_054a", "VesselCosts", "340000000")),
            ["aircraft"] = Ini(Section("Costs"), Section("plaaf_j-16", "AircraftCosts", "70000000")),
            ["land"] = Ini(Section("Costs")),
        };
        var own = new Dictionary<string, Dictionary<string, Dictionary<string, string>>> {
            ["weapon"] = Ini(), ["vessel"] = Ini(), ["aircraft"] = Ini(Section("plan_j-15", "AircraftCosts", "61000000")),
        };
        Func<string, string, Dictionary<string, string>> unit = (folder, reference) => new Dictionary<string, string>();
        Type priceType = runtime.GetType("Sest.RuntimeFixes.CombatPrices", true);
        object prices = priceType.GetConstructors(All).Single(c => c.GetParameters().Length == 4).Invoke(new object[] { lists, Ini(Section("Costs")), unit, own });
        Type costs = runtime.GetType("Sest.RuntimeFixes.CampaignCosts", true);
        Type gameType = runtime.GetType("Sest.RuntimeFixes.CombatGameRecord", true), sideType = runtime.GetType("Sest.RuntimeFixes.CombatSideRecord", true);
        object game = Activator.CreateInstance(gameType, true);
        var sides = (IList)gameType.GetField("Sides", All).GetValue(game);
        foreach (string name in new[] { "Player", "Enemy" })
        {
            object side = Activator.CreateInstance(sideType, true);
            sideType.GetField("Name", All).SetValue(side, name);
            if (name == "Enemy")
            {
                var lost = (Dictionary<string, long>)ledgerType.GetField("Ammo", All).GetValue(sideType.GetField("Platforms", All).GetValue(side));
                lost["vessel:plan_type_054a"] = 1; lost["vessel:plan_type_052d"] = 1;
                lost["aircraft:plaaf_j-16"] = 6; lost["aircraft:plan_j-15"] = 1; lost["aircraft:no_price_drone"] = 1;
            }
            sides.Add(side);
        }
        object view = costs.GetMethod("PricedLiveView", All).Invoke(null, new object[] { game, prices });
        var rows = ((IEnumerable)view.GetType().GetField("DetailRows", All).GetValue(view)).Cast<object>().ToList();
        var texts = rows.Select(r => Get<string>(r, "Text").Trim()).ToList();
        Func<object, string> kindOf = r => Get<object>(r, "Kind").ToString();
        int enemy = texts.IndexOf("Enemy - expenditure and losses");
        int ships = texts.FindIndex(enemy, t => t.StartsWith("Ships & submarines destroyed: 2 | $940,000,000"));
        int air = texts.FindIndex(enemy, t => t.StartsWith("Aircraft destroyed: 8 | $481,000,000 + ?"));
        int land = texts.FindIndex(enemy, t => t.StartsWith("Land units destroyed: 0"));
        Check(enemy >= 0 && ships > enemy && air == ships + 3 && land == air + 4, "Loss rows sit under their own count: " + string.Join(" / ", texts.Skip(Math.Max(enemy, 0))));
        Check(texts[ships + 1] == "plan_type_052d ×1 @ $600,000,000 = $600,000,000 | vesselcosts.ini [plan_type_052d]" &&
              texts[ships + 2] == "plan_type_054a ×1 @ $340,000,000 = $340,000,000 | vesselcosts.ini [plan_type_054a]", "Ships, dearest first, with price and source: " + texts[ships + 1] + " / " + texts[ships + 2]);
        Check(texts[air + 1] == "plaaf_j-16 ×6 @ $70,000,000 = $420,000,000 | aircraftcosts.ini [plaaf_j-16]" &&
              texts[air + 2] == "plan_j-15 ×1 @ $61,000,000 = $61,000,000 | sest_aircraft_costs.ini [plan_j-15]" &&
              texts[air + 3].StartsWith("no_price_drone ×1 @ ? = ? | no "), "Aircraft by type; an unpriced one is still listed: " + texts[air + 1] + " / " + texts[air + 2] + " / " + texts[air + 3]);
        Check(Enumerable.Range(1, 2).All(i => kindOf(rows[ships + i]) == "Item") && Enumerable.Range(1, 3).All(i => kindOf(rows[air + i]) == "Item"), "Loss rows are item rows (full window only)");
        int player = texts.IndexOf("Player - expenditure and losses");
        Check(texts.Skip(player + 1).Take(enemy - player - 1).All(t => !t.Contains(" ×")), "A side with no losses gets no rows");
        var rules = runtime.GetType("Sest.RuntimeFixes.CostCompactRules", true);
        var compact = ((IEnumerable)rules.GetMethod("Rows", All).Invoke(null, new object[] { view.GetType().GetField("DetailRows", All).GetValue(view) })).Cast<object>().ToList();
        Check(compact.All(r => !Get<string>(r, "Text").Contains(" ×")), "The compact panel leaves the loss rows to the full window");

        // The campaign report names each completed mission's losses too.
        gameType.GetField("Name", All).SetValue(game, "Test mission");
        var games = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(gameType));
        games.Add(game);
        object campaign = costs.GetMethod("PricedCampaignView", All).Invoke(null, new object[] { games, prices });
        var campaignTexts = ((IEnumerable)campaign.GetType().GetField("DetailRows", All).GetValue(campaign)).Cast<object>().Select(r => Get<string>(r, "Text").Trim()).ToList();
        int lostShips = campaignTexts.IndexOf("Enemy ships & submarines lost"), lostAir = campaignTexts.IndexOf("Enemy aircraft lost");
        Check(lostShips > 0 && campaignTexts[lostShips + 1].StartsWith("plan_type_052d ×1") && lostAir == lostShips + 3 && campaignTexts[lostAir + 1].StartsWith("plaaf_j-16 ×6") &&
              !campaignTexts.Contains("Enemy land units lost") && !campaignTexts.Contains("Player aircraft lost"), "Campaign report lists losses per mission: " + string.Join(" / ", campaignTexts));
    }
    // "Campaign so far" in a mission: completed missions plus this one, a
    // replay counted once, nothing outside a campaign, and read once a battle.
    static void SoFar(Assembly runtime, Type ledgerType, object prices)
    {
        Type costs = runtime.GetType("Sest.RuntimeFixes.CampaignCosts", true), soFar = runtime.GetType("Sest.RuntimeFixes.CampaignSoFar", true);
        Type gameType = runtime.GetType("Sest.RuntimeFixes.CombatGameRecord", true), sideType = runtime.GetType("Sest.RuntimeFixes.CombatSideRecord", true);
        Func<int, long, long, object> battle = (index, player, enemy) => {
            object game = Activator.CreateInstance(gameType, true);
            gameType.GetField("MissionIndex", All).SetValue(game, index);
            foreach (string name in new[] { "Player", "Enemy" })
            {
                object side = Activator.CreateInstance(sideType, true);
                sideType.GetField("Name", All).SetValue(side, name);
                ((Dictionary<string, long>)ledgerType.GetField("Ammo", All).GetValue(sideType.GetField("Spent", All).GetValue(side)))["usn_agm-114l"] = name == "Player" ? player : enemy;
                ((IList)gameType.GetField("Sides", All).GetValue(game)).Add(side);
            }
            return game;
        };
        object live = battle(0, 4, 1), context = new object();
        gameType.GetField("Context", All).SetValue(live, context);
        Action<string, object> put = (name, value) => soFar.GetField(name, All).SetValue(null, value);
        Func<object> added = () => soFar.GetMethod("Added", All).Invoke(null, new object[] { costs.GetMethod("PricedLiveView", All).Invoke(null, new object[] { live, prices }), live, prices });
        Func<object, List<string>> summary = view => ((IEnumerable)view.GetType().GetField("SummaryRows", All).GetValue(view)).Cast<object>().Select(r => Get<string>(r, "Text")).ToList();
        Func<object, string, string, string> card = (view, name, field) => {
            object sheet = ((IList)view.GetType().GetField("Sheets", All).GetValue(view))[0];
            object side = ((IList)sheet.GetType().GetField("Sides", All).GetValue(sheet)).Cast<object>().Single(x => Get<string>(x, "Side") == name);
            return Get<string>(side, field);
        };
        Action<object[], int> campaign = (completed, index) => {
            var games = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(gameType));
            foreach (object g in completed) games.Add(g);
            put("battle", context); put("dcmState", null); put("games", games); put("index", index); put("sums", null);
        };
        campaign(new[] { battle(1, 10, 2), battle(2, 6, 3) }, 3);
        object shown = added();
        Check(card(shown, "Player", "Campaign") == "Campaign  $2.00M" && card(shown, "Enemy", "Campaign") == "Campaign  $600K", "Two completed missions and this one: " + card(shown, "Player", "Campaign") + " / " + card(shown, "Enemy", "Campaign"));
        Check(summary(shown).Last() == "Campaign so far  Player $2.00M  |  Enemy $600K  (this mission and 2 completed missions)", "The text report says what is in it: " + summary(shown).Last());
        Check(summary(shown)[1] == "Player total  $400K", "This mission's own total is unchanged: " + summary(shown)[1]);
        shown = added();
        Check(card(shown, "Player", "Campaign") == "Campaign  $2.00M", "The next refresh does not count the mission twice");
        campaign(new[] { battle(1, 10, 2), battle(3, 6, 3) }, 3);
        shown = added();
        Check(card(shown, "Player", "Campaign") == "Campaign  $1.60M" && card(shown, "Player", "CampaignHint").Contains("first completed"), "A mission the save already holds is not added again: " + card(shown, "Player", "CampaignHint"));
        campaign(new object[0], 1);
        Check(card(added(), "Player", "Campaign") == "Campaign  $400K", "The first mission is the campaign so far");
        put("games", null);
        shown = added();
        Check(card(shown, "Player", "Campaign") == null && summary(shown).Count == 3, "No campaign, no line");
        put("battle", null);
        Check(card(added(), "Player", "Campaign") == null && !(bool)soFar.GetField("failed", All).GetValue(null), "A battle outside a campaign, read afresh, has no line either");
    }
    static void CompactPanel(Assembly runtime, Type ledgerType, object prices)
    {
        Type costs = runtime.GetType("Sest.RuntimeFixes.CampaignCosts", true), rules = runtime.GetType("Sest.RuntimeFixes.CostCompactRules", true);
        Type gameType = runtime.GetType("Sest.RuntimeFixes.CombatGameRecord", true), sideType = runtime.GetType("Sest.RuntimeFixes.CombatSideRecord", true);
        object game = Activator.CreateInstance(gameType, true);
        var sides = (IList)gameType.GetField("Sides", All).GetValue(game);
        foreach (string name in new[] { "Player", "Enemy" })
        {
            object side = Activator.CreateInstance(sideType, true);
            sideType.GetField("Name", All).SetValue(side, name);
            var spent = (Dictionary<string, long>)ledgerType.GetField("Ammo", All).GetValue(sideType.GetField("Spent", All).GetValue(side));
            spent["usn_agm-114l"] = name == "Player" ? 4 : 1; spent["sest_agr-30"] = 2;
            sides.Add(side);
        }
        object view = costs.GetMethod("PricedLiveView", All).Invoke(null, new object[] { game, prices });
        var full = ((IEnumerable)view.GetType().GetField("DetailRows", All).GetValue(view)).Cast<object>().ToList();
        Func<object, string> kindOf = r => Get<object>(r, "Kind").ToString();
        Check(full.Any(r => kindOf(r) == "Category") && full.Any(r => kindOf(r) == "Item"), "The full report has category and item rows");
        var compact = ((IEnumerable)rules.GetMethod("Rows", All).Invoke(null, new object[] { view.GetType().GetField("DetailRows", All).GetValue(view) })).Cast<object>().ToList();
        Check(compact.All(r => kindOf(r) == "PlayerSection" || kindOf(r) == "EnemySection" || kindOf(r) == "Body" || kindOf(r) == "Spacer") && kindOf(compact.Last()) != "Spacer",
            "The compact panel keeps headings and one-line amounts only, with no trailing gap");
        var texts = compact.Where(r => kindOf(r) != "Spacer").Select(r => Get<string>(r, "Text")).ToList();
        Check(texts.Count == 12 && texts[0] == "Player - expenditure and losses" && texts[1] == "Weapons expended: $540,000" &&
            texts[2].StartsWith("Ships & submarines destroyed: 0") && texts[3].StartsWith("Aircraft destroyed: 0") && texts[4].StartsWith("Land units destroyed: 0") &&
            texts[5].StartsWith("Stores lost with destroyed units:") && texts[6] == "Enemy - expenditure and losses" && texts[7] == "Weapons expended: $240,000",
            "Each side: its heading and five amounts in MNO's wording: " + string.Join(" / ", texts));
        // Each side's heading is set like that side's total, not like a plain section.
        var headings = full.Where(r => Get<string>(r, "Text").EndsWith(" - expenditure and losses")).Select(kindOf).ToList();
        Check(headings.Count == 2 && headings[0] == "PlayerSection" && headings[1] == "EnemySection", "Side headings carry their side's kind: " + string.Join(", ", headings));
        var summaryKinds = ((IEnumerable)view.GetType().GetField("SummaryRows", All).GetValue(view)).Cast<object>().Select(kindOf).ToList();
        Check(summaryKinds[1] == "PlayerTotal" && summaryKinds[2] == "EnemyTotal", "Totals keep their kinds");
        var summary = ((IEnumerable)view.GetType().GetField("SummaryRows", All).GetValue(view)).Cast<object>().Select(r => Get<string>(r, "Text")).ToList();
        Check(summary.Count == 3 && summary[1].StartsWith("Player total  ") && summary[2].StartsWith("Enemy total  "), "Side totals stay above them in both layouts");

        Check((bool)rules.GetMethod("ParseMode", All).Invoke(null, new object[] { null }) && (bool)rules.GetMethod("ParseMode", All).Invoke(null, new object[] { "compact" }) &&
            (bool)rules.GetMethod("ParseMode", All).Invoke(null, new object[] { "anything" }) && !(bool)rules.GetMethod("ParseMode", All).Invoke(null, new object[] { " full\n" }),
            "Compact unless the player chose the full window");
        Check((string)rules.GetMethod("EncodeMode", All).Invoke(null, new object[] { false }) == "full" && (string)rules.GetMethod("EncodeMode", All).Invoke(null, new object[] { true }) == "compact",
            "The choice is saved as one word");

        object vm = Activator.CreateInstance(runtime.GetType("Sest.RuntimeFixes.CumulativeCombatCostsViewModel", true));
        Func<string, object> prop = name => vm.GetType().GetProperty(name, All).GetValue(vm, null);
        Action<bool, bool> mode = (available, wantCompact) => vm.GetType().GetMethod("SetMode", All).Invoke(vm, new object[] { available, wantCompact });
        Action set = () => vm.GetType().GetMethod("Set", All).Invoke(vm, new object[] { view, true });
        var changed = new List<string>();
        ((System.ComponentModel.INotifyPropertyChanged)vm).PropertyChanged += (sender, e) => changed.Add(e.PropertyName);
        set();
        int fullRevision = (int)prop("Revision");
        Check(!(bool)prop("Compact") && !(bool)prop("ModeAvailable") && ((Array)prop("DetailRows")).Length == full.Count &&
            (string)prop("Subtitle") == "Current mission | F11 closes | Drag the title bar to move", "Without the switch the window is the full one, as before");
        mode(true, true); set();
        Check((bool)prop("Compact") && (bool)prop("ModeAvailable") && ((Array)prop("DetailRows")).Length == compact.Count && (int)prop("Revision") == fullRevision + 1 &&
            (string)prop("ModeLabel") == "Details" && (string)prop("Subtitle") == "Current mission | F11 closes" && changed.Contains("ModeLabel") && changed.Contains("ModeTip"),
            "A mission opens compact; its button reads Details");
        int compactRevision = (int)prop("Revision");
        set(); mode(true, true);
        Check((int)prop("Revision") == compactRevision, "The same report in the same layout is not rendered again");
        mode(true, false); set();
        Check(!(bool)prop("Compact") && ((Array)prop("DetailRows")).Length == full.Count && (string)prop("ModeLabel") == "Compact" && (int)prop("Revision") == compactRevision + 1,
            "Details opens the full window with every row; its button reads Compact");
        mode(false, true); set();
        Check(!(bool)prop("Compact") && !(bool)prop("ModeAvailable"), "Outside a mission there is no compact panel and no switch");

        Type stateType = runtime.GetType("Sest.RuntimeFixes.CostWindowState", true), boundsType = runtime.GetType("Sest.RuntimeFixes.CostBounds", true);
        object area = Activator.CreateInstance(boundsType, All, null, new object[] { 8f, 8f, 1912f, 1072f }, null);
        Func<object, string, float> num = (o, name) => (float)stateType.GetField(name, All).GetValue(o);
        object panel = stateType.GetMethod("Compact", All).Invoke(null, null);
        stateType.GetMethod("Fit", All).Invoke(panel, new object[] { area, false });
        Check(num(panel, "Width") == 320f && num(panel, "Height") == 310f && num(panel, "X") == 1912f - 320f && num(panel, "Y") == 96f,
            "The compact panel starts at the right edge, small: " + stateType.GetMethod("Encode", All).Invoke(panel, null));
        object moved = stateType.GetMethod("Parse", All, null, new[] { typeof(string), stateType }, null).Invoke(null, new object[] { "1|40|50|300|200", stateType.GetMethod("Compact", All).Invoke(null, null) });
        stateType.GetMethod("Fit", All).Invoke(moved, new object[] { area, false });
        Check(num(moved, "X") == 40f && num(moved, "Y") == 50f && num(moved, "Width") == 300f && num(moved, "Height") == 200f,
            "A compact panel the player moved and made smaller stays where it was put");
        Func<string, string, object> from = (saved, older) => stateType.GetMethod("CompactFrom", All).Invoke(null, new object[] { saved, older });
        object kept = from(null, "1|1000|50|500|600");
        Check(num(kept, "X") == 1180f && num(kept, "Y") == 50f && num(kept, "Width") == 320f && num(kept, "Height") == 310f, "The larger panel of 1.2.18 hands over its place, not its size");
        Check(num(from("1|40|50|300|200", "1|1000|50|500|600"), "X") == 40f && num(from(null, null), "Width") == 320f, "Its own saved line comes first; without any, the defaults");
        object window = stateType.GetMethod("Parse", All, null, new[] { typeof(string) }, null).Invoke(null, new object[] { "1|40|50|300|200" });
        stateType.GetMethod("Fit", All).Invoke(window, new object[] { area, false });
        Check(num(window, "X") == 40f && num(window, "Width") == 360f && num(window, "Height") == 300f, "The full window keeps its own limits and its own saved line");
        object fresh = stateType.GetMethod("Parse", All, null, new[] { typeof(string) }, null).Invoke(null, new object[] { null });
        stateType.GetMethod("Fit", All).Invoke(fresh, new object[] { area, false });
        Check(num(fresh, "X") == 12f && num(fresh, "Y") == 170f && num(fresh, "Width") == 570f && num(fresh, "Height") == 560f, "The full window's first place and size are unchanged");
    }
    // Without Combat Cost Tracker the merged lists are empty: MNO's second file
    // prices what its first leaves open, by section and by single field.
    static void OwnList(Assembly runtime)
    {
        Type type = runtime.GetType("Sest.RuntimeFixes.CombatPrices", true);
        var first = Ini(Section("sest_agr-30", "WeaponCosts", "70000", "Category", "ATGM"), Section("half", "CurrentYearCost", "9", "Category", "SAM"));
        var second = Ini(Section("SEST_AGR-30", "WeaponCosts", "1"), Section(" half ", "WeaponCosts", "5"), Section("usn_agm-114l", "WeaponCosts", "150000", "CurrentYearCost", "185000", "Category", "ATGM"));
        object filled = type.GetMethod("Filled", All).Invoke(null, new object[] { first, second, "sest_weapon_own_costs.ini" });
        Check(first.Count == 2 && first["half"].Count == 2 && second["usn_agm-114l"].Count == 3, "The game's own dictionaries are left as they were");
        var lists = new Dictionary<string, Dictionary<string, Dictionary<string, string>>> { ["weapon"] = Ini(), ["vessel"] = Ini(), ["aircraft"] = Ini(), ["land"] = Ini() };
        var own = new Dictionary<string, Dictionary<string, Dictionary<string, string>>> { ["weapon"] = (Dictionary<string, Dictionary<string, string>>)filled, ["vessel"] = Ini(), ["aircraft"] = Ini() };
        Func<string, string, Dictionary<string, string>> unit = (folder, reference) => new Dictionary<string, string> { ["Type"] = "Missile", ["TargetType"] = "ASuW" };
        object prices = type.GetConstructors(All).Single(c => c.GetParameters().Length == 4).Invoke(new object[] { lists, Ini(), unit, own });
        object hellfire = Read(prices, "usn_agm-114l"), half = Read(prices, "half"), agr = Read(prices, "sest_agr-30");
        Check(Get<decimal?>(hellfire, "Amount") == 150000m && Get<string>(hellfire, "Source") == "sest_weapon_own_costs.ini [usn_agm-114l]" && Get<string>(hellfire, "Category") == "ATGM",
            "A round only the tracker priced has MNO's own price, and the row names the file: " + Get<string>(hellfire, "Source"));
        Check(Get<decimal?>(half, "Amount") == 5m && Get<string>(half, "Category") == "SAM", "A field the first file leaves out comes from the second");
        Check(Get<decimal?>(agr, "Amount") == 70000m && Get<string>(agr, "Source") == "sest_weapon_costs.ini [sest_agr-30]", "The first file keeps its own price");
    }
    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        var runtime = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        object reference = Prices(runtime, false);
        object agr = Read(reference, "sest_agr-30");
        Check(Get<decimal?>(agr, "Amount") == 70000m, "SEST's own catalog prices the round the merged catalog lacks");
        Check(Get<string>(agr, "Source") == "sest_weapon_costs.ini [sest_agr-30]", "The row names SEST's catalog section: " + Get<string>(agr, "Source"));
        Check(Get<string>(agr, "Category") == "ATGM" && !Get<bool>(agr, "Ignored"), "Category comes with the fallback section");
        object hellfire = Read(reference, "usn_agm-114l");
        Check(Get<decimal?>(hellfire, "Amount") == 100000m && Get<string>(hellfire, "Source") == "weaponcosts.ini [usn_agm-114l]", "The merged catalog wins where it has the section");
        Check(Get<string>(hellfire, "Category") == "ATGM", "The merged section's category is kept");
        object unknown = Read(reference, "nothing");
        Check(!Get<decimal?>(unknown, "Amount").HasValue && Get<string>(unknown, "Source") == "no reference-year price", "An unpriced round says so: " + Get<string>(unknown, "Source"));
        Check(Get<string>(unknown, "Category") == "ASM" && !Get<bool>(unknown, "Ignored"), "An unpriced anti-ship missile keeps the tracker's fallback category and counts as unknown");
        object inline = Read(reference, "inline_round");
        Check(Get<decimal?>(inline, "Amount") == 42m && Get<string>(inline, "Source") == "ammunition/inline_round.ini", "A unit file's own price names that file: " + Get<string>(inline, "Source"));
        object current = Prices(runtime, true);
        Check(Get<decimal?>(Read(current, "sest_agr-30"), "Amount") == 150000m, "Current-year value from SEST's own catalog");
        Check(Get<string>(Read(current, "nothing"), "Source") == "no 2026 price", "The catalog year is the basis in the missing-price note: " + Get<string>(Read(current, "nothing"), "Source"));

        Type ledgerType = runtime.GetType("Sest.RuntimeFixes.InventoryLedger", true);
        object ledger = Activator.CreateInstance(ledgerType, true);
        var ammo = (Dictionary<string, long>)ledgerType.GetField("Ammo", All).GetValue(ledger);
        ammo["sest_agr-30"] = 3; ammo["nothing"] = 2; ammo["usn_agm-114l"] = 1; ammo["empty"] = 0;
        string before = (string)ledgerType.GetMethod("Serialize", All).Invoke(ledger, null);
        var rows = (IList)runtime.GetType("Sest.RuntimeFixes.CampaignCosts", true).GetMethod("Items", All).Invoke(null, new object[] { "Player weapons expended", ledger, reference });
        var texts = rows.Cast<object>().Select(r => Get<string>(r, "Text")).ToList();
        var kinds = rows.Cast<object>().Select(r => Get<object>(r, "Kind").ToString()).ToList();
        Check(texts.Count == 4, "A heading and three item rows, the zero-quantity key skipped: " + texts.Count);
        Check(texts[0].Trim() == "Player weapons expended" && kinds[0] == "Category", "The heading row");
        Check(texts[1].Trim() == "sest_agr-30 ×3 @ $70,000 = $210,000 | sest_weapon_costs.ini [sest_agr-30]", "Three AGR-30 rounds at the existing reference-year estimate: " + texts[1].Trim());
        Check(texts[2].Trim() == "usn_agm-114l ×1 @ $100,000 = $100,000 | weaponcosts.ini [usn_agm-114l]", "Rows are sorted by line total: " + texts[2].Trim());
        Check(texts[3].Trim() == "nothing ×2 @ ? = ? | no reference-year price" && kinds[3] == "Item", "An unpriced round shows ? and its note: " + texts[3].Trim());
        Check(before == (string)ledgerType.GetMethod("Serialize", All).Invoke(ledger, null), "Building rows leaves the saved quantity record unchanged");
        Check(Enum.GetNames(runtime.GetType("Sest.RuntimeFixes.CostLineKind", true)).Contains("Item"), "Item row kind exists for the native typography");
        // 1.10.1: a lost deck's stock is recorded as "deck/<round>"; the price
        // lookup reads the name after the last '/', and the row says it is
        // deck stock.
        object deckLedger = Activator.CreateInstance(ledgerType, true);
        var deckAmmo = (Dictionary<string, long>)ledgerType.GetField("Ammo", All).GetValue(deckLedger);
        deckAmmo["deck/usn_agm-114l"] = 2; deckAmmo["usn_agm-114l"] = 1;
        var deckRows = ((IList)runtime.GetType("Sest.RuntimeFixes.CampaignCosts", true).GetMethod("Items", All).Invoke(null, new object[] { "Enemy stores", deckLedger, reference }))
            .Cast<object>().Select(r => Get<string>(r, "Text").Trim()).ToList();
        Check(deckRows.Count == 3 && deckRows[1] == "usn_agm-114l (deck stock, est.) ×2 @ $100,000 = $200,000 | weaponcosts.ini [usn_agm-114l]", "A deck stock row prices the round itself and says it is deck stock: " + string.Join(" / ", deckRows));
        Check(deckRows[2] == "usn_agm-114l ×1 @ $100,000 = $100,000 | weaponcosts.ini [usn_agm-114l]", "The same round carried aboard stays its own row: " + string.Join(" / ", deckRows));
        OwnList(runtime);
        CompactPanel(runtime, ledgerType, reference);
        SoFar(runtime, ledgerType, reference);
        LossRows(runtime, ledgerType);
        Console.WriteLine("Cost row and SEST catalog fallback checks passed: " + checks + " assertions on in-memory catalogs; no game execution.");
    }
}
