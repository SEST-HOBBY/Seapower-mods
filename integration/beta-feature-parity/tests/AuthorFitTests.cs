using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

// A version of another author's mod that MNO has never seen (runtime/
// AuthorFit.cs). For every reviewed image in the capture's Workshop folder
// this makes, in the scratch folder:
//   the same code under another hash        -> every SEST feature on it runs
//   one method a feature touches changed    -> the features naming it stand down, the others run
//   that method removed                     -> the same, and the reason says so
// and checks the switch, an unreadable file and a feature without a contract.
//   mono AuthorFitTests.exe <flat refs> SEST.RuntimeFixes.dll <workshop folder> <scratch folder>
static class AuthorFitTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static TextWriter console;
    static StringWriter log;
    static string refsFolder;
    static Type fit, contracts, api;

    static void Check(bool ok, string why)
    {
        checks++;
        if (!ok) { Console.SetOut(console); Console.WriteLine(log.ToString()); throw new Exception("FAILED: " + why); }
    }

    static object Call(Type t, string name, params object[] args)
    {
        try { return t.GetMethods(All).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(null, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }

    static string[] Keys => ((IEnumerable)contracts.GetProperty("Keys", All).GetValue(null)).Cast<string>().ToArray();
    static string[] Features(string mod) => Keys.Where(k => k.StartsWith(mod + "|", StringComparison.Ordinal)).Select(k => k.Substring(mod.Length + 1)).ToArray();
    static string[] Methods(string mod, string feature) => (string[])Call(contracts, "Methods", mod + "|" + feature);
    static string Sha(string path) => (string)Call(api, "FileSha256Hex", path);
    static string Ask(string mod, string path, string feature) => (string)Call(fit, "Refusal", mod, feature, path, Sha(path));
    static string[] Off(string mod, string path) => Features(mod).Where(f => Ask(mod, path, f) != null).ToArray();
    static bool Same(IEnumerable<string> a, IEnumerable<string> b) => new HashSet<string>(a).SetEquals(b);
    static string List(IEnumerable<string> all) => all.Any() ? string.Join(", ", all) : "none";
    static string Shown(string method) => method.Substring(method.LastIndexOf('.', method.IndexOf("::", StringComparison.Ordinal)) + 1).Replace("::", ".");

    static ReaderParameters Reading()
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(refsFolder);
        resolver.ResolveFailure += (s, name) => AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition(name.Name, name.Version), name.Name, ModuleKind.Dll);
        return new ReaderParameters { InMemory = true, AssemblyResolver = resolver };
    }

    static string Changed(string source, string target, string method, Action<MethodDefinition> change)
    {
        using (var module = ModuleDefinition.ReadModule(source, Reading()))
        {
            int cut = method.IndexOf("::", StringComparison.Ordinal);
            var found = module.GetType(method.Substring(0, cut)).Methods.Where(m => m.Name == method.Substring(cut + 2) && m.HasBody).ToList();
            Check(found.Count > 0, Path.GetFileName(source) + " has " + method);
            foreach (var m in found) change(m);
            module.Write(target);
        }
        return target;
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]), workshop = Path.GetFullPath(args[2]), work = Path.GetFullPath(args[3]);
        refsFolder = refs;
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        console = Console.Out; log = new StringWriter(); Console.SetOut(log);
        fit = rt.GetType("Sest.RuntimeFixes.AuthorFit", true); contracts = rt.GetType("Sest.RuntimeFixes.AuthorContracts", true);
        api = rt.GetType("Sest.RuntimeFixes.Api", true);
        var every = (string[][])rt.GetType("Sest.RuntimeFixes.AuthorImages", true).GetField("Every", All).GetValue(null);
        var enabled = fit.GetField("Enabled", All);
        Check(every.All(row => Features(row[0]).Length > 0), "every mod on data/author-images.json has a contract");

        // The capture's images, one per hash, with the mod that lists each. A
        // name the lists do not know is a new image of a mod that is only timed.
        var listed = new List<Tuple<string, string>>();
        var unlisted = new List<Tuple<string, string>>();
        var seen = new HashSet<string>();
        foreach (string dll in Directory.GetDirectories(workshop).SelectMany(d => Directory.GetFiles(d, "*.dll")).OrderBy(p => p, StringComparer.Ordinal))
        {
            string sha = Sha(dll), stem = Path.GetFileNameWithoutExtension(dll);
            var row = every.FirstOrDefault(r => Array.IndexOf(r, sha, 1) >= 1);
            if (row != null) { if (seen.Add(sha)) listed.Add(Tuple.Create(row[0], dll)); }
            else if (every.Any(r => r[0] == stem) && seen.Add(sha)) unlisted.Add(Tuple.Create(stem, dll));
        }
        Check(listed.Select(l => l.Item1).Distinct().Count() >= 6, "the capture holds reviewed images of at least six of the mods (" + listed.Count + " images)");

        int n = 0, compared = 0;
        var mods = new List<string>();
        foreach (var image in listed)
        {
            string mod = image.Item1, dll = image.Item2, folder = Path.Combine(work, (n++).ToString());
            Directory.CreateDirectory(folder);
            Check(Off(mod, dll).Length == 0, "a reviewed image of " + mod + " runs every feature");

            // 1. The same code under another hash.
            string padded = Path.Combine(folder, "same-code.dll");
            File.WriteAllBytes(padded, File.ReadAllBytes(dll).Concat(new byte[16]).ToArray());
            bool recorded = ((HashSet<string>)contracts.GetField("Recorded", All).GetValue(null)).Contains(Sha(dll));
            var withCode = Features(mod).Where(f => Methods(mod, f).Length > 0).ToArray();
            if (withCode.Length == 0 || !recorded)
            {
                // Timed only, or a reviewed image whose fingerprints were never recorded.
                Check(Same(Off(mod, padded), withCode), mod + " under a new hash: features without code to compare run, the others stand down: " + List(Off(mod, padded)));
                continue;
            }
            compared++;
            if (!mods.Contains(mod)) mods.Add(mod);
            Check(Off(mod, padded).Length == 0, "the same code of " + mod + " under a new hash runs every feature; off: " + List(Off(mod, padded)));
            foreach (string f in withCode)
                Check(log.ToString().Contains(f + ": ") && log.ToString().Contains(Sha(padded).Substring(0, 8) + " is newer than this MNO; the code it relies on is the same as in "), "the log says why " + f + " runs");

            // 2. One method changed, 3. the same method gone.
            string feature = withCode[0], method = Methods(mod, feature)[0];
            var users = Features(mod).Where(f => Methods(mod, f).Contains(method)).ToArray();
            string changed = Changed(dll, Path.Combine(folder, "changed.dll"), method, m => m.Body.GetILProcessor().InsertBefore(m.Body.Instructions[0], Instruction.Create(OpCodes.Nop)));
            Check(Same(Off(mod, changed), users), mod + " with " + Shown(method) + " changed: only " + List(users) + " stands down; got " + List(Off(mod, changed)));
            Check(Ask(mod, changed, feature).Contains(Shown(method) + " changed") && Ask(mod, changed, feature).Contains("runs as its author published it"), "the reason names the method: " + Ask(mod, changed, feature));
            string gone = Changed(dll, Path.Combine(folder, "gone.dll"), method, m => m.Name += "Renamed");
            Check(Same(Off(mod, gone), users) && Ask(mod, gone, feature).Contains(Shown(method) + " is gone"), "the reason says the method is gone: " + Ask(mod, gone, feature));

            // 4. A rebuilt image: every token moves, no code changes.
            using (var module = ModuleDefinition.ReadModule(dll, Reading()))
            {
                module.Types.Insert(1, new TypeDefinition("AddedByTheTest", "Added", Mono.Cecil.TypeAttributes.Class, module.TypeSystem.Object));
                module.Write(Path.Combine(folder, "rebuilt.dll"));
            }
            Check(Off(mod, Path.Combine(folder, "rebuilt.dll")).Length == 0, "a rebuilt " + mod + " with the same methods runs every feature");

            // 5. The switch.
            enabled.SetValue(null, false);
            string again = Path.Combine(folder, "same-code-2.dll");
            File.WriteAllBytes(again, File.ReadAllBytes(dll).Concat(new byte[32]).ToArray());
            Check(Off(mod, again).Length == Features(mod).Length && Ask(mod, again, feature).Contains("AuthorNewVersions=0"), "AuthorNewVersions=0: every feature stays off on a version of " + mod + " that is not reviewed");
            Check(Off(mod, dll).Length == 0, "AuthorNewVersions=0: a reviewed version is unaffected");
            enabled.SetValue(null, true);
        }
        Check(compared >= 6, "at least six images were compared method by method (" + compared + ")");

        // A new image of a mod MNO only times is timed.
        foreach (var image in unlisted.Where(u => Features(u.Item1).All(f => Methods(u.Item1, f).Length == 0)))
            Check(Off(image.Item1, image.Item2).Length == 0, "an unlisted " + image.Item1 + " is still timed");

        // An unreadable file, a feature and a mod nothing is recorded about.
        string broken = Path.Combine(work, "broken.dll");
        File.WriteAllText(broken, "not an image");
        Check(Ask("ContactLog", broken, "Contacts pop-out").Contains("could not be read"), "an unreadable image keeps the feature off");
        Check(Ask("ContactLog", broken, "no such feature").Contains("nothing is recorded"), "a feature without a contract stays off");
        Check(Ask("NoSuchMod", broken, "timing observations").Contains("nothing is recorded"), "a mod without a contract stays off");
        Check(!(bool)Call(fit, "FitsFile", "ContactLog", "Contacts pop-out", broken, Sha(broken)), "FitsFile, which SEST UI Follow-up and Identify Data Paths call, says no too");

        Console.SetOut(console);
        Console.WriteLine(checks + " checks passed; compared method by method: " + string.Join(", ", mods)
            + "; new images still timed: " + List(unlisted.Select(u => u.Item1).Distinct()));
    }
}
