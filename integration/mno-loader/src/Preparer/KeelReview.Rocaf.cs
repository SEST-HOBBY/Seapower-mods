// Republic of China Armed Forces (Workshop 3836580322, DerEkLeE; files of the
// 11 Dec 2026 upload, read from the PC on 31 Dec 2026) on the beta
// 0.9.3-261216 (adc9a567).
//
// The mod ships 30 BepInEx plugins. Each carries a text resource,
// ROC.Compatibility.Native.Seapower-Scripts, that lists the game methods it
// hooks with a hash of each method's body (a token-free hash of the IL, made
// by NativeContract.GetBodyHash in ROC.Compatibility.Contracts.dll). At start
// ModuleGate.Require compares every row with the running game and the plugin
// refuses itself on the first difference. The author's hashes are those of the
// default branch, 0.9.3-261116 (5e9d1a19): there all rows of all 30 match. On
// the beta 13 plugins have rows that differ and switch themselves off; Keel
// shows 11 of them to the player as errors (PC, 31 Dec 2026).
//
// This file admits nine of the 13. For each, every row that differs on the
// beta was read against both game builds, and every hook the plugin puts on
// that method was read against the change. A row is here only when the hook
// does not depend on what changed:
//
//  - AH-1W Rotor Hierarchy: Helicopter.OnUpdateEveryFrame (the beta adds the
//    in-flight refuelling hose, the hover-wave switch and rotor fuel burn) has
//    one postfix that moves the mod's own rotor nodes from
//    HelicopterFlightControlSystem._rotorDiscActive; initRotors differs only in
//    a log line number.
//  - Chi Yang SM-1 Front Caps and Gearing Wu Chin III Spent Covers:
//    WeaponSystemLauncher.LoadStateFromFile (the beta zeroes the loaded
//    counts instead of clearing the table) has one postfix that reads the
//    plugin's own save key.
//  - Kai Yang bounded weapon traverse: WeaponSystemGun.fire (the beta passes
//    the firing unit to NotifyGunFireDirectedAtUs) has one prefix that only
//    stops the mod's own gun when its muzzle line meets the ship.
//  - HF-2E Dual-role Launcher Readiness: Missile.Container_Launch and
//    Missile.OnFixedUpdate differ only in log line numbers;
//    TerrainUtils.GetSafeAltitudeOverSurface (the beta adds a low-level floor
//    for aircraft, not for weapons) has one postfix that only records the
//    answer for the mod's own missile.
//  - Native Far LOD Damage Attachment: ObjectBaseLoader.BuildModelHierarchy
//    differs only in log line numbers.
//  - TK-3 Long-Range PESA Radar Readiness: Radar.IsDetectableTarget_Unconditional
//    differs only in a log line number; IsDetectableTarget_Conditional (the
//    beta drops the minimum-altitude test) has one prefix that answers "no"
//    for the mod's own radar while it is not ready and otherwise lets the
//    game's code run.
//  - Yu Shan unfolded deck helicopter: ObjectBase.SetCodeAnim and PlayCodeAnim
//    differ only in log line numbers.
//  - Unit and Assembly Initialization Diagnostics:
//    SimpleObjectParameters.InitializeSimpleParameters differs only in log
//    line numbers.
//
// The rewrite changes nothing but those rows: the old hash becomes the hash
// the same method has on 261216, so the plugin's own check still runs and
// still refuses any other game build, and every row MNO did not read stays as
// the author wrote it. The plugins read their own folder through
// Assembly.Location; the shared locations rule keeps that pointing at the
// Workshop folder.
//
// Not admitted, so they stay off on the beta as the author's check decides:
//  - GBU-39 GPS Glide Guidance: it rewrites Bomb.OnFixedUpdate (a transpiler
//    with anchors) and hooks CheckRange, CheckMaxRange and
//    GetMaxEngagementRanges, all of which the beta changed (the last one has
//    another signature).
//  - Chi Yang MD500 Hangar Position: it rewrites Spawn.onEnter and
//    HelicopterLanding.onFixedUpdate and hooks the flight deck's task list,
//    which the beta rebuilt.
//  - Air HF-3 Native Cruise Flame: the beta's WeaponInstance.clone now shapes
//    afterburner flames itself (AircraftAnimation.ShapeWeaponFlame); how the
//    plugin's own flame looks beside that was not seen in the game.
//  - Land Visuals (ROC.LandFarLOD.Damage): among its rows is IniHandler's
//    static constructor, where the beta stops treating ';' as a comment mark.
//    That is a real change in what the plugin relies on.
//
// A new upload of any of these changes its hash: it then loads as published
// until it is read again. Nothing here has run in the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mono.Cecil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string RocContractResource = "ROC.Compatibility.Native.Seapower-Scripts";

    internal sealed class RocPlugin
    {
        internal readonly string Assembly, Hash;
        // Declaring type, method, the author's 261116 body hash, the 261216 body hash.
        internal readonly (string Type, string Method, string Old, string New)[] Rows;
        internal RocPlugin(string assembly, string hash, params (string, string, string, string)[] rows)
        {
            Assembly = assembly; Hash = hash; Rows = rows;
        }
    }

    internal static readonly RocPlugin[] RocPlugins = {
        new RocPlugin("ROC.AH1W.RotorHierarchy", "08db8f5cc8241da4dfe88fd1d585aed567f4999a0da8b88ff8604936a0b7cc0f",
            ("SeaPower.Helicopter", "OnUpdateEveryFrame", "5fcfb71907364ea47f3dd9a10150e15aa5c4159bd92670d6ea4ea4325e2dc1f7",
             "77ccf45c8d675cd0874473af1328fd73083011028ee44bbc00c896314a16bf5c"),
            ("SeaPower.HelicopterFlightControlSystem", "initRotors", "f757eedcacd06cefe55c5cb065332262d3ae73a32cf8b8fe0dbd896693acb8e6",
             "57b341bece0be6322f175dfa86a380dfeb4e9d1e4b361fd054b2da869aab03d4")),
        new RocPlugin("ROC.ChiYang.SM1Caps", "b2f25e73b5c7c72e7239b761a4f67f9e00d1ed47e03bb0681c43a8a627b6ac11",
            ("SeaPower.WeaponSystemLauncher", "LoadStateFromFile", "696ebe221a12a185573a76b25a5c4305ab12cfdd09e323365326279fc35748f9",
             "2cd7bc65d50bc91b45c532f52badc1faba394e5203cf52a2dd4287beaf160c2d")),
        new RocPlugin("ROC.Gearing.W2Traverse", "718cf06c52cefd13547774b7e686ff8753c88dc0b7a3d887c2d891c07d331b56",
            ("SeaPower.WeaponSystemGun", "fire", "7efb322858cf52c8f5d54d183b87ce8b17c23a228a3833225b2929797de679c4",
             "5e6b2e92564fdbb320765720821a1a80089f1d2dc1c4f61f98c9ffb7a52e1ef5")),
        new RocPlugin("ROC.Gearing.W3Visuals", "0a4d92a1002de10f8c6237bde82a462ef47a0625b1e92bba01f6a7afeb42dbc0",
            ("SeaPower.WeaponSystemLauncher", "LoadStateFromFile", "696ebe221a12a185573a76b25a5c4305ab12cfdd09e323365326279fc35748f9",
             "2cd7bc65d50bc91b45c532f52badc1faba394e5203cf52a2dd4287beaf160c2d")),
        new RocPlugin("ROC.HF2EReady", "5da9914ecc6c228b133a35db150cc57dde00eeb38f4c5e9fc9759983c2263c95",
            ("SeaPower.Missile", "Container_Launch", "ea3d2162c4b2590dc119ee191fa1b30df671086a8f3bf2c16352afbdd60a9e0a",
             "6a8202bd0170733086d5733b04cc896860deef340d414a41c252c6a470ca34fa"),
            ("SeaPower.Missile", "OnFixedUpdate", "3b322adc57819a2e476a80b3dd4f841cc8e3214cdb26d373e07303714b6f1511",
             "5df28d4aacf945d071b1e6d830b986581696da52d1002c427893de08edb92faf"),
            ("SeaPower.TerrainUtils", "GetSafeAltitudeOverSurface", "b75f5982116a07dd42855136e733a44bb24e0a52ceec8646b7fa912e52d34654",
             "0c44460e8d4fc3cedda5a8704aba8f921f609cc34ed55813ca8e184910c9e966")),
        new RocPlugin("ROC.NativeFarLOD.Damage", "92c725dc5186a1d9f62167c849c8a990707b2fa38ea0a3cadb39b9c39a8d8c32",
            ("SeaPower.ObjectBaseLoader", "BuildModelHierarchy", "458eb3dc048a950b2fb29c992c13a2aebbe5574a7d60afe822e1b0f850cd1a39",
             "dd13ec223550eed49246af79b9ac54ed533e4248c441b7cadbec8f1451256f98")),
        new RocPlugin("ROC.TK3RadarReady", "b9497b6981ea183f4d4755611fb94797afce72c5f98332449d5a29ac5827f8c1",
            ("SeaPower.Radar", "IsDetectableTarget_Unconditional", "18291f712507b14f94a72039349a08175b86dfa1ab6222f86fab8d4e153cb07c",
             "a8e93489fb0f18f2be6f913c14317ef09ad5e2196217f1d6f74f5aa6d2731987"),
            ("SeaPower.Radar", "IsDetectableTarget_Conditional", "70263d59c9c381565a4c8f50fb95b7f59be4c7ed7a41f385d2c7fdb9a492f13d",
             "ee28dedb1d5a8a1744734659990cc430a9b9b5d4339f16f933d28baf945b4bc3")),
        new RocPlugin("ROC.Yushan.DeckOperations", "1e9d48978c01759328b8d4c1020555271fac5867ddc1724c71cc5b33a6f9c662",
            ("SeaPower.ObjectBase", "SetCodeAnim", "2600a5141d09253464a1761c85b03e815e39a61a1bc396a11c1d07238c4057f8",
             "a914cb64194fab30f4956110254f1c6aedcd12cf63de54b64cf4edf3980bb193"),
            ("SeaPower.ObjectBase", "PlayCodeAnim", "92b1ad52c17c6f02a84a38ba63c901a368754747a41ee71e698a3e5fdabaa431",
             "15b0766ab3a1b9e07f5a564add81fff00e7f753e4b7d1e69b49c692205020f43")),
        new RocPlugin("SP.UnitInit.Diagnostics", "52aa9312d7b53584b5522cb2283c2ddf2499114e6f9a41ad7ca5580047731090",
            ("SeaPower.SimpleObjectParameters", "InitializeSimpleParameters", "f9fa3726eacfe3161114a50916e59498d122bca589e25926f4d655d7ffeb1fe1",
             "fe794e7e20348c919ff33e914fd527179cf702dc599f7286d8e0cc1104099597")),
    };

    // locations = the plugin's reads of Assembly.Location (the shared rule);
    // native-body = the rows above.
    internal static readonly Dictionary<string, string> RocAudits = new(StringComparer.Ordinal) {
        ["08db8f5cc8241da4dfe88fd1d585aed567f4999a0da8b88ff8604936a0b7cc0f"] = "locations=3, native-body=2",
        ["b2f25e73b5c7c72e7239b761a4f67f9e00d1ed47e03bb0681c43a8a627b6ac11"] = "locations=1, native-body=1",
        ["718cf06c52cefd13547774b7e686ff8753c88dc0b7a3d887c2d891c07d331b56"] = "locations=1, native-body=1",
        ["0a4d92a1002de10f8c6237bde82a462ef47a0625b1e92bba01f6a7afeb42dbc0"] = "locations=1, native-body=1",
        ["5da9914ecc6c228b133a35db150cc57dde00eeb38f4c5e9fc9759983c2263c95"] = "locations=3, native-body=3",
        ["92c725dc5186a1d9f62167c849c8a990707b2fa38ea0a3cadb39b9c39a8d8c32"] = "locations=1, native-body=1",
        ["b9497b6981ea183f4d4755611fb94797afce72c5f98332449d5a29ac5827f8c1"] = "locations=1, native-body=2",
        ["1e9d48978c01759328b8d4c1020555271fac5867ddc1724c71cc5b33a6f9c662"] = "locations=1, native-body=2",
        ["52aa9312d7b53584b5522cb2283c2ddf2499114e6f9a41ad7ca5580047731090"] = "locations=3, native-body=1",
    };

    private static ImageAdapter RocArmedForcesAdapter() => new ImageAdapter {
        Name = "RocArmedForces", Hashes = RocPlugins.Select(p => p.Hash).ToArray(),
        RequireNative = CurrentNativeSnapshot,
        Finish = RocArmedForcesFinish,
        AuditByHash = RocAudits,
    };

    // "<length>:<type><length>:<method>M": how a contract row's signature begins.
    private static string RocRowStart(string type, string method) =>
        type.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + type +
        method.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + method + "M";

    private static void RocArmedForcesFinish(AdapterScope scope)
    {
        string name = scope.Module.Assembly.Name.Name;
        var plugin = RocPlugins.SingleOrDefault(p => p.Assembly == name)
            ?? throw new InvalidOperationException("Uninspected ROC plugin " + name);
        var found = scope.Module.Resources.Where(r => r.Name == RocContractResource).ToList();
        if (found.Count != 1 || found[0] is not EmbeddedResource resource)
            throw new InvalidOperationException("Inspected ROC game contract resource of " + name + " changed");
        byte[] original = resource.GetResourceData();
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        string text = utf8.GetString(original);
        if (!utf8.GetBytes(text).SequenceEqual(original))
            throw new InvalidOperationException("Inspected ROC game contract of " + name + " is not plain UTF-8");
        string[] lines = text.Split('\n');
        if (lines.Length < 3 || lines[0].TrimEnd('\r') != "ROC-NATIVE-CONTRACT-1" || lines[1].TrimEnd('\r') != "Seapower-Scripts")
            throw new InvalidOperationException("Inspected ROC game contract header of " + name + " changed");
        foreach (var row in plugin.Rows) {
            string before = "B\t" + row.Old + "\t" + RocRowStart(row.Type, row.Method);
            var at = Enumerable.Range(2, lines.Length - 2).Where(i => lines[i].StartsWith(before, StringComparison.Ordinal)).ToList();
            // One row per method: none of these methods is overloaded in a contract.
            if (at.Count != 1 || lines.Count(l => l.Contains("\t" + RocRowStart(row.Type, row.Method))) != 1)
                throw new InvalidOperationException("Inspected ROC game contract row " + row.Type + "::" + row.Method + " of " + name + " changed");
            lines[at[0]] = "B\t" + row.New + lines[at[0]].Substring(2 + row.Old.Length);
            scope.Count("native-body");
        }
        byte[] rewritten = utf8.GetBytes(String.Join("\n", lines));
        if (rewritten.Length != original.Length)
            throw new InvalidOperationException("ROC game contract of " + name + " changed size");
        int index = scope.Module.Resources.IndexOf(resource);
        scope.Module.Resources[index] = new EmbeddedResource(resource.Name, resource.Attributes, rewritten);
    }
}
