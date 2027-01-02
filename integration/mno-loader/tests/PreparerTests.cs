// MNO Loader compat pack tests. This program plays R.A.T.S. Keel's part through
// reflection only: it reads MNO.Preparer.dll's metadata as data, creates the
// type named by Keel.CompatPack, calls BeginPass and then Prepare for every DLL
// in the captured Workshop set, and applies Keel's rules to each answer. It
// compares the answers with the R16 fork (integration/beta-anchorchain),
// whose AnchorChain.dll it also loads by reflection.
//
//   mono PreparerTests.exe <MNO build folder> <fork AnchorChain.dll> <references folder> <scratch folder> [probe folder] [Keel mods folder]
//
// The probe folder holds one folder per probe DLL (run-tests.sh builds them
// from tests/probes): entry shapes that no captured image has. The Keel mods
// folder is the output of build-keel-mods.sh.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Mono.Cecil;

static class PreparerTests
{
    // The captured Anchor Chain (Workshop 3380210757) the adapted images are checked against.
    const string AnchorChainSha = "5e5724b511d747fbaaf4002de6ce2a60562d86b80ba84ce52fe469daa8ce5e31", AnchorChainVersion = "1.3.2";
    const string AirborneSideGuns = "f07a5833";
    static int checks, failures;

    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) { failures++; Console.WriteLine("FAIL " + what); }
    }

    static string Sha(string path)
    {
        using var stream = File.OpenRead(path);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    sealed class Claim { public string Native, Fallback; }

    sealed class Row
    {
        public string Dll, Sha, Decision, Path, Audit, Reason;
        public string[] LoadFirst = new string[0], Warn = new string[0];
        public bool Called;
        public override string ToString() => Decision + (Path != null ? " " + Path : "") + (Audit != null ? " [" + Audit + "]" : "")
            + (LoadFirst.Length > 0 ? " first:" + String.Join(",", LoadFirst.Select(System.IO.Path.GetFileName)) : "")
            + (Reason != null ? " (" + Reason + ")" : "");
    }

    static string managed, core, workshop, modFolder;

    static int Main(string[] args)
    {
        string build = Path.GetFullPath(args[0]), forkDll = Path.GetFullPath(args[1]), refs = Path.GetFullPath(args[2]);
        string scratch = Path.GetFullPath(args[3]);
        managed = Path.Combine(refs, "managed"); core = Path.Combine(refs, "bepinex", "core");
        workshop = Path.Combine(refs, "workshop", "library-1");
        string native = Path.Combine(managed, "Seapower-Scripts.dll");
        if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        modFolder = Path.Combine(scratch, "mods", "MNO Loader");
        Directory.CreateDirectory(modFolder);
        foreach (string name in new[] { "MNO.Preparer.dll", "MNO.Compat.dll" }) File.Copy(Path.Combine(build, name), Path.Combine(modFolder, name));
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            string simple = new AssemblyName(e.Name).Name;
            foreach (string folder in new[] { modFolder, core, Path.Combine(refs, "bepinex", "plugins") }) {
                string path = Path.Combine(folder, simple + ".dll");
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        var workshopBefore = Directory.GetFiles(workshop, "*.dll", SearchOption.AllDirectories).ToDictionary(p => p, Sha);
        string nativeSha = Sha(native);

        // 1. The declaration, read as data the way Keel's scanner reads it.
        string preparerPath = Path.Combine(modFolder, "MNO.Preparer.dll");
        var metadata = new List<KeyValuePair<string, string>>();
        using (var image = ModuleDefinition.ReadModule(preparerPath))
            foreach (var attribute in image.Assembly.CustomAttributes.Where(a => a.AttributeType.FullName == "System.Reflection.AssemblyMetadataAttribute"))
                metadata.Add(new KeyValuePair<string, string>((string)attribute.ConstructorArguments[0].Value, (string)attribute.ConstructorArguments[1].Value));
        string Single(string key) { var v = metadata.Where(m => m.Key == key).Select(m => m.Value).ToList(); Check(v.Count == 1, key + " appears once"); return v.FirstOrDefault(); }
        string typeName = Single("Keel.CompatPack");
        Check(typeName == "MNO.Loader.Preparer", "Keel.CompatPack names MNO.Loader.Preparer");
        Check(Single("Keel.CompatPackId") == "io.github.sest-hobby.mno-loader", "Keel.CompatPackId is io.github.sest-hobby.mno-loader");
        Check(!metadata.Any(m => m.Key == "Keel.CompatPackFailClosed"),
            "MNO Loader is not FailClosed: if it cannot run, Keel starts every mod as published and each claim falls back to the original");
        Check(!metadata.Any(m => m.Key.StartsWith("Keel.Preparer", StringComparison.Ordinal)), "no pre-0.9.0 Keel.Preparer key is left");
        var shape = new Regex("^([0-9a-f]{64})\\|native=(\\*|[0-9a-f]{64})\\|fallback=(hold|original)$");
        var claims = new Dictionary<string, Claim>(StringComparer.Ordinal);
        var claimLines = metadata.Where(m => m.Key == "Keel.Claim").Select(m => m.Value).ToList();
        foreach (string line in claimLines) {
            var match = shape.Match(line);
            Check(match.Success, "claim is well formed: " + line);
            if (!match.Success) continue;
            Check(!claims.ContainsKey(match.Groups[1].Value), "one claim line per hash: " + match.Groups[1].Value);
            claims[match.Groups[1].Value] = new Claim { Native = match.Groups[2].Value, Fallback = match.Groups[3].Value };
        }
        // Keel keeps only the first claim per DLL, so one line per hash, for
        // every build: MNO checks the game build itself (data/game-builds.json).
        Check(claims.Values.All(c => c.Native == "*" && c.Fallback == "original"), "every claim is native=* with fallback=original");

        // 2. The preparer type, by reflection only.
        var assembly = Assembly.LoadFrom(preparerPath);
        var type = assembly.GetType(typeName, true);
        var dictionary = typeof(IReadOnlyDictionary<string, object>);
        var begin = type.GetMethod("BeginPass", BindingFlags.Public | BindingFlags.Instance, null, new[] { dictionary }, null);
        var prepare = type.GetMethod("Prepare", BindingFlags.Public | BindingFlags.Instance, null, new[] { dictionary }, null);
        Check(type.IsPublic && type.GetConstructor(Type.EmptyTypes) != null, "the preparer type is public with a parameterless constructor");
        Check(begin != null && begin.ReturnType == typeof(void), "void BeginPass(IReadOnlyDictionary<string, object>)");
        Check(prepare != null && prepare.ReturnType == dictionary, "IReadOnlyDictionary<string, object> Prepare(IReadOnlyDictionary<string, object>)");
        var reflected = assembly.GetCustomAttributesData().Where(a => a.AttributeType == typeof(AssemblyMetadataAttribute))
            .Select(a => (string)a.ConstructorArguments[0].Value + "=" + (string)a.ConstructorArguments[1].Value).OrderBy(x => x, StringComparer.Ordinal);
        Check(reflected.SequenceEqual(metadata.Select(m => m.Key + "=" + m.Value).OrderBy(x => x, StringComparer.Ordinal)), "reflection and Cecil read the same metadata");
        var generated = (string[])type.GetMethod("ClaimLines").Invoke(null, null);
        Check(generated.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(claimLines.OrderBy(x => x, StringComparer.Ordinal)),
            "the Keel.Claim metadata equals the claim table the preparer computes from its own tables");

        // 3. The claims against the R16 fork's own tables.
        var fork = Assembly.LoadFrom(forkDll);
        var policy = fork.GetType("AnchorChain.BetaAssemblyPolicy", true);
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var adapters = ((IEnumerable)policy.GetProperty("Adapters", any).GetValue(null)).Cast<object>().ToList();
        Type adapterType = adapters[0].GetType();
        string Field(object o, string name) => (string)adapterType.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
        // Each adapted hash's adapter; its audit for this game build is asked
        // of it (ExpectedAuditOn) once the native is read, in 5c.
        var adapterOf = new Dictionary<string, object>(StringComparer.Ordinal);
        var adapted = new HashSet<string>(StringComparer.Ordinal);
        var auditOn = adapterType.GetMethod("ExpectedAuditOn", BindingFlags.NonPublic | BindingFlags.Instance);
        Check(auditOn != null, "the fork's ImageAdapter gives its audit for a game build (ExpectedAuditOn)");
        foreach (var adapter in adapters)
            foreach (string hash in (string[])adapterType.GetField("Hashes", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(adapter)) {
                adapted.Add(hash); adapterOf[hash] = adapter;
            }
        Check(adapters.Count == 13, "the fork has 13 ImageAdapters (found " + adapters.Count + ")");
        string identifyHash = (string)policy.GetField("IdentifyHash", any).GetValue(null), strikeHash = (string)policy.GetField("StrikeHash", any).GetValue(null);
        adapted.Add(identifyHash); adapted.Add(strikeHash);
        // The Dynamic Campaign Mod adapter covers three images (1.0.4, 1.0.5
        // and 1.0.6 of 18 Dec 2026); others cover the 15, 26 and 27 Dec 2026 Missile
        // Control, Test Range, Enhanced Decoy and Multi-Stage Chaff images
        // beside their earlier ones.
        Check(adapted.Count == 30, "30 adapted hashes (13 ImageAdapters on 28 images, Identify 9f0ec630, Strike 093b8ad6; found " + adapted.Count + ")");
        var holds = (IDictionary<string, string>)policy.GetField("StartupHolds", any).GetValue(null);
        var byDesign = (ICollection<string>)policy.GetField("ByDesignHolds", any).GetValue(null);
        var mnoHolds = holds.Keys.Where(h => !byDesign.Contains(h)).ToList();
        Check(holds.Count == 11 && mnoHolds.Count == 8, "8 startup holds once the 3 Keel holds are dropped");
        var pins = ((IDictionary)policy.GetField("WorkshopBepInPlugins", any).GetValue(null)).Keys.Cast<string>().ToList();
        var nested = (IDictionary)policy.GetField("NestedLoaderCompanions", any).GetValue(null);
        var entries = nested.Keys.Cast<string>().ToList();
        var companionHashes = new List<string>();
        foreach (DictionaryEntry e in nested) foreach (object c in (Array)e.Value) companionHashes.Add((string)c.GetType().GetField("Item2").GetValue(c));
        // Holds MNO Loader has an adapter for since 26 Dec 2026
        // (KeelReview.Alpine.cs): fixed for this build instead of held.
        var releasedHolds = new[] {
            "01b7d62baaf9e7760ebfe2cac1811229feb7949cc8f93573a432b70abe527cb1", "ec57f1dc8b8ed6368deb56f29d389ba83b9db3ebd7c76c3bd2cf7d7ba9a1d384",
            "10d4e9fd2e4aab1abe9699e239005f28acc535677b9559d56a542536258a0288", "b34a7a1a52d75509c959bf14e8c407e1010c9017d1f40fe8e44a7fa80bfb6a62",
            "c229173e2c5b6fed8e4fb380064f34a83eeb09dc8bd92aa54d7464dc04f51281" };
        Check(releasedHolds.All(mnoHolds.Contains) && mnoHolds.RemoveAll(releasedHolds.Contains) == 5, "5 of the 8 holds are released, 3 stay");
        var expectedClaims = new HashSet<string>(adapted.Concat(mnoHolds).Concat(pins).Concat(entries).Concat(companionHashes.Where(adapted.Contains)), StringComparer.Ordinal);
        // MNO's own Keel-only review (src/Preparer/KeelReview.cs): images first
        // seen under Keel, which the fork's tables never list.
        var mnoPolicy = type.Assembly.GetType("AnchorChain.BetaAssemblyPolicy", true);
        var keelOnlyNames = (string[])mnoPolicy.GetMethod("KeelOnlyAdapterNames", any).Invoke(null, null);
        var mnoAdapters = ((IEnumerable)mnoPolicy.GetProperty("Adapters", any).GetValue(null)).Cast<object>().ToList();
        var mnoAdapterType = mnoAdapters[0].GetType();
        var mnoAdapterNames = mnoAdapters.Select(a => (string)mnoAdapterType.GetField("Name", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(a)).ToList();
        var forkAdapterNames = adapters.Select(a => Field(a, "Name")).ToList();
        Check(mnoAdapterNames.OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(forkAdapterNames.Concat(keelOnlyNames).OrderBy(n => n, StringComparer.Ordinal)),
            "MNO's adapters are the fork's 13 plus its Keel-only " + String.Join(", ", keelOnlyNames));
        var keelOnlyAdapted = mnoAdapters.Where(a => keelOnlyNames.Contains((string)mnoAdapterType.GetField("Name", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(a)))
            .SelectMany(a => (string[])mnoAdapterType.GetField("Hashes", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(a)).ToList();
        // Each Keel-only hash's adapter, asked for its audit on this build in 5c.
        var keelAdapterOf = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var a in mnoAdapters.Where(a => keelOnlyNames.Contains((string)mnoAdapterType.GetField("Name", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(a))))
            foreach (string h in (string[])mnoAdapterType.GetField("Hashes", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(a)) keelAdapterOf[h] = a;
        var keelAuditOn = mnoAdapterType.GetMethod("ExpectedAuditOn", BindingFlags.NonPublic | BindingFlags.Instance);
        var keelPins = ((IDictionary)mnoPolicy.GetField("KeelReviewedBepInPlugins", any).GetValue(null)).Keys.Cast<string>().ToList();
        // MNO's own nested loader (src/Preparer/KeelReview.Clm.cs): Custom
        // Loadout Editor's LoadoutSelector and the LoadoutManagerBeta it loads.
        var keelNested = (IDictionary)mnoPolicy.GetField("KeelNestedLoaderCompanions", any).GetValue(null);
        var keelNestedHashes = new List<string>();
        foreach (DictionaryEntry e in keelNested) {
            keelNestedHashes.Add((string)e.Key);
            foreach (object c in (Array)e.Value) keelNestedHashes.Add((string)c.GetType().GetField("Item2").GetValue(c));
        }
        // One Keel-only adapter fixes an image the fork starts as published,
        // from its own pins: the Ghost Shark editor 0.6.12 (KeelReview.GhostShark.cs).
        // The four JMSDF Fleet plugins (KeelReview.Jmsdf.cs) and the Construction
        // Extension (KeelReview.Construction.cs) are in no other table.
        // [CT] UNREP and Controls & Settings (KeelReview.Unrep.cs) are not either;
        // of Alpine's six (KeelReview.Alpine.cs), five are released holds.
        // The nine Republic of China Armed Forces plugins (KeelReview.Rocaf.cs) are in no other table.
        // The four PLA aircraft expansion pack plugins (KeelReview.PlanAc.cs) are in no other table.
        Check(releasedHolds.All(keelOnlyAdapted.Contains), "every released hold has a Keel-only adapter");
        var keelOnlyNew = keelOnlyAdapted.Where(h => !releasedHolds.Contains(h) && !keelPins.Contains(h) && !keelNestedHashes.Contains(h) && !pins.Contains(h)).ToList();
        Check(keelOnlyAdapted.Count == 30 && keelOnlyNew.Count == 21 && keelPins.Count == 5 && keelNested.Count == 1 && keelNestedHashes.Count == 2 &&
            keelOnlyAdapted.Except(keelOnlyNew).Except(releasedHolds).All(h => new[] { keelPins.Contains(h), keelNestedHashes.Contains(h), pins.Contains(h) }.Count(x => x) == 1) &&
            keelOnlyAdapted.Count(keelPins.Contains) == 1 && keelOnlyAdapted.Count(pins.Contains) == 1 &&
            keelNestedHashes.All(keelOnlyAdapted.Contains) && !keelPins.Any(pins.Contains) && !keelOnlyAdapted.Any(adapted.Contains) &&
            !keelNestedHashes.Any(h => entries.Contains(h) || companionHashes.Contains(h)),
            "the Keel-only review: 30 adapted images (MQ-28 Ghost Bat 2.0.3; Custom Loadout Editor's LoadoutSelector and its LoadoutManagerBeta; "
            + "the Ghost Shark editor 0.6.12, one of the fork's pins; four JMSDF Fleet v1.4.3 plugins; UNREP and Controls & Settings; six Alpine parts; the Construction Extension 0.9.2; nine plugins of Republic of China Armed Forces; four plugins of the PLA aircraft expansion pack), 5 reviewed BepInEx images, none in the fork's tables");
        expectedClaims.UnionWith(keelOnlyAdapted); expectedClaims.UnionWith(keelPins);
        Check(expectedClaims.SetEquals(claims.Keys), "the claims are exactly: 15 adapted, 3 holds, " + pins.Count + " pins, the 965e6049 entry and its adapted companions, "
            + keelPins.Count + " Keel-reviewed images and the 2 Custom Loadout Editor images (" + expectedClaims.Count + " expected, " + claims.Count + " claimed)");
        Check(byDesign.All(h => !claims.ContainsKey(h)), "no claim on the 3 Keel images");

        // 4. The captured set in a stable order (folder, then path) and the fork's answers for it.
        var dlls = Directory.GetDirectories(workshop).OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal)
            .SelectMany(d => Directory.GetFiles(d, "*.dll", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal)).ToArray();
        var shaOf = dlls.ToDictionary(p => p, Sha);
        var loadedNames = new[] { "BepInEx", "0Harmony", "Mono.Cecil", "MonoMod.Utils", "MonoMod.RuntimeDetour", "Seapower-Scripts", "UnityEngine.CoreModule", "SeaPowerKeel", "AnchorChain" };
        var forkRows = ForkPass(policy, dlls, native, Path.Combine(scratch, "fork-cache"), loadedNames, out var forkAudits, out var forkCompanions);

        // 5. Pass 1, as Keel.
        string cacheRoot = Path.Combine(scratch, "BepInEx", "cache", "Keel-prepared", "io.github.sest-hobby.mno-loader");
        var preparer = Activator.CreateInstance(type);
        Check(Throws(() => prepare.Invoke(preparer, new object[] { Input(dlls[0], shaOf[dlls[0]], claims, nativeSha) }), typeof(InvalidOperationException)),
            "Prepare before BeginPass throws");
        var time = System.Diagnostics.Stopwatch.StartNew();
        var rows = KeelPass(preparer, begin, prepare, cacheRoot, nativeSha, dlls, shaOf, loadedNames, claims);
        Console.WriteLine("pass 1: " + rows.Count + " DLLs in " + time.ElapsedMilliseconds + " ms; " + Count(rows));
        Check((bool)type.GetProperty("BuildMatches").GetValue(preparer), "the captured game build " + nativeSha.Substring(0, 8) + " is one MNO reviewed (data/game-builds.json)");
        Check((int)type.GetProperty("CacheWrites").GetValue(preparer) > 0, "pass 1 wrote cache images");
        // 5-. 1.2 timing file (PassTiming.cs): header, then one line per Prepare
        // in Keel's order with the decision Keel got; diagnostics only.
        var timing = File.ReadAllLines(Path.Combine(cacheRoot, "mno-timing.txt"));
        var called = dlls.Where(d => rows[d].Called).ToArray();
        Check(timing.Length == 3 + called.Length && timing[0] == "format=2" && timing[1].StartsWith("begin-pass-ms=", StringComparison.Ordinal)
            && long.TryParse(timing[1].Substring("begin-pass-ms=".Length), out _) && timing[2] == "native=" + nativeSha.Substring(0, 8),
            "mno-timing.txt: format, BeginPass ms, game build, then one line per Prepare (" + (timing.Length - 3) + " for " + called.Length + ")");
        Check(timing.Length == 3 + called.Length && called.Select((dll, i) => timing[3 + i].Split('\t')).Zip(called, (f, dll) => f.Length == 6 && long.TryParse(f[4], out _) && long.TryParse(f[5], out _) && long.TryParse(f[0], out long ms) && ms >= 0
            && f[1] == rows[dll].Decision && f[2] == new FileInfo(dll).Directory.Name && f[3] == Path.GetFileName(dll)).All(ok => ok),
            "each timing line: ms, the decision Keel got, folder and file, in Keel's order");

        // 5a. Every DLL starts, or not, as under the fork, except where the
        // fork's own gates held an author's DLL that MNO, under Keel, lets
        // start with a note in Keel's report: an image naming game members
        // this build lacks (the part using them fails alone, and authors guard
        // it, as EC-2 Comms does), or a BepInEx plugin MNO has not reviewed
        // (Keel's own checks and crash guard apply).
        // A third case since the Ghost Shark fix: an image the fork starts as
        // published, which MNO starts from its own fixed copy (Keel-only adapter).
        var leftToKeel = new List<string>();
        var fixedForKeel = new List<string>();
        foreach (string dll in dlls) {
            var row = rows[dll];
            string mine = MnoClass(row, dll), theirs = forkRows[dll];
            bool keelCall = theirs == "NotStarted" && mine == "Start" && row.Warn.Any(w => w.StartsWith("MNO: names ", StringComparison.Ordinal) ||
                w.StartsWith("MNO: a BepInEx plugin MNO has not reviewed", StringComparison.Ordinal));
            bool keelFix = theirs == "Start" && mine == "AdaptedStart" && keelOnlyAdapted.Contains(shaOf[dll]);
            // A fourth: a hold MNO released with its adapter, and a second item's
            // byte-identical copy of it, which stands aside for the first.
            keelFix |= theirs == "NotStarted" && releasedHolds.Contains(shaOf[dll]) && (mine == "AdaptedStart" || RunsElsewhere(row));
            if (keelCall) leftToKeel.Add(Rel(dll));
            if (keelFix && row.Decision == "Use") fixedForKeel.Add(Rel(dll));
            Check(mine == theirs || keelCall || keelFix, "same outcome as the fork for " + Rel(dll) + ": MNO " + mine + " " + row + "; fork " + theirs);
        }
        Console.WriteLine("held by the fork, started by Keel with MNO's note: " + String.Join(", ", leftToKeel));
        Console.WriteLine("started as published or held by the fork, started from MNO's fixed copy under Keel: " + String.Join(", ", fixedForKeel));
        // 5b. Claimed hashes in the captured set.
        foreach (string dll in dlls) {
            string hash = shaOf[dll];
            if (!claims.ContainsKey(hash)) continue;
            var row = rows[dll];
            if (mnoHolds.Contains(hash)) Check(row.Decision == "KeepOut", "hold " + Rel(dll) + " is KeepOut: " + row);
            else if (releasedHolds.Contains(hash)) Check(row.Decision == "Use" || RunsElsewhere(row), "released hold " + Rel(dll) + " is Use, or its other copy is: " + row);
            else if (companionHashes.Contains(hash)) Check(row.Decision == "Skip" && row.Reason.StartsWith("runs through UAVWorkshopEntry.dll", StringComparison.Ordinal),
                "adapted companion " + Rel(dll) + " is Skip as its own plugin entry (its entry loads it): " + row);
            else if (adapted.Contains(hash)) Check(row.Decision == "Use", "adapter " + Rel(dll) + " is Use: " + row);
            else if (keelOnlyAdapted.Contains(hash) && (pins.Contains(hash) || keelOnlyNew.Contains(hash))) Check(row.Decision == "Use", "image with a Keel-only adapter " + Rel(dll) + " is Use: " + row);
            else if (entries.Contains(hash)) Check(row.Decision == "Unchanged" && row.LoadFirst.Length == 1, "entry " + Rel(dll) + " is Unchanged with one LoadFirst: " + row);
            else Check(row.Decision == "Unchanged", "pin " + Rel(dll) + " is Unchanged: " + row);
        }
        var present = new HashSet<string>(shaOf.Values);
        Console.WriteLine("claimed but not in the captured set: " + String.Join(", ", claims.Keys.Where(h => !present.Contains(h)).Select(h => h.Substring(0, 8))));
        // 5c. Adapted images: audits, re-checks, references.
        var inspect = policy.GetMethod("InvalidNativeFields", any);
        var members = policy.GetMethod("UnresolvedNativeMembers", any);
        using var game = ModuleDefinition.ReadModule(native);
        var anchorTypes = AllTypes(Path.Combine(workshop, "3380210757", "AnchorChain.dll"));
        Check(Sha(Path.Combine(workshop, "3380210757", "AnchorChain.dll")) == AnchorChainSha, "the captured Anchor Chain is " + AnchorChainVersion + " " + AnchorChainSha.Substring(0, 8));
        var images = new List<(string Image, string Source, string Audit)>();
        foreach (var row in rows.Values.Where(r => r.Decision == "Use")) images.Add((row.Path, row.Dll, row.Audit));
        foreach (var row in rows.Values) foreach (string first in row.LoadFirst) {
            string hash = RelativeHash(cacheRoot, first);
            string source = dlls.First(d => shaOf[d] == hash && Path.GetDirectoryName(d) == Path.GetDirectoryName(row.Dll));
            images.Add((first, source, Record(cacheRoot, hash)["audit"]));
        }
        int keelOnlyImages = images.Count(i => keelOnlyAdapted.Contains(shaOf[i.Source]));
        Check(images.Count == forkAudits.Count + keelOnlyImages && keelOnlyImages == fixedForKeel.Count,
            images.Count + " adapted images: the " + forkAudits.Count + " the fork adapted and " + keelOnlyImages + " only MNO adapts under Keel");
        foreach (var (image, source, audit) in images) {
            string hash = shaOf[source];
            using var imageResolver = new DefaultAssemblyResolver();
            foreach (string folder in new[] { Path.GetDirectoryName(source), managed, core, modFolder }) imageResolver.AddSearchDirectory(folder);
            using var module = ModuleDefinition.ReadModule(image, new ReaderParameters { AssemblyResolver = imageResolver });
            using var original = ModuleDefinition.ReadModule(source, new ReaderParameters { AssemblyResolver = imageResolver });
            string name = module.Assembly.Name.Name;
            if (adapterOf.TryGetValue(hash, out object owner)) {
                string expected = (string)auditOn.Invoke(owner, new object[] { hash, game });
                Check(audit == expected, name + " audit equals the fork's ExpectedAudit on this build: " + audit + " / " + expected);
            }
            if (keelAdapterOf.TryGetValue(hash, out object keelOwner)) {
                string expected = (string)keelAuditOn.Invoke(keelOwner, new object[] { hash, game });
                Check(audit == expected && !forkAudits.ContainsKey(name), name + " audit equals its Keel-only adapter's ExpectedAudit, and the fork wrote no image for it: " + audit + " / " + expected);
            }
            else Check(forkAudits.TryGetValue(name, out string forkAudit) && forkAudit == audit, name + " audit equals the fork's own rewrite: " + audit + " / " + forkAudit);
            var layout = (List<string>)inspect.Invoke(null, new object[] { module, game });
            Check(layout.Count == 0, name + " passes the native-field re-check (" + String.Join("; ", layout) + ")");
            var missing = (List<string>)members.Invoke(null, new object[] { module, game });
            Check(missing.Count == 0, name + " passes the missing-member re-check (" + String.Join("; ", missing.Take(3)) + ")");
            Check(name == original.Assembly.Name.Name && module.Assembly.Name.Version == original.Assembly.Name.Version, name + " keeps its assembly name and version");
            Check(Plugins(module).SequenceEqual(Plugins(original)), name + " keeps its plugin set");
            var allowed = new HashSet<string>(original.AssemblyReferences.Select(r => r.Name)
                .Concat(Directory.GetFiles(managed, "*.dll").Concat(Directory.GetFiles(core, "*.dll")).Select(Path.GetFileNameWithoutExtension)).Append("MNO.Compat"));
            var refNames = module.AssemblyReferences.Select(r => r.Name).ToList();
            Check(refNames.All(allowed.Contains), name + " references only the original's, the game's, BepInEx core's and MNO.Compat (" + String.Join(", ", refNames) + ")");
            if (refNames.Distinct().Count() != refNames.Count)
                Console.WriteLine("note: " + name + " references " + String.Join(", ", module.AssemblyReferences.GroupBy(r => r.Name).Where(g => g.Count() > 1).SelectMany(g => g).Select(r => r.FullName)));
            Check(!refNames.Contains("MNO.Preparer"), name + " does not reference the preparer");
            var originalAnchor = new HashSet<string>(original.GetTypeReferences().Where(t => Scope(t) == "AnchorChain").Select(t => t.FullName));
            var anchor = module.GetTypeReferences().Where(t => Scope(t) == "AnchorChain").Select(t => t.FullName).ToList();
            Check(anchor.All(originalAnchor.Contains), name + " names no Anchor Chain type the original does not");
            Check(anchor.All(anchorTypes.Contains), name + " names only Anchor Chain types that Anchor Chain " + AnchorChainVersion + " has (" + String.Join(", ", anchor.Where(t => !anchorTypes.Contains(t))) + ")");
            int bridges = 0;
            using (var resolver = new DefaultAssemblyResolver()) {
                resolver.AddSearchDirectory(modFolder); resolver.AddSearchDirectory(managed); resolver.AddSearchDirectory(core);
                using var check = ModuleDefinition.ReadModule(image, new ReaderParameters { AssemblyResolver = resolver });
                foreach (var member in check.GetMemberReferences().Where(m => Scope(m) == "MNO.Compat")) {
                    bridges++;
                    IMemberDefinition resolved = null;
                    try { resolved = member.Resolve(); } catch (Exception) { }
                    Check(resolved != null, name + " bridge " + member.FullName + " resolves in MNO.Compat");
                }
            }
            if (audit.Contains("locations=")) Check(refNames.Contains("MNO.Compat"), name + " reads its location through MNO.Compat");
            Check(refNames.Contains("MNO.Compat") == (bridges > 0), name + " references MNO.Compat only when it calls it (" + bridges + " calls)");
        }
        // 5d. The entry's LoadFirst names the fork's adapted companions.
        foreach (var pair in forkCompanions) {
            var mine = rows[pair.Key].LoadFirst.Select(Path.GetFileName).ToList();
            var theirs = pair.Value.Where(p => !p.StartsWith(workshop, StringComparison.Ordinal)).Select(Path.GetFileName).ToList();
            Check(mine.SequenceEqual(theirs), Rel(pair.Key) + " LoadFirst " + String.Join(",", mine) + " is the fork's adapted companions " + String.Join(",", theirs));
        }
        // 5e. Named cases.
        var side = rows.Values.Single(r => r.Sha.StartsWith(AirborneSideGuns, StringComparison.Ordinal));
        Check(side.Decision == "Unchanged" && side.Warn.Length == 0, "AirborneSideGuns (HelicopterDoorGunner, f07a5833) is Unchanged after its checks: " + side);
        var stub = rows.Values.Single(r => Path.GetFileName(r.Dll) == "SeaPowerKeel.Stub.dll");
        Check(stub.Decision == "Unchanged", "Keel's own files are left to Keel: " + stub);
        // Keel's scanner never offers AnchorChain.dll to a preparer; asked
        // directly, MNO leaves it to Keel and does not check its hash (only the
        // SETUP hash lock pins c92dd936).
        var anchorRow = rows.Values.Single(r => r.Dll.EndsWith("3380210757" + Path.DirectorySeparatorChar + "AnchorChain.dll", StringComparison.Ordinal));
        Check(anchorRow.Decision == "Unchanged" && anchorRow.Warn.Length == 0, "Workshop Anchor Chain 1.3.0, asked directly, is left to Keel: " + anchorRow);
        var contact = rows.Values.Single(r => Path.GetFileName(r.Dll) == "ContactLog.dll");
        Check(contact.Decision == "Unchanged", "an Anchor Chain plugin is not affected by the BepInEx allow-list: " + contact);
        var mixed = rows.Values.Single(r => Path.GetFileName(r.Dll) == "J16Systems.dll");
        Check(mixed.Decision == "Unchanged", "an Anchor Chain plugin with a BepInEx backup entry is not affected by the allow-list: " + mixed);
        // Two Sensor View copies on the 2 Dec capture; none from 15 Dec (unsubscribed).
        var sensor = rows.Values.Where(r => Path.GetFileName(r.Dll) == "SensorView.dll").ToList();
        if (sensor.Count == 0) Console.WriteLine("no SensorView.dll copies in this capture; the byte-identical copy check has nothing to check");
        else Check(sensor.Count == 2 && sensor[0].Decision == "Unchanged" && sensor[1].Decision == "Skip" && sensor[1].Reason.Contains("byte-identical"),
            "the second Sensor View copy is Skip as byte-identical: " + String.Join(" | ", sensor));
        var rigging = rows.Values.Where(r => Path.GetFileName(r.Dll) == "SeaPowerRigging.dll").ToList();
        Check(rigging.Count == 4 && rigging[0].Decision == "Unchanged" && rigging.Skip(1).All(r => r.Decision == "Skip"
            && r.Reason.StartsWith("another copy runs: ", StringComparison.Ordinal) && !r.Reason.Contains("ntick")
            && r.Reason.EndsWith("Keep both items ticked: the copy that loads serves both", StringComparison.Ordinal)),
            "one SeaPowerRigging loads; the 3 later copies are Skip (another copy runs), with no advice to untick an item: " + String.Join(" | ", rigging.Skip(1).Select(r => r.Reason)));
        var guidance = rows.Values.Single(r => Path.GetFileName(r.Dll) == "ExtendedGuidance.dll");
        Check(guidance.Decision == "Skip", "ExtendedGuidance is Skip (SEST profile): " + guidance);
        var loadout = rows.Values.Single(r => Path.GetFileName(r.Dll) == "LoadoutManager0_8_7.dll");
        Check(loadout.Decision == "Unchanged" && loadout.Warn.Any(w => w.StartsWith("MNO: names ", StringComparison.Ordinal) && w.Contains("game member")),
            "an unclaimed DLL naming a missing game member starts under Keel, with MNO's note in Keel's report: " + loadout + " " + String.Join(" | ", loadout.Warn));
        var companions = rows.Values.Where(r => Path.GetDirectoryName(r.Dll).EndsWith("3836566168", StringComparison.Ordinal) && Path.GetFileName(r.Dll) != "UAVWorkshopEntry.dll").ToList();
        Check(companions.Count == 5 && companions.All(r => r.Decision == "Skip" && r.Reason.StartsWith("runs through UAVWorkshopEntry.dll", StringComparison.Ordinal)),
            "the five UAV companions carry [BepInPlugin] and are Skip as entries (UAVWorkshopEntry starts them; Keel reports SKIPPED, not NOT STARTED)");
        // 5e. What Keel's report headline counts as NOT STARTED is only MNO's
        // real holds and refusals: no companion or duplicate copy among them.
        foreach (var row in rows.Values.Where(r => r.Decision == "KeepOut"))
            Check(!row.Reason.StartsWith("runs through ", StringComparison.Ordinal) && !row.Reason.StartsWith("another copy runs", StringComparison.Ordinal)
                && !row.Reason.Contains("byte-identical") && !row.Reason.Contains("is a second "),
                "a NOT STARTED row is a real hold or refusal: " + Rel(row.Dll) + " " + row.Reason);

        // 6. Pass 2, a new session on the same cache: every image is reused.
        var stamps = images.ToDictionary(i => i.Image, i => (File.GetLastWriteTimeUtc(i.Image), Sha(i.Image)));
        var second = Activator.CreateInstance(type);
        time.Restart();
        var rows2 = KeelPass(second, begin, prepare, cacheRoot, nativeSha, dlls, shaOf, loadedNames, claims);
        Console.WriteLine("pass 2: " + time.ElapsedMilliseconds + " ms; " + Count(rows2));
        Check((int)type.GetProperty("CacheWrites").GetValue(second) == 0, "pass 2 writes nothing");
        int copies = rows.Values.Count(r => releasedHolds.Contains(shaOf[r.Dll]) && RunsElsewhere(r));
        Check((int)type.GetProperty("CacheReuses").GetValue(second) == images.Count + copies, "pass 2 reuses all " + images.Count + " cached images and looks up " + copies + " second copies (" + type.GetProperty("CacheReuses").GetValue(second) + ")");
        Check(stamps.All(s => File.GetLastWriteTimeUtc(s.Key) == s.Value.Item1 && Sha(s.Key) == s.Value.Item2), "cached images are untouched by pass 2");
        Check(dlls.All(d => rows2[d].ToString() == rows[d].ToString()), "pass 2 gives the same decisions, paths and audits");

        // 7. A changed cache image is written again.
        var topo = rows.Values.Single(r => r.Decision == "Use" && Path.GetFileName(r.Dll) == "SeaPowerTopo.dll");
        Check(Path.GetFileName(Path.GetDirectoryName(topo.Path)) == "3826122523", "Topographic Map's cache image keeps its Workshop folder name");
        File.AppendAllText(topo.Path, "x");
        var third = Activator.CreateInstance(type);
        var rows3 = KeelPass(third, begin, prepare, cacheRoot, nativeSha, dlls, shaOf, loadedNames, claims);
        Check((int)type.GetProperty("CacheWrites").GetValue(third) == 1, "a tampered cache image is the only one written again");
        Check(rows3[topo.Dll].Decision == "Use" && Sha(topo.Path) == stamps[topo.Path].Item2, "the rewritten Topographic Map image is byte-identical to the first");

        // 8. A game build MNO did not review (a NativeModuleSha256 that is not
        // the installed file's): the claims say native=*, so Keel still asks
        // for every claimed DLL, and MNO adapts and holds nothing there, except
        // where the fault is between mods on every build (AnyGameBuild).
        var anyBuild = new HashSet<string>(keelAdapterOf.Where(a => (bool)mnoAdapterType.GetField("AnyGameBuild", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(a.Value)).Select(a => a.Key));
        Check(anyBuild.Count == 2, "two adapters run on every game build: the Construction Extension's and the Ghost Shark editor's (" + anyBuild.Count + ")");
        var wrong = Activator.CreateInstance(type);
        string other = new string('0', 64);
        var rowsWrong = KeelPass(wrong, begin, prepare, Path.Combine(scratch, "cache-other-build"), other, dlls, shaOf, loadedNames, claims);
        Check(rowsWrong.Values.All(r => r.Decision != "Use" || anyBuild.Contains(r.Sha)), "no other Use on another game build");
        foreach (var r in rowsWrong.Values.Where(r => anyBuild.Contains(r.Sha))) Check(r.Decision == "Use" && r.Audit == rows[r.Dll].Audit && Sha(r.Path) == Sha(rows[r.Dll].Path), Rel(r.Dll) + " gets the same image on another game build: " + r);
        Check(rowsWrong.Values.Where(r => claims.ContainsKey(r.Sha) && !anyBuild.Contains(r.Sha)).All(r => r.Called && r.Decision == "Unchanged" && r.Reason.Contains("loads as published")),
            "on another game build every other claimed DLL is asked and loads as published: no adaptation, no hold");
        Check(rowsWrong.Values.Where(r => !claims.ContainsKey(r.Sha)).All(r => r.Called && r.ToString() == rows[r.Dll].ToString()),
            "unclaimed DLLs are still checked against the installed game, with the same answers");
        Check(!(bool)type.GetProperty("BuildMatches").GetValue(wrong) && (int)type.GetProperty("CacheWrites").GetValue(wrong) == rowsWrong.Values.Count(r => anyBuild.Contains(r.Sha)), "nothing else is adapted or cached on another build");
        var direct = Answer(prepare.Invoke(wrong, new object[] { Input(topo.Dll, shaOf[topo.Dll], claims, nativeSha) }));
        Check(direct["Decision"] as string == "Unchanged", "asked on another build, a claimed adapter loads as published: " + direct["Reason"]);

        // 9. Seeded names, a re-uploaded pin, and contract errors.
        var seeded = Activator.CreateInstance(type);
        begin.Invoke(seeded, new object[] { Pass(Path.Combine(scratch, "cache-seeded"), nativeSha, new[] { contact.Dll }, new[] { "ContactLog" }) });
        var seededAnswer = Answer(prepare.Invoke(seeded, new object[] { Input(contact.Dll, shaOf[contact.Dll], claims, nativeSha) }));
        Check(seededAnswer["Decision"] as string == "Skip" && ((string)seededAnswer["Reason"]).StartsWith("another copy runs: ", StringComparison.Ordinal)
            && ((string)seededAnswer["Reason"]).Contains("already loaded") && !((string)seededAnswer["Reason"]).Contains("Keep both items"),
            "a name in LoadedAssemblyNames keeps a later copy out: " + seededAnswer["Reason"]);
        string reupload = Path.Combine(scratch, "mods", "3843495110", "EchidnaRadarPower.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(reupload));
        File.Copy(Path.Combine(workshop, "3843495110", "EchidnaRadarPower.dll"), reupload);
        using (var stream = new FileStream(reupload, FileMode.Append)) stream.Write(new byte[16], 0, 16);
        var pinAnswer = Answer(prepare.Invoke(seeded, new object[] { Input(reupload, Sha(reupload), claims, nativeSha) }));
        Check(pinAnswer["Decision"] as string == "Unchanged" && ((string[])pinAnswer["Warn"]).Any(w => w.StartsWith("MNO: a BepInEx plugin MNO has not reviewed", StringComparison.Ordinal)),
            "an unpinned BepInEx-only plugin (a re-upload of a pin at a new hash) runs under Keel's checks, with MNO's note: " + String.Join(" | ", (string[])pinAnswer["Warn"]));
        // A Dynamic Campaign Mod version MNO Loader does not name: Keel would
        // refuse a changed copy of it, so it starts as published, and Keel's
        // report says what the player may miss on this game build.
        string newDcm = Path.Combine(scratch, "mods", "3813157776", "DynamicCampaignMod.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(newDcm));
        File.Copy(Path.Combine(workshop, "3813157776", "DynamicCampaignMod.dll"), newDcm);
        using (var stream = new FileStream(newDcm, FileMode.Append)) stream.Write(new byte[16], 0, 16);
        var dcmAnswer = Answer(prepare.Invoke(seeded, new object[] { Input(newDcm, Sha(newDcm), claims, nativeSha) }));
        Check(dcmAnswer["Decision"] as string == "Unchanged" && ((string[])dcmAnswer["Warn"]).Any(w => w.StartsWith("MNO: this Dynamic Campaign Mod version is newer than this MNO Loader", StringComparison.Ordinal)),
            "a new Dynamic Campaign Mod version starts as published, with MNO's note: " + dcmAnswer["Decision"] + " " + String.Join(" | ", (string[])dcmAnswer["Warn"]));
        Check(!rows.Values.Any(r => r.Warn.Any(w => w.Contains("newer than this MNO Loader"))), "no DLL of the capture gets that note: its Dynamic Campaign Mod is adapted");
        var echidna = rows.Values.Single(r => Path.GetFileName(r.Dll) == "EchidnaRadarPower.dll");
        Check(echidna.Decision == "Unchanged", "the reviewed pin itself is Unchanged: " + echidna);
        foreach (string own in new[] { "MNO.Preparer.dll", "MNO.Compat.dll" }) {
            string path = Path.Combine(modFolder, own);
            var ownAnswer = Answer(prepare.Invoke(seeded, new object[] { Input(path, Sha(path), claims, nativeSha) }));
            Check(ownAnswer["Decision"] as string == "Unchanged", "MNO Loader's own " + own + " is Unchanged, not caught by its allow-list: " + ownAnswer["Reason"]);
        }
        var badPass = Pass(Path.Combine(scratch, "cache-bad"), nativeSha, dlls, loadedNames);
        badPass["ContractVersion"] = 2;
        Check(Throws(() => begin.Invoke(Activator.CreateInstance(type), new object[] { badPass }), typeof(NotSupportedException)), "an unknown ContractVersion fails BeginPass");

        // 9a. The probe shapes: the allow-list runs whenever Keel would start
        // a BepInEx entry, which is whenever the DLL has no exported Anchor
        // Chain entry (Keel checks [BepInPlugin] on a BaseUnityPlugin class
        // first, and starts an Anchor Chain class only when it is public and
        // implements IAnchorChainMod).
        if (args.Length > 4) {
            string probes = Path.GetFullPath(args[4]);
            // The value: whether MNO notes an unreviewed BepInEx entry. All four start.
            var expected = new Dictionary<string, bool> {
                ["ProbeInternalAc"] = true, ["ProbeAcWithoutInterface"] = true, ["ProbeOneClassBoth"] = true, ["ProbeExportedAc"] = false,
            };
            var probeGate = Activator.CreateInstance(type);
            var probeDlls = expected.Keys.Select(n => Path.Combine(probes, n, n + ".dll")).ToArray();
            Check(probeDlls.All(File.Exists), "the four probe DLLs were built");
            begin.Invoke(probeGate, new object[] { Pass(Path.Combine(scratch, "cache-probes"), nativeSha, probeDlls, new string[0]) });
            foreach (var pair in expected) {
                string path = Path.Combine(probes, pair.Key, pair.Key + ".dll");
                if (!File.Exists(path)) continue;
                var probeAnswer = Answer(prepare.Invoke(probeGate, new object[] { Input(path, Sha(path), claims, nativeSha) }));
                string got = probeAnswer["Decision"] as string;
                var notes = (string[])probeAnswer["Warn"] ?? new string[0];
                bool noted = notes.Any(w => w.StartsWith("MNO: a BepInEx plugin MNO has not reviewed", StringComparison.Ordinal));
                Check(got == "Unchanged" && noted == pair.Value,
                    "probe " + pair.Key + " starts" + (pair.Value ? ", noted as a BepInEx entry MNO has not reviewed" : " without a BepInEx note") + ": " + got + " " + String.Join(" | ", notes));
            }
        }
        else Check(false, "no probe folder given; the probe checks did not run");

        // 9b. The Keel flavour of the SEST beta mods (build-keel-mods.sh), in
        // the SEST pack's plugins folder: Anchor Chain plugins MNO leaves to
        // Keel unchanged, with no warnings, after every check.
        if (args.Length > 5) {
            string keelMods = Path.GetFullPath(args[5]);
            string plugins = Path.Combine(scratch, "mods", "3812461539", "plugins");
            Directory.CreateDirectory(plugins);
            var sest = new[] { "SEST.RuntimeFixes.dll", "SEST.ContactsFix.dll", "SEST.IdentifyDataPaths.dll", "MNO.GroundWar.dll" }.Select(n => {
                string to = Path.Combine(plugins, n); File.Copy(Path.Combine(keelMods, n), to); return to; }).ToArray();
            var sestGate = Activator.CreateInstance(type);
            begin.Invoke(sestGate, new object[] { Pass(Path.Combine(scratch, "cache-keel-mods"), nativeSha, sest, loadedNames) });
            foreach (string path in sest) {
                var sestAnswer = Answer(prepare.Invoke(sestGate, new object[] { Input(path, Sha(path), claims, nativeSha) }));
                Console.WriteLine("Keel flavour " + Path.GetFileName(path) + ": " + sestAnswer["Decision"]);
                Check(sestAnswer["Decision"] as string == "Unchanged" && ((string[])sestAnswer["Warn"]).Length == 0 && !claims.ContainsKey(Sha(path)),
                    "Keel flavour " + Path.GetFileName(path) + " is unclaimed and Unchanged, with no warnings: " + sestAnswer["Decision"] + " (" + sestAnswer["Reason"] + ")");
            }
        }
        else Console.WriteLine("NOT RUN: no Keel flavour folder given; the SEST mod checks in 9b did not run");

        // 10. MNO.Compat's OriginalLocation, without and with Keel's SourceOf.
        var paths = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "MNO.Compat").GetType("MNO.Compat.Paths", true);
        var locate = paths.GetMethod("OriginalLocation");
        Check((string)locate.Invoke(null, new object[] { typeof(PreparerTests).Assembly }) == typeof(PreparerTests).Assembly.Location, "without Keel, OriginalLocation is Location");
        FakeKeel("/fake/original/Plugin.dll");
        Check((string)locate.Invoke(null, new object[] { typeof(PreparerTests).Assembly }) == "/fake/original/Plugin.dll", "with Keel, OriginalLocation is Keel.SourceOf");

        // 11. The Workshop files were never touched.
        Check(workshopBefore.All(p => Sha(p.Key) == p.Value), "no captured Workshop file changed");

        Console.WriteLine("MNO Loader preparer checks: " + checks + " run, " + failures + " failed.");
        return failures == 0 ? 0 : 1;
    }

    static string Rel(string path) => path.StartsWith(workshop, StringComparison.Ordinal) ? path.Substring(workshop.Length + 1) : path;

    static string Count(Dictionary<string, Row> rows) => String.Join(", ", rows.Values.GroupBy(r => r.Decision).OrderBy(g => g.Key).Select(g => g.Key + "=" + g.Count()));

    static bool Throws(Action action, Type expected)
    {
        try { action(); return false; }
        catch (TargetInvocationException e) { return expected.IsInstanceOfType(e.InnerException); }
    }

    static Dictionary<string, object> Pass(string cacheRoot, string nativeSha, string[] dlls, string[] loaded) => new() {
        ["GameManagedPath"] = managed, ["GameVersion"] = "0.9.3", ["NativeModuleSha256"] = nativeSha, ["CacheRoot"] = cacheRoot,
        ["Dlls"] = dlls, ["LoadedAssemblyNames"] = loaded, ["Reload"] = false, ["ContractVersion"] = 1,
    };

    static Dictionary<string, object> Input(string dll, string sha, Dictionary<string, Claim> claims, string nativeSha)
    {
        string assemblyName = null;
        var plugins = new List<Dictionary<string, object>>();
        try {
            using var module = ModuleDefinition.ReadModule(dll);
            assemblyName = module.Assembly.Name.Name;
            foreach (var type in module.GetTypes())
                foreach (var attribute in type.CustomAttributes) {
                    string kind = attribute.AttributeType.FullName == "AnchorChain.ACPlugin" ? "AnchorChain" : attribute.AttributeType.FullName == "BepInEx.BepInPlugin" ? "BepInEx" : null;
                    if (kind == null || attribute.ConstructorArguments.Count < 3) continue;
                    plugins.Add(new Dictionary<string, object> { ["Guid"] = attribute.ConstructorArguments[0].Value, ["Name"] = attribute.ConstructorArguments[1].Value,
                        ["Version"] = attribute.ConstructorArguments[2].Value, ["Kind"] = kind, ["TypeName"] = type.FullName });
                }
        }
        catch (Exception) { }
        // Keel's FolderPath is the mod folder: the Workshop item folder for the captured set.
        string folder = Path.GetDirectoryName(dll);
        for (string up = folder; up != null; up = Path.GetDirectoryName(up))
            if (Path.GetDirectoryName(up) == workshop) { folder = up; break; }
        bool claimed = claims.TryGetValue(sha, out var claim) && (claim.Native == "*" || claim.Native == nativeSha);
        return new Dictionary<string, object> {
            ["OriginalPath"] = dll, ["Sha256OfOriginal"] = sha, ["FolderPath"] = folder, ["FolderLabel"] = Path.GetFileName(folder),
            ["AssemblyName"] = assemblyName, ["Claimed"] = claimed, ["IsLibrary"] = plugins.Count == 0, ["Plugins"] = plugins.ToArray(),
        };
    }

    static IReadOnlyDictionary<string, object> Answer(object result) => (IReadOnlyDictionary<string, object>)result;

    // Keel's part for one pass: claims first, then Prepare, then Keel's checks on each answer.
    static Dictionary<string, Row> KeelPass(object preparer, MethodInfo begin, MethodInfo prepare, string cacheRoot, string nativeSha,
        string[] dlls, Dictionary<string, string> shaOf, string[] loaded, Dictionary<string, Claim> claims)
    {
        Directory.CreateDirectory(cacheRoot);
        begin.Invoke(preparer, new object[] { Pass(cacheRoot, nativeSha, dlls, loaded) });
        var rows = new Dictionary<string, Row>();
        var known = new[] { "Unchanged", "Use", "KeepOut", "Skip" };
        foreach (string dll in dlls) {
            string sha = shaOf[dll];
            var row = new Row { Dll = dll, Sha = sha };
            rows[dll] = row;
            if (claims.TryGetValue(sha, out var claim) && claim.Native != "*" && claim.Native != nativeSha) {
                row.Decision = claim.Fallback == "hold" ? "KeepOut" : "Unchanged";
                row.Reason = "claim fallback=" + claim.Fallback;
                continue;
            }
            bool claimed = claim != null;
            var answer = Answer(prepare.Invoke(preparer, new object[] { Input(dll, sha, claims, nativeSha) }));
            row.Called = true;
            row.Decision = answer.TryGetValue("Decision", out object d) ? d as string : null;
            row.Path = answer["Path"] as string; row.Audit = answer["Audit"] as string; row.Reason = answer["Reason"] as string;
            row.LoadFirst = answer["LoadFirst"] as string[]; row.Warn = answer["Warn"] as string[];
            Check(known.Contains(row.Decision), "known decision for " + Rel(dll) + ": " + row.Decision);
            Check(row.LoadFirst != null && row.Warn != null, "LoadFirst and Warn are string arrays for " + Rel(dll));
            row.LoadFirst ??= new string[0]; row.Warn ??= new string[0];
            if (row.Decision == "Use") {
                Check(claimed, "Use only on a claimed hash: " + Rel(dll));
                Check(row.Path != null && Under(cacheRoot, row.Path) && File.Exists(row.Path) && RelativeHash(cacheRoot, row.Path) == sha, "Use path is the claimed hash's folder under CacheRoot: " + row.Path);
                Check(!String.IsNullOrEmpty(row.Audit), "Use carries an audit: " + Rel(dll));
            }
            else Check(row.Path == null && row.Audit == null, "only Use carries Path and Audit: " + Rel(dll));
            if (row.Decision == "KeepOut" || row.Decision == "Skip") Check(!String.IsNullOrEmpty(row.Reason), "a reason for " + row.Decision + " of " + Rel(dll));
            foreach (string first in row.LoadFirst) {
                string hash = Under(cacheRoot, first) ? RelativeHash(cacheRoot, first) : null;
                Check(hash != null && claims.ContainsKey(hash) && File.Exists(first), "LoadFirst is a claimed cache image: " + first);
            }
        }
        return rows;
    }

    static bool Under(string root, string path)
    {
        string full = Path.GetFullPath(path), prefix = Path.GetFullPath(root).TrimEnd('/') + "/";
        return full.StartsWith(prefix, StringComparison.Ordinal);
    }

    static string RelativeHash(string root, string path) => Path.GetFullPath(path).Substring(Path.GetFullPath(root).TrimEnd('/').Length + 1).Split('/')[0];

    static Dictionary<string, string> Record(string root, string hash) => File.ReadAllLines(Path.Combine(root, hash, "mno-cache.txt"))
        .Where(l => l.Contains('=')).ToDictionary(l => l.Substring(0, l.IndexOf('=')), l => l.Substring(l.IndexOf('=') + 1));

    // NotStarted, Start or AdaptedStart, from MNO's answer.
    static bool RunsElsewhere(Row row) => row.Decision == "Skip" && row.Reason.StartsWith("another copy runs: ", StringComparison.Ordinal);

    static string MnoClass(Row row, string dll)
    {
        if (row.Decision == "Use") return "AdaptedStart";
        if (row.Decision != "Unchanged") return "NotStarted";
        string file = Path.GetFileName(dll);
        if (file.StartsWith("SeaPowerKeel", StringComparison.OrdinalIgnoreCase) || file == "AnchorChain.dll" || file == "AnchorChain.Preloader.dll") return "NotStarted";
        try { using var module = ModuleDefinition.ReadModule(dll); if (Plugins(module).Count == 0) return "NotStarted"; }
        catch (BadImageFormatException) { return "NotStarted"; }
        return "Start";
    }

    // The fork's loop (Main.cs LoadPluginsCore), up to the CLR load: Prepare, the duplicate gate, LoadedElsewhere.
    static Dictionary<string, string> ForkPass(Type policy, string[] dlls, string native, string cache, string[] loaded,
        out Dictionary<string, string> audits, out Dictionary<string, string[]> companions)
    {
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var prepareMethod = policy.GetMethod("Prepare", any);
        var gateType = policy.GetNestedType("DuplicateGate", BindingFlags.NonPublic);
        object gate = Activator.CreateInstance(gateType, true);
        var admit = gateType.GetMethod("Admit", BindingFlags.NonPublic | BindingFlags.Instance);
        var elsewhere = gateType.GetMethod("LoadedElsewhere", any);
        var preloads = policy.GetMethod("CompanionPreloads", any);
        var result = new Dictionary<string, string>();
        audits = new Dictionary<string, string>();
        companions = new Dictionary<string, string[]>();
        // As OrderSharedRigging: the first reviewed SeaPowerRigging copy goes first.
        var order = dlls.ToList();
        var rigging = order.FirstOrDefault(p => Path.GetFileName(p) == "SeaPowerRigging.dll" && Sha(p) == "478fcaa84845ec072be27a7d5cc20cf9f10ffd351b5561907ed98cafa5b36a6b");
        if (rigging != null) { order.Remove(rigging); order.Insert(0, rigging); }
        var log = new List<string>();
        Action<string> add = log.Add;
        foreach (string dll in order) {
            string outcome = "NotStarted";
            try {
                string prepared = (string)prepareMethod.Invoke(null, new object[] { dll, native, cache, add });
                if (prepared != null && (bool)admit.Invoke(gate, new object[] { dll, prepared, add }) &&
                    elsewhere.Invoke(null, new object[] { dll, prepared, loaded }) == null) {
                    outcome = prepared == dll ? "Start" : "AdaptedStart";
                    var list = (IReadOnlyList<string>)preloads.Invoke(null, new object[] { dll });
                    if (list.Count > 0) companions[dll] = list.ToArray();
                }
            }
            catch (TargetInvocationException e) { Console.WriteLine("fork refused " + Rel(dll) + ": " + e.InnerException?.Message); }
            result[dll] = outcome;
        }
        foreach (string line in log.Where(l => l.StartsWith("ADAPTED ", StringComparison.Ordinal))) {
            int at = line.IndexOf(" in private cache: ", StringComparison.Ordinal);
            string name = line.Substring(8, at - 8), rest = line.Substring(at + 19);
            audits[name] = rest.Substring(0, rest.IndexOf("; ", StringComparison.Ordinal));
        }
        return result;
    }

    static List<string> Plugins(ModuleDefinition module) => module.GetTypes().SelectMany(t => t.CustomAttributes
        .Where(a => a.AttributeType.FullName == "AnchorChain.ACPlugin" || a.AttributeType.FullName == "BepInEx.BepInPlugin")
        .Select(a => t.FullName + ":" + a.AttributeType.Name + ":" + String.Join(",", a.ConstructorArguments.Select(c => c.Value?.ToString()))))
        .OrderBy(x => x, StringComparer.Ordinal).ToList();

    static HashSet<string> AllTypes(string path)
    {
        using var module = ModuleDefinition.ReadModule(path);
        return new HashSet<string>(module.GetTypes().Select(t => t.FullName), StringComparer.Ordinal);
    }

    static string Scope(MemberReference member)
    {
        TypeReference type = member as TypeReference ?? member.DeclaringType;
        while (type is TypeSpecification specification) type = specification.ElementType;
        while (type?.DeclaringType != null) type = type.DeclaringType;
        return (type?.Scope as AssemblyNameReference)?.Name;
    }

    // A stand-in for Keel's public static SeaPowerKeel.Keel.SourceOf(Assembly), made at run time.
    static void FakeKeel(string answer)
    {
        var builder = AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName("SeaPowerKeel"), AssemblyBuilderAccess.Run);
        var module = builder.DefineDynamicModule("SeaPowerKeel");
        var keel = module.DefineType("SeaPowerKeel.Keel", System.Reflection.TypeAttributes.Public | System.Reflection.TypeAttributes.Abstract | System.Reflection.TypeAttributes.Sealed);
        var method = keel.DefineMethod("SourceOf", System.Reflection.MethodAttributes.Public | System.Reflection.MethodAttributes.Static, typeof(string), new[] { typeof(Assembly) });
        var il = method.GetILGenerator();
        il.Emit(System.Reflection.Emit.OpCodes.Ldstr, answer);
        il.Emit(System.Reflection.Emit.OpCodes.Ret);
        keel.CreateType();
    }
}
