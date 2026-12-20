// Offline test with the 20 Dec optional-mod capture, outside Git.
// args: built MNO folder, captured Seapower-Scripts.dll, captured AARMod.dll,
// optionally True Squadron, Reefwatch Editor/Motion, DCM Ground/Construction DLLs.
// Reads metadata only. The installed game and third-party assemblies are not run.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class OptionalModTests
{
    static void Require(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException(what);
        Console.WriteLine("PASS " + what);
    }

    static string Sha(string path)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    public static int Main(string[] args)
    {
        var loader = Assembly.LoadFrom(Path.Combine(args[0], "MNO.Preparer.dll"));
        var policy = loader.GetType("AnchorChain.BetaAssemblyPolicy", true);
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var nativeCheck = policy.GetMethod("UnresolvedNativeMembers", flags);
        var adapt = policy.GetMethod("AdaptCapturedImage", flags);
        var duplicate = policy.GetMethod("DuplicateDecision", flags);
        string hash = Sha(args[2]);
        Require(hash == "8fc8bde20aff162b090968872e27aca3028bb0df0d3f3614ee41f2584d82e9ea", "captured AAR hash");
        using var resolver = new DefaultAssemblyResolver();
        var managed = Path.GetDirectoryName(args[1]);
        resolver.AddSearchDirectory(managed);
        resolver.AddSearchDirectory(Path.Combine(Path.GetDirectoryName(managed), "bepinex", "core"));
        resolver.AddSearchDirectory(args[0]);
        var read = new ReaderParameters { AssemblyResolver = resolver };
        using var native = ModuleDefinition.ReadModule(args[1], read);
        using var aar = ModuleDefinition.ReadModule(args[2], read);
        var pre = (List<string>)nativeCheck.Invoke(null, new object[] { aar, native });
        Console.WriteLine("Before:\n" + String.Join("\n", pre));
        Require(pre.Count == 1 && pre[0].Contains("ShowAirOperationIncompatibleTankerWarning"), "only old tanker warning unresolved");
        var audit = (string)adapt.Invoke(null, new object[] { aar, native, hash });
        Require(audit == "aar-warning=1, locations=3", "audited tanker warning and config path fixes");
        var post = (List<string>)nativeCheck.Invoke(null, new object[] { aar, native });
        Require(post.Count == 0, "all direct native references resolve after adaptation");
        var calls = aar.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
          .SelectMany(m => m.Body.Instructions)
          .Where(i => i.Operand is MethodReference r && r.Name == "ShowAirOperationIncompatibleTankerWarning").ToList();
        Require(calls.Count == 1 && ((MethodReference)calls[0].Operand).Parameters.Count == 1 &&
                (calls[0].Previous.OpCode == OpCodes.Ldnull || (calls[0].Previous.OpCode == OpCodes.Ldstr && Equals(calls[0].Previous.Operand, ""))),
            "new warning call receives native default");
        using var buffer = new MemoryStream(); aar.Write(buffer); buffer.Position = 0;
        using var reopened = ModuleDefinition.ReadModule(buffer, read);
        Require(((List<string>)nativeCheck.Invoke(null, new object[] { reopened, native })).Count == 0,
            "written image also passes native-reference check");
        var nestedField = reopened.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
            .SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<FieldReference>()
            .First(f => f.DeclaringType.FullName == "SeaPower.ObjectCodeAnimationSequence/Data" && f.Name == "_time");
        nestedField.Name = "NoSuchAarTestField";
        Require(((List<string>)nativeCheck.Invoke(null, new object[] { reopened, native })).Any(x => x.Contains("NoSuchAarTestField")),
            "missing nested field still rejected");
        var preparerType = loader.GetType("MNO.Loader.Preparer", true);
        var preparer = Activator.CreateInstance(preparerType);
        var cache = Path.Combine(Path.GetTempPath(), "mno-aar-review-" + Guid.NewGuid().ToString("N"));
        try {
            preparerType.GetMethod("BeginPass").Invoke(preparer, new object[] { new Dictionary<string, object> {
                ["GameManagedPath"] = managed, ["NativeModuleSha256"] = Sha(args[1]), ["CacheRoot"] = cache,
                ["ContractVersion"] = 1, ["LoadedAssemblyNames"] = new string[0]
            } });
            var answer = (IReadOnlyDictionary<string, object>)preparerType.GetMethod("Prepare").Invoke(preparer, new object[] {
                new Dictionary<string, object> { ["OriginalPath"] = args[2], ["Sha256OfOriginal"] = hash, ["Claimed"] = true,
                    ["FolderPath"] = Path.GetDirectoryName(args[2]), ["FolderLabel"] = "AAR review" }
            });
            Console.WriteLine("Prepare: " + answer["Decision"] + " " + answer["Reason"] + " " + answer["Audit"]);
            Require((string)answer["Decision"] == "Use" && (string)answer["Audit"] == audit &&
                File.Exists(answer["Path"] as string), "Keel Prepare emits verified cached AAR image");
        } finally { if (Directory.Exists(cache)) Directory.Delete(cache, true); }
        Require(Sha(args[2]) == hash, "author DLL unchanged");
        string Reason(string message) {
            var decision = duplicate.Invoke(null, new object[] { message, true });
            Require((string)decision.GetType().GetField("Decision", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(decision) == "Skip", "duplicate skipped");
            return (string)decision.GetType().GetField("Reason", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(decision);
        }
        const string prefix = "SKIPPED duplicate before CLR load: ";
        Require(Reason(prefix + "B is byte-identical to A; untick one of the two items.").Contains("identical DLL serves both"), "identical copy advice");
        Require(Reason(prefix + "B is a second ADM160N_Decoy; A loads, earlier in Mod Manager order. Untick one of the two items.").Contains("selected DLL differs"), "different copy compatibility caveat");
        // Optional additional captures: verify the exact candidate code path, not
        // just the raw native arity. No third-party plugin is executed.
        if (args.Length > 3) {
            var fieldCheck = policy.GetMethod("InvalidNativeFields", flags);
            var otherCache = Path.Combine(Path.GetTempPath(), "mno-other-review-" + Guid.NewGuid().ToString("N"));
            try {
                var other = Activator.CreateInstance(preparerType);
                preparerType.GetMethod("BeginPass").Invoke(other, new object[] { new Dictionary<string, object> {
                    ["GameManagedPath"] = managed, ["NativeModuleSha256"] = Sha(args[1]), ["CacheRoot"] = otherCache,
                    ["ContractVersion"] = 1, ["LoadedAssemblyNames"] = new string[0]
                } });
                foreach (var path in args.Skip(3)) {
                    using var image = ModuleDefinition.ReadModule(path, read);
                    string filename = Path.GetFileName(path), originalHash = Sha(path);
                    var missing = (List<string>)nativeCheck.Invoke(null, new object[] { image, native });
                    var bad = (List<string>)fieldCheck.Invoke(null, new object[] { image, native });
                    Require(missing.Count == 0 && bad.Count == 0, filename + " direct native member and field checks");
                    var answer = (IReadOnlyDictionary<string, object>)preparerType.GetMethod("Prepare").Invoke(other,
                        new object[] { new Dictionary<string, object> {
                            ["OriginalPath"] = path, ["Sha256OfOriginal"] = originalHash, ["Claimed"] = false,
                            ["FolderPath"] = Path.GetDirectoryName(path), ["FolderLabel"] = filename
                        } });
                    Console.WriteLine("Prepare " + filename + ": " + answer["Decision"] + " " + answer["Reason"]);
                    Require((string)answer["Decision"] == "Unchanged", filename + " requires no MNO rewrite");
                    if (answer.TryGetValue("Warn", out var warning) && warning is IEnumerable<string> warnings)
                        foreach (var note in warnings) Console.WriteLine("  " + note);
                    Require(Sha(path) == originalHash, filename + " original unchanged");
                }
            } finally { if (Directory.Exists(otherCache)) Directory.Delete(otherCache, true); }
        }
        return 0;
    }
}
