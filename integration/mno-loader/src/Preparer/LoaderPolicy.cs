// MNO Loader: the decision for one DLL that R.A.T.S. Keel offers to the
// preparer. It reuses the R16 checks and adapters, which are linked unchanged
// from integration/beta-anchorchain/source, and turns their old
// "path or null" answer into a Keel decision: Unchanged, Use, KeepOut or Skip.
//
// This file is part of class BetaAssemblyPolicy because the linked R16 files
// declare that class in namespace AnchorChain. The assembly is MNO.Preparer,
// so nothing here is the Anchor Chain assembly or collides with it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

// Everything one Keel pass gives the preparer, read once in BeginPass.
internal sealed class MnoPass
{
    internal string ManagedPath, NativePath, NativeSha256, NativeFileSha256, CacheRoot, PreparerSha256, CompatSha256, PreparerFolder;
    // True only when both Keel's NativeModuleSha256 and the file on disk are
    // a reviewed build (data/game-builds.json). Adapters run only then.
    internal bool BuildMatches;
    internal ModuleDefinition Native;
    internal BetaAssemblyPolicy.DuplicateGate Gate;
    internal List<string> LoadedNames = new();
    // Simple names an adapted image may newly reference: the game's Managed
    // folder, BepInEx core and MNO Compat (Keel checks the same set).
    internal HashSet<string> AllowedReferences = new(StringComparer.OrdinalIgnoreCase);
    internal int CacheWrites, CacheReuses;
}

internal sealed class MnoDecision
{
    internal const string Unchanged = "Unchanged", Use = "Use", KeepOut = "KeepOut", Skip = "Skip";
    internal string Decision, Path, Audit, Reason;
    internal readonly List<string> LoadFirst = new();
    internal readonly List<string> Warn = new();

    internal static MnoDecision Make(string decision, string reason) => new() { Decision = decision, Reason = reason };
}

public static partial class BetaAssemblyPolicy
{
    // The startup holds MNO keeps under Keel: the author verdicts. The three
    // R.A.T.S. Keel holds were SEST decisions against a second loader; under
    // Keel they are dropped by design. An image MNO has an adapter for is no
    // longer held (KeelReview.Alpine.cs).
    internal static bool IsMnoHold(string hash) => StartupHolds.ContainsKey(hash) && !ByDesignHolds.Contains(hash) && AdapterFor(hash) == null;

    // The images MNO rewrites: every ImageAdapter hash, plus the Identify and
    // Coordinated Strike paths inside AdaptCapturedImage.
    internal static bool IsAdaptedHash(string hash) => hash == IdentifyHash || hash == StrikeHash || AdapterFor(hash) != null;

    // Files Keel itself never starts as plugins (its scanner leaves them out
    // by name and never offers them to a preparer). MNO does not hold them:
    // Keel needs AnchorChain.dll as the library for every Anchor Chain mod.
    private static bool KeelNeverStarts(string file) =>
        file.StartsWith("SeaPowerKeel", StringComparison.OrdinalIgnoreCase) ||
        String.Equals(file, "AnchorChain.dll", StringComparison.OrdinalIgnoreCase) ||
        String.Equals(file, "AnchorChain.Preloader.dll", StringComparison.OrdinalIgnoreCase);

