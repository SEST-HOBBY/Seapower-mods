using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

// SEST UI Follow-up without Contact Log, which left MNO's Required Items in
// 1.2.14. The start may not ask for that mod; only the parts that change it
// may, and those only when it is loaded.
static class UiWithoutContactLogTests
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }

    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]), plugin = Path.GetFullPath(args[1]), workshop = Path.GetFullPath(args[2]);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            string file = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        using (var own = AssemblyDefinition.ReadAssembly(plugin))
        {
            Func<string, MethodDefinition[]> naming = text => own.MainModule.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody &&
                m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && ((string)i.Operand).StartsWith(text, StringComparison.Ordinal))).ToArray();
            var named = naming("ContactLog.").Select(m => m.DeclaringType.Name + "." + m.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Check(named.SequenceEqual(new[] { "<>c.<get_HasContactLog>b__" + named[0].Split(new[] { "b__" }, StringSplitOptions.None).Last(),
                "ContactsFix.InstallInputFix", "PerformanceReview.Install", "PerformanceReview.InstallContactControls", "UiRefinements.InstallContacts" }),
                "only the optional parts name Contact Log: " + string.Join(", ", named));

            // Each caller of an optional part asks for Contact Log first.
            foreach (var pair in new[] { new[] { "ContactsFix", "TriggerEntryPoint", "InstallInputFix" }, new[] { "PerformanceReview", "Install", "InstallContactControls" },
                new[] { "UiRefinements", "Install", "InstallContacts" } })
            {
                var il = own.MainModule.GetType("Sest.UiFixes." + pair[0]).Methods.Single(m => m.Name == pair[1]).Body.Instructions;
                int asks = il.ToList().FindIndex(i => i.Operand is MethodReference m && m.Name == "get_HasContactLog");
                int uses = il.ToList().FindIndex(i => i.Operand is MethodReference m && m.Name == pair[2]);
                Check(asks >= 0 && uses > asks, pair[0] + "." + pair[1] + " asks for Contact Log before " + pair[2]);
            }
            var install = own.MainModule.GetType("Sest.UiFixes.UiRefinements").Methods.Single(m => m.Name == "Install").Body.Instructions;
            Check(install.Count(i => i.Operand is MethodReference m && m.Name == "Install" && m.DeclaringType.Name == "CameraCompass") == 1, "the compass is installed either way");
        }

        var ui = Assembly.LoadFrom(plugin);
        // With Group Manager loaded, a popped-out Formation Manager asks for the
        // pop-out panel, which only the Contact Log part used to prepare.
        Assembly.LoadFrom(Path.Combine(Path.GetDirectoryName(plugin), "SEST.RuntimeFixes.dll"));
        Check(ui.GetType("Sest.UiFixes.ContactsSurfaceFix", true).GetMethod("Surface", All).Invoke(null, null) == null, "without Pop-Out's screen there is no panel, and nothing throws");
        var has = ui.GetType("Sest.UiFixes.ContactsFix", true).GetProperty("HasContactLog", All);
        var optional = ui.GetType("Sest.UiFixes.PerformanceReview", true).GetMethod("Optional", All);
        Check(!(bool)has.GetValue(null, null), "without the mod it is not found, and nothing throws");
        Check(optional.Invoke(null, new object[] { "ContactLog.GameBridge", "Begin" }) == null, "its method is left out of the timings");
        Assembly.LoadFrom(Path.Combine(workshop, "3819427362/ContactLog.dll"));
        Check((bool)has.GetValue(null, null), "with the mod it is found");
        foreach (var name in new[] { "Begin", "Step" })
            Check(((MethodInfo)optional.Invoke(null, new object[] { "ContactLog.GameBridge", name }))?.Name == name, "its method " + name + " is timed");
        try { optional.Invoke(null, new object[] { "ContactLog.GameBridge", "NoSuchMethod" }); Check(false, "a method that went missing is reported"); }
        catch (TargetInvocationException e) { Check(e.InnerException is MissingMethodException, "a method that went missing is reported"); }
        Console.WriteLine("PASS UI without Contact Log (" + checks + " checks)");
    }
}
