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
using System.Text;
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

    // Republic of China Armed Forces: file, hash, audit, rewritten rows.
    static readonly (string File, string Sha, string Audit, int Rows)[] Roc = {
        ("ROC.AH1W.RotorHierarchy.dll", "08db8f5cc8241da4dfe88fd1d585aed567f4999a0da8b88ff8604936a0b7cc0f", "locations=3, native-body=2", 2),
        ("ROC.ChiYang.SM1Caps.dll", "b2f25e73b5c7c72e7239b761a4f67f9e00d1ed47e03bb0681c43a8a627b6ac11", "locations=1, native-body=1", 1),
        ("ROC.Gearing.W2Traverse.dll", "718cf06c52cefd13547774b7e686ff8753c88dc0b7a3d887c2d891c07d331b56", "locations=1, native-body=1", 1),
        ("ROC.Gearing.W3Visuals.dll", "0a4d92a1002de10f8c6237bde82a462ef47a0625b1e92bba01f6a7afeb42dbc0", "locations=1, native-body=1", 1),
        ("ROC.HF2EReady.dll", "5da9914ecc6c228b133a35db150cc57dde00eeb38f4c5e9fc9759983c2263c95", "locations=3, native-body=3", 3),
        ("ROC.NativeFarLOD.Damage.dll", "92c725dc5186a1d9f62167c849c8a990707b2fa38ea0a3cadb39b9c39a8d8c32", "locations=1, native-body=1", 1),
        ("ROC.TK3RadarReady.dll", "b9497b6981ea183f4d4755611fb94797afce72c5f98332449d5a29ac5827f8c1", "locations=1, native-body=2", 2),
        ("ROC.Yushan.DeckOperations.dll", "1e9d48978c01759328b8d4c1020555271fac5867ddc1724c71cc5b33a6f9c662", "locations=1, native-body=2", 2),
        ("SP.UnitInit.Diagnostics.dll", "52aa9312d7b53584b5522cb2283c2ddf2499114e6f9a41ad7ca5580047731090", "locations=3, native-body=1", 1),
    };

    // PLA & PLAN & PLAAF AC expansion pack: file, hash, audit, the methods
    // the adapter may change (declaring type, method).
    static readonly (string File, string Sha, string Audit, string[] Changed)[] PlanAc = {
        ("GroundModuleTargetMod.dll", "b4fc72baf225441f2ed0c777eb069896990f117f48fea2d455a660b7f7e0b68f", "attack-property=1, locations=2",
            new[] { "GroundModuleTargetMod.GmtForcedTargets::IsTrackedByPlayerAttack" }),
        ("ModBombPhysicsMod.dll", "db8067c6aeab71c9d7aff35dd389a3bcbffb19564a1718c64e078dd38af02961",
            "engagement-ranges=1, engagement-ranges-lookup=1, locations=2, salvo-menu-lookup=1",
            new[] { "ModBombPhysicsMod.Patch_HardpointCheckMaxRange::Prefix", "ModBombPhysicsMod.Patch_GetMaxEngagementRanges::TargetMethod",
                "ModBombPhysicsMod.Patch_WeaponEntrySalvoCommands::TargetMethod" }),
        ("ModernSensorsMod.dll", "fb54c93ecdfb02669505ddaea0605ada96501adbf732125778475fcaa9fd84bb", "chaff-launch-lookup=1, locations=2",
            new[] { "ModernSensorsMod.Patches::Apply" }),
        ("SubAmmunitionMod.dll", "11db359c9131cf63150756428d5650a8b6948c0c23122fd5d52c91e388d185ed", "locations=2, salvo-menu-lookup=1",
            new[] { "SubAmmunitionMod.SubAmmunitionPatches::Apply" }),
    };

    const string GhostShark = "be708ae173363bcb0d78e9bf139faa0a8fe4211ef1ef37ffc7141aa559dd4269";
    const string ClmSelector = "e2ea6a7f81d218f0da82139070e9d0ea402093b9185eca2e5ea6b7dafa751b76";
    const string ClmBeta = "694e86cfd3818f9b3496a9215aa2afa2d2ae387d41625031195dc8a3042e8bc5";
    static readonly (string File, string Sha, string Audit)[] Jmsdf = {
        ("jmsdf_akizuki_faj.dll", "0625e871c9bb73c5a1921fdaa57a12e57c75d610df4f585165101b348aa80d4c", null),
        ("js_soryu_sonar_variant.dll", "d60ceb59ae4fb7449ff83acf5028e9e59ecc170a5bef8ff32be1babc0466ca61", "museum-lookup=1"),
        ("js_soryu_tcm.dll", "fe16f359eac25f0032064036ce6cfe9b39abd32cbf9589912604e09288aa3de4", "launch-lookup=1, launch-state-names=2"),
        ("js_taigei_bow.dll", "88355f3c8e3c3f1ec047de59a37bf2249e347d01186d10b582b3bff788e9a09c", "launch-lookup=1, launch-state-names=2"),
        ("js_taigei_fittings.dll", "ceeef70982b6467475361b097dc7a78b430950edb72add8558a122a91945918d", "launch-lookup=1, launch-state-names=2"),
    };
    // [CT] UNREP, [CT] Controls & Settings (KeelReview.Unrep.cs) and Alpine's
    // six parts (KeelReview.Alpine.cs), read from the PC on 26 Dec 2026, with
    // the methods the adapter may change (declaring type, method).
    static readonly (string Rel, string Sha, string Audit, string[] Changed)[] Stopped = {
        ("3839698527/Controls.dll", "3d24a34a08ab0688f711721a533708c248095b29f065def8d4800e93283bf15f", "options-screen-lookup=2",
            new[] { "Settings.GameplaySettings::Register" }),
        ("3817593145/UNREP.dll", "a839a1c4a4c4f51d34855a02f3b4e7c032c4bd140ad93ae932c471435b473ef3",
            "decoy-ammo=1, decoy-attach=1, decoy-attacher=1, decoy-attacher-field=1, decoy-count=1, decoy-load=1, decoy-name=5, locations=1",
            new[] { "UNREP.SupplyInventory::.cctor", "UNREP.SupplyInventory::Read", "UNREP.SupplyInventory/<>c__DisplayClass5_6::<Read>b__14",
                "UNREP.SupplyInventory/<>c__DisplayClass5_6::<Read>b__16", "*locations" }),
        ("3820576916/AlpineExteriorCameras.dll", "b34a7a1a52d75509c959bf14e8c407e1010c9017d1f40fe8e44a7fa80bfb6a62", "game-hash=1, locations=1",
            new[] { "A.C::A" }),
        ("3810611344/MV75CrewEscape.dll", "c229173e2c5b6fed8e4fb380064f34a83eeb09dc8bd92aa54d7464dc04f51281", "game-hash=1, locations=2",
            new[] { "MV75CrewEscape.EntryPoint::.cctor", "*locations" }),
        ("3804868806/XQ58Shadow.dll", "ec430b6737179bcd7e91b8757ea5c078d66189a3edc5a50ea9656e4284048b45", "game-hash=1, locations=2",
            new[] { "XQ58Shadow.EntryPoint::TriggerEntryPoint", "*locations" }),
        ("3819522350/K5KrakenContactStrike.dll", "10d4e9fd2e4aab1abe9699e239005f28acc535677b9559d56a542536258a0288", "game-contract=1, locations=3",
            new[] { "*locations" }),
        ("3804868806/AlpineSeaPower.dll", "01b7d62baaf9e7760ebfe2cac1811229feb7949cc8f93573a432b70abe527cb1", "game-contract=1, locations=4",
            new[] { "*locations" }),
        ("3810611344/BellSystemsFixtureTilt.dll", "ec57f1dc8b8ed6368deb56f29d389ba83b9db3ebd7c76c3bd2cf7d7ba9a1d384", "game-contract=1, locations=3, speed-lapse=2",
            new[] { "A.d::ForwardSpeedLapse", "A.d::A", "*locations" }),
    };
    // In Keel's order within the folder (by file name).
    static readonly (string File, string Sha)[] Clm = {
        ("LoadoutManager.dll", "4b33fd669740b2c9a56c90366d81f64cf896a8b0a97da9c9a12a907c45a38ddc"),
        ("LoadoutManager0_8_7.dll", "96b7bd3042ffa50730a0a577fbae280a0cf9fc6a7d64ef9a06e2305f1d2ac728"),
        ("LoadoutManagerBeta.dll", ClmBeta),
        ("LoadoutSelector.dll", ClmSelector),
    };

    // Same IL, operand by operand (as text), for "what did the adapter
    // change". The shared pass widens every short branch, so a branch and
    // its short form count as the same, and targets are compared by index.
    static bool SameBody(MethodDefinition a, MethodDefinition b)
    {
        if (b == null || !b.HasBody) return false;
        var x = a.Body.Instructions; var y = b.Body.Instructions;
        if (x.Count != y.Count) return false;
        for (int i = 0; i < x.Count; i++)
            if (Op(x[i]) != Op(y[i]) || Text(x, x[i].Operand) != Text(y, y[i].Operand)) return false;
        return true;
    }

    static string Op(Instruction i) =>
        i.OpCode.FlowControl == FlowControl.Branch || i.OpCode.FlowControl == FlowControl.Cond_Branch
            ? (i.OpCode.Name.EndsWith(".s", StringComparison.Ordinal) ? i.OpCode.Name.Substring(0, i.OpCode.Name.Length - 2) : i.OpCode.Name)
            : i.OpCode.Name;

    static string Text(Mono.Collections.Generic.Collection<Instruction> code, object operand) => operand switch {
        Instruction target => "#" + code.IndexOf(target),
        Instruction[] targets => String.Join(",", targets.Select(t => "#" + code.IndexOf(t))),
        MemberReference member => member.FullName,
        VariableDefinition local => "V" + local.Index,
        ParameterDefinition parameter => "A" + parameter.Index,
        _ => operand?.ToString(),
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

        // RAN Ghost Shark XL-AUV (3843501029): GhostSharkEditor.dll 0.6.12 is
        // the fork's BepInEx pin, so the capture holds it in its library
        // folder. On 261216 MNO fixes the one transpiler that no longer finds
        // the game's launch-depth block (KeelReview.GhostShark.cs).
        string ghost = Path.Combine(refs, "workshop", "library-1", "3843501029", "GhostSharkEditor.dll");
        if (!File.Exists(ghost) || Sha(ghost) != GhostShark) {
            Console.WriteLine("NOT RUN Ghost Shark checks: no workshop/library-1/3843501029/GhostSharkEditor.dll (be708ae1) in the references folder");
        } else {
            Check(claims.Contains(GhostShark), "MNO claims GhostSharkEditor.dll (be708ae1)");
            var answer = Ask(ghost, GhostShark);
            var warn = (string[])answer["Warn"];
            Check((string)answer["Decision"] == "Use" && (string)answer["Audit"] == "launch-depth-guard=1",
                "GhostSharkEditor is Use with audit launch-depth-guard=1: " + Show(answer));
            Check(!warn.Any(w => w.Contains("has not reviewed") || w.StartsWith("MNO: names ", StringComparison.Ordinal)),
                "it carries no 'not reviewed' note and names no missing game member: " + Show(answer));
            string fixedGhost = answer["Path"] as string;
            Check(fixedGhost != null && File.Exists(fixedGhost) && fixedGhost.StartsWith(cache, StringComparison.Ordinal) &&
                Path.GetFileName(fixedGhost) == "GhostSharkEditor.dll", "the fixed image is in Keel's cache folder (" + fixedGhost + ")");
            if (fixedGhost != null && File.Exists(fixedGhost)) {
                using var resolver = new DefaultAssemblyResolver();
                foreach (string folder in new[] { managed, core, mod }) resolver.AddSearchDirectory(folder);
                var read = new ReaderParameters { AssemblyResolver = resolver };
                using var original = ModuleDefinition.ReadModule(ghost, read);
                using var written = ModuleDefinition.ReadModule(fixedGhost, read);
                var changed = original.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
                    .Where(m => !SameBody(m, written.GetType(m.DeclaringType.FullName)?.Methods.SingleOrDefault(n => n.FullName == m.FullName))).ToList();
                Check(changed.Count == 1 && changed[0].DeclaringType.FullName == "GhostShark.Editor.GhostSharkEditor" && changed[0].Name == "KeepLaunchDepth",
                    "only the KeepLaunchDepth transpiler changed (" + String.Join("; ", changed.Select(m => m.FullName)) + ")");
                var before = original.GetType("GhostShark.Editor.GhostSharkEditor").Methods.Single(m => m.Name == "KeepLaunchDepth").Body.Instructions;
                var after = written.GetType("GhostShark.Editor.GhostSharkEditor").Methods.Single(m => m.Name == "KeepLaunchDepth").Body.Instructions;
                var differs = Enumerable.Range(0, Math.Min(before.Count, after.Count)).Where(n => Op(before[n]) != Op(after[n])).ToList();
                Check(before.Count == after.Count && differs.Count == 1 && before[differs[0]].OpCode == OpCodes.Ldc_I4_1 && after[differs[0]].OpCode == OpCodes.Ldc_I4_3 &&
                    after[differs[0]].Next.OpCode == OpCodes.Add && ((MethodReference)after[differs[0]].Next.Next.Operand).Name == "get_Item",
                    "by one operand: the instruction it tests for the branch is list[i + 3], not list[i + 1]");
                var names = written.AssemblyReferences.Select(a => a.Name).ToList();
                var added = names.Except(original.AssemblyReferences.Select(a => a.Name)).ToList();
                Check(added.Count == 0 && !names.Contains("MNO.Preparer"), "it gains no assembly reference (" + String.Join(", ", added) + ")");
                Check(written.Assembly.Name.Name == original.Assembly.Name.Name && written.Assembly.Name.Version == original.Assembly.Name.Version,
                    "it keeps its assembly name and version");
            }
        }

        // JMSDF Fleet v1.4.3 (3814016483, read from the PC on 26 Dec 2026): four
        // plugins whose lookups MNO completes (KeelReview.Jmsdf.cs), and the
        // Akizuki launcher, which loads as published.
        // tests/JmsdfLookupProbe.cs runs the plugins' own start on both images.
        string jmsdf = Path.Combine(images, "3814016483");
        if (!Directory.Exists(jmsdf)) {
            Console.WriteLine("NOT RUN JMSDF Fleet checks: no workshop/keel-review/3814016483 images in the references folder");
        } else {
            foreach (var x in Jmsdf) {
                string path = Path.Combine(jmsdf, x.File);
                Check(File.Exists(path) && Sha(path) == x.Sha, "captured JMSDF Fleet image " + x.File + " is " + x.Sha.Substring(0, 8));
                Check(claims.Contains(x.Sha) == (x.Audit != null), "MNO " + (x.Audit != null ? "claims " : "does not claim ") + x.File);
                var answer = Ask(path, x.Sha);
                Check((string)answer["Decision"] == (x.Audit == null ? "Unchanged" : "Use") && (string)answer["Audit"] == x.Audit,
                    x.File + " is " + (x.Audit == null ? "Unchanged" : "Use with audit " + x.Audit) + ": " + Show(answer));
                if (x.Audit == null || answer["Path"] is not string fixedPath) continue;
                Check(!((string[])answer["Warn"]).Any(w => w.StartsWith("MNO: names ", StringComparison.Ordinal)), x.File + " names no missing game member: " + Show(answer));
                Check(fixedPath.StartsWith(cache, StringComparison.Ordinal) && Path.GetFileName(fixedPath) == x.File, "its fixed image is in Keel's cache folder (" + fixedPath + ")");
                using var resolver = new DefaultAssemblyResolver();
                foreach (string folder in new[] { managed, core, mod }) resolver.AddSearchDirectory(folder);
                var read = new ReaderParameters { AssemblyResolver = resolver };
                using var original = ModuleDefinition.ReadModule(path, read);
                using var written = ModuleDefinition.ReadModule(fixedPath, read);
                var changed = original.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
                    .Where(m => !SameBody(m, written.GetType(m.DeclaringType.FullName)?.Methods.SingleOrDefault(n => n.FullName == m.FullName))).ToList();
                Check(changed.Count == 1 && changed[0].DeclaringType.Name == "Entry" && changed[0].Name == "TriggerEntryPoint",
                    "only its start, which looks the game's methods up, changed (" + String.Join("; ", changed.Select(m => m.FullName)) + ")");
                Check(written.Assembly.Name.FullName == original.Assembly.Name.FullName &&
                    written.AssemblyReferences.Select(a => a.Name).All(n => original.AssemblyReferences.Any(a => a.Name == n)),
                    "it keeps its name and version and names no new assembly");
            }
        }

        // UNREP, Controls & Settings and Alpine's parts: each is fixed on the
        // build it was read on, changes only the named methods, and leaves
        // its assembly name, version and every other resource alone.
        // tests/HookProbe.cs then runs their hooks and guards.
        foreach (var x in Stopped) {
            string path = Path.Combine(images, x.Rel);
            if (!File.Exists(path)) { Console.WriteLine("NOT RUN " + x.Rel + ": not in workshop/keel-review of the references folder"); continue; }
            Check(Sha(path) == x.Sha, "captured image " + x.Rel + " is " + x.Sha.Substring(0, 8));
            Check(claims.Contains(x.Sha), "MNO claims " + x.Rel);
            var answer = Ask(path, x.Sha);
            Check((string)answer["Decision"] == "Use" && (string)answer["Audit"] == x.Audit, x.Rel + " is Use with audit " + x.Audit + ": " + Show(answer));
            Check(!((string[])answer["Warn"]).Any(w => w.StartsWith("MNO: names ", StringComparison.Ordinal)), x.Rel + " names no missing game member: " + Show(answer));
            if (answer["Path"] is not string fixedPath) continue;
            using var resolver = new DefaultAssemblyResolver();
            foreach (string folder in new[] { managed, core, mod, Path.GetDirectoryName(path) }) resolver.AddSearchDirectory(folder);
            var read = new ReaderParameters { AssemblyResolver = resolver };
            using var original = ModuleDefinition.ReadModule(path, read);
            using var written = ModuleDefinition.ReadModule(fixedPath, read);
            var writtenMethods = written.GetTypes().SelectMany(t => t.Methods).ToDictionary(m => m.FullName, StringComparer.Ordinal);
            var surprises = new List<string>();
            foreach (var m in original.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)) {
                if (SameBody(m, writtenMethods[m.FullName])) continue;
                bool named = x.Changed.Contains(m.DeclaringType.FullName + "::" + m.Name);
                bool location = x.Changed.Contains("*locations") && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "get_Location");
                if (!named && !location) surprises.Add(m.FullName);
            }
            Check(surprises.Count == 0, x.Rel + ": only the named methods changed (" + String.Join("; ", surprises.Take(4)) + ")");
            Check(written.Assembly.Name.FullName == original.Assembly.Name.FullName, x.Rel + " keeps its assembly name and version");
            Check(written.Resources.Select(r => r.Name).SequenceEqual(original.Resources.Select(r => r.Name)), x.Rel + " keeps its resources");
            foreach (var r in original.Resources.OfType<EmbeddedResource>()) {
                byte[] a = r.GetResourceData(), b = ((EmbeddedResource)written.Resources.Single(q => q.Name == r.Name)).GetResourceData();
                bool contract = r.Name == "game-contract.txt" && x.Audit.Contains("game-contract=1");
                Check(contract ? b.Length > a.Length && System.Text.Encoding.UTF8.GetString(b).Contains("\nbuild\t" + nativeSha.ToUpperInvariant() + "\t") : a.SequenceEqual(b),
                    x.Rel + ": " + r.Name + (contract ? " lists this game build as well" : " is unchanged"));
            }
        }

        // Republic of China Armed Forces (3836580322, the 11 Dec 2026 upload,
        // read from the PC on 31 Dec): 30 plugins that check the game's method
        // bodies themselves. MNO rewrites only the reviewed rows of nine game
        // contracts (KeelReview.Rocaf.cs). The author's own check
        // (ROC.Compatibility.Contracts.dll, NativeContract.Check) is then run
        // on each contract against this game build: it must refuse the
        // published text and accept the rewritten one.
        string roc = Path.Combine(images, "3836580322");
        if (!Directory.Exists(roc)) {
            Console.WriteLine("NOT RUN Republic of China Armed Forces checks: no workshop/keel-review/3836580322 images in the references folder");
        } else {
            const string RocContract = "ROC.Compatibility.Native.Seapower-Scripts";
            var rocCheck = Assembly.LoadFrom(Path.Combine(roc, "ROC.Compatibility.Contracts.dll")).GetTypes().Single(t => t.Name == "NativeContract")
                .GetMethods(BindingFlags.Public | BindingFlags.Static).Single(m => m.Name == "Check" && m.GetParameters().Length == 3 && m.GetParameters()[1].ParameterType == typeof(string));
            var game = Assembly.LoadFrom(native);
            bool Accepts(byte[] contract, out string why)
            {
                var a = new object[] { game, new UTF8Encoding(false, true).GetString(contract), null };
                bool ok = (bool)rocCheck.Invoke(null, a);
                why = (string)a[2];
                return ok;
            }
            var all = Directory.GetFiles(roc, "*.dll").OrderBy(f => f, StringComparer.Ordinal).ToList();
            Check(all.Count == 31, "the captured upload has 30 plugins and the contracts library (" + all.Count + " DLLs)");
            int refused = 0;
            foreach (string path in all) {
                string file = Path.GetFileName(path), sha = Sha(path);
                var expected = Roc.SingleOrDefault(x => x.File == file);
                if (expected.File == null) {
                    // Not admitted, or never refused: MNO does not claim it and changes nothing.
                    var asIs = Ask(path, sha);
                    Check(!claims.Contains(sha) && (string)asIs["Decision"] == "Unchanged" && asIs["Path"] == null, file + " loads as published: " + Show(asIs));
                    using var published = ModuleDefinition.ReadModule(path);
                    if (published.Resources.SingleOrDefault(r => r.Name == RocContract) is EmbeddedResource own && !Accepts(own.GetResourceData(), out _)) refused++;
                    continue;
                }
                Check(sha == expected.Sha, "captured ROC image " + file + " is " + expected.Sha.Substring(0, 8));
                Check(claims.Contains(expected.Sha), "MNO claims " + file);
                var answer = Ask(path, sha);
                Check((string)answer["Decision"] == "Use" && (string)answer["Audit"] == expected.Audit, file + " is Use with audit " + expected.Audit + ": " + Show(answer));
                Check(!((string[])answer["Warn"]).Any(w => w.StartsWith("MNO: names ", StringComparison.Ordinal)), file + " names no missing game member: " + Show(answer));
                if (answer["Path"] is not string fixedPath) continue;
                Check(fixedPath.StartsWith(cache, StringComparison.Ordinal) && Path.GetFileName(fixedPath) == file, "its fixed image is in Keel's cache folder (" + fixedPath + ")");
                using var resolver = new DefaultAssemblyResolver();
                foreach (string folder in new[] { managed, core, mod, roc }) resolver.AddSearchDirectory(folder);
                var read = new ReaderParameters { AssemblyResolver = resolver };
                using var original = ModuleDefinition.ReadModule(path, read);
                using var written = ModuleDefinition.ReadModule(fixedPath, read);
                var writtenMethods = written.GetTypes().SelectMany(t => t.Methods).ToDictionary(m => m.FullName, StringComparer.Ordinal);
                var surprises = original.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody && !SameBody(m, writtenMethods[m.FullName]) &&
                    !m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "get_Location")).Select(m => m.FullName).ToList();
                Check(surprises.Count == 0, file + ": no code changed but its reads of its own location (" + String.Join("; ", surprises.Take(4)) + ")");
                Check(written.Assembly.Name.FullName == original.Assembly.Name.FullName && written.Mvid == original.Mvid, file + " keeps its assembly name, version and module id");
                var addedRefs = written.AssemblyReferences.Select(a => a.Name).Except(original.AssemblyReferences.Select(a => a.Name)).ToList();
                Check(addedRefs.All(n => n == "MNO.Compat"), file + " gains no assembly reference but MNO.Compat (" + String.Join(", ", addedRefs) + ")");
                Check(written.Resources.Select(r => r.Name).SequenceEqual(original.Resources.Select(r => r.Name)), file + " keeps its resources");
                foreach (var r in original.Resources.OfType<EmbeddedResource>()) {
                    byte[] a = r.GetResourceData(), b = ((EmbeddedResource)written.Resources.Single(q => q.Name == r.Name)).GetResourceData();
                    if (r.Name != RocContract) { Check(a.SequenceEqual(b), file + ": " + r.Name + " is unchanged"); continue; }
                    string[] before = Encoding.UTF8.GetString(a).Split('\n'), after = Encoding.UTF8.GetString(b).Split('\n');
                    var differ = Enumerable.Range(0, Math.Min(before.Length, after.Length)).Where(i => before[i] != after[i]).ToList();
                    Check(before.Length == after.Length && a.Length == b.Length && differ.Count == expected.Rows &&
                        differ.All(i => before[i].StartsWith("B\t", StringComparison.Ordinal) && before[i].Substring(66) == after[i].Substring(66)),
                        file + ": its game contract differs in exactly " + expected.Rows + " body hash(es), nothing else (" + differ.Count + ")");
                    Check(!Accepts(a, out string whyNot) && whyNot.StartsWith("Native body changed for ", StringComparison.Ordinal),
                        file + ": the author's check refuses the published contract on this build (" + whyNot + ")");
                    Check(Accepts(b, out string why), file + ": the author's check accepts the rewritten contract on this build (" + why + ")");
                }
            }
            Check(refused == 3, "three more plugins refuse this build by this contract and are left to (GPS guidance, MD500 hangar, air HF-3 flame): " + refused);
        }

        // PLA & PLAN & PLAAF AC expansion pack (3789188689, the 30 Dec 2026
        // update, read from the PC that day): eight plugins built for the
        // default branch. MNO completes one call and two lookups of the bomb
        // physics, one lookup each of the sub-munitions and the sensors, and
        // one field read of the module targeting (KeelReview.PlanAc.cs); the
        // other four load as published.
        // tests/HookProbe.cs then runs the four plugins' hooks and lookups on both images.
        string planAc = Path.Combine(images, "3789188689");
        if (!Directory.Exists(planAc)) {
            Console.WriteLine("NOT RUN PLA aircraft expansion pack checks: no workshop/keel-review/3789188689 images in the references folder");
        } else {
            var all = Directory.GetFiles(planAc, "*.dll").OrderBy(f => f, StringComparer.Ordinal).ToList();
            Check(all.Count == 8, "the captured update has eight plugins (" + all.Count + " DLLs)");
            foreach (string path in all) {
                string file = Path.GetFileName(path), sha = Sha(path);
                var expected = PlanAc.SingleOrDefault(x => x.File == file);
                var answer = Ask(path, sha);
                Check(!((string[])answer["Warn"]).Any(w => w.StartsWith("MNO: names ", StringComparison.Ordinal)), file + " names no missing game member as MNO loads it: " + Show(answer));
                if (expected.File == null) {
                    // Nothing in it meets a change of the beta: not claimed, not touched.
                    Check(!claims.Contains(sha) && (string)answer["Decision"] == "Unchanged" && answer["Path"] == null, file + " loads as published: " + Show(answer));
                    continue;
                }
                Check(sha == expected.Sha, "captured PLA pack image " + file + " is " + expected.Sha.Substring(0, 8));
                Check(claims.Contains(expected.Sha), "MNO claims " + file);
                Check((string)answer["Decision"] == "Use" && (string)answer["Audit"] == expected.Audit, file + " is Use with audit " + expected.Audit + ": " + Show(answer));
                if (answer["Path"] is not string fixedPath) continue;
                Check(fixedPath.StartsWith(cache, StringComparison.Ordinal) && Path.GetFileName(fixedPath) == file, "its fixed image is in Keel's cache folder (" + fixedPath + ")");
                using var resolver = new DefaultAssemblyResolver();
                foreach (string folder in new[] { managed, core, mod, planAc }) resolver.AddSearchDirectory(folder);
                var read = new ReaderParameters { AssemblyResolver = resolver };
                using var game = ModuleDefinition.ReadModule(native, read);
                using var original = ModuleDefinition.ReadModule(path, read);
                using var written = ModuleDefinition.ReadModule(fixedPath, read);
                var writtenMethods = written.GetTypes().SelectMany(t => t.Methods).ToDictionary(m => m.FullName, StringComparer.Ordinal);
                var differs = original.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody && !SameBody(m, writtenMethods[m.FullName])).ToList();
                var surprises = differs.Where(m => !expected.Changed.Contains(m.DeclaringType.FullName + "::" + m.Name) &&
                    !m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "get_Location")).Select(m => m.FullName).ToList();
                Check(surprises.Count == 0 && expected.Changed.All(c => differs.Any(m => m.DeclaringType.FullName + "::" + m.Name == c)),
                    file + ": the named methods changed, and besides them only its reads of its own location (" + String.Join("; ", surprises.Take(4)) + ")");
                Check(written.Assembly.Name.FullName == original.Assembly.Name.FullName, file + " keeps its assembly name and version");
                var addedRefs = written.AssemblyReferences.Select(a => a.Name).Except(original.AssemblyReferences.Select(a => a.Name)).ToList();
                Check(addedRefs.Contains("MNO.Compat") && addedRefs.All(n => n == "MNO.Compat" || File.Exists(Path.Combine(managed, n + ".dll"))),
                    file + ": its only new references are MNO.Compat and the game's own Managed folder (" + String.Join(", ", addedRefs) + ")");
                Check(written.Resources.Count == original.Resources.Count, file + " keeps its resources");
                // Every game member the fixed image names is in this build; the published one names one that is not.
                List<string> Missing(ModuleDefinition image) => image.GetMemberReferences()
                    .Where(r => r.DeclaringType?.Scope?.Name == "Seapower-Scripts" && (r.DeclaringType.Resolve() == null ||
                        r is MethodReference mr && mr.Resolve() == null || r is FieldReference fr && fr.Resolve() == null)).Select(r => r.FullName).ToList();
                var before = Missing(original); var after = Missing(written);
                // Two of the four fail on a compiled reference; the other two only on a lookup by name.
                int compiled = file == "ModBombPhysicsMod.dll" || file == "GroundModuleTargetMod.dll" ? 1 : 0;
                Check(before.Count == compiled && after.Count == 0, file + ": the published image names " + compiled + " member(s) this build lacks, the fixed one none ("
                    + String.Join("; ", before) + " | " + String.Join("; ", after) + ")");
                IEnumerable<Instruction> Code(string type, string method) => written.GetType(type).Methods.Single(m => m.Name == method).Body.Instructions;
                string[] Listed(string type) => Code(type, "TargetMethod").Where(i => i.OpCode == OpCodes.Ldtoken).Select(i => ((TypeReference)i.Operand).FullName).ToArray();
                // The types listed for one lookup inside a longer method: from the name to the lookup call.
                string[] ListedFor(string type, string method, string name) => Code(type, method).SkipWhile(i => !(i.OpCode == OpCodes.Ldstr && Equals(i.Operand, name)))
                    .TakeWhile(i => !(i.Operand is MethodReference r && r.DeclaringType.FullName == "HarmonyLib.AccessTools"))
                    .Where(i => i.OpCode == OpCodes.Ldtoken).Select(i => ((TypeReference)i.Operand).FullName).ToArray();
                // The game method with exactly the last <count> listed types as its parameters.
                bool Finds(string type, string name, string[] listed, int count) =>
                    game.GetType(type).Methods.Count(m => m.Name == name && m.Parameters.Count == count &&
                        m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(listed.Skip(listed.Length - count))) == 1;
                if (file == "ModBombPhysicsMod.dll") {
                    var calls = written.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions.Select(i => (m, i)))
                        .Where(p => p.i.Operand is MethodReference r && r.DeclaringType.FullName == "SeaPower.ObjectBase" && r.Name == "GetMaxEngagementRanges").ToList();
                    Check(calls.Count == 1 && calls[0].m.FullName.Contains("Patch_HardpointCheckMaxRange::Prefix") && calls[0].i.OpCode == OpCodes.Callvirt &&
                        ((MethodReference)calls[0].i.Operand).Parameters.Count == 7 && ((MethodReference)calls[0].i.Operand).Resolve() != null &&
                        calls[0].i.Previous.OpCode == OpCodes.Ldc_I4 && Equals(calls[0].i.Previous.Operand, 0) && calls[0].i.Previous.Previous.OpCode == OpCodes.Newobj,
                        "the launch range check calls the game's seven-parameter GetMaxEngagementRanges with rangeOnly false, after the six arguments it had");
                    var ranges = Listed("ModBombPhysicsMod.Patch_GetMaxEngagementRanges");
                    Check(ranges.Length == 8 && ranges[7] == "System.Boolean" && Finds("SeaPower.ObjectBase", "GetMaxEngagementRanges", ranges, 7),
                        "the engagement range lookup lists the game's seven parameter types (" + String.Join(", ", ranges.Skip(1)) + ")");
                    var salvo = Listed("ModBombPhysicsMod.Patch_WeaponEntrySalvoCommands");
                    Check(salvo.Length == 5 && Finds("SeapowerUI.ViewModels.WeaponEntry", "GetSalvoCommands", salvo, 5),
                        "the salvo menu lookup lists the game's five parameter types (" + String.Join(", ", salvo) + ")");
                } else if (file == "ModernSensorsMod.dll") {
                    var chaff = ListedFor("ModernSensorsMod.Patches", "Apply", "launchChaffEffect");
                    Check(chaff.Length == 4 && chaff[3] == "System.Int32" && Finds("SeaPower.ChaffCloud", "launchChaffEffect", chaff, 4),
                        "the decoy launch lookup lists the game's four parameter types (" + String.Join(", ", chaff) + ")");
                } else if (file == "SubAmmunitionMod.dll") {
                    var salvo = ListedFor("SubAmmunitionMod.SubAmmunitionPatches", "Apply", "GetSalvoCommands");
                    Check(salvo.Length == 5 && Finds("SeapowerUI.ViewModels.WeaponEntry", "GetSalvoCommands", salvo, 5),
                        "the weapon menu lookup lists the game's five parameter types (" + String.Join(", ", salvo) + ")");
                } else {
                    var reads = Code("GroundModuleTargetMod.GmtForcedTargets", "IsTrackedByPlayerAttack").Where(i => i.Operand is MemberReference r &&
                        r.DeclaringType?.FullName == "SeaPower.AI" && (r.Name == "get__objectToDestroy" || r.Name == "_objectToDestroy" || r.Name == "_objectToAttack")).ToList();
                    Check(reads.Count == 2 && reads[0].OpCode == OpCodes.Callvirt && ((MethodReference)reads[0].Operand).Name == "get__objectToDestroy" &&
                        ((MethodReference)reads[0].Operand).Resolve() != null && reads[1].OpCode == OpCodes.Ldfld && ((FieldReference)reads[1].Operand).Name == "_objectToAttack",
                        "the clean-up reads AI._objectToDestroy through the game's property and _objectToAttack as the field it still is");
                }
            }
        }

        // Custom Loadout Editor (3606134711, u8.25 of 12 Dec 2026, read from the
        // PC on 19 Dec): LoadoutSelector loads LoadoutManagerBeta by path.
        // MNO fixes both together: the entry is Use with the fixed companion
        // as its one load-first image; the companion itself is Skipped (it
        // runs through the entry); the other two builds load as published.
        string clm = Path.Combine(images, "3606134711");
        if (!Directory.Exists(clm)) {
            Console.WriteLine("NOT RUN Custom Loadout Editor checks: no workshop/keel-review/3606134711 images in the references folder");
            goto AfterClm;
        }
        foreach (var x in Clm) Check(File.Exists(Path.Combine(clm, x.File)) && Sha(Path.Combine(clm, x.File)) == x.Sha,
            "captured Custom Loadout Editor image " + x.File + " is " + x.Sha.Substring(0, 8));
        Check(claims.Contains(ClmSelector) && claims.Contains(ClmBeta) && !claims.Contains(Clm[0].Sha) && !claims.Contains(Clm[1].Sha),
            "MNO claims LoadoutSelector and LoadoutManagerBeta, not the other two builds");
        // Keel's plan order is alphabetical by file within a folder: the
        // companion comes before its entry.
        var clmAnswers = new Dictionary<string, IReadOnlyDictionary<string, object>>(StringComparer.Ordinal);
        foreach (var x in Clm) clmAnswers[x.File] = Ask(Path.Combine(clm, x.File), x.Sha);
        var beta = clmAnswers["LoadoutManagerBeta.dll"];
        Check((string)beta["Decision"] == "Skip" && ((string)beta["Reason"]).StartsWith("runs through LoadoutSelector.dll, which loads it", StringComparison.Ordinal),
            "LoadoutManagerBeta is Skipped: it runs through LoadoutSelector.dll: " + Show(beta));
        foreach (string other in new[] { "LoadoutManager.dll", "LoadoutManager0_8_7.dll" })
            Check((string)clmAnswers[other]["Decision"] == "Unchanged" && ((string[])clmAnswers[other]["LoadFirst"]).Length == 0,
                other + " (not taken on 0.9.3 beta builds) loads as published: " + Show(clmAnswers[other]));
        var selector = clmAnswers["LoadoutSelector.dll"];
        var firsts = (string[])selector["LoadFirst"];
        Check((string)selector["Decision"] == "Use" && (string)selector["Audit"] == "companion-load=1, locations=2",
            "LoadoutSelector is Use with audit companion-load=1, locations=2: " + Show(selector));
        Check(!((string[])selector["Warn"]).Any(w => w.StartsWith("MNO: names ", StringComparison.Ordinal)), "LoadoutSelector names no missing game member: " + Show(selector));
        string fixedBeta = firsts.Length == 1 ? firsts[0] : null;
        Check(fixedBeta != null && File.Exists(fixedBeta) && Path.GetFileName(fixedBeta) == "LoadoutManagerBeta.dll" &&
            Path.GetFileName(Path.GetDirectoryName(fixedBeta)) == ClmBeta && Path.GetDirectoryName(Path.GetDirectoryName(fixedBeta)) == cache,
            "its one load-first image is the fixed LoadoutManagerBeta in <cache>/<694e86cf...>/ (" + String.Join(", ", firsts) + ")");
        string fixedSelector = selector["Path"] as string;
        if (fixedBeta != null && File.Exists(fixedBeta) && fixedSelector != null && File.Exists(fixedSelector)) {
            using var resolver = new DefaultAssemblyResolver();
            foreach (string folder in new[] { managed, core, mod, clm }) resolver.AddSearchDirectory(folder);
            var read = new ReaderParameters { AssemblyResolver = resolver };
            using var game = ModuleDefinition.ReadModule(native, read);
            using var betaOriginal = ModuleDefinition.ReadModule(Path.Combine(clm, "LoadoutManagerBeta.dll"), read);
            using var betaFixed = ModuleDefinition.ReadModule(fixedBeta, read);
            using var selectorOriginal = ModuleDefinition.ReadModule(Path.Combine(clm, "LoadoutSelector.dll"), read);
            using var selectorFixed = ModuleDefinition.ReadModule(fixedSelector, read);
            // The transpiler: key prefix and task load.
            var transpiler = betaFixed.GetType("LoadoutManager.SaveLoadPendingTasks").Methods.Single(m => m.Name == "LoadStateFromFile");
            var code = transpiler.Body.Instructions.ToList();
            Check(code.Count(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, "ldloc.s 16 (")) == 1 && !code.Any(i => Equals(i.Operand, "ldloc.s 10")),
                "the transpiler looks for \"ldloc.s 16 (\", the save key's local in 261216's FlightDeck.LoadStateFromFile");
            int copy = code.FindIndex(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference c && c.DeclaringType.FullName == "HarmonyLib.CodeInstruction" &&
                c.Parameters.Select(q => q.ParameterType.FullName).SequenceEqual(new[] { "System.Reflection.Emit.OpCode", "System.Object" }) &&
                code.IndexOf(i) >= 7 && code[code.IndexOf(i) - 1].OpCode == OpCodes.Ldfld);
            Check(copy >= 7 && code[copy - 7].OpCode == OpCodes.Ldsfld && ((FieldReference)code[copy - 7].Operand).Name == "Ldloc_S" &&
                code[copy - 6].OpCode == OpCodes.Ldloc_0 && code[copy - 4].OpCode == OpCodes.Ldc_I4_1 && code[copy - 3].OpCode == OpCodes.Add &&
                ((MethodReference)code[copy - 2].Operand).Name == "get_Item" && ((FieldReference)code[copy - 1].Operand).Name == "operand",
                "the task is new CodeInstruction(OpCodes.Ldloc_S, list[i + 1].operand), the local the game stores the new task in");
            Check(!code.Any(i => i.OpCode == OpCodes.Ldc_I4_3 && i.Previous?.OpCode == OpCodes.Ldloc_S && i.Previous.Previous?.OpCode == OpCodes.Ldloc_0 &&
                i.Next?.OpCode == OpCodes.Add), "the transpiler no longer reads list[i + 3]");
            var changed = betaOriginal.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
                .Where(m => !SameBody(m, betaFixed.GetType(m.DeclaringType.FullName)?.Methods.SingleOrDefault(n => n.FullName == m.FullName))).Select(m => m.FullName).ToList();
            Check(changed.Count == 3 && changed.Any(n => n.Contains("SaveLoadPendingTasks::LoadStateFromFile")) && changed.Any(n => n.Contains("LoadoutUI::LaunchAircraft")),
                "only the transpiler, LaunchAircraft and the one Location read changed in LoadoutManagerBeta (" + String.Join("; ", changed) + ")");
            var launch = betaFixed.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
                .Where(i => i.Operand is MethodReference r && r.DeclaringType.FullName == "SeaPower.FlightDeck" && r.Name == "createLaunchTask").ToList();
            Check(launch.Count == 1 && ((MethodReference)launch[0].Operand).Parameters.Count == 8 &&
                (launch[0].Previous.OpCode == OpCodes.Ldc_I4_0 || (launch[0].Previous.OpCode == OpCodes.Ldc_I4 && Equals(launch[0].Previous.Operand, 0))),
                "LaunchAircraft calls the 8-argument createLaunchTask with missionPreparation false, the game's default");
            var loads = selectorFixed.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
                .Where(i => i.Operand is MethodReference r && (r.Name == "LoadFile" || r.Name == "LoadPreparedOrFile")).Select(i => ((MethodReference)i.Operand).FullName).ToList();
            Check(loads.Count == 1 && loads[0] == "System.Reflection.Assembly MNO.Compat.Paths::LoadPreparedOrFile(System.String)",
                "LoadoutSelector loads its companion through MNO.Compat.Paths.LoadPreparedOrFile (" + String.Join("; ", loads) + ")");
            foreach (var (original, written, label) in new[] { (betaOriginal, betaFixed, "LoadoutManagerBeta"), (selectorOriginal, selectorFixed, "LoadoutSelector") }) {
                var missing = new List<string>();
                foreach (var r in written.GetMemberReferences()) {
                    if (r.DeclaringType?.Scope?.Name != "Seapower-Scripts" && r.DeclaringType?.Scope?.Name != "Seapower-Scripts.dll") continue;
                    var t = r.DeclaringType.Resolve();
                    if (t == null || (r is MethodReference mr && mr.Resolve() == null) || (r is FieldReference fr && fr.Resolve() == null)) missing.Add(r.FullName);
                }
                Check(missing.Count == 0, "the fixed " + label + " names no missing game member (" + String.Join("; ", missing.Take(4)) + ")");
                var names = written.AssemblyReferences.Select(a => a.Name).ToList();
                var added = names.Except(original.AssemblyReferences.Select(a => a.Name)).ToList();
                Check(added.SequenceEqual(new[] { "MNO.Compat" }) && !names.Contains("MNO.Preparer"),
                    "the fixed " + label + "'s only new reference is MNO.Compat (" + String.Join(", ", added) + ")");
                Check(written.Assembly.Name.Name == original.Assembly.Name.Name && written.Assembly.Name.Version == original.Assembly.Name.Version,
                    "the fixed " + label + " keeps its assembly name and version");
            }
        }
        // In the game: Keel loads the load-first image with Assembly.LoadFrom
        // before the entry starts; the entry then asks for its Workshop
        // companion by path and gets that already loaded, checked copy. Any
        // other file loads as Assembly.LoadFile would load it.
        if (fixedBeta != null && File.Exists(fixedBeta)) {
            var paths = Assembly.LoadFrom(Path.Combine(mod, "MNO.Compat.dll")).GetType("MNO.Compat.Paths", true);
            var bridge = paths.GetMethod("LoadPreparedOrFile");
            var first = Assembly.LoadFrom(fixedBeta);
            var got = (Assembly)bridge.Invoke(null, new object[] { Path.Combine(clm, "LoadoutManagerBeta.dll") });
            Check(ReferenceEquals(got, first), "LoadPreparedOrFile(<Workshop>/LoadoutManagerBeta.dll) returns the checked copy Keel loaded first (" + got?.Location + ")");
            var other = (Assembly)bridge.Invoke(null, new object[] { Path.Combine(clm, "LoadoutManager.dll") });
            Check(other != null && !ReferenceEquals(other, first) && Path.GetFullPath(other.Location) == Path.GetFullPath(Path.Combine(clm, "LoadoutManager.dll")),
                "any other file loads from its own path, as Assembly.LoadFile does (" + other?.Location + ")");
            Exception missingError = null;
            try { bridge.Invoke(null, new object[] { Path.Combine(clm, "NoSuchFile.dll") }); }
            catch (TargetInvocationException e) { missingError = e.InnerException; }
            Check(missingError is FileNotFoundException, "a missing file throws FileNotFoundException, as Assembly.LoadFile does (" + missingError?.GetType().Name + ")");
        }

        // The author changes one of the two: both load as published.
        string clmUpload = Path.Combine(scratch, "workshop", "3606134711");
        Directory.CreateDirectory(clmUpload);
        foreach (var x in Clm) File.Copy(Path.Combine(clm, x.File), Path.Combine(clmUpload, x.File));
        string newBeta = Path.Combine(clmUpload, "LoadoutManagerBeta.dll");
        File.Delete(newBeta);
        using (var module = ModuleDefinition.ReadModule(Path.Combine(clm, "LoadoutManagerBeta.dll"))) { module.Mvid = Guid.NewGuid(); module.Write(newBeta); }
        begin.Invoke(preparer, new object[] { new Dictionary<string, object> {
            ["GameManagedPath"] = managed, ["NativeModuleSha256"] = nativeSha, ["CacheRoot"] = cache, ["ContractVersion"] = 1,
            ["LoadedAssemblyNames"] = new[] { "BepInEx", "0Harmony", "Mono.Cecil", "Seapower-Scripts", "UnityEngine.CoreModule", "SeaPowerKeel" },
        } });
        var newBetaAnswer = Ask(newBeta, Sha(newBeta));
        var oldSelector = Ask(Path.Combine(clmUpload, "LoadoutSelector.dll"), ClmSelector);
        Check((string)newBetaAnswer["Decision"] == "Unchanged", "a new LoadoutManagerBeta upload loads as published: " + Show(newBetaAnswer));
        Check((string)oldSelector["Decision"] == "Unchanged" && ((string[])oldSelector["LoadFirst"]).Length == 0 &&
            ((string)oldSelector["Reason"]).Contains("only together with the companion it reviewed") && ((string)oldSelector["Reason"]).Contains("LoadoutManagerBeta"),
            "and the reviewed LoadoutSelector beside it loads as published too, saying why: " + Show(oldSelector));
        // The fixed companion alone (no entry beside it), at a new Keel start:
        // loads as published.
        begin.Invoke(preparer, new object[] { new Dictionary<string, object> {
            ["GameManagedPath"] = managed, ["NativeModuleSha256"] = nativeSha, ["CacheRoot"] = cache, ["ContractVersion"] = 1,
            ["LoadedAssemblyNames"] = new[] { "BepInEx", "0Harmony", "Mono.Cecil", "Seapower-Scripts", "UnityEngine.CoreModule", "SeaPowerKeel" },
        } });
        string lone = Path.Combine(scratch, "workshop", "lone-beta");
        Directory.CreateDirectory(lone);
        File.Copy(Path.Combine(clm, "LoadoutManagerBeta.dll"), Path.Combine(lone, "LoadoutManagerBeta.dll"));
        var loneAnswer = Ask(Path.Combine(lone, "LoadoutManagerBeta.dll"), ClmBeta);
        Check((string)loneAnswer["Decision"] == "Unchanged" && loneAnswer["Path"] == null,
            "LoadoutManagerBeta without its LoadoutSelector is not adapted on its own: " + Show(loneAnswer));

    AfterClm:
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

        // The default branch, 0.9.3-261116 (5e9d1a19), is the build the PLA
        // pack is made for and not one MNO adapts anything on: asked there,
        // the four claimed plugins load as their author published them.
        if (Directory.Exists(planAc)) {
            var other = Activator.CreateInstance(type);
            string otherCache = Path.Combine(scratch, "cache-default-branch");
            Directory.CreateDirectory(otherCache);
            begin.Invoke(other, new object[] { new Dictionary<string, object> {
                ["GameManagedPath"] = managed, ["NativeModuleSha256"] = "5e9d1a19fb48fefdc1647eeab028021085dc3f34d6151591ec2c6865503a8b44",
                ["CacheRoot"] = otherCache, ["ContractVersion"] = 1,
                ["LoadedAssemblyNames"] = new[] { "BepInEx", "0Harmony", "Mono.Cecil", "Seapower-Scripts", "UnityEngine.CoreModule", "SeaPowerKeel" },
            } });
            Check(!(bool)type.GetProperty("BuildMatches").GetValue(other), "the default branch is not a build MNO adapts on");
            foreach (var x in PlanAc) {
                string dll = Path.Combine(planAc, x.File);
                var answer = (IReadOnlyDictionary<string, object>)prepare.Invoke(other, new object[] { new Dictionary<string, object> {
                    ["OriginalPath"] = dll, ["Sha256OfOriginal"] = x.Sha, ["Claimed"] = true,
                    ["FolderPath"] = planAc, ["FolderLabel"] = "3789188689" } });
                Check((string)answer["Decision"] == "Unchanged" && answer["Path"] == null && ((string)answer["Reason"]).Contains("loads as published"),
                    x.File + " loads as published on the default branch: " + Show(answer));
            }
            // The pass keeps its own timing note in the cache folder; no image goes there.
            Check((int)type.GetProperty("CacheWrites").GetValue(other) == 0 && !Directory.EnumerateDirectories(otherCache).Any()
                && !Directory.EnumerateFiles(otherCache, "*.dll", SearchOption.AllDirectories).Any(), "and no image is written for it");
        }

        Console.WriteLine("MNO Loader Keel review checks: " + (checks - failures) + "/" + checks + (failures == 0 ? " checks passed" : ""));
        return failures == 0 ? 0 : 1;
    }
}
