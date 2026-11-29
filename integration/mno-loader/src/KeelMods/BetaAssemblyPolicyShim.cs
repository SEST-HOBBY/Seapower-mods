// Keel flavour only. Compiled into each SEST beta mod (SEST.RuntimeFixes,
// SEST.ContactsFix, SEST.IdentifyDataPaths) by build-keel-mods.sh, never into
// the R16 fork build.
//
// The SEST beta sources call AnchorChain.BetaAssemblyPolicy.OriginalLocation,
// which in R16 lives in the fork's own AnchorChain.dll. Under R.A.T.S. Keel,
// AnchorChain.dll is Anchor Chain's (Workshop 1.3.0 or Keel's bundled 1.1.0),
// which has no such type. This internal class gives those unchanged calls the
// same name inside the mod itself and hands them to MNO Compat, which asks
// Keel for the original Workshop path (Keel.SourceOf) or else returns
// assembly.Location, as the fork did for an image it had not adapted.
//
// It is internal, so it is not part of the mod's public surface and cannot
// meet another assembly's AnchorChain types; it names nothing in Anchor Chain.
using System.Reflection;

namespace AnchorChain
{
    internal static class BetaAssemblyPolicy
    {
        internal static string OriginalLocation(Assembly assembly) => MNO.Compat.Paths.OriginalLocation(assembly);
    }
}
