// The source hashes MNO Loader claims from Keel, built from the same tables
// the checks use (adapters, holds, pins, nested loaders), so the two cannot
// drift. build.sh runs this table once and writes one
// [assembly: AssemblyMetadata("Keel.Claim", ...)] line per hash
// (generated/Claims.g.cs); the tests compare those lines with this table and
// with the R16 fork's own tables.
//
// Every claim is "<source SHA-256>|native=<ea653e49... in full>|fallback=hold".
// Adapters use fallback=hold too: the R16 loader never loads an adapted
// image unadapted (a changed audit or another game build refuses it), and
// the unadapted image names members 0.9.3-261123 does not have.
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
        foreach (var entry in NestedLoaderCompanions) {
            Add(entry.Key, "nested loader entry");
            foreach (var companion in entry.Value.Where(c => IsAdaptedHash(c.Hash))) Add(companion.Hash, "adapted companion " + companion.Name);
        }
        return mnoClaims = claims;
    }

    internal static string[] MnoClaimLines() =>
        MnoClaims().Keys.Select(hash => hash + "|native=" + MnoNativeBuild + "|fallback=hold").ToArray();
}
