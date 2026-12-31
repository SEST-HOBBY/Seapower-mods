using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AnchorChain;

namespace Sest.RuntimeFixes;

// GCO's look for Dynamic Campaign Mod's commanders (owner, 16 Dec 2026:
// "Portrait 17" in a ball cap and "Portrait 13" in a flight suit don't look
// like commanders; fewer US faces; strengths and flaws in line with modern
// engagements). Global Command Operations has no commander book of its own:
// DCM gives it DCM's navies, traits and portraits (WorldCommanderBook.cs).
// This changes, in memory and for a campaign in this pack only, the book
// DCM has just attached to the campaign's definition:
//   * DCM portraits named in gco_commanders/manifest.json are left out, each
//     only while the picture on disk still has the SHA-256 it was reviewed
//     with; a navy never loses its last picture (the entries marked fallback
//     stay, else all of its own);
//   * SEST's own pictures (mno_*.png or .jpg beside the manifest) are added
//     for their navy, rank and years, and with a navy's women their names
//     (WorldCommanderWomen.cs keeps an officer's name and face together);
//   * traits and navies get the new name, text and enemy text the manifest
//     gives: the three fields DCM's own campaign "wording" changes. What a
//     trait does is DCM's code and is not touched.
// DCM builds a definition's book in CampaignDefinition.FromText (the
// campaign menu's listing, the start and every save attach to a definition
// made there), so a postfix on FromText replaces that definition's book with
// a new one: DCM's cached book and its own campaigns are never changed. DCM
// finds a portrait's file as <book's portraits folder>/<file> for others and
// <folder>/<file name> for the player's own choice (PlayerCommander
// .PortraitPath), so SEST's mno_* pictures are resolved to this pack's folder
// by two postfixes that answer for mno_* names only, installed only when the
// manifest lists one. Hash-locked to the reviewed DCM images
// (data/dcm-images.json); on any other image, or any fault, GCO keeps DCM's
// book exactly as DCM gives it, with one log line.
// Another campaign mod's portraits (manifest "external"; player Spectre via
// the owner, 18 Dec 2026: Pacific 2027's commander portraits in GCO for more
// variety) are read in place from that mod's own folder, only while its
// assembly is loaded and its [Runtime] switch is 1 (off when the line is
// absent): nothing of theirs is copied into this pack. Only the navies the
// manifest names, and none of the roles or the sex it skips, are added; each
// gets a name ext_<id>_<file>.png that the same two postfixes resolve to the
// picture in that mod's folder.
internal static class WorldCommanders
{
    private const string HarmonyId = "io.github.sest-hobby.world-commanders";
    private const string DefinitionType = "DynamicCampaignMod.Core.Data.CampaignDefinition";
    private const string BookType = "DynamicCampaignMod.Core.Data.CommanderBook";
    private const string EntryType = "DynamicCampaignMod.Core.Data.PortraitEntry";
    private const string TraitType = "DynamicCampaignMod.Core.Data.TraitDefinition";
    private const string NavyType = "DynamicCampaignMod.Core.Data.NavyDefinition";
    private const string PlayerType = "DynamicCampaignMod.Core.Sim.PlayerCommander";
    internal const string Folder = "gco_commanders";
    internal const string OwnPrefix = "mno_";
    private const string Retained = "Global Command Operations keeps Dynamic Campaign Mod's commander book as DCM gives it";
    private static readonly Regex OwnName = new Regex("^mno_[a-z0-9_]+\\.(png|jpg)$", RegexOptions.CultureInvariant);
    internal const string OutsidePrefix = "ext_";
    private static readonly Regex OutsideName = new Regex("^ext_[a-z0-9_]+\\.png$", RegexOptions.CultureInvariant);
    private static readonly Regex OutsideFile = new Regex("^[A-Za-z0-9_\\-]+\\.png$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    // [Runtime] options by name (RuntimeFixesMod sets it before Start; "0"
    // when the line is absent), read once at Start for each external source.
    internal static Func<string, string> Option = _ => "0";
    // ext_* names given to another mod's pictures, and where each picture is.
    private static readonly Dictionary<string, string> outside = new Dictionary<string, string>(StringComparer.Ordinal);

    private static bool waiting, stopped, installed;
    private static double nextBind;
    private static double Now => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
    private static string packRoot, ownFolder;
    private static Manifest manifest;
    private static readonly HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);

    private static FieldInfo defCommanders, defPath, bookNavies, bookTraits, bookPortraits, bookPath, bookBuiltin,
        entryNavy, entryRank, entryFile, entryFrom, entryTo, traitId, traitName, traitText, traitEnemy, navyId, navyName,
        navyColour, navyNations, navyRanks, navyFirst, navyLast, navyAvoid, navyFamilyFirst;
    private static Type bookType, entryType, navyType;
    private static MethodInfo fromText, portraitFile, portraitPath, clone, paper;
    private static FieldInfo signedPortrait;

