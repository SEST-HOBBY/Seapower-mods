// Keel flavour tests for the SEST beta mods (SEST.RuntimeFixes,
// SEST.ContactsFix, SEST.IdentifyDataPaths), as build-keel-mods.sh builds
// them. Each image is read with Cecil only; nothing in it runs.
//
//   mono KeelModTests.exe <Keel mods folder> <MNO build folder> <fork AnchorChain.dll> <references folder>
//       <fork-flavour mods folder> <R16 candidate folder> <scratch folder> <MNO cache folder> [Anchor Chain 1.1.0 image]
//
// The fork-flavour mods folder holds the same three mods built from the
// unchanged sources against the fork's AnchorChain.dll with the same
// compiler (run-tests.sh builds them). The R16 candidate folder is
// integration/beta-feature-parity/candidates/R16-20261125. The MNO cache
// folder holds the images MNO Loader adapted in a PreparerTests pass (its
// CacheRoot); their Anchor Chain and bridge references are checked again
// here, against each Anchor Chain a Keel game can bind. The last argument
// is Keel's bundled Anchor Chain 1.1.0 (lib/AnchorChain.keel.bin in a Keel
// source checkout); without it the 1.1.0 checks are reported as not run.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class KeelModTests
{
    const string Build = "ea653e49632dbaaad16d33b9c51d79b3eec420e7c41954dbcd09d19157beb65a";
    const string Workshop130 = "c92dd936146933dc9bd31f86a2eb263b3686ac9dc9d3d5e4cb597dcf6b3940e4";
    const string Keel110 = "e272811050698640a8936834363da91769dbc83e017637e3629c21bca6bea764";
    const string CompatGuid = "io.github.sest-hobby.mno-compat";
    static readonly string[] Mods = { "SEST.RuntimeFixes", "SEST.ContactsFix", "SEST.IdentifyDataPaths" };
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

    static string Scope(MemberReference member)
    {
        TypeReference type = member as TypeReference ?? member.DeclaringType;
        while (type.DeclaringType != null) type = type.DeclaringType;
        if (type is TypeSpecification spec) return Scope(spec.ElementType);
        return type.Scope is AssemblyNameReference name ? name.Name : type.Scope is ModuleDefinition module ? module.Assembly.Name.Name : type.Scope?.Name;
    }

    static ModuleDefinition Read(string path, params string[] folders)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (string d in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(d);
        foreach (string folder in folders) resolver.AddSearchDirectory(folder);
        return ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver });
    }

    static HashSet<string> TypeNames(string path)
    {
        using var module = ModuleDefinition.ReadModule(path);
        return new HashSet<string>(module.GetTypes().Select(t => t.FullName));
    }

    static CustomAttribute Attr(ICustomAttributeProvider p, string name) => p.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == name);

    static bool Implements(TypeDefinition type, string name)
    {
        for (var t = type; t != null; t = t.BaseType?.Resolve())
            if (t.Interfaces.Any(i => i.InterfaceType.FullName == name)) return true;
        return false;
    }

    static bool Inherits(TypeDefinition type, string name)
    {
        try { for (var b = type.BaseType; b != null; b = b.Resolve()?.BaseType) if (b.FullName == name) return true; }
        catch (AssemblyResolutionException) { }
        return false;
    }

    static bool Exported(TypeDefinition t)
    {
        for (; t != null; t = t.DeclaringType) {
            if (t.DeclaringType == null) return t.IsPublic;
            if (!t.IsNestedPublic) return false;
        }
        return true;
    }

    static string Arg(CustomAttributeArgument a) => a.Value is CustomAttributeArgument[] items
        ? "[" + String.Join(",", items.Select(Arg)) + "]" : a.Value == null ? "null" : a.Value.ToString();

    static string Args(CustomAttribute a) => String.Join("|", a.ConstructorArguments.Select(Arg));

    // Keel's scanner: a public, non-abstract class with [ACPlugin] that
    // implements AnchorChain.IAnchorChainMod, or a class with [BepInPlugin]
    // that derives from BaseUnityPlugin.
    static List<TypeDefinition> AcEntries(ModuleDefinition m) => m.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && Attr(t, "AnchorChain.ACPlugin") != null && Implements(t, "AnchorChain.IAnchorChainMod")).ToList();

    static List<TypeDefinition> BepEntries(ModuleDefinition m) => m.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && Attr(t, "BepInEx.BepInPlugin") != null && Inherits(t, "BepInEx.BaseUnityPlugin")).ToList();

    static string Operand(object o, string forkRuntime, string keelRuntime)
    {
        switch (o) {
            case null: return "";
            case Instruction i: return "@" + i.Offset;
            case Instruction[] many: return String.Join(",", many.Select(i => "@" + i.Offset));
            case VariableDefinition v: return "v" + v.Index;
            case ParameterDefinition p: return "p" + p.Index;
            case MemberReference m: return m.FullName;
            case string s: return s == forkRuntime ? "<runtime hash>" : s == keelRuntime ? "<runtime hash>" : "\"" + s + "\"";
            default: return o.ToString();
        }
    }

    static int Main(string[] args)
    {
        string keel = Path.GetFullPath(args[0]), mno = Path.GetFullPath(args[1]), forkDll = Path.GetFullPath(args[2]);
        string refs = Path.GetFullPath(args[3]), forkMods = Path.GetFullPath(args[4]), r16 = Path.GetFullPath(args[5]);
        string scratch = Path.GetFullPath(args[6]);
        string cacheRoot = Path.GetFullPath(args[7]);
        string ac110 = args.Length > 8 ? Path.GetFullPath(args[8]) : null;
        string managed = Path.Combine(refs, "managed"), core = Path.Combine(refs, "bepinex", "core");
        string workshop = Path.Combine(refs, "workshop", "library-1");
        string ac130 = Path.Combine(workshop, "3380210757", "AnchorChain.dll");
        if (Directory.Exists(scratch)) Directory.Delete(scratch, true);

        // Each Anchor Chain a Keel game can bind, alone in a folder as AnchorChain.dll.
        Check(Sha(ac130) == Workshop130, "the captured Workshop Anchor Chain is 1.3.0 (c92dd936)");
        var anchors = new List<(string Label, string Folder)>();
        string Place(string label, string source) {
            string folder = Path.Combine(scratch, "anchor-" + label);
            Directory.CreateDirectory(folder);
            File.Copy(source, Path.Combine(folder, "AnchorChain.dll"));
            return folder;
        }
        anchors.Add(("Workshop 1.3.0", Place("1.3.0", ac130)));
        if (ac110 != null && File.Exists(ac110)) {
            Check(Sha(ac110) == Keel110, "Keel's bundled Anchor Chain is 1.1.0 (e2728110)");
            anchors.Add(("Keel bundled 1.1.0", Place("1.1.0", ac110)));
        }
        else Console.WriteLine("NOT RUN: no Keel bundled Anchor Chain 1.1.0 given; the 1.1.0 checks did not run");

        // The fork-only types: in the fork's AnchorChain.dll, in no Anchor Chain release here.
        var released = new HashSet<string>(anchors.SelectMany(a => TypeNames(Path.Combine(a.Folder, "AnchorChain.dll"))));
        var forkOnly = new HashSet<string>(TypeNames(forkDll).Where(t => !released.Contains(t)));
        Check(forkOnly.Contains("AnchorChain.BetaAssemblyPolicy") && forkOnly.Contains("AnchorChain.BetaCompatibilityCalls"),
            "the fork-only set holds BetaAssemblyPolicy and BetaCompatibilityCalls (" + forkOnly.Count + " fork-only types)");
        Check(forkOnly.Count > 2, "the fork-only set holds the fork's other types too (" + forkOnly.Count + ")");
        var gameNames = new HashSet<string>(Directory.GetFiles(managed, "*.dll").Concat(Directory.GetFiles(core, "*.dll")).Select(Path.GetFileNameWithoutExtension));

        // MNO Compat: the plugin the mods depend on, as Keel's scanner finds it.
        string compatPath = Path.Combine(mno, "MNO.Compat.dll");
        string compatVersion = null;
        using (var compat = Read(compatPath, managed, core)) {
            var entries = BepEntries(compat);
            Check(entries.Count == 1 && Exported(entries[0]), "MNO.Compat has one public BepInEx entry (Keel starts it from the MNO Loader folder)");
            var bep = entries.Count == 1 ? Attr(entries[0], "BepInEx.BepInPlugin") : null;
            Check(bep != null && (string)bep.ConstructorArguments[0].Value == CompatGuid, "MNO Compat's GUID is " + CompatGuid);
            compatVersion = bep == null ? null : (string)bep.ConstructorArguments[2].Value;
            Check(compatVersion == "1.0.0", "MNO Compat's plugin version is 1.0.0: " + compatVersion);
            Check(compat.Types.Any(t => t.FullName == "MNO.Compat.Paths" && t.IsPublic && t.Methods.Any(m => m.Name == "OriginalLocation" && m.IsPublic && m.IsStatic)),
                "MNO.Compat.Paths.OriginalLocation is public static");
        }
        string keelReceipt = File.ReadAllText(Path.Combine(keel, "build-receipt.json"));
        Check(keelReceipt.Contains("\"mno_compat_sha256\": \"" + Sha(compatPath) + "\""), "the Keel mods were built against this MNO.Compat.dll");

        string forkRuntime = Sha(Path.Combine(forkMods, "SEST.RuntimeFixes.dll")), keelRuntime = Sha(Path.Combine(keel, "SEST.RuntimeFixes.dll"));
        foreach (string mod in Mods) {
            string path = Path.Combine(keel, mod + ".dll"), forkPath = Path.Combine(forkMods, mod + ".dll"), r16Path = Path.Combine(r16, mod + ".dll");
            Check(File.Exists(path) && File.Exists(forkPath) && File.Exists(r16Path), mod + ": Keel, fork-flavour and R16 images are present");
            Check(keelReceipt.Contains("\"" + mod + ".dll\": \"" + Sha(path) + "\""), mod + " matches its Keel build receipt");
            using var m = Read(path, managed, core, mno, anchors[0].Folder);
            using var fork = Read(forkPath, managed, core, Path.GetDirectoryName(forkDll));
            using var shipped = ModuleDefinition.ReadModule(r16Path);

            // 1. Name and version as R16.
            Check(m.Assembly.Name.Name == mod && m.Assembly.Name.Version == shipped.Assembly.Name.Version, mod + " keeps R16's assembly name and version " + shipped.Assembly.Name.Version);

            // 2. References: R16's, plus MNO.Compat, with Anchor Chain 1.3.0 for the fork's 1.1.0.
            var refNames = m.AssemblyReferences.Select(r => r.Name).ToList();
            var shippedNames = shipped.AssemblyReferences.Select(r => r.Name).ToList();
            Check(new HashSet<string>(refNames).SetEquals(shippedNames.Append("MNO.Compat")), mod + " references R16's assemblies plus MNO.Compat: " + String.Join(", ", refNames));
            Check(refNames.All(n => gameNames.Contains(n) || n == "AnchorChain" || n == "MNO.Compat"), mod + " references only the game, BepInEx core, AnchorChain and MNO.Compat");
            Check(!refNames.Contains("AnchorChain.Preloader") && !refNames.Contains("MNO.Preparer") && !refNames.Contains("SeaPowerKeel"),
                mod + " references neither AnchorChain.Preloader, MNO.Preparer nor Keel");
            var acRef = m.AssemblyReferences.Where(r => r.Name == "AnchorChain").ToList();
            Check(acRef.Count == 1 && acRef[0].Version == new Version(1, 3, 0, 0) && acRef[0].PublicKeyToken.Length == 0,
                mod + " references AnchorChain 1.3.0.0 once, without a public key: " + String.Join(", ", acRef.Select(r => r.FullName)));

            // 3. No fork-only type, by reference, by member, or by name in a string.
            var typeRefs = m.GetTypeReferences().ToList();
            var memberRefs = m.GetMemberReferences().ToList();
            Check(!typeRefs.Any(t => forkOnly.Contains(t.FullName)), mod + " has no type reference to a fork-only type: " +
                String.Join(", ", typeRefs.Where(t => forkOnly.Contains(t.FullName)).Select(t => t.FullName)));
            Check(!memberRefs.Any(r => forkOnly.Contains(r.DeclaringType.FullName) && !(r.DeclaringType.Resolve()?.Module == m)),
                mod + " has no member reference into a fork-only type outside itself");
            var acTypes = typeRefs.Where(t => Scope(t) == "AnchorChain").Select(t => t.FullName).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            Check(acTypes.All(t => new[] { "AnchorChain.ACPlugin", "AnchorChain.ACDependency", "AnchorChain.IAnchorChainMod" }.Contains(t)),
                mod + " names only ACPlugin, ACDependency and IAnchorChainMod from Anchor Chain: " + String.Join(", ", acTypes));
            var strings = m.GetTypes().SelectMany(t => t.Methods).Where(x => x.HasBody).SelectMany(x => x.Body.Instructions)
                .Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToList();
            Check(!strings.Any(s => s.Contains("BetaAssemblyPolicy") || s.Contains("BetaCompatibilityCalls") || s.Contains("SEST-BetaAnchorChain")),
                mod + " names no fork type or fork payload folder in a string");

            // 4. Every type and member resolves, against each Anchor Chain a Keel game can bind.
            foreach (var (label, folder) in anchors) {
                using var image = Read(path, managed, core, mno, folder);
                var bad = new List<string>();
                foreach (var t in image.GetTypeReferences()) {
                    TypeDefinition d = null;
                    try { d = t.Resolve(); } catch (Exception) { }
                    if (d == null) bad.Add(t.FullName);
                    else if (Scope(t) == "AnchorChain" && d.Module.FileName != Path.Combine(folder, "AnchorChain.dll")) bad.Add(t.FullName + " (resolved elsewhere)");
                }
                int members = 0;
                foreach (var r in image.GetMemberReferences()) {
                    // Get, Set, Address and .ctor of a multi-dimensional array are
                    // made by the runtime; there is no definition to resolve to.
                    if (r.DeclaringType is ArrayType array && !array.IsVector) continue;
                    members++;
                    IMemberDefinition d = null;
                    try { d = r.Resolve(); } catch (Exception) { }
                    if (d == null) bad.Add(r.FullName);
                }
                Check(bad.Count == 0, mod + " resolves every type and member (" + members + " members) against the game, BepInEx core, MNO.Compat and " + label + ": " + String.Join("; ", bad.Take(5)));
            }

            // 5. The R16 image, as a control: it does name the fork, and does not resolve without it.
            Check(shipped.GetMemberReferences().Any(r => r.DeclaringType.FullName == "AnchorChain.BetaAssemblyPolicy" && Scope(r) == "AnchorChain"),
                mod + " (R16) calls [AnchorChain]BetaAssemblyPolicy, which the test detects");
            using (var control = Read(r16Path, managed, core, mno, anchors[0].Folder))
                Check(control.GetMemberReferences().Any(r => { try { return r.Resolve() == null; } catch (Exception) { return true; } }),
                    mod + " (R16) does not resolve against Workshop Anchor Chain 1.3.0, so the resolve check can fail");

            // 6. The shim: internal, one method, and it hands the call to MNO.Compat.
            var shim = m.Types.SingleOrDefault(t => t.FullName == "AnchorChain.BetaAssemblyPolicy");
            Check(shim != null && shim.IsNotPublic && shim.IsAbstract && shim.IsSealed, mod + " carries the internal static shim AnchorChain.BetaAssemblyPolicy");
            var located = shim?.Methods.Where(x => x.Name != ".cctor").ToList() ?? new List<MethodDefinition>();
            Check(located.Count == 1 && located[0].Name == "OriginalLocation" && located[0].IsAssembly && located[0].IsStatic, mod + " shim has only OriginalLocation, internal static");
            var calls = located.Count == 1 ? located[0].Body.Instructions.Where(i => i.Operand is MethodReference).Select(i => (MethodReference)i.Operand).ToList() : new List<MethodReference>();
            Check(calls.Count == 1 && calls[0].FullName == "System.String MNO.Compat.Paths::OriginalLocation(System.Reflection.Assembly)" && Scope(calls[0]) == "MNO.Compat",
                mod + " shim calls [MNO.Compat]MNO.Compat.Paths::OriginalLocation and nothing else");
            int shimCalls = m.GetTypes().Where(t => t != shim).SelectMany(t => t.Methods).Where(x => x.HasBody).SelectMany(x => x.Body.Instructions)
                .Count(i => i.Operand is MethodReference r && r.DeclaringType.FullName == "AnchorChain.BetaAssemblyPolicy" && r.Name == "OriginalLocation");
            int r16Calls = shipped.GetTypes().SelectMany(t => t.Methods).Where(x => x.HasBody).SelectMany(x => x.Body.Instructions)
                .Count(i => i.Operand is MethodReference r && r.DeclaringType.FullName == "AnchorChain.BetaAssemblyPolicy" && r.Name == "OriginalLocation");
            Check(shimCalls == r16Calls && shimCalls > 0, mod + " calls the shim at every site where R16 called the fork (" + shimCalls + " / " + r16Calls + ")");

            // 7. The same code as the fork flavour, method by method, built from the
            // unchanged sources by the same compiler; only the shim is new.
            var keelTypes = m.GetTypes().Where(t => t != shim).ToDictionary(t => t.FullName);
            var forkTypes = fork.GetTypes().ToDictionary(t => t.FullName);
            Check(new HashSet<string>(keelTypes.Keys).SetEquals(forkTypes.Keys), mod + " defines the fork flavour's types plus the shim (" + keelTypes.Count + " / " + forkTypes.Count + ")");
            var r16Types = new HashSet<string>(shipped.GetTypes().Select(t => t.FullName));
            Check(r16Types.SetEquals(forkTypes.Keys), mod + " fork flavour from this compiler has R16's types (" + forkTypes.Count + " / " + r16Types.Count + ")");
            int compared = 0; var differ = new List<string>();
            foreach (var pair in forkTypes) {
                if (!keelTypes.TryGetValue(pair.Key, out var mine)) continue;
                var theirs = pair.Value.Methods.ToDictionary(x => x.FullName);
                var ours = mine.Methods.ToDictionary(x => x.FullName);
                if (!new HashSet<string>(theirs.Keys).SetEquals(ours.Keys)) { differ.Add(pair.Key + " methods"); continue; }
                if (!pair.Value.Fields.Select(f => f.FullName + "=" + f.Constant).SequenceEqual(mine.Fields.Select(f => f.FullName + "=" + f.Constant))) {
                    var a = pair.Value.Fields.Select(f => f.FullName + "=" + (f.Constant as string == forkRuntime ? keelRuntime : f.Constant)).ToList();
                    if (!a.SequenceEqual(mine.Fields.Select(f => f.FullName + "=" + f.Constant))) differ.Add(pair.Key + " fields");
                }
                foreach (var x in theirs) {
                    var y = ours[x.Key];
                    if (x.Value.HasBody != y.HasBody) { differ.Add(x.Key + " body"); continue; }
                    if (!x.Value.HasBody) continue;
                    compared++;
                    var a = x.Value.Body.Instructions.Select(i => i.Offset + " " + i.OpCode + " " + Operand(i.Operand, forkRuntime, keelRuntime));
                    var b = y.Body.Instructions.Select(i => i.Offset + " " + i.OpCode + " " + Operand(i.Operand, forkRuntime, keelRuntime));
                    if (!a.SequenceEqual(b)) differ.Add(x.Key);
                }
                var attrsA = pair.Value.CustomAttributes.Select(c => c.AttributeType.FullName + "(" + Args(c) + ")").ToList();
                var attrsB = mine.CustomAttributes.Where(c => c.AttributeType.FullName != "AnchorChain.ACDependency").Select(c => c.AttributeType.FullName + "(" + Args(c) + ")").ToList();
                if (!attrsA.SequenceEqual(attrsB)) differ.Add(pair.Key + " attributes");
            }
            Check(differ.Count == 0 && compared > 0, mod + " has the fork flavour's IL in all " + compared + " method bodies: " + String.Join("; ", differ.Take(5)));
            Check(m.Assembly.CustomAttributes.Select(c => c.AttributeType.FullName + "(" + Args(c) + ")")
                .SequenceEqual(fork.Assembly.CustomAttributes.Select(c => c.AttributeType.FullName + "(" + Args(c) + ")")), mod + " has the fork flavour's assembly attributes");
            if (mod != "SEST.RuntimeFixes") {
                var pin = m.GetTypes().SelectMany(t => t.Fields).SingleOrDefault(f => f.Name == "RuntimeSha256");
                Check(pin != null && (string)pin.Constant == keelRuntime, mod + " pins the Keel flavour's SEST.RuntimeFixes.dll " + keelRuntime.Substring(0, 8));
            }

            // 8. Keel finds it as an Anchor Chain plugin, with the dependency on MNO Compat.
            var ac = AcEntries(m);
            Check(ac.Count == 1 && Exported(ac[0]), mod + " has one public Anchor Chain entry (Keel starts it)");
            Check(BepEntries(m).Count == 0 && !m.GetTypes().Any(t => Attr(t, "BepInEx.BepInPlugin") != null), mod + " has no BepInEx entry");
            var r16Entry = AcEntries(shipped).Single();
            if (ac.Count == 1) {
                Check(ac[0].FullName == r16Entry.FullName && Args(Attr(ac[0], "AnchorChain.ACPlugin")) == Args(Attr(r16Entry, "AnchorChain.ACPlugin")),
                    mod + " keeps R16's [ACPlugin] (" + Args(Attr(ac[0], "AnchorChain.ACPlugin")) + ")");
                var deps = ac[0].CustomAttributes.Where(c => c.AttributeType.FullName == "AnchorChain.ACDependency").ToList();
                Check(deps.Count == 1 && Args(deps[0]) == CompatGuid + "|1.0.0|null", mod + " declares [ACDependency(\"" + CompatGuid + "\", \"1.0.0\", null)]: " + String.Join(" ", deps.Select(Args)));
                Check(r16Entry.CustomAttributes.All(c => c.AttributeType.FullName != "AnchorChain.ACDependency"), mod + " (R16) declares no ACDependency, so the line is the Keel flavour's only addition");
                // Keel's Dependency.Accepts: Min <= version (Max null), with Keel's ParseVersion of "1.0.0".
                Check(compatVersion != null && new Version(compatVersion) >= new Version(1, 0, 0), mod + " dependency is met by MNO Compat " + compatVersion);
                Check(Attr(ac[0], "AnchorChain.ACIncompatibility") == null && Attr(ac[0], "AnchorChain.ACConfig") == null, mod + " declares no ACIncompatibility or ACConfig");
            }
        }

        // 9. MNO Loader's own DLLs name no Anchor Chain assembly and resolve without it.
        foreach (string own in new[] { "MNO.Compat.dll", "MNO.Preparer.dll" }) {
            using var image = Read(Path.Combine(mno, own), managed, core, mno);
            Check(image.AssemblyReferences.All(r => r.Name != "AnchorChain" && r.Name != "AnchorChain.Preloader"), own + " references no Anchor Chain assembly");
            var bad = image.GetTypeReferences().Where(t => { try { return t.Resolve() == null; } catch (Exception) { return true; } }).Select(t => t.FullName)
                .Concat(image.GetMemberReferences().Where(r => !(r.DeclaringType is ArrayType a && !a.IsVector))
                    .Where(r => { try { return r.Resolve() == null; } catch (Exception) { return true; } }).Select(r => r.FullName)).ToList();
            Check(bad.Count == 0, own + " resolves every type and member against the game, BepInEx core and MNO Loader: " + String.Join("; ", bad.Take(5)));
        }

        // 10. The adapted images again (every Use and LoadFirst image of a
        // PreparerTests pass): what they take from Anchor Chain is in each
        // Anchor Chain a Keel game can bind, and every bridge is in MNO.Compat.
        var cached = Directory.Exists(cacheRoot) ? Directory.GetFiles(cacheRoot, "*.dll", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).ToList() : new List<string>();
        Check(cached.Count == 13, "the MNO cache holds the 13 adapted images: 12 Use and the LoadFirst companion (" + cached.Count + ")");
        foreach (string image in cached) {
            string name = Path.GetFileNameWithoutExtension(image);
            foreach (var (label, folder) in anchors) {
                using var m = Read(image, managed, core, mno, folder);
                var fromAnchor = m.GetTypeReferences().Where(t => Scope(t) == "AnchorChain").ToList();
                Check(!fromAnchor.Any(t => forkOnly.Contains(t.FullName)), name + " (adapted) names no fork-only type in AnchorChain");
                var bad = new List<string>();
                foreach (var t in fromAnchor) { TypeDefinition d = null; try { d = t.Resolve(); } catch (Exception) { } if (d == null) bad.Add(t.FullName); }
                int bridges = 0;
                foreach (var r in m.GetMemberReferences()) {
                    string scope = Scope(r);
                    if (scope != "AnchorChain" && scope != "MNO.Compat") continue;
                    if (scope == "MNO.Compat") bridges++;
                    IMemberDefinition d = null; try { d = r.Resolve(); } catch (Exception) { }
                    if (d == null) bad.Add(r.FullName);
                    else if (scope == "MNO.Compat" && Path.GetFileName(((MemberReference)d).Module.FileName) != "MNO.Compat.dll") bad.Add(r.FullName + " (outside MNO.Compat)");
                }
                Console.WriteLine("adapted " + name + " against " + label + ": " + fromAnchor.Count + " Anchor Chain type references, " + bridges + " MNO.Compat member references");
                Check(bad.Count == 0, name + " (adapted) resolves its Anchor Chain and MNO.Compat references (" + bridges + " bridge calls) against " + label + ": " + String.Join("; ", bad.Take(5)));
                Check(m.GetTypeReferences().Where(t => forkOnly.Contains(t.FullName)).All(t => Scope(t) == "MNO.Compat"),
                    name + " (adapted) takes fork-named types only from MNO.Compat");
            }
        }

        // 11. Other SEST Anchor Chain plugins R16 installs: SEST.MenuBackground (unchanged by R16).
        string menu = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(r16))), "dist", "SEST_Integration", "plugins", "SEST.MenuBackground.dll");
        menu = Path.GetFullPath(menu);
        Check(File.Exists(menu), "the pack's SEST.MenuBackground.dll is present: " + menu);
        if (File.Exists(menu)) foreach (var (label, folder) in anchors) {
            using var image = Read(menu, managed, core, folder);
            Check(!image.GetTypeReferences().Any(t => forkOnly.Contains(t.FullName)), "SEST.MenuBackground names no fork-only type");
            var bad = image.GetTypeReferences().Where(t => { try { return t.Resolve() == null; } catch (Exception) { return true; } }).Select(t => t.FullName)
                .Concat(image.GetMemberReferences().Where(r => { try { return r.Resolve() == null; } catch (Exception) { return true; } }).Select(r => r.FullName)).ToList();
            Check(bad.Count == 0, "SEST.MenuBackground resolves against " + label + ": " + String.Join("; ", bad.Take(5)));
            Check(AcEntries(image).Count(Exported) == 1, "SEST.MenuBackground is a public Anchor Chain plugin Keel finds");
        }

        Console.WriteLine("Keel flavour checks: " + checks + " run, " + failures + " failed.");
        return failures == 0 ? 0 : 1;
    }
}