    internal static MnoDecision MnoPrepare(MnoPass pass, string source, bool keelClaimed, string keelSha)
    {
        source = Path.GetFullPath(source);
        string file = Path.GetFileName(source);
        if (!File.Exists(source)) return MnoDecision.Make(MnoDecision.KeepOut, "the file is missing");
        string hash = Hash(source);
        if (!String.IsNullOrEmpty(keelSha) && !String.Equals(keelSha, hash, StringComparison.OrdinalIgnoreCase))
            return MnoDecision.Make(MnoDecision.KeepOut, "the file changed after Keel's scan (Keel read " + Short(keelSha) + ", MNO read " + Short(hash) + ")");
        bool claimed = MnoClaims().ContainsKey(hash);
        // The claims say native=*, so Keel asks on every game build: MNO
        // adapts and holds only on a build it reviewed (data/game-builds.json),
        // except where the fault is between mods on every build (AnyGameBuild).
        bool anyBuild = AdapterFor(hash)?.AnyGameBuild == true;
        if (claimed && !pass.BuildMatches && !anyBuild)
            return MnoDecision.Make(MnoDecision.Unchanged, "MNO reviewed its adapter for this image on " + String.Join(", ", ReviewedGameBuildVersions)
                + "; this game build is " + GameBuildName(pass.NativeSha256) + ", so it loads as published");
        if (IsMnoHold(hash))
            return MnoDecision.Make(MnoDecision.KeepOut, StartupHolds[hash] + ". Data retained; this feature awaits a verified author port");
        // Keel's scanner leaves these files out and never offers them, so this
        // answer is only for a direct call. MNO does not check which
        // AnchorChain.dll Keel binds: only the SETUP hash lock pins c92dd936.
        if (KeelNeverStarts(file)) return MnoDecision.Make(MnoDecision.Unchanged, "Keel uses this file itself and never starts it as a plugin");
        if (OwnFile(pass, source, hash)) return MnoDecision.Make(MnoDecision.Unchanged, "MNO Loader's own file");
        if (IsNativePeLibrary(source)) return MnoDecision.Make(MnoDecision.Unchanged, "a native library, not a .NET image");

        using var resolver = new DefaultAssemblyResolver();
        foreach (var directory in ResolverDirectories(source, pass.NativePath)) resolver.AddSearchDirectory(directory);
        ModuleDefinition read;
        try {
            read = ModuleDefinition.ReadModule(source, new ReaderParameters {
                InMemory = true, ReadingMode = ReadingMode.Deferred, AssemblyResolver = resolver });
        }
        catch (Exception e) when (e is BadImageFormatException || e is IOException || e is InvalidOperationException || e is ArgumentException) {
            return MnoDecision.Make(MnoDecision.KeepOut, "not a readable .NET image (" + e.GetType().Name + ")");
        }
        using var module = read;
        string name = module.Assembly.Name.Name;
        // The owner's ExtendedGuidance-off profile, as in the R16 loader.
        if (name == "ExtendedGuidance")
            return MnoDecision.Make(MnoDecision.Skip, "ExtendedGuidance is disabled by the SEST profile. Data files retained");
        if (name == "SensorView.ExtendedGuidance")
            return MnoDecision.Make(MnoDecision.Skip, "Sensor View's add-on for ExtendedGuidance, which the SEST profile disables. "
                + "Sensor View and its other add-ons load. Data retained");
        bool anchorChain = Types(module.Types).Any(t => HasAttribute(t, AcPluginAttribute));
        bool bepInEx = Types(module.Types).Any(t => HasAttribute(t, BepInPluginAttribute));
        // A companion of a pinned nested loader is started by that loader,
        // which loads it from its own folder; it is checked with the loader.
        string entry = CompanionEntry(source, name, hash);
        if (entry != null && (anchorChain || bepInEx))
            return MnoDecision.Make(MnoDecision.Skip, CompanionSkipReason(entry));
        string dependency = HeldDependency(module, source, pass.Native, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        if (dependency != null)
            return MnoDecision.Make(MnoDecision.KeepOut, "depends on " + dependency + ". Data retained");
        // A library (no plugin type) is left for the resolver, as in R16.
        if (!anchorChain && !bepInEx) return LibraryDecision(pass, module);
        var adapter = AdapterFor(hash);
        // Findings that do not stop this DLL: they go to Keel's report (Warn).
        var notes = new List<string>();
        if (KeelStartsBepInEntry(module)) {
            // Keel would start a BepInEx entry of this DLL: start only the
            // reviewed pins (the allow-list).
            // Keel starts BepInEx plugins itself, with its checks and crash
            // guard. R16's own runner allowed only reviewed pins; under Keel
            // an unreviewed one starts and the report says MNO has not seen it.
            var pin = MnoBepInFor(hash);
            string refusal = pin == null ? null : WorkshopBepInRefusal(module, source, pin);
            if (refusal != null) return MnoDecision.Make(MnoDecision.KeepOut, refusal + ". Data retained");
            if (pin == null) notes.Add("a BepInEx plugin MNO has not reviewed (SHA-256 " + Short(hash) + "); it runs under Keel's checks");
        }
        var bad = InvalidNativeFields(module, pass.Native);
        if (adapter != null) bad.RemoveAll(finding => adapter.AcceptedNativeFields.Contains(finding));
        // A companion of MNO's own nested loaders is adapted only as its
        // entry's load-first image (above it is Skipped when that entry is in
        // its folder); on its own it loads as published.
        bool adapt = IsAdaptedHash(hash) && !KeelCompanionOnly(hash);
        // An image MNO adapts must come out clean. Any other DLL is the
        // author's and Keel's call: MNO says what it found and lets it start.
        if (bad.Count != 0 && adapt && pass.BuildMatches)
            return MnoDecision.Make(MnoDecision.KeepOut, "native field layout: " + String.Join("; ", bad.Take(4)));
        if (bad.Count != 0) notes.Add("native field layout: " + String.Join("; ", bad.Take(4)));

        adapt = adapt && (pass.BuildMatches || anyBuild);
        string otherFolder = null;
        if (adapt && anyBuild) {
            // The other mod first, on every pass: a cached image may be older
            // than an update of it.
            string refusal = null;
            try {
                otherFolder = adapter.RequireOthers?.Invoke(source);
                if (otherFolder != null) resolver.AddSearchDirectory(otherFolder);
            }
            catch (Exception e) { refusal = e.Message; }
            if (refusal == null && !pass.BuildMatches && (bad.Count != 0 || UnresolvedNativeMembers(module, pass.Native).Count != 0))
                refusal = "it names game members this game build does not have";
            if (refusal != null) {
                adapt = false;
                notes.Add("MNO's adapter was not used (" + refusal + "); it loads as published");
            }
        }
        string audit = null, cached = null;
        if (adapt) {
            if (!keelClaimed)
                return WithNotes(MnoDecision.Make(MnoDecision.Unchanged, "MNO adapts this image, but Keel did not grant MNO's claim on it "
                    + "(another compat pack may claim it too); it loads as published"), notes);
            if (!TryReuseCache(pass, hash, out cached, out audit)) {
                try { audit = AdaptCapturedImage(module, pass.Native, hash); }
                catch (Exception e) {
                    return WithNotes(MnoDecision.Make(MnoDecision.Unchanged, "MNO's adapter did not apply (" + e.Message + "); it loads as published"), notes);
                }
                RetargetToCompat(module);
            }
        }
        // The image that would load, after any rewrite (a cached image passed
        // this check when it was written).
        if (cached == null) {
            var missing = UnresolvedNativeMembers(module, pass.Native);
            if (missing.Count != 0 && adapt)
                return MnoDecision.Make(MnoDecision.KeepOut, "MNO's adapted image still names " + missing.Count + " game member(s) this build does not have: "
                    + String.Join("; ", missing.Take(4)) + ". Data retained");
            // Keel warns about these too and starts the DLL; the part that
            // uses them fails alone (Pop-Out 2.1.0 and IsPipSource, Dec 2026).
            if (missing.Count != 0) {
                notes.Add("names " + missing.Count + " game member(s) this build does not have: " + String.Join("; ", missing.Take(4)));
                // Keel lets MNO change only the images MNO Loader names by
                // hash, so a new Dynamic Campaign Mod version loads as its
                // author ships it. Say what the player will see.
                if (name == CampaignAssembly && !adapt) notes.Add(NewCampaignNote);
            }
        }
        var companions = new List<CompanionImage>();
        try {
            if (NestedLoaderCompanions.TryGetValue(hash, out var listed)) {
                string refusal = CheckCompanions(pass, source, listed, companions);
                if (refusal != null) return MnoDecision.Make(MnoDecision.KeepOut, "companion " + refusal + ". Data retained");
            }
            // MNO's own nested loaders (KeelReview.Clm.cs) are fixed only
            // together with the companion MNO reviewed. If the author changed
            // it, or MNO's check of it does not pass, the entry and its
            // companions load as published (the author may have fixed them).
            if (adapt && KeelNestedLoaderCompanions.TryGetValue(hash, out var own)) {
                string refusal = CheckCompanions(pass, source, own, companions);
                if (refusal != null)
                    return WithNotes(MnoDecision.Make(MnoDecision.Unchanged, "MNO fixes this mod only together with the companion it reviewed, and companion "
                        + refusal + "; it loads as published"), notes);
            }
            // One assembly name loads once, from its first copy in the order
            // Keel offers them, and never beside a copy already loaded.
            string duplicate = null;
            if (!pass.Gate.Admit(source, source, message => duplicate = message))
                return DuplicateDecision(duplicate, betweenItems: true);
            string elsewhere = DuplicateGate.LoadedElsewhere(source, source, pass.LoadedNames);
            if (elsewhere != null) return DuplicateDecision(elsewhere, betweenItems: false);

            MnoDecision decision;
            if (adapt) {
                string path = cached ?? WriteCache(pass, module, source, hash, audit, hash == Topography181Hash, otherFolder);
                decision = new MnoDecision { Decision = MnoDecision.Use, Path = path, Audit = audit };
            }
            else decision = MnoDecision.Make(MnoDecision.Unchanged, null);
            WithNotes(decision, notes);
            foreach (var companion in companions)
                decision.LoadFirst.Add(companion.Cached ?? WriteCache(pass, companion.Module, companion.Source, companion.Hash, companion.Audit, false));
            return decision;
        }
        finally {
            foreach (var companion in companions) { companion.Module?.Dispose(); companion.Resolver?.Dispose(); }
        }
    }

    private const string CampaignAssembly = "DynamicCampaignMod";
    internal const string NewCampaignNote = "this Dynamic Campaign Mod version is newer than this MNO Loader, which prepares it for this game build: "
        + "until MNO Loader is updated, task groups may be missing from its campaign map. The default game version is not affected";

    private static MnoDecision WithNotes(MnoDecision decision, List<string> notes)
    {
        foreach (string note in notes) decision.Warn.Add("MNO: " + note);
        return decision;
    }

    private const string AcPluginAttribute = "AnchorChain.ACPlugin", BepInPluginAttribute = "BepInEx.BepInPlugin";

    private static bool HasAttribute(TypeDefinition type, string name) => type.CustomAttributes.Any(a => a.AttributeType.FullName == name);

    // True when Keel would start a BepInEx entry from this DLL. This follows
    // the behaviour Keel documents and that its scan shows, written here for
    // MNO (no Keel code):
    // - a non-abstract class with [BepInPlugin] that derives from
    //   BaseUnityPlugin is a BepInEx entry, even when it also carries
    //   [ACPlugin];
    // - any other non-abstract class with [ACPlugin] that implements
    //   IAnchorChainMod is an Anchor Chain entry, and Keel starts it only
    //   when it is public (exported), as the R16 loop did;
    // - Keel drops a DLL's BepInEx entries only when the DLL has such an
    //   exported Anchor Chain entry.
    // So the allow-list must run unless an exported Anchor Chain entry
    // exists. Where the two tests could differ, this one leans towards
    // applying the allow-list: the base class walk follows other assemblies
    // too, and an interface counts only when this module declares it.
    private static bool KeelStartsBepInEntry(ModuleDefinition module)
    {
        var classes = Types(module.Types).Where(t => t.IsClass && !t.IsAbstract).ToList();
        var bepInEx = classes.Where(t => HasAttribute(t, BepInPluginAttribute) && DerivesFrom(t, "BepInEx.BaseUnityPlugin")).ToList();
        if (bepInEx.Count == 0) return false;
        bool exportedAnchorChain = classes.Any(t => !bepInEx.Contains(t) && HasAttribute(t, AcPluginAttribute)
            && DeclaresInterfaceHere(t, "AnchorChain.IAnchorChainMod") && IsExportedType(t));
        return !exportedAnchorChain;
    }

    private static bool DerivesFrom(TypeDefinition type, string baseName)
    {
        TypeReference current = type.BaseType;
        for (int depth = 0; current != null && depth < 32; depth++) {
            if (current.FullName == baseName) return true;
            TypeDefinition next;
            try { next = current.Resolve(); }
            catch (AssemblyResolutionException) { return false; }
            current = next?.BaseType;
        }
        return false;
    }

    // The interface on the class or on a base class defined in the same
    // module. A base from another assembly is not looked into.
    private static bool DeclaresInterfaceHere(TypeDefinition type, string interfaceName)
    {
        for (var current = type; current != null; ) {
            if (current.Interfaces.Any(i => i.InterfaceType.FullName == interfaceName)) return true;
            var baseType = current.BaseType;
            if (baseType == null) return false;
            TypeDefinition next;
            try { next = baseType.Resolve(); }
            catch (AssemblyResolutionException) { return false; }
            if (next == null || next.Module != type.Module) return false;
            current = next;
        }
        return false;
    }

    // What reflection's GetExportedTypes lists: public, and nested only
    // inside public types.
    private static bool IsExportedType(TypeDefinition type) =>
        type.DeclaringType == null ? type.IsPublic : type.IsNestedPublic && IsExportedType(type.DeclaringType);

    // Keel files KeepOut under NOT STARTED and Skip under SKIPPED. A plugin
    // whose code runs anyway is not a stop, so it is Skip, the category Keel
    // itself uses for "Another copy runs":
    //  - a companion of a pinned nested loader: the entry loads it from its
    //    own folder, checked by MNO with the entry when MNO adapts the entry
    //    (19 Dec 2026, Keel-log:
    //    "[UAV Workshop] Started ..." for all five). Keel would otherwise
    //    start it a second time. If the entry is held, the entry's own row
    //    says NOT STARTED and why, so nothing is hidden.
    //  - a later copy of an assembly name that already loads: bundled
    //    libraries such as R.A.T.S. Rigging come in every item that uses
    //    them, and the copy that loads serves all of them. The R16 gate's
    //    advice to untick one item is dropped: it would remove that item's
    //    units and data.
    // An unreadable name stays KeepOut: that copy is the problem.
    internal static string CompanionSkipReason(string entry) =>
        "runs through " + entry + ", which loads it from this folder itself; Keel does not start it a second time. "
        + "If it did not run, " + entry + "'s own line says why";

    private const string DuplicatePrefix = "SKIPPED duplicate before CLR load: ";
    private static readonly string[] UntickAdvice = { "; untick one of the two items.", ". Untick one of the two items." };

    internal static MnoDecision DuplicateDecision(string message, bool betweenItems)
    {
        if (message == null || !message.StartsWith(DuplicatePrefix, StringComparison.Ordinal))
            return MnoDecision.Make(MnoDecision.KeepOut, WithoutLogPrefix(message));
        string reason = message.Substring(DuplicatePrefix.Length);
        foreach (string advice in UntickAdvice)
            if (reason.EndsWith(advice, StringComparison.Ordinal)) { reason = reason.Substring(0, reason.Length - advice.Length); break; }
        reason = "another copy runs: " + reason.TrimEnd('.');
        if (betweenItems) reason += ". Keep both items ticked: the copy that loads serves both";
        return MnoDecision.Make(MnoDecision.Skip, reason);
    }

    private static string Short(string hash) => String.IsNullOrEmpty(hash) ? "(none)" : hash.Length > 8 ? hash.Substring(0, 8) : hash;

    private static string WithoutLogPrefix(string message)
    {
        if (message == null) return "kept out by the duplicate gate";
        foreach (string prefix in new[] { "SKIPPED duplicate before CLR load: ", "SKIPPED before CLR load: " })
            if (message.StartsWith(prefix, StringComparison.Ordinal)) return message.Substring(prefix.Length).TrimEnd('.');
        return message.TrimEnd('.');
    }

    // The same search folders the R16 loader gives Cecil.
    private static IEnumerable<string> ResolverDirectories(string source, string nativePath)
    {
        foreach (var directory in new[] { Path.GetDirectoryName(source), Path.GetDirectoryName(nativePath),
            Path.GetDirectoryName(typeof(HarmonyLib.Harmony).Assembly.Location),
            Path.GetDirectoryName(typeof(BetaAssemblyPolicy).Assembly.Location) })
            if (!String.IsNullOrEmpty(directory)) yield return directory;
    }

    // MNO Loader's own two files in its own folder, at the hashes this build made.
    private static bool OwnFile(MnoPass pass, string source, string hash)
    {
        if (!String.Equals(Path.GetDirectoryName(source), pass.PreparerFolder, StringComparison.OrdinalIgnoreCase)) return false;
        return hash == pass.PreparerSha256 || hash == pass.CompatSha256;
    }

    // Libraries stay Unchanged so the resolver keeps them; the checks still
    // run and their findings become warnings. A dependant in the same folder
    // is held through HeldDependency when it is offered.
    private static MnoDecision LibraryDecision(MnoPass pass, ModuleDefinition module)
    {
        var decision = MnoDecision.Make(MnoDecision.Unchanged, null);
        var bad = InvalidNativeFields(module, pass.Native);
        if (bad.Count != 0) decision.Warn.Add("library native field layout: " + String.Join("; ", bad.Take(4)));
        var missing = UnresolvedNativeMembers(module, pass.Native);
        if (missing.Count != 0)
            decision.Warn.Add("library names " + missing.Count + " game member(s) this build does not have: " + String.Join("; ", missing.Take(4)));
        return decision;
    }

    // The entry file that starts this companion, when it sits in the same
    // folder. A companion of MNO's own nested loaders counts only as the
    // image MNO reviewed with its entry.
    private static string CompanionEntry(string source, string name, string hash)
    {
        string folder = Path.GetDirectoryName(source);
        var own = KeelNestedLoaderCompanions.Select(pair => new KeyValuePair<string, (string Name, string Hash)[]>(pair.Key,
            pair.Value.Where(c => c.Hash == hash).ToArray()));
        foreach (var pair in NestedLoaderCompanions.Concat(own)) {
            if (!pair.Value.Any(c => c.Name == name)) continue;
            foreach (string candidate in Directory.GetFiles(folder, "*.dll").OrderBy(p => p, StringComparer.Ordinal)) {
                try { if (Hash(candidate) == pair.Key) return Path.GetFileName(candidate); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        return null;
    }

    private sealed class CompanionImage
    {
        internal ModuleDefinition Module;
        internal DefaultAssemblyResolver Resolver;
        internal string Source, Hash, Audit, Cached;
    }

    // As R16's PrepareCompanions, in memory: every companion is checked by
    // hash and by the same rules as any image. Adapted ones are written to
    // the cache only after the entry passes the duplicate gate. Null when all
    // pass, else "<name> <reason>".
    private static string CheckCompanions(MnoPass pass, string source, (string Name, string Hash)[] companions, List<CompanionImage> adapted)
    {
        string folder = Path.GetDirectoryName(source);
        foreach (var (name, pin) in companions) {
            string path = Path.Combine(folder, name + ".dll");
            if (!File.Exists(path)) return name + " is missing";
            string hash = Hash(path);
            if (hash != pin) return name + " (" + Short(hash) + ") is not the reviewed image " + Short(pin);
            if (StartupHolds.TryGetValue(hash, out var held)) return name + " is held (" + held + ")";
            if (IsNativePeLibrary(path)) return name + " is not a managed image";
            var resolver = new DefaultAssemblyResolver();
            foreach (var directory in ResolverDirectories(path, pass.NativePath)) resolver.AddSearchDirectory(directory);
            var module = ModuleDefinition.ReadModule(path, new ReaderParameters {
                InMemory = true, ReadingMode = ReadingMode.Deferred, AssemblyResolver = resolver });
            bool keep = false;
            try {
                if (module.Assembly.Name.Name != name) return name + " has assembly name " + module.Assembly.Name.Name;
                var adapter = AdapterFor(hash);
                var bad = InvalidNativeFields(module, pass.Native);
                if (adapter != null) bad.RemoveAll(finding => adapter.AcceptedNativeFields.Contains(finding));
                if (bad.Count != 0) return name + ": " + String.Join("; ", bad.Take(4));
                string audit = null, cached = null;
                if (IsAdaptedHash(hash) && !TryReuseCache(pass, hash, out cached, out audit)) {
                    try { audit = AdaptCapturedImage(module, pass.Native, hash); }
                    catch (Exception e) { return name + " adapter refused: " + e.Message; }
                    RetargetToCompat(module);
                }
                if (cached == null) {
                    var missing = UnresolvedNativeMembers(module, pass.Native);
                    if (missing.Count != 0)
                        return name + " names " + missing.Count + " game member(s) this build does not have: " + String.Join("; ", missing.Take(4));
                }
                if (audit != null) {
                    adapted.Add(new CompanionImage { Module = cached == null ? module : null, Resolver = cached == null ? resolver : null,
                        Source = path, Hash = hash, Audit = audit, Cached = cached });
                    keep = cached == null;
                }
            }
            finally {
                if (!keep) { module.Dispose(); resolver.Dispose(); }
            }
        }
        return null;
    }

    // The linked adapters import OriginalLocation from this assembly's own
    // BetaAssemblyPolicy (AssemblyAdapters.cs, the locations rule). Under
    // Keel that call belongs to MNO Compat, so it is pointed at
    // MNO.Compat.Paths.OriginalLocation, which has the same signature. The
    // audit counts are untouched. Any other reference to MNO.Preparer is a
    // build error and refuses the image.
    private static void RetargetToCompat(ModuleDefinition module)
    {
        string self = typeof(BetaAssemblyPolicy).Assembly.GetName().Name;
        MethodReference paths = null;
        foreach (var type in Types(module.Types)) foreach (var method in type.Methods) {
            if (!method.HasBody) continue;
            foreach (var instruction in method.Body.Instructions) {
                if (instruction.Operand is not MemberReference member || ScopeName(member) != self) continue;
                if (member is MethodReference call && call.Name == nameof(OriginalLocation) && call.DeclaringType.FullName == typeof(BetaAssemblyPolicy).FullName)
                    instruction.Operand = paths ??= module.ImportReference(typeof(global::MNO.Compat.Paths).GetMethod(nameof(global::MNO.Compat.Paths.OriginalLocation)));
                else
                    throw new InvalidOperationException("adapted image names MNO Loader's own " + member.FullName);
            }
        }
        foreach (var reference in module.AssemblyReferences.Where(r => r.Name == self).ToList()) module.AssemblyReferences.Remove(reference);
    }

    private static string ScopeName(MemberReference member)
    {
        TypeReference type = member as TypeReference ?? member.DeclaringType;
        while (type is TypeSpecification specification) type = specification.ElementType;
        while (type?.DeclaringType != null) type = type.DeclaringType;
        return (type?.Scope as AssemblyNameReference)?.Name;
    }

    // Keel accepts a prepared image only when its references are a subset of
    // the original's, the game's Managed folder, BepInEx core and the
    // preparer folder. The same check runs here, plus: the image must not
    // name an Anchor Chain type the original did not name (the R16 fork kept
    // its bridges in its own AnchorChain assembly; under Keel AnchorChain.dll
    // is Anchor Chain's own, which has none of them).
    private static void CheckReferences(MnoPass pass, ModuleDefinition original, ModuleDefinition written)
    {
        string self = typeof(BetaAssemblyPolicy).Assembly.GetName().Name;
        var originalNames = new HashSet<string>(original.AssemblyReferences.Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
        foreach (var reference in written.AssemblyReferences) {
            if (reference.Name == self) throw new InvalidDataException("adapted image references MNO Loader's preparer");
            if (originalNames.Contains(reference.Name) || pass.AllowedReferences.Contains(reference.Name)) continue;
            throw new InvalidDataException("adapted image adds a reference to " + reference.Name);
        }
        var originalAnchor = new HashSet<string>(original.GetTypeReferences().Where(t => ScopeName(t) == "AnchorChain").Select(t => t.FullName), StringComparer.Ordinal);
        foreach (var type in written.GetTypeReferences().Where(t => ScopeName(t) == "AnchorChain"))
            if (!originalAnchor.Contains(type.FullName)) throw new InvalidDataException("adapted image names Anchor Chain type " + type.FullName + " that the original does not");
    }
}
