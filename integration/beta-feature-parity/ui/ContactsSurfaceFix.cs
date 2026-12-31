using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Noesis;

namespace Sest.UiFixes
{
    internal static class ContactsSurfaceFix
    {
        const BindingFlags All = ContactsFix.All;
        // Pop-Out Windows 2.0.1 (1 Dec 2026, Sea Power 0.9.3 Build 261130) only.
        // 2.0 renders the pop-out host off screen and floats every window in
        // ScreenCutOut.Windows that still has a visual parent as a desktop
        // window. PopOutScreen keeps root (the same RootXaml with its 'Items'
        // ItemsControl), host, Instance, HostOpening, Decorate, Move, Place,
        // Remember and Open; TitleBar.FindButtonsPanel, TitleMenu and
        // ScreenResources.Flatten are unchanged. The monitor members
        // (DisplayAvailable, screenDisplay, hint) are gone, so there is no
        // empty-monitor hint left to hide. 1.4.1 and older are not accepted.
        // The reviewed Pop-Out images: data/author-images.json.
        internal static readonly string[] PopOutHashes = AuthorImages.SeaPowerPopOut;
        internal static string RequirePopOut(Assembly pop) { return ContactsFix.RequireAny(pop, PopOutHashes); }
        internal static string RequirePopOutFit(Assembly pop, string feature) { return ContactsFix.RequireFit(pop, "SeaPowerPopOut", feature, PopOutHashes); }
        static MethodInfo getRoot;
        static FieldInfo cutOut;
        static PropertyInfo windowsProperty;
        static PropertyInfo ready;

        internal static void Install()
        {
            var harmony = new Harmony("io.github.sest-hobby.contacts-popout-surface-fix");
            try
            {
                var screen = ContactsFix.Find("SeaPowerPopOut.PopOutScreen");
                RequirePopOutFit(screen.Assembly, "Contacts pop-out surface");
                var bridge = ContactsFix.Find("Sest.RuntimeFixes.PopOutBridge");
                getRoot = bridge.GetProperty("Root", All).GetGetMethod(true);
                ready = ContactsFix.Find("Sest.RuntimeFixes.NativeCombatSurface").GetProperty("Ready", All);
                cutOut = screen.GetField("cutOut", All);
                windowsProperty = cutOut?.FieldType.GetProperty("Windows", All);
                var move = ContactsFix.Find("Sest.RuntimeFixes.ContactWindowBridge").GetMethod("Move", All);
                if (getRoot == null || move == null || ready == null || cutOut == null || windowsProperty == null)
                    throw new MissingMemberException("Inspected Contacts pop-out surface");
                harmony.Patch(move, transpiler: new HarmonyMethod(typeof(ContactsSurfaceFix), nameof(MoveSurface)));
                ContactsFix.Log("Contacts pop-out surface fix installed: use the scaled panel containing Items, retain original move/return rollback and placement.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                ContactsFix.Log("Contacts surface fix inactive; keyboard fix retained: " + error.Message);
            }
        }

        public static FrameworkElement Surface()
        {
            // Install runs only with Contact Log; the Formation Manager asks here
            // too when it is popped out with Group Manager loaded.
            if (getRoot == null) getRoot = ContactsFix.Find("Sest.RuntimeFixes.PopOutBridge").GetProperty("Root", All).GetGetMethod(true);
            var root = getRoot.Invoke(null, null) as FrameworkElement;
            if (root == null) return null;
            // PopOutScreen.root is ScalableUserControl, NOT Panel. The inner Grid
            // is the scaled coordinate space used by the author's window Items.
            var items = root.FindName("Items") as ItemsControl;
            var panel = items == null ? null : ContactsFix.UiParent(items) as Panel;
            if (panel == null) throw new InvalidOperationException("Pop-out Items has no scaled parent panel; Contacts remains on its prior screen.");
            return panel;
        }

        public static IEnumerable<CodeInstruction> MoveSurface(IEnumerable<CodeInstruction> input)
        {
            var result = input.ToList();
            var parent = typeof(VisualTreeHelper).GetMethod("GetParent", new[] { typeof(DependencyObject) });
            var safeParent = typeof(ContactsFix).GetMethod(nameof(ContactsFix.UiParent));
            var surface = typeof(ContactsSurfaceFix).GetMethod(nameof(Surface));
            int roots = 0, parents = 0;
            foreach (var code in result)
            {
                if (code.opcode != OpCodes.Call && code.opcode != OpCodes.Callvirt) continue;
                if (Equals(code.operand, getRoot))
                { code.opcode = OpCodes.Call; code.operand = surface; roots++; }
                else if (Equals(code.operand, parent))
                { code.opcode = OpCodes.Call; code.operand = safeParent; parents++; }
            }
            if (roots != 1 || parents != 2) throw new InvalidOperationException("Contacts move audit mismatch: roots=" + roots + ", parents=" + parents);
            return result;
        }
    }
}
