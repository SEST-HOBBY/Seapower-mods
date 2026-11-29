// MNO Compat: where an assembly really came from.
//
// Under R.A.T.S. Keel an adapted image loads from Keel's cache, so its own
// Assembly.Location names the cache file. Adapted images, and the SEST mods,
// call Paths.OriginalLocation instead, which asks Keel for the original
// Workshop path. Keel is found by reflection only (its public static
// SeaPowerKeel.Keel.SourceOf(Assembly)), so MNO needs no compile-time
// reference to Keel. Without Keel, or for an assembly Keel did not prepare,
// the answer is the assembly's own Location, as before.
using System.Reflection;

namespace MNO.Compat;

public static class Paths
{
    private const string KeelAssembly = "SeaPowerKeel";
    private const string KeelType = "SeaPowerKeel.Keel";
    private const string KeelMethod = "SourceOf";

    private static readonly object gate = new();
    private static MethodInfo sourceOf;

    // The original file of an assembly that Keel loaded from its cache, else
    // assembly.Location. A null assembly throws NullReferenceException, as a
    // read of Location on null did.
    public static string OriginalLocation(Assembly assembly)
    {
        string location = assembly.Location;
        MethodInfo method = SourceOf();
        if (method == null) return location;
        try {
            string source = method.Invoke(null, new object[] { assembly }) as string;
            return String.IsNullOrEmpty(source) ? location : source;
        }
        catch (Exception) {
            // A Keel that cannot answer must not break the caller's own path code.
            return location;
        }
    }

    // True when Keel's SourceOf was found in this process (for logs and tests).
    public static bool KeelSourceAvailable => SourceOf() != null;

    private static MethodInfo SourceOf()
    {
        MethodInfo found = sourceOf;
        if (found != null) return found;
        lock (gate) {
            if (sourceOf != null) return sourceOf;
            foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies()) {
                AssemblyName name;
                try { name = loaded.GetName(); } catch (Exception) { continue; }
                if (!String.Equals(name.Name, KeelAssembly, StringComparison.Ordinal)) continue;
                Type keel;
                try { keel = loaded.GetType(KeelType, false); } catch (Exception) { continue; }
                MethodInfo method = keel?.GetMethod(KeelMethod, BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Assembly) }, null);
                if (method != null && method.ReturnType == typeof(string)) { sourceOf = method; return method; }
            }
            // Not found yet. Keel loads before any mod, so this is the no-Keel
            // case; the lookup is repeated on the next call, which is cheap.
            return null;
        }
    }
}