    internal sealed class Hidden { internal string File, Sha256; internal bool Fallback; }
    internal sealed class Own { internal string Navy, Rank, File; internal int? From, To; internal bool Woman; }
    internal sealed class Fleet
    {
        internal string Id, Name, Colour;
        internal bool FamilyFirst;
        internal List<string> Nations, First, Last, Avoid;
        internal Dictionary<string, string> Ranks;
    }
    internal sealed class Words { internal string Name, Text, EnemyText; }
    internal sealed class Outside
    {
        internal string Id, Title, Author, Workshop, Assembly, Folder, Switch;
        internal HashSet<string> Navies, SkipRoles, SkipSex;
        internal bool On;
    }
    internal sealed class Manifest
    {
        internal readonly List<Hidden> Hide = new List<Hidden>();
        internal readonly List<Own> Portraits = new List<Own>();
        internal readonly List<Fleet> Added = new List<Fleet>();
        internal readonly List<Outside> External = new List<Outside>();
        internal readonly Dictionary<string, Words> Traits = new Dictionary<string, Words>(StringComparer.Ordinal);
        internal readonly Dictionary<string, Words> Navies = new Dictionary<string, Words>(StringComparer.Ordinal);
        internal readonly Dictionary<string, WorldCommanderWomen.Names> Women = new Dictionary<string, WorldCommanderWomen.Names>(StringComparer.Ordinal);
    }

    // As WorldCommanderBook.Start: now if DCM is loaded, else when its
    // assembly loads, with GameMain.Update every 2 s as the fallback.
    internal static void Start(Assembly native, bool enabled, string pack)
    {
        if (!enabled)
        {
            Api.Log("commanders: switched off (WorldCommanders=0); " + Retained);
            return;
        }
        try
        {
            packRoot = Path.GetFullPath(pack).TrimEnd('/', '\\');
            ownFolder = Path.Combine(packRoot, Folder);
            string file = Path.Combine(ownFolder, "manifest.json");
            if (!File.Exists(file))
            {
                Api.Log("commanders: " + file + " is missing; " + Retained);
                return;
            }
            manifest = Parse(File.ReadAllText(file));
            foreach (var x in manifest.External)
            {
                string value = null;
                try { value = Option(x.Switch); } catch { }
                x.On = value == "1";
                Api.Log("commanders: " + x.Title + " (" + x.Author + ", Workshop " + x.Workshop + ") portraits " +
                    (x.On ? "on (" + x.Switch + "=1): added from that mod's own folder while it is loaded" : "off (" + x.Switch + "=0 or absent)"));
            }
            if (TryBind()) return;
            waiting = true;
            Api.Log("commanders: Dynamic Campaign Mod is not loaded; nothing installed, and it is installed when the mod loads");
            AppDomain.CurrentDomain.AssemblyLoad += Loaded;
            Api.Postfix(Api.Method(Api.Type(native, "SeaPower.GameMain"), "Update", typeof(void)), typeof(WorldCommanders), nameof(Poll), HarmonyId + ".bootstrap");
        }
        catch (Exception ex) { Stop(ex); }
    }

