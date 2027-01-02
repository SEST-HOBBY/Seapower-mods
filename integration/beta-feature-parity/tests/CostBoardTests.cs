using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sest.RuntimeFixes;

// The F11 cost window as a board to click on: which lines show, their order,
// opening and closing, the choices kept in a file and the names taken from the
// game's language files, with the shipped rule classes; then one battle priced
// by the plugin itself, whose sheet must add up to its text report.
// Args: flat references, candidate SEST.RuntimeFixes.dll.
static class CostBoardTests
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static CostSheet Sheet(string key, long scale = 1)
    {
        var sheet = new CostSheet { Key = key, Title = "Battle " + key, When = "" };
        foreach (string name in new[] { "Player", "Enemy" })
        {
            var side = new CostSideSheet { Side = name };
            void Add(CostGroup g, string id, long n, decimal? each)
            {
                side.Entries.Add(new CostEntry { Group = g, Reference = id, Name = id, Count = n, Each = each, Source = "list" });
                side.Amounts[(int)g].Add(new CombatPrice { Amount = each }, n);
            }
            Add(CostGroup.Weapons, "Bravo", 10 * scale, 5m); Add(CostGroup.Weapons, "Alpha", 2, 100m); Add(CostGroup.Weapons, "Chaff", 40, null);
            if (name == "Enemy") Add(CostGroup.Ships, "Frigate", 1, 1000m);
            sheet.Sides.Add(side);
        }
        return sheet;
    }
    static string Text(IEnumerable<CostBoardLine> lines) => string.Join(" ", lines.Select(l => l.Kind == CostBoardLineKind.Row ? l.Text : l.Kind == CostBoardLineKind.Group ? (l.Open ? "[" : "(") + l.Side + l.Group + (l.Open ? "]" : ")") : l.Kind.ToString()));

    static void Main(string[] args)
    {
        Lines(); Campaign(); Pages(); Choices(); Names(); Priced(args);
        Console.WriteLine("Cost board: " + checks + " checks passed (lines, order, folding, both sides, a campaign added up, choices, names; a priced battle against its text report); no Unity, nothing drawn, no PC gameplay claim.");
    }

    static void Lines()
    {
        var live = new[] { Sheet("live") };
        var s = new CostBoardSettings();
        Check(Text(CostBoardRules.Lines(live, s)) == "[PlayerWeapons] Alpha Bravo Chaff [EnemyWeapons] Alpha Bravo Chaff [EnemyShips] Frigate", "dearest first, no price last: " + Text(CostBoardRules.Lines(live, s)));
        var enemy = live[0].Side("Enemy");
        Check(string.Join(" / ", Enumerable.Range(0, CostBoardRules.Groups).Select(i => CostBoardRules.Glance(enemy, i))) == "$250 + ? / $1.00K / - / - / -", "the compact panel: one amount for each group: " + CostBoardRules.Glance(enemy, 1));
        Check(CostBoardRules.Glance(null, 0) == "-", "a side with nothing recorded");
        var head = CostBoardRules.Lines(live, s)[0];
        Check(head.Count == "52" && head.Total == "$250 + ?" && head.Text == "Your side: weapons fired", "a heading: " + head.Text + " " + head.Count + " " + head.Total);
        s.Turn(head.Key);
        Check(Text(CostBoardRules.Lines(live, s)).StartsWith("(PlayerWeapons) [Enemy"), "a click closes one group only");
        s.Turn(head.Key);
        s.By(CostSort.Total);
        Check(Text(CostBoardRules.Lines(live, s)).StartsWith("[PlayerWeapons] Bravo Alpha Chaff"), "the other way round, no price still last");
        s.By(CostSort.Count);
        Check(s.Descending && Text(CostBoardRules.Lines(live, s)).StartsWith("[PlayerWeapons] Chaff Bravo Alpha"), "most first");
        s.By(CostSort.Name);
        Check(!s.Descending && Text(CostBoardRules.Lines(live, s)).StartsWith("[PlayerWeapons] Alpha Bravo Chaff"), "names from A");
        s.Only("Enemy"); s.Hidden = 1;
        Check(Text(CostBoardRules.Lines(live, s)) == "[EnemyShips] Frigate", "one side, without weapons");
        s.Only("Player") ;
        Check(CostBoardRules.Lines(live, s).Single().Text.Contains("Show all"), "an empty choice says how to get out of it");
        s.Only("Player"); s.Hidden = 0;
        Check(s.Side == "", "the same card again shows both sides");
        Check(CostBoardRules.Lines(new[] { new CostSheet { Key = "live" } }, s).Single().Text == "Nothing fired or lost yet.", "a quiet battle");
        foreach (bool open in new[] { false, true })
        {
            CostBoardRules.Fold(live, s, open);
            Check(CostBoardRules.Lines(live, s).Where(l => l.Kind == CostBoardLineKind.Group).All(l => l.Open == open), "all " + open);
        }
        var parts = CostBoardRules.Parts(live[0].Side("Enemy"));
        Check(Math.Abs(parts[0] - 0.2f) < 1e-6 && Math.Abs(parts[1] - 0.8f) < 1e-6 && CostBoardRules.Parts(null).All(p => p == 0), "the bar's parts");
        var many = new CostSheet { Key = "live" };
        var full = new CostSideSheet { Side = "Player" };
        for (int i = 0; i < 400; i++) { full.Entries.Add(new CostEntry { Reference = "r" + i, Name = "r" + i, Count = 1, Each = 1 }); full.Amounts[0].Add(new CombatPrice { Amount = 1 }, 1); }
        many.Sides.Add(full);
        var long_ = CostBoardRules.Lines(new[] { many }, new CostBoardSettings());
        Check(long_.Count == CostBoardRules.RowsAtMost + 2 && long_.Last().Text.StartsWith("250 more"), "a very long list is cut and says so");
        Check(long_.Select(l => l.Key).Distinct().Count() == long_.Count, "a key of its own for each line");
    }

    static void Campaign()
    {
        var all = new[] { Sheet("c", 2), Sheet("b"), Sheet("a") };
        var s = new CostBoardSettings();
        Check(Text(CostBoardRules.Lines(all, s)) == "Battle [PlayerWeapons] Alpha Bravo Chaff [EnemyWeapons] Alpha Bravo Chaff [EnemyShips] Frigate Battle Battle", "the latest battle is open: " + Text(CostBoardRules.Lines(all, s)));
        s.Together = true;
        var lines = CostBoardRules.Lines(all, s);
        Check(lines[0].Kind == CostBoardLineKind.Group && lines[2].Text == "Bravo" && lines[2].Count == "40" && lines[2].Total == "$200", "added up: " + lines[2].Text + " " + lines[2].Count + " " + lines[2].Total);
        Check(all[0].Sides[0].Entries[0].Count == 20 && all[1].Sides[0].Entries[0].Count == 10, "adding up leaves the battles alone");
        Check(CostBoardRules.Add(all).Side("Enemy").Total.Known == all.Sum(x => x.Side("Enemy").Total.Known), "the sum of the totals");
        s.Together = false;
        CostBoardRules.Fold(all, s, false);
        Check(CostBoardRules.Lines(all, s).All(l => !l.Open), "close all, battles too");
        CostBoardRules.Fold(all, s, true);
        Check(CostBoardRules.Lines(all, s).Count(l => l.Kind == CostBoardLineKind.Row) == 21, "open all, battles too");
    }

    // The GCO map's other pages: headings, rows with their value, choices.
    static void Pages()
    {
        CostReportLine R(CostLineKind k, string t) => new CostReportLine(k, t);
        int stepped = 0;
        var rows = new List<CostReportLine> {
            R(CostLineKind.Mission, "SAG 5 | attack holds"), R(CostLineKind.Item, "Ours: 3. Enemy: 5."),
            R(CostLineKind.Section, "CAMPAIGN SCORE  |  BLUE 120  |  RED 90"), R(CostLineKind.Item, "Ships sunk  |  +120"), R(CostLineKind.Item, "Enemy supply ships are worth more afloat | and this is a sentence, not a value."),
            R(CostLineKind.Mission, "Escort supply convoy | Offered"), R(CostLineKind.Item, "+125 renown | +60 credits on completion | Failure penalty: 20 renown"), R(CostLineKind.Time, "Offer expires 2 Oct."),
            new CostReportLine(new PageChoice { Label = "Front", Value = "Where it is needed most", Names = new[] { "a", "b", "Where it is needed most" }, Off = new[] { null, "no way", null }, Now = 2, Set = i => stepped = i + 10 }),
            R(CostLineKind.Help, "HOW IT WORKS"), R(CostLineKind.Body, "Long words."),
            new CostReportLine(CostLineKind.Section, "OUR FLEET"), new CostReportLine(CostLineKind.Item, "USS One  |  Burke") { Value = "$2.2B", Hint = "usn_ddg" } };
        var turned = new HashSet<string>();
        string Told() => string.Join(" / ", PageBoardRules.Lines(rows, turned).Select(l => l.Kind + (l.Kind == PageLineKind.Group || l.Kind == PageLineKind.Sub ? l.Open ? "[]" : "()" : "") + " " + l.Text + (l.Value.Length > 0 ? " = " + l.Value : "")));
        Check(Told() == "Group[] SAG 5 = attack holds / Row Ours: 3. Enemy: 5. / Group[] Campaign score = Blue 120  |  Red 90 / Row Ships sunk = +120 / Row Enemy supply ships are worth more afloat  |  and this is a sentence, not a value." +
            " / Sub[] Escort supply convoy = Offered / Row +125 renown  |  +60 credits on completion  |  Failure penalty: 20 renown / Note Offer expires 2 Oct. / Choice Front = Where it is needed most / Group() How it works / Group[] Our fleet / Row USS One  |  Burke = $2.2B", "a page: " + Told());
        PageBoardRules.Lines(rows, turned).Single(l => l.Kind == PageLineKind.Choice).Choice.Step(-1);
        Check(stepped == 10, "a step goes past what cannot be had: " + stepped);
        {
            var names = Enumerable.Range(0, 12).Select(i => "Base " + i).ToList(); int set = -1, pressed = 0;
            var list = new PageChoice { Label = "From", Names = names, More = names.Select((n, i) => i % 2 == 0 ? "Greece, nobody" : "Italy, 2 battalions").ToList(), Now = 0, Set = i => set = i };
            Check(list.List && !new PageChoice { Names = new[] { "1", "2" } }.List && new PageChoice { Names = new[] { "1", "2" }, Long = true }.List, "many are a list, few stand side by side");
            Check(list.Found("base 1 ital").SequenceEqual(new[] { 1, 11 }) && list.Found("").Count == 12 && list.Found("nowhere").Count == 0, "every word typed is looked for, in the name and beside it");
            list.Off = names.Select((n, i) => i == 3 ? "no" : null).ToList(); list.Pick(3); Check(set == -1, "what cannot be had is not picked"); list.Pick(4); Check(set == 4, "and the rest is");
            var two = new PageChoice { Label = "Launch" }.Button("Arm", () => pressed++).Button("Stand down", () => pressed += 10); two.Step(1); two.Step(-1); Check(pressed == 11, "buttons: " + pressed);
            new PageChoice { Label = "x", Names = names, Now = 0, Set = i => set = 99, Locked = true }.Step(1); Check(set == 4, "what is fixed stays");
            var folded = PageBoardRules.Lines(new[] { new CostReportLine(CostLineKind.Section, "REPORTS") { Value = "3", Closed = true }, R(CostLineKind.Item, "one") }, new HashSet<string>());
            Check(folded.Count == 1 && !folded[0].Open && folded[0].Value == "3", "a heading can begin closed");
        }
        turned.Add("s:HOW IT WORKS"); turned.Add("s:CAMPAIGN SCORE"); turned.Add("m:SAG 5");
        Check(Told() == "Group() SAG 5 = attack holds / Group() Campaign score = Blue 120  |  Red 90 / Group[] How it works / Text Long words. / Group[] Our fleet / Row USS One  |  Burke = $2.2B", "opened and closed: " + Told());
        // Awards: a citation under each, nothing to open.
        var awards = PageBoardRules.Lines(new[] { new CostReportLine(CostLineKind.Ribbon, "Sea Service | Awarded", new[] { "#255A72" }), R(CostLineKind.Breakdown, "Citation."), R(CostLineKind.Mission, "Convoy Protection | 1/3"), R(CostLineKind.Breakdown, "Citation.") }, turned);
        Check(string.Join(" ", awards.Select(l => l.Kind)) == "Strong Note Strong Note" && awards[0].Value == "Awarded" && awards[0].Colours.Length == 1 && awards[2].Value == "1/3", "awards");
        Check(PageBoardRules.Sentence("PRICES IN USD") == "Prices in USD" && PageBoardRules.Sentence("Korea") == "Korea" && PageBoardRules.Sentence("") == "", "capitals");
        Check(CostBoardRules.Lines(new CostSheet[0], new CostBoardSettings()).Single().Text.StartsWith("No battle fought yet"), "a campaign before its first battle");
    }

    static void Choices()
    {
        var s = new CostBoardSettings { Side = "Enemy", Hidden = 5, Together = true };
        s.By(CostSort.Name);
        var back = CostBoardSettings.Parse(s.Encode() + "\r\n");
        Check(back.Encode() == s.Encode() && back.Side == "Enemy" && back.Hidden == 5 && back.Sort == CostSort.Name && !back.Descending && back.Together, "choices there and back");
        foreach (string bad in new[] { null, "", "2|||", "1|Enemy|x|Total|1|0", "1|Enemy|0|Colour|1|0", "1|Enemy|0|99|1|0" })
            Check(CostBoardSettings.Parse(bad).Encode() == new CostBoardSettings().Encode(), "a file not understood: " + bad);
        Check(CostBoardSettings.Parse("1|Someone|255|Total|1|0").Encode() == new CostBoardSettings().Encode(), "never everything hidden, never an unknown side");
    }

    static void Names()
    {
        string Read(string file, string section, string key) =>
            file == "ammunition_names" && section == "AmmunitionNames" ? key == "usn_agm-158c" ? "AGM-158C,LRASM,Anti-ship missile" : key == "a" ? "R-27 Alamo,Alamo" : key == "b" ? "MISSING TEXT" : null
            : file == "vessel_names" && key == "Default" && section == "usn_ddg" ? "Arleigh Burke-class,Destroyer" : file == "aircraft_names" && section == "x" ? " ,y" : null;
        Check(CostNameRules.Name("weapon", "usn_agm-158c", Read) == "AGM-158C LRASM", "round and nickname");
        Check(CostNameRules.Name("weapon", "a", Read) == "R-27 Alamo", "a nickname already in the name");
        Check(CostNameRules.Name("weapon", "b", Read) == "b" && CostNameRules.Name("land", "c", Read) == "c" && CostNameRules.Name("aircraft", "x", Read) == "x", "no name: the id");
        Check(CostNameRules.Name("vessel", "usn_ddg", Read) == "Arleigh Burke-class", "a unit's name");
        Check(CostNameRules.Id(@"deck/ammunition\usn_a.INI") == "usn_a" && CostNameRules.Id(null) == "", "ids");
    }

    static void Priced(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (o, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        Type T(string n) => rt.GetType("Sest.RuntimeFixes." + n, true);
        var empty = new Dictionary<string, Dictionary<string, string>>();
        var lists = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>();
        foreach (string kind in new[] { "weapon", "vessel", "aircraft", "land" }) lists[kind] = empty;
        // Only MNO's own lists, as without Combat Cost Tracker.
        Dictionary<string, Dictionary<string, string>> Own(string id, string field, string price) => new Dictionary<string, Dictionary<string, string>> { [id] = new Dictionary<string, string> { [field] = price, ["Category"] = "ASM" } };
        var own = new Dictionary<string, Dictionary<string, Dictionary<string, string>>> { ["weapon"] = Own("round", "WeaponCosts", "70"), ["vessel"] = Own("ship", "VesselCosts", "5000"), ["aircraft"] = empty };
        Func<string, string, Dictionary<string, string>> unit = (folder, id) => new Dictionary<string, string> { ["Type"] = "Missile", ["TargetType"] = "ASuW" };
        object prices = T("CombatPrices").GetConstructors(All).Single(c => c.GetParameters().Length == 4).Invoke(new object[] { lists, empty, unit, own });
        object game = Activator.CreateInstance(T("CombatGameRecord"), true);
        T("CombatGameRecord").GetField("Name", All).SetValue(game, "Test");
        var sides = (IList)T("CombatGameRecord").GetField("Sides", All).GetValue(game);
        object side = Activator.CreateInstance(T("CombatSideRecord"), true);
        T("CombatSideRecord").GetField("Name", All).SetValue(side, "Enemy");
        Dictionary<string, long> Ledger(string f) { object l = T("CombatSideRecord").GetField(f, All).GetValue(side); return (Dictionary<string, long>)T("InventoryLedger").GetField("Ammo", All).GetValue(l); }
        Ledger("Spent")["round"] = 3; Ledger("Spent")["other"] = 2; Ledger("Platforms")["vessel:ship"] = 2; Ledger("Platforms")["aircraft:jet"] = 1; Ledger("Stores")["deck/round"] = 4;
        sides.Add(side);
        Func<string, string, string> name = (kind, id) => kind + "=" + id;
        object sheet = T("CampaignCosts").GetMethod("Sheet", All).Invoke(null, new object[] { game, prices, "live", "", name });
        object one = ((IList)T("CostSheet").GetField("Sides", All).GetValue(sheet))[0];
        string Amount(object a) => (string)T("CombatAmount").GetProperty("Text", All).GetValue(a, null);
        var amounts = (Array)T("CostSideSheet").GetField("Amounts", All).GetValue(one);
        Check(string.Join("; ", amounts.Cast<object>().Select(Amount)) == "$210 + ?; $10.0K; $0 + ?; $0; $280", "the five amounts: " + string.Join("; ", amounts.Cast<object>().Select(Amount)));
        string total = Amount(T("CostSideSheet").GetProperty("Total", All).GetValue(one, null));
        var entries = ((IList)T("CostSideSheet").GetField("Entries", All).GetValue(one)).Cast<object>().Select(e => T("CostEntry").GetField("Name", All).GetValue(e) + "*" + T("CostEntry").GetField("Count", All).GetValue(e)).OrderBy(x => x, StringComparer.Ordinal);
        Check(string.Join(" ", entries) == "aircraft=jet*1 vessel=ship*2 weapon=deck/round (deck stock, est.)*4 weapon=other*2 weapon=round*3", "the rows: " + string.Join(" ", entries));
        Check(total == "$10.5K + ?", "the total: " + total);
    }
}
