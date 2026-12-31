// Command line for tools/author_contracts.py: the Runtime's own AuthorFit and
// DcmFingerprint on DLL files, without the game. Compiled with runtime/
// AuthorImages.cs, AuthorContracts.cs, AuthorFit.cs and DcmFingerprint.cs.
//   mono AuthorFitReport.exe prints <method list file> <dll>   assembly<TAB>name, then method<TAB>fingerprint or "-"
//   mono AuthorFitReport.exe fit <mod> <dll>                    assembly<TAB>name, then feature<TAB>runs | why not
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Sest.RuntimeFixes;

namespace Sest.RuntimeFixes
{
    internal static class Api
    {
        internal static void Log(string message) { }
        internal static string FileSha256Hex(string path)
        {
            using (var h = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
    }
}
namespace AnchorChain
{
    internal static class BetaAssemblyPolicy { internal static string OriginalLocation(System.Reflection.Assembly a) => a.Location; }
}

static class AuthorFitReport
{
    static int Main(string[] args)
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: AuthorFitReport.exe prints <method list> <dll> | fit <mod> <dll>"); return 2; }
        string dll = args[args.Length - 1], name;
        using (var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { InMemory = true }))
        {
            name = module.Assembly.Name.Name;
            Console.WriteLine("assembly\t" + name);
            if (args.Length == 3 && args[0] == "prints")
            {
                foreach (string method in File.ReadAllLines(args[1]).Where(l => l.Length > 0))
                    Console.WriteLine(method + "\t" + (DcmFingerprint.Of(module, method) ?? "-"));
                return 0;
            }
        }
        if (args.Length != 3 || args[0] != "fit") return 2;
        name = args[1];
        string sha = Api.FileSha256Hex(dll);
        Console.WriteLine("image\t" + (AuthorFit.Reviewed(name, sha) ? "reviewed" : "not reviewed"));
        foreach (string key in AuthorContracts.Keys.Where(k => k.StartsWith(name + "|", StringComparison.Ordinal)))
        {
            string feature = key.Substring(name.Length + 1);
            Console.WriteLine(feature + "\t" + (AuthorFit.Refusal(name, feature, dll, sha) ?? "runs"));
        }
        return 0;
    }
}
