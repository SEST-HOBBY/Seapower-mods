// MNO Loader: MNO's compat pack for Keel 0.9.0 and later.
//
// Keel finds this type through the assembly metadata Keel.CompatPack and calls
// it by reflection, with BCL types only: MNO has no compile-time reference to
// SeaPowerKeel.dll. See README.md for the whole contract.
//
//   void BeginPass(IReadOnlyDictionary<string, object> pass)
//   IReadOnlyDictionary<string, object> Prepare(IReadOnlyDictionary<string, object> dll)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AnchorChain;
using Mono.Cecil;

namespace MNO.Loader;

public sealed class Preparer
{
    public const string TypeName = "MNO.Loader.Preparer";
    public const string Id = "io.github.sest-hobby.mno-loader";
    public const int ContractVersion = 1;

    private readonly object gate = new();
    private MnoPass pass;
    private PassTiming timing;
    private WorkerRoom room;

    public Preparer() { }

    // Diagnostics for logs and tests; not part of Keel's contract.
    public int CacheWrites { get { lock (gate) return pass?.CacheWrites ?? 0; } }
    public int CacheReuses { get { lock (gate) return pass?.CacheReuses ?? 0; } }
    public bool BuildMatches { get { lock (gate) return pass?.BuildMatches ?? false; } }

    // The Keel.Claim lines this build carries, computed from the tables
    // (build.sh writes them into the assembly metadata from this method).
    public static string[] ClaimLines() => BetaAssemblyPolicy.MnoClaimLines();

    // "<hash> <what it is>" for each claim, for the generated file's comments.
    // One per claim line, in the same order.
    public static string[] ClaimRoles() => BetaAssemblyPolicy.MnoClaims().Select(c => c.Key + " " + c.Value).ToArray();

