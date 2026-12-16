// MNO Loader's Keel-only review (src/Preparer/KeelReview.cs), played the way
// R.A.T.S. Keel calls a compat pack: reflection only, BeginPass, then Prepare
// for each image, with the claims read from MNO.Preparer.dll's own metadata.
//
//   mono KeelReviewTests.exe <MNO build folder> <references folder> <scratch folder>
//
// The images are the authors' own DLLs, which the repository never holds:
// <references>/workshop/keel-review/<Workshop id>/<file>, taken from a PC
// capture (16 Dec 2026: the 15 Dec capture's mods-b.zip dlls/ folder, the
// hashes Keel reported in the 16 Dec playtest). Nothing is installed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class KeelReviewTests
{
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

    const string MQ28 = "8e521cb7be6a4c958ed975a89b921c056a76d639a2fa7c6305fc92d2ff5e6195";
    static readonly (string Rel, string Sha, string Decision, string Audit)[] Expected = {
        ("3855033344/MQ28LoyalWingmanAI.dll", MQ28, "Use", "launch-chaff-band=1, locations=1"),
        ("3855256787/ADM160N_Decoy.dll", "73198a9f5d4e848d98e55bd23727b9b38aab94c25f26a558ff3a24c9eb458ab5", "Unchanged", null),
        ("3843495110/Echidna.DataEggs.VisualAlpha.dll", "144c9b58ca6c274f99fa1860a67ed1bc944cea3fe6c8f4a049c09396a49dae21", "Unchanged", null),
        ("3843495110/EchidnaRadarPower.dll", "f23da8a0ccdbd5ecee1bff0de066a40c61468db44a2efceea8ea5af5096c7734", "Unchanged", null),
    };

    static int Main(string[] args)
    {
        string build = Path.GetFullPath(args[0]), refs = Path.GetFullPath(args[1]), scratch = Path.GetFullPath(args[2]);
        string managed = Path.Combine(refs, "managed"), core = Path.Combine(refs, "bepinex", "core");
        string images = Path.Combine(refs, "workshop", "keel-review");
        string native = Path.Combine(managed, "Seapower-Scripts.dll");
        if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        string mod = Path.Combine(scratch, "mods", "MNO Loader");
        Directory.CreateDirectory(mod);
        foreach (string name in new[] { "MNO.Preparer.dll", "MNO.Compat.dll" }) File.Copy(Path.Combine(build, name), Path.Combine(mod, name));
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            string simple = new AssemblyName(e.Name).Name;
            foreach (string folder in new[] { mod, core }) {
                string path = Path.Combine(folder, simple + ".dll");
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        foreach (var x in Expected) Check(File.Exists(Path.Combine(images, x.Rel)) && Sha(Path.Combine(images, x.Rel)) == x.Sha,
            "captured image " + x.Rel + " is " + x.Sha.Substring(0, 8));
        if (failures != 0) { Console.WriteLine("NOT RUN keel-review: the captured images are missing or differ"); return 1; }

        // Claims, as Keel reads them: assembly metadata on MNO.Preparer.dll.
        var claims = new HashSet<string>(StringComparer.Ordinal);
        using (var preparerModule = ModuleDefinition.ReadModule(Path.Combine(mod, "MNO.Preparer.dll")))
            foreach (var a in preparerModule.Assembly.CustomAttributes.Where(a => a.AttributeType.Name == "AssemblyMetadataAttribute"))
                if ((string)a.ConstructorArguments[0].Value == "Keel.Claim") claims.Add(((string)a.ConstructorArguments[1].Value).Split('|')[0]);
        foreach (var x in Expected) Check(claims.Contains(x.Sha), "MNO claims " + x.Rel + " (" + x.Sha.Substring(0, 8) + ")");

        var assembly = Assembly.LoadFrom(Path.Combine(mod, "MNO.Preparer.dll"));
        var type = assembly.GetType("MNO.Loader.Preparer", true);
        var preparer = Activator.CreateInstance(type);
        var begin = type.GetMethod("BeginPass"); var prepare = type.GetMethod("Prepare");
        string cache = Path.Combine(scratch, "BepInEx", "cache", "Keel-compat", "io.github.sest-hobby.mno-loader");
        Directory.CreateDirectory(cache);
        string nativeSha = Sha(native);
        begin.Invoke(preparer, new object[] { new Dictionary<string, object> {
            ["GameManagedPath"] = managed, ["NativeModuleSha256"] = nativeSha, ["CacheRoot"] = cache, ["ContractVersion"] = 1,
            ["LoadedAssemblyNames"] = new[] { "BepInEx", "0Harmony", "Mono.Cecil", "MonoMod.Utils", "MonoMod.RuntimeDetour", "Seapower-Scripts",
                "UnityEngine.CoreModule", "SeaPowerKeel" },
        } });
        Check((bool)type.GetProperty("BuildMatches").GetValue(preparer), "the references are a reviewed game build (" + nativeSha.Substring(0, 8) + ")");

        IReadOnlyDictionary<string, object> Ask(string dll, string sha) =>
            (IReadOnlyDictionary<string, object>)prepare.Invoke(preparer, new object[] { new Dictionary<string, object> {
                ["OriginalPath"] = dll, ["Sha256OfOriginal"] = sha, ["Claimed"] = claims.Contains(sha),
                ["FolderPath"] = Path.GetDirectoryName(dll), ["FolderLabel"] = Path.GetFileName(Path.GetDirectoryName(dll)) } });
        string Show(IReadOnlyDictionary<string, object> a) => a["Decision"] + " " + a["Reason"] + " [" + a["Audit"] + "] warn: " + String.Join(" | ", (string[])a["Warn"]);

        string adaptedPath = null;
        foreach (var x in Expected) {
            var answer = Ask(Path.Combine(images, x.Rel), x.Sha);
            var warn = (string[])answer["Warn"];
            Check((string)answer["Decision"] == x.Decision, x.Rel + " is " + x.Decision + ": " + Show(answer));
            Check(!warn.Any(w => w.Contains("has not reviewed")), x.Rel + " carries no 'not reviewed' note: " + Show(answer));
            Check(!warn.Any(w => w.StartsWith("MNO: names ", StringComparison.Ordinal)), x.Rel + " names no missing game member as MNO loads it: " + Show(answer));
            if (x.Audit != null) { Check((string)answer["Audit"] == x.Audit, x.Rel + " audit is " + x.Audit + ": " + Show(answer)); adaptedPath = answer["Path"] as string; }
        }

        // The adapted MQ-28 image, read back with Cecil.
        Check(adaptedPath != null && File.Exists(adaptedPath) && adaptedPath.StartsWith(cache, StringComparison.Ordinal), "the adapted MQ-28 image is in Keel's cache folder");
        if (adaptedPath != null && File.Exists(adaptedPath)) {
            using var resolver = new DefaultAssemblyResolver();
            foreach (string folder in new[] { managed, core, mod }) resolver.AddSearchDirectory(folder);
            var read = new ReaderParameters { AssemblyResolver = resolver };
            using var game = ModuleDefinition.ReadModule(native, read);
            using var original = ModuleDefinition.ReadModule(Path.Combine(images, Expected[0].Rel), read);
            using var adapted = ModuleDefinition.ReadModule(adaptedPath, read);
            var calls = adapted.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions.Select(i => (m, i)))
                .Where(p => p.i.Operand is MethodReference r && r.DeclaringType.FullName == "SeaPower.ObjectBase" && r.Name == "LaunchChaff").ToList();
            Check(calls.Count == 1, "one LaunchChaff call in the adapted image (" + calls.Count + ")");
            if (calls.Count == 1) {
                var (method, call) = calls[0];
                var target = (MethodReference)call.Operand;
                Check(method.DeclaringType.FullName == "MQ28LoyalWingmanAI.MQ28HarmonyPatches" && method.Name == "ExecuteActiveGuardianIntercept",
                    "the call is in the Guardian intercept");
                Check(target.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(new[] { "System.Boolean", "SeaPower.DecoyBand" }),
                    "it calls LaunchChaff(bool, DecoyBand)");
                Check(call.OpCode == OpCodes.Callvirt && call.Previous.OpCode == OpCodes.Ldc_I4 && Equals(call.Previous.Operand, 2) &&
                    call.Previous.Previous.OpCode == OpCodes.Ldc_I4_0, "with message false and band 2 (Both), the game's default");
                Check(target.Resolve() != null || game.GetType("SeaPower.ObjectBase").Methods.Any(m => m.Name == "LaunchChaff" && m.Parameters.Count == 2),
                    "the target exists in the game build");
            }
            // Every game member the adapted image names exists in this build.
            var gameTypes = game.GetTypes().ToDictionary(t => t.FullName.Replace('/', '+'), StringComparer.Ordinal);
            var missing = new List<string>();
            foreach (var r in adapted.GetMemberReferences()) {
                if (r.DeclaringType?.Scope?.Name != "Seapower-Scripts" && r.DeclaringType?.Scope?.Name != "Seapower-Scripts.dll") continue;
                var t = r.DeclaringType.Resolve();
                if (t == null) { missing.Add(r.FullName); continue; }
                if (r is MethodReference mr && mr.Resolve() == null) missing.Add(r.FullName);
                if (r is FieldReference fr && fr.Resolve() == null) missing.Add(r.FullName);
            }
            Check(missing.Count == 0, "the adapted image names no missing game member (" + String.Join("; ", missing.Take(4)) + ")");
            var names = adapted.AssemblyReferences.Select(a => a.Name).ToList();
            Check(names.Contains("MNO.Compat") && !names.Contains("MNO.Preparer") && !names.Contains("AnchorChain"),
                "it reads its location through MNO.Compat and names neither the preparer nor Anchor Chain (" + String.Join(", ", names) + ")");
            var added = names.Except(original.AssemblyReferences.Select(a => a.Name)).ToList();
            // An image built against netstandard gains mscorlib when the
            // locations rule imports MNO.Compat's string/Assembly signature;
            // both are in the game's Managed folder (Keel allows the same set).
            Check(added.Contains("MNO.Compat") && added.All(n => n == "MNO.Compat" || File.Exists(Path.Combine(managed, n + ".dll"))),
                "its only new references are MNO.Compat and the game's own Managed folder (" + String.Join(", ", added) + ")");
            Check(adapted.Assembly.Name.Name == original.Assembly.Name.Name && adapted.Assembly.Name.Version == original.Assembly.Name.Version,
                "it keeps its assembly name and version");
        }

        // A new upload changes the hash: it loads as published, with MNO's notes.
        string upload = Path.Combine(scratch, "workshop", "3855033344", "MQ28LoyalWingmanAI.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(upload));
        using (var module = ModuleDefinition.ReadModule(Path.Combine(images, Expected[0].Rel))) {
            module.Mvid = Guid.NewGuid();
            module.Write(upload);
        }
        string uploadSha = Sha(upload);
        // A new Keel start: one pass sees one copy of an assembly name.
        begin.Invoke(preparer, new object[] { new Dictionary<string, object> {
            ["GameManagedPath"] = managed, ["NativeModuleSha256"] = nativeSha, ["CacheRoot"] = cache, ["ContractVersion"] = 1,
            ["LoadedAssemblyNames"] = new[] { "BepInEx", "0Harmony", "Mono.Cecil", "Seapower-Scripts", "UnityEngine.CoreModule", "SeaPowerKeel" },
        } });
        var later = Ask(upload, uploadSha);
        var laterWarn = (string[])later["Warn"];
        Check(uploadSha != MQ28 && !claims.Contains(uploadSha), "the changed upload is not claimed");
        Check((string)later["Decision"] == "Unchanged", "a changed MQ-28 loads as published: " + Show(later));
        Check(laterWarn.Any(w => w.Contains("has not reviewed")) && laterWarn.Any(w => w.Contains("LaunchChaff(System.Boolean)")),
            "and the report says MNO has not reviewed it and names LaunchChaff(bool): " + Show(later));

        Console.WriteLine("MNO Loader Keel review checks: " + (checks - failures) + "/" + checks + (failures == 0 ? " checks passed" : ""));
        return failures == 0 ? 0 : 1;
    }
}
