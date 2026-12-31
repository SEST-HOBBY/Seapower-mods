using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mono.Cecil;

namespace Sest.RuntimeFixes;

// Whether a SEST feature may run on an image of another author's mod that is
// not on data/author-images.json, which is every new version of that mod until
// MNO has reviewed it.
//
// Until 1.2.21 the answer was always no: each update of Pop-Out Windows, Group
// Manager, Contact Log and the others switched MNO's add-ons to it off until an
// MNO update followed. Most updates leave the code an add-on touches alone.
// Now each feature is asked on its own, as DcmFit does for Dynamic Campaign
// Mod: every method data/author-contracts.json names for it must have the same
// code as in one image it was reviewed on. A feature that fails stays off with
// one log line and the author's mod runs as published; the others run. The
// members a feature binds are still checked by the feature itself, by type and
// signature, whatever the answer here.
//
// A reviewed image is not read at all. [Runtime] AuthorNewVersions=0 brings
// back the old rule. SEST UI Follow-up and SEST Identify Data Paths ask through
// FitsFile by reflection; without this class they keep the old rule.
internal static class AuthorFit
{
    internal static bool Enabled = true;

    private static readonly object gate = new object();
    private static readonly Dictionary<string, string> answers = new Dictionary<string, string>(StringComparer.Ordinal);
    private static readonly Dictionary<string, Dictionary<string, string>> prints = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

    internal static bool Reviewed(string assembly, string sha)
    {
        foreach (string[] row in AuthorImages.Every)
            if (row[0] == assembly) return Array.IndexOf(row, sha, 1) >= 1;
        return false;
    }

    // The loaded assembly's Workshop file, as the hash lists always read it.
    internal static bool Fits(Assembly loaded, string assembly, string feature)
    {
        string path = AnchorChain.BetaAssemblyPolicy.OriginalLocation(loaded);
        return Refusal(assembly, feature, path, Api.FileSha256Hex(path)) == null;
    }

    internal static bool FitsFile(string assembly, string feature, string path, string sha) => Refusal(assembly, feature, path, sha) == null;

    // Null when the feature may run on this image, else why not.
    internal static string Refusal(string assembly, string feature, string path, string sha)
    {
        if (Reviewed(assembly, sha)) return null;
        string key = assembly + "|" + feature;
        lock (gate)
        {
            string asked = sha + "|" + key;
            if (answers.TryGetValue(asked, out string known)) return known;
            string why = Check(assembly, feature, key, path, sha);
            if (why != null) Api.Log(why);
            return answers[asked] = why;
        }
    }

    private static string Check(string assembly, string feature, string key, string path, string sha)
    {
        string mod = AuthorContracts.Name(assembly), image = string.IsNullOrEmpty(sha) ? "unreadable" : sha.Substring(0, Math.Min(8, sha.Length));
        string detail;
        if (!Enabled) detail = "new versions are switched off (AuthorNewVersions=0)";
        else try
        {
            string[] methods = AuthorContracts.Methods(key);
            var rows = AuthorContracts.Rows(key);
            if (methods == null) detail = "nothing is recorded about what it needs";
            else if (methods.Length == 0)
            {
                Api.Log(feature + ": " + mod + " " + image + " is newer than this MNO; the feature checks what it uses itself, so it may run");
                return null;
            }
            else
            {
                var all = Read(assembly, path, sha);
                // One reviewed image must match as a whole. Newest first.
                string closest = null;
                int fewest = int.MaxValue;
                foreach (var row in rows.Reverse())
                {
                    var off = methods.Where((m, i) => !all.TryGetValue(m, out string now) || now != row.Prints[i]).ToList();
                    if (off.Count == 0)
                    {
                        Api.Log(feature + ": " + mod + " " + image + " is newer than this MNO; the code it relies on is the same as in " + row.Version + ", so it may run");
                        return null;
                    }
                    if (off.Count < fewest)
                    {
                        fewest = off.Count;
                        closest = string.Join(", ", off.Select(m => Short(m) + (all.ContainsKey(m) ? " changed" : " is gone")));
                    }
                }
                detail = closest ?? "no reviewed version of it is recorded to compare with";
            }
        }
        catch (Exception ex) { detail = "it could not be read (" + ex.GetType().Name + ": " + ex.Message + ")"; }
        return feature + " stays off: " + mod + " " + image + " is not a version this MNO was reviewed on and does not fit it: " + detail
            + ". " + mod + " itself runs as its author published it";
    }

    private static string Short(string method) => method.Substring(method.LastIndexOf('.', method.IndexOf("::", StringComparison.Ordinal)) + 1).Replace("::", ".");

    // The image is opened once for all features of its mod.
    private static Dictionary<string, string> Read(string assembly, string path, string sha)
    {
        if (!prints.TryGetValue(sha, out var all)) prints[sha] = all = Prints(assembly, path);
        return all;
    }

    // Method -> fingerprint, for every method any feature of this mod names; a
    // method the image does not have is left out.
    internal static Dictionary<string, string> Prints(string assembly, string path)
    {
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        using (var module = ModuleDefinition.ReadModule(path, new ReaderParameters { ReadingMode = ReadingMode.Deferred, InMemory = true }))
            foreach (string method in AuthorContracts.Keys.Where(k => k.StartsWith(assembly + "|", StringComparison.Ordinal)).SelectMany(AuthorContracts.Methods).Distinct(StringComparer.Ordinal))
                if (DcmFingerprint.Of(module, method) is string print) found[method] = print;
        return found;
    }
}
