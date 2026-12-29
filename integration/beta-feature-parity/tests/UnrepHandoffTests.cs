using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Sest.RuntimeFixes;

// UNREP handoff (UnrepHandoff.cs): the rules (UnrepHandoffRules, every case;
// the plan on stand-in files shaped like [CT] UNREP's supplier and MNO's
// supply blocks, none of [CT] UNREP's own content), MNO's own data (the stock
// replenishment ships carry MNO's supply block in MNO's unit file, nowhere
// else), the reader against the game's own IniHandler.ReadOwnKeys on MNO's
// unit files, the game's merge order and unit load path (Cecil, on the game
// assembly given), the binding, the Harmony prefix's parameters, and Start's
// answers. Args: flat references, candidate SEST.RuntimeFixes.dll. Run from
// the repository root. No Unity and no [CT] UNREP: what a player sees with both
// mods is the PC test's.
static class UnrepHandoffTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    const string ShippedHandoff = "1";
    static readonly string[] StockSuppliers = { "usn_aoe_sacramento", "usn_ae_kilauea", "usn_ao_t2", "wp_vt_boris_chilikin", "wp_vt_kazbek", "ir_aor_delvar" };
    // MNO's eight modern supply ships (common/ras.py CLONES), which carry MNO's
    // own fittings in [CT] UNREP's format (common/unrep_fittings.py).
    static readonly string[] MnoClones = { "usn_taoe_supply", "usn_take_lewis_clark", "usn_tao_kaiser", "jmsdf_aoe_mashuu", "rn_aor_tide", "plan_aor_type901", "plan_aor_type903a", "rfn_aor_pashin" };
    // [CT] UNREP 0.2.20's pool and store names (its format, nothing else).
    static readonly string[] UnrepPools = { "Area-defense missiles", "Point-defense missiles", "Anti-ship missiles", "Heavy anti-ship missiles", "Land-attack missiles",
        "Lightweight torpedoes", "Heavyweight torpedoes", "ASW rockets and depth charges", "Naval gun ammunition", "Autocannon and CIWS", "Countermeasures" };
    static readonly string[] UnrepStores = { "CargoFuel", "AviationFuel", "Water", "Food", "SpareParts" };

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        Reader();
        Plans();
        Data();
        Fittings();
        string parity = ReaderParity(game);
        NativePath(game.Location);
        Binding(rt, game);
        Prefix(rt, game);
        Off(rt, game);
        string running = Running(rt);
        Console.WriteLine("UNREP handoff: " + checks + " checks passed (rules, reader, plans on stand-in supplier files, MNO's data, MNO's " + MnoClones.Length + " fittings, " + parity
            + ", the game's merge order and unit load path on Seapower-Scripts " + Sha(game.Location).Substring(0, 8) + ", binding, prefix, " + running + "); no Unity, no [CT] UNREP files, no PC gameplay claim.");
    }

    static string Sha(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static void Rules()
    {
        Check(UnrepHandoffRules.ParseMode(null) == UnrepHandoffRules.Mode.WhenUnrep, "absent option = hand over while [CT] UNREP is on");
        Check(UnrepHandoffRules.ParseMode("1") == UnrepHandoffRules.Mode.WhenUnrep, "1 = hand over while [CT] UNREP is on");
        Check(UnrepHandoffRules.ParseMode(" 0 ") == UnrepHandoffRules.Mode.Off, "0 = off");
        Check(UnrepHandoffRules.ParseMode("off") == UnrepHandoffRules.Mode.Off && UnrepHandoffRules.ParseMode("False") == UnrepHandoffRules.Mode.Off, "off/false = off");
        Check(UnrepHandoffRules.ParseMode("force") == UnrepHandoffRules.Mode.WhenUnrep, "the 1.10.2 test value force reads as 1");

        Check(!UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.Off, true).Active, "off with [CT] UNREP: MNO keeps its supply");
        Check(!UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.Off, false).Active, "off without [CT] UNREP: MNO keeps its supply");
        Check(UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.WhenUnrep, true).Active, "default with [CT] UNREP: hand over");
        Check(!UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.WhenUnrep, false).Active, "default without [CT] UNREP: MNO keeps its supply");
        Check(UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.Off, true).Reason.Contains("UnrepHandoff=0"), "off names its switch");
        Check(UnrepHandoffRules.Decide(UnrepHandoffRules.Mode.WhenUnrep, false).Reason.StartsWith("[CT] UNREP is not enabled"), "the log line the PC test looks for");

        string id = UnrepHandoffRules.UnrepWorkshopId;
        Check(id == "3817593145", "[CT] UNREP's Workshop id");
        string[] on = { "[Other]", "Mod1Directory=" + id + ",True", "[LoadOrder]", "Mod1Directory=3857664985,True,3857664985", "Mod2Directory=" + id + ",True," + id };
        Check(UnrepHandoffRules.EnabledFolders(on, id).SequenceEqual(new[] { id }), "enabled Workshop entry (0.9.2+ form), only [LoadOrder] counts");
        Check(UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod7Directory=" + id + ", true" }, id), "enabled entry, older two-part form, any case");
        Check(UnrepHandoffRules.EnabledFolders(new[] { "[LoadOrder]", "Mod7Directory=CT_UNREP_dev,True," + id }, id).SequenceEqual(new[] { "CT_UNREP_dev" }), "a local copy: its own folder name");
        Check(UnrepHandoffRules.EnabledFolders(new[] { "[loadorder]", @"Mod3Directory=C:\Steam\workshop\content\1286220\" + id + ",True" }, id).SequenceEqual(new[] { id }), "a path ending in the id");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod2Directory=" + id + ",False," + id }, id), "subscribed but unticked = not enabled");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[Mods]", "Mod2Directory=" + id + ",True," + id }, id), "only [LoadOrder] counts");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod2Directory=38175931450,True" }, id), "another id that contains it");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "Mod2Directory=" + id }, id), "malformed line");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(new[] { "[LoadOrder]", "LoadOrderProfile_MNO=" + id + ",True" }, id), "a profile line is not a mod entry");
        Check(!UnrepHandoffRules.WorkshopItemEnabled(null, id), "no usersettings");

        // [CT] UNREP Beta (3864104394), used in place of the regular item.
        string beta = UnrepHandoffRules.UnrepBetaWorkshopId;
        Check(beta == "3864104394", "[CT] UNREP Beta's Workshop id");
        string regularOn = "Mod1Directory=" + id + ",True," + id, regularOff = "Mod1Directory=" + id + ",False," + id;
        string betaOn = "Mod2Directory=" + beta + ",True," + beta, betaOff = "Mod2Directory=" + beta + ",False," + beta;
        Check(UnrepHandoffRules.UnrepFolders(new[] { "[LoadOrder]", regularOff, betaOn }).SequenceEqual(new[] { beta }), "the beta item alone hands over from its own folder");
        Check(UnrepHandoffRules.UnrepFolders(new[] { "[LoadOrder]", regularOn, betaOff }).SequenceEqual(new[] { id }), "the regular item alone, as before");
        Check(UnrepHandoffRules.UnrepFolders(new[] { "[LoadOrder]", regularOn, betaOn }).SequenceEqual(new[] { id, beta }), "both ticked: either folder counts");
        Check(UnrepHandoffRules.UnrepFolders(new[] { "[LoadOrder]", regularOff, betaOff }).Count == 0 && UnrepHandoffRules.UnrepFolders(null).Count == 0, "neither ticked, no usersettings");
        Check(UnrepHandoffRules.UnrepSide(@"C:\workshop\content\1286220\" + beta + @"\unit_extensions\usn_aoe_sacramento_unrep.ini", new[] { beta }, @"C:\workshop\content\1286220\3849057685"), "the beta item's own fitting is [CT] UNREP's side");

        Check(UnrepHandoffRules.ParseShips(null).Count == 0 && UnrepHandoffRules.ParseShips("  ").Count == 0, "blank list = no limit");
        var custom = UnrepHandoffRules.ParseShips(" usn_aoe_sacramento.ini , WP_VT_KAZBEK,,");
        Check(custom.Count == 2 && custom.Contains("usn_aoe_sacramento") && custom.Contains("wp_vt_kazbek"), "custom list: trimmed, .ini dropped, case folded");
        Check(UnrepHandoffRules.Listed("usn_ao_t2", UnrepHandoffRules.ParseShips("")), "no limit: every unit is looked at");
        Check(UnrepHandoffRules.Listed("USN_AOE_Sacramento", custom) && !UnrepHandoffRules.Listed("usn_ao_t2", custom), "a limit: only its ships");
        Check(!UnrepHandoffRules.Listed(null, null) && !UnrepHandoffRules.Listed("", custom), "no unit name");

        string unrepFile = @"C:\Program Files (x86)\Steam\steamapps\workshop\content\1286220\" + id + @"\unit_extensions\usn_aoe_sacramento_unrep.ini";
        Check(UnrepHandoffRules.InFolderNamed(unrepFile, new[] { id }), "a [CT] UNREP file in its Workshop folder");
        Check(UnrepHandoffRules.InFolderNamed("D:/Mods/ct_unrep_dev/unit_extensions/x.ini", new[] { "CT_UNREP_DEV" }), "a local copy, any case and separator");
        Check(!UnrepHandoffRules.InFolderNamed(@"C:\workshop\content\1286220\3849057685\vessels\" + id + ".ini", new[] { id }), "a file named like the id is not in the folder");
        Check(!UnrepHandoffRules.InFolderNamed(@"C:\workshop\content\1286220\38175931450\x.ini", new[] { id }), "another folder that contains the id");
        string mno = @"C:\Program Files (x86)\Steam\steamapps\workshop\content\1286220\3849057685";
        Check(UnrepHandoffRules.UnderRoot(mno + @"\vessels\usn_aoe_sacramento.ini", mno + @"\"), "MNO's own unit file");
        Check(UnrepHandoffRules.UnderRoot(mno.ToLowerInvariant().Replace('\\', '/') + "/vessels/x.ini", mno), "any case and separator");
        Check(!UnrepHandoffRules.UnderRoot(mno + @"0\vessels\x.ini", mno), "a sibling folder whose name starts the same");
        Check(!UnrepHandoffRules.UnderRoot(@"C:\Program Files (x86)\Steam\steamapps\common\Sea Power\Sea Power_Data\StreamingAssets\original\vessels\usn_aoe_sacramento.ini", mno), "vanilla's file");
        Check(!UnrepHandoffRules.UnderRoot("x.ini", ""), "no pack folder");

        // [CT] UNREP's side: its own files, and MNO's fittings in its format.
        string fitting = mno + @"\vessels_overwrite\usn_taoe_supply" + UnrepHandoffRules.MnoFittingSuffix;
        Check(UnrepHandoffRules.MnoFittingSuffix == "_UNREP_SEST.ini", "the name common/unrep_fittings.py writes (SUFFIX)");
        Check(UnrepHandoffRules.UnrepSide(unrepFile, new[] { id }, mno), "[CT] UNREP's own file");
        Check(UnrepHandoffRules.UnrepSide(fitting, new[] { id }, mno) && UnrepHandoffRules.UnrepSide(fitting.ToLowerInvariant().Replace('\\', '/'), new string[0], mno), "MNO's fitting under MNO's folder, any case and separator");
        Check(!UnrepHandoffRules.UnrepSide(@"C:\workshop\content\1286220\3600000000\vessels_overwrite\usn_taoe_supply_UNREP_SEST.ini", new[] { id }, mno), "a file of that name in another mod is not MNO's fitting");
        Check(!UnrepHandoffRules.UnrepSide(mno + @"\vessels_overwrite\usn_tao_kaiser_SEST_stat.ini", new[] { id }, mno) && !UnrepHandoffRules.UnrepSide(mno + @"\vessels\usn_taoe_supply.ini", new[] { id }, mno), "MNO's other files are not");
        Check(!UnrepHandoffRules.UnrepSide(mno + @"\vessels_overwrite\_UNREP_SEST.ini", new[] { id }, mno) && !UnrepHandoffRules.UnrepSide(null, new[] { id }, mno) && !UnrepHandoffRules.UnrepSide(fitting, null, ""), "no unit in the name, no path, no MNO folder");

        Check(UnrepHandoffRules.IsSupplySection("SupplySystems") && UnrepHandoffRules.IsSupplySection("supplysystem1") && UnrepHandoffRules.IsSupplySection("SupplySystem12"), "supply sections");
        Check(!UnrepHandoffRules.IsSupplySection("SupplySystemBuddy") && !UnrepHandoffRules.IsSupplySection("SupplySystem") && !UnrepHandoffRules.IsSupplySection("UNREP") && !UnrepHandoffRules.IsSupplySection(null), "other sections");
    }

    static Dictionary<string, HashSet<string>> Keys(params string[] lines) => UnrepHandoffRules.OwnKeys(lines);

    // The one-file reader, case by case, as IniHandler.ReadFileToIni reads.
    static void Reader()
    {
        var k = Keys("#!extend vessels/x.ini", "; comment", "// comment", "# comment", "[A]", "One=1 ; tail", "Two = 2 // tail", "Three=3 # tail",
            "Four=a=b", "NoEquals", "  [B]  ", "Five=5", "[A]", "Six=6", "[ C]", "Seven=7", "[=D]", "[-E]", "[*F]", "Eight=8", "[G] trailing", "Nine=9", "[]", "Ten=10");
        Check(k.Count == 3 && k.ContainsKey("A") && k.ContainsKey("B") && k.ContainsKey("G"), "sections A, B and G; names starting with space, =, - or * and an empty name open none");
        Check(k["A"].SetEquals(new[] { "One", "Two", "Three", "Four" }), "keys with inline comments cut, a value holding = keeps its key, a line without = is no key");
        Check(!k["A"].Contains("Six") && !k.Values.Any(s => s.Contains("Seven") || s.Contains("Eight")), "a second [A] block in the same file and keys under no section are not read");
        Check(k["B"].SetEquals(new[] { "Five" }) && k["G"].SetEquals(new[] { "Nine", "Ten" }), "a trimmed section line; text after ] is ignored; [] is no section line, so Ten stays in [G]");
        Check(Keys("[a]", "X=1").ContainsKey("A") && Keys("[a]", "X=1")["A"].Contains("x"), "case-insensitive sections and keys");
        Check(UnrepHandoffRules.OwnKeys(new[] { "[A]", "Odd ; x=1", "Plain=1 ; tail" })["A"].SetEquals(new[] { "Plain" }), "with ; as a mark (261130) the odd line holds no key");
        Check(UnrepHandoffRules.OwnKeys(new[] { "[A]", "Odd ; x=1", "Plain=1 ; tail" }, new[] { "//", "#" })["A"].SetEquals(new[] { "Odd ; x", "Plain" }), "without it (261216) it does, as the game reads it");
        Check(Keys("[A]", "#!repeat n=1-2", "K{n}=1", "#!end") == null, "#!repeat: left to the game");
        Check(Keys("#!copy vessels/y.ini", "[A]", "K=1") == null && Keys("#!COPY vessels/y.ini") == null, "#!copy: left to the game");
        Check(Keys("#!alias other", "[A]") == null, "#!alias: left to the game");
        Check(UnrepHandoffRules.OwnKeys(null) == null && Keys().Count == 0, "no file, empty file");
    }

    // The plan on stand-in files with the shapes [CT] UNREP 0.2.20 and MNO
    // 1.1.1 use (key names only; values and the rest are invented here).
    static void Plans()
    {
        var mnoBlock = Keys("[General]", "UnitType=Vessel", "[SupplySystem1]", "SystemName=TruckSupplySystem", "AmmoLoadSpeed=120", "AmmoCapacity=1000",
            "SupplyRange=1.0", "MaxTargets=2", "MaxOwnVelocity=13", "MaxTargetVelocity=16", "TargetTypes=Vessel", "UpdateDelay=1",
            "NumberOfAccountableAmmunitionCategories=2", "AccountableAmmunitionCategory_1=Harpoon,4", "AccountableAmmunitionCategory_2=AirTorpedo,6");
        // A supplier whose own supply sections are cargo holds (no load speed).
        var hold = Keys("#!extend vessels/x.ini", "[UNREP]", "CargoFuelCapacityKg=1", "[SupplySystems]", "NumberOfSupplySystems=2",
            "[SupplySystem1]", "SystemName=Hold", "Collider=c", "UNREPAmmoByReference=True", "AmmoCapacity=2", "NumberOfAccountableAmmunitionCategories=1",
            "AccountableAmmunitionCategory_1=r,1", "[SupplySystem2]", "SystemName=Air", "NumberOfAccountableAmmunitionCategories=1", "AccountableAmmunitionCategory_1=Harpoon,1",
            "[UNREPAmmoPools]", "Pool=1");
        // A supplier with pools and fuel only, no supply section.
        var pools = Keys("#!extend vessels/x.ini", "[UNREP]", "CargoFuelCapacityKg=1", "[UNREPAmmoPools]", "Pool=1");
        var receiver = Keys("#!extend vessels/x.ini", "[UNREP]", "AviationFuelCapacityKg=1", "Rigging=1");

        Check(UnrepHandoffRules.IsSupplier(hold) && UnrepHandoffRules.IsSupplier(pools), "suppliers: a supply section, a pool, cargo fuel");
        Check(UnrepHandoffRules.IsSupplier(Keys("[UNREP]", "CargoFuelKg=1")) && UnrepHandoffRules.IsSupplier(Keys("[UNREPAmmoPools]")), "cargo fuel alone, a pool section alone");
        Check(!UnrepHandoffRules.IsSupplier(receiver) && !UnrepHandoffRules.IsSupplier(Keys("[UNREP]", "FoodMultiplier=2")) && !UnrepHandoffRules.IsSupplier(null), "receivers and tuning only are not suppliers");

        // The merged file the game builds: [CT] UNREP's #!extend first, then
        // MNO's unit file, first value wins, sections join.
        var counted = Keys("[SupplySystems]", "NumberOfSupplySystems=1", "[SupplySystem1]", "LoadSpeed=10");
        var bareHold = Keys("[SupplySystem1]", "SystemName=Hold");
        var inherited = UnrepHandoffRules.Plan(counted, bareHold, Merge(bareHold, counted));
        Check(inherited.Count == 1 && inherited[0].ToString() == "SupplySystem1.LoadSpeed", "numbered hold inherits the count only");
        Check(UnrepHandoffRules.Plan(counted, pools, Merge(pools, counted)).Count == 2, "pool-only handoff still removes the count");
        var merged = Merge(hold, mnoBlock);
        var plan = UnrepHandoffRules.Plan(mnoBlock, hold, merged);
        var dropped = plan.Select(r => r.ToString()).OrderBy(s => s).ToList();
        Check(dropped.SequenceEqual(new[] { "SupplySystem1.AmmoLoadSpeed", "SupplySystem1.MaxOwnVelocity", "SupplySystem1.MaxTargets", "SupplySystem1.MaxTargetVelocity",
            "SupplySystem1.SupplyRange", "SupplySystem1.TargetTypes", "SupplySystem1.UpdateDelay", "SupplySystem1.AccountableAmmunitionCategory_2" }.OrderBy(s => s)),
            "a cargo-hold supplier: MNO's load speed, range, receivers, speed limits, types, delay and its extra category go; keys both write stay (the hold's value is in force)");
        Apply(plan, merged);
        Check(Same(merged["SupplySystem1"], hold["SupplySystem1"]) && Same(merged["SupplySystem2"], hold["SupplySystem2"]) && Same(merged["SupplySystems"], hold["SupplySystems"]),
            "after the plan the supply sections hold exactly [CT] UNREP's keys");
        Check(Same(merged["General"], mnoBlock["General"]), "MNO's other sections stay");
        Check(UnrepHandoffRules.Plan(mnoBlock, hold, merged).Count == 0, "a second look changes nothing (the game may read the file again)");

        var mergedPools = Merge(pools, mnoBlock);
        var planPools = UnrepHandoffRules.Plan(mnoBlock, pools, mergedPools);
        Check(planPools.Count == 1 && planPools[0].Section == "SupplySystem1" && planPools[0].Key == null, "a pool supplier: MNO's whole supply section goes");
        Apply(planPools, mergedPools);
        Check(!mergedPools.Keys.Any(UnrepHandoffRules.IsSupplySection) && mergedPools.ContainsKey("UNREP") && mergedPools.ContainsKey("General"), "no supply section left; [CT] UNREP's own sections and MNO's others stay");

        // A key a third mod writes into the section stays; so does a section
        // MNO does not write.
        var third = Keys("[SupplySystem1]", "FuelLoadSpeed=5", "[SupplySystem3]", "SystemName=Other");
        var mergedThird = Merge(pools, mnoBlock, third);
        var planThird = UnrepHandoffRules.Plan(mnoBlock, pools, mergedThird);
        Check(planThird.Select(r => r.ToString()).OrderBy(s => s).SequenceEqual(mnoBlock["SupplySystem1"].Select(k => "SupplySystem1." + k).OrderBy(s => s)),
            "with a third mod's key in it, MNO's keys go one by one and the section stays");
        Apply(planThird, mergedThird);
        Check(Same(mergedThird["SupplySystem1"], new[] { "FuelLoadSpeed" }) && mergedThird.ContainsKey("SupplySystem3"), "the third mod's key and section stay");

        Check(UnrepHandoffRules.Plan(Keys("[General]", "UnitType=Vessel"), hold, Merge(hold, Keys("[General]", "UnitType=Vessel"))).Count == 0, "MNO writes no supply section: nothing to take out");
        Check(UnrepHandoffRules.Plan(null, hold, merged).Count == 0 && UnrepHandoffRules.Plan(mnoBlock, null, merged).Count == 0 && UnrepHandoffRules.Plan(mnoBlock, hold, null).Count == 0, "missing input: nothing");
    }

    static bool Same(IEnumerable<string> a, IEnumerable<string> b) => new HashSet<string>(a, StringComparer.OrdinalIgnoreCase).SetEquals(b);

    static Dictionary<string, List<string>> Merge(params Dictionary<string, HashSet<string>>[] files)
    {
        var merged = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            foreach (var section in file)
            {
                if (!merged.TryGetValue(section.Key, out var keys)) merged[section.Key] = keys = new List<string>();
                foreach (string key in section.Value) if (!keys.Contains(key, StringComparer.OrdinalIgnoreCase)) keys.Add(key);
            }
        }
        return merged;
    }

    static void Apply(List<UnrepHandoffRules.Removal> plan, Dictionary<string, List<string>> merged)
    {
        UnrepHandoffRules.Apply(plan, (s, k) => merged[s].RemoveAll(x => string.Equals(x, k, StringComparison.OrdinalIgnoreCase)), s => merged.Remove(s));
    }

    // MNO's data: the stock suppliers carry MNO's supply block in MNO's own
    // unit file (vanilla has none live), MNO writes no [SupplySystems] count
    // and no #!extend/#!prepend for them, and the shipped options are 1/blank.
    static void Data()
    {
        var vanilla = "mods-source/_vanilla/original/vessels";
        var dist = "integration/dist/SEST_Integration";
        Check(Directory.Exists(vanilla) && Directory.Exists(dist), "run from the repository root");
        foreach (string ship in StockSuppliers)
        {
            string v = Path.Combine(vanilla, ship + ".ini");
            Check(File.Exists(v), ship + " is a stock vessel");
            var vk = UnrepHandoffRules.OwnKeys(File.ReadAllLines(v));
            Check(vk != null && !vk.Keys.Any(UnrepHandoffRules.IsSupplySection), ship + ": vanilla has no live supply section");
            string m = Path.Combine(dist, "vessels", ship + ".ini");
            var mk = File.Exists(m) ? UnrepHandoffRules.OwnKeys(File.ReadAllLines(m)) : null;
            Check(mk != null && mk.ContainsKey("SupplySystem1") && mk["SupplySystem1"].Contains("AmmoLoadSpeed") && mk["SupplySystem1"].Contains("SupplyRange"),
                ship + ": MNO's file gives it the game's automatic supply (load speed, range)");
            Check(!mk.ContainsKey("SupplySystems"), ship + ": MNO writes no supply system count (the game's default 1)");
        }
        var modifiers = Directory.GetFiles(dist, "*.ini", SearchOption.AllDirectories)
            .Where(f => File.ReadLines(f).Take(5).Any(l => l.TrimStart().StartsWith("#!extend") || l.TrimStart().StartsWith("#!prepend")))
            .Where(f => File.ReadLines(f).Take(5).Any(l => StockSuppliers.Any(s => l.Contains("vessels/" + s + ".ini")))).ToList();
        Check(modifiers.Count == 0, "MNO has no #!extend/#!prepend file for the stock suppliers: its supply keys are all in its unit file");
        foreach (string ini in new[] { "integration/runtime-fixes/sest_runtime.ini", "integration/campaign/SEST_Campaign/plugins/sest_runtime.ini", dist + "/plugins/sest_runtime.ini" })
        {
            var lines = File.ReadAllLines(ini).Select(l => l.Trim()).ToList();
            // MNO 1.2 ships 0 until the handoff has run in game with [CT] UNREP
            // ticked; flip to 1 here and in the three copies after that test.
            Check(lines.Contains("UnrepHandoff=" + ShippedHandoff), ini + ": UnrepHandoff=" + ShippedHandoff + " (shipped value)");
            Check(lines.Count(l => l.StartsWith("UnrepHandoff=")) == 1, ini + ": one UnrepHandoff line");
            Check(lines.Contains("UnrepHandoffShips="), ini + ": UnrepHandoffShips blank (every ship [CT] UNREP supplies)");
        }
    }

    // MNO's own fittings for its eight modern supply ships, as built: only
    // [CT] UNREP's section, store and pool names, start full, no supply
    // section, read the same on both builds, and with them the handoff leaves
    // the clone no MNO supply section at all.
    static void Fittings()
    {
        string dist = Path.GetFullPath("integration/dist/SEST_Integration");
        string suffix = UnrepHandoffRules.MnoFittingSuffix;
        var shipped = Directory.GetFiles(dist, "*" + suffix, SearchOption.AllDirectories).Select(f => Path.GetRelativePath(dist, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToList();
        Check(shipped.SequenceEqual(MnoClones.Select(u => "vessels_overwrite/" + u + suffix).OrderBy(f => f, StringComparer.Ordinal)), "one fitting per modern supply ship, in vessels_overwrite, and no other file of that name");
        var extendsOf = Directory.GetFiles(dist, "*.ini", SearchOption.AllDirectories)
            .Select(f => (file: f, first: File.ReadLines(f).FirstOrDefault()?.Trim() ?? "")).Where(x => x.first.StartsWith("#!extend ")).ToList();
        foreach (string unit in MnoClones)
        {
            string fit = Path.Combine(dist, "vessels_overwrite", unit + suffix);
            string[] lines = File.ReadAllLines(fit);
            Check(lines[0] == "#!extend vessels/" + unit + ".ini", unit + ": the fitting extends the clone");
            Check(!lines.Any(l => l.TrimStart().StartsWith(";")) && !lines.Skip(1).Any(l => l.StartsWith("#!")), unit + ": comments are # lines, no other directive");
            var on261216 = UnrepHandoffRules.OwnKeys(lines, new[] { "//", "#" });
            var on261130 = UnrepHandoffRules.OwnKeys(lines);
            Check(on261216 != null && on261216.Count == 2 && on261216.ContainsKey("UNREP") && on261216.ContainsKey("UNREPAmmoPools"), unit + ": only [UNREP] and [UNREPAmmoPools], which the game ignores");
            Check(on261130.Count == on261216.Count && on261216.All(x => on261130[x.Key].SetEquals(x.Value)), unit + ": read the same on 261130 and 261216");
            var values = lines.Select(l => l.Split('=')).Where(kv => kv.Length == 2).ToDictionary(kv => kv[0].Trim(), kv => kv[1].Trim(), StringComparer.OrdinalIgnoreCase);
            Check(values.Values.All(v => long.TryParse(v, out long n) && n > 0), unit + ": every value a positive whole number (kg or AmmoPoints)");
            Check(on261216["UNREP"].All(k => UnrepStores.Any(st => k == st + "CapacityKg" || k == st + "Kg")) && on261216["UNREP"].Contains("CargoFuelCapacityKg"), unit + ": [CT] UNREP's store keys only, with cargo fuel");
            Check(UnrepStores.All(st => !values.ContainsKey(st + "CapacityKg") || values[st + "Kg"] == values[st + "CapacityKg"]), unit + ": stores start full");
            Check(on261216["UNREPAmmoPools"].All(UnrepPools.Contains) && on261216["UNREPAmmoPools"].Count >= 8, unit + ": [CT] UNREP's pool names only");
            Check(UnrepHandoffRules.IsSupplier(on261216), unit + ": the fitting makes the clone a [CT] UNREP supplier");
            Check(UnrepHandoffRules.UnrepSide(fit, new string[0], dist) && !UnrepHandoffRules.UnrepSide(fit, new string[0], Path.GetFullPath("mods-source")), unit + ": counted as [CT] UNREP's side under MNO's folder only");

            var mk = UnrepHandoffRules.OwnKeys(File.ReadAllLines(Path.Combine(dist, "vessels", unit + ".ini")));
            Check(mk != null && mk.ContainsKey("SupplySystem1") && mk["SupplySystem1"].Contains("AmmoLoadSpeed") && mk["SupplySystem1"].Contains("AmmoCapacity"), unit + ": MNO's own file gives it the game's automatic supply");
            var others = extendsOf.Where(x => x.first == "#!extend vessels/" + unit + ".ini" && !x.file.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                .Select(x => UnrepHandoffRules.OwnKeys(File.ReadAllLines(x.file))).ToList();
            Check(others.All(o => o != null && !o.Keys.Any(UnrepHandoffRules.IsSupplySection)), unit + ": no other MNO #!extend file writes a supply section");
            var merged = Merge(new[] { on261216 }.Concat(others).Concat(new[] { mk }).ToArray());
            var plan = UnrepHandoffRules.Plan(mk, on261216, merged);
            Check(plan.Count > 0 && plan.All(r => r.Key == null), unit + ": while [CT] UNREP runs, MNO's supply sections go whole");
            Apply(plan, merged);
            Check(!merged.Keys.Any(UnrepHandoffRules.IsSupplySection) && merged.ContainsKey("UNREP") && merged.ContainsKey("UNREPAmmoPools") && merged.ContainsKey("General"),
                unit + ": the clone is left with the fitting and MNO's other sections, no supply section");
        }
    }

    // The reader against the game's own IniHandler.ReadOwnKeys on every MNO
    // unit file with a supply section and the stock suppliers' vanilla files.
    static string ReaderParity(Assembly game)
    {
        var read = game.GetType("SeaPower.IniHandler", true).GetMethod("ReadOwnKeys", BindingFlags.Static | BindingFlags.Public);
        if (read == null)
        {
            return "IniHandler.ReadOwnKeys not in this build (reader parity not run)";
        }
        var paths = Directory.GetFiles("integration/dist/SEST_Integration/vessels", "*.ini")
            .Where(f => File.ReadLines(f).Any(l => l.Trim().StartsWith("[SupplySystem", StringComparison.OrdinalIgnoreCase)))
            .Concat(StockSuppliers.Select(s => "mods-source/_vanilla/original/vessels/" + s + ".ini"))
            .Concat(MnoClones.Select(u => "integration/dist/SEST_Integration/vessels_overwrite/" + u + UnrepHandoffRules.MnoFittingSuffix)).ToList();
        int compared = 0;
        foreach (string path in paths)
        {
            object[] call = { Path.GetFullPath(path), false };
            Dictionary<string, HashSet<string>> theirs;
            try { theirs = (Dictionary<string, HashSet<string>>)read.Invoke(null, call); }
            catch (TargetInvocationException e) { return "IniHandler.ReadOwnKeys needs Unity here (" + e.InnerException?.GetType().Name + "; reader parity not run)"; }
            var ours = UnrepHandoffRules.OwnKeys(File.ReadAllLines(path));
            bool inherits = (bool)call[1];
            Check(inherits ? ours == null : ours != null, path + ": a file with #!copy or #!alias is left to the game, any other is read");
            if (ours == null) continue;
            Check(theirs.Count == ours.Count && theirs.All(s => ours.TryGetValue(s.Key, out var keys) && keys.SetEquals(s.Value)), path + ": the same sections and keys as the game's ReadOwnKeys");
            compared++;
        }
        Check(compared >= 30, "reader parity on MNO's supply files and the vanilla suppliers");
        return "reader = the game's ReadOwnKeys on " + compared + " files";
    }

    // The game reads #!extend files before the unit file and keeps a key's
    // first value; LoadSupplySystems turns [SupplySystems]/[SupplySystemN] into
    // supply systems and is reached for every unit through LoadCommonData.
    static void NativePath(string gamePath)
    {
        using var module = ModuleDefinition.ReadModule(gamePath);
        var ini = module.GetType("SeaPower.IniHandler");
        Check(ini != null, "SeaPower.IniHandler");
        var readFile = ini.Methods.Single(m => m.Name == "ReadFileToIni");
        Check(readFile.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "ContainsKey")
            && !readFile.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "set_Item" && r.DeclaringType.FullName.Contains("Dictionary`2<System.String,System.String>")),
            "ReadFileToIni adds a key only when absent (first value wins, never overwritten)");
        // The game's one-file reading rules, as OwnKeys follows them.
        var strings = ini.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToList();
        Check(strings.Contains("^(//|#|;)") && strings.Contains("^\\[(.+)\\]"), "comment lines start with //, # or ;; a section line is [name]");
        Check(readFile.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "^[ =\\-*]"), "a section name starting with a space, =, - or * opens none");
        var cctor = ini.Methods.Single(m => m.Name == ".cctor").Body.Instructions;
        int sep = cctor.ToList().FindIndex(i => i.OpCode == OpCodes.Stsfld && ((FieldReference)i.Operand).Name == "commentsSeparators");
        int arr = cctor.ToList().FindLastIndex(sep, i => i.OpCode == OpCodes.Newarr);
        var marks = cctor.Skip(arr).Take(sep - arr).Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToList();
        Check(sep > 0 && arr > 0 && marks.Contains("//") && marks.Contains("#") && marks.All(m => UnrepHandoffRules.DefaultSeparators.Contains(m)),
            "a line ends early at the build's marks (" + string.Join(" ", marks) + "), which the runtime reads from the game");
        Check(readFile.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "Contains" && r.DeclaringType.FullName.StartsWith("System.Collections.Generic.List")),
            "a section named twice in one file: the repeat is skipped (sections seen in this file)");
        var open = ini.Methods.Where(m => m.Name == "open" && m.HasBody && m.Body.Instructions.Any(i => i.Operand is FieldReference f && f.Name == "_extendRegistry")).ToList();
        Check(open.Count == 1, "one open() reads the #!extend registry");
        var body = open[0].Body.Instructions;
        int extendAt = body.ToList().FindIndex(i => i.Operand is FieldReference f && f.Name == "_extendRegistry");
        var reads = body.Where(i => i.Operand is MethodReference r && r.Name == "ReadFileToIni").ToList();
        Check(reads.Count >= 4 && body.IndexOf(reads[0]) > extendAt, "open() reads files after it looks up the #!extend files");
        Check(reads[0].Previous.OpCode == OpCodes.Ldnull && reads[1].Previous.OpCode != OpCodes.Ldnull,
            "the first file open() reads is an #!extend file (no lines of its own); the unit file, with its read lines, comes second");

        var loader = module.GetType("SeaPower.ObjectBaseLoader");
        Check(loader != null, "SeaPower.ObjectBaseLoader");
        var load = loader.Methods.Where(m => m.Name == "LoadSupplySystems").ToList();
        Check(load.Count == 1 && load[0].IsStatic && load[0].HasBody, "one static LoadSupplySystems");
        var lb = load[0].Body.Instructions;
        Check(lb.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "SupplySystems") && lb.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "NumberOfSupplySystems"),
            "it reads [SupplySystems] NumberOfSupplySystems");
        Check(lb.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "SupplySystem{0}") && lb.Any(i => i.Operand is MethodReference r && r.Name == "doesSectionExist"),
            "and each [SupplySystemN] that exists");
        Check(lb.Any(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference c && c.DeclaringType.FullName == "SeaPower.SupplySystem"), "it makes the SupplySystem");
        Check(lb.Any(i => i.Operand is MethodReference r && r.Name == "LoadFromInI" && (r.DeclaringType.FullName == "SeaPower.SupplySystem" || r.DeclaringType.FullName == "SeaPower.BaseSystem")),
            "from the merged unit file (LoadFromInI)");
        var supply = module.GetType("SeaPower.SupplySystem");
        var loadFrom = supply.Methods.Single(m => m.Name == "LoadFromInI" && m.Parameters.Count == 4);
        Check(loadFrom.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "AmmoLoadSpeed") && loadFrom.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "SupplyRange"),
            "SupplySystem reads the load speed and range MNO's block sets (absent: no automatic transfer)");
        var callers = loader.Methods.Where(m => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "LoadSupplySystems" && r.DeclaringType.FullName == loader.FullName)).Select(m => m.Name).ToList();
        Check(callers.SequenceEqual(new[] { "LoadCommonData" }), "only LoadCommonData calls LoadSupplySystems");
        var vesselLoader = module.GetType("SeaPower.VesselLoader");
        Check(vesselLoader != null && vesselLoader.Methods.Any(m => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "LoadCommonData" && r.DeclaringType.FullName == loader.FullName)),
            "the vessel loader runs LoadCommonData for every ship");
        var others = loader.Methods.Where(m => m.Name != "LoadSupplySystems" && m.HasBody && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "SupplySystem{0}")).ToList();
        Check(others.Count == 0, "LoadSupplySystems is the only reader of [SupplySystemN] in the loader");
        var simple = module.GetType("SeaPower.SimpleObjectParameters");
        Check(simple != null && simple.Methods.Any(m => m.HasBody && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference f && f.Name == "_objectIniName")),
            "the unit's file name is set from its simple parameters");
    }

    static void Binding(Assembly rt, Assembly game)
    {
        var handoff = rt.GetType("Sest.RuntimeFixes.UnrepHandoff", true);
        Check(handoff.GetMethod("Bind", All).Invoke(null, new object[] { game }) == null, "binds on this game build (loader, obp, ini, IniHandler members)");
        var target = (MethodInfo)handoff.GetMethod("LoaderMethod", All).Invoke(null, new object[] { game });
        var prefix = handoff.GetMethod("BeforeLoadSupply", All);
        Check(prefix != null && prefix.IsStatic && prefix.ReturnType == typeof(bool), "BeforeLoadSupply is a static bool prefix");
        foreach (var p in prefix.GetParameters())
        {
            var tp = target.GetParameters().SingleOrDefault(x => x.Name == p.Name);
            Check(tp != null && !p.ParameterType.IsByRef && p.ParameterType.IsAssignableFrom(tp.ParameterType), "BeforeLoadSupply(" + p.Name + ") matches the game's parameter");
        }
        Check(prefix.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "obp", "ini" }), "the prefix reads obp and ini");
        var field = game.GetType("SeaPower.IniHandler", true).GetField("commentsSeparators", BindingFlags.Static | BindingFlags.NonPublic);
        Check(field != null && field.FieldType == typeof(string[]), "IniHandler.commentsSeparators is there for the runtime to read (in game; its type initializer needs Unity here)");
    }

    // The prefix always lets the game's loader run: it leaves a unit alone
    // when it is off, not listed or given nothing, and a fault (here the game's
    // IniHandler, which needs Unity) turns the handoff off for the session.
    static void Prefix(Assembly rt, Assembly game)
    {
        var handoff = rt.GetType("Sest.RuntimeFixes.UnrepHandoff", true);
        var prefix = handoff.GetMethod("BeforeLoadSupply", All);
        var active = handoff.GetField("active", All);
        var ships = handoff.GetField("ships", All);
        var obpType = game.GetType("SeaPower.ObjectBaseParameters", true);
        var iniType = game.GetType("SeaPower.IniHandler", true);
        object Unit(string name) { object o = FormatterServices.GetUninitializedObject(obpType); obpType.GetField("_objectIniName", All).SetValue(o, name); return o; }
        object noUnity = FormatterServices.GetUninitializedObject(iniType);
        var console = Console.Out;
        var log = new StringWriter();
        Console.SetOut(log);
        try
        {
            active.SetValue(null, true);
            ships.SetValue(null, UnrepHandoffRules.ParseShips("usn_ao_t2"));
            Check((bool)prefix.Invoke(null, new[] { Unit("usn_aoe_sacramento"), noUnity }), "a unit outside UnrepHandoffShips: the game loads as before");
            ships.SetValue(null, UnrepHandoffRules.ParseShips(""));
            Check((bool)prefix.Invoke(null, new[] { Unit("usn_aoe_sacramento"), null }), "no ini: the game loads as before");
            Check((bool)prefix.Invoke(null, new object[] { null, noUnity }), "no unit: the game loads as before");
            Check((bool)active.GetValue(null) && log.ToString().Length == 0, "none of these touched the file, turned the handoff off or logged");
            Check((bool)prefix.Invoke(null, new[] { Unit("usn_aoe_sacramento"), noUnity }), "a fault: the game loads as before");
            Check(!(bool)active.GetValue(null) && log.ToString().Contains("UNREP handoff off for this session"), "a fault turns the handoff off for the session, with one log line");
            Check((bool)prefix.Invoke(null, new[] { Unit("usn_aoe_sacramento"), noUnity }), "inactive: the game loads as before");
        }
        finally { Console.SetOut(console); active.SetValue(null, false); }
    }

    // Off, and on without [CT] UNREP: one log line, nothing patched.
    static void Off(Assembly rt, Assembly game)
    {
        var handoff = rt.GetType("Sest.RuntimeFixes.UnrepHandoff", true);
        var start = handoff.GetMethod("Start", All);
        var active = handoff.GetField("active", All);
        string settings = Path.Combine(Path.GetTempPath(), "unrep-handoff-usersettings-" + Guid.NewGuid().ToString("N") + ".ini");
        File.WriteAllLines(settings, new[] { "[LoadOrder]", "Mod1Directory=3857664985,True,3857664985", "Mod2Directory=3849057685,True,3849057685", "Mod3Directory=3817593145,False,3817593145" });
        var console = Console.Out;
        try
        {
            var log = new StringWriter();
            Console.SetOut(log);
            start.Invoke(null, new object[] { game, "0", "", settings, "/tmp/pack" });
            Check(log.ToString().Contains("UnrepHandoff=0") && !(bool)active.GetValue(null), "off says so and patches nothing");
            log = new StringWriter();
            Console.SetOut(log);
            start.Invoke(null, new object[] { game, "1", "", settings, "/tmp/pack" });
            Check(log.ToString().Contains("UNREP handoff [CT] UNREP is not enabled: MNO's supply ships keep their own supply system") && !(bool)active.GetValue(null),
                "subscribed but unticked: says so and patches nothing");
        }
        finally { Console.SetOut(console); File.Delete(settings); }
    }

    // Ticked is not running: [CT] UNREP 0.2.20 does not start on 261216b
    // (PC test 19 Dec 2026) while its data still loads. The prefix asks
    // UnrepRunning before it plans anything, and UnrepCodeRunning finds a
    // Harmony patch by the folder its assembly was loaded from.
    static string Running(Assembly rt)
    {
        var handoff = rt.GetType("Sest.RuntimeFixes.UnrepHandoff", true);
        var codeRunning = handoff.GetMethod("UnrepCodeRunning", All);
        Check(codeRunning != null && handoff.GetMethod("UnrepRunning", All) != null, "the running check exists");
        using (var module = ModuleDefinition.ReadModule(rt.Location))
        {
            var type = module.GetType("Sest.RuntimeFixes.UnrepHandoff");
            var body = type.Methods.Single(m => m.Name == "BeforeLoadSupply").Body.Instructions;
            int gate = body.ToList().FindIndex(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference m && m.Name == "UnrepRunning");
            int plan = body.ToList().FindIndex(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference m && m.Name == "Plan");
            int apply = body.ToList().FindIndex(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference m && m.Name == "Apply");
            Check(gate >= 0 && plan > gate && apply > gate, "the prefix asks whether [CT] UNREP's code runs before it plans or removes anything");
            var start = type.Methods.Single(m => m.Name == "Start").Body.Instructions;
            Check(start.Any(i => i.OpCode == OpCodes.Stsfld && i.Operand is FieldReference f && f.Name == "running"), "Start clears what an earlier session saw");
        }
        string folder = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(typeof(UnrepHandoffTests).Assembly.Location)));
        Check(!(bool)codeRunning.Invoke(null, new object[] { new List<string> { "3817593145" } }), "no patch from [CT] UNREP's folder: not running");
        try
        {
            var harmony = new HarmonyLib.Harmony("io.github.sest-hobby.unrep-handoff-test");
            harmony.Patch(typeof(UnrepHandoffTests).GetMethod(nameof(Stand), All), prefix: new HarmonyLib.HarmonyMethod(typeof(UnrepHandoffTests).GetMethod(nameof(StandPrefix), All)));
        }
        catch (Exception error)
        {
            return "running check by IL (Harmony cannot patch here: " + error.GetType().Name + ")";
        }
        Check((bool)codeRunning.Invoke(null, new object[] { new List<string> { folder } }), "a patch from an assembly in the named folder: running");
        Check(!(bool)codeRunning.Invoke(null, new object[] { new List<string> { "3817593145" } }), "a patch from another folder does not count");
        return "running check";
    }

    static int Stand() => 1;

    static bool StandPrefix() => true;
}
