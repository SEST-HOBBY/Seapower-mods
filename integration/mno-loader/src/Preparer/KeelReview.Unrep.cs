// [CT] UNREP 0.2.20 (Workshop 3817593145) and the [CT] Controls & Settings
// 0.4.0 it needs (3839698527), both MNO Required Items, on the 0.9.3 public
// beta (Keel only). Read 26 Dec 2026 from the PC's Workshop files and Keel log.
//
// UNREP FAILED at start on the beta, and the fault is not in UNREP: its start
// registers a settings page, and Controls.dll's
// Settings.GameplaySettings.Register finds the two options-screen methods it
// hooks through generated bindings (module ID plus metadata token) that name
// the default version's Seapower-Scripts.dll. On any other build the binding
// throws "module ID mismatch", so every mod with a Controls & Settings page
// stops there. Both methods still exist; they are the only two bindings the
// DLL uses.
//
//  - options-screen-lookup (2): the two bindings become lookups by name.
//
// With that fixed, UNREP itself meets the beta's decoy launchers
// (WeaponSystemChaff), which hold a list of rounds instead of one ammunition
// and one attacher (_ammoInUse is a property now and _chaff is gone):
//
//  - decoy-attacher-field (1): the lookup of _chaff in SupplyInventory's type
//    initialiser would throw and take the whole supply list with it. Removed.
//  - decoy-ammo, decoy-attacher (1, 1): both reads take the first round that
//    covers the chaff band, as the Enhanced Decoy adapter's bridges do.
//  - decoy-name (5): with Realistic Countermeasures the game splits an
//    authored round "x" into "x~chaff" and "x~flare". Stock keys, labels and
//    the unit files' UNREPExcludedAmmo lists use the authored name, or no
//    supply ship would ever match one.
//  - decoy-count, decoy-load, decoy-attach (1, 1, 1): one unit refills both
//    halves of a split round (src/Compat/BetaCompatibilityCalls.Unrep.cs).
//    A launcher whose unit file lists a separate flare round beside its chaff
//    round still gets only the chaff round refilled.
//
// No part of either mod is copied or included: a new upload of either DLL has
// a new hash and loads as published. The author has the same fix as source.
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string UnrepHash = "a839a1c4a4c4f51d34855a02f3b4e7c032c4bd140ad93ae932c471435b473ef3";
    internal const string UnrepAudit = "decoy-ammo=1, decoy-attach=1, decoy-attacher=1, decoy-attacher-field=1, decoy-count=1, decoy-load=1, decoy-name=5, locations=1";
    internal const string ControlsHash = "3d24a34a08ab0688f711721a533708c248095b29f065def8d4800e93283bf15f";
    internal const string ControlsAudit = "options-screen-lookup=2";
    private const string UnrepInventory = "UNREP.SupplyInventory";
    private const string ChaffLauncher = "SeaPower.WeaponSystemChaff";

    private static ImageAdapter ControlsSettingsAdapter() => new ImageAdapter {
        Name = "ControlsSettings", Hashes = new[] { ControlsHash },
        RequireNative = ControlsRequireNative,
        RewriteMethod = ControlsRewriteMethod,
        ExpectedAudit = ControlsAudit,
    };

    private static ImageAdapter UnrepAdapter() => new ImageAdapter {
        Name = "Unrep", Hashes = new[] { UnrepHash },
        RequireNative = UnrepRequireNative,
        RewriteMethod = UnrepRewriteMethod,
        ExpectedAudit = UnrepAudit,
    };

    private static void ControlsRequireNative(ModuleDefinition native)
    {
        CurrentNativeSnapshot(native);
        var view = native.GetType("SeapowerUI.OptionsMenuView");
        var accepts = view?.Methods.Where(m => m.Name == "ButtonAccept_Click").ToList();
        if (view == null || view.Methods.Count(m => m.Name == ".ctor" && m.Parameters.Count == 0) != 1 || accepts.Count != 1 || accepts[0].IsStatic)
            throw new InvalidOperationException("Inspected SeapowerUI.OptionsMenuView constructor and ButtonAccept_Click changed");
    }

    private static bool ControlsRewriteMethod(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.FullName != "Settings.GameplaySettings") return false;
        foreach (var load in method.Body.Instructions.ToArray()) {
            if (load.OpCode != OpCodes.Ldsfld || load.Operand is not FieldReference field ||
                !field.DeclaringType.FullName.StartsWith("SP.Internals.Generated.", StringComparison.Ordinal)) continue;
            string bridge = field.DeclaringType.FullName switch {
                "SP.Internals.Generated.Seapower_Scripts/SeapowerUI_OptionsMenuView/Constructors" when field.Name == "New"
                    => nameof(BetaCompatibilityCalls.OptionsScreenConstructor),
                "SP.Internals.Generated.Seapower_Scripts/SeapowerUI_OptionsMenuView/Methods" when field.Name == "ButtonAccept_Click"
                    => nameof(BetaCompatibilityCalls.OptionsScreenAccept),
                _ => null };
            if (bridge == null || load.Next?.OpCode != OpCodes.Callvirt || load.Next.Operand is not MethodReference info || info.Name != "get_Info")
                throw new InvalidOperationException("Uninspected Controls & Settings binding " + field.FullName);
            Blank(load.Next);
            load.OpCode = OpCodes.Call; load.Operand = scope.Bridge(bridge);
            scope.Count("options-screen-lookup");
        }
        return false;
    }

    private static void UnrepRequireNative(ModuleDefinition native)
    {
        // The launcher and decoy-band shapes the bridges read are the ones the
        // Enhanced Decoy adapter checks.
        EnhancedDecoyRequireNative(native);
        var strip = native.GetType("SeaPower.DecoyBands")?.Methods.Where(m => m.Name == "StripSuffix").ToList();
        if (strip?.Count != 1 || !strip[0].IsPublic || !strip[0].IsStatic || strip[0].ReturnType.FullName != "System.String" || !ParameterTypes(strip[0], "System.String"))
            throw new InvalidOperationException("Inspected SeaPower.DecoyBands::StripSuffix(string) changed");
    }

    private static bool UnrepRewriteMethod(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        if (type.FullName == UnrepInventory && method.Name == ".cctor") {
            foreach (var name in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, "_chaff")).ToArray()) {
                var access = name.Next; var store = access?.Next;
                if (access?.OpCode != OpCodes.Call || (access.Operand as MethodReference)?.Name != "FieldRefAccess" ||
                    store?.OpCode != OpCodes.Stsfld || (store.Operand as FieldReference)?.Name != "ChaffAttachment")
                    throw new InvalidOperationException("Uninspected UNREP decoy attacher lookup");
                Blank(name); Blank(access); Blank(store);
                scope.Count("decoy-attacher-field");
            }
            return false;
        }
        bool read = type.FullName == UnrepInventory && method.Name == "Read";
        bool closure = type.DeclaringType?.FullName == UnrepInventory;
        if (!read && !closure) return false;
        var il = method.Body.GetILProcessor();
        foreach (var i in method.Body.Instructions.ToArray()) {
            if (i.Operand is FieldReference field) {
                if (field.DeclaringType.FullName == ChaffLauncher && field.Name == "_ammoInUse" && i.OpCode == OpCodes.Ldfld) {
                    i.OpCode = OpCodes.Call; i.Operand = scope.Bridge(nameof(BetaCompatibilityCalls.UnrepDecoyAmmo));
                    scope.Count("decoy-ammo");
                }
                else if (read && field.Name == "ChaffAttachment" && i.OpCode == OpCodes.Ldsfld) Blank(i);
                else if (read && field.Name == "reference" && i.OpCode == OpCodes.Ldfld) {
                    var strip = scope.Native.GetType("SeaPower.DecoyBands").Methods.Single(m => m.Name == "StripSuffix");
                    il.InsertAfter(i, il.Create(OpCodes.Call, scope.Module.ImportReference(strip)));
                    scope.Count("decoy-name");
                }
            }
            else if (i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference call) {
                if (read && call.Name == "Invoke" && call.DeclaringType.FullName ==
                    "HarmonyLib.AccessTools/FieldRef`2<SeaPower.WeaponSystemChaff,SeaPower.ChaffAttacher>") {
                    if (i.Next?.OpCode != OpCodes.Ldind_Ref) throw new InvalidOperationException("Uninspected UNREP decoy attacher read");
                    Blank(i.Next);
                    i.OpCode = OpCodes.Call; i.Operand = scope.Bridge(nameof(BetaCompatibilityCalls.UnrepDecoyAttacher));
                    scope.Count("decoy-attacher");
                }
                else if (closure && call.Name == "increaseLoadedAmmoCount") {
                    i.OpCode = OpCodes.Call; i.Operand = scope.Bridge(nameof(BetaCompatibilityCalls.UnrepLoadDecoy));
                    scope.Count("decoy-load");
                }
                else if (closure && call.Name == "getLoadedAmmoCount") {
                    i.OpCode = OpCodes.Call; i.Operand = scope.Bridge(nameof(BetaCompatibilityCalls.UnrepDecoysLoaded));
                    scope.Count("decoy-count");
                }
                else if (closure && call.Name == "AddChaffAmmo") {
                    // UnrepLoadDecoy has told each round's own attacher.
                    il.InsertAfter(i, il.Create(OpCodes.Pop));
                    i.OpCode = OpCodes.Pop; i.Operand = null;
                    scope.Count("decoy-attach");
                }
            }
        }
        return false;
    }

    private static void Blank(Instruction instruction) { instruction.OpCode = OpCodes.Nop; instruction.Operand = null; }
}
