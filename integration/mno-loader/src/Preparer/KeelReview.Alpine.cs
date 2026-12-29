// Six code parts by RSG (maintainer AlpineStatic), all MNO Required Items, on
// Sea Power 0.9.3-261216 / 261216b (adc9a567). Keel only. Read 26 Dec 2026
// from the PC's Workshop files, Keel report and the game's IL.
//
// Each part starts only on a game build its author has listed, by the SHA-256
// of Seapower-Scripts.dll. All six list the default version (0.9.3-261116,
// 5e9d1a19) and run there; none lists the public beta yet, so on the beta all
// six stood aside. MNO compared every game method they hook between the two
// builds, resolved every game member they name and ran their transpilers on
// the beta's IL. One part needed more than its list:
//
//  - Exterior camera clearance 0.1.0, MV-75 crew escape 1.0.2, Drone Control
//    1.3.1: a fixed list in code. game-hash (1): the last entry of the list
//    becomes this build.
//  - K5 KRAKEN contact strike 1.0.1, scoped runtime fixes 0.3.3 (FQ-44 and
//    YF-23), MV-75 Cheyenne II systems 0.5.3: a list in the embedded
//    game-contract.txt. game-contract (1): this build is added to it.
//    The runtime fixes' launch-angle hook stays off on both builds, by the
//    part's own check: the game computes that angle itself now.
//  - MV-75 systems also replaces the helicopter speed-lapse factor in two
//    game methods. It looks for 0.9, which 0.9.3-261216 changed to 0.7, and
//    gives 0.9 back for every other helicopter. speed-lapse (2): both are 0.7.
//
// These parts are proprietary. Nothing of them is copied, included or
// republished here: the subscriber's own Workshop file is read and the changes
// above are made to the copy Keel loads, kept in the player's own Keel cache.
// The Workshop file is not touched. The owner decided on 26 Dec 2026 to ship
// this and to give the author the same changes at the same time; it comes out,
// or is reworked, if the author asks.
// To take a part out, remove its hash below: it is then held as before.
//
// Pinned to the one game build that was read. On any other build, or for a new
// upload, a part loads as published and its author's own check decides.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    // 0.9.3-261216, from MNO's own list of reviewed builds (data/game-builds.json).
    internal static string AlpineGameHash => ReviewedGameBuildHashes.Single(build => build.StartsWith("adc9a567", StringComparison.Ordinal));
    internal const string AlpineCamerasHash = "b34a7a1a52d75509c959bf14e8c407e1010c9017d1f40fe8e44a7fa80bfb6a62";
    internal const string AlpineEscapeHash = "c229173e2c5b6fed8e4fb380064f34a83eeb09dc8bd92aa54d7464dc04f51281";
    internal const string AlpineDroneHash = "ec430b6737179bcd7e91b8757ea5c078d66189a3edc5a50ea9656e4284048b45";
    internal const string AlpineK5Hash = "10d4e9fd2e4aab1abe9699e239005f28acc535677b9559d56a542536258a0288";
    internal const string AlpineRuntimeHash = "01b7d62baaf9e7760ebfe2cac1811229feb7949cc8f93573a432b70abe527cb1";
    internal const string AlpineBellHash = "ec57f1dc8b8ed6368deb56f29d389ba83b9db3ebd7c76c3bd2cf7d7ba9a1d384";
    private const string AlpineContract = "game-contract.txt";

    private static ImageAdapter AlpineGameListAdapter() => new ImageAdapter {
        Name = "AlpineGameList", Hashes = new[] { AlpineCamerasHash, AlpineEscapeHash, AlpineDroneHash },
        RequireNative = AlpineRequireNative,
        RewriteMethod = AlpineGameListRewrite,
        ExpectedAudit = "game-hash=1, locations=2",
        AuditByHash = new Dictionary<string, string>(StringComparer.Ordinal) { [AlpineCamerasHash] = "game-hash=1, locations=1" },
    };

    private static ImageAdapter AlpineGameContractAdapter() => new ImageAdapter {
        Name = "AlpineGameContract", Hashes = new[] { AlpineK5Hash, AlpineRuntimeHash, AlpineBellHash },
        RequireNative = AlpineRequireNative,
        RewriteMethod = AlpineSpeedLapseRewrite,
        Finish = AlpineAddContract,
        ExpectedAudit = "game-contract=1, locations=3",
        AuditByHash = new Dictionary<string, string>(StringComparer.Ordinal) {
            [AlpineRuntimeHash] = "game-contract=1, locations=4",
            [AlpineBellHash] = "game-contract=1, locations=3, speed-lapse=2" },
    };

    private static void AlpineRequireNative(ModuleDefinition native)
    {
        if (Hash(native.FileName) != AlpineGameHash)
            throw new InvalidOperationException("reviewed on Sea Power 0.9.3-261216 only");
    }

    // The author's list: string constants compared with the hash of
    // Seapower-Scripts.dll (Exterior Cameras, Drone Control), or an array of
    // them (crew escape). Each constant is a call to a generated getter.
    private static bool AlpineGameListRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        var code = method.Body.Instructions;
        bool Constant(Instruction i) => i?.OpCode == OpCodes.Call && i.Operand is MethodReference get && get.Parameters.Count == 0 &&
            get.ReturnType.FullName == "System.String" && get.DeclaringType.FullName.StartsWith("<PrivateImplementationDetails>", StringComparison.Ordinal);
        List<Instruction> list;
        string value = AlpineGameHash;
        if (code.Any(i => (i.Operand as MethodReference)?.Name == "ComputeHash")) {
            list = code.Where(i => Constant(i) && i.Next?.Operand is MethodReference test && test.DeclaringType.FullName == "System.String" &&
                (test.Name == "op_Equality" || test.Name == "op_Inequality")).ToList();
            // Crew escape compares with its array instead.
            if (list.Count == 0) return false;
            if (!code.Any(i => (i.Operand as MethodReference)?.Name == "ToLowerInvariant")) value = value.ToUpperInvariant();
        }
        else if (type.FullName == "MV75CrewEscape.EntryPoint" && method.Name == ".cctor")
            list = code.Where(i => Constant(i) && i.Next?.OpCode == OpCodes.Stelem_Ref).ToList();
        else return false;
        if (list.Count < 6 || list.Count > 8) throw new InvalidOperationException("Uninspected game list of " + list.Count + " builds in " + type.FullName);
        list[list.Count - 1].OpCode = OpCodes.Ldstr;
        list[list.Count - 1].Operand = value;
        scope.Count("game-hash");
        return false;
    }

    private static bool AlpineSpeedLapseRewrite(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        // A.d in the MV-75 systems image: the search and the value it gives back.
        if (scope.Module.Assembly.Name.Name != "BellSystemsFixtureTilt" || type.FullName != "A.d") return false;
        foreach (var i in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldc_R4 && Equals(i.Operand, 0.9f))) {
            i.Operand = 0.7f;
            scope.Count("speed-lapse");
        }
        return false;
    }

    private static void AlpineAddContract(AdapterScope scope)
    {
        var resources = scope.Module.Resources;
        var contract = resources.OfType<EmbeddedResource>().Single(r => r.Name == AlpineContract);
        string text = new UTF8Encoding(false, true).GetString(contract.GetResourceData());
        if (!text.Contains("\nbuild\t5E9D1A19") || text.IndexOf(AlpineGameHash, StringComparison.OrdinalIgnoreCase) >= 0)
            throw new InvalidOperationException("Uninspected game contract");
        text = text.TrimEnd('\r', '\n') + "\nbuild\t" + AlpineGameHash.ToUpperInvariant() + "\t0.9.3-261216, added in memory by MNO Loader\n";
        int at = resources.IndexOf(contract);
        resources.RemoveAt(at);
        resources.Insert(at, new EmbeddedResource(contract.Name, contract.Attributes, Encoding.UTF8.GetBytes(text)));
        scope.Count("game-contract");
    }
}