    private static void Loaded(object sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (waiting && args.LoadedAssembly.GetType(DefinitionType, false) != null) { nextBind = 0; Poll(); }
        }
        catch (Exception ex) { Stop(ex); }
    }

    internal static void Poll()
    {
        if (!waiting || stopped || Now < nextBind) return;
        nextBind = Now + 2;
        try { TryBind(); }
        catch (Exception ex) { Stop(ex); }
    }

    private static bool TryBind()
    {
        var a = DcmAttach.Find(DefinitionType);
        if (a == null) return false;
        waiting = false;
        AppDomain.CurrentDomain.AssemblyLoad -= Loaded;
        string refused = Bind(a);
        if (refused != null)
        {
            stopped = true;
            Api.Log("commanders: not installed: " + refused + "; " + Retained);
            return true;
        }
        if (!installed)
        {
            Api.Postfix(fromText, typeof(WorldCommanders), nameof(AfterFromText), HarmonyId);
            bool own = manifest.Portraits.Count > 0 || manifest.External.Any(x => x.On);
            if (own)
            {
                Api.Postfix(portraitFile, typeof(WorldCommanders), nameof(AfterPortraitFile), HarmonyId + ".file");
                Api.Postfix(portraitPath, typeof(WorldCommanders), nameof(AfterPortraitPath), HarmonyId + ".player");
                if (paper != null) Api.Postfix(paper, typeof(WorldCommanders), nameof(AfterPaper), HarmonyId + ".paper");
            }
            if (manifest.Portraits.Any(o => o.Woman))
            {
                string without;
                try { without = WorldCommanderWomen.Start(a); }
                catch (Exception ex) { without = ex.GetType().Name + ": " + ex.Message; }
                if (without == null) WorldCommanderWomen.Pictures(manifest.Portraits.Where(o => o.Woman).Select(o => o.File));
                else Api.Log("commanders: no women's names and portraits: " + without + "; the men's are added");
            }
            installed = true;
            Api.Log("commanders: installed on Dynamic Campaign Mod CampaignDefinition.FromText; this pack's campaigns leave out " + manifest.Hide.Count +
                " of DCM's portraits, add " + manifest.Portraits.Count + " of SEST's and reword " + manifest.Traits.Count + " traits and " + manifest.Navies.Count +
                " navies; DCM's own campaigns are untouched" + (own ? "" : " (no SEST or other mod's portraits, so DCM's portrait lookups are not hooked)"));
        }
        return true;
    }

    private static void Stop(Exception ex)
    {
        bool first = !stopped;
        stopped = true; waiting = false;
        if (first) Api.LogFailure("commanders unavailable; " + Retained, ex);
    }

    // Null when every member is as captured on a reviewed image, else why not.
    internal static string Bind(Assembly a)
    {
        string image = BetaAssemblyPolicy.OriginalLocation(a), sha = Api.FileSha256Hex(image);
        if (DcmAttach.Refusal(a, "GCO's commander look") is string refused) return refused;
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        var def = a.GetType(DefinitionType, false);
        bookType = a.GetType(BookType, false);
        entryType = a.GetType(EntryType, false);
        var trait = a.GetType(TraitType, false);
        var navy = a.GetType(NavyType, false);
        var player = a.GetType(PlayerType, false);
        if (def == null || bookType == null || entryType == null || trait == null || navy == null || player == null)
            return "a Dynamic Campaign Mod type is missing (CampaignDefinition, CommanderBook, PortraitEntry, TraitDefinition, NavyDefinition, PlayerCommander)";
        FieldInfo F(Type t, string name, Type type, bool isStatic = false)
        {
            var f = t.GetField(name, all);
            return f != null && f.FieldType == type && f.IsStatic == isStatic && !f.IsInitOnly && !f.IsLiteral ? f : null;
        }
        Type list(Type t) => typeof(List<>).MakeGenericType(t);
        defCommanders = F(def, "commanders", bookType);
        defPath = F(def, "FilePath", typeof(string));
        bookNavies = F(bookType, "navies", list(navy));
        bookTraits = F(bookType, "traits", list(trait));
        bookPortraits = F(bookType, "portraits", list(entryType));
        bookPath = F(bookType, "PortraitsPath", typeof(string));
        bookBuiltin = bookType.GetField("Builtin", all);
        entryNavy = F(entryType, "navy", typeof(string)); entryRank = F(entryType, "rank", typeof(string)); entryFile = F(entryType, "file", typeof(string));
        entryFrom = F(entryType, "from", typeof(int?)); entryTo = F(entryType, "to", typeof(int?));
        traitId = F(trait, "id", typeof(string)); traitName = F(trait, "name", typeof(string)); traitText = F(trait, "text", typeof(string)); traitEnemy = F(trait, "enemyText", typeof(string));
        navyId = F(navy, "id", typeof(string)); navyName = F(navy, "name", typeof(string));
        navyType = navy; navyColour = F(navy, "colour", typeof(string)); navyFamilyFirst = F(navy, "familyFirst", typeof(bool));
        navyNations = F(navy, "nations", typeof(List<string>)); navyFirst = F(navy, "first", typeof(List<string>)); navyLast = F(navy, "last", typeof(List<string>));
        navyAvoid = F(navy, "avoid", typeof(List<string>)); navyRanks = F(navy, "ranks", typeof(Dictionary<string, string>));
        if (new[] { defCommanders, defPath, bookNavies, bookTraits, bookPortraits, bookPath, entryNavy, entryRank, entryFile, entryFrom, entryTo,
                traitId, traitName, traitText, traitEnemy, navyId, navyName,
                navyColour, navyFamilyFirst, navyNations, navyFirst, navyLast, navyAvoid, navyRanks }.Any(f => f == null) || bookBuiltin == null || !bookBuiltin.IsStatic || bookBuiltin.FieldType != bookType)
            return "a field of CampaignDefinition, CommanderBook, PortraitEntry, TraitDefinition or NavyDefinition is not as captured";
        fromText = def.GetMethod("FromText", all, null, new[] { typeof(string), typeof(string), typeof(string), typeof(string) }, null);
        portraitFile = bookType.GetMethod("PortraitFile", all, null, new[] { entryType }, null);
        portraitPath = player.GetMethod("PortraitPath", all, null, new[] { typeof(string), typeof(string), typeof(string) }, null);
        if (fromText == null || !fromText.IsStatic || fromText.ReturnType != def || portraitFile == null || portraitFile.IsStatic || portraitFile.ReturnType != typeof(string)
            || portraitPath == null || !portraitPath.IsStatic || portraitPath.ReturnType != typeof(string))
            return "CampaignDefinition.FromText, CommanderBook.PortraitFile or PlayerCommander.PortraitPath is not as captured";
        if (bookType.GetConstructor(Type.EmptyTypes) == null || entryType.GetConstructor(Type.EmptyTypes) == null || navyType.GetConstructor(Type.EmptyTypes) == null)
            return "CommanderBook, PortraitEntry or NavyDefinition has no constructor without arguments";
        clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        // The picture beside a message's signature. DCM joins the book's folder
        // and the file name itself there; where this is not as captured, a
        // message signed by an officer with one of these pictures shows none.
        var senders = a.GetType("DynamicCampaignMod.Core.Sim.Events.EventSenders", false);
        paper = senders?.GetMethods(all).SingleOrDefault(m => m.Name == "Paper" && m.IsStatic && m.GetParameters().Length == 2);
        signedPortrait = paper?.ReturnType.GetField("Portrait", all);
        if (signedPortrait == null || signedPortrait.FieldType != typeof(string)) paper = null;
        return null;
    }

    // Harmony postfix on CampaignDefinition.FromText(json, path, regions, hulls).
    internal static void AfterFromText(object __result)
    {
        try
        {
            string line = Apply(__result);
            if (line != null && said.Add(line)) Api.Log("commanders: " + line);
        }
        catch (Exception ex)
        {
            try { Api.LogFailure("commanders unavailable for this campaign; " + Retained, ex); } catch { }
        }
    }

    // The one line that says what was done to this definition; null for a
    // campaign of another pack.
    internal static string Apply(object definition)
    {
        if (definition == null || manifest == null || packRoot == null) return null;
        string file = defPath.GetValue(definition) as string;
        if (string.IsNullOrEmpty(file) || !Inside(file, packRoot)) return null;
        object book = defCommanders.GetValue(definition);
        if (book == null || ReferenceEquals(book, bookBuiltin.GetValue(null)))
            return Path.GetFileName(Path.GetDirectoryName(file)) + ": Dynamic Campaign Mod gave it its built-in book (no navies of its own), so there is nothing to change";
        if (string.Equals(bookPath.GetValue(book) as string, ownFolder, StringComparison.OrdinalIgnoreCase)) return null;
        var report = new List<string>();
        object made = Derive(book, report);
        defCommanders.SetValue(definition, made);
        return Path.GetFileName(Path.GetDirectoryName(file)) + ": " + string.Join("; ", report);
    }

    private static object Derive(object book, List<string> report)
    {
        object made = Activator.CreateInstance(bookType);
        string pictures = bookPath.GetValue(book) as string;
        bookPath.SetValue(made, pictures);
        // Traits and navies: shallow copies with the new words; DCM's own
        // objects (shared with its cached book) are never written.
        var traits = (IList)Activator.CreateInstance(bookTraits.FieldType);
        int worded = 0;
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (object t in (IEnumerable)bookTraits.GetValue(book) ?? new object[0])
        {
            string id = t == null ? null : traitId.GetValue(t) as string;
            if (id != null) known.Add(id);
            if (id != null && manifest.Traits.TryGetValue(id, out var w))
            {
                object c = clone.Invoke(t, null);
                if (w.Name != null) traitName.SetValue(c, w.Name);
                if (w.Text != null) traitText.SetValue(c, w.Text);
                if (w.EnemyText != null) traitEnemy.SetValue(c, w.EnemyText);
                traits.Add(c); worded++;
            }
            else traits.Add(t);
        }
        bookTraits.SetValue(made, traits);
        // SEST's pictures on disk; the women's only when their names can be kept with them.
        var ours = manifest.Portraits.Where(o => (!o.Woman || WorldCommanderWomen.Ready) && File.Exists(Path.Combine(ownFolder, o.File))).ToList();
        var navies = (IList)Activator.CreateInstance(bookNavies.FieldType);
        int renamed = 0;
        foreach (object n in (IEnumerable)bookNavies.GetValue(book) ?? new object[0])
        {
            string id = n == null ? null : navyId.GetValue(n) as string;
            if (id != null && manifest.Navies.TryGetValue(id, out var w) && w.Name != null)
            {
                object c = clone.Invoke(n, null);
                navyName.SetValue(c, w.Name);
                navies.Add(c); renamed++;
            }
            else navies.Add(n);
        }
        // Navies for nations the book has none for, after DCM's own: DCM takes
        // the book's first navy as its last resort, so the order matters.
        int joined = 0;
        foreach (var f in manifest.Added)
        {
            var all = navies.Cast<object>().Where(n => n != null).ToList();
            if (all.Any(n => navyId.GetValue(n) as string == f.Id)) continue;
            var free = f.Nations.Where(x => !all.Any(n => navyNations.GetValue(n) is List<string> has && has.Contains(x))).ToList();
            if (free.Count == 0) continue;
            object fleet = Activator.CreateInstance(navyType);
            navyId.SetValue(fleet, f.Id); navyName.SetValue(fleet, f.Name); navyColour.SetValue(fleet, f.Colour); navyFamilyFirst.SetValue(fleet, f.FamilyFirst);
            navyNations.SetValue(fleet, free); navyFirst.SetValue(fleet, f.First.ToList()); navyLast.SetValue(fleet, f.Last.ToList());
            navyAvoid.SetValue(fleet, f.Avoid.ToList()); navyRanks.SetValue(fleet, new Dictionary<string, string>(f.Ranks));
            navies.Add(fleet); joined++;
        }
        var named = new List<KeyValuePair<object, WorldCommanderWomen.Names>>();
        for (int i = 0; i < navies.Count; i++)
        {
            string id = navies[i] == null ? null : navyId.GetValue(navies[i]) as string;
            if (id == null || !manifest.Women.TryGetValue(id, out var women) || !ours.Any(o => o.Woman && o.Navy == id)) continue;
            object c = clone.Invoke(navies[i], null);
            navyFirst.SetValue(c, ((List<string>)navyFirst.GetValue(c)).Concat(women.First).Distinct().ToList());
            navies[i] = c;
            named.Add(new KeyValuePair<object, WorldCommanderWomen.Names>(c, women));
        }
        // A woman's face only where the navy has women's names to go with it.
        ours.RemoveAll(o => o.Woman && !manifest.Women.ContainsKey(o.Navy ?? ""));
        bookNavies.SetValue(made, navies);
        // Portraits: DCM's, less those hidden while still the reviewed
        // picture, then SEST's own present on disk.
        var source = ((IEnumerable)bookPortraits.GetValue(book) ?? new object[0]).Cast<object>().Where(p => p != null).ToList();
        var hide = new HashSet<object>();
        int changed = 0;
        foreach (var h in manifest.Hide)
        {
            foreach (var p in source.Where(p => string.Equals(entryFile.GetValue(p) as string, h.File, StringComparison.OrdinalIgnoreCase)))
            {
                string sha = pictures == null ? null : Sha(Path.Combine(pictures, h.File));
                if (sha == h.Sha256) hide.Add(p);
                else changed++;
            }
        }
        var own = new List<object>();
        foreach (var o in ours)
        {
            object e = Activator.CreateInstance(entryType);
            entryNavy.SetValue(e, o.Navy); entryRank.SetValue(e, o.Rank); entryFile.SetValue(e, o.File);
            entryFrom.SetValue(e, o.From); entryTo.SetValue(e, o.To);
            own.Add(e);
        }
        var others = new List<object>();
        foreach (var x in manifest.External.Where(x => x.On)) others.AddRange(OutsideEntries(x, pictures, report));
        var added = own.Concat(others).ToList();
        var kept = new List<string>();
        foreach (var g in source.GroupBy(p => entryNavy.GetValue(p) as string ?? ""))
        {
            string navy = g.Key;
            if (g.Any(p => !hide.Contains(p))) continue;
            if (added.Any(e => entryNavy.GetValue(e) == null || entryNavy.GetValue(e) as string == navy)) continue;
            var back = g.Where(p => manifest.Hide.Any(h => h.Fallback && string.Equals(h.File, entryFile.GetValue(p) as string, StringComparison.OrdinalIgnoreCase))).ToList();
            foreach (var p in back.Count > 0 ? back : g.ToList()) hide.Remove(p);
            kept.Add(navy == "" ? "(any navy)" : navy);
        }
        var portraits = (IList)Activator.CreateInstance(bookPortraits.FieldType);
        foreach (var p in source.Where(p => !hide.Contains(p))) portraits.Add(p);
        foreach (var e in added) portraits.Add(e);
        bookPortraits.SetValue(made, portraits);
        if (named.Count > 0)
        {
            object Only(bool women)
            {
                object part = Activator.CreateInstance(bookType);
                var some = (IList)Activator.CreateInstance(bookPortraits.FieldType);
                foreach (object p in portraits) if (WorldCommanderWomen.IsWomansPicture(EntryFile(p)) == women) some.Add(p);
                bookPath.SetValue(part, pictures); bookNavies.SetValue(part, navies); bookTraits.SetValue(part, traits); bookPortraits.SetValue(part, some);
                return part;
            }
            WorldCommanderWomen.Register(made, Only(true), Only(false), named);
        }
        report.Insert(0, hide.Count + " of DCM's " + source.Count + " portraits left out");
        if (changed > 0) report.Add(changed + " listed picture(s) differ from the reviewed one and are shown");
        if (kept.Count > 0) report.Add("kept the last picture(s) of " + string.Join(", ", kept));
        report.Insert(1, own.Count + " of SEST's added");
        report.Add(worded + " traits and " + renamed + " navies reworded, " + joined + " navies added for nations without one");
        if (named.Count > 0) report.Add("women's names in " + named.Count + " navies");
        var missing = manifest.Traits.Keys.Where(k => !known.Contains(k)).ToList();
        if (missing.Count > 0) report.Add("not in DCM's book, so not reworded: " + string.Join(", ", missing));
        return made;
    }

    // Another mod's portraits, read in place: the entries of its own
    // portraits/manifest.json (DCM's format: navy, rank, file, from, to; a
    // fork may add role and sex) for the navies named, less the roles and sex
    // skipped, whose picture is on disk. None while its assembly is not
    // loaded. One report item either way.
    private static readonly Dictionary<string, KeyValuePair<string, List<Dictionary<string, object>>>> outsideLists =
        new Dictionary<string, KeyValuePair<string, List<Dictionary<string, object>>>>(StringComparer.OrdinalIgnoreCase);
    private static List<object> OutsideEntries(Outside x, string dcmPictures, List<string> report)
    {
        var made = new List<object>();
        string folder = OutsideFolder(x, dcmPictures, out bool loaded);
        if (!loaded) { report.Add(x.Title + " is not loaded, so none of its portraits"); return made; }
        if (folder == null) { report.Add(x.Title + " is loaded but its " + x.Folder + "/manifest.json was not found, so none of its portraits"); return made; }
        string file = Path.Combine(folder, "manifest.json");
        var info = new FileInfo(file);
        string stamp = info.Length + ":" + info.LastWriteTimeUtc.Ticks;
        if (!(outsideLists.TryGetValue(file, out var cached) && cached.Key == stamp))
        {
            var root = StormSidecar.ParseJson(File.ReadAllText(file)) as Dictionary<string, object>;
            var list = (root != null && root.TryGetValue("portraits", out var pl) ? pl as List<object> : null)?.OfType<Dictionary<string, object>>().ToList();
            if (list == null) { report.Add(x.Title + "'s " + x.Folder + "/manifest.json has no portraits list, so none of its portraits"); return made; }
            outsideLists[file] = cached = new KeyValuePair<string, List<Dictionary<string, object>>>(stamp, list);
        }
        string S(Dictionary<string, object> o, string k) => o.TryGetValue(k, out var v) ? v as string : null;
        int? Y(Dictionary<string, object> o, string k) => o.TryGetValue(k, out var v) && v is double n ? (int?)(int)n : null;
        string slug = Slug(x.Id);
        var navies = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var p in cached.Value)
        {
            string navy = S(p, "navy"), name = S(p, "file"), role = S(p, "role"), sex = S(p, "sex");
            if (navy == null || !x.Navies.Contains(navy) || name == null || !OutsideFile.IsMatch(name)) continue;
            if (role != null && x.SkipRoles.Contains(role)) continue;
            if (sex != null && x.SkipSex.Contains(sex)) continue;
            string path = Path.Combine(folder, name);
            if (!File.Exists(path)) continue;
            string key = OutsidePrefix + slug + "_" + Slug(Path.GetFileNameWithoutExtension(name)) + ".png";
            if (outside.TryGetValue(key, out var known) && !string.Equals(known, path, StringComparison.OrdinalIgnoreCase)) continue;
            outside[key] = path;
            object e = Activator.CreateInstance(entryType);
            entryNavy.SetValue(e, navy); entryRank.SetValue(e, S(p, "rank")); entryFile.SetValue(e, key);
            entryFrom.SetValue(e, Y(p, "from")); entryTo.SetValue(e, Y(p, "to"));
            made.Add(e);
            navies[navy] = navies.TryGetValue(navy, out int n) ? n + 1 : 1;
        }
        report.Add(made.Count + " of " + x.Title + "'s " + cached.Value.Count + " portraits added from " + folder +
            (navies.Count > 0 ? " (" + string.Join(", ", navies.Select(kv => kv.Key + " " + kv.Value)) + ")" : ""));
        return made;
    }

    // The folder of another mod's portraits: beside its loaded assembly, else
    // in the Workshop folder named by its item id beside DCM's own.
    private static string OutsideFolder(Outside x, string dcmPictures, out bool loaded)
    {
        var a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(asm => { try { return asm.GetName().Name == x.Assembly; } catch { return false; } });
        loaded = a != null;
        if (a == null) return null;
        var tried = new List<string>();
        try
        {
            string image = BetaAssemblyPolicy.OriginalLocation(a);
            if (!string.IsNullOrEmpty(image)) tried.Add(Path.Combine(Path.GetDirectoryName(image), x.Folder));
        }
        catch { }
        try
        {
            if (!string.IsNullOrEmpty(dcmPictures) && !string.IsNullOrEmpty(x.Workshop))
                tried.Add(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(dcmPictures).TrimEnd('/', '\\'))), x.Workshop, x.Folder));
        }
        catch { }
        return tried.FirstOrDefault(f => File.Exists(Path.Combine(f, "manifest.json")));
    }

    private static string Slug(string text) => Regex.Replace((text ?? "").ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');

    // Harmony postfix on CommanderBook.PortraitFile(entry): SEST's mno_*
    // pictures are in this pack's folder, not the book's.
    internal static void AfterPortraitFile(object __0, ref string __result)
    {
        try
        {
            string file = __0 == null ? null : entryFile.GetValue(__0) as string;
            string mine = Mine(file);
            if (mine != null) __result = mine;
        }
        catch { }
    }

    // Harmony postfix on PlayerCommander.PortraitPath(portrait, modFolder,
    // mineFolder): the player's own choice "mod:mno_*.png".
    internal static void AfterPortraitPath(string __0, ref string __result)
    {
        try
        {
            if (__0 == null || !__0.StartsWith("mod:", StringComparison.Ordinal)) return;
            string file = Path.GetFileName(__0.Substring(4));
            string mine = Mine(file) ?? Instead(file);
            if (mine != null) __result = mine;
        }
        catch { }
    }

    // Harmony postfix on EventSenders.Paper(state, sender).
    internal static void AfterPaper(object __result)
    {
        try
        {
            string file = __result == null ? null : signedPortrait.GetValue(__result) as string;
            string mine = file == null ? null : Mine(Path.GetFileName(file));
            if (mine != null) signedPortrait.SetValue(__result, mine);
        }
        catch { }
    }

    internal static string EntryFile(object entry) => entry == null ? null : entryFile.GetValue(entry) as string;

    // A career keeps the file name of the player's face. When MNO no longer
    // ships that picture (a navy went from paintings to photographs, 31 Dec
    // 2026) the player gets one of the same navy's, always the same one,
    // instead of an empty frame; null when the navy has none.
    internal static string Instead(string file)
    {
        var old = file == null ? null : Regex.Match(file, "^mno_([a-z_]+)_([0-9]{2})\\.(png|jpg)$");
        if (old == null || !old.Success || manifest == null) return null;
        var left = manifest.Portraits.Where(o => o.Navy == old.Groups[1].Value).Select(o => Mine(o.File)).Where(p => p != null).ToList();
        return left.Count == 0 ? null : left[int.Parse(old.Groups[2].Value) % left.Count];
    }

    internal static string Mine(string file)
    {
        if (file == null) return null;
        if (OutsideName.IsMatch(file)) return outside.TryGetValue(file, out var there) && File.Exists(there) ? there : null;
        if (ownFolder == null || !OwnName.IsMatch(file)) return null;
        string path = Path.Combine(ownFolder, file);
        return File.Exists(path) ? path : null;
    }

    private static readonly Dictionary<string, KeyValuePair<string, string>> hashes = new Dictionary<string, KeyValuePair<string, string>>(StringComparer.OrdinalIgnoreCase);
    internal static string Sha(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            string stamp = info.Length + ":" + info.LastWriteTimeUtc.Ticks;
            if (hashes.TryGetValue(path, out var known) && known.Key == stamp) return known.Value;
            string sha = Api.FileSha256Hex(path);
            hashes[path] = new KeyValuePair<string, string>(stamp, sha);
            return sha;
        }
        catch { return null; }
    }

    private static bool Inside(string file, string root)
    {
        try
        {
            string full = Path.GetFullPath(file);
            return full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    // gco_commanders/manifest.json, as build_gco_commanders.py writes it, read
    // with the runtime's strict JSON reader (StormSidecar.ParseJson).
    internal static Manifest Parse(string json)
    {
        var root = StormSidecar.ParseJson(json) as Dictionary<string, object> ?? throw new InvalidDataException("manifest.json: not an object");
        if (!(root.TryGetValue("format", out var format) && format is double d && d == 1)) throw new InvalidDataException("manifest.json: format is not 1");
        var m = new Manifest();
        string S(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v as string : null;
        int? Y(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) && v is double n ? (int?)(int)n : null;
        if (root.TryGetValue("dcmPortraits", out var dp) && dp is Dictionary<string, object> dpo && dpo.TryGetValue("hide", out var hide) && hide is List<object> hl)
            foreach (var h in hl.OfType<Dictionary<string, object>>())
            {
                string f = S(h, "file"), sha = S(h, "sha256");
                if (string.IsNullOrEmpty(f) || sha == null || sha.Length != 64) throw new InvalidDataException("manifest.json: a hidden portrait needs file and sha256");
                m.Hide.Add(new Hidden { File = f, Sha256 = sha.ToLowerInvariant(), Fallback = h.TryGetValue("fallback", out var fb) && fb is bool b && b });
            }
        if (root.TryGetValue("portraits", out var pl) && pl is List<object> pll)
            foreach (var p in pll.OfType<Dictionary<string, object>>())
            {
                string f = S(p, "file");
                if (f == null || !OwnName.IsMatch(f)) throw new InvalidDataException("manifest.json: SEST's portrait " + (f ?? "(no file)") + " is not mno_*.png or mno_*.jpg");
                m.Portraits.Add(new Own { Navy = S(p, "navy"), Rank = S(p, "rank"), File = f, From = Y(p, "from"), To = Y(p, "to"), Woman = S(p, "sex") == "f" });
            }
        void WordsOf(string key, Dictionary<string, Words> into)
        {
            if (!(root.TryGetValue(key, out var v) && v is Dictionary<string, object> o)) return;
            foreach (var kv in o)
            {
                var w = kv.Value as Dictionary<string, object>;
                into[kv.Key] = new Words { Name = S(w, "name"), Text = S(w, "text"), EnemyText = S(w, "enemyText") };
            }
        }
        WordsOf("traits", m.Traits);
        WordsOf("navies", m.Navies);
        HashSet<string> Set(Dictionary<string, object> o, string k) =>
            new HashSet<string>((o.TryGetValue(k, out var v) ? v as List<object> : null)?.OfType<string>() ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        List<string> Names(Dictionary<string, object> o, string k) => (o.TryGetValue(k, out var v) ? v as List<object> : null)?.OfType<string>().Where(s => s.Trim() != "").ToList() ?? new List<string>();
        if (root.TryGetValue("addNavies", out var al) && al is List<object> all)
            foreach (var x in all.OfType<Dictionary<string, object>>())
            {
                var f = new Fleet
                {
                    Id = S(x, "id"), Name = S(x, "name"), Colour = S(x, "colour"), FamilyFirst = x.TryGetValue("familyFirst", out var ff) && ff is bool b && b,
                    Nations = Names(x, "nations"), First = Names(x, "first"), Last = Names(x, "last"), Avoid = Names(x, "avoid"),
                    Ranks = ((x.TryGetValue("ranks", out var r) ? r as Dictionary<string, object> : null) ?? new Dictionary<string, object>()).Where(kv => kv.Value is string).ToDictionary(kv => kv.Key, kv => (string)kv.Value),
                };
                // What DCM's own CommanderBook.Validate asks of a navy.
                if (string.IsNullOrEmpty(f.Id) || string.IsNullOrEmpty(f.Name) || f.Colour == null || !Regex.IsMatch(f.Colour, "^#[0-9A-Fa-f]{6}$") || f.Nations.Count == 0 || f.First.Count == 0 || f.Last.Count == 0
                    || new[] { "captain", "flag1", "rear_admiral", "vice_admiral" }.Any(k => !f.Ranks.ContainsKey(k) || !f.Ranks.ContainsKey(k + "Short")))
                    throw new InvalidDataException("manifest.json: an added navy needs id, name, colour, nations, first, last and every rank");
                m.Added.Add(f);
            }
        if (root.TryGetValue("women", out var wl) && wl is Dictionary<string, object> women)
            foreach (var kv in women)
            {
                var o = kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>();
                var names = new WorldCommanderWomen.Names();
                foreach (string first in Names(o, "first")) names.First.Add(first);
                if (o.TryGetValue("last", out var last) && last is Dictionary<string, object> forms)
                    foreach (var form in forms) if (form.Value is string hers) names.Last[form.Key] = hers;
                if (names.First.Count > 0) m.Women[kv.Key] = names;
            }
        if (root.TryGetValue("external", out var xl) && xl is List<object> xll)
            foreach (var x in xll.OfType<Dictionary<string, object>>())
            {
                var o = new Outside
                {
                    Id = S(x, "id"), Title = S(x, "title"), Author = S(x, "author"), Workshop = S(x, "workshop"),
                    Assembly = S(x, "assembly"), Folder = S(x, "folder"), Switch = S(x, "switch"),
                    Navies = Set(x, "navies"), SkipRoles = Set(x, "skipRoles"), SkipSex = Set(x, "skipSex"),
                };
                if (o.Id == null || !Regex.IsMatch(o.Id, "^[a-z0-9][a-z0-9-]*$") || string.IsNullOrEmpty(o.Title) || string.IsNullOrEmpty(o.Author)
                    || o.Workshop == null || !Regex.IsMatch(o.Workshop, "^[0-9]+$") || string.IsNullOrEmpty(o.Assembly)
                    || o.Folder == null || !Regex.IsMatch(o.Folder, "^[A-Za-z0-9_-]+$") || o.Switch == null || !Regex.IsMatch(o.Switch, "^WorldCommanders[A-Za-z0-9]+$")
                    || o.Navies.Count == 0)
                    throw new InvalidDataException("manifest.json: an external portrait source needs id, title, author, workshop, assembly, folder, switch and navies");
                m.External.Add(o);
            }
        return m;
    }
}
