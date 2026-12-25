using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AnchorChain;
using Mono.Cecil;

namespace Sest.RuntimeFixes;

// Whether a GCO feature may run on a Dynamic Campaign Mod image that is not on
// data/dcm-images.json, which is every new version until MNO has reviewed it.
//
// Until 1.2.6 the answer was always no, so each author update switched all GCO
// features off until an MNO update followed (1.0.7, 24 Dec 2026). Most updates
// leave the code a feature relies on alone. Now each feature is asked on its
// own: the methods data/dcm-contracts.json names for it must have the same code
// as in one image it was reviewed on. A feature that fails stays off with one
// log line; the others run. The members a feature binds are still checked by
// the feature itself, by type and signature, whatever the answer here.
//
// A reviewed image is not asked: DcmImages decides, with its withheld list.
// [Runtime] DcmNewVersions=0 brings back the old rule.
internal static class DcmFit
{
    internal static bool Enabled = true;

    private static readonly object gate = new object();
    private static readonly Dictionary<string, string> answers = new Dictionary<string, string>(StringComparer.Ordinal);

    // Null when the feature may run on this image, else why not.
    internal static string Refusal(string path, string sha, string feature)
    {
        if (DcmImages.IsReviewed(sha) || !Enabled) return DcmImages.Refusal(sha, feature);
        lock (gate)
        {
            string key = sha + "|" + feature;
            if (answers.TryGetValue(key, out string known)) return known;
            string why = Check(path, sha, feature);
            return answers[key] = why;
        }
    }

    private static string Check(string path, string sha, string feature)
    {
        string detail;
        try
        {
            var rows = DcmContracts.Rows(feature);
            if (rows == null) detail = "nothing is recorded about what it needs";
            else
            {
                string[] methods = DcmContracts.Methods(feature);
                var now = Read(path, sha, methods);
                // One reviewed image must match as a whole: two halves from two
                // versions were never reviewed together. Newest first.
                string closest = null;
                int fewest = int.MaxValue;
                foreach (var row in rows.Reverse())
                {
                    var off = methods.Where((m, i) => now[i] == null || now[i] != row.Prints[i]).ToList();
                    if (off.Count == 0)
                    {
                        Api.Log(feature + ": Dynamic Campaign Mod " + DcmImages.Name(sha) + " is newer than this MNO; "
                            + (methods.Length == 0 ? "the feature checks what it uses itself" : "the code it relies on is the same as in " + row.Version) + ", so it may run");
                        return null;
                    }
                    if (off.Count < fewest)
                    {
                        fewest = off.Count;
                        closest = string.Join(", ", off.Select(m => Short(m) + (now[Array.IndexOf(methods, m)] == null ? " is gone" : " changed")));
                    }
                }
                detail = closest == null ? "it was not reviewed on any version" : closest;
            }
        }
        catch (Exception ex) { detail = "it could not be read (" + ex.GetType().Name + ": " + ex.Message + ")"; }
        return feature + " requires a reviewed Dynamic Campaign Mod image (" + DcmImages.Listed() + "); this one is " + DcmImages.Name(sha)
            + " and does not fit it: " + detail + ". Dynamic Campaign Mod's own behaviour is kept for this feature";
    }

    private static string Short(string method) => method.Substring(method.LastIndexOf('.', method.IndexOf("::", StringComparison.Ordinal)) + 1).Replace("::", ".");

    // The image is opened once for all features and let go when the last one
    // has asked: every method of every feature is read in that one pass.
    private static readonly Dictionary<string, Dictionary<string, string>> prints = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

    private static string[] Read(string path, string sha, string[] methods)
    {
        if (methods.Length == 0) return new string[0];
        if (!prints.TryGetValue(sha, out var all))
        {
            var clock = Stopwatch.StartNew();
            all = Prints(path);
            prints[sha] = all;
            Api.Log("Dynamic Campaign Mod " + DcmImages.Name(sha) + " is not one of the versions this MNO was reviewed on (" + DcmImages.Listed()
                + "); each GCO feature is checked against it on its own (" + all.Count + " methods read in " + clock.ElapsedMilliseconds + " ms)");
        }
        return methods.Select(m => all.TryGetValue(m, out string print) ? print : null).ToArray();
    }

    // Method -> fingerprint, for every method any feature names; a method the
    // image does not have is left out. Also what tools/dcm_contracts.py records.
    internal static Dictionary<string, string> Prints(string path)
    {
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        using (var module = ModuleDefinition.ReadModule(path, new ReaderParameters { ReadingMode = ReadingMode.Deferred, InMemory = true }))
            foreach (string method in DcmContracts.Features.SelectMany(DcmContracts.Methods).Distinct(StringComparer.Ordinal))
                if (DcmFingerprint.Of(module, method) is string print) found[method] = print;
        return found;
    }
}
