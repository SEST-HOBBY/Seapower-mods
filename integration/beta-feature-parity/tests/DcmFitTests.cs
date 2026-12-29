using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

// A Dynamic Campaign Mod version MNO has never seen (runtime/DcmFit.cs). From
// the image under review this makes three of them in the scratch folder:
//   the same code under another hash        -> every feature that fits runs
//   one method a feature relies on changed  -> that feature alone stands down
//   one method a feature relies on removed  -> that feature alone stands down
// and then plays the update that brought the image under review itself: with
// its own entry taken off the lists, it is judged by the older versions only.
//   mono DcmFitTests.exe <flat refs> SEST.RuntimeFixes.dll DynamicCampaignMod.dll <scratch folder>
static class DcmFitTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static TextWriter console;
    static StringWriter log;
    static string refsFolder;
    static Type fit, contracts, images, api;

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

    static string[] Features => ((IEnumerable)contracts.GetProperty("Features", All).GetValue(null)).Cast<string>().ToArray();
    static string[] Methods(string feature) => (string[])Call(contracts, "Methods", feature);
    static string Sha(string path) => (string)Call(api, "FileSha256Hex", path);
    static string Ask(string path, string feature) => (string)Call(fit, "Refusal", path, Sha(path), feature);
    static string[] Off(string path) => Features.Where(f => Ask(path, f) != null).ToArray();
    static bool Same(IEnumerable<string> a, IEnumerable<string> b) => new HashSet<string>(a).SetEquals(b);
    static string List(IEnumerable<string> all) => all.Any() ? string.Join(", ", all) : "none";

    // Writing an image needs the assemblies it names (enum sizes); a few are not in the references.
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
            Check(found.Count > 0, "the image under review has " + method);
            foreach (var m in found) change(m);
            module.Write(target);
        }
        return target;
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]), dcm = Path.GetFullPath(args[2]), work = Path.GetFullPath(args[3]);
        refsFolder = refs;
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        console = Console.Out; log = new StringWriter(); Console.SetOut(log);
        fit = rt.GetType("Sest.RuntimeFixes.DcmFit", true); contracts = rt.GetType("Sest.RuntimeFixes.DcmContracts", true);
        images = rt.GetType("Sest.RuntimeFixes.DcmImages", true); api = rt.GetType("Sest.RuntimeFixes.Api", true);
        Directory.CreateDirectory(work);
        var hashes = (string[])images.GetField("ReviewedHashes", All).GetValue(null);
        string[] versions = (string[])images.GetField("ReviewedVersions", All).GetValue(null);
        int at = Array.IndexOf(hashes, Sha(dcm));
        Check(Features.Length >= 14, "the contracts name every GCO feature (" + Features.Length + ")");

        // Before the image is on the list: only its own report counts here.
        if (at < 0)
        {
            var off = Off(dcm);
            foreach (string f in off) log.WriteLine(Ask(dcm, f));
            string said = string.Join("\n", Features.Where(f => Ask(dcm, f) != null).Select(f => "  " + Ask(dcm, f)));
            Console.SetOut(console);
            if (said.Length > 0) Console.WriteLine(said);
            Console.WriteLine(checks + " checks on an image that is not reviewed; stands down: " + List(off));
            return;
        }
        string version = versions[at];
        var withheld = Features.Where(f => Call(images, "WithheldReason", hashes[at], f) != null).ToArray();
        Check(Same(Off(dcm), withheld), "a reviewed image is decided by its own list: " + List(withheld));

        // 1. The same code under another hash.
        string padded = Path.Combine(work, "same-code.dll");
        File.WriteAllBytes(padded, File.ReadAllBytes(dcm).Concat(new byte[16]).ToArray());
        var samecode = Off(padded);
        // Every feature the review withheld must also be refused by its own contract.
        Check(Same(samecode, withheld), "the same code under a new hash: what stands down is " + List(samecode) + ", the review withheld " + List(withheld));
        foreach (string f in Features.Except(withheld).Where(f => Methods(f).Length > 0))
            Check(log.ToString().Contains(f + ": Dynamic Campaign Mod " + Sha(padded).Substring(0, 8) + " is newer than this MNO; the code it relies on is the same as in "), "the log says why " + f + " runs");

        // 2. One method changed, 3. one method gone: only the features that name it stand down.
        foreach (string feature in new[] { "GCO restationing", "world storms", "campaign ice" })
        {
            string method = Methods(feature)[0], shown = method.Substring(method.LastIndexOf('.', method.IndexOf("::", StringComparison.Ordinal)) + 1).Replace("::", ".");
            var users = Features.Where(f => Methods(f).Contains(method)).ToArray();
            string changed = Changed(dcm, Path.Combine(work, "changed.dll"), method, m => m.Body.GetILProcessor().InsertBefore(m.Body.Instructions[0], Instruction.Create(OpCodes.Nop)));
            Check(Same(Off(changed), withheld.Union(users)), "with " + shown + " changed only " + List(users) + " stands down; got " + List(Off(changed)));
            Check(Ask(changed, feature).Contains(shown + " changed"), "the reason names the method: " + Ask(changed, feature));
            string gone = Changed(dcm, Path.Combine(work, "gone.dll"), method, m => m.Name += "Renamed");
            Check(Off(gone).Contains(feature) && Ask(gone, feature).Contains(shown + " is gone"), "the reason says the method is gone: " + Ask(gone, feature));
        }

        // 4. Rebuilding the author's image moves every token and changes no code.
        using (var module = ModuleDefinition.ReadModule(dcm, Reading()))
        {
            module.Types.Insert(1, new TypeDefinition("DynamicCampaignMod", "AddedByTheTest", Mono.Cecil.TypeAttributes.Class, module.TypeSystem.Object));
            module.Write(Path.Combine(work, "rebuilt.dll"));
        }
        Check(Same(Off(Path.Combine(work, "rebuilt.dll")), withheld), "a rebuilt image with the same methods is judged the same");

        // 5. A file that is no .NET image, and the switch.
        string broken = Path.Combine(work, "broken.dll");
        File.WriteAllText(broken, "not an image");
        Check(Ask(broken, "world storms").Contains("could not be read"), "an unreadable image keeps the feature off");
        Check(((string)Call(fit, "Refusal", padded, Sha(padded), "no such feature")).Contains("nothing is recorded"), "a feature without a contract stays off");
        var enabled = fit.GetField("Enabled", All);
        enabled.SetValue(null, false);
        Check(Off(padded).Length == Features.Length, "DcmNewVersions=0: every feature stays off on a version that is not reviewed");
        Check(Same(Off(dcm), withheld), "DcmNewVersions=0: a reviewed version is unaffected");
        enabled.SetValue(null, true);

        // 6. The update that brought this image, judged without its review.
        string note = "";
        if (at > 0)
        {
            hashes[at] = new string('0', 64);
            var rows = (IDictionary)contracts.GetField("rows", All).GetValue(null);
            foreach (string f in Features)
            {
                var kept = ((Array)rows[f]).Cast<object>().Where(r => (string)r.GetType().GetField("Version", All).GetValue(r) != version).ToArray();
                var array = Array.CreateInstance(((Array)rows[f]).GetType().GetElementType(), kept.Length);
                kept.CopyTo(array, 0);
                rows[f] = array;
            }
            var off = Off(dcm);
            // What 1.0.7 changed, as its review found: the relief code, the Deploy tab's line on allies, the start page and the start chart.
            if (version == "1.0.7") Check(Same(off, new[] { "GCO restationing", "command of friendly forces", "the GCO side choice", "the GCO start chart labels" }), "1.0.7 before its review: what stands down is " + List(off));
            Check(withheld.All(off.Contains), "nothing the review of " + version + " withheld would have run before it");
            note = "; " + version + " before its review: " + (Features.Length - off.Length) + " of " + Features.Length + " features run, " + List(off) + " stand down";
        }
        Console.SetOut(console);
        Console.WriteLine(checks + " checks passed" + note);
    }
}
