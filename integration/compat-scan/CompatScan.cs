// MNO compatibility scan: reads every code mod (DLL) of a capture against the
// game assembly it was captured with, and reports, per Workshop item and
// across all of them:
//
//   1. what the DLL is (assembly, SHA-256, BepInEx / Anchor Chain / Keel entry
//      points, Harmony flavour);
//   2. every Harmony patch it declares with attributes ([HarmonyPatch] on the
//      class and the method, Prefix/Postfix/Transpiler/Finalizer by name or
//      by [HarmonyPrefix]-style attribute), and whether a prefix can skip the
//      original (it returns bool);
//   3. every game member it looks up by name in IL (AccessTools.Method,
//      Type.GetMethod, AccessTools.Field ... with a ldtoken type and a ldstr
//      name), which is how manual Harmony.Patch calls and most reflection reach
//      the game; and whether that name still exists on that type;
//   4. every compiled reference into Seapower-Scripts that no longer resolves
//      against the captured game (a MissingMethodException / MissingField /
//      TypeLoad waiting to happen), which is what Keel and MNO Loader check
//      at start, here for all mods at once and before anyone plays;
//   5. the overlap matrix: every game method two or more Workshop items patch,
//      with the patch kinds, so a skipping prefix in one mod beside a postfix
//      in another is visible before it becomes a bug report.
//
// Only reads. Nothing in the game, the Workshop or the capture changes.
//
//   mono CompatScan.exe --game <managed dir> --out <dir> [--ref <dir>]... [--label <text>] <root>...
//
// --ref adds a folder to search for the mods' own dependencies (the capture's
// references/bepinex/core for 0Harmony and BepInEx).
//
// A root holds one folder per Workshop item (its id), each with that item's
// DLLs anywhere below it (the capture's references/workshop/library-1 layout).
// Third-party runtime libraries (Harmony, Cecil, MonoMod) are skipped.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class CompatScan
{
    private static readonly string[] Skip = { "0Harmony", "0Harmony20", "HarmonyXInterop", "Mono.Cecil", "Mono.Cecil.Mdb", "Mono.Cecil.Pdb",
        "Mono.Cecil.Rocks", "MonoMod.RuntimeDetour", "MonoMod.Utils", "MonoMod.Backports", "MonoMod.ILHelpers", "MonoMod.Core", "BepInEx",
        "BepInEx.Harmony", "BepInEx.Preloader", "Newtonsoft.Json", "System.Runtime.CompilerServices.Unsafe" };
    private static readonly string[] GameScopes = { "Seapower-Scripts" };
    private static readonly HashSet<string> LookupCalls = new HashSet<string>(StringComparer.Ordinal) {
        "HarmonyLib.AccessTools::Method", "HarmonyLib.AccessTools::DeclaredMethod", "HarmonyLib.AccessTools::PropertyGetter",
        "HarmonyLib.AccessTools::PropertySetter", "HarmonyLib.AccessTools::DeclaredPropertyGetter", "HarmonyLib.AccessTools::DeclaredPropertySetter",
        "HarmonyLib.AccessTools::Field", "HarmonyLib.AccessTools::DeclaredField", "HarmonyLib.AccessTools::Property", "HarmonyLib.AccessTools::DeclaredProperty",
        "HarmonyLib.AccessTools::FieldRefAccess", "HarmonyLib.AccessTools::StaticFieldRefAccess", "HarmonyLib.AccessTools::Constructor",
        "System.Type::GetMethod", "System.Type::GetField", "System.Type::GetProperty", "System.Type::GetMethods", "System.Type::GetMember",
        "HarmonyLib.Traverse::Field", "HarmonyLib.Traverse::Method", "HarmonyLib.Traverse::Property" };

    internal sealed class Patch
    {
        public string Item, Dll, Target, Kind, Via; public bool CanSkip; public int Priority;
    }
    internal sealed class Lookup
    {
        public string Item, Dll, Type, Name, Call, Status;
    }
    internal sealed class Missing
    {
        public string Item, Dll, Member, Kind, UsedIn = "";
    }
    internal sealed class Module
    {
        public string Item, Dll, Assembly, Sha, Entry = "", Harmony = "", Keel = "";
        public int Patches, Lookups, LookupsMissing, MissingRefs;
        public bool Manual;
    }

    private static readonly List<Patch> patches = new List<Patch>();
    private static readonly List<Lookup> lookups = new List<Lookup>();
    private static readonly List<Missing> missing = new List<Missing>();
    private static readonly List<Module> modules = new List<Module>();
    private static ModuleDefinition game;
    private static readonly Dictionary<string, TypeDefinition> gameTypes = new Dictionary<string, TypeDefinition>(StringComparer.Ordinal);

    private static int Main(string[] args)
    {
        string gameDir = null, outDir = null, label = "";
        var roots = new List<string>();
        var refDirs = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--game") gameDir = args[++i];
            else if (args[i] == "--out") outDir = args[++i];
            else if (args[i] == "--label") label = args[++i];
            else if (args[i] == "--ref") refDirs.Add(args[++i]);
            else roots.Add(args[i]);
        }
        if (gameDir == null || outDir == null || roots.Count == 0)
        {
            Console.Error.WriteLine("usage: CompatScan.exe --game <managed dir> --out <dir> [--ref <dir>]... [--label <text>] <root>...");
            return 2;
        }
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(gameDir);
        foreach (string d in refDirs) resolver.AddSearchDirectory(d);
        var rp = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false };
        string gamePath = Path.Combine(gameDir, "Seapower-Scripts.dll");
        game = ModuleDefinition.ReadModule(gamePath, rp);
        foreach (var t in AllTypes(game.Types)) gameTypes[t.FullName] = t;

        foreach (string root in roots)
            foreach (string dir in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal))
            {
                string item = Path.GetFileName(dir);
                foreach (string dll in Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories).OrderBy(d => d, StringComparer.Ordinal))
                {
                    if (Skip.Contains(Path.GetFileNameWithoutExtension(dll), StringComparer.OrdinalIgnoreCase)) continue;
                    try { ScanDll(item, dll, root, rp); }
                    catch (Exception e) { Console.Error.WriteLine("skip " + dll + ": " + e.GetType().Name + ": " + e.Message); }
                }
            }
        Directory.CreateDirectory(outDir);
        WriteTsv(Path.Combine(outDir, "modules.tsv"), "item\tdll\tassembly\tsha256\tentry\tharmony\tkeel\tattribute_patches\tmanual_patching\tname_lookups\tname_lookups_missing\tmissing_refs",
            modules.Select(m => string.Join("\t", m.Item, m.Dll, m.Assembly, m.Sha, m.Entry, m.Harmony, m.Keel, m.Patches, m.Manual ? "yes" : "no", m.Lookups, m.LookupsMissing, m.MissingRefs)));
        WriteTsv(Path.Combine(outDir, "patches.tsv"), "target\titem\tdll\tkind\tcan_skip_original\tpriority\tvia",
            patches.OrderBy(p => p.Target, StringComparer.Ordinal).ThenBy(p => p.Item).Select(p => string.Join("\t", p.Target, p.Item, p.Dll, p.Kind, p.CanSkip ? "yes" : "no", p.Priority, p.Via)));
        WriteTsv(Path.Combine(outDir, "lookups.tsv"), "type\tname\titem\tdll\tcall\tstatus",
            lookups.OrderBy(l => l.Type, StringComparer.Ordinal).ThenBy(l => l.Name, StringComparer.Ordinal).Select(l => string.Join("\t", l.Type, l.Name, l.Item, l.Dll, l.Call, l.Status)));
        WriteTsv(Path.Combine(outDir, "missing-refs.tsv"), "item\tdll\tkind\tmember\tused_in",
            missing.OrderBy(m => m.Item).ThenBy(m => m.Member, StringComparer.Ordinal).Select(m => string.Join("\t", m.Item, m.Dll, m.Kind, m.Member, m.UsedIn)));
        WriteReport(Path.Combine(outDir, "COMPAT-SCAN.md"), label, gamePath);
        Console.WriteLine("modules " + modules.Count + ", attribute patches " + patches.Count + ", name lookups " + lookups.Count + ", missing refs " + missing.Count);
        return 0;
    }

    private static IEnumerable<TypeDefinition> AllTypes(IEnumerable<TypeDefinition> types)
    {
        foreach (var t in types)
        {
            yield return t;
            foreach (var n in AllTypes(t.NestedTypes)) yield return n;
        }
    }

    private static string Sha(string path)
    {
        using (var s = File.OpenRead(path)) using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
    }

    private static void ScanDll(string item, string path, string root, ReaderParameters rp)
    {
        var module = ModuleDefinition.ReadModule(path, rp);
        string rel = Path.GetFileName(path);
        var mod = new Module { Item = item, Dll = rel, Assembly = module.Assembly.Name.Name + " " + module.Assembly.Name.Version, Sha = Sha(path) };
        modules.Add(mod);
        var refs = module.AssemblyReferences.Select(a => a.Name).ToList();
        mod.Harmony = refs.Contains("0Harmony") ? "HarmonyX/Harmony2 (0Harmony " + module.AssemblyReferences.First(a => a.Name == "0Harmony").Version + ")" : refs.Contains("Harmony") ? "Harmony1" : "";
        foreach (var ca in module.Assembly.CustomAttributes.Where(c => c.AttributeType.Name == "AssemblyMetadataAttribute" && c.ConstructorArguments.Count == 2))
        {
            string k = ca.ConstructorArguments[0].Value as string, v = ca.ConstructorArguments[1].Value as string;
            if (k != null && k.StartsWith("Keel.", StringComparison.Ordinal)) mod.Keel += (mod.Keel.Length > 0 ? "; " : "") + k + "=" + v;
        }
        var entries = new List<string>();
        foreach (var t in AllTypes(module.Types))
        {
            foreach (var ca in t.CustomAttributes)
            {
                string n = ca.AttributeType.Name;
                if (n == "BepInPlugin" && ca.ConstructorArguments.Count >= 3)
                    entries.Add("BepInEx " + ca.ConstructorArguments[0].Value + " " + ca.ConstructorArguments[2].Value);
                else if (n == "ACPlugin" && ca.ConstructorArguments.Count >= 3)
                    entries.Add("AnchorChain " + ca.ConstructorArguments[0].Value + " " + ca.ConstructorArguments[2].Value);
            }
            if (t.Interfaces.Any(i => i.InterfaceType.Name == "IAnchorChainMod") && !entries.Any(e => e.StartsWith("AnchorChain", StringComparison.Ordinal)))
                entries.Add("AnchorChain " + t.FullName);
        }
        mod.Entry = string.Join("; ", entries);

        // 2. attribute patches
        foreach (var t in AllTypes(module.Types))
        {
            var classAttrs = t.CustomAttributes.Where(IsHarmonyPatch).ToList();
            var classTarget = Target(classAttrs);
            bool classHasPatchAll = classAttrs.Count > 0;
            foreach (var m in t.Methods)
            {
                var mAttrs = m.CustomAttributes.Where(IsHarmonyPatch).ToList();
                string kind = Kind(m);
                if (kind == null) continue;
                if (!classHasPatchAll && mAttrs.Count == 0) continue;
                var mt = Target(mAttrs);
                string type = mt.Type ?? classTarget.Type;
                string name = mt.Name ?? classTarget.Name;
                string mtype = mt.MethodType ?? classTarget.MethodType;
                string targetName;
                bool dynamicTarget = t.Methods.Any(x => x.Name == "TargetMethod" || x.Name == "TargetMethods" || x.CustomAttributes.Any(c => c.AttributeType.Name == "HarmonyTargetMethod" || c.AttributeType.Name == "HarmonyTargetMethods"));
                if (dynamicTarget)
                    targetName = (type ?? "dynamic") + "::<TargetMethod() in " + item + " " + t.FullName + ">";
                else
                {
                    if (mtype == "Getter") name = "get_" + name;
                    else if (mtype == "Setter") name = "set_" + name;
                    else if (mtype == "Constructor") name = ".ctor";
                    else if (mtype == "StaticConstructor") name = ".cctor";
                    targetName = (type ?? "?") + "::" + (name ?? "?");
                }
                int priority = 400;
                foreach (var ca in m.CustomAttributes.Where(c => c.AttributeType.Name == "HarmonyPriority" && c.ConstructorArguments.Count == 1))
                    priority = Convert.ToInt32(ca.ConstructorArguments[0].Value, CultureInfo.InvariantCulture);
                patches.Add(new Patch { Item = item, Dll = rel, Target = targetName, Kind = kind, Priority = priority,
                    CanSkip = kind == "prefix" && m.ReturnType.FullName == "System.Boolean", Via = "attribute" });
                mod.Patches++;
                if (type != null && name != null && !dynamicTarget && gameTypes.TryGetValue(type, out var gt) && !HasMember(gt, name))
                    missing.Add(new Missing { Item = item, Dll = rel, Kind = "patch target", Member = targetName });
            }
        }

        // 3. name lookups (ldtoken T ... ldstr "name" ... call Lookup) and manual Patch calls
        foreach (var t in AllTypes(module.Types))
            foreach (var m in t.Methods.Where(x => x.HasBody))
            {
                TypeReference lastType = null, lookupType = null; string lastString = null; int lastTypeAt = -100, lastStringAt = -100;
                var ins = m.Body.Instructions;
                for (int i = 0; i < ins.Count; i++)
                {
                    var op = ins[i];
                    if (op.OpCode == OpCodes.Ldtoken && op.Operand is TypeReference tr) { lastType = tr; lastTypeAt = i; }
                    else if (op.OpCode == OpCodes.Ldstr)
                    {
                        lastString = (string)op.Operand; lastStringAt = i;
                        // Freeze the receiver before typeof() tokens for parameter types.
                        lookupType = i - lastTypeAt <= 7 ? lastType : null;
                    }
                    else if ((op.OpCode == OpCodes.Call || op.OpCode == OpCodes.Callvirt) && op.Operand is MethodReference mr)
                    {
                        string key = mr.DeclaringType.FullName + "::" + mr.Name;
                        if (key == "HarmonyLib.Harmony::Patch" || key == "HarmonyLib.PatchProcessor::Patch" || key == "Harmony.HarmonyInstance::Patch") mod.Manual = true;
                        if (key == "HarmonyLib.AccessTools::TypeByName" && lastString != null && i - lastStringAt <= 2)
                        {
                            string status = gameTypes.ContainsKey(lastString.Replace('+', '/')) ? "ok" : lastString.StartsWith("SeaPower.", StringComparison.Ordinal) || lastString.StartsWith("SeapowerUI", StringComparison.Ordinal) ? "MISSING" : "other assembly";
                            lookups.Add(new Lookup { Item = item, Dll = rel, Type = lastString, Name = "(type)", Call = "AccessTools.TypeByName", Status = status });
                            mod.Lookups++; if (status == "MISSING") mod.LookupsMissing++;
                        }
                        if (LookupCalls.Contains(key) && lookupType != null && lastString != null &&
                            ((lastStringAt > lastTypeAt && i - lastTypeAt <= 8 && i - lastStringAt <= 6) ||
                             (mr.DeclaringType.FullName == "HarmonyLib.AccessTools" && mr.Parameters.Count >= 3 &&
                              mr.Parameters[0].ParameterType.FullName == "System.Type" && mr.Parameters[1].ParameterType.FullName == "System.String" &&
                              LiteralTypes(ins, lastStringAt + 1, i))))
                        {
                            var baseType = lookupType is GenericInstanceType git ? git.ElementType : lookupType;
                            string tn = lookupType.FullName.Replace('/', '+');
                            bool inGame = baseType.Scope != null && GameScopes.Contains(baseType.Scope.Name);
                            if (!inGame) continue;
                            string status = gameTypes.TryGetValue(baseType.FullName, out var gt2) ? (HasMember(gt2, lastString) ? "ok" : "MISSING") : "MISSING TYPE";
                            lookups.Add(new Lookup { Item = item, Dll = rel, Type = tn, Name = lastString, Call = mr.DeclaringType.Name + "." + mr.Name, Status = status });
                            mod.Lookups++;
                            if (status != "ok") mod.LookupsMissing++;
                            lastString = null;
                        }
                    }
                }
            }

        // 4. compiled references into the game that no longer resolve, each
        // with the methods that use it ("(try)": inside a try with a catch in
        // that method; on Mono a missing member throws where it is used, so
        // such a use is guarded; elsewhere the caller sees the exception).
        var uses = Uses(module);
        string Where(string member) => uses.TryGetValue(member, out var l) ? string.Join("; ", l.Distinct().Take(4)) + (l.Distinct().Count() > 4 ? "; ..." : "") : "";
        foreach (var tr in module.GetTypeReferences())
        {
            if (tr.Scope == null || !GameScopes.Contains(tr.Scope.Name)) continue;
            TypeDefinition td = null;
            try { td = tr.Resolve(); } catch { }
            if (td == null) { missing.Add(new Missing { Item = item, Dll = rel, Kind = "type", Member = tr.FullName, UsedIn = Where(tr.FullName) }); mod.MissingRefs++; }
        }
        foreach (var mr in module.GetMemberReferences())
        {
            var dt = mr.DeclaringType;
            while (dt is TypeSpecification ts) dt = ts.ElementType;
            if (dt == null || dt.Scope == null || !GameScopes.Contains(dt.Scope.Name)) continue;
            IMemberDefinition def = null;
            try { def = mr is MethodReference m ? (IMemberDefinition)m.Resolve() : mr is FieldReference f ? f.Resolve() : null; } catch { }
            if (def == null) { missing.Add(new Missing { Item = item, Dll = rel, Kind = mr is MethodReference ? "method" : "field", Member = mr.FullName, UsedIn = Where(mr.FullName) }); mod.MissingRefs++; }
        }
    }

    // Member (and type) full name -> "Type::Method" of each use, "(try)" when inside a try with a catch.
    private static Dictionary<string, List<string>> Uses(ModuleDefinition module)
    {
        var uses = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        void Add(string key, string where)
        {
            if (!uses.TryGetValue(key, out var l)) uses[key] = l = new List<string>();
            l.Add(where);
        }
        IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> types) => types.SelectMany(t => new[] { t }.Concat(All(t.NestedTypes)));
        foreach (var type in All(module.Types))
            foreach (var method in type.Methods)
            {
                if (!method.HasBody) continue;
                var handlers = method.Body.ExceptionHandlers.Where(h => h.HandlerType == ExceptionHandlerType.Catch).ToList();
                string name = type.FullName + "::" + method.Name;
                foreach (var ins in method.Body.Instructions)
                {
                    bool guarded = handlers.Any(h => ins.Offset >= h.TryStart.Offset && (h.TryEnd == null || ins.Offset < h.TryEnd.Offset));
                    string where = name + (guarded ? " (try)" : "");
                    if (ins.Operand is MemberReference mr && !(ins.Operand is TypeReference))
                    {
                        Add(mr.FullName, where);
                        var dt = mr.DeclaringType;
                        while (dt is TypeSpecification ts) dt = ts.ElementType;
                        if (dt != null) Add(dt.FullName, where);
                    }
                    else if (ins.Operand is TypeReference tr)
                    {
                        var e = tr;
                        while (e is TypeSpecification ts) e = ts.ElementType;
                        Add(e.FullName, where);
                    }
                }
            }
        return uses;
    }

    // Recognise inline Type[] arguments without carrying a stale string across
    // unrelated calls, branch boundaries or stores.
    private static bool LiteralTypes(IList<Instruction> code, int start, int end)
    {
        bool array = false;
        for (int i = start; i < end; i++)
        {
            var op = code[i];
            if (op.OpCode == OpCodes.Newarr && op.Operand is TypeReference t && t.FullName == "System.Type") array = true;
            else if (op.OpCode == OpCodes.Call && op.Operand is MethodReference method &&
                     method.DeclaringType.FullName == "System.Type" && method.Name == "GetTypeFromHandle") continue;
            else if (op.OpCode != OpCodes.Ldnull && op.OpCode != OpCodes.Dup && op.OpCode != OpCodes.Stelem_Ref &&
                     op.OpCode != OpCodes.Ldtoken && !op.OpCode.Name.StartsWith("ldc.i4", StringComparison.Ordinal)) return false;
        }
        return array;
    }

    private static bool HasMember(TypeDefinition t, string name)
    {
        for (var d = t; d != null; )
        {
            if (d.Methods.Any(x => x.Name == name) || d.Fields.Any(x => x.Name == name) || d.Properties.Any(x => x.Name == name) ||
                d.Events.Any(x => x.Name == name) || d.NestedTypes.Any(x => x.Name == name)) return true;
            if (d.BaseType == null) break;
            TypeDefinition b = null;
            try { b = d.BaseType.Resolve(); } catch { }
            d = b;
        }
        return false;
    }

    private static bool IsHarmonyPatch(CustomAttribute c) =>
        c.AttributeType.Name == "HarmonyPatch" && (c.AttributeType.Namespace == "HarmonyLib" || c.AttributeType.Namespace == "Harmony");

    private struct T3 { public string Type, Name, MethodType; }

    private static T3 Target(List<CustomAttribute> attrs)
    {
        var r = new T3();
        foreach (var a in attrs)
        {
            var args = a.ConstructorArguments;
            bool namedType = args.Count >= 2 && args[0].Value is string && args[1].Value is string;
            for (int i = 0; i < args.Count; i++)
            {
                var arg = args[i];
                if (arg.Value is TypeReference tr) r.Type = tr.FullName;
                else if (arg.Value is string s)
                {
                    if (namedType && i == 0) r.Type = s.Replace('+', '/');
                    else r.Name = s;
                }
                else if (arg.Type.Name == "MethodType") r.MethodType = MethodTypeName(Convert.ToInt32(arg.Value, CultureInfo.InvariantCulture));
            }
        }
        return r;
    }

    private static string MethodTypeName(int v) => v switch { 1 => "Getter", 2 => "Setter", 3 => "Constructor", 4 => "StaticConstructor", 5 => "Enumerator", 6 => "Async", _ => "Normal" };

    private static string Kind(MethodDefinition m)
    {
        foreach (var c in m.CustomAttributes)
            switch (c.AttributeType.Name)
            {
                case "HarmonyPrefix": return "prefix";
                case "HarmonyPostfix": return "postfix";
                case "HarmonyTranspiler": return "transpiler";
                case "HarmonyFinalizer": return "finalizer";
            }
        switch (m.Name)
        {
            case "Prefix": return "prefix";
            case "Postfix": return "postfix";
            case "Transpiler": return "transpiler";
            case "Finalizer": return "finalizer";
        }
        return null;
    }

    private static void WriteTsv(string path, string header, IEnumerable<string> rows)
    {
        File.WriteAllLines(path, new[] { header }.Concat(rows), new UTF8Encoding(false));
    }

    private static void WriteReport(string path, string label, string gamePath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# MNO compatibility scan" + (label.Length > 0 ? ": " + label : ""));
        sb.AppendLine();
        sb.AppendLine("Game assembly: `Seapower-Scripts.dll` sha256 `" + Sha(gamePath) + "`. Generated by `integration/compat-scan` (reads only).");
        sb.AppendLine();
        sb.AppendLine("## Code mods");
        sb.AppendLine();
        sb.AppendLine("| Item | DLL | Entry | Harmony | Attr. patches | Manual Patch() | Name lookups (missing) | Unresolved refs |");
        sb.AppendLine("|---|---|---|---|---:|---|---:|---:|");
        foreach (var m in modules)
            sb.AppendLine("| " + m.Item + " | " + m.Dll + " | " + Md(m.Entry) + " | " + Md(m.Harmony) + " | " + m.Patches + " | " + (m.Manual ? "yes" : "") + " | " + m.Lookups + (m.LookupsMissing > 0 ? " (**" + m.LookupsMissing + "**)" : "") + " | " + (m.MissingRefs > 0 ? "**" + m.MissingRefs + "**" : "0") + " |");
        sb.AppendLine();
        sb.AppendLine("## Game methods patched by two or more Workshop items");
        sb.AppendLine();
        int dynamicCount = patches.Count(p => p.Target.Contains("<TargetMethod()"));
        sb.AppendLine("Attribute patches with a fixed target only: " + dynamicCount + " patches choose their target in code (TargetMethod) and manual `Harmony.Patch` calls are listed under name lookups. MNO's runtime census (`PatchCensus=1` under [Runtime]) records every patch actually applied in the game, whoever applied it.");
        sb.AppendLine();
        var shared = patches.Where(p => !p.Target.Contains("<TargetMethod()")).GroupBy(p => p.Target).Where(g => g.Select(p => p.Item).Distinct().Count() > 1).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        if (shared.Count == 0) sb.AppendLine("None.");
        else
        {
            sb.AppendLine("| Game method | Patches (item: kind) | Risk |");
            sb.AppendLine("|---|---|---|");
            foreach (var g in shared)
            {
                bool skip = g.Any(p => p.CanSkip);
                bool trans = g.Count(p => p.Kind == "transpiler") > 1;
                string risk = skip ? "a prefix can skip the original and every later prefix" : trans ? "two transpilers rewrite the same IL" : "order only";
                sb.AppendLine("| `" + g.Key + "` | " + string.Join("; ", g.Select(p => p.Item + " " + Path.GetFileNameWithoutExtension(p.Dll) + ": " + p.Kind + (p.CanSkip ? " (bool)" : ""))) + " | " + risk + " |");
            }
        }
        sb.AppendLine();
        sb.AppendLine("## Name lookups that no longer resolve");
        sb.AppendLine();
        var bad = lookups.Where(l => l.Status != "ok" && l.Status != "other assembly").ToList();
        if (bad.Count == 0) sb.AppendLine("None.");
        else
        {
            sb.AppendLine("| Item | DLL | Type | Name | Call |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var l in bad) sb.AppendLine("| " + l.Item + " | " + l.Dll + " | `" + l.Type + "` | `" + l.Name + "` | " + l.Call + " |");
        }
        sb.AppendLine();
        sb.AppendLine("## Compiled references that no longer resolve");
        sb.AppendLine();
        if (missing.Count == 0) sb.AppendLine("None.");
        else
        {
            sb.AppendLine("| Item | DLL | Kind | Member | Used in |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var m in missing) sb.AppendLine("| " + m.Item + " | " + m.Dll + " | " + m.Kind + " | `" + Md(m.Member) + "` | " + Md(m.UsedIn) + " |");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static string Md(string s) => (s ?? "").Replace("|", "\\|");
}
