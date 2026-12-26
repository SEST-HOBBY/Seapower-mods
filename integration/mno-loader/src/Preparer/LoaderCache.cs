// MNO Loader's use of Keel's cache folder (CacheRoot, which Keel makes as
// BepInEx\cache\Keel-prepared\<PreparerId>\).
//
// Layout, one folder per claimed source image:
//   <CacheRoot>\<source SHA-256>\<AssemblyName>.dll
//   <CacheRoot>\<source SHA-256>\<Workshop folder>\SeaPowerTopo.dll   (Topographic Map keeps its folder name)
//   <CacheRoot>\<source SHA-256>\mno-cache.txt                         (the record, written last)
// The first folder name is the claimed source hash, so a LoadFirst path
// names the claim it belongs to.
//
// An image is reused in a later pass or session only when its record names
// the same source hash, game build, MNO.Preparer.dll and MNO.Compat.dll, and
// the image file still has the SHA-256 the record gives. Anything else is
// written again.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string CacheRecordFile = "mno-cache.txt";

    internal static bool TryReuseCache(MnoPass pass, string hash, out string image, out string audit)
    {
        image = null; audit = null;
        string folder = Path.Combine(pass.CacheRoot, hash);
        string recordPath = Path.Combine(folder, CacheRecordFile);
        if (!File.Exists(recordPath)) return false;
        var record = new Dictionary<string, string>(StringComparer.Ordinal);
        try {
            foreach (string line in File.ReadAllLines(recordPath)) {
                int equals = line.IndexOf('=');
                if (equals > 0) record[line.Substring(0, equals)] = line.Substring(equals + 1);
            }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        string Value(string key) => record.TryGetValue(key, out string value) ? value : null;
        if (Value("format") != "1" || Value("source") != hash || Value("native") != pass.NativeSha256 ||
            Value("preparer") != pass.PreparerSha256 || Value("compat") != pass.CompatSha256 || String.IsNullOrEmpty(Value("audit")))
            return false;
        string relative = Value("image");
        if (String.IsNullOrEmpty(relative)) return false;
        string full = Path.GetFullPath(Path.Combine(folder, relative));
        string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) return false;
        try { if (Hash(full) != Value("imageSha256")) return false; }
        catch (IOException) { return false; }
        image = full;
        audit = Value("audit");
        pass.CacheReuses++;
        return true;
    }

    // Writes an adapted image, checks the file that was written (native field
    // layout, game members, references), then writes the record.
    internal static string WriteCache(MnoPass pass, ModuleDefinition module, string source, string hash, string audit, bool keepFolderName, string otherFolder = null)
    {
        string folder = Path.Combine(pass.CacheRoot, hash);
        string imageFolder = keepFolderName ? Path.Combine(folder, new FileInfo(source).Directory.Name) : folder;
        Directory.CreateDirectory(imageFolder);
        string recordPath = Path.Combine(folder, CacheRecordFile);
        if (File.Exists(recordPath)) File.Delete(recordPath);
        string target = Path.Combine(imageFolder, module.Assembly.Name.Name + ".dll");
        string temporary = target + ".tmp";
        if (File.Exists(temporary)) File.Delete(temporary);
        module.Write(temporary);
        // The re-check resolves nested game types through this resolver, so it
        // needs the same search folders as the first read.
        using var resolver = new DefaultAssemblyResolver();
        foreach (var directory in ResolverDirectories(source, pass.NativePath)) resolver.AddSearchDirectory(directory);
        if (otherFolder != null) resolver.AddSearchDirectory(otherFolder);
        try {
            using (var check = ModuleDefinition.ReadModule(temporary, new ReaderParameters { InMemory = true, AssemblyResolver = resolver }))
            using (var original = ModuleDefinition.ReadModule(source, new ReaderParameters { InMemory = true, ReadingMode = ReadingMode.Deferred })) {
                var bad = InvalidNativeFields(check, pass.Native);
                if (bad.Count != 0) throw new InvalidDataException("Adapted native field layout failed validation: " + bad[0]);
                var missing = UnresolvedNativeMembers(check, pass.Native);
                if (missing.Count != 0) throw new InvalidDataException("Adapted image names a game member this build does not have: " + missing[0]);
                CheckReferences(pass, original, check);
            }
            if (File.Exists(target)) File.Delete(target);
            File.Move(temporary, target);
        }
        finally {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        string relative = target.Substring(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar).Length + 1);
        var text = new StringBuilder();
        text.Append("format=1\n");
        text.Append("source=").Append(hash).Append('\n');
        text.Append("native=").Append(pass.NativeSha256).Append('\n');
        text.Append("preparer=").Append(pass.PreparerSha256).Append('\n');
        text.Append("compat=").Append(pass.CompatSha256).Append('\n');
        text.Append("image=").Append(relative).Append('\n');
        text.Append("imageSha256=").Append(Hash(target)).Append('\n');
        text.Append("audit=").Append(audit).Append('\n');
        string recordTemporary = recordPath + ".tmp";
        File.WriteAllText(recordTemporary, text.ToString(), new UTF8Encoding(false));
        if (File.Exists(recordPath)) File.Delete(recordPath);
        File.Move(recordTemporary, recordPath);
        pass.CacheWrites++;
        return Path.GetFullPath(target);
    }
}
