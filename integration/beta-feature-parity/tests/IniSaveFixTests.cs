using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Sest.RuntimeFixes;

// Ini save fix (IniSaveFix.cs): the rules (IniSaveRules, the high-score case
// seen on the owner's PC on 18 Dec 2026 and the cases around it), then the
// game's own writer: SeaPower.IniHandler.saveFile(bool) on the assembly given
// has exactly one String.Replace(string, string), the transpiler swaps it for
// IniSaveRules.ReplaceValue and nothing else, and the swap keeps the stack
// shape (same three arguments, a string back). Args: flat references,
// candidate SEST.RuntimeFixes.dll. No Unity: the file the game writes with the
// fix on is the PC test's.
static class IniSaveFixTests
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception("FAILED: " + why); }

    static void Rules()
    {
        // 18 Dec 2026, Southern Watch 05 after a stored 0: the game wrote
        // "Southern Watch 6055 - Weapons Free=605".
        string line = "Southern Watch 05 - Weapons Free=0";
        Check(line.Replace("0", "605") == "Southern Watch 6055 - Weapons Free=605", "the game's call garbles the key (the bug, as seen)");
        Check(IniSaveRules.ReplaceValue(line, "0", "605") == "Southern Watch 05 - Weapons Free=605", "only the value changes");
        Check(IniSaveRules.KeyWouldChange(line, "0", "605"), "the case is recognised as one the game garbles");
        Check(IniSaveRules.ReplaceValue("Red Line 01 - Trailing Contact=1200", "1200", "1450") == "Red Line 01 - Trailing Contact=1450", "a key without the old text");
        Check(!IniSaveRules.KeyWouldChange("Red Line 01 - Trailing Contact=1200", "1200", "1450"), "no garbling to report");
        Check(IniSaveRules.ReplaceValue("Mission 1=1", "1", "12") == "Mission 1=12", "key ending in the old value");
        Check(IniSaveRules.ReplaceValue("Volume=0.5  // 0.5 is the default", "0.5", "0.8") == "Volume=0.8  // 0.5 is the default", "the comment keeps its text");
        Check(IniSaveRules.ReplaceValue("Key = 7", "7", "8") == "Key = 8", "spaces around '=' kept");
        Check(IniSaveRules.ReplaceValue("Key=a=b", "a=b", "c") == "Key=c", "a value holding '=' is replaced whole");
        Check(IniSaveRules.ReplaceValue("Southern Watch 05 - Weapons Free=", "", "605") == "Southern Watch 05 - Weapons Free=", "empty old value: line unchanged (the game writes it unchanged too)");
        Check(IniSaveRules.ReplaceValue("no equals sign 5", "5", "6") == "no equals sign 6", "no '=': the game's own result");
        Check(IniSaveRules.ReplaceValue("Key=9", "5", "6") == "Key=9", "old value not in the line: the game's own result (unchanged)");
        Check(IniSaveRules.ReplaceValue("Key=5", "5", null) == "Key=", "null new value as empty, as String.Replace does");
        Check(IniSaveRules.ReplaceValue(null, "5", "6") == null, "null line");
        Check(IniSaveRules.ReplaceValue("A 0 B 0=0 // 0", "0", "10") == "A 0 B 0=10 // 0", "first occurrence after '=' only");
    }

    static void Native(Assembly rt, Assembly game)
    {
        var fix = rt.GetType("Sest.RuntimeFixes.IniSaveFix", true);
        var target = (MethodInfo)fix.GetMethod("Target", All).Invoke(null, new object[] { game });
        Check(target.DeclaringType.FullName == "SeaPower.IniHandler" && target.Name == "saveFile", "target is SeaPower.IniHandler.saveFile");
        var replace = typeof(string).GetMethod("Replace", new[] { typeof(string), typeof(string) });
        var original = PatchProcessor.GetOriginalInstructions(target, (ILGenerator)null);
        Check(original.Count(i => object.Equals(i.operand, replace)) == 1, "the game's saveFile has exactly one String.Replace(string, string)");
        var patched = ((IEnumerable<CodeInstruction>)fix.GetMethod("Transpile", All).Invoke(null, new object[] { original.Select(i => new CodeInstruction(i)).ToList() })).ToList();
        Check(patched.Count == original.Count, "no instruction added or removed");
        Check(patched.Count(i => object.Equals(i.operand, replace)) == 0, "the garbling call is gone");
        var safe = patched.Where(i => (i.operand as MethodInfo)?.Name == "ReplaceValue").ToList();
        Check(safe.Count == 1 && safe[0].opcode == OpCodes.Call, "IniSaveRules.ReplaceValue called once, statically");
        var sm = (MethodInfo)safe[0].operand;
        Check(sm.ReturnType == typeof(string) && sm.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(string), typeof(string), typeof(string) }),
            "ReplaceValue(string line, string old, string new) returns string: the stack the game built for line.Replace(old, new) fits");
        int at = original.FindIndex(i => object.Equals(i.operand, replace));
        for (int i = 0; i < original.Count; i++)
        {
            if (i == at) continue;
            Check(patched[i].opcode == original[i].opcode && object.Equals(patched[i].operand, original[i].operand), "instruction " + i + " unchanged");
        }
        Check(patched[at].labels.Count == original[at].labels.Count && patched[at].blocks.Count == original[at].blocks.Count, "labels and blocks stay on the swapped call");
        // A build without the call (or with two) is refused, not guessed at.
        bool refused = false;
        try { ((IEnumerable<CodeInstruction>)fix.GetMethod("Transpile", All).Invoke(null, new object[] { patched })).ToList(); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException) { refused = true; }
        Check(refused, "a writer with no String.Replace call is left alone (transpiler throws, Harmony keeps the method)");
    }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        Assembly.LoadFrom(Path.Combine(refs, "0Harmony.dll"));
        var rt = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var game = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        Rules();
        Native(rt, game);
        string sha;
        using (var h = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(game.Location))).Replace("-", "").ToLowerInvariant();
        Console.WriteLine("Ini save fix: " + checks + " checks passed (rules, the game's IniHandler.saveFile on Seapower-Scripts " + sha.Substring(0, 8)
            + ", transpiler swap); no Unity, no PC gameplay claim.");
    }
}
