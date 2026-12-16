// The source hashes MNO Loader claims from Keel, built from the same tables
// the checks use (adapters, holds, pins, nested loaders), so the two cannot
// drift. build.sh runs this table once and writes one
// [assembly: AssemblyMetadata("Keel.Claim", ...)] line per hash
// (generated/Claims.g.cs); the tests compare those lines with this table and
// with the R16 fork's own tables.
//
// One claim per source hash: "<source SHA-256>|native=*|fallback=original".
// Keel keeps one claim per DLL and compat pack (its for-mod-authors.md: "one
// Keel.Claim per DLL"), so the game build is not part of the claim: native=*
// has Keel ask MNO on every build, and MNO adapts only on a build listed in
// data/game-builds.json (Preparer BuildMatches). On any other build MNO
// answers Unchanged and the author's DLL loads as published, under Keel's own
// checks and crash guard. The author may have fixed it; if not, that one mod
// fails and the rest play. (R16 held them; that made every game update a stop.)
using System;
using System.Collections.Generic;
using System.Linq;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    private static SortedDictionary<string, string> mnoClaims;

    // Claimed source hash -> what it is (for the generated file's comments).
    internal static SortedDictionary<string, string> MnoClaims()
    {
        if (mnoClaims != null) return mnoClaims;
        var claims = new SortedDictionary<string, string>(StringComparer.Ordinal);
        void Add(string hash, string role)
        {
            if (hash == null || hash.Length != 64 || hash.Any(c => !(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')))
                throw new InvalidOperationException("Not a full lowercase SHA-256: " + hash + " (" + role + ")");
            claims[hash] = claims.TryGetValue(hash, out string existing) ? existing + "; " + role : role;
        }
        foreach (var adapter in Adapters) foreach (string hash in adapter.Hashes) Add(hash, "adapter " + adapter.Name);
        Add(IdentifyHash, "adapter Identify (AdaptCapturedImage)");
        Add(StrikeHash, "adapter Coordinated Strike (AdaptCapturedImage)");
        foreach (var hold in StartupHolds.Where(h => IsMnoHold(h.Key))) Add(hold.Key, "hold: " + hold.Value);
        foreach (var pin in WorkshopBepInPlugins) Add(pin.Key, "BepInEx pin " + pin.Value.Name + " " + pin.Value.Version);
        foreach (var pin in KeelReviewedBepInPlugins) Add(pin.Key, "BepInEx pin (Keel review) " + pin.Value.Name + " " + pin.Value.Version);
        foreach (var entry in NestedLoaderCompanions) {
            Add(entry.Key, "nested loader entry");
            foreach (var companion in entry.Value.Where(c => IsAdaptedHash(c.Hash))) Add(companion.Hash, "adapted companion " + companion.Name);
        }
        return mnoClaims = claims;
    }

    internal static string[] MnoClaimLines() =>
        MnoClaims().Keys.Select(hash => hash + "|native=*|fallback=original").ToArray();
}
