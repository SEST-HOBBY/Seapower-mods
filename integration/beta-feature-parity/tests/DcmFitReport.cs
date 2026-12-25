// Command line for tools/dcm_contracts.py: the Runtime's own DcmFit and
// DcmFingerprint on DLL files, without the game. Compiled with runtime/
// DcmImages.cs, DcmContracts.cs, DcmFit.cs and DcmFingerprint.cs.
//   mono DcmFitReport.exe prints <method list file> <dll>   method<TAB>fingerprint or "-"
//   mono DcmFitReport.exe fit <dll>                         feature<TAB>runs | why not
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Sest.RuntimeFixes;

namespace Sest.RuntimeFixes
{
    // The Runtime's logger writes to the game's log; the report needs none of it.
    internal static class Api { internal static void Log(string message) { } }
}

static class DcmFitReport
{
    static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "prints")
        {
            using (var module = ModuleDefinition.ReadModule(args[2], new ReaderParameters { InMemory = true }))
                foreach (string method in File.ReadAllLines(args[1]).Where(l => l.Length > 0))
                    Console.WriteLine(method + "\t" + (DcmFingerprint.Of(module, method) ?? "-"));
            return 0;
        }
        if (args.Length == 2 && args[0] == "fit")
        {
            string sha;
            using (var h = System.Security.Cryptography.SHA256.Create())
                sha = BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(args[1]))).Replace("-", "").ToLowerInvariant();
            Console.WriteLine("image\t" + DcmImages.Name(sha) + (DcmImages.IsReviewed(sha) ? " (reviewed)" : " (not reviewed)"));
            foreach (string feature in DcmContracts.Features)
                Console.WriteLine(feature + "\t" + (DcmFit.Refusal(args[1], sha, feature) ?? "runs"));
            return 0;
        }
        Console.Error.WriteLine("usage: DcmFitReport.exe prints <method list> <dll> | fit <dll>");
        return 2;
    }
}