    // Runs on Keel's main thread before any Prepare call of the pass. Throws
    // when the pass cannot be checked; Keel then runs the pass without MNO
    // (MNO Loader is not FailClosed): every claim falls back to the original.
    public void BeginPass(IReadOnlyDictionary<string, object> info)
    {
        if (info == null) throw new ArgumentNullException(nameof(info));
        var clock = Stopwatch.StartNew();
        lock (gate) {
            object version = Get(info, "ContractVersion");
            if (version != null && Convert.ToInt32(version, System.Globalization.CultureInfo.InvariantCulture) != ContractVersion)
                throw new NotSupportedException("MNO Loader supports Keel compat pack contract " + ContractVersion + ", not " + version);
            string managed = Text(info, "GameManagedPath") ?? throw new ArgumentException("GameManagedPath is missing");
            string cacheRoot = Text(info, "CacheRoot") ?? throw new ArgumentException("CacheRoot is missing");
            string nativePath = Path.GetFullPath(Path.Combine(managed, "Seapower-Scripts.dll"));
            if (!File.Exists(nativePath)) throw new FileNotFoundException("The game's Seapower-Scripts.dll is missing", nativePath);
            string fileSha = BetaAssemblyPolicy.Hash(nativePath);
            string keelSha = (Text(info, "NativeModuleSha256") ?? fileSha).Trim().ToLowerInvariant();

            // MNO Compat must be the copy beside this preparer, at the hash
            // this build made: adapted images call it by name.
            var compat = typeof(BetaCompatibilityCalls).Assembly;
            if (compat.GetName().Name != "MNO.Compat") throw new InvalidOperationException("The bridge assembly is " + compat.GetName().Name + ", not MNO.Compat");
            string compatSha = BetaAssemblyPolicy.Hash(compat.Location);
            if (compatSha != BuildPins.CompatSha256)
                throw new InvalidOperationException("MNO.Compat at " + compat.Location + " (" + compatSha.Substring(0, 8)
                    + ") is not the copy this MNO Loader was built with (" + BuildPins.CompatSha256.Substring(0, 8) + ")");
            _ = typeof(MNO.Compat.Paths).TypeHandle;
            string self = typeof(Preparer).Assembly.Location;

            Directory.CreateDirectory(cacheRoot);
            var next = new MnoPass {
                ManagedPath = Path.GetFullPath(managed), NativePath = nativePath, NativeSha256 = keelSha, NativeFileSha256 = fileSha,
                CacheRoot = Path.GetFullPath(cacheRoot), PreparerSha256 = BetaAssemblyPolicy.Hash(self), CompatSha256 = compatSha,
                PreparerFolder = Path.GetDirectoryName(Path.GetFullPath(self)),
                BuildMatches = keelSha == fileSha && BetaAssemblyPolicy.IsReviewedGameBuild(fileSha),
                Native = NativeModule(nativePath, fileSha),
                Gate = new BetaAssemblyPolicy.DuplicateGate(),
            };
            next.LoadedNames.AddRange(Strings(Get(info, "LoadedAssemblyNames")));
            foreach (string folder in new[] { next.ManagedPath, Path.GetDirectoryName(typeof(ModuleDefinition).Assembly.Location),
                Path.GetDirectoryName(typeof(HarmonyLib.Harmony).Assembly.Location) }) {
                if (String.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                foreach (string dll in Directory.GetFiles(folder, "*.dll")) next.AllowedReferences.Add(Path.GetFileNameWithoutExtension(dll));
            }
            next.AllowedReferences.Add("MNO.Compat");
            // Touch the claim table here, on the main thread.
            _ = BetaAssemblyPolicy.MnoClaims();
            pass = next;
            room?.Restore();
            room = WorkerRoom.Make((Get(info, "Dlls") as ICollection)?.Count ?? 0, Say);
            timing = PassTiming.Begin(next.CacheRoot, clock.ElapsedMilliseconds, next.NativeFileSha256);
        }
    }

    // May run on a Keel worker thread; calls are serialised.
    public IReadOnlyDictionary<string, object> Prepare(IReadOnlyDictionary<string, object> dll)
    {
        if (dll == null) throw new ArgumentNullException(nameof(dll));
        lock (gate) {
            if (pass == null) throw new InvalidOperationException("Prepare was called before BeginPass");
            string path = Text(dll, "OriginalPath") ?? throw new ArgumentException("OriginalPath is missing");
            long gap = room?.Entered() ?? 0, at = room?.Now ?? 0;
            var clock = Stopwatch.StartNew();
            MnoDecision decision;
            try {
                decision = BetaAssemblyPolicy.MnoPrepare(pass, path, Flag(dll, "Claimed"), Text(dll, "Sha256OfOriginal"));
            }
            catch (Exception e) {
                // MNO Loader fails closed for one DLL, as R16 skipped it.
                decision = MnoDecision.Make(MnoDecision.KeepOut, "MNO Loader could not check this DLL (" + e.GetType().Name + ": " + e.Message + ")");
            }
            timing?.Prepared(clock.ElapsedMilliseconds, decision.Decision, path, at, gap);
            room?.Answered();
            return new Dictionary<string, object>(StringComparer.Ordinal) {
                ["Decision"] = decision.Decision,
                ["Path"] = decision.Decision == MnoDecision.Use ? decision.Path : null,
                ["Audit"] = decision.Decision == MnoDecision.Use ? decision.Audit : null,
                ["Reason"] = decision.Reason,
                ["LoadFirst"] = decision.LoadFirst.ToArray(),
                ["Warn"] = decision.Warn.ToArray(),
            };
        }
    }

    private static readonly Dictionary<string, (string Sha, ModuleDefinition Module)> natives = new(StringComparer.OrdinalIgnoreCase);

    // The installed game image, whatever its build: the checks on unclaimed
    // DLLs run against the build that is really there.
    private static ModuleDefinition NativeModule(string path, string sha)
    {
        lock (natives) {
            if (natives.TryGetValue(path, out var cached) && cached.Sha == sha) return cached.Module;
            var module = ModuleDefinition.ReadModule(path, new ReaderParameters { InMemory = true });
            natives[path] = (sha, module);
            return module;
        }
    }

    // One line in the game's log, from any thread.
    private static readonly Lazy<BepInEx.Logging.ManualLogSource> log = new(() => BepInEx.Logging.Logger.CreateLogSource("MNO Loader"));
    private static void Say(string line)
    {
        try { log.Value.LogInfo("Pass: " + line); }
        catch (Exception) { }
    }

    private static object Get(IReadOnlyDictionary<string, object> map, string key) => map.TryGetValue(key, out object value) ? value : null;

    private static string Text(IReadOnlyDictionary<string, object> map, string key)
    {
        string value = Get(map, key)?.ToString();
        return String.IsNullOrEmpty(value) ? null : value;
    }

    private static bool Flag(IReadOnlyDictionary<string, object> map, string key) => Get(map, key) switch {
        bool b => b,
        string s => String.Equals(s, "true", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    private static IEnumerable<string> Strings(object value)
    {
        if (value is string single) return new[] { single };
        if (value is IEnumerable list) return list.Cast<object>().Where(o => o != null).Select(o => o.ToString()).ToArray();
        return Array.Empty<string>();
    }
}
