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
        Check(compact.All(r => kindOf(r) == "Section" || kindOf(r) == "Body" || kindOf(r) == "Spacer") && kindOf(compact.Last()) != "Spacer",
            "The compact panel keeps headings and one-line amounts only, with no trailing gap");
        var texts = compact.Where(r => kindOf(r) != "Spacer").Select(r => Get<string>(r, "Text")).ToList();
        Check(texts.Count == 12 && texts[0] == "Player - expenditure and losses" && texts[1] == "Weapons expended: $540,000" &&
            texts[2].StartsWith("Ships & submarines destroyed: 0") && texts[3].StartsWith("Aircraft destroyed: 0") && texts[4].StartsWith("Land units destroyed: 0") &&
            texts[5].StartsWith("Stores lost with destroyed units:") && texts[6] == "Enemy - expenditure and losses" && texts[7] == "Weapons expended: $240,000",
            "Each side: its heading and five amounts in MNO's wording: " + string.Join(" / ", texts));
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
        Check(num(panel, "Width") == 380f && num(panel, "Height") == 390f && num(panel, "X") == 1912f - 380f && num(panel, "Y") == 96f,
            "The compact panel starts at the right edge, small: " + stateType.GetMethod("Encode", All).Invoke(panel, null));
        object moved = stateType.GetMethod("Parse", All, null, new[] { typeof(string), stateType }, null).Invoke(null, new object[] { "1|40|50|300|200", stateType.GetMethod("Compact", All).Invoke(null, null) });
        stateType.GetMethod("Fit", All).Invoke(moved, new object[] { area, false });
        Check(num(moved, "X") == 40f && num(moved, "Y") == 50f && num(moved, "Width") == 300f && num(moved, "Height") == 200f,
            "A compact panel the player moved and made smaller stays where it was put");
        object window = stateType.GetMethod("Parse", All, null, new[] { typeof(string) }, null).Invoke(null, new object[] { "1|40|50|300|200" });
        stateType.GetMethod("Fit", All).Invoke(window, new object[] { area, false });
        Check(num(window, "X") == 40f && num(window, "Width") == 360f && num(window, "Height") == 300f, "The full window keeps its own limits and its own saved line");
        object fresh = stateType.GetMethod("Parse", All, null, new[] { typeof(string) }, null).Invoke(null, new object[] { null });
        stateType.GetMethod("Fit", All).Invoke(fresh, new object[] { area, false });
        Check(num(fresh, "X") == 12f && num(fresh, "Y") == 170f && num(fresh, "Width") == 570f && num(fresh, "Height") == 560f, "The full window's first place and size are unchanged");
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
        CompactPanel(runtime, ledgerType, reference);
        Console.WriteLine("Cost row and SEST catalog fallback checks passed: " + checks + " assertions on in-memory catalogs; no game execution.");
    }
}
